using System;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionTimeModelTests
    {
        [Test]
        public void ZeroObservation_IsNoOpWithoutReceiptOrProduction()
        {
            var data = new ProductionTransitionTestData();
            var before = data.Queue(data.Initial);
            var result = GameplayModelTestData.Valid(new SessionTimeModel(data.Policy).Append(before, data.Segment(data.Initial, 1, "0"), new NumericBudget()));
            Assert.That(result, Is.SameAs(before));
            Assert.That(result.Pending.Count, Is.EqualTo(0));
            Assert.That(result.LastCompletedReceipt, Is.EqualTo(0));
            Assert.That(data.Initial.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void QueueAndPermissions_DefensivelyCopyCallerCollections()
        {
            var data = new ProductionTransitionTestData();
            var ids = new[] { "automation-0001" };
            var segment = data.Segment(data.Initial, 1, "1", ids: ids);
            var list = new List<GameplayTimeSegment> { segment };
            var time = new SessionTimeState(data.Initial.State.Stamp, ExactValue.Zero, ExactValue.Zero, 0, ExactValue.Zero, list);
            ids[0] = "automation-0002";
            list.Clear();
            Assert.That(time.Pending.Count, Is.EqualTo(1));
            Assert.That(segment.ProductionIds[0], Is.EqualTo("automation-0001"));
            Assert.Throws<NotSupportedException>(() => ((IList<GameplayTimeSegment>)time.Pending).Clear());
            Assert.That(data.Advance(data.Initial, time).Gameplay.Acquired, Is.EqualTo(ExactValue.One));
        }

        [TestCase("receipt", "OutOfOrder")]
        [TestCase("duplicate", "AlreadyApplied")]
        [TestCase("route", "InvalidTimeRoute")]
        [TestCase("owner", "SessionOwnerMismatch")]
        [TestCase("definition", "SessionOwnerMismatch")]
        [TestCase("duration", "InvalidDuration")]
        [TestCase("unknown", "UnknownContentReference")]
        [TestCase("ids", "DuplicateGameplayContent")]
        public void InvalidAppend_PreservesOriginalQueue(string kind, string code)
        {
            var data = new ProductionTransitionTestData();
            var before = data.Queue(data.Initial, data.Segment(data.Initial, 1, "1"));
            GameplayStamp stamp = data.Initial.State.Stamp;
            if (kind == "owner" || kind == "definition")
            {
                stamp = new GameplayStamp(kind == "owner" ? new GameplayStamp.Scope() : stamp.Owner, stamp.Evaluation,
                    kind == "definition" ? "other-definition" : stamp.DefinitionIdentity, 0);
            }
            var segment = new GameplayTimeSegment(stamp, kind == "receipt" ? 3 : kind == "duplicate" ? 1 : 2,
                kind == "route" ? (GameplayTimeRoute)99 : GameplayTimeRoute.Running,
                kind == "duration" ? ExactValue.Create(-1, 1) : ExactValue.One,
                kind == "unknown" ? new[] { "automation-9999" } : kind == "ids" ? new[] { "automation-0001", "automation-0001" } : new string[0]);
            ConfigurationTestData.Error(new SessionTimeModel(data.Policy).Append(before, segment, new NumericBudget()), code);
            Assert.That(before.Pending.Count, Is.EqualTo(1));
            Assert.That(before.Pending[0].Receipt, Is.EqualTo(1));
            Assert.That(before.LastCompletedReceipt, Is.EqualTo(0));
        }

        [Test]
        public void PendingCapacity_IsSeparateFromBatchLimitAndAllowsSmallPrefix()
        {
            var data = new ProductionTransitionTestData(0);
            var segments = new List<GameplayTimeSegment>();
            for (int index = 1; index <= SessionTimeState.MaximumPendingSegments; index++)
            {
                segments.Add(data.Segment(data.Initial, index, "1"));
            }
            var time = data.Queue(data.Initial, segments.ToArray());
            ConfigurationTestData.Error(new SessionTimeModel(data.Policy).Append(time, data.Segment(data.Initial, 4097, "1"), new NumericBudget()), "PendingTimeCapacityExceeded");
            var result = data.Advance(data.Initial, time);
            Assert.That(result.Time.Pending.Count, Is.EqualTo(4095));
            Assert.That(result.Time.LastCompletedReceipt, Is.EqualTo(1));
            Assert.That(time.Pending.Count, Is.EqualTo(4096));
        }

        [Test]
        public void SequenceExhaustion_DoesNotWrapOrErasePending()
        {
            var data = new ProductionTransitionTestData();
            var time = new SessionTimeState(data.Initial.State.Stamp, ExactValue.Zero, ExactValue.Zero, long.MaxValue, ExactValue.Zero, new GameplayTimeSegment[0]);
            ConfigurationTestData.Error(new SessionTimeModel(data.Policy).Append(time, data.Segment(data.Initial, long.MaxValue, "1"), new NumericBudget()), "TimeSequenceExhausted");
            Assert.That(time.LastCompletedReceipt, Is.EqualTo(long.MaxValue));
        }

        [TestCase(0)]
        [TestCase(129)]
        public void BatchCountBeyondLimit_IsRejected(int count)
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "1"));
            ConfigurationTestData.Error(new AutomaticProductionTransition(data.States).CreateCandidate(data.Initial, time,
                data.Command(data.Initial, time, count), new NumericBudget()), "TimeBatchLimitExceeded");
        }

        [TestCase("0")]
        [TestCase("2")]
        public void InvalidPartialLength_DoesNotConsumePrefix(string duration)
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "1"));
            ConfigurationTestData.Error(new AutomaticProductionTransition(data.States).CreateCandidate(data.Initial, time,
                data.Command(data.Initial, time, duration: duration), new NumericBudget()), "InvalidDuration");
            Assert.That(time.HeadConsumed, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void CompletedOrPartiallyConsumedReceipt_CannotBeAppliedAgain()
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "1"));
            var command = data.Command(data.Initial, time);
            var handler = new AutomaticProductionTransition(data.States);
            var partial = data.Advance(data.Initial, time, duration: "2/5");
            ConfigurationTestData.Error(handler.CreateCandidate(partial.Gameplay.Snapshot, partial.Time, command, new NumericBudget()), "AlreadyApplied");
            var done = data.Advance(partial.Gameplay.Snapshot, partial.Time);
            ConfigurationTestData.Error(handler.CreateCandidate(done.Gameplay.Snapshot, done.Time, command, new NumericBudget()), "AlreadyApplied");
            Assert.That(done.Gameplay.Snapshot.State.Balance, Is.EqualTo(ExactValue.One));
            Assert.That(data.Advance(data.Initial, time).Gameplay.Acquired, Is.EqualTo(ExactValue.One));
        }

        [TestCase("receipt", "OutOfOrder")]
        [TestCase("offset", "OutOfOrder")]
        [TestCase("revision", "StaleSessionRevision")]
        [TestCase("time-revision", "StaleSessionRevision")]
        public void FutureOrStaleCursor_IsRejected(string kind, string code)
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "1"));
            var stamp = data.Initial.State.Stamp;
            var later = new GameplayStamp(stamp.Owner, stamp.Evaluation, stamp.DefinitionIdentity, 1);
            var command = new ProductionAdvanceCommand(kind == "revision" ? later : stamp, kind == "receipt" ? 2 : 1,
                kind == "offset" ? ProductionTransitionTestData.N("1/2") : ExactValue.Zero, 1);
            if (kind == "time-revision")
            {
                time = new SessionTimeState(later, time.ActivePlay, time.Simulation, 0, time.HeadConsumed, time.Pending);
            }
            ConfigurationTestData.Error(new AutomaticProductionTransition(data.States).CreateCandidate(data.Initial, time, command, new NumericBudget()), code);
        }

        [Test]
        public void LaterRecordOverflow_ReturnsNoGameplayOrTimeCandidate()
        {
            var data = new ProductionTransitionTestData();
            BigInteger maximum = BigInteger.Pow(10, 4096) - 1;
            ExactValue amount = ExactValue.Create(maximum, 1);
            var stamp = data.Initial.State.Stamp;
            var rows = new List<AutomationState>(data.Initial.State.Automations);
            var oldGroup = rows[0].Groups[0];
            rows[0] = new AutomationState("automation-0001", 2, 1, new[] { new ProductionGroup(oldGroup.AutomationId,
                oldGroup.ResourceId, oldGroup.DefinitionIdentity, 2, oldGroup.Period, oldGroup.Production, ExactValue.Zero) });
            var records = new List<AutomationFacts>(data.Initial.Facts.Automations);
            records[0] = new AutomationFacts("automation-0001", 1, amount, amount, maximum);
            var before = GameplayModelTestData.Valid(data.States.Validate(new GameStateSnapshot(stamp, data.Policy.ResourceId, ExactValue.Zero, rows),
                new FactSnapshot(stamp, data.Policy.ResourceId, 0, ExactValue.Zero, amount, amount, amount, records), new NumericBudget()));
            var time = data.Queue(before, data.Segment(before, 1, "1"));
            ConfigurationTestData.Error(new AutomaticProductionTransition(data.States).CreateCandidate(before, time,
                data.Command(before, time), new NumericBudget()), "NumericLimitExceeded");
            Assert.That(before.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(before.Facts.ProductionAcquired, Is.EqualTo(amount));
            Assert.That(time.LastCompletedReceipt, Is.EqualTo(0));
        }

        [Test]
        public void InvalidAxesOrHead_IsRejectedBeforeProduction()
        {
            var data = new ProductionTransitionTestData();
            var segment = data.Segment(data.Initial, 1, "1");
            var axes = new SessionTimeState(data.Initial.State.Stamp, ExactValue.One, ExactValue.Zero, 0, ExactValue.Zero, new[] { segment });
            var head = new SessionTimeState(data.Initial.State.Stamp, ExactValue.Zero, ExactValue.Zero, 0, ExactValue.One, new[] { segment });
            var handler = new AutomaticProductionTransition(data.States);
            ConfigurationTestData.Error(handler.CreateCandidate(data.Initial, axes, data.Command(data.Initial, axes), new NumericBudget()), "InconsistentGameTime");
            ConfigurationTestData.Error(handler.CreateCandidate(data.Initial, head, data.Command(data.Initial, head), new NumericBudget()), "InvalidProgress");
        }

        [Test]
        public void OfflineRoute_IsNeverApprovedByProductionCalculator()
        {
            var test = new SessionProgressRestoreTests.Scenario();
            var source = test.Game.Binding.Source;
            var envelope = ProgressSaveRestoreValidationTests.Offline(source);
            test.Put(StorageFileId.Current, envelope);
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation, (_, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(source, envelope))));
            var before = Valid(test.Restore.Apply(preparation)).Snapshot;
            var time = ((VerifiedProgressRestore.BoundProgress)before.Gameplay.Facts.RestoreEvidence).Time;
            Assert.That(time.Pending[0].Route, Is.EqualTo(GameplayTimeRoute.OfflineAccepted));

            var catalog = new PrototypeSupplyTestData().Configuration.Catalog;
            var states = new GameplayStateValidator(catalog, source.Definition.Policy, source.Definition.DefinitionIdentity);
            var command = new ProductionAdvanceCommand(before.Gameplay.State.Stamp, time.Pending[0].Receipt, time.HeadConsumed, 1, null);
            var result = new AutomaticProductionTransition(states).CreateCandidate(before.Gameplay, time, command, new NumericBudget());

            ConfigurationTestData.Error(result, "OfflineSettlementRequired");
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
        }
    }
}
