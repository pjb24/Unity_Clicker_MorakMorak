using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class SavePolicyValidator
    {
        private const string InvalidPolicy = "InvalidSavePolicy";

        private static readonly string[] FileCommitStages =
        {
            "Seal", "WriteTemporary", "ValidateTemporary", "VerifyExpectedVersions",
            "PublishAtomically", "VerifyCurrentAndBackup", "Report"
        };
        private static readonly string[] OfflinePublicationStages =
        {
            "PreparePrivateCandidate", "ConfirmFileGeneration", "PublishSession", "ExposeReward"
        };

        public FeatureValidationResult<SavePolicyProfile> Validate(SavePolicyProfile profile)
        {
            if (profile == null)
            {
                return FeatureValidationResult<SavePolicyProfile>.Failure(new FeatureDiagnostic("InvalidShape", "#"));
            }

            try
            {
                var fields = profile.Fields;
                if (Read<long>(fields, "#/profileSchema") != 1)
                {
                    FeatureInputReader.Fail("UnsupportedSavePolicySchema", "#/profileSchema");
                }
                RequireValue(fields, "#/profileKind", "SavePolicy");
                ValidateRequestOptions(fields);
                ValidateEncoding(fields);
                ValidateScalarLimits(fields);
                ValidateBudgets(fields);
                ValidateRetentionOptions(fields);
                ValidateSchema(fields);
                ValidateRecoveryRules(fields);
                return FeatureValidationResult<SavePolicyProfile>.Success(profile);
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<SavePolicyProfile>.Failure(error.Diagnostic);
            }
        }

        private static void ValidateRequestOptions(IReadOnlyDictionary<string, object> profile)
        {
            const string path = "#/requestPolicy";
            const string intervalPath = path + "/automaticForegroundIntervalSeconds";
            if (Read<ExactValue>(profile, intervalPath).Numerator.Sign <= 0)
            {
                FeatureInputReader.Fail(InvalidPolicy, intervalPath);
            }
            RequireValue(profile, path + "/automaticRequestsPerEvaluation", 1L);
            RequireValue(profile, path + "/concurrentWritesPerOwner", 1L);
            RequireValue(profile, path + "/pendingSaveIntentsPerOwner", 1L);
            RequireValue(profile, path + "/onUnknownOutcome", "HoldWritesAndReconcile");
            ValidateStageOptions(profile, path + "/fileCommitOrder", FileCommitStages);
            ValidateStageOptions(profile, path + "/offlinePublicationOrder", OfflinePublicationStages);
        }

        private static void ValidateStageOptions(IReadOnlyDictionary<string, object> profile, string path, string[] expected)
        {
            var stages = Read<IReadOnlyList<object>>(profile, path);
            if (stages.Count != expected.Length)
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
            for (int index = 0; index < stages.Count; index++)
            {
                string field = path + "/" + index.ToString(CultureInfo.InvariantCulture);
                string stage = stages[index] as string;
                if (stage == null)
                {
                    FeatureInputReader.Fail("InvalidShape", field);
                }
                if (Array.IndexOf(expected, stage) < 0)
                {
                    FeatureInputReader.Fail(InvalidPolicy, field);
                }
            }
            // Diagnose an unsupported token before checking the order of supported stages.
            for (int index = 0; index < stages.Count; index++)
            {
                if (!Equals(stages[index], expected[index]))
                {
                    FeatureInputReader.Fail(InvalidPolicy, path + "/" + index.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        private static void ValidateEncoding(IReadOnlyDictionary<string, object> profile)
        {
            const string path = "#/encoding";
            RequireValue(profile, path + "/patternMatch", "FullString");
            RequireValue(profile, path + "/charset", "UTF-8");
            RequireValue(profile, path + "/comparison", "Ordinal");
            RequireValue(profile, path + "/objectPropertyOrder", "Irrelevant");
            RequireValue(profile, path + "/allowLeadingUtf8Bom", true);
            foreach (string option in new[] { "emitBom", "allowComments", "allowTrailingCommas",
                "allowDuplicateProperties", "allowUnknownProperties", "applyDefaults" })
            {
                RequireValue(profile, path + "/" + option, false);
            }
        }

        private static void ValidateScalarLimits(IReadOnlyDictionary<string, object> profile)
        {
            const string path = "#/types";
            RequireValue(profile, path + "/Version/minimum", 1L);
            RequireValue(profile, path + "/Version/maximum", (long)int.MaxValue);
            RequireValue(profile, path + "/NonnegativeInt64/maximumDecimal", "9223372036854775807");
            RequireValue(profile, path + "/PositiveInt64/maximumDecimal", "9223372036854775807");
            RequireValue(profile, path + "/UtcTicks/maximumDecimal", "3155378975999999999");
            RequireValue(profile, path + "/PositiveRatio/exclusiveMinimumDecimal", "0");
            RequireValue(profile, path + "/HashBase64/decodedBytes", 32L);
            RequireValue(profile, path + "/HashBase64/encodedCharacters", 44L);
            RequireValue(profile, path + "/HashBase64/requireCanonicalReencode", true);

            // Field-specific structural maxima apply alongside the document-wide limits.
            const string objects = "#/objects";
            RequireValue(profile, objects + "/State/required/automations/maxItems", (long)PrototypePolicyLimits.MaximumAutomations);
            RequireValue(profile, objects + "/AutomationState/required/groups/maxItems", 1L);
            RequireValue(profile, objects + "/Facts/required/automations/maxItems", (long)PrototypePolicyLimits.MaximumAutomations);
            RequireValue(profile, objects + "/Time/required/pending/maxItems", (long)SessionTimeState.MaximumPendingSegments);
            RequireValue(profile, objects + "/Pending/required/productionIds/maxItems", (long)PrototypePolicyLimits.MaximumAutomations);
            RequireValue(profile, objects + "/HistoryCheckpoint/required/automationTotals/maxItems", (long)PrototypePolicyLimits.MaximumAutomations);
            RequireValue(profile, objects + "/Ledger/required/priorGenerations/maxItems", 256L);
            RequireValue(profile, objects + "/Ledger/required/intervals/maxItems", 256L);
            RequireValue(profile, objects + "/Ledger/required/receipts/maxItems", 1024L);
            RequireValue(profile, objects + "/DispositionSpan/required/productionIds/maxItems", (long)PrototypePolicyLimits.MaximumAutomations);
            RequireValue(profile, objects + "/SettlementReceipt/required/automationDeltas/maxItems", (long)PrototypePolicyLimits.MaximumAutomations);
        }

        private static void ValidateBudgets(IReadOnlyDictionary<string, object> profile)
        {
            const string path = "#/limits";
            RequireValue(profile, path + "/boundary", "Inclusive");
            RequireValue(profile, path + "/diagnostics/progressDocument", "SaveInputBudgetExceeded");
            RequireValue(profile, path + "/diagnostics/policyDocument", "PolicyInputBudgetExceeded");
            RequireValue(profile, path + "/diagnostics/ioJob", "SaveIoBudgetExceeded");
            RequireValue(profile, path + "/diagnostics/validationJob", "SaveValidationBudgetExceeded");
            ValidateDocumentLimits(profile, path + "/documentProfiles/progress", SavePolicyDocumentLimits.Progress);
            ValidateDocumentLimits(profile, path + "/documentProfiles/policy", SavePolicyDocumentLimits.Policy);

            const string io = path + "/ioJob";
            BoundedMaximum(profile, io + "/maxDirectoryEntriesExamined", 128);
            BoundedMaximum(profile, io + "/maxFilesObserved", 16);
            BoundedMaximum(profile, io + "/maxReadWriteBytes", 268435456);
            RequireValue(profile, io + "/countRepeatedByteTransfers", true);
            RequireValue(profile, io + "/reserveConfirmationBeforePublication", true);

            const string validation = path + "/validationJob";
            BoundedMaximum(profile, validation + "/maxStructuralAndReferenceVisits", 1048576);
            BoundedMaximum(profile, validation + "/maxNumericPrimitiveOperationsAcrossBatches", 65536);
            RequireValue(profile, validation + "/countRechecksAndNestedOperations", true);
            RequireValue(profile, validation + "/acceptOnlyCompleteValidation", true);

            const string settlement = path + "/settlementRequest";
            RequireValue(profile, settlement + "/maxPendingSegments", (long)SessionTimeState.MaximumPendingSegments);
            RequireValue(profile, settlement + "/resetOnSplitWithinRequest", false);
        }

        private static void ValidateDocumentLimits(IReadOnlyDictionary<string, object> profile, string path, SavePolicyDocumentLimits limits)
        {
            RequireValue(profile, path + "/maxUtf8Bytes", (long)limits.MaxUtf8Bytes);
            RequireValue(profile, path + "/maxDecodedUtf16Units", (long)limits.MaxDecodedUtf16Units);
            RequireValue(profile, path + "/maxContainerDepth", (long)limits.MaxContainerDepth);
            RequireValue(profile, path + "/maxValueNodes", (long)limits.MaxValueNodes);
            RequireValue(profile, path + "/maxMembersPerObject", (long)limits.MaxMembersPerObject);
            RequireValue(profile, path + "/maxItemsPerArray", (long)limits.MaxItemsPerArray);
            RequireValue(profile, path + "/maxPropertyNameUtf16Units", (long)limits.MaxPropertyNameUtf16Units);
            RequireValue(profile, path + "/maxStringUtf16Units", (long)limits.MaxStringUtf16Units);
        }

        private static void ValidateRetentionOptions(IReadOnlyDictionary<string, object> profile)
        {
            const string path = "#/historyRetention";
            BoundedMaximum(profile, path + "/maxDetailedIntervals", 256);
            BoundedMaximum(profile, path + "/maxDetailedReceipts", 1024);
            BoundedMaximum(profile, path + "/maxPriorGenerationLinks", 256);
            BoundedMaximum(profile, path + "/maxRecoveryEvidenceFilesForNewWrites", 8);
            RequireValue(profile, path + "/retainedCurrentFiles", 1L);
            RequireValue(profile, path + "/retainedPreviousNormalFiles", 1L);
            RequireValue(profile, path + "/initialRetiredThroughIntervalOrdinal", "0");
            RequireValue(profile, path + "/fullHistoryAction", "CompactVerifiedFinishedPrefixOrHold");
            RequireValue(profile, path + "/compactionPublication", "SameWholeSaveCommit");
        }


        private static void ValidateSchema(IReadOnlyDictionary<string, object> profile)
        {
            RequireValue(profile, "#/progressRoot", "Envelope");
            const string envelope = "#/objects/Envelope/required";
            const string payload = "#/objects/Payload/required";
            const string provenance = "#/objects/Provenance/required";
            RequireFields(profile, envelope, "saveSchema", "gameId", "slotId", "contentRevision", "numericSchema", "timeSchema", "payload");
            RequireFields(profile, payload, "provenance", "state", "facts", "time", "observation", "lifecycle", "capture", "ledger");
            RequireFields(profile, "#/objects/Envelope/optional");
            RequireFields(profile, "#/objects/Payload/optional");
            RequireValue(profile, envelope + "/gameId", "GameId");
            RequireValue(profile, envelope + "/slotId", "SlotId");
            RequireValue(profile, envelope + "/contentRevision", "Version");
            RequireValue(profile, envelope + "/payload", "Payload");
            RequireValue(profile, payload + "/provenance", "Provenance");
            RequireValue(profile, payload + "/state", "State");
            RequireValue(profile, payload + "/facts", "Facts");
            RequireValue(profile, payload + "/time", "Time");
            RequireValue(profile, payload + "/observation", "Observation");
            RequireValue(profile, payload + "/lifecycle", "Lifecycle");
            RequireValue(profile, payload + "/capture", "Capture");
            RequireValue(profile, payload + "/ledger", "Ledger");

            RequireValue(profile, "#/versions/saveSchema", 1L);
            RequireValue(profile, "#/versions/prototypePolicySchema", 1L);
            ValidateVersionField(profile, envelope, "saveSchema");
            ValidateVersionField(profile, envelope, "numericSchema");
            ValidateVersionField(profile, envelope, "timeSchema");
            ValidateVersionField(profile, provenance, "definitionSchema");
            ValidateVersionField(profile, provenance, "prototypePolicySchema");
            ValidateVersionField(profile, provenance, "identifierPolicyRevision");
            RequireValue(profile, "#/references/numeric/schema", Read<long>(profile, "#/versions/numericSchema"));
            RequireValue(profile, "#/references/time/schema", Read<long>(profile, "#/versions/timeSchema"));
            RequireValue(profile, "#/references/identifier/schema", Read<long>(profile, "#/versions/identifierPolicyRevision"));
            RequireValue(profile, provenance + "/isTestSupport/type", "Boolean");
            RequireValue(profile, provenance + "/isTestSupport/constant", false);
            RequireValue(profile, "#/types/PositiveRatio/base", "Ratio");

            var declarations = new Dictionary<string, KeyValuePair<string, object>>(StringComparer.Ordinal);
            foreach (string section in new[] { "#/types", "#/objects" })
            {
                foreach (var declaration in Read<IReadOnlyDictionary<string, object>>(profile, section))
                {
                    string path = Child(section, declaration.Key);
                    if (declarations.ContainsKey(declaration.Key))
                    {
                        FeatureInputReader.Fail(InvalidPolicy, path);
                    }

                    // All named declarations have a kind; field-level aliases are resolved in the graph.
                    if (!(declaration.Value is IReadOnlyDictionary<string, object> descriptor))
                    {
                        throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", path));
                    }
                    string kind = DescriptorField<string>(descriptor, path, "kind");
                    if (section == "#/objects" && kind != "object")
                    {
                        FeatureInputReader.Fail(InvalidPolicy, path + "/kind");
                    }
                    declarations.Add(declaration.Key, new KeyValuePair<string, object>(path, declaration.Value));
                }
            }

            var resolved = new Dictionary<string, string>(StringComparer.Ordinal);
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            foreach (var declaration in declarations)
            {
                ResolveReference(declaration.Key, declaration.Value.Key, declarations, visiting, resolved);
            }
            ValidateVersionField(profile, "#/types/Ratio/required", "numericSchema");
        }

        private static void ValidateVersionField(IReadOnlyDictionary<string, object> profile, string section, string name)
        {
            long version = Read<long>(profile, "#/versions/" + name);
            if (version < 1 || version > int.MaxValue)
            {
                FeatureInputReader.Fail("InvalidVersion", "#/versions/" + name);
            }
            string path = Child(section, name);
            RequireValue(profile, path + "/type", "Version");
            RequireValue(profile, path + "/constant", version);
        }

        private static void RequireFields(IReadOnlyDictionary<string, object> profile, string path, params string[] names)
        {
            var fields = Read<IReadOnlyDictionary<string, object>>(profile, path);
            foreach (string name in names)
            {
                if (!fields.ContainsKey(name))
                {
                    FeatureInputReader.Fail("MissingField", Child(path, name));
                }
            }
            foreach (string name in fields.Keys)
            {
                if (Array.IndexOf(names, name) < 0)
                {
                    FeatureInputReader.Fail("UnknownField", Child(path, name));
                }
            }
        }

        private static string ResolveReference(string name, string site,
            Dictionary<string, KeyValuePair<string, object>> declarations, HashSet<string> visiting, Dictionary<string, string> resolved)
        {
            if (!declarations.TryGetValue(name, out var declaration) || visiting.Contains(name))
            {
                FeatureInputReader.Fail(InvalidPolicy, site);
            }
            if (resolved.TryGetValue(name, out string kind))
            {
                return kind;
            }
            visiting.Add(name);
            kind = ResolveDescriptor(declaration.Value, declaration.Key, declarations, visiting, resolved);
            visiting.Remove(name);
            resolved.Add(name, kind);
            return kind;
        }

        private static string ResolveDescriptor(object value, string path,
            Dictionary<string, KeyValuePair<string, object>> declarations, HashSet<string> visiting, Dictionary<string, string> resolved)
        {
            if (value is string reference)
            {
                return ResolveReference(reference, path, declarations, visiting, resolved);
            }

            if (!(value is IReadOnlyDictionary<string, object> descriptor))
            {
                throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", path));
            }
            if (descriptor.TryGetValue("type", out object target))
            {
                if (!(target is string typeName))
                {
                    throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", path + "/type"));
                }
                string baseKind = ResolveReference(typeName, path + "/type", declarations, visiting, resolved);
                if (descriptor.TryGetValue("constant", out object constant))
                {
                    if (descriptor.TryGetValue("nullable", out object nullable) && Equals(nullable, true))
                    {
                        FeatureInputReader.Fail(InvalidPolicy, path + "/nullable");
                    }
                    if (!(baseKind == "integer" && constant is long) && !(baseKind == "boolean" && constant is bool))
                    {
                        FeatureInputReader.Fail(InvalidPolicy, path + "/constant");
                    }
                }
                return baseKind;
            }

            string kind = DescriptorField<string>(descriptor, path, "kind");
            switch (kind)
            {
                case "object":
                    if (DescriptorField<bool>(descriptor, path, "additionalProperties"))
                    {
                        FeatureInputReader.Fail(InvalidPolicy, path + "/additionalProperties");
                    }
                    var required = DescriptorField<IReadOnlyDictionary<string, object>>(descriptor, path, "required");
                    var optional = DescriptorField<IReadOnlyDictionary<string, object>>(descriptor, path, "optional");
                    foreach (var field in required)
                    {
                        ResolveDescriptor(field.Value, Child(path + "/required", field.Key), declarations, visiting, resolved);
                    }
                    foreach (var field in optional)
                    {
                        string optionalPath = Child(path + "/optional", field.Key);
                        if (required.ContainsKey(field.Key))
                        {
                            FeatureInputReader.Fail(InvalidPolicy, optionalPath);
                        }
                        ResolveDescriptor(field.Value, optionalPath, declarations, visiting, resolved);
                    }
                    return kind;
                case "array":
                    ResolveDescriptor(DescriptorField<object>(descriptor, path, "items"), path + "/items", declarations, visiting, resolved);
                    return kind;
                case "refinement":
                    return ResolveDescriptor(DescriptorField<object>(descriptor, path, "base"), path + "/base", declarations, visiting, resolved);
                case "integer":
                case "boolean":
                case "string":
                    return kind;
                default:
                    throw new FeatureInputReader.InputError(new FeatureDiagnostic(InvalidPolicy, path + "/kind"));
            }
        }

        private static T DescriptorField<T>(IReadOnlyDictionary<string, object> descriptor, string path, string name)
        {
            if (!descriptor.TryGetValue(name, out object value))
            {
                FeatureInputReader.Fail("MissingField", Child(path, name));
            }
            if (value is T typed)
            {
                return typed;
            }
            throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", Child(path, name)));
        }

        private static string Child(string path, string name)
        {
            return path + "/" + name.Replace("~", "~0").Replace("/", "~1");
        }

        private static void ValidateRecoveryRules(IReadOnlyDictionary<string, object> profile)
        {
            const string ledger = "#/objects/Ledger/required";
            const string checkpoint = "#/objects/HistoryCheckpoint/required";
            RequireValue(profile, ledger + "/checkpoint", "HistoryCheckpoint");
            RequireValue(profile, ledger + "/generationSequence", "PositiveInt64");
            RequireValue(profile, ledger + "/parentGenerationId/type", "OpaqueId");
            RequireValue(profile, ledger + "/parentGenerationId/nullable", true);
            RequireValue(profile, ledger + "/priorGenerations/items", "GenerationLink");
            RequireValue(profile, ledger + "/intervals/items", "Interval");
            RequireValue(profile, ledger + "/receipts/items", "SettlementReceipt");
            RequireValue(profile, checkpoint + "/retiredThroughIntervalOrdinal", "NonnegativeInt64");
            RequireValue(profile, checkpoint + "/consumedOfflineSeconds", "Ratio");
            RequireValue(profile, checkpoint + "/automationTotals/items", "ProductionDelta");
            RequireValue(profile, checkpoint + "/generationAnchor/type", "GenerationLink");
            RequireValue(profile, checkpoint + "/generationAnchor/nullable", true);

            const string history = "#/historyRetention";
            RequireValue(profile, history + "/diagnostics/capacity", "SaveHistoryBudgetExceeded");
            RequireValue(profile, history + "/diagnostics/summaryConflict", "InconsistentSaveHistory");
            RequireValue(profile, history + "/diagnostics/retiredRequest", "RetiredInterval");
            // Recovery must be able to observe C, B and the permitted set of temporary or quarantined evidence together.
            const string evidenceLimit = history + "/maxRecoveryEvidenceFilesForNewWrites";
            long retainedFiles = Read<long>(profile, history + "/retainedCurrentFiles") +
                Read<long>(profile, history + "/retainedPreviousNormalFiles") + Read<long>(profile, evidenceLimit);
            if (retainedFiles > Read<long>(profile, "#/limits/ioJob/maxFilesObserved"))
            {
                FeatureInputReader.Fail(InvalidPolicy, evidenceLimit);
            }

            ValidateRuleDeclarations(profile);
        }

        private static void ValidateRuleDeclarations(IReadOnlyDictionary<string, object> profile)
        {
            var expected = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "SaveOwner", "SaveOwnerMismatch" },
                { "SourceIdentity", "CompatibilityReviewRequired" },
                { "CaptureContext", "InconsistentSaveCapture" },
                { "StateFacts", "InconsistentGameState" },
                { "ProductionFacts", "InconsistentGameState" },
                { "TimeAxes", "InconsistentGameTime" },
                { "PendingPrefix", "InvalidTimeSequence" },
                { "UtcStatusPair", "InvalidSaveProvenance" },
                { "GenerationAncestry", "CompatibilityReviewRequired" },
                { "OriginalInterval", "CompatibilityReviewRequired" },
                { "MeasuredPartition", "InvalidOfflineAllocation" },
                { "ApprovedCursor", "InvalidOfflineAllocation" },
                { "HistoryCheckpoint", "InconsistentSaveHistory" },
                { "RetainedGenerationChain", "InconsistentSaveHistory" },
                { "OfflineQueueMapping", "OutOfOrder" }
            };
            const string path = "#/validationRules";
            var rules = Read<IReadOnlyList<object>>(profile, path);
            for (int index = 0; index < rules.Count; index++)
            {
                string field = path + "/" + index.ToString(CultureInfo.InvariantCulture);
                if (!(rules[index] is IReadOnlyDictionary<string, object> rule))
                {
                    throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", field));
                }
                string id = DescriptorField<string>(rule, field, "id");
                if (!expected.TryGetValue(id, out string diagnostic))
                {
                    FeatureInputReader.Fail(InvalidPolicy, field + "/id");
                }
                expected.Remove(id);
                if (DescriptorField<string>(rule, field, "diagnostic") != diagnostic)
                {
                    FeatureInputReader.Fail(InvalidPolicy, field + "/diagnostic");
                }
            }
            if (expected.Count != 0)
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
        }

        private static void BoundedMaximum(IReadOnlyDictionary<string, object> profile, string path, long maximum)
        {
            long value = Read<long>(profile, path);
            if (value < 1 || value > maximum)
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
        }

        private static void RequireValue<T>(IReadOnlyDictionary<string, object> profile, string path, T expected)
        {
            if (!EqualityComparer<T>.Default.Equals(Read<T>(profile, path), expected))
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
        }

        private static T Read<T>(IReadOnlyDictionary<string, object> profile, string path)
        {
            object value = profile;
            string[] segments = path.Split('/');
            string field = "#";
            for (int index = 1; index < segments.Length; index++)
            {
                if (!(value is IReadOnlyDictionary<string, object> parent))
                {
                    throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", field));
                }
                field += "/" + segments[index];
                if (!parent.TryGetValue(segments[index], out value))
                {
                    FeatureInputReader.Fail("MissingField", field);
                }
            }
            if (value is T typed)
            {
                return typed;
            }
            throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", path));
        }
    }
}
