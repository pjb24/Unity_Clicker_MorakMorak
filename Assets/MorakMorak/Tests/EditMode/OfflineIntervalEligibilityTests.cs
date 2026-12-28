using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using static MorakMorak.Tests.EditMode.ProgressSaveStorageObservationTests;
using static MorakMorak.Tests.EditMode.SessionSaveRequestsTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineIntervalEligibilityTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void VerifiedHistoricalSourcePreservesOwnedQuantityAndAcceptsEquivalentDefinitionBytes(bool changedBytes)
        {
            var original = Source();
            var current = changedBytes ? Source(changePolicy: text => text + "\n") : original;
            var test = new Scenario(current);
            var history = test.Observe(original, test.Open(original));
            var before = test.Session.Current;
            var result = test.Evaluate(history);

            Assert.That(result.Status, Is.EqualTo(OfflineEligibilityStatus.Eligible));
            Assert.That(result.HistoricalFeatures.Evaluation, Is.SameAs(original.Availability.Stamp));
            Assert.That(result.Current.Features.Evaluation, Is.SameAs(before.Gameplay.State.Stamp.Evaluation));
            Assert.That(result.Start.File.Original.Payload.State.Automations.First().Owned, Is.EqualTo(new BigInteger(3)));
            Assert.That(result.Items.Single(item => item.ContentId == "automation-0001").Status, Is.EqualTo(OfflineEligibilityStatus.Eligible));
            Assert.That(result.Items.Where(item => item.ContentId != "automation-0001").All(item => item.Status == OfflineEligibilityStatus.Excluded), Is.True);
            Assert.That(result.Policy, Is.SameAs(test.Policy));
            Assert.That(result.Interval.RawDuration, Is.Null);
            Assert.That(result.Interval.Consumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(test.Session.Current, Is.SameAs(before));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VerifiedPastOffOrUnsupportedIsExcluded(bool unsupported)
        {
            var original = Source(offline: unsupported, register: !unsupported);
            var test = new Scenario(original);
            var history = test.Observe(original, test.Open(original));
            var result = test.Evaluate(history);

            Assert.That(result.Status, Is.EqualTo(OfflineEligibilityStatus.Excluded));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("OfflineHistoricalFeatureBlocked"));
            Assert.That(result.HistoricalFeatures.Offline.Requested, Is.EqualTo(unsupported));
            Assert.That(result.Items.All(item => item.Status == OfflineEligibilityStatus.Excluded), Is.True);
            Assert.That(test.Port.CapabilityChecks, Is.Zero);
        }

        [Test]
        public void TurningOfflineOnDoesNotApproveAnUnreviewedHistoricalSourceChange()
        {
            var original = Source(offline: false);
            var test = new Scenario(Source(revision: 2));
            var history = test.Observe(original, test.Open(original));
            var result = test.Evaluate(history);

            Assert.That(result.Status, Is.EqualTo(OfflineEligibilityStatus.Held));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("CompatibilityReviewRequired"));
            Assert.That(result.HistoricalFeatures.Offline.Requested, Is.False);
            Assert.That(result.Current.Features.Offline.Requested, Is.True);
            Assert.That(result.History, Is.SameAs(history));
        }

        [TestCase("off", "CompatibilityReviewRequired")]
        [TestCase("support", "ConfigurationRevisionConflict")]
        [TestCase("definition", "PrototypePolicyRevisionConflict")]
        [TestCase("port", "StorageCapabilityUnavailable")]
        public void VerifiedPastOnIsHeldWhenCurrentExecutionOrCompatibilityChanges(string condition, string code)
        {
            var original = Source();
            var current = original;
            switch (condition)
            {
                case "off": current = Source(revision: 2, offline: false); break;
                case "support": current = Source(register: false); break;
                case "definition": current = Source(changePolicy: text => text.Replace("\"periodSeconds\":\"5/3\"", "\"periodSeconds\":\"2/3\"")); break;
            }

            var test = new Scenario(current);
            var history = test.Observe(original, test.Open(original));
            int reads = test.Port.Reads;
            if (condition == "port") { test.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup; }

            var result = test.Evaluate(history);

            Assert.That(result.Status, Is.EqualTo(OfflineEligibilityStatus.Held));
            Assert.That(result.HistoricalFeatures.Offline.Requested, Is.True);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            if (condition == "off") { Assert.That(result.Current.Features.Offline.Requested, Is.False); }
            if (condition == "port")
            {
                Assert.That(result.Items.Single(item => item.ContentId == "automation-0001").Status, Is.EqualTo(OfflineEligibilityStatus.Held));
            }

            Assert.That(result.History, Is.SameAs(history));
            Assert.That(test.Port.Reads, Is.EqualTo(reads));
            CollectionAssert.AreEqual(history.File.Read.CopyBytes(), test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [TestCase("missing-policy", "OfflinePolicySourceUnavailable")]
        [TestCase("different-bytes", "OfflinePolicySourceMismatch")]
        [TestCase("wrong-ordinal", "OfflineIntervalUnavailable")]
        [TestCase("wrong-slot", "SaveOwnerMismatch")]
        [TestCase("missing-start", "OfflineStartEvidenceMismatch")]
        [TestCase("same-generation-different-read", "OfflineStartEvidenceMismatch")]
        public void UnresolvedSourceEvidenceHoldsWithoutChangingFilesOrProgress(string condition, string code)
        {
            var original = Source();
            var test = new Scenario(original, otherSlot: condition == "wrong-slot");
            var before = test.Session.Current;
            var start = condition == "same-generation-different-read" ? test.Observe(original, Running(original)) : null;
            var history = test.Observe(original, condition == "missing-start" ? test.Closed(original) : test.Open(original));
            var supplied = condition == "different-bytes" ? ReadPolicy(PolicyText() + "\n") : test.Policy;
            if (condition == "missing-policy") { supplied = null; }
            var ordinal = condition == "wrong-ordinal" ? 2 : 1;

            var result = test.Save.EvaluateOfflineInterval(test.Binding, before.Gameplay.State.Stamp, history, ordinal, supplied, start);

            Assert.That(result.Status, Is.EqualTo(OfflineEligibilityStatus.Held));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.History, Is.SameAs(history));
            Assert.That(test.Session.Current, Is.SameAs(before));
            Assert.That(test.Port.CapabilityChecks, Is.Zero);
            CollectionAssert.AreEqual(history.File.Read.CopyBytes(), test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [Test]
        public void PriorVerifiedStartPreservesClosedIntervalConsumptionAndTheOriginalState()
        {
            var source = Source();
            var test = new Scenario(source);
            var before = Running(source);
            var payload = before.Payload;
            var start = test.Observe(source, new ProgressSaveEnvelope(before.Header, new ProgressSavePayload(payload.Provenance,
                payload.State, payload.Facts, payload.Time, new ProgressSaveObservation(0, ProgressSaveObservation.Measurement.Measured, 0, null),
                new ProgressSaveLifecycle(false, true, false, false, 0, null, null),
                new ProgressSaveCapture(payload.Capture.GameplayRevision, 0), payload.Ledger)));
            var history = test.Observe(source, test.Closed(source));
            var result = test.Evaluate(history, start);

            Assert.That(result.Status, Is.EqualTo(OfflineEligibilityStatus.Eligible));
            Assert.That(result.Start, Is.SameAs(start));
            Assert.That(result.History, Is.SameAs(history));
            Assert.That(result.Interval, Is.SameAs(history.Candidate.Payload.Ledger.Intervals.Single()));
            Assert.That(result.Interval.Consumed, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(result.Start.File.Original.Payload.Time.HeadConsumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.History.File.Original.Payload.Time.HeadConsumed, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void ExplicitBackupSelectionAloneCannotAuthorizeOfflineProcessing()
        {
            var source = Source();
            var test = new Scenario(source);
            var before = test.Session.Current;
            var backup = test.Observe(source, test.Closed(source), backup: true);
            var result = test.Evaluate(backup);

            Assert.That(backup.Status, Is.EqualTo(Decision.BackupReady));
            Assert.That(result.Status, Is.EqualTo(OfflineEligibilityStatus.Held));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("OfflineBackupLineageUnresolved"));
            Assert.That(result.History.File.Original.Payload.Ledger.Intervals.Single().Consumed, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(test.Port.CapabilityChecks, Is.Zero);
            Assert.That(test.Session.Current, Is.SameAs(before));
            CollectionAssert.AreEqual(backup.File.Read.CopyBytes(), test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        [Test]
        public void ProfileFingerprintIsComputedFromExactValidatedBytes()
        {
            var text = PolicyText();
            var withBom = "\uFEFF" + text;
            var policy = ReadPolicy(withBom);
            Assert.That(policy.Version, Is.EqualTo(PrototypeSupplyTestData.Hash(withBom)));
            Assert.That(policy.Version, Is.Not.EqualTo(ReadPolicy(text).Version));
            Assert.That(OfflinePolicySource.Read(new byte[] { 255 }, new OfflinePolicyJsonReader()).Error.Code, Is.EqualTo("InvalidEncoding"));
            Assert.That(OfflinePolicySource.Read(Encoding.UTF8.GetBytes("{}"), new OfflinePolicyJsonReader()).IsValid, Is.False);
        }

        internal static ProgressSaveSource Source(int revision = 1, bool offline = true, bool register = true,
            Func<string, string> changePolicy = null)
        {
            var flag = offline ? "true" : "false";
            return ProgressSaveGameplayValidationTests.Source(revision,
                configurationChange: text => text.Replace("\"featureFlags\": [", "\"featureFlags\": [{\"id\":\"feature-0003\",\"requested\":" + flag + "},"),
                policyChange: changePolicy, changeSupport: support =>
                {
                    if (register) { support.Add(new FeatureSupportInput.Registration("feature-0003", "Test.Offline")); }
                });
        }

        private static string PolicyText() => File.ReadAllText(Path.Combine(PrototypeSupplyTestData.Project, "AI", "00_Project", "OFFLINE_POLICY.json"));

        private static OfflinePolicySource ReadPolicy(string text) =>
            Valid(OfflinePolicySource.Read(Encoding.UTF8.GetBytes(text), new OfflinePolicyJsonReader()));

        internal sealed class Scenario
        {
            private readonly ProgressSaveDocumentWriter _codec = new ProgressSaveDocumentWriter();
            private readonly ProgressSaveKey _owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            internal readonly OfflinePolicySource Policy;
            internal readonly ProgressSaveAdmission Admission = new ProgressSaveAdmission();
            internal readonly FixedClock Clock = new FixedClock();
            internal readonly GameSession Session;
            internal readonly ProgressSaveAdmission.Binding Binding;
            internal readonly SessionProgressSave Save;
            internal readonly PortDouble Port;

            internal Scenario(ProgressSaveSource current, bool otherSlot = false, OfflinePolicySource policy = null)
            {
                Policy = policy ?? ReadPolicy(PolicyText());
                var data = new PrototypeSupplyTestData();
                Session = Valid(GameSession.Create(current.Definition, data.Configuration.Catalog, data.Configuration.Graph,
                    new ConfigurationJsonCodec(), Clock));
                var owner = otherSlot ? Valid(ProgressSaveKey.Create("game-0003", "slot-0002")) : _owner;
                Binding = Valid(Admission.Bind(owner, Session, current, true, out _));
                Port = new PortDouble(new StorageOperation(_owner, Guid.NewGuid()))
                {
                    Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | StorageGuarantees.AtomicReplaceWithBackup
                };
                Save = new SessionProgressSave(Admission, Port, _codec);
            }

            internal Result Observe(ProgressSaveSource source, ProgressSaveEnvelope envelope, bool backup = false)
            {
                var operation = new StorageOperation(_owner, Guid.NewGuid());
                Port.UseOperation(operation);
                Port.Put(backup ? StorageFileId.PreviousNormal : StorageFileId.Current, Valid(_codec.Encode(envelope)));
                var observation = new ProgressSaveStorageObserver(Port, _codec).Observe(operation, source, true, (_, _, _) =>
                    FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(new ProgressSaveStorageObserver.Evidence(source, envelope)));
                var recovery = new ProgressSaveRecovery();
                var basis = recovery.Decide(observation, source, true, EvidenceState.Clear);
                Assert.That(basis.Status, Is.EqualTo(backup ? Decision.BackupAvailable : Decision.ReadReady),
                    basis.Diagnostic == null ? null : basis.Diagnostic.Code);
                return backup ? recovery.SelectBackup(basis, basis.ReadVersion, source, true, EvidenceState.Clear) : basis;
            }

            internal OfflineIntervalEligibility Evaluate(Result history, Result start = null) =>
                Save.EvaluateOfflineInterval(Binding, Session.Current.Gameplay.State.Stamp, history, 1, Policy, start);

            internal ProgressSaveEnvelope Open(ProgressSaveSource source, long startUtcTicks = 0)
            {
                var envelope = Running(source);
                var payload = envelope.Payload;
                var observation = new ProgressSaveObservation(payload.Observation.Revision, payload.Observation.UtcStatus,
                    startUtcTicks, payload.Observation.Diagnostic);
                var captured = new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(payload.Provenance,
                    payload.State, payload.Facts, payload.Time, observation, payload.Lifecycle, payload.Capture, payload.Ledger));
                var start = new ProgressSaveLedger.Boundary(new string('a', 32), payload.Ledger.GenerationId, observation.Revision,
                    ProgressSaveLedger.BoundaryRole.Observation, observation.UtcStatus, observation.UtcTicks, observation.Diagnostic, false);
                return ReplaceInterval(captured, new ProgressSaveLedger.Interval(1, start, null, null, null, Recorded(source),
                    Array.Empty<ProgressSaveLedger.DispositionSpan>(), ExactValue.Zero));
            }

            internal ProgressSaveEnvelope Closed(ProgressSaveSource source)
            {
                var envelope = Offline(source);
                var interval = envelope.Payload.Ledger.Intervals.Single();
                return ReplaceInterval(envelope, new ProgressSaveLedger.Interval(interval.Ordinal, interval.Start, interval.End,
                    interval.Diagnostic, interval.RawDuration, Recorded(source), interval.Spans, interval.Consumed));
            }

            internal ProgressSaveLedger.PolicySource Recorded(ProgressSaveSource source) => new ProgressSaveLedger.PolicySource(
                source.Provenance.DefinitionIdentity, source.Provenance.SupportIdentity, Policy.Policy.OfflinePolicySchema, Policy.Version);

            internal static ProgressSaveEnvelope ReplaceInterval(ProgressSaveEnvelope envelope, ProgressSaveLedger.Interval interval)
            {
                var payload = envelope.Payload;
                var prior = payload.Ledger;
                var ledger = new ProgressSaveLedger(prior.LineageId, prior.GenerationId, prior.GenerationSequence, prior.ParentGenerationId,
                    2, prior.Checkpoint, prior.PriorGenerations, new[] { interval }, prior.Receipts);
                return new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts, payload.Time,
                    payload.Observation, payload.Lifecycle, payload.Capture, ledger));
            }
        }
    }
}
