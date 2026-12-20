using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;

namespace MorakMorak.Infrastructure
{
    public sealed class SavePolicyJsonReader
    {
        private const string IntervalField = "#/requestPolicy/automaticForegroundIntervalSeconds";

        public static FeatureValidationResult<object> ParseReferenceDocument(string text) => ParseDocument(text);

        public FeatureValidationResult<SavePolicyProfile> Parse(string text)
        {
            var parsed = ParseDocument(text);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<SavePolicyProfile>.Failure(parsed.Error);
            }

            try
            {
                var root = Object(parsed.Value, "#");
                // Read the version before interpreting this version's field layout.
                if (Version(root, "profileSchema", "#") != 1)
                {
                    throw new InvalidField("UnsupportedSavePolicySchema", "#/profileSchema");
                }
                Fields(root, "#", "profileSchema", "profileKind", "scope", "references", "encoding", "versions", "requestPolicy",
                    "progressRoot", "types", "objects", "validationRules", "limits", "historyRetention");
                ScalarFields<string>(root, "#", "profileKind", "scope", "progressRoot");
                if ((string)root["profileKind"] != "SavePolicy")
                {
                    throw new InvalidField("InvalidSavePolicy", "#/profileKind");
                }

                CheckReferences(root["references"]);
                CheckEncoding(root["encoding"]);
                const string versionsPath = "#/versions";
                var versions = Object(root["versions"], versionsPath);
                string[] versionFields = { "saveSchema", "numericSchema", "timeSchema", "definitionSchema", "prototypePolicySchema", "identifierPolicyRevision" };
                Fields(versions, versionsPath, versionFields);
                foreach (string name in versionFields)
                {
                    Version(versions, name, versionsPath);
                }

                CheckRequestPolicy(root["requestPolicy"]);
                CheckDeclarations(root["types"], "#/types", "Version", "UIntCount", "PositiveCount", "NonnegativeInt64",
                    "PositiveInt64", "UtcTicks", "OpaqueId", "HashHex", "HashBase64", "SemanticIdentity", "NonBlankString",
                    "GameId", "SlotId", "ResourceId", "AutomationId", "Boolean", "Ratio", "PositiveRatio");
                CheckDeclarations(root["objects"], "#/objects", "Envelope", "Payload", "Provenance", "State",
                    "AutomationState", "Group", "Facts", "AutomationFacts", "Time", "Pending", "PendingContext", "OfflineSpan",
                    "Observation", "Lifecycle", "Capture", "HistoryCheckpoint", "GenerationLink", "Ledger", "Interval",
                    "Boundary", "PolicySource", "DispositionSpan", "SettlementReceipt", "ProductionDelta");
                CheckRules(root["validationRules"]);
                CheckLimits(root["limits"]);
                CheckHistory(root["historyRetention"]);
                return FeatureValidationResult<SavePolicyProfile>.Success(new SavePolicyProfile(root));
            }
            catch (InvalidField error)
            {
                return Failure<SavePolicyProfile>(error.Code, error.Field);
            }
        }

        private static void CheckReferences(object value)
        {
            const string path = "#/references";
            var references = Object(value, path);
            Fields(references, path, "numeric", "time", "identifier", "offline");
            foreach (var entry in references)
            {
                string field = Child(path, entry.Key);
                var reference = Object(entry.Value, field);
                if (entry.Key == "offline")
                {
                    Fields(reference, field, "policySource", "profilePath", "schema");
                    ScalarFields<string>(reference, field, "policySource", "profilePath");
                }
                else
                {
                    Fields(reference, field, "document", "schema");
                    ScalarFields<string>(reference, field, "document");
                }
                Version(reference, "schema", field);
            }
        }

        private static void CheckEncoding(object value)
        {
            const string path = "#/encoding";
            var encoding = Object(value, path);
            string[] strings = { "patternMatch", "charset", "comparison", "objectPropertyOrder", "failureBehavior" };
            string[] flags = { "emitBom", "allowLeadingUtf8Bom", "allowComments", "allowTrailingCommas",
                "allowDuplicateProperties", "allowUnknownProperties", "applyDefaults" };
            ScalarGroup(encoding, path, strings, flags, Array.Empty<string>());
        }

        private static void CheckRequestPolicy(object value)
        {
            const string path = "#/requestPolicy";
            var request = Object(value, path);
            Fields(request, path, "automaticForegroundIntervalSeconds", "automaticRequestsPerEvaluation", "concurrentWritesPerOwner",
                "pendingSaveIntentsPerOwner", "onUnknownOutcome", "fileCommitOrder", "offlinePublicationOrder");
            ScalarFields<long>(request, path, "automaticRequestsPerEvaluation", "concurrentWritesPerOwner", "pendingSaveIntentsPerOwner");
            ScalarFields<string>(request, path, "onUnknownOutcome");
            TextArray(request["fileCommitOrder"], path + "/fileCommitOrder");
            TextArray(request["offlinePublicationOrder"], path + "/offlinePublicationOrder");

            request["automaticForegroundIntervalSeconds"] = ExactRatio(request["automaticForegroundIntervalSeconds"], IntervalField);
        }

        private static void CheckDeclarations(object value, string path, params string[] names)
        {
            var entries = Object(value, path);
            Fields(entries, path, names);
            foreach (var entry in entries)
            {
                string field = Child(path, entry.Key);
                Object(entry.Value, field);
                CheckDescriptor(entry.Value, field);
            }
        }

        // Validate the descriptor grammar only. Reference resolution and rule consistency are separate.
        private static void CheckDescriptor(object value, string path)
        {
            if (value is string reference)
            {
                Text(reference, path);
                return;
            }
            var descriptor = Object(value, path);
            if (descriptor.ContainsKey("type"))
            {
                Fields(descriptor, path, new[] { "type" }, new[] { "constant", "nullable" });
                ScalarFields<string>(descriptor, path, "type");
                if (descriptor.TryGetValue("constant", out object constant) && !(constant is long) && !(constant is bool))
                {
                    throw new InvalidField("InvalidShape", path + "/constant");
                }
                OptionalScalarFields<bool>(descriptor, path, "nullable");
                return;
            }
            switch (Text(Required(descriptor, "kind", path), path + "/kind"))
            {
                case "object":
                    Fields(descriptor, path, new[] { "kind", "additionalProperties", "required", "optional" }, new[] { "invariants" });
                    ScalarFields<bool>(descriptor, path, "additionalProperties");
                    foreach (string name in new[] { "required", "optional" })
                    {
                        string section = Child(path, name);
                        foreach (var field in Object(descriptor[name], section))
                        {
                            CheckDescriptor(field.Value, Child(section, field.Key));
                        }
                    }
                    OptionalTextArray(descriptor, path, "invariants");
                    break;
                case "array":
                    Fields(descriptor, path, new[] { "kind", "items" }, new[] { "maxItems", "order", "unique", "uniqueBy" });
                    CheckDescriptor(descriptor["items"], path + "/items");
                    OptionalScalarFields<long>(descriptor, path, "maxItems");
                    OptionalScalarFields<string>(descriptor, path, "order", "uniqueBy");
                    OptionalScalarFields<bool>(descriptor, path, "unique");
                    break;
                case "refinement":
                    Fields(descriptor, path, "kind", "base", "exclusiveMinimumDecimal");
                    CheckDescriptor(descriptor["base"], path + "/base");
                    ScalarFields<string>(descriptor, path, "exclusiveMinimumDecimal");
                    break;
                case "integer":
                    Fields(descriptor, path, "kind", "minimum", "maximum", "lexicalForm");
                    ScalarFields<long>(descriptor, path, "minimum", "maximum");
                    ScalarFields<string>(descriptor, path, "lexicalForm");
                    break;
                case "boolean":
                    Fields(descriptor, path, "kind");
                    break;
                case "string":
                    CheckStringDescriptor(descriptor, path);
                    break;
                default:
                    throw new InvalidField("InvalidSavePolicy", path + "/kind");
            }
        }

        private static void CheckStringDescriptor(Dictionary<string, object> descriptor, string path)
        {
            string[] strings = { "pattern", "digitLimitRef", "maximumDecimal", "validation", "identifierKind", "contentKind" };
            string[] integers = { "decodedBytes", "encodedCharacters" };
            string[] flags = { "requireCanonicalReencode", "nonBlank", "normalize" };
            string[] lists = { "forbiddenValues", "enum" };
            var optional = new List<string>(strings);
            optional.AddRange(integers);
            optional.AddRange(flags);
            optional.AddRange(lists);
            Fields(descriptor, path, new[] { "kind" }, optional.ToArray());
            OptionalScalarFields<string>(descriptor, path, strings);
            OptionalScalarFields<long>(descriptor, path, integers);
            OptionalScalarFields<bool>(descriptor, path, flags);
            foreach (string name in lists)
            {
                OptionalTextArray(descriptor, path, name);
            }
        }

        private static void CheckLimits(object value)
        {
            const string path = "#/limits";
            var limits = Object(value, path);
            Fields(limits, path, "boundary", "diagnostics", "documentProfiles", "ioJob", "validationJob", "settlementRequest");
            ScalarFields<string>(limits, path, "boundary");
            ScalarGroup(Object(limits["diagnostics"], path + "/diagnostics"), path + "/diagnostics",
                new[] { "progressDocument", "policyDocument", "ioJob", "validationJob" }, Array.Empty<string>(), Array.Empty<string>());

            string profilesPath = path + "/documentProfiles";
            var profiles = Object(limits["documentProfiles"], profilesPath);
            Fields(profiles, profilesPath, "progress", "policy");
            string[] documentLimits = { "maxUtf8Bytes", "maxDecodedUtf16Units", "maxContainerDepth", "maxValueNodes",
                "maxMembersPerObject", "maxItemsPerArray", "maxPropertyNameUtf16Units", "maxStringUtf16Units" };
            foreach (var profile in profiles)
            {
                string field = Child(profilesPath, profile.Key);
                ScalarGroup(Object(profile.Value, field), field, Array.Empty<string>(), Array.Empty<string>(), documentLimits);
            }

            ScalarGroup(Object(limits["ioJob"], path + "/ioJob"), path + "/ioJob", Array.Empty<string>(),
                new[] { "countRepeatedByteTransfers", "reserveConfirmationBeforePublication" },
                new[] { "maxDirectoryEntriesExamined", "maxFilesObserved", "maxReadWriteBytes" });
            ScalarGroup(Object(limits["validationJob"], path + "/validationJob"), path + "/validationJob",
                new[] { "maxNumericPrimitiveOperationsPerBatchRef" },
                new[] { "countRechecksAndNestedOperations", "acceptOnlyCompleteValidation" },
                new[] { "maxStructuralAndReferenceVisits", "maxNumericPrimitiveOperationsAcrossBatches" });
            ScalarGroup(Object(limits["settlementRequest"], path + "/settlementRequest"), path + "/settlementRequest",
                new[] { "maxNumericPrimitiveOperationsRef", "maxSegmentsRef" }, new[] { "resetOnSplitWithinRequest" },
                new[] { "maxPendingSegments" });
        }

        private static void CheckHistory(object value)
        {
            const string path = "#/historyRetention";
            var history = Object(value, path);
            string[] counts = { "maxDetailedIntervals", "maxDetailedReceipts", "maxPriorGenerationLinks",
                "maxRecoveryEvidenceFilesForNewWrites", "retainedCurrentFiles", "retainedPreviousNormalFiles" };
            string[] texts = { "initialRetiredThroughIntervalOrdinal", "fullHistoryAction", "compactionPublication" };
            var names = new List<string>(counts);
            names.AddRange(texts);
            names.Add("diagnostics");
            Fields(history, path, names.ToArray());
            ScalarFields<long>(history, path, counts);
            ScalarFields<string>(history, path, texts);
            DecimalText(history["initialRetiredThroughIntervalOrdinal"], path + "/initialRetiredThroughIntervalOrdinal", false);
            ScalarGroup(Object(history["diagnostics"], path + "/diagnostics"), path + "/diagnostics",
                new[] { "capacity", "summaryConflict", "retiredRequest" }, Array.Empty<string>(), Array.Empty<string>());
        }
    }
}
