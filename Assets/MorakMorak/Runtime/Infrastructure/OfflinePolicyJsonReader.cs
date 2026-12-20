using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;

namespace MorakMorak.Infrastructure
{
    public sealed class OfflinePolicyJsonReader : IOfflinePolicyCodec
    {
        private const string InvalidPolicy = "InvalidOfflinePolicy";

        public FeatureValidationResult<OfflinePolicyProfile> Parse(string text)
        {
            var parsed = ParseDocument(text);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<OfflinePolicyProfile>.Failure(parsed.Error);
            }

            try
            {
                var root = Object(parsed.Value, "#");
                if (Version(root, "offlinePolicySchema", "#") != 1)
                {
                    throw new InvalidField("UnsupportedOfflinePolicySchema", "#/offlinePolicySchema");
                }
                Fields(root, "#", "offlinePolicySchema", "profileKind", "references", "configuration", "settlement", "limits",
                    "timeProfileCap", "encoding", "sourceBinding", "dispositions", "boundarySemantics", "mutablePolicyFields", "validationRules");
                if (Text(root["profileKind"], "#/profileKind") != "OfflinePolicy")
                {
                    throw new InvalidField(InvalidPolicy, "#/profileKind");
                }

                CheckReferences(root["references"]);
                CheckConfiguration(root["configuration"]);
                CheckSettlement(root["settlement"]);
                TextObject(root["limits"], "#/limits", "policyInputRef", "validationJobRef", "settlementRequestRef");
                CheckSharedTimeCap(root["timeProfileCap"]);
                CheckEncoding(root["encoding"]);
                CheckSourceBinding(root["sourceBinding"]);
                CheckDispositions(root["dispositions"]);
                CheckBoundarySemantics(root["boundarySemantics"]);
                CheckMutableFields(root["mutablePolicyFields"]);
                CheckRules(root["validationRules"]);
                return FeatureValidationResult<OfflinePolicyProfile>.Success(new OfflinePolicyProfile(root));
            }
            catch (InvalidField error)
            {
                return Failure<OfflinePolicyProfile>(error.Code, error.Field);
            }
        }

        private static void CheckReferences(object value)
        {
            const string path = "#/references";
            var references = Object(value, path);
            Fields(references, path, "numeric", "time", "identifier", "save", "featureGraph");
            foreach (var entry in references)
            {
                string field = Child(path, entry.Key);
                var reference = Object(entry.Value, field);
                if (entry.Key == "save")
                {
                    Fields(reference, field, "path", "profileSchema", "saveSchema");
                    Version(reference, "profileSchema", field);
                    Version(reference, "saveSchema", field);
                }
                else
                {
                    Fields(reference, field, "path", "schema");
                    Version(reference, "schema", field);
                }
                ScalarFields<string>(reference, field, "path");
            }
        }

        private static void CheckConfiguration(object value)
        {
            const string path = "#/configuration";
            var configuration = Object(value, path);
            Fields(configuration, path, "featureId", "initialProductRequest", "missingFeatureRequest", "directRequirements",
                "transitiveRequirements", "productionOwnerFeatureId", "productionItemKind", "requireHistoricalAndCurrentAvailability");
            ScalarFields<string>(configuration, path, "featureId", "productionOwnerFeatureId", "productionItemKind");
            ScalarFields<bool>(configuration, path, "requireHistoricalAndCurrentAvailability");
            foreach (string request in new[] { "initialProductRequest", "missingFeatureRequest" })
            {
                string field = Child(path, request);
                ScalarGroup(Object(configuration[request], field), field, new[] { "source" }, new[] { "requested" }, Array.Empty<string>());
            }
            const string requirements = path + "/directRequirements";
            var entries = ArrayValue(configuration["directRequirements"], requirements);
            for (int index = 0; index < entries.Length; index++)
            {
                TextObject(entries[index], Item(requirements, index), "featureId", "kind");
            }
            TextArray(configuration["transitiveRequirements"], path + "/transitiveRequirements");
        }

        private static void CheckSettlement(object value)
        {
            const string path = "#/settlement";
            var settlement = Object(value, path);
            Fields(settlement, path, "rate", "rateApplication", "cap", "capScope", "allocationOrder", "activePlayDelta",
                "simulationDelta", "effectOrder");
            ScalarFields<string>(settlement, path, "rateApplication", "capScope", "allocationOrder", "simulationDelta");
            TextArray(settlement["effectOrder"], path + "/effectOrder");
            settlement["rate"] = ExactRatio(settlement["rate"], path + "/rate");
            settlement["activePlayDelta"] = ExactRatio(settlement["activePlayDelta"], path + "/activePlayDelta");

            const string capPath = path + "/cap";
            var cap = Object(settlement["cap"], capPath);
            string mode = Text(Required(cap, "mode", capPath), capPath + "/mode");
            switch (mode)
            {
                case "Finite":
                    Fields(cap, capPath, "mode", "seconds");
                    cap["seconds"] = ExactRatio(cap["seconds"], capPath + "/seconds");
                    break;
                case "Unlimited":
                    Fields(cap, capPath, "mode");
                    break;
                default:
                    throw new InvalidField(InvalidPolicy, capPath + "/mode");
            }
        }

        private static void CheckSharedTimeCap(object value)
        {
            const string path = "#/timeProfileCap";
            var cap = Object(value, path);
            Fields(cap, path, "field", "expectedValue", "meaning", "effectiveSource");
            ScalarFields<string>(cap, path, "field", "meaning", "effectiveSource");
            RequireNull(cap["expectedValue"], path + "/expectedValue");
        }

        private static void CheckEncoding(object value)
        {
            const string path = "#/encoding";
            ScalarGroup(Object(value, path), path, new[] { "patternMatch", "charset", "comparison", "exactRatioRef" },
                new[] { "emitBom", "allowLeadingUtf8Bom", "allowComments", "allowTrailingCommas",
                    "allowDuplicateProperties", "allowUnknownProperties", "applyDefaults" }, Array.Empty<string>());
        }

        private static void CheckSourceBinding(object value)
        {
            const string path = "#/sourceBinding";
            var source = Object(value, path);
            Fields(source, path, "saveObject", "schemaField", "versionField", "versionEncoding", "ownerFields", "unresolved");
            ScalarFields<string>(source, path, "saveObject", "schemaField", "versionField", "versionEncoding", "unresolved");
            TextArray(source["ownerFields"], path + "/ownerFields");
        }

        private static void CheckDispositions(object value)
        {
            const string path = "#/dispositions";
            var dispositions = Object(value, path);
            Fields(dispositions, path, "approved", "excluded", "held", "excludedReasons", "heldReasons", "reasonEncoding", "processingFailure");
            ScalarFields<string>(dispositions, path, "approved", "excluded", "held", "reasonEncoding", "processingFailure");
            TextArray(dispositions["excludedReasons"], path + "/excludedReasons");
            TextArray(dispositions["heldReasons"], path + "/heldReasons");
        }

        private static void CheckBoundarySemantics(object value)
        {
            const string path = "#/boundarySemantics";
            var semantics = Object(value, path);
            Fields(semantics, path, "saveObject", "open", "unmeasured", "equal", "rollback", "forward");
            ScalarFields<string>(semantics, path, "saveObject");

            const string openPath = path + "/open";
            var open = Object(semantics["open"], openPath);
            Fields(open, openPath, "end", "rawDuration", "spans");
            RequireNull(open["end"], openPath + "/end");
            RequireNull(open["rawDuration"], openPath + "/rawDuration");
            RequireEmpty(open["spans"], openPath + "/spans");

            const string unmeasuredPath = path + "/unmeasured";
            var unmeasured = Object(semantics["unmeasured"], unmeasuredPath);
            Fields(unmeasured, unmeasuredPath, "rawDuration", "spans", "requireDiagnostic");
            RequireNull(unmeasured["rawDuration"], unmeasuredPath + "/rawDuration");
            RequireEmpty(unmeasured["spans"], unmeasuredPath + "/spans");
            ScalarFields<bool>(unmeasured, unmeasuredPath, "requireDiagnostic");

            foreach (string name in new[] { "equal", "rollback" })
            {
                string field = Child(path, name);
                var measured = Object(semantics[name], field);
                Fields(measured, field, "rawDuration", "diagnostic", "spans");
                measured["rawDuration"] = ExactRatio(measured["rawDuration"], field + "/rawDuration");
                RequireEmpty(measured["spans"], field + "/spans");
                if (name == "equal")
                {
                    RequireNull(measured["diagnostic"], field + "/diagnostic");
                }
                else
                {
                    ScalarFields<string>(measured, field, "diagnostic");
                }
            }

            const string forwardPath = path + "/forward";
            var forward = Object(semantics["forward"], forwardPath);
            Fields(forward, forwardPath, "exactTickDifference", "truncateRawGap");
            ScalarFields<bool>(forward, forwardPath, "exactTickDifference", "truncateRawGap");
        }

        private static void CheckMutableFields(object value)
        {
            const string path = "#/mutablePolicyFields";
            var mutable = Object(value, path);
            Fields(mutable, path, "rate", "cap");
            TextObject(mutable["rate"], path + "/rate", "type");

            const string capPath = path + "/cap";
            var cap = Object(mutable["cap"], capPath);
            Fields(cap, capPath, "kind", "additionalProperties", "tag", "variants");
            ScalarFields<string>(cap, capPath, "kind", "tag");
            ScalarFields<bool>(cap, capPath, "additionalProperties");
            const string variantsPath = capPath + "/variants";
            var variants = Object(cap["variants"], variantsPath);
            Fields(variants, variantsPath, "Finite", "Unlimited");
            foreach (var variant in variants)
            {
                string field = Child(variantsPath, variant.Key);
                var shape = Object(variant.Value, field);
                Fields(shape, field, "required");
                string requiredPath = field + "/required";
                var required = Object(shape["required"], requiredPath);
                if (variant.Key == "Finite")
                {
                    Fields(required, requiredPath, "mode", "seconds");
                    TextObject(required["seconds"], requiredPath + "/seconds", "type");
                }
                else
                {
                    Fields(required, requiredPath, "mode");
                }

                string modePath = requiredPath + "/mode";
                var mode = Object(required["mode"], modePath);
                Fields(mode, modePath, "kind", "enum");
                ScalarFields<string>(mode, modePath, "kind");
                TextArray(mode["enum"], modePath + "/enum");
            }
        }

        private static void TextObject(object value, string path, params string[] names)
        {
            var fields = Object(value, path);
            Fields(fields, path, names);
            ScalarFields<string>(fields, path, names);
        }

        private static void RequireNull(object value, string path)
        {
            if (value != null)
            {
                throw new InvalidField("InvalidShape", path);
            }
        }

        private static void RequireEmpty(object value, string path)
        {
            if (ArrayValue(value, path).Length != 0)
            {
                throw new InvalidField("InvalidShape", path);
            }
        }
    }
}
