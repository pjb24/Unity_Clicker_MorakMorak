using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // The caller supplies the policy documents and graph from the same verified input set.
    public sealed class SaveOfflinePolicyValidator
    {
        private const string SaveError = "InvalidSavePolicy";
        private const string OfflineError = "InvalidOfflinePolicy";
        private const string FeatureError = "FeatureUnavailable";

        public FeatureValidationResult<OfflinePolicyProfile> Validate(SavePolicyProfile save, OfflinePolicyProfile offline,
            object numeric, object time, object identifier, object featureGraph)
        {
            var saveResult = new SavePolicyValidator().Validate(save);
            if (!saveResult.IsValid)
            {
                return FeatureValidationResult<OfflinePolicyProfile>.Failure(saveResult.Error);
            }

            var offlineResult = new OfflinePolicyValidator().Validate(offline);
            if (!offlineResult.IsValid)
            {
                return offlineResult;
            }

            try
            {
                ValidateReferences(save.Fields, offline.Fields, numeric, time, identifier, featureGraph);
                ValidateSharedRules(save.Fields, offline.Fields, numeric, time, identifier);
                ValidateStorageLinks(save.Fields, offline.Fields);
                ValidateGraph(offline.Fields, identifier, featureGraph);
                return offlineResult;
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<OfflinePolicyProfile>.Failure(error.Diagnostic);
            }
        }

        private static void ValidateReferences(object save, object offline, object numeric, object time, object identifier, object graph)
        {
            long numericSchema = Read<long>(numeric, "numeric/numericSchema");
            long timeSchema = Read<long>(time, "time/timeSchema");
            Expect(numeric, "numeric/numericSchema", 1L, OfflineError);
            Expect(time, "time/timeSchema", 1L, OfflineError);
            long identifierSchema = Read<long>(identifier, "identifier/identifierPolicySchema");

            CompareReference(save, offline, "numeric", "NUMERIC_POLICY.json", numericSchema, "numericSchema");
            CompareReference(save, offline, "time", "TIME_POLICY.json", timeSchema, "timeSchema");
            CompareReference(save, offline, "identifier", "IDENTIFIER_POLICY.json", identifierSchema, "identifierPolicyRevision");

            Expect(save, "#/references/offline/profilePath", "OFFLINE_POLICY.json", SaveError);
            Expect(save, "#/references/offline/policySource", "../03_Features/OfflineProduction.md", SaveError);
            Expect(save, "#/references/offline/schema", Read<long>(offline, "#/offlinePolicySchema"), SaveError);
            Expect(save, "#/versions/saveSchema", Read<long>(identifier, "identifier/saveSchema"), SaveError);
            Expect(save, "#/versions/definitionSchema", Read<long>(identifier, "identifier/definitionSchema"), SaveError);
            Expect(identifier, "identifier/numericSchema", numericSchema, SaveError);
            Expect(identifier, "identifier/timeSchema", timeSchema, SaveError);

            Expect(offline, "#/references/save/path", "SAVE_POLICY.json", OfflineError);
            Expect(offline, "#/references/save/profileSchema", Read<long>(save, "#/profileSchema"), OfflineError);
            Expect(offline, "#/references/save/saveSchema", Read<long>(save, "#/versions/saveSchema"), OfflineError);
            Expect(offline, "#/references/featureGraph/path", "../../Assets/MorakMorak/Configuration/FeatureDependencies.json", OfflineError);
            Expect(offline, "#/references/featureGraph/schema", Read<long>(graph, "graph/graphSchema"), OfflineError);
        }

        private static void CompareReference(object save, object offline, string name, string document, long schema, string version)
        {
            string path = "#/references/" + name;
            Expect(save, path + "/document", document, SaveError);
            Expect(save, path + "/schema", schema, SaveError);
            Expect(save, "#/versions/" + version, schema, SaveError);
            Expect(offline, path + "/path", document, OfflineError);
            Expect(offline, path + "/schema", schema, OfflineError);
        }

        private static void ValidateSharedRules(object save, object offline, object numeric, object time, object identifier)
        {
            Expect(numeric, "numeric/representation", "ReducedBigIntegerRational", OfflineError);
            Expect(numeric, "numeric/canonicalZero/numerator", "0", OfflineError);
            Expect(numeric, "numeric/canonicalZero/denominator", "1", OfflineError);
            Expect(numeric, "numeric/amountAllowsNegative", false, OfflineError);
            Expect(numeric, "numeric/discardSmallProduction", false, OfflineError);
            Expect(numeric, "numeric/arithmeticTolerance", "0", OfflineError);
            Expect(numeric, "numeric/maxCanonicalDigits", (long)ExactValue.MaximumDigits, SaveError);
            Expect(numeric, "numeric/maxIntermediateDigits", (long)ExactValue.MaximumTemporaryDigits, SaveError);
            Expect(numeric, "numeric/maxPrimitiveOperations", (long)NumericBudget.MaximumOperations, SaveError);
            Expect(time, "time/maxSegmentsPerBatch", (long)TimePolicy.MaximumSegments, SaveError);
            Expect(time, "time/durationRepresentation", "ExactNonNegativeRationalSeconds", OfflineError);
            Expect(time, "time/utcTicksPerSecond", "10000000", OfflineError);
            Expect(time, "time/utcTickMinimum", "0", OfflineError);
            Expect(time, "time/utcTickMaximum", Read<string>(save, "#/types/UtcTicks/maximumDecimal"), OfflineError);
            Expect(time, "time/rollback", "ZeroWithClockRollbackDiagnosticAndReanchor", OfflineError);
            Expect(time, "time/discardUnprocessedElapsed", false, OfflineError);
            if (At(time, "time/offlineRewardCapSeconds") != null)
            {
                FeatureInputReader.Fail(OfflineError, "#/timeProfileCap/field");
            }

            var order = Read<IReadOnlyList<object>>(time, "time/sameTimeOrder");
            MatchList(offline, "#/settlement/effectOrder", order);
            MatchList(time, "time/clockDomains", new object[] { "ActivePlay", "Simulation" });
            Expect(identifier, "identifier/comparison", "Ordinal", SaveError);
            Expect(identifier, "identifier/silentNormalization", false, SaveError);
            Expect(identifier, "identifier/saveKeyPattern", "saves/<gameId>/<slotId>/progress.json", SaveError);

            const string batch = "#/limits/validationJob/maxNumericPrimitiveOperationsPerBatchRef";
            const string total = "#/limits/validationJob/maxNumericPrimitiveOperationsAcrossBatches";
            const string numericRef = "NUMERIC_POLICY.json#/maxPrimitiveOperations";
            Expect(save, batch, numericRef, SaveError);
            if (Read<long>(save, total) < Read<long>(numeric, "numeric/maxPrimitiveOperations"))
            {
                FeatureInputReader.Fail(SaveError, total);
            }
            Expect(save, "#/limits/settlementRequest/maxNumericPrimitiveOperationsRef", numericRef, SaveError);
            Expect(save, "#/limits/settlementRequest/maxSegmentsRef", "TIME_POLICY.json#/maxSegmentsPerBatch", SaveError);
            Expect(save, "#/types/UIntCount/digitLimitRef", "NUMERIC_POLICY.json#/maxCanonicalDigits", SaveError);
            Expect(save, "#/types/PositiveCount/digitLimitRef", "NUMERIC_POLICY.json#/maxCanonicalDigits", SaveError);
        }

        private static void ValidateStorageLinks(object save, object offline)
        {
            Expect(offline, "#/limits/policyInputRef", "SAVE_POLICY.json#/limits/documentProfiles/policy", OfflineError);
            Expect(offline, "#/limits/validationJobRef", "SAVE_POLICY.json#/limits/validationJob", OfflineError);
            Expect(offline, "#/limits/settlementRequestRef", "SAVE_POLICY.json#/limits/settlementRequest", OfflineError);
            Expect(offline, "#/encoding/exactRatioRef", "SAVE_POLICY.json#/types/Ratio", OfflineError);
            Expect(save, "#/types/Ratio/required/numerator", "UIntCount", SaveError);
            Expect(save, "#/types/Ratio/required/denominator", "PositiveCount", SaveError);
            MatchList(save, "#/types/Ratio/invariants", new object[] { "ReducedFraction", "CanonicalZero" }, SaveError);

            Expect(offline, "#/sourceBinding/saveObject", "PolicySource", OfflineError);
            Expect(offline, "#/sourceBinding/schemaField", "offlinePolicySchema", OfflineError);
            Expect(offline, "#/sourceBinding/versionField", "offlinePolicyVersion", OfflineError);
            MatchList(offline, "#/sourceBinding/ownerFields", new object[] { "definitionIdentity", "supportIdentity" });
            const string source = "#/objects/PolicySource/required";
            Expect(save, source + "/offlinePolicySchema", "Version", SaveError);
            Expect(save, source + "/offlinePolicyVersion", "HashBase64", SaveError);
            Expect(save, source + "/definitionIdentity", "HashHex", SaveError);
            Expect(save, source + "/supportIdentity", "SemanticIdentity", SaveError);
            Expect(offline, "#/boundarySemantics/saveObject", "Interval", OfflineError);
            Expect(save, "#/objects/Interval/required/policySource/type", "PolicySource", SaveError);
            Expect(save, "#/objects/Interval/required/spans/items", "DispositionSpan", SaveError);
            MatchList(save, "#/objects/DispositionSpan/required/disposition/enum", new object[]
            {
                Read<string>(offline, "#/dispositions/approved"),
                Read<string>(offline, "#/dispositions/excluded"),
                Read<string>(offline, "#/dispositions/held")
            }, SaveError);
        }

        private static void ValidateGraph(object offline, object identifier, object graphInput)
        {
            var catalogResult = FeatureCatalog.FromIdentifierProfile(identifier);
            if (!catalogResult.IsValid)
            {
                throw new FeatureInputReader.InputError(catalogResult.Error);
            }
            var catalog = catalogResult.Value;
            var graphResult = FeatureDependencyGraph.FromDefinition(graphInput, catalog);
            if (!graphResult.IsValid)
            {
                throw new FeatureInputReader.InputError(graphResult.Error);
            }
            var graph = graphResult.Value;
            const string path = "#/configuration";
            const string direct = path + "/directRequirements";
            const string transitive = path + "/transitiveRequirements";
            string feature = Role(catalog, "OfflineProduction", path + "/featureId");
            string production = Role(catalog, "AutomaticProduction", path + "/productionOwnerFeatureId");
            string localSave = Role(catalog, "LocalSave", direct);
            string resource = Role(catalog, "Resource", transitive);

            Expect(offline, path + "/featureId", feature, FeatureError);
            Expect(offline, path + "/productionOwnerFeatureId", production, FeatureError);
            if (!catalog.Identifiers.HasContentKind("automation") ||
                Array.IndexOf(Read<object[]>(identifier, "identifier/contentKinds"), "automation") < 0)
            {
                FeatureInputReader.Fail(FeatureError, path + "/productionItemKind");
            }

            var expected = new Dictionary<string, FeatureRequirementKind>(StringComparer.Ordinal)
            {
                { production, FeatureRequirementKind.Parent }, { localSave, FeatureRequirementKind.Additional }
            };
            var edges = graph.RequirementsFor(feature);
            if (edges.Count != expected.Count)
            {
                FeatureInputReader.Fail(FeatureError, direct);
            }
            foreach (var edge in edges)
            {
                if (!expected.TryGetValue(edge.RequiredFeatureId, out var requiredKind) || edge.Kind != requiredKind)
                {
                    FeatureInputReader.Fail(FeatureError, direct);
                }
            }

            var requirements = Read<IReadOnlyList<object>>(offline, direct);
            if (requirements.Count != expected.Count)
            {
                FeatureInputReader.Fail(FeatureError, direct);
            }
            for (int index = 0; index < requirements.Count; index++)
            {
                string row = direct + "/" + index.ToString(CultureInfo.InvariantCulture);
                string id = Read<string>(requirements[index], row + "/featureId", "featureId");
                if (!expected.TryGetValue(id, out var requiredKind))
                {
                    FeatureInputReader.Fail(FeatureError, row + "/featureId");
                }
                Expect(requirements[index], row + "/kind", requiredKind.ToString(), FeatureError, "kind");
                expected.Remove(id);
            }

            var ancestors = graph.RequirementsFor(production);
            if (ancestors.Count != 1 || ancestors[0].RequiredFeatureId != resource ||
                ancestors[0].Kind != FeatureRequirementKind.Parent || graph.RequirementsFor(resource).Count != 0 ||
                graph.RequirementsFor(localSave).Count != 0)
            {
                FeatureInputReader.Fail(FeatureError, transitive);
            }
            MatchList(offline, transitive, new object[] { resource }, FeatureError);
        }

        private static string Role(FeatureCatalog catalog, string name, string path)
        {
            foreach (var feature in catalog.Definitions.Values)
            {
                if (feature.DocumentName == name)
                {
                    return feature.Id;
                }
            }
            throw new FeatureInputReader.InputError(new FeatureDiagnostic(FeatureError, path));
        }

        private static void MatchList(object root, string path, IReadOnlyList<object> expected, string code = OfflineError)
        {
            var actual = Read<IReadOnlyList<object>>(root, path);
            if (actual.Count != expected.Count)
            {
                FeatureInputReader.Fail(code, path);
            }
            for (int index = 0; index < actual.Count; index++)
            {
                if (!Equals(actual[index], expected[index]))
                {
                    FeatureInputReader.Fail(code, path + "/" + index.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        private static void Expect<T>(object root, string path, T expected, string code, string key = null)
        {
            if (!EqualityComparer<T>.Default.Equals(Read<T>(root, path, key), expected))
            {
                FeatureInputReader.Fail(code, path);
            }
        }

        private static T Read<T>(object root, string path, string key = null)
        {
            object candidate = key == null ? At(root, path) : Member(root, key, path);
            if (candidate is T value)
            {
                return value;
            }
            throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", path));
        }

        private static object At(object root, string path)
        {
            var segments = path.Split('/');
            string current = segments[0];
            for (int index = 1; index < segments.Length; index++)
            {
                current += "/" + segments[index];
                root = Member(root, segments[index], current);
            }
            return root;
        }

        private static object Member(object root, string key, string path)
        {
            if (!(root is IReadOnlyDictionary<string, object> parent))
            {
                throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidShape", path));
            }
            if (!parent.TryGetValue(key, out object value))
            {
                FeatureInputReader.Fail("MissingField", path);
            }
            return value;
        }
    }
}
