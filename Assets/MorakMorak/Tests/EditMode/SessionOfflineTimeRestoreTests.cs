using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using static MorakMorak.Tests.EditMode.SessionProgressRestoreTests;
using PublicationStatus = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionOfflineTimeRestoreTests
    {
        [Test]
        public void RestoreAndRotatePreservePartiallyConsumedApprovedSpanAheadOfNewRunningTime()
        {
            var test = new Scenario();
            var source = test.Game.Binding.Source;
            var witness = Offline(source);
            var original = test.Put(StorageFileId.Current, Offline(source));
            var session = test.Game.Session;
            var preparation = test.Begin();
            var basis = Valid(test.Restore.Read(preparation, (_, _, _) => Evidence(source, witness)));
            test.Game.Clock.Counter = 300;
            var applied = Valid(test.Restore.Apply(preparation));
            Assert.That(applied.Snapshot.Gameplay.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Create(3, 4)));
            Assert.That(applied.Snapshot.ActivePlay, Is.EqualTo(Seconds(4)));
            Assert.That(applied.Snapshot.Simulation, Is.EqualTo(Seconds(6)));

            test.Game.Evaluate(300);
            test.Game.Clock.Counter = 303;
            Assert.That(session.Observe().IsSuccessful, Is.True);
            Assert.That(session.Advance(2).Error.Code, Is.EqualTo("OfflineSettlementRequired"));
            var captured = Valid(session.CaptureProgress(test.Game.Binding.Owner, source)).Time;
            AssertOfflineHead(captured);
            Assert.That(captured.Pending[1].Route, Is.EqualTo(ProgressSaveTime.PendingRoute.Running));
            Assert.That(captured.Pending[1].Duration, Is.EqualTo(ExactValue.One));

            var ticket = test.Game.Evaluate(390).Request.Ticket;
            test.Game.Port.UseOperation(ticket.Operation);
            var observed = new ProgressSaveStorageObserver(test.Game.Port, new ProgressSaveDocumentWriter())
                .Observe(ticket.Operation, source, true, (_, _, _) => Evidence(source, witness));
            var predecessor = new ProgressSaveRecovery().Decide(observed, source, true, EvidenceState.Clear);
            var saved = test.Game.Save.Execute(Valid(test.Game.Save.Seal(ticket, StoragePublishMode.Rotate, predecessor)));
            Assert.That(saved.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            var stored = saved.Finalization.Verification.VerifiedCurrent;
            AssertOfflineHead(stored.Payload.Time);
            Assert.That(stored.Payload.Ledger.ParentGenerationId, Is.EqualTo(basis.Candidate.Payload.Ledger.GenerationId));
            Assert.That(stored.Payload.Time.Simulation, Is.EqualTo(Seconds(6)));
            CollectionAssert.AreEqual(original, test.Game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());

            var restart = new Scenario();
            restart.Game.Port.Put(StorageFileId.Current, test.Game.Port.Stored(StorageFileId.Current).CopyBytes());
            var next = restart.Begin();
            Valid(restart.Restore.Read(next, (_, _, _) => Evidence(restart.Game.Binding.Source, stored)));
            Valid(restart.Restore.Apply(next));
            var roundTrip = Valid(restart.Game.Session.CaptureProgress(restart.Game.Binding.Owner, restart.Game.Binding.Source));
            AssertOfflineHead(roundTrip.Time);
            Assert.That(roundTrip.Time.Pending.Select(row => row.Route),
                Is.EqualTo(new[] { ProgressSaveTime.PendingRoute.OfflineAccepted, ProgressSaveTime.PendingRoute.Running }));
        }

        [Test]
        public void RunningPrefixSettlesWithoutDiscardingOfflineTimeOrWeightedFacts()
        {
            var test = new Scenario();
            var source = test.Game.Binding.Source;
            var witness = Offline(source);
            var time = witness.Payload.Time;
            var offline = time.Pending.Single();
            var rows = new[]
            {
                new ProgressSaveTime.PendingSegment(1, ProgressSaveTime.PendingRoute.Running, Seconds(2), offline.ProductionIds, offline.Context, null),
                new ProgressSaveTime.PendingSegment(2, offline.Route, Seconds(2), offline.ProductionIds, offline.Context,
                    new ProgressSaveTime.OfflineSpan(1, Seconds(2), Seconds(4)))
            };
            test.Put(StorageFileId.Current, WithTime(witness, new ProgressSaveTime(time.ActivePlay, time.Simulation, 0, ExactValue.Zero, rows)));
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation, (_, _, _) => Evidence(source, witness)));
            Valid(test.Restore.Apply(preparation));

            var session = test.Game.Session;
            var before = session.Current;
            Assert.That(session.Advance(2).Error.Code, Is.EqualTo("OfflineSettlementRequired"));
            Assert.That(session.Current, Is.SameAs(before));
            Assert.That(session.Advance(1).IsSuccessful, Is.True);
            var captured = Valid(session.CaptureProgress(test.Game.Binding.Owner, source));
            Assert.That(captured.Time.ActivePlay, Is.EqualTo(Seconds(6)));
            Assert.That(captured.Time.Simulation, Is.EqualTo(Seconds(8)));
            Assert.That(captured.Time.HeadConsumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(captured.Time.LastCompletedReceipt, Is.EqualTo(1));
            Assert.That(captured.Time.Pending.Single().OfflineSpan.From, Is.EqualTo(Seconds(2)));
            Assert.That(captured.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Create(9, 4)));
        }

        [TestCase("axes", "InconsistentGameTime")]
        [TestCase("boundary", "OutOfOrder")]
        [TestCase("definition", "InconsistentSaveCapture")]
        [TestCase("receipt-order", "InvalidTimeSequence")]
        [TestCase("history", "CompatibilityReviewRequired")]
        public void InvalidSourcePreservesLivePendingAndSourceBytes(string fault, string code)
        {
            var test = new Scenario();
            var source = test.Game.Binding.Source;
            var session = test.Game.Session;
            Assert.That(session.Observe().IsSuccessful, Is.True);
            test.Game.Clock.Counter = 3;
            Assert.That(session.Observe().IsSuccessful, Is.True);
            var before = session.Current;
            var pending = Valid(session.CaptureProgress(test.Game.Binding.Owner, source)).Time.Pending.Single();
            var witness = Offline(source);
            var saved = witness.Payload.Time;
            var segment = saved.Pending.Single();
            var row = new ProgressSaveTime.PendingSegment(1, segment.Route, segment.Duration,
                segment.ProductionIds, fault == "definition" ? new ProgressSaveTime.PendingContext(new string('a', 64), segment.Context.Revision) : segment.Context,
                fault == "boundary" ? new ProgressSaveTime.OfflineSpan(1, Seconds(2), Seconds(5)) : segment.OfflineSpan);
            var time = new ProgressSaveTime(saved.ActivePlay, fault == "axes" ? Seconds(7) : saved.Simulation,
                saved.LastCompletedReceipt, saved.HeadConsumed, new[] { row });
            var bytes = test.Put(StorageFileId.Current, WithTime(witness, time));
            if (fault == "receipt-order")
            {
                var json = Encoding.UTF8.GetString(bytes);
                var changed = json.Replace("\"receipt\":\"1\"", "\"receipt\":\"2\"");
                Assert.That(changed, Is.Not.EqualTo(json));
                bytes = Encoding.UTF8.GetBytes(changed);
                test.Game.Port.Put(StorageFileId.Current, bytes);
            }
            var preparation = test.Begin();
            var read = test.Restore.Read(preparation, (_, _, _) => Evidence(source, fault == "history" ? null : witness));
            Assert.That(read.Error.Code, Is.EqualTo(code));
            Assert.That(test.Game.Admission.IsActiveTicket(preparation.Operation), Is.False);
            Assert.That(session.Current, Is.SameAs(before));
            var after = Valid(session.CaptureProgress(test.Game.Binding.Owner, source)).Time.Pending.Single();
            Assert.That(after.Duration, Is.EqualTo(pending.Duration));
            Assert.That(after.Receipt, Is.EqualTo(pending.Receipt));
            CollectionAssert.AreEqual(bytes, test.Game.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [TestCase("scope", "SessionOwnerMismatch")]
        [TestCase("axes", "InconsistentGameTime")]
        [TestCase("head", "OfflineApprovalRequired")]
        [TestCase("missing", "OfflineApprovalRequired")]
        public void LiveTimeRequiresRestoredScopeAxesAndPendingCursor(string fault, string code)
        {
            var test = new Scenario();
            var source = test.Game.Binding.Source;
            test.Put(StorageFileId.Current, Offline(source));
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation, (_, _, _) => Evidence(source, Offline(source))));
            Valid(test.Restore.Apply(preparation));
            var live = test.Game.Session.Current;
            var root = ((VerifiedProgressRestore.BoundProgress)live.Gameplay.Facts.RestoreEvidence).Time;
            var current = root.Stamp;
            var stamp = fault == "scope" ? new GameplayStamp(new GameplayStamp.Scope(), current.Evaluation, current.DefinitionIdentity, current.Revision) : current;
            var simulation = fault == "axes" ? Seconds(7) : fault == "missing" ? root.ActivePlay : root.Simulation;
            var changed = new SessionTimeState(stamp, root.ActivePlay, simulation, root.LastCompletedReceipt,
                fault == "head" ? ExactValue.Zero : root.HeadConsumed, root.Pending, fault == "missing" ? null : root.RestoreEvidence);
            Assert.That(new SessionTimeModel(source.Definition.Policy).Validate(changed, new NumericBudget()).Error.Code, Is.EqualTo(code));
            Assert.That(test.Game.Session.Current, Is.SameAs(live));
        }

        private static void AssertOfflineHead(ProgressSaveTime time)
        {
            var head = time.Pending[0];
            Assert.That(time.LastCompletedReceipt, Is.Zero);
            Assert.That(time.HeadConsumed, Is.EqualTo(ExactValue.One));
            Assert.That(head.Receipt, Is.EqualTo(1));
            Assert.That(head.Route, Is.EqualTo(ProgressSaveTime.PendingRoute.OfflineAccepted));
            Assert.That(head.Duration, Is.EqualTo(Seconds(3)));
            Assert.That(head.Context.Revision, Is.EqualTo(2));
            Assert.That(head.OfflineSpan.IntervalOrdinal, Is.EqualTo(1));
            Assert.That(head.OfflineSpan.From, Is.EqualTo(ExactValue.One));
            Assert.That(head.OfflineSpan.To, Is.EqualTo(Seconds(4)));
        }

        private static ExactValue Seconds(int value) => ExactValue.Create(value, 1);

        private static ProgressSaveEnvelope WithTime(ProgressSaveEnvelope envelope, ProgressSaveTime time)
        {
            var p = envelope.Payload;
            return new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(p.Provenance, p.State, p.Facts,
                time, p.Observation, p.Lifecycle, p.Capture, p.Ledger));
        }

        private static FeatureValidationResult<ProgressSaveStorageObserver.Evidence> Evidence(ProgressSaveSource source, ProgressSaveEnvelope witness) =>
            FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(new ProgressSaveStorageObserver.Evidence(source, witness));
    }
}
