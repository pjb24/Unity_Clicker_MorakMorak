using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionOfflineQueueTests
    {
        [Test]
        public void LateForegroundStaysBehindApprovalAndPartialCandidateKeepsOriginalCursor()
        {
            var test = new Fixture(86405);
            var session = test.Game.Session;
            test.Game.Clock.Counter += 3;
            Assert.That(session.Observe().IsSuccessful, Is.True);
            var prior = session.Current;
            Assert.That(session.Advance(2).Error.Code, Is.EqualTo("OfflineSettlementRequired"));
            Assert.That(session.Current, Is.SameAs(prior));
            Assert.That(test.Prepare(ExactValue.Zero, ExactValue.One).Error.Code, Is.EqualTo("OutOfOrder"));

            var approval = Valid(test.Queue()).Single();
            Assert.That(approval.RawRange.RawTo, Is.EqualTo(Seconds(86400)));
            Assert.That(approval.ApprovedSpan.To, Is.EqualTo(Seconds(86400)));
            Assert.That(test.Allocation.Excluded, Is.EqualTo(Seconds(5)));
            Assert.That(test.Queue().Error.Code, Is.EqualTo("AlreadyApplied"));
            Assert.That(session.Advance(1, ExactValue.One).IsSuccessful, Is.True);
            Assert.That(test.Prepare(ExactValue.Zero, ExactValue.One).Error.Code, Is.EqualTo("OutOfOrder"));
            Assert.That(session.Advance(1).IsSuccessful, Is.True);
            Assert.That(session.Current.ActivePlay, Is.EqualTo(Seconds(6)));
            Assert.That(session.Current.LastCompletedReceipt, Is.EqualTo(1));
            Assert.That(session.Advance(1).Error.Code, Is.EqualTo("OfflineSettlementRequired"));

            var before = session.Current;
            var slice = Valid(test.Prepare(ExactValue.Zero, ExactValue.One));
            Assert.That(slice.Range, Is.SameAs(approval));
            Assert.That(slice.Receipt, Is.Null);
            Assert.That(slice.Span.From, Is.EqualTo(ExactValue.Zero));
            Assert.That(slice.Span.To, Is.EqualTo(ExactValue.One));
            Assert.That(slice.RemainingApproved, Is.EqualTo(Seconds(86399)));
            Assert.That(test.Prepare(ExactValue.One, ExactValue.One).Error.Code, Is.EqualTo("OutOfOrder"));
            Assert.That(test.Prepare(ExactValue.Zero, Seconds(86401)).Error.Code, Is.EqualTo("InvalidDuration"));
            Assert.That(Valid(test.Prepare(ExactValue.Zero, ExactValue.One)).Span.From, Is.EqualTo(ExactValue.Zero));
            Assert.That(session.Current, Is.SameAs(before));
            Assert.That(session.CaptureProgress(test.Game.Binding.Owner, test.Source).Error.Code, Is.EqualTo("OfflineSettlementRequired"));
            test.AssertOriginal();
        }

        [Test]
        public void BudgetFailureDuringAdmissionAndHeadPreparationDoesNotReserveOrConsume()
        {
            var test = new Fixture(4);
            Assert.That(test.Queue(Exhausted()).Error.Code, Is.EqualTo("OperationBudgetExceeded"));
            Assert.That(Valid(test.Queue()).Count, Is.EqualTo(1));
            Assert.That(test.Game.Session.Advance(1).IsSuccessful, Is.True);
            var before = test.Game.Session.Current;
            Assert.That(test.Prepare(ExactValue.Zero, ExactValue.One, Exhausted()).Error.Code, Is.EqualTo("OperationBudgetExceeded"));
            var ready = Valid(test.Prepare(ExactValue.Zero, ExactValue.One));
            Assert.That(ready.Span.From, Is.EqualTo(ExactValue.Zero));
            Assert.That(ready.RemainingApproved, Is.EqualTo(Seconds(3)));
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            test.AssertOriginal();
        }

        [Test]
        public void UnverifiedAllocationAndStaleStorageCannotSupplyAnOfflineHead()
        {
            var test = new Fixture(4);
            var held = Valid(OfflineIntervalAllocation.Prepare(test.Game.Session.Absence));
            Assert.That(held.Held, Is.EqualTo(Seconds(4)));
            var stamp = test.Game.Session.Current.Gameplay.State.Stamp;
            Assert.That(test.Game.Save.QueueOfflineInterval(test.Game.Binding, stamp, held).Error.Code, Is.EqualTo("OfflineApprovalRequired"));
            Valid(test.Queue());
            Assert.That(test.Game.Session.Advance(1).IsSuccessful, Is.True);
            test.Game.Port.Put(StorageFileId.Current, new byte[] { 1, 2, 3 });
            var before = test.Game.Session.Current;
            Assert.That(test.Prepare(ExactValue.Zero, ExactValue.One).IsValid, Is.False);
            Assert.That(test.Game.Session.Advance().Error.Code, Is.EqualTo("OfflineSettlementRequired"));
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
        }

        [Test]
        public void RestoredPartialHeadUsesApprovedCursorWithoutReenqueueingItsReceipt()
        {
            var source = Source();
            var game = new Scenario(source);
            var original = ProgressSaveRestoreValidationTests.Running(source);
            var p = original.Payload;
            var observation = new ProgressSaveObservation(0, ProgressSaveObservation.Measurement.Measured, 0, null);
            var start = game.Observe(source, new ProgressSaveEnvelope(original.Header, new ProgressSavePayload(p.Provenance, p.State, p.Facts,
                p.Time, observation, new ProgressSaveLifecycle(false, true, false, false, 0, null, null),
                new ProgressSaveCapture(p.Capture.GameplayRevision, 0), p.Ledger)));
            var envelope = game.Closed(source);
            var basis = Restore(game, source, envelope);
            var evidence = game.Evaluate(basis, start);
            var allocation = Valid(OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(evidence)));
            var stamp = game.Session.Current.Gameplay.State.Stamp;
            Assert.That(game.Save.QueueOfflineInterval(game.Binding, stamp, allocation).Error.Code, Is.EqualTo("AlreadyApplied"));
            Assert.That(game.Save.PrepareOfflineHead(game.Binding, stamp, allocation, ExactValue.One, ExactValue.One).Error.Code, Is.EqualTo("OutOfOrder"));
            var head = Valid(game.Save.PrepareOfflineHead(game.Binding, stamp, allocation, Seconds(2), ExactValue.One));
            Assert.That(head.Receipt, Is.EqualTo(1));
            Assert.That(head.Span.To, Is.EqualTo(Seconds(3)));
            Assert.That(head.RemainingApproved, Is.EqualTo(ExactValue.One));
            Assert.That(game.Session.Current.Simulation, Is.EqualTo(Seconds(6)));
        }

        [Test]
        public void HeadRechecksCurrentStorageAdmission()
        {
            var test = new Fixture(4);
            Valid(test.Queue());
            Assert.That(test.Game.Session.Advance(1).IsSuccessful, Is.True);
            var before = test.Game.Session.Current;
            var capabilities = test.Game.Port.Capabilities;
            test.Game.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup;
            Assert.That(test.Prepare(ExactValue.Zero, ExactValue.One).IsValid, Is.False);
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            test.Game.Port.Capabilities = capabilities;
            Assert.That(Valid(test.Prepare(ExactValue.Zero, ExactValue.One)).Span.From, Is.EqualTo(ExactValue.Zero));
            test.AssertOriginal();
        }

        private static ExactValue Seconds(int value) => ExactValue.Create(value, 1);

        private static NumericBudget Exhausted()
        {
            var budget = new NumericBudget();
            while (budget.Operations < NumericBudget.MaximumOperations) { budget.Consume(); }
            return budget;
        }

        internal static ProgressSaveRecovery.Result Restore(Scenario test, ProgressSaveSource source, ProgressSaveEnvelope envelope) =>
            Restore(test, source, envelope, out _);

        internal static ProgressSaveRecovery.Result Restore(Scenario test, ProgressSaveSource source, ProgressSaveEnvelope envelope,
            out SessionProgressRestore.Applied applied, ProgressSaveEnvelope previous = null)
        {
            var codec = new ProgressSaveDocumentWriter();
            test.Port.Put(StorageFileId.Current, Valid(codec.Encode(envelope)));
            if (previous != null) { test.Port.Put(StorageFileId.PreviousNormal, Valid(codec.Encode(previous))); }
            var coordinator = new SessionProgressRestore(test.Admission, test.Port, codec);
            var preparation = Valid(coordinator.Begin(test.Binding, test.Binding.Owner, "offline queue test"));
            test.Port.UseOperation(preparation.Operation);
            var basis = Valid(coordinator.Read(preparation, (file, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(source, previous != null && file.Equals(StorageFileId.PreviousNormal) ? previous : envelope))));
            applied = Valid(coordinator.Apply(preparation));
            test.Port.AcceptFreshOperation = true;
            return basis;
        }

        private sealed class Fixture
        {
            internal readonly ProgressSaveSource Source = OfflineIntervalEligibilityTests.Source();
            internal readonly Scenario Game;
            internal readonly OfflineIntervalAllocation Allocation;
            private readonly byte[] _original;

            internal Fixture(int elapsed)
            {
                Game = new Scenario(Source);
                Game.Clock.UtcTicks = elapsed * TimeSpan.TicksPerSecond;
                var basis = Restore(Game, Source, Game.Open(Source));
                _original = Game.Port.Stored(StorageFileId.Current).CopyBytes();
                Allocation = Valid(OfflineIntervalAllocation.Prepare(Game.Session.Absence, Game.Evaluate(basis)));
            }

            internal FeatureValidationResult<IReadOnlyList<OfflineQueueRange>> Queue(NumericBudget budget = null) =>
                Game.Save.QueueOfflineInterval(Game.Binding, Game.Session.Current.Gameplay.State.Stamp, Allocation, budget);

            internal FeatureValidationResult<OfflineHeadSlice> Prepare(ExactValue from, ExactValue duration, NumericBudget budget = null) =>
                Game.Save.PrepareOfflineHead(Game.Binding, Game.Session.Current.Gameplay.State.Stamp, Allocation, from, duration, budget);

            internal void AssertOriginal() => CollectionAssert.AreEqual(_original, Game.Port.Stored(StorageFileId.Current).CopyBytes());
        }
    }
}
