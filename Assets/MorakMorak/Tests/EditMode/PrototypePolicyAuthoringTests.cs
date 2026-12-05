using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypePolicyAuthoringTests
    {
        private static PrototypePolicyEditorModel Model(PrototypeSupplyTestData.Store store, IPrototypePolicyCodec codec = null)
        {
            return new PrototypePolicyEditorModel(store, codec ?? new PrototypePolicyJsonCodec(), PrototypePolicyTestData.Validator());
        }

        [Test]
        public void EditValidateSaveReopen_UsesExactChangedSettingsAndRetainsOtherFields()
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store);
            GameplayModelTestData.Valid(editor.Open("policy.json"));
            Assert.That(editor.SetNumber("automation-0001", "basePrice", "25").IsValid, Is.True);
            Assert.That(editor.SetNumber("automation-0001", "growthRatio", "3/2").IsValid, Is.True);
            Assert.That(editor.SetNumber("automation-0001", "production", "2/3").IsValid, Is.True);
            Assert.That(editor.SetNumber("automation-0001", "periodSeconds", "3/2").IsValid, Is.True);
            Assert.That(editor.IsDirty, Is.True); Assert.That(store.Commits, Is.Zero);
            PrototypePolicySnapshot saved = GameplayModelTestData.Valid(editor.Save());
            Assert.That(editor.IsDirty, Is.False); Assert.That(store.Commits, Is.EqualTo(1));
            Assert.That(PrototypePolicyMath.Price(saved.Automations["automation-0001"], 2, new NumericBudget()).ToString(), Is.EqualTo("225/4"));
            Assert.That(saved.Input["maximumMovement"].ToString(), Is.EqualTo("12/1"));
            Assert.That(saved.Layout["minimumHeight"].ToString(), Is.EqualTo("384/1"));
            PrototypePolicySnapshot reopened = GameplayModelTestData.Valid(Model(store).Open("policy.json"));
            Assert.That(reopened.Revision, Is.EqualTo(saved.Revision));
            Assert.That(reopened.Automations["automation-0001"].Production.ToString(), Is.EqualTo("2/3"));
            Assert.That(reopened.Automations["automation-0002"].BasePrice.ToString(), Is.EqualTo("100/1"));
        }

        [TestCase("basePrice", "0")]
        [TestCase("basePrice", "-1")]
        [TestCase("growthRatio", "1")]
        [TestCase("production", "bad")]
        [TestCase("periodSeconds", "0")]
        public void InvalidNumber_IsRetainedAsDirtyDraftButNeverWritten(string field, string value)
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store);
            GameplayModelTestData.Valid(editor.Open("policy.json")); string original = store.Text; string version = editor.FileVersion;
            Assert.That(editor.SetNumber("automation-0001", field, value).IsValid, Is.True);
            Assert.That(editor.Save().IsValid, Is.False);
            Assert.That(editor.IsDirty, Is.True); Assert.That(editor.IsValidated, Is.False);
            Assert.That(store.Text, Is.EqualTo(original)); Assert.That(store.Commits, Is.Zero); Assert.That(editor.FileVersion, Is.EqualTo(version));
            Assert.That(editor.Rows[0].Id, Is.EqualTo("automation-0001"));
        }

        [TestCase("ConfigurationWriteFailed")]
        [TestCase("ConfigurationLockUnavailable")]
        [TestCase("ConfigurationWriteConflict")]
        public void WriteFailure_PreservesOriginalBaselineAndDirtyCandidate(string code)
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store);
            GameplayModelTestData.Valid(editor.Open("policy.json")); string original = store.Text; string version = editor.FileVersion;
            editor.SetNumber("automation-0001", "basePrice", "25"); string draft = editor.Text;
            store.Failure = code;
            ConfigurationTestData.Error(editor.Save(), code);
            Assert.That(store.Text, Is.EqualTo(original)); Assert.That(editor.SavedText, Is.EqualTo(original));
            Assert.That(editor.Text, Is.EqualTo(draft)); Assert.That(editor.FileVersion, Is.EqualTo(version)); Assert.That(editor.IsDirty, Is.True);
            store.Failure = null;
            Assert.That(editor.Save().IsValid, Is.True);
        }

        [Test]
        public void ExternalModification_IsNotOverwrittenEvenWhenPolicyStillValid()
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store);
            GameplayModelTestData.Valid(editor.Open("policy.json"));
            editor.SetNumber("automation-0001", "basePrice", "25");
            store.Text += "\n"; string external = store.Text;
            ConfigurationTestData.Error(editor.Save(), "ConfigurationWriteConflict");
            Assert.That(store.Text, Is.EqualTo(external)); Assert.That(editor.IsDirty, Is.True);
        }

        [Test]
        public void UndoRedo_RetainsHigherRevisionAndRestoresNumbersWithoutChangingDisk()
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store);
            GameplayModelTestData.Valid(editor.Open("policy.json")); string original = store.Text;
            editor.SetNumber("automation-0001", "basePrice", "25");
            Assert.That(editor.Undo().IsValid, Is.True);
            Assert.That(editor.Rows[0].BasePrice, Is.EqualTo("10")); Assert.That(editor.HighWaterRevision, Is.EqualTo(3));
            Assert.That(editor.Redo().IsValid, Is.True);
            Assert.That(editor.Rows[0].BasePrice, Is.EqualTo("25")); Assert.That(editor.HighWaterRevision, Is.EqualTo(4));
            Assert.That(store.Text, Is.EqualTo(original)); Assert.That(store.Commits, Is.Zero);
        }

        [Test]
        public void ReopenFailureOrCancelledDiscard_LeavesDraftAndSourceBaselineUnchanged()
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store);
            GameplayModelTestData.Valid(editor.Open("policy.json")); editor.SetNumber("automation-0001", "basePrice", "25");
            string draft = editor.Text; string baseline = editor.SavedText; string version = editor.FileVersion;
            ConfigurationTestData.Error(editor.Open("policy.json"), "UnsavedPolicyEdits");
            store.Text = "{\"prototypePolicySchema\":99}";
            Assert.That(editor.Open("policy.json", true).IsValid, Is.False);
            Assert.That(editor.Text, Is.EqualTo(draft)); Assert.That(editor.SavedText, Is.EqualTo(baseline)); Assert.That(editor.FileVersion, Is.EqualTo(version));
        }

        [Test]
        public void ReloadRestore_KeepsDirtyDraftAndOriginalCasVersionWithoutExecutionState()
        {
            var store = new PrototypeSupplyTestData.Store(); var first = Model(store);
            GameplayModelTestData.Valid(first.Open("policy.json")); first.SetNumber("automation-0001", "basePrice", "25");
            var restored = Model(store);
            GameplayModelTestData.Valid(restored.Restore(first.Key, first.Text, first.SavedText, first.FileVersion, 1));
            Assert.That(restored.HighWaterRevision, Is.EqualTo(first.HighWaterRevision));
            Assert.That(restored.IsDirty, Is.True); Assert.That(restored.IsValidated, Is.False);
            Assert.That(restored.Rows[0].BasePrice, Is.EqualTo("25")); Assert.That(store.Commits, Is.Zero);
            Assert.That(restored.Save().IsValid, Is.True);
        }

        [Test]
        public void ReentrantSaveAndClosedModel_DoNotCommitTwice()
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store);
            GameplayModelTestData.Valid(editor.Open("policy.json")); editor.SetNumber("automation-0001", "basePrice", "25");
            store.OnCommit = () => ConfigurationTestData.Error(editor.Save(), "PolicyEditorRequestInProgress");
            Assert.That(editor.Save().IsValid, Is.True); Assert.That(store.Commits, Is.EqualTo(1));
            editor.Dispose(); ConfigurationTestData.Error(editor.Save(), "PolicyEditorClosed"); Assert.That(store.Commits, Is.EqualTo(1));
        }

        [Test]
        public void RevisionExhaustionAndLossyCodec_DoNotWriteOrLoseDraft()
        {
            var store = new PrototypeSupplyTestData.Store(); var editor = Model(store, new LossyCodec());
            GameplayModelTestData.Valid(editor.Open("policy.json")); editor.SetNumber("automation-0001", "basePrice", "25");
            ConfigurationTestData.Error(editor.Save(), "PrototypePolicyRoundTripMismatch"); Assert.That(store.Commits, Is.Zero); Assert.That(editor.IsDirty, Is.True);
            string maximum = GameplayModelTestData.Valid(new PrototypePolicyJsonCodec().EditNumber(store.Text, null, null, null, int.MaxValue));
            var restored = Model(store);
            GameplayModelTestData.Valid(restored.Restore("policy.json", maximum, store.Text, PrototypeSupplyTestData.Hash(store.Text), 1));
            Assert.That(restored.HighWaterRevision, Is.EqualTo(int.MaxValue));
            ConfigurationTestData.Error(restored.SetNumber("automation-0001", "basePrice", "20"), "PrototypePolicyRevisionExhausted");
            Assert.That(restored.Text, Is.EqualTo(maximum));
            Assert.That(restored.SavedText, Is.EqualTo(store.Text));
            Assert.That(restored.IsDirty, Is.True); Assert.That(store.Commits, Is.Zero);
        }

        private sealed class LossyCodec : IPrototypePolicyCodec
        {
            private readonly PrototypePolicyJsonCodec _codec = new PrototypePolicyJsonCodec();
            public FeatureValidationResult<object> Parse(string text)
            {
                return _codec.Parse(text);
            }
            public FeatureValidationResult<string> EditNumber(string text, string id, string field, string value, int revision)
            {
                return _codec.EditNumber(text, id, field, value, revision);
            }
            public FeatureValidationResult<string> Encode(PrototypePolicySnapshot policy)
            {
                return _codec.EditNumber(PrototypePolicyTestData.FixtureText(), null, null, null, policy.Revision);
            }
        }
    }
}
