using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflinePolicyTests
    {
        private const string SecondsField = "#/settlement/cap/seconds";
        private static readonly OfflinePolicyJsonReader Reader = new OfflinePolicyJsonReader();
        private static readonly OfflinePolicyValidator Validator = new OfflinePolicyValidator();

        [Test]
        public void CanonicalProfilePreservesExactValuesAndReadOnlyDeclarations()
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            Assert.That(profile.OfflinePolicySchema, Is.EqualTo(1));
            Assert.That(profile.Rate, Is.EqualTo(ExactValue.One));
            Assert.That(profile.CapMode, Is.EqualTo("Finite"));
            Assert.That(profile.CapSeconds, Is.EqualTo(ExactValue.Create(86400, 1)));
            Assert.That(profile.ActivePlayDelta, Is.EqualTo(ExactValue.Zero));

            var timeCap = (IDictionary<string, object>)profile.Fields["timeProfileCap"];
            Assert.That(timeCap.ContainsKey("expectedValue"), Is.True);
            Assert.That(timeCap["expectedValue"], Is.Null);
            Assert.Throws<NotSupportedException>(() => timeCap["expectedValue"] = 0L);
            var order = (IList<object>)profile.Settlement["effectOrder"];
            Assert.That(order[0], Is.EqualTo("Expire"));
            Assert.Throws<NotSupportedException>(() => order[0] = "Input");

            var semantics = (IReadOnlyDictionary<string, object>)profile.Fields["boundarySemantics"];
            var open = (IReadOnlyDictionary<string, object>)semantics["open"];
            var rollback = (IReadOnlyDictionary<string, object>)semantics["rollback"];
            Assert.That(open["rawDuration"], Is.Null);
            Assert.That(rollback["rawDuration"], Is.EqualTo(ExactValue.Zero));
            Assert.That(rollback["diagnostic"], Is.EqualTo("ClockRollback"));
        }

        [TestCase("0", 0)]
        [TestCase("2", 2)]
        public void ReaderRepresentsNonnegativeExactRate(string numerator, int expected)
        {
            string text = ReplaceOnce(ProfileText(), "\"numerator\": \"1\"", "\"numerator\": \"" + numerator + "\"");
            Assert.That(AssertSuccess(Reader.Parse(text)).Rate, Is.EqualTo(ExactValue.Create(expected, 1)));
        }

        [TestCase("{\"mode\":\"Finite\",\"seconds\":{\"numericSchema\":1,\"numerator\":\"0\",\"denominator\":\"1\"}}", 0, 1)]
        [TestCase("{\"mode\":\"Finite\",\"seconds\":{\"numericSchema\":1,\"numerator\":\"1\",\"denominator\":\"3\"}}", 1, 3)]
        public void FiniteCapRetainsExactSeconds(string cap, int numerator, int denominator)
        {
            var profile = AssertSuccess(Reader.Parse(WithCap(cap)));
            Assert.That(profile.CapMode, Is.EqualTo("Finite"));
            Assert.That(profile.CapSeconds, Is.EqualTo(ExactValue.Create(numerator, denominator)));
        }

        [Test]
        public void UnlimitedCapContainsNoSecondsEntry()
        {
            var profile = AssertSuccess(Reader.Parse(WithCap("{\"mode\":\"Unlimited\"}")));
            Assert.That(profile.CapMode, Is.EqualTo("Unlimited"));
            Assert.That(profile.CapSeconds, Is.Null);
            Assert.That(profile.Cap.ContainsKey("seconds"), Is.False);
        }

        [TestCase(null, "MissingField", "#/settlement/cap")]
        [TestCase("null", "InvalidShape", "#/settlement/cap")]
        [TestCase("{}", "MissingField", "#/settlement/cap/mode")]
        [TestCase("{\"mode\":1}", "InvalidShape", "#/settlement/cap/mode")]
        [TestCase("{\"mode\":\"finite\"}", "InvalidOfflinePolicy", "#/settlement/cap/mode")]
        [TestCase("{\"mode\":\"Finite\"}", "MissingField", SecondsField)]
        [TestCase("{\"mode\":\"Finite\",\"seconds\":null}", "InvalidShape", SecondsField)]
        [TestCase("{\"mode\":\"Unlimited\",\"seconds\":null}", "UnknownField", SecondsField)]
        [TestCase("{\"mode\":\"Unlimited\",\"seconds\":{}}", "UnknownField", SecondsField)]
        [TestCase("{\"mode\":\"Finite\",\"seconds\":{\"numericSchema\":1,\"numerator\":\"2\",\"denominator\":\"2\"}}", "NonCanonical", SecondsField)]
        [TestCase("{\"mode\":\"Finite\",\"seconds\":{\"numericSchema\":1,\"numerator\":\"0\",\"denominator\":\"2\"}}", "NonCanonical", SecondsField)]
        [TestCase("{\"mode\":\"Finite\",\"seconds\":{\"numericSchema\":1,\"numerator\":\"1\",\"denominator\":\"0\"}}", "NonCanonical", SecondsField + "/denominator")]
        [TestCase("{\"mode\":\"Finite\",\"seconds\":{\"numericSchema\":2,\"numerator\":\"1\",\"denominator\":\"1\"}}", "UnsupportedNumericSchema", SecondsField + "/numericSchema")]
        public void CapShapeAndExactRepresentationHaveSpecificDiagnostics(string cap, string code, string field)
        {
            AssertFailure(Reader.Parse(WithCap(cap)), code, field);
        }

        [TestCase("\"offlinePolicySchema\": 1,", "", "MissingField", "#/offlinePolicySchema")]
        [TestCase("\"offlinePolicySchema\": 1", "\"offlinePolicySchema\": 2", "UnsupportedOfflinePolicySchema", "#/offlinePolicySchema")]
        [TestCase("\"offlinePolicySchema\": 1", "\"offlinePolicySchema\": 1.0", "InvalidVersion", "#/offlinePolicySchema")]
        [TestCase("\"offlinePolicySchema\": 1", "\"offlinePolicySchema\": 1e0", "InvalidVersion", "#/offlinePolicySchema")]
        [TestCase("\"offlinePolicySchema\": 1", "\"offlinePolicySchema\": \"1\"", "InvalidVersion", "#/offlinePolicySchema")]
        [TestCase("\"schema\": 3", "\"schema\": -0", "InvalidVersion", "#/references/identifier/schema")]
        [TestCase("\"profileSchema\": 1", "\"profileSchema\": 2147483648", "InvalidVersion", "#/references/save/profileSchema")]
        [TestCase("\"schema\": 3", "\"schema\": 3, \"extra/~\": 1", "UnknownField", "#/references/identifier/extra~1~0")]
        [TestCase("\"path\": \"NUMERIC_POLICY.json\"", "\"path\": []", "InvalidShape", "#/references/numeric/path")]
        [TestCase("\"requested\": true", "\"requested\": \"true\"", "InvalidShape", "#/configuration/initialProductRequest/requested")]
        [TestCase("\"feature-0005\"", "5", "InvalidShape", "#/configuration/transitiveRequirements/0")]
        [TestCase("\"numerator\": \"1\"", "\"numerator\": 1", "NonCanonical", "#/settlement/rate/numerator")]
        [TestCase("\"numerator\": \"1\"", "\"numerator\": \"-1\"", "NonCanonical", "#/settlement/rate/numerator")]
        [TestCase("\"numerator\": \"1\"", "\"numerator\": \"01\"", "NonCanonical", "#/settlement/rate/numerator")]
        [TestCase("\"expectedValue\": null", "\"expectedValue\": 0", "InvalidShape", "#/timeProfileCap/expectedValue")]
        [TestCase("\"requireDiagnostic\": true", "\"requireDiagnostic\": 1", "InvalidShape", "#/boundarySemantics/unmeasured/requireDiagnostic")]
        [TestCase("\"kind\": \"discriminatedObject\"", "\"kind\": []", "InvalidShape", "#/mutablePolicyFields/cap/kind")]
        public void ChangedProfileIsRejectedAtTheAffectedField(string from, string to, string code, string field)
        {
            AssertFailure(Reader.Parse(ReplaceOnce(ProfileText(), from, to)), code, field);
        }

        [TestCase("{\"offlinePolicySchema\":1,\"offlinePolicySchema\":1}", "DuplicateJsonKey")]
        [TestCase("{\"references\":{\"numeric\":{},\"\\u006eumeric\":{}}}", "DuplicateJsonKey")]
        [TestCase("{\"offlinePolicySchema\":1,}", "InvalidJson")]
        [TestCase("{/* comment */\"offlinePolicySchema\":1}", "InvalidJson")]
        [TestCase("{\"profileKind\":\"\\uD800\"}", "InvalidJson")]
        [TestCase("null", "InvalidShape")]
        [TestCase("[]", "InvalidShape")]
        public void ReaderRejectsInvalidOrDuplicateJson(string text, string code)
        {
            var result = Reader.Parse(text);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code), result.Error.Field);
        }

        [Test]
        public void OversizedNumeratorDoesNotProduceACandidate()
        {
            string text = ReplaceOnce(ProfileText(), "\"numerator\": \"1\"", "\"numerator\": \"" + new string('9', 4097) + "\"");
            AssertFailure(Reader.Parse(text), "NumericLimitExceeded", "#/settlement/rate/numerator");
        }

        [Test]
        public void ReaderUsesTrustedByteAndDepthLimits()
        {
            string text = "\uFEFF" + ProfileText();
            string atLimit = text + new string(' ', 262144 - Encoding.UTF8.GetByteCount(text));
            AssertSuccess(Reader.Parse(atLimit));
            AssertFailure(Reader.Parse(atLimit + " "), "PolicyInputBudgetExceeded", "text");

            var nested = Reader.Parse(new string('[', 17) + "0" + new string(']', 17));
            Assert.That(nested.Value, Is.Null);
            Assert.That(nested.Error.Code, Is.EqualTo("PolicyInputBudgetExceeded"));
        }


        [Test]
        public void ValidatorAcceptsCanonicalProfileWithoutReplacingIt()
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            Assert.That(AssertSuccess(Validator.Validate(profile)), Is.SameAs(profile));
            Assert.That(profile.CapSeconds, Is.EqualTo(ExactValue.Create(86400, 1)));
        }

        [TestCase(-1, 3, false)]
        [TestCase(0, 1, true)]
        [TestCase(1, 3, true)]
        [TestCase(2, 1, true)]
        public void ValidatorRequiresANonnegativeExactRate(int numerator, int denominator, bool accepted)
        {
            const string path = "#/settlement/rate";
            var canonical = AssertSuccess(Reader.Parse(ProfileText()));
            var candidate = Change(canonical, path, ExactValue.Create(numerator, denominator));
            var result = Validator.Validate(candidate);
            if (accepted)
            {
                Assert.That(AssertSuccess(result), Is.SameAs(candidate));
            }
            else
            {
                AssertFailure(result, "InvalidOfflinePolicy", path);
            }
        }

        [TestCase(-1, 1, false)]
        [TestCase(0, 1, true)]
        [TestCase(1, 3, true)]
        [TestCase(86399, 1, true)]
        [TestCase(86400, 1, true)]
        [TestCase(86401, 1, true)]
        public void ValidatorChecksFiniteSecondsWithoutTurningTheInitialCapIntoAMaximum(int numerator, int denominator, bool accepted)
        {
            var seconds = ExactValue.Create(numerator, denominator);
            var candidate = Change(AssertSuccess(Reader.Parse(ProfileText())), SecondsField, seconds);
            var result = Validator.Validate(candidate);
            if (accepted)
            {
                Assert.That(AssertSuccess(result).CapSeconds, Is.EqualTo(seconds));
            }
            else
            {
                AssertFailure(result, "InvalidOfflinePolicy", SecondsField);
            }
        }

        [TestCase("Finite", false, false, "MissingField")]
        [TestCase("Finite", true, false, "InvalidShape")]
        [TestCase("Unlimited", true, false, "UnknownField")]
        [TestCase("Unlimited", true, true, "UnknownField")]
        public void ValidatorRejectsContradictoryCapCandidates(string mode, bool hasSeconds, bool exact, string code)
        {
            var cap = new Dictionary<string, object> { { "mode", mode } };
            if (hasSeconds)
            {
                cap.Add("seconds", exact ? ExactValue.One : null);
            }
            var candidate = Change(AssertSuccess(Reader.Parse(ProfileText())), "#/settlement/cap", cap);
            AssertFailure(Validator.Validate(candidate), code, SecondsField);
        }

        [Test]
        public void ValidatorAcceptsAnExplicitUnlimitedCap()
        {
            var profile = AssertSuccess(Reader.Parse(WithCap("{\"mode\":\"Unlimited\"}")));
            var accepted = AssertSuccess(Validator.Validate(profile));
            Assert.That(accepted.CapMode, Is.EqualTo("Unlimited"));
            Assert.That(accepted.CapSeconds, Is.Null);
        }

        [TestCase("#/settlement/rateApplication", "PartialCycleResourcePayout")]
        [TestCase("#/settlement/capScope", "SettlementRequest")]
        [TestCase("#/settlement/allocationOrder", "LatestEligibleFirst")]
        [TestCase("#/settlement/simulationDelta", "ScaledDuration")]
        [TestCase("#/timeProfileCap/effectiveSource", "timeProfileCap.expectedValue")]
        [TestCase("#/timeProfileCap/meaning", "Unlimited")]
        [TestCase("#/configuration/initialProductRequest/source", "Default")]
        [TestCase("#/configuration/initialProductRequest/requested", false)]
        [TestCase("#/configuration/missingFeatureRequest/requested", true)]
        [TestCase("#/configuration/requireHistoricalAndCurrentAvailability", false)]
        [TestCase("#/sourceBinding/unresolved", "Approve")]
        [TestCase("#/boundarySemantics/unmeasured/requireDiagnostic", false)]
        [TestCase("#/boundarySemantics/equal/diagnostic", "ClockRollback")]
        [TestCase("#/boundarySemantics/rollback/diagnostic", "Equal")]
        [TestCase("#/boundarySemantics/forward/exactTickDifference", false)]
        [TestCase("#/boundarySemantics/forward/truncateRawGap", true)]
        [TestCase("#/dispositions/processingFailure", "ExcludeApprovedAndUnconsumed")]
        [TestCase("#/dispositions/reasonEncoding", "DiscardDiagnostic")]
        [TestCase("#/mutablePolicyFields/cap/additionalProperties", true)]
        [TestCase("#/mutablePolicyFields/cap/tag", "seconds")]
        public void ValidatorRejectsUnsupportedLocalPolicyOptions(string path, object value)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertFailure(Validator.Validate(Change(profile, path, value)), "InvalidOfflinePolicy", path);
        }

        [TestCase("#/settlement/activePlayDelta")]
        [TestCase("#/timeProfileCap/expectedValue")]
        [TestCase("#/boundarySemantics/open/end")]
        [TestCase("#/boundarySemantics/open/rawDuration")]
        [TestCase("#/boundarySemantics/unmeasured/rawDuration")]
        [TestCase("#/boundarySemantics/equal/rawDuration")]
        [TestCase("#/boundarySemantics/rollback/rawDuration")]
        public void ValidatorRejectsNonzeroDurationAtUnmeasuredOrZeroBoundaries(string path)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertFailure(Validator.Validate(Change(profile, path, ExactValue.One)), "InvalidOfflinePolicy", path);
        }

        [Test]
        public void ValidatorPreservesEffectOrderAndDisjointDispositionReasons()
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            var reordered = Change(profile, "#/settlement/effectOrder", new object[] { "Production", "Expire", "Input" });
            AssertFailure(Validator.Validate(reordered), "InvalidOfflinePolicy", "#/settlement/effectOrder/0");

            const string path = "#/dispositions/excludedReasons";
            var reasonOrder = Change(profile, path, new object[] { "CapExceeded", "GameplayPauseExcluded", "HistoricalPolicyBlocked" });
            Assert.That(AssertSuccess(Validator.Validate(reasonOrder)), Is.SameAs(reasonOrder));
            var duplicate = Change(profile, path, new object[] { "CapExceeded", "CapExceeded", "HistoricalPolicyBlocked" });
            AssertFailure(Validator.Validate(duplicate), "InvalidOfflinePolicy", path + "/1");
            var heldReason = Change(profile, path, new object[] { "CapExceeded", "OutcomeUnknown", "HistoricalPolicyBlocked" });
            AssertFailure(Validator.Validate(heldReason), "InvalidOfflinePolicy", path + "/1");
        }

        [Test]
        public void ValidatorRequiresEveryRuleToKeepItsScopeAndDiagnostic()
        {
            const string path = "#/validationRules";
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            var rules = new List<object>((IReadOnlyList<object>)profile.Fields["validationRules"]);
            object original = rules[1];
            rules[1] = rules[0];
            AssertFailure(Validator.Validate(Change(profile, path, rules.ToArray())), "InvalidOfflinePolicy", path + "/1/id");

            rules[1] = original;
            var row = (IReadOnlyDictionary<string, object>)rules[0];
            rules[0] = ReplaceField(row, new[] { "#", "scope" }, 1, "settlement");
            AssertFailure(Validator.Validate(Change(profile, path, rules.ToArray())), "InvalidOfflinePolicy", path + "/0/scope");
            rules[0] = ReplaceField(row, new[] { "#", "diagnostic" }, 1, "AlreadyApplied");
            AssertFailure(Validator.Validate(Change(profile, path, rules.ToArray())), "InvalidOfflinePolicy", path + "/0/diagnostic");
        }

        [Test]
        public void RepeatedRejectionLeavesTheOriginalAndEarlierValidProfileAvailable()
        {
            string canonical = ProfileText();
            var valid = AssertSuccess(Reader.Parse(canonical));
            string altered = ReplaceOnce(canonical, "\"simulationDelta\": \"ApprovedConsumedDuration\"", "\"simulationDelta\": \"RawGap\"");
            var candidate = AssertSuccess(Reader.Parse(altered));

            const string path = "#/settlement/simulationDelta";
            AssertFailure(Validator.Validate(candidate), "InvalidOfflinePolicy", path);
            AssertFailure(Validator.Validate(candidate), "InvalidOfflinePolicy", path);
            Assert.That(candidate.Settlement["simulationDelta"], Is.EqualTo("RawGap"));
            Assert.That(AssertSuccess(Validator.Validate(valid)), Is.SameAs(valid));
            Assert.That(ProfileText(), Is.EqualTo(canonical));
        }


        [Test]
        public void CrossValidatorAcceptsTheActualPolicyDocumentsAndGraphTogether()
        {
            var offline = AssertSuccess(Reader.Parse(ProfileText()));
            Assert.That(AssertSuccess(ValidateTogether(offline: offline)), Is.SameAs(offline));
        }

        [TestCase("numeric", "numericSchema", 2L, "InvalidOfflinePolicy", "numeric/numericSchema")]
        [TestCase("numeric", "maxCanonicalDigits", 4095L, "InvalidSavePolicy", "numeric/maxCanonicalDigits")]
        [TestCase("numeric", "maxPrimitiveOperations", 1025L, "InvalidSavePolicy", "numeric/maxPrimitiveOperations")]
        [TestCase("time", "maxSegmentsPerBatch", 127L, "InvalidSavePolicy", "time/maxSegmentsPerBatch")]
        [TestCase("time", "offlineRewardCapSeconds", "0", "InvalidOfflinePolicy", "#/timeProfileCap/field")]
        [TestCase("time", "discardUnprocessedElapsed", true, "InvalidOfflinePolicy", "time/discardUnprocessedElapsed")]
        [TestCase("identifier", "definitionSchema", 2L, "InvalidSavePolicy", "#/versions/definitionSchema")]
        [TestCase("identifier", "saveSchema", 2L, "InvalidSavePolicy", "#/versions/saveSchema")]
        [TestCase("identifier", "timeSchema", 2L, "InvalidSavePolicy", "identifier/timeSchema")]
        [TestCase("identifier", "silentNormalization", true, "InvalidSavePolicy", "identifier/silentNormalization")]
        [TestCase("graph", "graphSchema", 2L, "InvalidOfflinePolicy", "#/references/featureGraph/schema")]
        public void CrossValidatorRejectsMismatchedSuppliedPolicyValues(string doc, string key, object value, string code, string field)
        {
            var inputs = CrossInputs();
            ((Dictionary<string, object>)inputs[doc])[key] = value;
            AssertFailure(ValidateTogether(inputs: inputs), code, field);
        }

        [TestCase("#/references/numeric/path", "OTHER.json")]
        [TestCase("#/references/identifier/schema", 2L)]
        [TestCase("#/references/save/profileSchema", 2L)]
        [TestCase("#/references/save/saveSchema", 2L)]
        [TestCase("#/limits/policyInputRef", "SAVE_POLICY.json#/limits/documentProfiles/progress")]
        [TestCase("#/limits/settlementRequestRef", "SAVE_POLICY.json#/limits/validationJob")]
        [TestCase("#/encoding/exactRatioRef", "SAVE_POLICY.json#/types/PositiveRatio")]
        [TestCase("#/sourceBinding/versionField", "configurationIdentity")]
        [TestCase("#/boundarySemantics/saveObject", "Boundary")]
        public void CrossValidatorRejectsDisconnectedOfflineReferences(string field, object value)
        {
            var candidate = Change(AssertSuccess(Reader.Parse(ProfileText())), field, value);
            AssertFailure(ValidateTogether(offline: candidate), "InvalidOfflinePolicy", field);
        }

        [TestCase("#/references/offline/schema", 2L)]
        [TestCase("#/limits/validationJob/maxNumericPrimitiveOperationsAcrossBatches", 1023L)]
        [TestCase("#/limits/validationJob/maxNumericPrimitiveOperationsPerBatchRef", "TIME_POLICY.json#/maxSegmentsPerBatch")]
        [TestCase("#/limits/settlementRequest/maxSegmentsRef", "NUMERIC_POLICY.json#/maxPrimitiveOperations")]
        [TestCase("#/objects/PolicySource/required/offlinePolicyVersion", "NonBlankString")]
        public void CrossValidatorRejectsDisconnectedSaveReferencesAndInsufficientCombinedBudget(string field, object value)
        {
            var canonical = ReadSaveProfile();
            var candidate = new SavePolicyProfile(ReplaceField(canonical.Fields, field.Split('/'), 1, value));
            AssertFailure(ValidateTogether(save: candidate), "InvalidSavePolicy", field);
        }

        [Test]
        public void CrossValidatorChecksSharedEffectOrderAndRequiresExplicitSharedCapMarker()
        {
            var inputs = CrossInputs();
            var time = (Dictionary<string, object>)inputs["time"];
            time["sameTimeOrder"] = new object[] { "Production", "Expire", "Input" };
            AssertFailure(ValidateTogether(inputs: inputs), "InvalidOfflinePolicy", "#/settlement/effectOrder/0");
            time["sameTimeOrder"] = new object[] { "Expire", "Production", "Input" };
            time.Remove("offlineRewardCapSeconds");
            AssertFailure(ValidateTogether(inputs: inputs), "MissingField", "time/offlineRewardCapSeconds");
        }

        [TestCase("feature-0003", "feature-0030", "#/configuration/directRequirements")]
        [TestCase("feature-0007", "feature-0005", "#/configuration/transitiveRequirements")]
        public void CrossValidatorRequiresDeclaredGraphEdges(string feature, string required, string field)
        {
            var inputs = CrossInputs();
            var graph = (Dictionary<string, object>)inputs["graph"];
            var dependencies = new List<object>((object[])graph["dependencies"]);
            int index = dependencies.FindIndex(value =>
            {
                var edge = (Dictionary<string, object>)value;
                return Equals(edge["featureId"], feature) && Equals(edge["requiredFeatureId"], required);
            });
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            dependencies.RemoveAt(index);
            graph["dependencies"] = dependencies.ToArray();
            AssertFailure(ValidateTogether(inputs: inputs), "FeatureUnavailable", field);
        }

        [Test]
        public void CrossValidatorRejectsGraphRoleAndEdgeKindDrift()
        {
            var canonical = AssertSuccess(Reader.Parse(ProfileText()));
            var changed = Change(canonical, "#/configuration/productionOwnerFeatureId", "feature-0005");
            AssertFailure(ValidateTogether(offline: changed), "FeatureUnavailable", "#/configuration/productionOwnerFeatureId");

            changed = Change(canonical, "#/configuration/directRequirements", new object[]
            {
                new Dictionary<string, object> { { "featureId", "feature-0007" }, { "kind", "Additional" } },
                new Dictionary<string, object> { { "featureId", "feature-0030" }, { "kind", "Additional" } }
            });
            AssertFailure(ValidateTogether(offline: changed), "FeatureUnavailable", "#/configuration/directRequirements/0/kind");
            Assert.That(AssertSuccess(ValidateTogether(offline: canonical)), Is.SameAs(canonical));
        }

        private static FeatureValidationResult<OfflinePolicyProfile> ValidateTogether(SavePolicyProfile save = null,
            OfflinePolicyProfile offline = null, Dictionary<string, object> inputs = null)
        {
            inputs = inputs ?? CrossInputs();
            return new SaveOfflinePolicyValidator().Validate(save ?? ReadSaveProfile(), offline ?? AssertSuccess(Reader.Parse(ProfileText())),
                inputs["numeric"], inputs["time"], inputs["identifier"], inputs["graph"]);
        }

        private static Dictionary<string, object> CrossInputs()
        {
            return new Dictionary<string, object>
            {
                { "numeric", ReadConfiguration("AI/00_Project/NUMERIC_POLICY.json") },
                { "time", ReadConfiguration("AI/00_Project/TIME_POLICY.json") },
                { "identifier", ReadConfiguration("AI/00_Project/IDENTIFIER_POLICY.json") },
                { "graph", ReadConfiguration("Assets/MorakMorak/Configuration/FeatureDependencies.json") }
            };
        }

        private static object ReadConfiguration(string path)
        {
            var result = new ConfigurationJsonCodec().Parse(ReadProjectText(path));
            Assert.That(result.IsValid, Is.True, path);
            return result.Value;
        }

        private static SavePolicyProfile ReadSaveProfile()
        {
            var result = new SavePolicyJsonReader().Parse(ReadProjectText("AI/00_Project/SAVE_POLICY.json"));
            Assert.That(result.IsValid, Is.True, "SAVE_POLICY.json");
            return result.Value;
        }

        private static OfflinePolicyProfile Change(OfflinePolicyProfile profile, string path, object value)
        {
            return new OfflinePolicyProfile(ReplaceField(profile.Fields, path.Split('/'), 1, value));
        }

        private static Dictionary<string, object> ReplaceField(IReadOnlyDictionary<string, object> source, string[] path, int index, object value)
        {
            var copy = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var field in source)
            {
                copy.Add(field.Key, field.Value);
            }

            string name = path[index];
            Assert.That(copy.ContainsKey(name), Is.True, string.Join("/", path));
            copy[name] = index == path.Length - 1
                ? value
                : ReplaceField((IReadOnlyDictionary<string, object>)copy[name], path, index + 1, value);
            return copy;
        }

        private static string ProfileText()
        {
            return ReadProjectText("AI/00_Project/OFFLINE_POLICY.json");
        }

        private static string ReadProjectText(string path)
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            return File.ReadAllText(Path.Combine(project, path), new UTF8Encoding(false, true));
        }

        private static string WithCap(string cap)
        {
            string text = ProfileText();
            int settlement = text.IndexOf("\"settlement\":", StringComparison.Ordinal);
            int start = text.IndexOf("\"cap\":", settlement, StringComparison.Ordinal);
            int after = text.IndexOf("\"capScope\":", start, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThan(settlement));
            Assert.That(after, Is.GreaterThan(start));
            string replacement = cap == null ? string.Empty : "\"cap\": " + cap + ", ";
            return text.Remove(start, after - start).Insert(start, replacement);
        }

        private static string ReplaceOnce(string text, string from, string to)
        {
            int start = text.IndexOf(from, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), from);
            Assert.That(text.LastIndexOf(from, StringComparison.Ordinal), Is.EqualTo(start), from);
            return text.Remove(start, from.Length).Insert(start, to);
        }

        private static OfflinePolicyProfile AssertSuccess(FeatureValidationResult<OfflinePolicyProfile> result)
        {
            string message = result.IsValid ? string.Empty : result.Error.Code + " " + result.Error.Field;
            Assert.That(result.IsValid, Is.True, message);
            return result.Value;
        }

        private static void AssertFailure(FeatureValidationResult<OfflinePolicyProfile> result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code), result.Error.Field);
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }
    }
}
