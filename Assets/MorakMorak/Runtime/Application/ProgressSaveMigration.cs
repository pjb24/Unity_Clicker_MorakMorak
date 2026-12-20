using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class ProgressSaveMigration
    {
        public const string RenameConverterId = "ProgressSaveContentRename";
        public const int RenameConverterVersion = 1;
        private const string PlanPath = "migration.plan";
        private readonly IProgressSaveDocumentCodec _codec;
        private readonly ProgressSaveCompatibility _compatibility = new ProgressSaveCompatibility();

        public ProgressSaveMigration(IProgressSaveDocumentCodec codec)
        {
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }

        public sealed class Result
        {
            internal Result(ProgressSaveRenameApproval approval, string readVersion, string progressHash,
                FeatureDiagnostic error, ProgressSaveEnvelope candidate = null, FeatureDiagnostic pendingHeadBlock = null)
            {
                Approval = approval;
                ReadVersion = readVersion;
                ProgressHash = progressHash;
                Error = error;
                Candidate = candidate;
                PendingHeadBlock = pendingHeadBlock;
            }

            public ProgressSaveRenameApproval Approval { get; }
            public string ReadVersion { get; }
            public string ProgressHash { get; }
            public bool IsValid { get { return Error == null; } }
            public FeatureDiagnostic Error { get; }
            public ProgressSaveEnvelope Candidate { get; }
            public FeatureDiagnostic PendingHeadBlock { get; }
        }

        // Builds a detached candidate. The storage/session boundary must recheck the
        // pinned read version and target definition before committing or publishing.
        public Result ConvertRename(byte[] bytes, string readVersion, ProgressSaveKey expectedOwner, ProgressSaveKey sourceKey,
            ProgressSaveRenameApproval approval, bool localSaveServiceAvailable, ProgressSaveEnvelope verifiedHistory = null,
            ProgressSaveValidationWork work = null)
        {
            string hash = null;
            Result Fail(FeatureDiagnostic diagnostic) => new Result(approval, readVersion, hash, diagnostic);

            if (approval == null)
            {
                return Fail(new FeatureDiagnostic("CompatibilityReviewRequired", PlanPath, details: "RenameApprovalUnavailable"));
            }

            if (expectedOwner == null || sourceKey == null)
            {
                throw new ArgumentNullException("migration owner");
            }

            FeatureDiagnostic ownerError = sourceKey.CheckOwner(expectedOwner) ?? approval.Owner.CheckOwner(expectedOwner);
            if (ownerError != null || expectedOwner.GameId != approval.Original.Definition.Configuration.Revision.GameId
                || expectedOwner.GameId != approval.Target.Definition.Configuration.Revision.GameId)
            {
                return Fail(new FeatureDiagnostic("MigrationOwnerMismatch", ownerError == null ? "#/gameId" : ownerError.Field));
            }

            if (string.IsNullOrWhiteSpace(approval.PlanId) || approval.PlanVersion < 1 || approval.Renames.Count == 0
                || approval.ConverterId != RenameConverterId || approval.ConverterVersion != RenameConverterVersion)
            {
                return Fail(new FeatureDiagnostic("MigrationUnsupported", PlanPath));
            }

            if (bytes == null)
            {
                return Fail(new FeatureDiagnostic("MissingSaveBytes", "bytes"));
            }

            if (bytes.Length > SavePolicyDocumentLimits.Progress.MaxUtf8Bytes)
            {
                return Fail(new FeatureDiagnostic("SaveInputBudgetExceeded", "bytes", details: "maxUtf8Bytes"));
            }

            byte[] originalBytes = (byte[])bytes.Clone();
            using (var sha256 = SHA256.Create())
            {
                hash = Convert.ToBase64String(sha256.ComputeHash(originalBytes));
            }

            if (hash != approval.ProgressHash || string.IsNullOrWhiteSpace(readVersion) || readVersion != approval.ReadVersion)
            {
                return Fail(new FeatureDiagnostic("CompatibilityReviewRequired", "migration.source", details: "ProgressSourceChanged"));
            }

            work = work ?? new ProgressSaveValidationWork();
            try
            {
                var read = _codec.ReadEnvelope(originalBytes, expectedOwner, sourceKey, work);
                var sourceCompatibility = _compatibility.Evaluate(read, expectedOwner, approval.Original, approval.Original, localSaveServiceAvailable, work);
                var source = _compatibility.ValidateRestore(sourceCompatibility, verifiedHistory);
                if (!source.IsValid)
                {
                    return Fail(source.Error);
                }

                var map = ReadMapping(approval, work);
                var forward = new ProgressSaveRenameProjection(map, approval.Original.Provenance.DefinitionIdentity,
                    approval.Target.Provenance, approval.TargetRevision, work);
                FeatureDiagnostic meaning = CheckEquivalent(approval, forward, work);
                if (meaning != null)
                {
                    return Fail(meaning);
                }

                var candidate = forward.Project(source.Value);
                var inverse = map.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);
                var reverse = new ProgressSaveRenameProjection(inverse, approval.Target.Provenance.DefinitionIdentity,
                    source.Value.Payload.Provenance, approval.SourceRevision, work);
                FeatureDiagnostic loss = CheckRoundTrip(source.Value, reverse.Project(candidate), work);
                if (loss != null)
                {
                    return Fail(loss);
                }

                var targetRead = FeatureValidationResult<ProgressSaveEnvelope>.Success(candidate);
                var targetCompatibility = _compatibility.Evaluate(targetRead, expectedOwner, approval.Target, approval.Target, localSaveServiceAvailable, work);
                var targetHistory = verifiedHistory == null ? null : forward.ProjectVerifiedHistory(verifiedHistory, candidate);
                var validated = _compatibility.ValidateRestore(targetCompatibility, targetHistory);
                if (!validated.IsValid)
                {
                    return Fail(validated.Error);
                }

                var encodedTarget = _codec.Encode(validated.Value, work);
                return encodedTarget.IsValid ? new Result(approval, readVersion, hash, null, validated.Value, targetCompatibility.PendingHeadBlock)
                    : Fail(encodedTarget.Error);
            }
            catch (ProgressSaveValidationWork.LimitExceeded error)
            {
                return Fail(error.Diagnostic);
            }
            catch (PolicyException error)
            {
                return Fail(new FeatureDiagnostic(error.Code, PlanPath));
            }
        }

        private static Dictionary<string, string> ReadMapping(ProgressSaveRenameApproval approval, ProgressSaveValidationWork work)
        {
            var from = approval.Original.Definition.Configuration;
            var to = approval.Target.Definition.Configuration;
            work.Visit(PlanPath, 9 + from.Contents.Count + to.Contents.Count);
            var rows = new object[approval.Renames.Count];
            for (int index = 0; index < rows.Length; index++)
            {
                work.Visit(PlanPath, 9);
                var entry = approval.Renames[index];
                if (entry == null)
                {
                    throw new PolicyException("InvalidShape");
                }

                rows[index] = new Dictionary<string, object> { ["source"] = entry.Source, ["target"] = entry.Target };
            }

            approval.Original.Catalog.ValidateContentRename(new Dictionary<string, object>
            {
                ["gameId"] = approval.Owner.GameId,
                ["sourceRevision"] = approval.SourceRevision,
                ["targetRevision"] = approval.TargetRevision,
                ["renames"] = rows
            }, from, to);
            return approval.Renames.ToDictionary(row => row.Source, row => row.Target, StringComparer.Ordinal);
        }

        private static FeatureDiagnostic CheckEquivalent(ProgressSaveRenameApproval approval, ProgressSaveRenameProjection rename,
            ProgressSaveValidationWork work)
        {
            var from = approval.Original;
            var to = approval.Target;
            var a = from.Provenance;
            var b = to.Provenance;
            work.Visit(PlanPath, 17);
            if (a.DefinitionSchema != b.DefinitionSchema || a.PrototypePolicySchema != b.PrototypePolicySchema
                || a.GraphRevision != b.GraphRevision || a.GraphIdentity != b.GraphIdentity || a.SupportRevision != b.SupportRevision
                || a.SupportIdentity != b.SupportIdentity || a.IdentifierPolicyRevision != b.IdentifierPolicyRevision
                || a.FeaturePolicyIdentity != b.FeaturePolicyIdentity || a.RegistryRevision != b.RegistryRevision || a.IsTestSupport != b.IsTestSupport
                || from.Definition.Configuration.ThemeId != to.Definition.Configuration.ThemeId
                || b.PrototypePolicyRevision <= a.PrototypePolicyRevision
                || !from.Catalog.HasSameIdentifierRules(to.Catalog, work) || !from.Registry.HasSameEntries(to.Registry, work))
            {
                return new FeatureDiagnostic("MigrationUnsupported", "migration.target.provenance");
            }

            var policy = from.Definition.Policy;
            var target = to.Definition.Policy;
            string resource = rename.Id(policy.ResourceId);
            work.Visit(PlanPath, 4 + policy.Automations.Count * 3 + target.Automations.Count);
            if (resource != target.ResourceId || !new HashSet<string>(policy.Automations.Keys.Select(rename.Id), StringComparer.Ordinal).SetEquals(target.Automations.Keys))
            {
                return new FeatureDiagnostic("IncompleteMigrationReferences", "migration.target.contents");
            }

            var configuration = from.Definition.Configuration;
            var targetConfiguration = to.Definition.Configuration;
            CountDefinitionVisits(configuration, work);
            CountDefinitionVisits(targetConfiguration, work);
            if (ConfigurationBundleIdentity.ContentDefinition(configuration, rename.Id) != b.ConfigurationIdentity)
            {
                return new FeatureDiagnostic("MigrationUnsupported", "migration.target.configuration");
            }

            work.Visit(PlanPath, 8 + policy.Automations.Count * 10 + policy.Input.Count * 2 + policy.Layout.Count * 2);
            var mapped = new PrototypePolicySnapshot(policy.Revision, resource, policy.ResourceName, policy.InitialAmount, policy.TapAmount,
                policy.Automations.Values.Select(row => new PrototypePolicySnapshot.Automation(rename.Id(row.Id), row.DisplayName,
                    rename.Id(row.ResourceId), row.BasePrice, row.GrowthRatio, row.Production, row.PeriodSeconds, row.InitialCount)),
                new Dictionary<string, ExactValue>(policy.Input), new Dictionary<string, ExactValue>(policy.Layout));
            return PrototypePolicyIdentity.Compute(mapped) == b.PolicyIdentity ? null
                : new FeatureDiagnostic("MigrationUnsupported", "migration.target.policy");
        }

        private static void CountDefinitionVisits(FeatureConfigurationSnapshot configuration, ProgressSaveValidationWork work)
        {
            work.Visit(PlanPath, 4 + configuration.Features.Count * 3);
            foreach (var content in configuration.Contents)
            {
                work.Visit(PlanPath, 3 + content.References.Count * 3);
            }

            foreach (var item in configuration.Items)
            {
                work.Visit(PlanPath, 6 + item.AdditionalFeatureIds.Count);
            }
        }

        private FeatureDiagnostic CheckRoundTrip(ProgressSaveEnvelope original, ProgressSaveEnvelope roundTrip, ProgressSaveValidationWork work)
        {
            // Canonical comparison also covers optional fields and values outside
            // the rename map, including scopes whose object references are reused.
            var before = _codec.Encode(original, work);
            if (!before.IsValid)
            {
                return before.Error;
            }

            var after = _codec.Encode(roundTrip, work);
            if (!after.IsValid)
            {
                return after.Error;
            }

            return before.Value.SequenceEqual(after.Value) ? null : new FeatureDiagnostic("MigrationInvariantViolation", "migration.roundTrip");
        }
    }
}
