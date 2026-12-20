using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveMetadataTests
    {
        [Test]
        public void CreateKey_ValidIds_UsesBothIdsInLogicalPath()
        {
            Assert.That(ProgressSaveKey.Create("game-0003", "slot-0002").Value.LogicalPath,
                Is.EqualTo("saves/game-0003/slot-0002/progress.json"));
            Assert.That(ProgressSaveKey.Create("game-0004", "slot-0002").Value.LogicalPath,
                Is.Not.EqualTo("saves/game-0003/slot-0002/progress.json"));
            Assert.That(ProgressSaveKey.Create("game-0003", "slot-0001").Value.LogicalPath,
                Is.Not.EqualTo("saves/game-0003/slot-0002/progress.json"));
        }

        [TestCase(null, "slot-0002", "#/gameId")]
        [TestCase("Game-0003", "slot-0002", "#/gameId")]
        [TestCase("game-0000", "slot-0002", "#/gameId")]
        [TestCase("game-0003", null, "#/slotId")]
        [TestCase("game-0003", "game-0002", "#/slotId")]
        [TestCase("game-0003", "../slot-0002", "#/slotId")]
        public void CreateKey_InvalidOrMissingId_RejectsWithoutDefault(object game, object slot, string field)
        {
            AssertFailure(ProgressSaveKey.Create(game, slot), "InvalidIdentifier", field);
        }

        [Test]
        public void ReadEnvelope_MatchingOwner_DetachesHeaderFromInputAndLeavesPayloadOpaque()
        {
            var fields = Envelope();
            fields["contentRevision"] = (long)int.MaxValue;
            var result = ProgressSaveEnvelopeHeader.Read(fields, Key());

            Assert.That(result.IsValid, Is.True);
            fields["gameId"] = "game-0004";
            fields["contentRevision"] = 1;
            fields["payload"] = null;
            Assert.That(result.Value.Owner.GameId, Is.EqualTo("game-0003"));
            Assert.That(result.Value.Owner.SlotId, Is.EqualTo("slot-0002"));
            Assert.That(result.Value.ContentRevision, Is.EqualTo(int.MaxValue));
            Assert.That(result.Value.SaveSchema, Is.EqualTo(1));
            Assert.That(result.Value.NumericSchema, Is.EqualTo(1));
            Assert.That(result.Value.TimeSchema, Is.EqualTo(1));
        }

        [TestCase("gameId", "game-0004")]
        [TestCase("slotId", "slot-0001")]
        public void ReadEnvelope_OtherOwner_RejectsBeforeSchemaAndPayload(string field, string id)
        {
            var fields = Envelope();
            fields[field] = id;
            fields["saveSchema"] = 2;
            fields["payload"] = null;

            AssertFailure(ProgressSaveEnvelopeHeader.Read(fields, Key()), "SaveOwnerMismatch", "#/" + field);
        }

        [TestCase("saveSchema")]
        [TestCase("gameId")]
        [TestCase("slotId")]
        [TestCase("contentRevision")]
        [TestCase("numericSchema")]
        [TestCase("timeSchema")]
        [TestCase("payload")]
        public void ReadEnvelope_MissingRequiredField_ReportsItsPath(string field)
        {
            var fields = Envelope();
            fields.Remove(field);
            AssertFailure(ProgressSaveEnvelopeHeader.Read(fields, Key()), "MissingField", "#/" + field);
        }

        [TestCase(null, "InvalidShape", "#/payload")]
        [TestCase(1, "InvalidShape", "#/payload")]
        [TestCase("1", "InvalidShape", "#/payload")]
        public void ReadEnvelope_PayloadIsNotAnObject_Rejects(object payload, string code, string path)
        {
            var fields = Envelope();
            fields["payload"] = payload;
            AssertFailure(ProgressSaveEnvelopeHeader.Read(fields, Key()), code, path);
        }

        [Test]
        public void ReadEnvelope_UnknownProperty_ReportsEscapedPath()
        {
            var fields = Envelope();
            fields.Add("future/field~", 1);
            AssertFailure(ProgressSaveEnvelopeHeader.Read(fields, Key()), "UnknownField", "#/future~1field~0");
        }

        [TestCase(null)]
        [TestCase(false)]
        [TestCase("1")]
        [TestCase(1.0)]
        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(2147483648L)]
        public void ReadEnvelope_InvalidVersion_DoesNotCoerceValue(object version)
        {
            var fields = Envelope();
            fields["saveSchema"] = version;
            AssertFailure(ProgressSaveEnvelopeHeader.Read(fields, Key()), "InvalidVersion", "#/saveSchema");
        }

        [TestCase("saveSchema", "UnsupportedSaveSchema")]
        [TestCase("numericSchema", "UnsupportedNumericSchema")]
        [TestCase("timeSchema", "UnsupportedTimeSchema")]
        public void ReadEnvelope_UnsupportedVersion_RejectsField(string field, string code)
        {
            var fields = Envelope();
            fields[field] = 2;
            AssertFailure(ProgressSaveEnvelopeHeader.Read(fields, Key()), code, "#/" + field);
        }

        [Test]
        public void ReadProvenance_OpaqueIdentityAndOptionalSourceKey_PreservesExactValues()
        {
            var fields = Provenance();
            fields["configurationIdentity"] = "";
            var withoutKey = ProgressSaveProvenance.Read(fields);
            Assert.That(withoutKey.IsValid, Is.True);
            Assert.That(withoutKey.Value.PolicySourceKey, Is.Null);

            fields["configurationIdentity"] = "6: value";
            fields["policySourceKey"] = " product source ";
            var withKey = ProgressSaveProvenance.Read(fields);
            Assert.That(withKey.IsValid, Is.True);
            fields.Clear();
            Assert.That(withKey.Value.ConfigurationIdentity, Is.EqualTo("6: value"));
            Assert.That(withKey.Value.PolicySourceKey, Is.EqualTo(" product source "));
            Assert.That(withKey.Value.IdentifierPolicyRevision, Is.EqualTo(3));
            Assert.That(withKey.Value.PrototypePolicyRevision, Is.EqualTo(7));
            Assert.That(withKey.Value.PolicySourceVersion, Is.EqualTo(Convert.ToBase64String(new byte[32])));
        }

        [TestCase("definitionSchema")]
        [TestCase("graphRevision")]
        [TestCase("supportRevision")]
        [TestCase("identifierPolicyRevision")]
        [TestCase("registryRevision")]
        [TestCase("configurationIdentity")]
        [TestCase("graphIdentity")]
        [TestCase("supportIdentity")]
        [TestCase("featurePolicyIdentity")]
        [TestCase("isTestSupport")]
        [TestCase("prototypePolicySchema")]
        [TestCase("prototypePolicyRevision")]
        [TestCase("policySourceVersion")]
        [TestCase("policyIdentity")]
        [TestCase("definitionIdentity")]
        public void ReadProvenance_MissingRequiredField_RequiresReview(string field)
        {
            var fields = Provenance();
            fields.Remove(field);
            AssertFailure(ProgressSaveProvenance.Read(fields), "CompatibilityReviewRequired", "#/payload/provenance/" + field);
        }

        [TestCase("policySourceKey", null, "InvalidSaveProvenance")]
        [TestCase("policySourceKey", " ", "InvalidSaveProvenance")]
        [TestCase("graphIdentity", 1, "InvalidSaveProvenance")]
        [TestCase("graphRevision", 1.0, "InvalidSaveProvenance")]
        [TestCase("graphRevision", 0, "InvalidSaveProvenance")]
        [TestCase("isTestSupport", "false", "InvalidSaveProvenance")]
        [TestCase("isTestSupport", true, "TestFeatureSupportNotAllowed")]
        [TestCase("definitionSchema", 2, "UnsupportedDefinitionSchema")]
        [TestCase("prototypePolicySchema", 2, "UnsupportedPrototypePolicySchema")]
        [TestCase("identifierPolicyRevision", 4, "CompatibilityReviewRequired")]
        public void ReadProvenance_InvalidField_ReportsDiagnostic(string field, object value, string code)
        {
            var fields = Provenance();
            fields[field] = value;
            AssertFailure(ProgressSaveProvenance.Read(fields), code, "#/payload/provenance/" + field);
        }

        [Test]
        public void ReadProvenance_HashEncodingIsNotCanonical_RejectsWithoutNormalization()
        {
            var fields = Provenance();
            string hash = (string)fields["policySourceVersion"];
            fields["policySourceVersion"] = hash.Substring(0, hash.Length - 2) + "B=";
            AssertFailure(ProgressSaveProvenance.Read(fields), "InvalidSaveProvenance", "#/payload/provenance/policySourceVersion");

            fields["policySourceVersion"] = hash;
            fields["policyIdentity"] = new string('A', 64);
            AssertFailure(ProgressSaveProvenance.Read(fields), "InvalidSaveProvenance", "#/payload/provenance/policyIdentity");
        }

        private static ProgressSaveKey Key()
        {
            return ProgressSaveKey.Create("game-0003", "slot-0002").Value;
        }

        private static Dictionary<string, object> Envelope()
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["saveSchema"] = 1, ["gameId"] = "game-0003", ["slotId"] = "slot-0002", ["contentRevision"] = 5,
                ["numericSchema"] = 1, ["timeSchema"] = 1, ["payload"] = new Dictionary<string, object>()
            };
        }

        private static Dictionary<string, object> Provenance()
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["definitionSchema"] = 1, ["graphRevision"] = 2, ["supportRevision"] = 3,
                ["identifierPolicyRevision"] = 3, ["registryRevision"] = 1,
                ["configurationIdentity"] = "3:def", ["graphIdentity"] = "5:graph",
                ["supportIdentity"] = "7:Product", ["featurePolicyIdentity"] = "6:policy",
                ["isTestSupport"] = false, ["prototypePolicySchema"] = 1, ["prototypePolicyRevision"] = 7,
                ["policySourceVersion"] = Convert.ToBase64String(new byte[32]),
                ["policyIdentity"] = new string('a', 64), ["definitionIdentity"] = new string('b', 64)
            };
        }

        private static void AssertFailure<T>(FeatureValidationResult<T> result, string code, string field) where T : class
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }
    }
}
