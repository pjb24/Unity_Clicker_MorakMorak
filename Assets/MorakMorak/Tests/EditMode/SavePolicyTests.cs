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
    public sealed class SavePolicyTests
    {
        private static readonly SavePolicyJsonReader Reader = new SavePolicyJsonReader();
        private static readonly SavePolicyValidator Validator = new SavePolicyValidator();

        [Test]
        public void CanonicalProfile_ReadsDetachedReadOnlyPolicy()
        {
            SavePolicyProfile profile = AssertSuccess(Reader.Parse(ProfileText()));
            Assert.That(profile.ProfileSchema, Is.EqualTo(1));
            Assert.That(profile.ProgressRoot, Is.EqualTo("Envelope"));
            Assert.That(profile.AutomaticForegroundIntervalSeconds, Is.EqualTo(ExactValue.Create(30, 1)));

            var request = (IDictionary<string, object>)profile.RequestPolicy;
            var order = (IList<object>)request["fileCommitOrder"];
            Assert.That(order[0], Is.EqualTo("Seal"));
            Assert.Throws<NotSupportedException>(() => request["automaticRequestsPerEvaluation"] = 2L);
            Assert.Throws<NotSupportedException>(() => order[0] = "PublishAtomically");

            var objects = (IReadOnlyDictionary<string, object>)profile.Fields["objects"];
            var envelope = (IReadOnlyDictionary<string, object>)objects["Envelope"];
            var required = (IReadOnlyDictionary<string, object>)envelope["required"];
            Assert.That(required["gameId"], Is.EqualTo("GameId"));
            Assert.That(((IReadOnlyList<object>)profile.Fields["validationRules"]).Count, Is.GreaterThan(0));
        }

        [Test]
        public void LeadingBomAndObjectMemberOrder_AreAccepted()
        {
            string text = ReplaceOnce(ProfileText(), "\"profileSchema\": 1,", "");
            int end = text.LastIndexOf('}');
            text = "\uFEFF" + text.Insert(end, ", \"profileSchema\": 1");
            SavePolicyProfile profile = AssertSuccess(Reader.Parse(text));
            Assert.That(profile.ProfileSchema, Is.EqualTo(1));
        }

        [TestCase("\"profileSchema\": 1,", "", "MissingField", "#/profileSchema")]
        [TestCase("\"profileSchema\": 1", "\"profileSchema\": 2", "UnsupportedSavePolicySchema", "#/profileSchema")]
        [TestCase("\"profileSchema\": 1", "\"profileSchema\": 1.0", "InvalidVersion", "#/profileSchema")]
        [TestCase("\"profileSchema\": 1", "\"profileSchema\": 1e0", "InvalidVersion", "#/profileSchema")]
        [TestCase("\"profileSchema\": 1", "\"profileSchema\": \"1\"", "InvalidVersion", "#/profileSchema")]
        [TestCase("\"profileSchema\": 1", "\"profileSchema\": 2147483648", "InvalidVersion", "#/profileSchema")]
        [TestCase("\"profileSchema\": 1", "\"profileSchema\": -0", "InvalidVersion", "#/profileSchema")]
        [TestCase("\"retainedPreviousNormalFiles\": 1,", "", "MissingField", "#/historyRetention/retainedPreviousNormalFiles")]
        [TestCase("\"retainedPreviousNormalFiles\": 1", "\"retainedPreviousNormalFiles\": 1, \"extra/~\": 1", "UnknownField", "#/historyRetention/extra~1~0")]
        [TestCase("\"profileKind\": \"SavePolicy\"", "\"profileKind\": \"OfflinePolicy\"", "InvalidSavePolicy", "#/profileKind")]
        [TestCase("\"progressRoot\": \"Envelope\"", "\"progressRoot\": null", "InvalidShape", "#/progressRoot")]
        [TestCase("\"fileCommitOrder\": [\"Seal\"", "\"fileCommitOrder\": [7", "InvalidShape", "#/requestPolicy/fileCommitOrder/0")]
        [TestCase("\"pendingSaveIntentsPerOwner\": 1", "\"pendingSaveIntentsPerOwner\": []", "InvalidShape", "#/requestPolicy/pendingSaveIntentsPerOwner")]
        [TestCase("\"numericSchema\": 1, \"numerator\": \"30\"", "\"numericSchema\": 1e0, \"numerator\": \"30\"", "UnsupportedNumericSchema", "#/requestPolicy/automaticForegroundIntervalSeconds/numericSchema")]
        [TestCase("\"numerator\": \"30\"", "\"numerator\": \"030\"", "NonCanonical", "#/requestPolicy/automaticForegroundIntervalSeconds/numerator")]
        [TestCase("\"numerator\": \"30\"", "\"numerator\": \"-1\"", "NonCanonical", "#/requestPolicy/automaticForegroundIntervalSeconds/numerator")]
        [TestCase("\"denominator\": \"1\"}", "\"denominator\": \"0\"}", "NonCanonical", "#/requestPolicy/automaticForegroundIntervalSeconds/denominator")]
        [TestCase("\"denominator\": \"1\"}", "\"denominator\": \"2\"}", "NonCanonical", "#/requestPolicy/automaticForegroundIntervalSeconds")]
        public void ChangedProfile_RejectsWithSpecificField(string from, string to, string code, string field)
        {
            var result = Reader.Parse(ReplaceOnce(ProfileText(), from, to));
            AssertFailure(result, code);
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }

        [TestCase("{\"profileSchema\":1,\"profileSchema\":1}", "DuplicateJsonKey")]
        [TestCase("{\"nested\":{\"value\":1,\"\\u0076alue\":1}}", "DuplicateJsonKey")]
        [TestCase("{\"profileSchema\":1,}", "InvalidJson")]
        [TestCase("{/* comment */\"profileSchema\":1}", "InvalidJson")]
        [TestCase("{\"scope\":\"\\uD800\"}", "InvalidJson")]
        [TestCase("\uFEFF\uFEFF{}", "InvalidJson")]
        [TestCase("[]", "InvalidShape")]
        [TestCase("null", "InvalidShape")]
        public void StrictJsonRejectsMalformedOrDuplicateInput(string text, string code)
        {
            AssertFailure(Reader.Parse(text), code);
        }

        [Test]
        public void ExactIntervalRetainsNonterminatingFraction()
        {
            string text = ReplaceOnce(ProfileText(), "\"numerator\": \"30\", \"denominator\": \"1\"",
                "\"numerator\": \"1\", \"denominator\": \"3\"");
            SavePolicyProfile profile = AssertSuccess(Reader.Parse(text));
            Assert.That(profile.AutomaticForegroundIntervalSeconds, Is.EqualTo(ExactValue.Create(1, 3)));
        }

        [Test]
        public void OversizedExactNumeratorIsRejectedAtItsField()
        {
            string text = ReplaceOnce(ProfileText(), "\"numerator\": \"30\"", "\"numerator\": \"" + new string('9', 4097) + "\"");
            var result = Reader.Parse(text);
            AssertFailure(result, "NumericLimitExceeded");
            Assert.That(result.Error.Field, Is.EqualTo("#/requestPolicy/automaticForegroundIntervalSeconds/numerator"));
        }

        [Test]
        public void DocumentByteLimitIsInclusiveAndCountsMultiByteTextAndBom()
        {
            const int maximum = 262144;
            string text = ReplaceOnce(ProfileText(), "Progress save format and logical validation contract", "저장 정책");
            string withinLimit = text + new string(' ', maximum - Encoding.UTF8.GetByteCount(text));
            Assert.That(Reader.Parse(withinLimit).IsValid, Is.True);
            AssertFailure(Reader.Parse(withinLimit + " "), "PolicyInputBudgetExceeded");
            Assert.That(Reader.Parse("\uFEFF" + withinLimit.Substring(0, withinLimit.Length - 3)).IsValid, Is.True);
            AssertFailure(Reader.Parse("\uFEFF" + withinLimit.Substring(0, withinLimit.Length - 2)), "PolicyInputBudgetExceeded");
        }

        [Test]
        public void ParsingBoundsApplyBeforeProfileShapeValidation()
        {
            string nested = new string('[', 17) + "0" + new string(']', 17);
            var names = new string[129];
            for (int index = 0; index < names.Length; index++)
            {
                names[index] = "\"field" + index + "\":0";
            }
            string items = "[" + new string('x', 1023).Replace("x", "0,") + "0]";
            var rows = new string[33];
            for (int index = 0; index < rows.Length; index++)
            {
                rows[index] = items;
            }

            AssertFailure(Reader.Parse(nested), "PolicyInputBudgetExceeded");
            AssertFailure(Reader.Parse("{" + string.Join(",", names) + "}"), "PolicyInputBudgetExceeded");
            AssertFailure(Reader.Parse(items.Insert(1, "0,")), "PolicyInputBudgetExceeded");
            AssertFailure(Reader.Parse("[" + string.Join(",", rows) + "]"), "PolicyInputBudgetExceeded");
            AssertFailure(Reader.Parse("{\"" + new string('n', 129) + "\":0}"), "PolicyInputBudgetExceeded");
            AssertFailure(Reader.Parse("\"" + new string('s', 16385) + "\""), "PolicyInputBudgetExceeded");

            AssertFailure(Reader.Parse(items), "InvalidShape");
            AssertFailure(Reader.Parse("\"" + new string('s', 16384) + "\""), "InvalidShape");
        }

        [Test]
        public void InvalidReadLeavesEarlierCandidateAvailable()
        {
            string text = ProfileText();
            SavePolicyProfile first = AssertSuccess(Reader.Parse(text));
            AssertFailure(Reader.Parse(ReplaceOnce(text, "\"profileSchema\": 1", "\"profileSchema\": 2")), "UnsupportedSavePolicySchema");
            SavePolicyProfile second = AssertSuccess(Reader.Parse(text));
            Assert.That(second.AutomaticForegroundIntervalSeconds, Is.EqualTo(first.AutomaticForegroundIntervalSeconds));
        }


        [Test]
        public void ValidatorAcceptsCanonicalProfileAndKeepsTheCandidate()
        {
            SavePolicyProfile profile = AssertSuccess(Reader.Parse(ProfileText()));
            Assert.That(AssertSuccess(Validator.Validate(profile)), Is.SameAs(profile));
            Assert.That(profile.AutomaticForegroundIntervalSeconds, Is.EqualTo(ExactValue.Create(30, 1)));
        }

        [TestCase(-1, 3, false)]
        [TestCase(0, 1, false)]
        [TestCase(1, 3, true)]
        [TestCase(89, 3, true)]
        [TestCase(30, 1, true)]
        [TestCase(91, 3, true)]
        public void ValidatorRequiresAPositiveExactInterval(int numerator, int denominator, bool accepted)
        {
            const string path = "#/requestPolicy/automaticForegroundIntervalSeconds";
            var profile = Change(AssertSuccess(Reader.Parse(ProfileText())), path, ExactValue.Create(numerator, denominator));
            if (accepted)
            {
                Assert.That(AssertSuccess(Validator.Validate(profile)), Is.SameAs(profile));
            }
            else
            {
                AssertPolicyRejection(Validator.Validate(profile), path);
            }
        }

        [TestCase("#/requestPolicy/automaticRequestsPerEvaluation")]
        [TestCase("#/requestPolicy/concurrentWritesPerOwner")]
        [TestCase("#/requestPolicy/pendingSaveIntentsPerOwner")]
        [TestCase("#/historyRetention/retainedCurrentFiles")]
        [TestCase("#/historyRetention/retainedPreviousNormalFiles")]
        public void ValidatorRequiresEachSingleRequestOrFileSlot(string path)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, 0L)), path);
            AssertSuccess(Validator.Validate(Change(profile, path, 1L)));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, 2L)), path);
        }

        [TestCase("#/requestPolicy/onUnknownOutcome", "ContinueWriting")]
        [TestCase("#/encoding/allowDuplicateProperties", true)]
        [TestCase("#/encoding/applyDefaults", true)]
        [TestCase("#/limits/boundary", "Exclusive")]
        [TestCase("#/limits/diagnostics/ioJob", "NoData")]
        [TestCase("#/limits/ioJob/countRepeatedByteTransfers", false)]
        [TestCase("#/limits/ioJob/reserveConfirmationBeforePublication", false)]
        [TestCase("#/limits/validationJob/countRechecksAndNestedOperations", false)]
        [TestCase("#/limits/validationJob/acceptOnlyCompleteValidation", false)]
        [TestCase("#/limits/settlementRequest/resetOnSplitWithinRequest", true)]
        [TestCase("#/historyRetention/fullHistoryAction", "DiscardOldest")]
        [TestCase("#/historyRetention/compactionPublication", "LaterSave")]
        [TestCase("#/historyRetention/initialRetiredThroughIntervalOrdinal", "1")]
        public void ValidatorRejectsUnsupportedOptionsWithoutPublishingACandidate(string path, object option)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            var changed = Change(profile, path, option);
            AssertPolicyRejection(Validator.Validate(changed), path);
            Assert.That(AssertSuccess(Validator.Validate(profile)), Is.SameAs(profile));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ValidatorDiagnosesUnknownCommitAndPublicationStages(bool commit)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            string path = commit ? "#/requestPolicy/fileCommitOrder" : "#/requestPolicy/offlinePublicationOrder";
            object[] stages = commit
                ? new object[] { "Seal", "WriteTemporary", "ValidateTemporary", "VerifyExpectedVersions", "PublishAtomically", "Report", "AssumeSuccess" }
                : new object[] { "PreparePrivateCandidate", "ConfirmFileGeneration", "PublishSession", "AssumeSuccess" };
            AssertPolicyRejection(Validator.Validate(Change(profile, path, stages)), path + (commit ? "/6" : "/3"));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, Array.Empty<object>())), path);
        }

        [TestCase("progress", "maxUtf8Bytes", 33554432L)]
        [TestCase("progress", "maxDecodedUtf16Units", 33554432L)]
        [TestCase("progress", "maxContainerDepth", 24L)]
        [TestCase("progress", "maxValueNodes", 524288L)]
        [TestCase("progress", "maxMembersPerObject", 64L)]
        [TestCase("progress", "maxItemsPerArray", 4096L)]
        [TestCase("progress", "maxPropertyNameUtf16Units", 128L)]
        [TestCase("progress", "maxStringUtf16Units", 1048576L)]
        [TestCase("policy", "maxUtf8Bytes", 262144L)]
        [TestCase("policy", "maxDecodedUtf16Units", 262144L)]
        [TestCase("policy", "maxContainerDepth", 16L)]
        [TestCase("policy", "maxValueNodes", 32768L)]
        [TestCase("policy", "maxMembersPerObject", 128L)]
        [TestCase("policy", "maxItemsPerArray", 1024L)]
        [TestCase("policy", "maxPropertyNameUtf16Units", 128L)]
        [TestCase("policy", "maxStringUtf16Units", 16384L)]
        public void ValidatorRequiresTheFixedDocumentLimitDeclaration(string section, string name, long limit)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            string path = "#/limits/documentProfiles/" + section + "/" + name;
            AssertPolicyRejection(Validator.Validate(Change(profile, path, limit - 1)), path);
            AssertSuccess(Validator.Validate(Change(profile, path, limit)));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, limit + 1)), path);
        }

        [TestCase("#/limits/ioJob/maxDirectoryEntriesExamined", 128L)]
        [TestCase("#/limits/ioJob/maxReadWriteBytes", 268435456L)]
        [TestCase("#/limits/validationJob/maxStructuralAndReferenceVisits", 1048576L)]
        [TestCase("#/limits/validationJob/maxNumericPrimitiveOperationsAcrossBatches", 65536L)]
        [TestCase("#/historyRetention/maxDetailedIntervals", 256L)]
        [TestCase("#/historyRetention/maxDetailedReceipts", 1024L)]
        [TestCase("#/historyRetention/maxPriorGenerationLinks", 256L)]
        [TestCase("#/historyRetention/maxRecoveryEvidenceFilesForNewWrites", 8L)]
        public void ValidatorBoundsIndividualWorkAndRetentionMaxima(string path, long limit)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, -1L)), path);
            AssertPolicyRejection(Validator.Validate(Change(profile, path, 0L)), path);
            AssertSuccess(Validator.Validate(Change(profile, path, 1L)));
            AssertSuccess(Validator.Validate(Change(profile, path, limit - 1)));
            AssertSuccess(Validator.Validate(Change(profile, path, limit)));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, limit + 1)), path);
        }

        [TestCase("#/types/Version/minimum", 0L)]
        [TestCase("#/types/Version/maximum", 2147483648L)]
        [TestCase("#/types/NonnegativeInt64/maximumDecimal", "9223372036854775808")]
        [TestCase("#/types/PositiveInt64/maximumDecimal", "9223372036854775806")]
        [TestCase("#/types/UtcTicks/maximumDecimal", "3155378976000000000")]
        [TestCase("#/types/PositiveRatio/exclusiveMinimumDecimal", "-1")]
        [TestCase("#/types/HashBase64/encodedCharacters", 43L)]
        [TestCase("#/types/HashBase64/decodedBytes", 33L)]
        [TestCase("#/types/HashBase64/requireCanonicalReencode", false)]
        [TestCase("#/objects/AutomationState/required/groups/maxItems", 2L)]
        [TestCase("#/objects/Time/required/pending/maxItems", 4097L)]
        [TestCase("#/objects/Ledger/required/receipts/maxItems", 1025L)]
        [TestCase("#/objects/SettlementReceipt/required/automationDeltas/maxItems", 65L)]
        [TestCase("#/limits/settlementRequest/maxPendingSegments", 4097L)]
        public void ValidatorRejectsChangedScalarOrFieldSpecificLimits(string path, object value)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, value)), path);
        }

        [Test]
        public void ValidatorReportsMalformedManuallyConstructedCandidates()
        {
            var missing = Validator.Validate(new SavePolicyProfile(new Dictionary<string, object>()));
            AssertFailure(missing, "MissingField");
            Assert.That(missing.Error.Field, Is.EqualTo("#/profileSchema"));

            var canonical = AssertSuccess(Reader.Parse(ProfileText()));
            var malformed = Validator.Validate(Change(canonical, "#/limits/documentProfiles/policy", false));
            AssertFailure(malformed, "InvalidShape");
            Assert.That(malformed.Error.Field, Is.EqualTo("#/limits/documentProfiles/policy"));
            AssertFailure(Validator.Validate(null), "InvalidShape");
        }


        [Test]
        public void ReaderPreservesTheBooleanConstantInCanonicalProvenance()
        {
            const string field = "#/objects/Provenance/required/isTestSupport/constant";
            string text = ProfileText();
            var profile = AssertSuccess(Reader.Parse(text));
            var objects = (IReadOnlyDictionary<string, object>)profile.Fields["objects"];
            var provenance = (IReadOnlyDictionary<string, object>)objects["Provenance"];
            var required = (IReadOnlyDictionary<string, object>)provenance["required"];
            var support = (IReadOnlyDictionary<string, object>)required["isTestSupport"];
            Assert.That(support["constant"], Is.EqualTo(false));
            Assert.That(AssertSuccess(Validator.Validate(profile)), Is.SameAs(profile));

            var invalid = Reader.Parse(ReplaceOnce(text, "\"constant\": false", "\"constant\": \"false\""));
            AssertFailure(invalid, "InvalidShape");
            Assert.That(invalid.Error.Field, Is.EqualTo(field));
        }

        [TestCase("#/progressRoot", "Payload")]
        [TestCase("#/objects/Envelope/required/gameId", "SlotId")]
        [TestCase("#/objects/Payload/required/state", "state")]
        [TestCase("#/objects/State/required/resourceId", "MissingResourceType")]
        [TestCase("#/objects/Pending/required/offlineSpan/type", "MissingOfflineSpan")]
        [TestCase("#/objects/State/required/automations/items", "MissingAutomationState")]
        [TestCase("#/types/PositiveRatio/base", "MissingRatio")]
        [TestCase("#/objects/PendingContext/required/revision", "PendingContext")]
        [TestCase("#/objects/Provenance/additionalProperties", true)]
        [TestCase("#/types/Ratio/required/numericSchema/constant", false)]
        public void ValidatorRejectsInvalidSchemaEdges(string path, object value)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, value)), path);
        }

        [Test]
        public void ValidatorDiagnosesOverlappingAndEscapedSchemaKeys()
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            string overlap = "#/objects/Provenance/optional";
            var fields = new Dictionary<string, object> { { "policySourceKey", "NonBlankString" }, { "graphRevision", "Version" } };
            AssertPolicyRejection(Validator.Validate(Change(profile, overlap, fields)), overlap + "/graphRevision");

            const string required = "#/objects/State/required";
            var objects = (IReadOnlyDictionary<string, object>)profile.Fields["objects"];
            var state = (IReadOnlyDictionary<string, object>)objects["State"];
            var extended = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var field in (IReadOnlyDictionary<string, object>)state["required"])
            {
                extended.Add(field.Key, field.Value);
            }
            extended.Add("invalid~/field", "MissingType");
            AssertPolicyRejection(Validator.Validate(Change(profile, required, extended)), required + "/invalid~0~1field");
        }

        [Test]
        public void ValidatorRejectsDuplicateNamesAcrossTypesAndObjects()
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            var types = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var type in (IReadOnlyDictionary<string, object>)profile.Fields["types"])
            {
                types.Add(type.Key, type.Value);
            }
            types.Add("Envelope", types["Version"]);
            AssertPolicyRejection(Validator.Validate(Change(profile, "#/types", types)), "#/objects/Envelope");
        }

        [TestCase("#/objects/Envelope/required/saveSchema/constant", 2L)]
        [TestCase("#/objects/Envelope/required/numericSchema/constant", 2L)]
        [TestCase("#/objects/Envelope/required/timeSchema/type", "UIntCount")]
        [TestCase("#/objects/Provenance/required/definitionSchema/constant", 2L)]
        [TestCase("#/objects/Provenance/required/identifierPolicyRevision/constant", 2L)]
        [TestCase("#/objects/Provenance/required/prototypePolicySchema/constant", 2L)]
        [TestCase("#/objects/Provenance/required/isTestSupport/constant", true)]
        [TestCase("#/references/numeric/schema", 2L)]
        [TestCase("#/references/time/schema", 2L)]
        [TestCase("#/references/identifier/schema", 2L)]
        public void ValidatorRejectsInconsistentInternalVersionsAndProvenance(string path, object value)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, value)), path);
        }

        [Test]
        public void ValidatorRequiresTheRatioVersionToMatchTheEnvelopeAndReference()
        {
            var candidate = AssertSuccess(Reader.Parse(ProfileText()));
            candidate = Change(candidate, "#/versions/numericSchema", 2L);
            candidate = Change(candidate, "#/objects/Envelope/required/numericSchema/constant", 2L);
            candidate = Change(candidate, "#/references/numeric/schema", 2L);
            AssertPolicyRejection(Validator.Validate(candidate), "#/types/Ratio/required/numericSchema/constant");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ValidatorRejectsReorderedAndRepeatedCommitOrPublicationStages(bool commit)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            string name = commit ? "fileCommitOrder" : "offlinePublicationOrder";
            string path = "#/requestPolicy/" + name;
            var stages = new List<object>((IReadOnlyList<object>)profile.RequestPolicy[name]);
            int index = commit ? 4 : 1;
            object stage = stages[index];
            stages[index] = stages[index + 1];
            stages[index + 1] = stage;
            AssertPolicyRejection(Validator.Validate(Change(profile, path, stages.ToArray())), path + (commit ? "/4" : "/1"));

            stages[index] = stage;
            AssertPolicyRejection(Validator.Validate(Change(profile, path, stages.ToArray())), path + (commit ? "/5" : "/2"));
        }

        [TestCase(9L, false)]
        [TestCase(10L, true)]
        [TestCase(11L, true)]
        public void ValidatorChecksRecoveryEvidenceTogetherWithRetainedFiles(long observed, bool accepted)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            var candidate = Change(profile, "#/limits/ioJob/maxFilesObserved", observed);
            if (accepted)
            {
                Assert.That(AssertSuccess(Validator.Validate(candidate)), Is.SameAs(candidate));
            }
            else
            {
                AssertPolicyRejection(Validator.Validate(candidate), "#/historyRetention/maxRecoveryEvidenceFilesForNewWrites");
            }

            AssertPolicyRejection(Validator.Validate(Change(profile, "#/limits/ioJob/maxFilesObserved", 0L)), "#/limits/ioJob/maxFilesObserved");
            AssertPolicyRejection(Validator.Validate(Change(profile, "#/limits/ioJob/maxFilesObserved", 17L)), "#/limits/ioJob/maxFilesObserved");
        }

        [TestCase("#/objects/Ledger/required/receipts/items", "Interval")]
        [TestCase("#/objects/Ledger/required/checkpoint", "GenerationLink")]
        [TestCase("#/objects/HistoryCheckpoint/required/generationAnchor/nullable", false)]
        [TestCase("#/historyRetention/diagnostics/retiredRequest", "AlreadyApplied")]
        public void ValidatorRejectsRulesThatWouldChangeRecoveryEvidence(string path, object value)
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            AssertPolicyRejection(Validator.Validate(Change(profile, path, value)), path);
        }

        [Test]
        public void ValidatorRejectsDuplicateMissingOrMismatchedRuleDeclarations()
        {
            var profile = AssertSuccess(Reader.Parse(ProfileText()));
            const string path = "#/validationRules";
            var rules = new List<object>((IReadOnlyList<object>)profile.Fields["validationRules"]);
            object original = rules[1];
            rules[1] = rules[0];
            AssertPolicyRejection(Validator.Validate(Change(profile, path, rules.ToArray())), path + "/1/id");

            rules[1] = original;
            rules[0] = ReplaceField((IReadOnlyDictionary<string, object>)rules[0], new[] { "#", "diagnostic" }, 1, "NoData");
            AssertPolicyRejection(Validator.Validate(Change(profile, path, rules.ToArray())), path + "/0/diagnostic");

            rules = new List<object>((IReadOnlyList<object>)profile.Fields["validationRules"]);
            rules.RemoveAt(rules.Count - 1);
            AssertPolicyRejection(Validator.Validate(Change(profile, path, rules.ToArray())), path);
        }

        [Test]
        public void RepeatedValidationPreservesTheInputAndEarlierValidCandidate()
        {
            string canonical = ProfileText();
            string invalid = ReplaceOnce(canonical, "\"offlinePolicySchema\": \"Version\"", "\"offlinePolicySchema\": \"MissingType\"");
            var valid = AssertSuccess(Reader.Parse(canonical));
            var candidate = AssertSuccess(Reader.Parse(invalid));
            var first = Validator.Validate(candidate);
            var second = Validator.Validate(candidate);

            AssertFailure(first, "InvalidSavePolicy");
            AssertFailure(second, first.Error.Code);
            Assert.That(first.Error.Field, Is.EqualTo("#/objects/PolicySource/required/offlinePolicySchema"));
            Assert.That(second.Error.Field, Is.EqualTo(first.Error.Field));
            var objects = (IReadOnlyDictionary<string, object>)candidate.Fields["objects"];
            var source = (IReadOnlyDictionary<string, object>)objects["PolicySource"];
            var required = (IReadOnlyDictionary<string, object>)source["required"];
            Assert.That(required["offlinePolicySchema"], Is.EqualTo("MissingType"));
            Assert.That(AssertSuccess(Validator.Validate(valid)), Is.SameAs(valid));
            Assert.That(AssertSuccess(Validator.Validate(AssertSuccess(Reader.Parse(canonical)))).ProfileSchema, Is.EqualTo(1));
        }

        private static SavePolicyProfile Change(SavePolicyProfile profile, string path, object value)
        {
            return new SavePolicyProfile(ReplaceField(profile.Fields, path.Split('/'), 1, value));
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

        private static void AssertPolicyRejection(FeatureValidationResult<SavePolicyProfile> result, string field)
        {
            AssertFailure(result, "InvalidSavePolicy");
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }

        private static string ProfileText()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            return File.ReadAllText(Path.Combine(project, "AI", "00_Project", "SAVE_POLICY.json"), new UTF8Encoding(false, true));
        }

        private static string ReplaceOnce(string text, string from, string to)
        {
            int start = text.IndexOf(from, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), from);
            Assert.That(text.LastIndexOf(from, StringComparison.Ordinal), Is.EqualTo(start), from);
            return text.Remove(start, from.Length).Insert(start, to);
        }

        private static void AssertFailure(FeatureValidationResult<SavePolicyProfile> result, string code)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code), result.Error.Field);
        }

        private static SavePolicyProfile AssertSuccess(FeatureValidationResult<SavePolicyProfile> result)
        {
            string message = result.IsValid ? string.Empty : result.Error.Code + " " + result.Error.Field;
            Assert.That(result.IsValid, Is.True, message);
            return result.Value;
        }
    }
}
