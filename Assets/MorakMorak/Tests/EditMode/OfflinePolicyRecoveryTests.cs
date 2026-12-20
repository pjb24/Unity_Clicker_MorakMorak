using System;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflinePolicyRecoveryTests
    {
        [Test]
        public void ChangedCurrentProfileUsesTheOriginalCapRateAndExactRemainingApproval()
        {
            var test = new Fixture();
            int lookups = 0;
            var allocation = Valid(test.Recover(version =>
            {
                lookups++;
                Assert.That(version, Is.EqualTo(test.Historical.Version));
                return test.Historical;
            }));
            Assert.That(lookups, Is.EqualTo(1));
            Assert.That(allocation.Policy, Is.SameAs(test.Historical));
            Assert.That(allocation.Policy.Policy.Rate, Is.EqualTo(N("2/3")));
            Assert.That(allocation.RawDuration, Is.EqualTo(N("4")));
            Assert.That(allocation.Approved, Is.EqualTo(N("2")));
            Assert.That(allocation.Consumed, Is.EqualTo(ExactValue.One));
            Assert.That(allocation.RemainingApproved, Is.EqualTo(ExactValue.One));
            Assert.That(allocation.Excluded, Is.EqualTo(N("2")));
            Assert.That(allocation.Spans[1].Disposition, Is.EqualTo(DispositionKind.Excluded));
            Assert.That(allocation.Spans[1].Reason, Is.EqualTo("CapExceeded"));
            Assert.That(allocation.Spans[1].RawFrom, Is.EqualTo(N("2")));
            Assert.That(allocation.Spans[1].RawTo, Is.EqualTo(N("4")));

            var game = test.Game;
            var stamp = game.Session.Current.Gameplay.State.Stamp;
            Assert.That(game.Save.PrepareOfflineSettlement(game.Binding, stamp, allocation, ExactValue.One, N("2")).Error.Code,
                Is.EqualTo("InvalidDuration"));
            Assert.That(game.Save.PrepareOfflineSettlement(game.Binding, stamp, allocation, ExactValue.Zero, ExactValue.One).Error.Code,
                Is.EqualTo("OutOfOrder"));
            var settlement = Valid(game.Save.PrepareOfflineSettlement(game.Binding, stamp, allocation, ExactValue.One, ExactValue.One));
            var write = Valid(game.Save.PrepareOfflineSettlementWrite(game.Binding, settlement));
            Assert.That(write.Receipt.Span.From, Is.EqualTo(ExactValue.One));
            Assert.That(write.Receipt.Span.To, Is.EqualTo(N("2")));
            Assert.That(write.Envelope.Payload.Ledger.Intervals[0].PolicySource.OfflinePolicyVersion, Is.EqualTo(test.Historical.Version));
            Assert.That(write.Envelope.Payload.Ledger.Receipts.Count, Is.EqualTo(2));
            test.AssertUnchanged();
        }

        [TestCase("missing", "OfflinePolicySourceUnavailable")]
        [TestCase("mismatch", "OfflinePolicySourceMismatch")]
        [TestCase("no-archive", "OfflinePolicySourceMismatch")]
        [TestCase("capability", "StorageCapabilityUnavailable")]
        public void UnusableHistoricalPolicyOrCurrentAdmissionPreservesPending(string fault, string expected)
        {
            var test = new Fixture();
            Func<string, OfflinePolicySource> lookup = _ => test.Historical;
            if (fault == "missing") { lookup = _ => null; }
            if (fault == "mismatch") { lookup = _ => test.Game.Policy; }
            if (fault == "no-archive") { lookup = null; }
            if (fault == "capability") { test.Game.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup; }
            var result = test.Recover(lookup);
            Assert.That(result.Error.Code, Is.EqualTo(expected));
            test.AssertUnchanged();
        }

        [Test]
        public void RetiredOrdinalDoesNotLookUpPolicyAndNumberedSuccessorRetainsItsCursor()
        {
            var test = new Fixture(summarizedPrefix: true);
            var denied = test.Recover(_ => throw new InvalidOperationException(), ordinal: 1);
            Assert.That(denied.Error.Code, Is.EqualTo("RetiredInterval"));
            var allocation = Valid(test.Recover(_ => test.Historical, ordinal: 2));
            var game = test.Game;
            var head = Valid(game.Save.PrepareOfflineHead(game.Binding, game.Session.Current.Gameplay.State.Stamp,
                allocation, ExactValue.One, ExactValue.One));
            Assert.That(head.Span.IntervalOrdinal, Is.EqualTo(2));
            Assert.That(head.Span.To, Is.EqualTo(N("2")));
            Assert.That(test.Basis.Candidate.Payload.Ledger.Checkpoint.RetiredThroughIntervalOrdinal, Is.EqualTo(1));
            test.AssertUnchanged();
        }

        [Test]
        public void SessionHostContinuesTheExactRecoveredCursorAndDeliversOnlyItsRemainder()
        {
            var test = new Fixture();
            var game = test.Game;
            ConfigureStaging(game);
            game.Port.PublishOverride = (lease, request) => Rotate(game, lease, request);
            var policy = Valid(new SavePolicyJsonReader().Parse(File.ReadAllText(Path.Combine(
                PrototypeSupplyTestData.Project, "AI", "00_Project", "SAVE_POLICY.json"))));
            var requests = new SessionSaveRequests(game.Binding, game.Save, game.Clock, policy);
            using (var host = new SessionLifecycleBinding(game.Session, saveRequests: requests))
            {
                Assert.That(host.EnableProductSaving(test.Applied, offlinePolicy: game.Policy,
                    findOfflinePolicy: _ => test.Historical), Is.Null);
                int notifications = 0;
                host.OfflineSettled += _ => notifications++;
                GameSessionTestData.Success(host.Tick());
                Assert.That(host.LastOfflineSettlement.Receipt.Span.From, Is.EqualTo(ExactValue.One));
                Assert.That(host.LastOfflineSettlement.Receipt.Span.To, Is.EqualTo(N("2")));
                Assert.That(host.LastOfflineSettlement.Basis.Candidate.Payload.Ledger.Receipts.Count, Is.EqualTo(2));
                Assert.That(host.LastOfflineSettlement.Basis.Candidate.Payload.Ledger.Intervals[0].Spans[1].Reason, Is.EqualTo("CapExceeded"));
                GameSessionTestData.Success(host.Tick());
                Assert.That(host.CaptureInput().IsValid, Is.True);
                Assert.That(notifications, Is.EqualTo(1));
            }
        }

        [TestCase(false, "OfflinePolicySourceUnavailable")]
        [TestCase(true, "OfflinePolicySourceMismatch")]
        public void SessionHostHoldsTheRecoveredRemainderWithoutTheRecordedPolicy(bool returnCurrent, string expected)
        {
            var test = new Fixture();
            var game = test.Game;
            var policy = Valid(new SavePolicyJsonReader().Parse(File.ReadAllText(Path.Combine(
                PrototypeSupplyTestData.Project, "AI", "00_Project", "SAVE_POLICY.json"))));
            var requests = new SessionSaveRequests(game.Binding, game.Save, game.Clock, policy);
            int lookups = 0, stages = 0, publishes = 0, payments = 0;
            string requestedVersion = null;
            game.Port.StageTemporary = (_, _) =>
            {
                stages++;
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("UnexpectedTemporary", "storage.temporary"));
            };
            game.Port.PublishOverride = (_, _) =>
            {
                publishes++;
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("UnexpectedPublication", "storage.publish"));
            };

            using (var host = new SessionLifecycleBinding(game.Session, saveRequests: requests))
            {
                Assert.That(host.EnableProductSaving(test.Applied, offlinePolicy: game.Policy, findOfflinePolicy: version =>
                {
                    lookups++;
                    requestedVersion = version;
                    return returnCurrent ? game.Policy : null;
                }), Is.Null);
                host.OfflineSettled += _ => payments++;
                GameSessionTestData.Success(host.Tick());
                GameSessionTestData.Success(host.Tick());
                Assert.That(host.LastOfflineDiagnostic.Code, Is.EqualTo(expected));
                Assert.That(host.CaptureInput().Error.Code, Is.EqualTo("OfflineSettlementRequired"));
                Assert.That(host.LastOfflineSettlement, Is.Null);
                Assert.That(lookups, Is.EqualTo(1));
                Assert.That(requestedVersion, Is.EqualTo(test.Historical.Version));
                var retained = Valid(test.Recover(_ => test.Historical));
                Assert.That(retained.Consumed, Is.EqualTo(ExactValue.One));
                Assert.That(retained.RemainingApproved, Is.EqualTo(ExactValue.One));
                Assert.That(retained.Excluded, Is.EqualTo(N("2")));
                test.AssertUnchanged();
            }
            test.AssertFilesUnchanged();
            Assert.That(stages, Is.Zero);
            Assert.That(publishes, Is.Zero);
            Assert.That(payments, Is.Zero);
        }

        private sealed class Fixture
        {
            private readonly StorageFileRead _current;
            private readonly StorageFileRead _previous;
            private readonly SessionReadSnapshot _live;

            internal Fixture(bool summarizedPrefix = false)
            {
                var previous = new SessionOfflineProductionCalculationTests.Fixture("2", "3", capSeconds: 2);
                var original = previous.Game;
                Historical = original.Policy;
                ConfigureStaging(original);
                original.Port.PublishOverride = (lease, request) => Rotate(original, lease, request);
                var write = OfflineSettlementWriteTests.Prepare(previous);
                var published = original.Save.PublishOfflineWrite(original.Save.StageOfflineSettlement(write));
                Assert.That(published.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                var saved = published.ConfirmedEnvelope;
                if (summarizedPrefix) { saved = WithRetiredZeroConsumptionPrefix(saved); }
                Game = new Scenario(original.Binding.Source);
                Game.Clock.UtcTicks = original.Clock.UtcTicks;
                Basis = SessionOfflineQueueTests.Restore(Game, Game.Binding.Source, saved, out var applied,
                    previous: write.Queue.Boundary.Basis.File.Original);
                Applied = applied;
                _current = Game.Port.Stored(StorageFileId.Current);
                _previous = Game.Port.Stored(StorageFileId.PreviousNormal);
                _live = Game.Session.Current;
            }

            internal Scenario Game { get; }
            internal OfflinePolicySource Historical { get; }
            internal ProgressSaveRecovery.Result Basis { get; }
            internal SessionProgressRestore.Applied Applied { get; }

            internal FeatureValidationResult<OfflineIntervalAllocation> Recover(Func<string, OfflinePolicySource> lookup, long ordinal = 1) =>
                Game.Save.PrepareRecoveredOfflineAllocation(Game.Binding, Game.Session.Current.Gameplay.State.Stamp, Basis, ordinal, Game.Policy, lookup);

            internal void AssertUnchanged()
            {
                Assert.That(Game.Session.Current, Is.SameAs(_live));
                Assert.That(Basis.Candidate.Payload.Time.HeadConsumed, Is.EqualTo(ExactValue.One));
                Assert.That(Basis.Candidate.Payload.Ledger.Receipts[0].Span.To, Is.EqualTo(ExactValue.One));
                Assert.That(Basis.Candidate.Payload.Ledger.Intervals[0].Consumed, Is.EqualTo(ExactValue.One));
                AssertFilesUnchanged();
            }

            internal void AssertFilesUnchanged()
            {
                Assert.That(_previous.State.Exists, Is.True);
                Assert.That(Game.Port.Stored(StorageFileId.Current), Is.SameAs(_current));
                Assert.That(Game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(_previous));
            }
        }

        private static ProgressSaveEnvelope WithRetiredZeroConsumptionPrefix(ProgressSaveEnvelope envelope)
        {
            var payload = envelope.Payload;
            var original = payload.Ledger;
            var interval = original.Intervals[0];
            var span = original.Receipts[0];
            var pending = payload.Time.Pending[0];
            var oldTime = payload.Time;
            var queueSpan = new ProgressSaveTime.OfflineSpan(2, pending.OfflineSpan.From, pending.OfflineSpan.To);
            var time = new ProgressSaveTime(oldTime.ActivePlay, oldTime.Simulation, oldTime.LastCompletedReceipt, oldTime.HeadConsumed, new[]
            {
                new ProgressSaveTime.PendingSegment(pending.Receipt, pending.Route, pending.Duration, pending.ProductionIds, pending.Context, queueSpan)
            });
            var checkpoint = new HistoryCheckpoint(1, ExactValue.Zero, Array.Empty<ProductionDelta>(), original.Checkpoint.GenerationAnchor);
            var ledger = new ProgressSaveLedger(original.LineageId, original.GenerationId, original.GenerationSequence, original.ParentGenerationId, 3,
                checkpoint, original.PriorGenerations,
                new[] { new Interval(2, interval.Start, interval.End, interval.Diagnostic, interval.RawDuration, interval.PolicySource, interval.Spans, interval.Consumed) },
                new[] { new SettlementReceipt(new ProgressSaveTime.OfflineSpan(2, span.Span.From, span.Span.To), span.GenerationId, span.GameplayRevision, span.AutomationDeltas) });
            return new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts, time,
                payload.Observation, payload.Lifecycle, payload.Capture, ledger));
        }
    }
}
