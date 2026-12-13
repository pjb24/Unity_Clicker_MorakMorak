using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class OfflinePolicyValidator
    {
        private const string InvalidPolicy = "InvalidOfflinePolicy";

        public FeatureValidationResult<OfflinePolicyProfile> Validate(OfflinePolicyProfile profile)
        {
            if (profile == null)
            {
                return FeatureValidationResult<OfflinePolicyProfile>.Failure(new FeatureDiagnostic("InvalidShape", "#"));
            }

            try
            {
                var fields = profile.Fields;
                if (Read<long>(fields, "#/offlinePolicySchema") != 1)
                {
                    FeatureInputReader.Fail("UnsupportedOfflinePolicySchema", "#/offlinePolicySchema");
                }
                RequireValue(fields, "#/profileKind", "OfflinePolicy");
                ValidateSettlement(fields);
                ValidateAdmission(fields);
                ValidateBoundarySemantics(fields);
                ValidateDispositions(fields);
                ValidateDeclarations(fields);
                ValidateRuleIndex(fields);
                return FeatureValidationResult<OfflinePolicyProfile>.Success(profile);
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<OfflinePolicyProfile>.Failure(error.Diagnostic);
            }
        }

        private static void ValidateSettlement(IReadOnlyDictionary<string, object> fields)
        {
            const string path = "#/settlement";
            RequireNonnegative(Read<ExactValue>(fields, path + "/rate"), path + "/rate");
            RequireValue(fields, path + "/rateApplication", "CompletedCycleResourcePayout");

            const string capPath = path + "/cap";
            const string secondsPath = capPath + "/seconds";
            var cap = Read<IReadOnlyDictionary<string, object>>(fields, capPath);
            string mode = Read<string>(fields, capPath + "/mode");
            switch (mode)
            {
                case "Finite":
                    RequireNonnegative(Read<ExactValue>(fields, secondsPath), secondsPath);
                    break;
                case "Unlimited":
                    if (cap.ContainsKey("seconds"))
                    {
                        FeatureInputReader.Fail("UnknownField", secondsPath);
                    }
                    break;
                default:
                    FeatureInputReader.Fail(InvalidPolicy, capPath + "/mode");
                    break;
            }

            foreach (string key in cap.Keys)
            {
                if (key != "mode" && key != "seconds")
                {
                    FeatureInputReader.Fail("UnknownField", capPath + "/" + key.Replace("~", "~0").Replace("/", "~1"));
                }
            }

            RequireValue(fields, path + "/capScope", "OriginalAbsenceInterval");
            RequireValue(fields, path + "/allocationOrder", "EarliestEligibleFirst");
            RequireValue(fields, path + "/activePlayDelta", ExactValue.Zero);
            RequireValue(fields, path + "/simulationDelta", "ApprovedConsumedDuration");
            RequireList(fields, path + "/effectOrder", true, "Expire", "Production", "Input");

            const string time = "#/timeProfileCap";
            RequireValue(fields, time + "/field", "offlineRewardCapSeconds");
            RequireNull(fields, time + "/expectedValue");
            RequireValue(fields, time + "/meaning", "NoCapDecisionInSharedTimeProfile");
            RequireValue(fields, time + "/effectiveSource", "settlement.cap");
        }

        private static void ValidateAdmission(IReadOnlyDictionary<string, object> fields)
        {
            const string path = "#/configuration";
            RequireValue(fields, path + "/initialProductRequest/source", "Explicit");
            RequireValue(fields, path + "/initialProductRequest/requested", true);
            RequireValue(fields, path + "/missingFeatureRequest/source", "Default");
            RequireValue(fields, path + "/missingFeatureRequest/requested", false);
            RequireValue(fields, path + "/productionItemKind", "automation");
            RequireValue(fields, path + "/requireHistoricalAndCurrentAvailability", true);
            RequireValue(fields, "#/sourceBinding/unresolved", "Hold");
            RequireValue(fields, "#/sourceBinding/versionEncoding", "CanonicalBase64OfSha256OverOriginalProfileBytes");
        }

        private static void ValidateBoundarySemantics(IReadOnlyDictionary<string, object> fields)
        {
            const string path = "#/boundarySemantics";
            RequireNull(fields, path + "/open/end");
            RequireNull(fields, path + "/open/rawDuration");
            RequireNull(fields, path + "/unmeasured/rawDuration");
            RequireValue(fields, path + "/unmeasured/requireDiagnostic", true);
            RequireValue(fields, path + "/equal/rawDuration", ExactValue.Zero);
            RequireNull(fields, path + "/equal/diagnostic");
            RequireValue(fields, path + "/rollback/rawDuration", ExactValue.Zero);
            RequireValue(fields, path + "/rollback/diagnostic", "ClockRollback");
            foreach (string boundary in new[] { "open", "unmeasured", "equal", "rollback" })
            {
                RequireList(fields, path + "/" + boundary + "/spans", true);
            }
            RequireValue(fields, path + "/forward/exactTickDifference", true);
            RequireValue(fields, path + "/forward/truncateRawGap", false);
        }

        private static void ValidateDispositions(IReadOnlyDictionary<string, object> fields)
        {
            const string path = "#/dispositions";
            RequireValue(fields, path + "/approved", "Approved");
            RequireValue(fields, path + "/excluded", "Excluded");
            RequireValue(fields, path + "/held", "Held");
            RequireList(fields, path + "/excludedReasons", false, "GameplayPauseExcluded", "HistoricalPolicyBlocked", "CapExceeded");
            RequireList(fields, path + "/heldReasons", false, "CompatibilityReviewRequired", "CurrentAvailabilityBlocked",
                "UnresolvedEarlierRange", "OutcomeUnknown");
            RequireValue(fields, path + "/reasonEncoding", "PreserveNonBlankDiagnostic");
            RequireValue(fields, path + "/processingFailure", "PreserveApprovedAndUnconsumed");
        }

        private static void ValidateDeclarations(IReadOnlyDictionary<string, object> fields)
        {
            const string path = "#/encoding";
            RequireValue(fields, path + "/patternMatch", "FullString");
            RequireValue(fields, path + "/charset", "UTF-8");
            RequireValue(fields, path + "/comparison", "Ordinal");
            RequireValue(fields, path + "/allowLeadingUtf8Bom", true);
            foreach (string field in new[] { "emitBom", "allowComments", "allowTrailingCommas",
                "allowDuplicateProperties", "allowUnknownProperties", "applyDefaults" })
            {
                RequireValue(fields, path + "/" + field, false);
            }

            const string mutable = "#/mutablePolicyFields";
            RequireValue(fields, mutable + "/rate/type", "ExactNonnegativeRatio");
            const string cap = mutable + "/cap";
            RequireValue(fields, cap + "/kind", "discriminatedObject");
            RequireValue(fields, cap + "/tag", "mode");
            RequireValue(fields, cap + "/additionalProperties", false);
            const string finite = cap + "/variants/Finite/required";
            const string unlimited = cap + "/variants/Unlimited/required";
            RequireValue(fields, finite + "/seconds/type", "ExactNonnegativeRatio");
            if (Read<IReadOnlyDictionary<string, object>>(fields, unlimited).ContainsKey("seconds"))
            {
                FeatureInputReader.Fail("UnknownField", unlimited + "/seconds");
            }
            RequireValue(fields, finite + "/mode/kind", "string");
            RequireValue(fields, unlimited + "/mode/kind", "string");
            RequireList(fields, finite + "/mode/enum", true, "Finite");
            RequireList(fields, unlimited + "/mode/enum", true, "Unlimited");
        }

        private static void RequireNonnegative(ExactValue value, string path)
        {
            if (value.Numerator.Sign < 0)
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
        }

        private static void ValidateRuleIndex(IReadOnlyDictionary<string, object> fields)
        {
            const string path = "#/validationRules";
            var expected = new Dictionary<string, (string Scope, string Diagnostic)>(StringComparer.Ordinal)
            {
                { "StrictProfile", ("OfflinePolicy", InvalidPolicy) },
                { "GraphAdmission", ("configuration", "FeatureUnavailable") },
                { "ExactRate", ("settlement.rate", InvalidPolicy) },
                { "ExplicitCap", ("settlement.cap", InvalidPolicy) },
                { "SourceVersion", ("SavePolicy.PolicySource", "CompatibilityReviewRequired") },
                { "MeasuredUtc", ("SavePolicy.Interval", "InvalidOfflineAllocation") },
                { "DisjointPartition", ("SavePolicy.Interval.spans", "InvalidOfflineAllocation") },
                { "OncePerAbsenceCap", ("SavePolicy.Interval.spans", "InvalidOfflineAllocation") },
                { "PayoutAndAxes", ("settlement+SavePolicy.SettlementReceipt", "InvalidOfflineAllocation") },
                { "Consumption", ("SavePolicy.Ledger+Pending", "OutOfOrder") }
            };
            var rules = Read<IReadOnlyList<object>>(fields, path);
            if (rules.Count != expected.Count)
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }

            // Rule descriptions remain documentation. Bind each declared rule to its scope and diagnostic.
            for (int index = 0; index < rules.Count; index++)
            {
                string field = path + "/" + index.ToString(CultureInfo.InvariantCulture);
                var rule = rules[index] as IReadOnlyDictionary<string, object>;
                if (rule == null)
                {
                    FeatureInputReader.Fail("InvalidShape", field);
                }
                string id = RuleText(rule, "id", field);
                if (!expected.TryGetValue(id, out var binding))
                {
                    FeatureInputReader.Fail(InvalidPolicy, field + "/id");
                }
                RequireRuleText(rule, "scope", field, binding.Scope);
                RequireRuleText(rule, "diagnostic", field, binding.Diagnostic);
                RuleText(rule, "rule", field);
                expected.Remove(id);
            }
        }

        private static string RuleText(IReadOnlyDictionary<string, object> rule, string key, string field)
        {
            string path = field + "/" + key;
            if (!rule.TryGetValue(key, out object value))
            {
                FeatureInputReader.Fail("MissingField", path);
            }
            string text = value as string;
            if (string.IsNullOrWhiteSpace(text))
            {
                FeatureInputReader.Fail("InvalidShape", path);
            }
            return text;
        }

        private static void RequireRuleText(IReadOnlyDictionary<string, object> rule, string key, string field, string expected)
        {
            if (RuleText(rule, key, field) != expected)
            {
                FeatureInputReader.Fail(InvalidPolicy, field + "/" + key);
            }
        }

        private static void RequireList(IReadOnlyDictionary<string, object> fields, string path, bool ordered, params string[] expected)
        {
            var actual = Read<IReadOnlyList<object>>(fields, path);
            if (actual.Count != expected.Length)
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
            var remaining = ordered ? null : new HashSet<string>(expected, StringComparer.Ordinal);
            for (int index = 0; index < actual.Count; index++)
            {
                string field = path + "/" + index.ToString(CultureInfo.InvariantCulture);
                string item = actual[index] as string;
                if (item == null)
                {
                    FeatureInputReader.Fail("InvalidShape", field);
                }
                if (ordered ? item != expected[index] : !remaining.Remove(item))
                {
                    FeatureInputReader.Fail(InvalidPolicy, field);
                }
            }
        }

        private static void RequireValue<T>(IReadOnlyDictionary<string, object> fields, string path, T expected)
        {
            if (!EqualityComparer<T>.Default.Equals(Read<T>(fields, path), expected))
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
        }

        private static void RequireNull(IReadOnlyDictionary<string, object> fields, string path)
        {
            if (Find(fields, path) != null)
            {
                FeatureInputReader.Fail(InvalidPolicy, path);
            }
        }

        private static T Read<T>(IReadOnlyDictionary<string, object> fields, string path)
        {
            if (Find(fields, path) is T value)
            {
                return value;
            }
            throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", path));
        }

        private static object Find(IReadOnlyDictionary<string, object> fields, string path)
        {
            object value = fields;
            var segments = path.Split('/');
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
            return value;
        }
    }
}
