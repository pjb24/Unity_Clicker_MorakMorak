using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class ProgressSaveCompatibility
    {
        private const string Provenance = "#/payload/provenance/";
        private const string ReviewCode = "CompatibilityReviewRequired";
        private const string ConfigurationConflict = "ConfigurationRevisionConflict";
        private const string StaleConfiguration = "StaleConfigurationRevision";

        public enum Decision
        {
            Rejected,
            ReviewRequired,
            ContinueValidation,
            FeatureBlocked
        }

        public sealed class Result
        {
            internal Result(Decision status, FeatureDiagnostic diagnostic, ProgressSaveEnvelope candidate = null,
                FeatureAvailabilitySnapshot availability = null, bool policySourceVersionChanged = false, FeatureDiagnostic pendingHeadBlock = null,
                ProgressSaveSource original = null, ProgressSaveValidationWork work = null)
            {
                Status = status;
                Diagnostic = diagnostic;
                Candidate = candidate;
                Availability = availability;
                PolicySourceVersionChanged = policySourceVersionChanged;
                PendingHeadBlock = pendingHeadBlock;
                Original = original;
                Work = work;
            }

            public Decision Status { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public ProgressSaveEnvelope Candidate { get; }
            public FeatureAvailabilitySnapshot Availability { get; }
            public bool PolicySourceVersionChanged { get; }
            public FeatureDiagnostic PendingHeadBlock { get; }
            internal ProgressSaveSource Original { get; }
            internal ProgressSaveValidationWork Work { get; }
        }

        // This gate returns detached progress for further validation. It never publishes or rewrites progress.
        public Result Evaluate(FeatureValidationResult<ProgressSaveEnvelope> read, ProgressSaveKey expectedOwner,
            ProgressSaveSource original, ProgressSaveSource target, bool localSaveServiceAvailable, ProgressSaveValidationWork work = null)
        {
            return Evaluate(read, expectedOwner, original, target, localSaveServiceAvailable, work, requireLocalSave: true);
        }

        internal Result EvaluateOriginal(FeatureValidationResult<ProgressSaveEnvelope> read, ProgressSaveKey owner,
            ProgressSaveSource original, ProgressSaveValidationWork work)
        {
            return Evaluate(read, owner, original, original, false, work, requireLocalSave: false);
        }

        private Result Evaluate(FeatureValidationResult<ProgressSaveEnvelope> read, ProgressSaveKey expectedOwner,
            ProgressSaveSource original, ProgressSaveSource target, bool localSaveServiceAvailable, ProgressSaveValidationWork work, bool requireLocalSave)
        {
            if (read == null)
            {
                throw new ArgumentNullException(nameof(read));
            }

            if (expectedOwner == null)
            {
                throw new ArgumentNullException(nameof(expectedOwner));
            }

            if (!read.IsValid)
            {
                return new Result(RequiresReview(read.Error.Code) ? Decision.ReviewRequired : Decision.Rejected, read.Error);
            }

            ProgressSaveEnvelope envelope = read.Value;
            FeatureDiagnostic mismatch = envelope.Header.Owner.CheckOwner(expectedOwner);
            if (mismatch != null)
            {
                return new Result(Decision.Rejected, mismatch);
            }

            if (target == null)
            {
                return new Result(Decision.ReviewRequired, new FeatureDiagnostic(ReviewCode, "#/payload/provenance", details: "TargetSourceUnavailable"));
            }

            if (target.Definition.Configuration.Revision.GameId != expectedOwner.GameId)
            {
                return new Result(Decision.Rejected, new FeatureDiagnostic("SaveOwnerMismatch", "#/gameId"));
            }

            if (original == null)
            {
                return new Result(Decision.ReviewRequired, new FeatureDiagnostic(ReviewCode, "#/payload/provenance", details: "OriginalSourceUnavailable"));
            }

            if (original.Definition.Configuration.Revision.GameId != expectedOwner.GameId)
            {
                return new Result(Decision.Rejected, new FeatureDiagnostic("SaveOwnerMismatch", "#/gameId"));
            }

            mismatch = CheckRecordedSource(envelope, original);
            if (mismatch != null)
            {
                return new Result(Decision.Rejected, mismatch);
            }

            mismatch = CompareSources(original, target);
            if (mismatch != null)
            {
                return new Result(RequiresReview(mismatch.Code) ? Decision.ReviewRequired : Decision.Rejected, mismatch);
            }

            work = work ?? new ProgressSaveValidationWork();
            try
            {
                mismatch = FindUnknownContent(envelope.Payload, original.Definition.Policy, work);
            }
            catch (ProgressSaveValidationWork.LimitExceeded error)
            {
                return new Result(Decision.Rejected, error.Diagnostic);
            }

            if (mismatch != null)
            {
                return new Result(Decision.ReviewRequired, mismatch);
            }

            bool bytesChanged = original.Provenance.PolicySourceVersion != target.Provenance.PolicySourceVersion;
            FeatureDiagnostic saveBlock = requireLocalSave ? CheckLocalSave(target, localSaveServiceAvailable) : null;
            if (saveBlock != null)
            {
                return saveBlock.Code == "UnknownFeature" ? new Result(Decision.ReviewRequired, saveBlock)
                    : new Result(Decision.FeatureBlocked, saveBlock, availability: target.Availability, policySourceVersionChanged: bytesChanged);
            }

            return new Result(Decision.ContinueValidation, null, envelope, target.Availability, bytesChanged,
                CheckPendingHead(envelope.Payload.Time, target), original, work);
        }

        internal static FeatureDiagnostic CheckLocalSave(ProgressSaveSource target, bool localSaveServiceAvailable)
        {
            var saving = target.FindFeature("LocalSave");
            if (saving == null)
            {
                return new FeatureDiagnostic("UnknownFeature", "restore.localSave");
            }

            if (!saving.IsAvailable || !localSaveServiceAvailable)
            {
                string code = saving.IsAvailable ? "MissingFeatureHandler" : "FeatureUnavailable";
                return new FeatureDiagnostic(code, "restore.localSave", saving.FeatureId);
            }

            return null;
        }

        // Validates the state/fact portion of a compatible save. Time and ledger
        // evidence still must pass before any restore candidate can be applied.
        public FeatureValidationResult<ProgressSaveEnvelope> ValidateGameplay(Result compatibility)
        {
            if (compatibility == null)
            {
                throw new ArgumentNullException(nameof(compatibility));
            }

            if (compatibility.Status != Decision.ContinueValidation)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(compatibility.Diagnostic);
            }

            var original = compatibility.Original;
            var validator = CreateGameplayValidator(original);
            return validator.ValidateSaved(compatibility.Candidate, original.Availability.Stamp, compatibility.Work);
        }

        // The optional history must come from independently verified committed evidence.
        // The returned envelope is still detached from the active GameSession.
        public FeatureValidationResult<ProgressSaveEnvelope> ValidateRestore(Result compatibility, ProgressSaveEnvelope verifiedHistory = null)
        {
            return ValidateRestore(compatibility, verifiedHistory, out _);
        }

        internal FeatureValidationResult<ProgressSaveEnvelope> ValidateRestore(Result compatibility, ProgressSaveEnvelope verifiedHistory,
            out VerifiedProgressRestore verified)
        {
            verified = null;
            if (compatibility == null)
            {
                throw new ArgumentNullException(nameof(compatibility));
            }

            if (compatibility.Status != Decision.ContinueValidation)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(compatibility.Diagnostic);
            }

            var original = compatibility.Original;
            return new ProgressSaveRestoreValidator().Validate(compatibility.Candidate, CreateGameplayValidator(original),
                original.Availability.Stamp, compatibility.Work, verifiedHistory, out verified);
        }

        internal static FeatureValidationResult<ProgressSaveEnvelope> ValidateNormalWrite(Result compatibility, ProgressSaveEnvelope verifiedPredecessor)
        {
            if (compatibility.Status != Decision.ContinueValidation)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(compatibility.Diagnostic);
            }

            var original = compatibility.Original;
            return new ProgressSaveRestoreValidator().ValidateNormalWrite(compatibility.Candidate, CreateGameplayValidator(original),
                original.Availability.Stamp, compatibility.Work, verifiedPredecessor);
        }

        internal static FeatureValidationResult<ProgressSaveEnvelope> ValidateOrdinaryStartup(Result compatibility, out VerifiedProgressRestore verified)
        {
            verified = null;
            if (compatibility.Status != Decision.ContinueValidation)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(compatibility.Diagnostic);
            }
            var original = compatibility.Original;
            return new ProgressSaveRestoreValidator().ValidateOrdinaryStartup(compatibility.Candidate, CreateGameplayValidator(original),
                original.Availability.Stamp, compatibility.Work, out verified);
        }

        internal static FeatureValidationResult<ProgressSaveEnvelope> ValidateSettlementWrite(Result compatibility,
            ProgressSaveEnvelope verifiedPredecessor, ProgressSaveEnvelope projected)
        {
            if (compatibility.Status != Decision.ContinueValidation)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(compatibility.Diagnostic);
            }

            var original = compatibility.Original;
            return new ProgressSaveRestoreValidator().ValidateSettlementWrite(compatibility.Candidate, CreateGameplayValidator(original),
                original.Availability.Stamp, compatibility.Work, verifiedPredecessor, projected);
        }

        internal static FeatureValidationResult<ProgressSaveEnvelope> ValidateCompactedWrite(Result compatibility, OfflineHistoryCompaction projection)
        {
            if (compatibility.Status != Decision.ContinueValidation)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(compatibility.Diagnostic);
            }
            var original = compatibility.Original;
            return new ProgressSaveRestoreValidator().ValidateCompactedWrite(compatibility.Candidate, CreateGameplayValidator(original),
                original.Availability.Stamp, compatibility.Work, projection);
        }

        private static GameplayStateValidator CreateGameplayValidator(ProgressSaveSource original)
        {
            return new GameplayStateValidator(original.Catalog, original.Definition.Policy, original.Provenance.DefinitionIdentity);
        }

        internal static bool RequiresReview(string code)
        {
            return code == ReviewCode || code == "UnknownField" || code == "UnknownContentReference" || code == "UnknownFeature"
                || code.StartsWith("Unsupported", StringComparison.Ordinal);
        }

        internal static FeatureDiagnostic CheckRecordedSource(ProgressSaveEnvelope envelope, ProgressSaveSource original)
        {
            if (envelope.Header.ContentRevision != original.Definition.Configuration.Revision.ContentRevision)
            {
                return new FeatureDiagnostic("InconsistentSaveProvenance", "#/contentRevision");
            }

            ProgressSaveProvenance saved = envelope.Payload.Provenance;
            ProgressSaveProvenance verified = original.Provenance;
            (string Field, object Saved, object Verified)[] fields =
            {
                ("definitionSchema", saved.DefinitionSchema, verified.DefinitionSchema),
                ("graphRevision", saved.GraphRevision, verified.GraphRevision),
                ("supportRevision", saved.SupportRevision, verified.SupportRevision),
                ("identifierPolicyRevision", saved.IdentifierPolicyRevision, verified.IdentifierPolicyRevision),
                ("registryRevision", saved.RegistryRevision, verified.RegistryRevision),
                ("configurationIdentity", saved.ConfigurationIdentity, verified.ConfigurationIdentity),
                ("graphIdentity", saved.GraphIdentity, verified.GraphIdentity),
                ("supportIdentity", saved.SupportIdentity, verified.SupportIdentity),
                ("featurePolicyIdentity", saved.FeaturePolicyIdentity, verified.FeaturePolicyIdentity),
                ("isTestSupport", saved.IsTestSupport, verified.IsTestSupport),
                ("prototypePolicySchema", saved.PrototypePolicySchema, verified.PrototypePolicySchema),
                ("prototypePolicyRevision", saved.PrototypePolicyRevision, verified.PrototypePolicyRevision),
                ("policySourceVersion", saved.PolicySourceVersion, verified.PolicySourceVersion),
                ("policyIdentity", saved.PolicyIdentity, verified.PolicyIdentity),
                ("definitionIdentity", saved.DefinitionIdentity, verified.DefinitionIdentity)
            };
            foreach (var field in fields)
            {
                if (!Equals(field.Saved, field.Verified))
                {
                    return new FeatureDiagnostic("InconsistentSaveProvenance", Provenance + field.Field);
                }
            }

            return null;
        }

        internal static FeatureDiagnostic CompareSources(ProgressSaveSource original, ProgressSaveSource target)
        {
            ProgressSaveProvenance from = original.Provenance;
            ProgressSaveProvenance to = target.Provenance;
            int fromContent = original.Definition.Configuration.Revision.ContentRevision;
            int toContent = target.Definition.Configuration.Revision.ContentRevision;
            return CompareIdentity(fromContent, toContent, from.ConfigurationIdentity, to.ConfigurationIdentity, "configurationIdentity", ConfigurationConflict)
                ?? CompareIdentity(from.GraphRevision, to.GraphRevision, from.GraphIdentity, to.GraphIdentity, "graphIdentity", ConfigurationConflict)
                ?? CompareIdentity(from.SupportRevision, to.SupportRevision, from.SupportIdentity, to.SupportIdentity, "supportIdentity", ConfigurationConflict)
                ?? CompareIdentity(from.IdentifierPolicyRevision, to.IdentifierPolicyRevision, from.FeaturePolicyIdentity, to.FeaturePolicyIdentity,
                    "featurePolicyIdentity", ConfigurationConflict)
                ?? CompareIdentity(from.PrototypePolicyRevision, to.PrototypePolicyRevision, from.PolicyIdentity, to.PolicyIdentity,
                    "policyIdentity", "PrototypePolicyRevisionConflict")
                ?? CompareIdentity(fromContent, toContent, from.DefinitionIdentity, to.DefinitionIdentity, "definitionIdentity", ConfigurationConflict)
                ?? CompareRevision(fromContent, toContent, "#/contentRevision", StaleConfiguration)
                ?? CompareRevision(from.GraphRevision, to.GraphRevision, Provenance + "graphRevision", StaleConfiguration)
                ?? CompareRevision(from.SupportRevision, to.SupportRevision, Provenance + "supportRevision", StaleConfiguration)
                ?? CompareRevision(from.IdentifierPolicyRevision, to.IdentifierPolicyRevision, Provenance + "identifierPolicyRevision", StaleConfiguration)
                ?? CompareRevision(from.RegistryRevision, to.RegistryRevision, Provenance + "registryRevision", StaleConfiguration)
                ?? CompareRevision(from.PrototypePolicyRevision, to.PrototypePolicyRevision, Provenance + "prototypePolicyRevision", "StalePrototypePolicyRevision");
        }

        private static FeatureDiagnostic CompareRevision(int original, int target, string field, string staleCode)
        {
            return original == target ? null : new FeatureDiagnostic(ReviewCode, field, details: target < original ? staleCode : null);
        }

        private static FeatureDiagnostic CompareIdentity(int originalRevision, int targetRevision, string original, string target,
            string field, string conflictCode)
        {
            return originalRevision == targetRevision && !string.Equals(original, target, StringComparison.Ordinal)
                ? new FeatureDiagnostic(conflictCode, Provenance + field) : null;
        }

        private static FeatureDiagnostic FindUnknownContent(ProgressSavePayload payload, PrototypePolicySnapshot policy, ProgressSaveValidationWork work)
        {
            foreach (var reference in References(payload))
            {
                work.Visit(reference.Path, 2); // Reference value and lookup.
                bool known = reference.Id != null && (reference.Resource ? reference.Id == policy.ResourceId : policy.Automations.ContainsKey(reference.Id));
                if (!known)
                {
                    return new FeatureDiagnostic("UnknownContentReference", reference.Path, reference.Id);
                }
            }

            return null;
        }

        private static IEnumerable<(string Id, string Path, bool Resource)> References(ProgressSavePayload payload)
        {
            yield return (payload.State.ResourceId, "#/payload/state/resourceId", true);
            yield return (payload.Facts.ResourceId, "#/payload/facts/resourceId", true);
            for (int index = 0; index < payload.State.Automations.Count; index++)
            {
                var row = payload.State.Automations[index];
                string path = Item("#/payload/state/automations", index);
                yield return (row.ContentId, path + "/contentId", false);
                for (int group = 0; group < row.Groups.Count; group++)
                {
                    var entry = row.Groups[group];
                    string groupPath = Item(path + "/groups", group);
                    yield return (entry.AutomationId, groupPath + "/automationId", false);
                    yield return (entry.ResourceId, groupPath + "/resourceId", true);
                }
            }

            for (int index = 0; index < payload.Facts.Automations.Count; index++)
            {
                yield return (payload.Facts.Automations[index].ContentId, Item("#/payload/facts/automations", index) + "/contentId", false);
            }

            for (int index = 0; index < payload.Time.Pending.Count; index++)
            {
                string path = Item("#/payload/time/pending", index) + "/productionIds";
                foreach (var reference in ProductionIds(payload.Time.Pending[index].ProductionIds, path))
                {
                    yield return reference;
                }
            }

            foreach (var reference in LedgerReferences(payload.Ledger))
            {
                yield return reference;
            }
        }

        private static IEnumerable<(string Id, string Path, bool Resource)> LedgerReferences(ProgressSaveLedger ledger)
        {
            for (int index = 0; index < ledger.Checkpoint.AutomationTotals.Count; index++)
            {
                yield return (ledger.Checkpoint.AutomationTotals[index].ContentId, Item("#/payload/ledger/checkpoint/automationTotals", index) + "/contentId", false);
            }

            for (int index = 0; index < ledger.Intervals.Count; index++)
            {
                var spans = ledger.Intervals[index].Spans;
                string path = Item("#/payload/ledger/intervals", index) + "/spans";
                for (int span = 0; span < spans.Count; span++)
                {
                    foreach (var reference in ProductionIds(spans[span].ProductionIds, Item(path, span) + "/productionIds"))
                    {
                        yield return reference;
                    }
                }
            }

            for (int index = 0; index < ledger.Receipts.Count; index++)
            {
                var deltas = ledger.Receipts[index].AutomationDeltas;
                string path = Item("#/payload/ledger/receipts", index) + "/automationDeltas";
                for (int delta = 0; delta < deltas.Count; delta++)
                {
                    yield return (deltas[delta].ContentId, Item(path, delta) + "/contentId", false);
                }
            }
        }

        private static IEnumerable<(string Id, string Path, bool Resource)> ProductionIds(IReadOnlyList<string> ids, string path)
        {
            for (int index = 0; index < ids.Count; index++)
            {
                yield return (ids[index], Item(path, index), false);
            }
        }

        private static FeatureDiagnostic CheckPendingHead(ProgressSaveTime time, ProgressSaveSource target)
        {
            if (time.Pending.Count == 0)
            {
                return null;
            }

            const string field = "#/payload/time/pending/0";
            var head = time.Pending[0];
            bool offline = head.Route == ProgressSaveTime.PendingRoute.OfflineAccepted;
            if (!offline && (head.Route != ProgressSaveTime.PendingRoute.Running || head.ProductionIds.Count == 0))
            {
                return null;
            }

            var production = target.FindFeature("AutomaticProduction");
            if (production == null || !production.IsAvailable)
            {
                return BlockedFeature(production, field, "AutomaticProduction");
            }

            if (offline)
            {
                var offlineFeature = target.FindFeature("OfflineProduction");
                if (offlineFeature == null || !offlineFeature.IsAvailable)
                {
                    return BlockedFeature(offlineFeature, field, "OfflineProduction");
                }
            }

            foreach (string id in head.ProductionIds)
            {
                bool allowed = false;
                foreach (FeatureItemAvailabilityState item in target.Availability.Items)
                {
                    if (item.Requirement.OwnerFeatureId == production.FeatureId && item.Requirement.ContentId == id)
                    {
                        allowed = item.IsAvailable;
                        break;
                    }
                }

                if (!allowed)
                {
                    return new FeatureDiagnostic("FeatureItemUnavailable", field + "/productionIds", id);
                }
            }

            return null;
        }

        private static FeatureDiagnostic BlockedFeature(FeatureAvailabilityState state, string field, string role)
        {
            return state == null ? new FeatureDiagnostic("UnknownFeature", field, details: role)
                : new FeatureDiagnostic("FeatureUnavailable", field, state.FeatureId);
        }

        private static string Item(string path, int index)
        {
            return path + "/" + index.ToString(CultureInfo.InvariantCulture);
        }
    }
}
