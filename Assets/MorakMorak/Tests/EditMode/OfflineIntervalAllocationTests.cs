using System;
using System.IO;
using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Contracts.ProgressSaveObservation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using Range = MorakMorak.Application.OfflineIntervalAllocation.EligibilityRange;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineIntervalAllocationTests
    {
        [TestCase(0, 5, 0, 5)]
        [TestCase(86400, 86399, 86399, 0)]
        [TestCase(86400, 86400, 86400, 0)]
        [TestCase(86400, 86401, 86400, 1)]
        public void FiniteCapGrantsOnlyTheEarliestEligibleTime(int limit, int seconds, int approved, int excluded)
        {
            var result = Valid(OfflineIntervalAllocation.Allocate(Seconds(seconds), Policy(limit), new[] { Eligible(0, seconds) }));
            Assert.That(result.RawDuration, Is.EqualTo(Seconds(seconds)));
            Assert.That(result.Approved, Is.EqualTo(Seconds(approved)));
            Assert.That(result.Excluded, Is.EqualTo(Seconds(excluded)));
            Assert.That(result.Held, Is.EqualTo(ExactValue.Zero));
            if (excluded != 0)
            {
                var tail = result.Spans.Last();
                Assert.That(tail.RawFrom, Is.EqualTo(Seconds(approved)));
                Assert.That(tail.RawTo, Is.EqualTo(Seconds(seconds)));
                Assert.That(tail.Reason, Is.EqualTo("CapExceeded"));
                Assert.That(tail.ProductionIds, Is.Empty);
            }
        }

        [Test]
        public void UnlimitedTimeAndZeroPayoutRatePreserveTheExactFraction()
        {
            var profile = ReadPolicy(PolicyText().Replace("\"mode\": \"Finite\",\n      \"seconds\": {\n        \"numericSchema\": 1,\n        \"numerator\": \"86400\",\n        \"denominator\": \"1\"\n      }",
                "\"mode\": \"Unlimited\"").Replace("\"numerator\": \"1\"", "\"numerator\": \"0\""));
            Assert.That(profile.Policy.Rate, Is.EqualTo(ExactValue.Zero));
            Assert.That(profile.Policy.CapSeconds, Is.Null);
            var raw = ExactValue.Create(172801, 2);
            var eligible = new Range(ExactValue.Zero, raw, OfflineEligibilityStatus.Eligible, null, new[] { "automation-0001" });
            var result = Valid(OfflineIntervalAllocation.Allocate(raw, profile, new[] { eligible }));
            Assert.That(result.Approved, Is.EqualTo(raw));
            Assert.That(result.Spans.Single().Disposition, Is.EqualTo(DispositionKind.Approved));
        }

        [TestCase(7, 7, 8, 1, "CapExceeded")]
        [TestCase(10, 7, 3, 6, "UnresolvedEarlierRange")]
        public void ExcludedRangesDoNotSpendCapAndEarlierHoldsBlockOnlyUnresolvedCapacity(int limit, int approved, int excluded, int held, string tail)
        {
            var ranges = new[]
            {
                Eligible(0, 4),
                new Range(Seconds(4), Seconds(7), OfflineEligibilityStatus.Excluded, "GameplayPauseExcluded", Array.Empty<string>()),
                Eligible(7, 10),
                new Range(Seconds(10), Seconds(11), OfflineEligibilityStatus.Held, "CompatibilityReviewRequired", Array.Empty<string>()),
                Eligible(11, 16)
            };

            var result = Valid(OfflineIntervalAllocation.Allocate(Seconds(16), Policy(limit), ranges));
            Assert.That(result.Approved, Is.EqualTo(Seconds(approved)));
            Assert.That(result.Excluded, Is.EqualTo(Seconds(excluded)));
            Assert.That(result.Held, Is.EqualTo(Seconds(held)));
            Assert.That(result.Spans.Last().Reason, Is.EqualTo(tail));
        }

        [Test]
        public void SplittingTimeAndVaryingEligibleItemsNeverGiveEachItemANewCap()
        {
            var policy = Policy(10);
            var mixed = Valid(OfflineIntervalAllocation.Allocate(Seconds(16), policy, new[]
            {
                Eligible(0, 6, "automation-0001", "automation-0002"), Eligible(6, 16, "automation-0002")
            }));
            var split = Valid(OfflineIntervalAllocation.Allocate(Seconds(16), policy, new[]
            {
                Eligible(0, 3, "automation-0001", "automation-0002"), Eligible(3, 6, "automation-0001", "automation-0002"),
                Eligible(6, 9, "automation-0002"), Eligible(9, 16, "automation-0002")
            }));

            Assert.That(mixed.Approved, Is.EqualTo(Seconds(10)));
            Assert.That(split.Approved, Is.EqualTo(mixed.Approved));
            Assert.That(split.Excluded, Is.EqualTo(mixed.Excluded));
            CollectionAssert.AreEqual(new[] { "automation-0001", "automation-0002" }, mixed.Spans[0].ProductionIds);
            CollectionAssert.AreEqual(new[] { "automation-0002" }, mixed.Spans[1].ProductionIds);
            Assert.That(split.Spans.Last().RawFrom, Is.EqualTo(Seconds(10)));
        }

        [TestCase("gap", "InvalidOfflineAllocation")]
        [TestCase("overlap", "InvalidOfflineAllocation")]
        [TestCase("duplicate", "InvalidOfflineAllocation")]
        [TestCase("reason", "InvalidOfflineAllocation")]
        [TestCase("no-policy", "OfflinePolicySourceUnavailable")]
        [TestCase("budget", "OperationBudgetExceeded")]
        public void InvalidOrExhaustedRequestsDoNotReturnPartialAllocations(string fault, string code)
        {
            var ranges = new[] { Eligible(0, 5), Eligible(5, 10) };
            var policy = Policy(6);
            var budget = new NumericBudget();
            switch (fault)
            {
                case "gap": ranges[1] = Eligible(6, 10); break;
                case "overlap": ranges[1] = Eligible(4, 10); break;
                case "duplicate": ranges[1] = Eligible(5, 10, "automation-0001", "automation-0001"); break;
                case "reason":
                    ranges[1] = new Range(Seconds(5), Seconds(10), OfflineEligibilityStatus.Excluded, "CapExceeded", Array.Empty<string>());
                    break;
                case "no-policy": policy = null; break;
                case "budget":
                    while (budget.Operations < NumericBudget.MaximumOperations - 5) { budget.Consume(); }
                    break;
            }

            var result = OfflineIntervalAllocation.Allocate(Seconds(10), policy, ranges, budget);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Value, Is.Null);
        }

        [TestCase(-1L, -1L, 0L)]
        [TestCase(0L, 0L, 0L)]
        [TestCase(1L, 0L, 1L)]
        [TestCase(TimeSpan.TicksPerSecond, 0L, TimeSpan.TicksPerSecond)]
        public void VerifiedIntervalUsesItsOriginalPolicyAndActualEligibleItems(
            long elapsedOffsetTicks, long approvedOffsetTicks, long excludedTicks)
        {
            const long capTicks = 86400L * TimeSpan.TicksPerSecond;
            long elapsedTicks = capTicks + elapsedOffsetTicks;
            var elapsed = ExactValue.Create(elapsedTicks, TimeSpan.TicksPerSecond);
            var approved = ExactValue.Create(capTicks + approvedOffsetTicks, TimeSpan.TicksPerSecond);
            var definition = Source();
            var test = new Scenario(definition);
            var history = test.Observe(definition, test.Open(definition));
            var eligibility = test.Evaluate(history);
            var end = new OfflineUtcInterval.EndEvidence(history.Observation.Operation, eligibility.Interval.Start.BoundaryId, "entry",
                BoundaryRole.Restart, new ProgressSaveObservation(0, Measurement.Measured, elapsedTicks, null));
            var timing = OfflineUtcInterval.Measure(eligibility, end);
            var result = Valid(OfflineIntervalAllocation.Prepare(timing));

            Assert.That(timing.Status, Is.EqualTo(OfflineUtcStatus.Forward));
            Assert.That(result.RawDuration, Is.EqualTo(elapsed));
            Assert.That(result.Policy, Is.SameAs(test.Policy));
            Assert.That(result.Evidence, Is.SameAs(eligibility));
            Assert.That(result.Approved, Is.EqualTo(approved));
            Assert.That(result.Excluded, Is.EqualTo(ExactValue.Create(excludedTicks, TimeSpan.TicksPerSecond)));
            Assert.That(result.Consumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.RemainingApproved, Is.EqualTo(approved));
            Assert.That(result.Spans.Count, Is.EqualTo(excludedTicks == 0 ? 1 : 2));
            var approvedSpan = result.Spans[0];
            Assert.That(approvedSpan.RawFrom, Is.EqualTo(ExactValue.Zero));
            Assert.That(approvedSpan.RawTo, Is.EqualTo(approved));
            Assert.That(approvedSpan.Disposition, Is.EqualTo(DispositionKind.Approved));
            CollectionAssert.AreEqual(new[] { "automation-0001" }, approvedSpan.ProductionIds);
            if (excludedTicks != 0)
            {
                var tail = result.Spans[1];
                Assert.That(tail.RawFrom, Is.EqualTo(approved));
                Assert.That(tail.RawTo, Is.EqualTo(elapsed));
                Assert.That(tail.Disposition, Is.EqualTo(DispositionKind.Excluded));
                Assert.That(tail.Reason, Is.EqualTo("CapExceeded"));
                Assert.That(tail.ProductionIds, Is.Empty);
            }
        }

        [TestCase(4, false)]
        [TestCase(4, true)]
        [TestCase(3, false)]
        public void RecordedSpansAndConsumptionPersistAcrossRetryAndCannotExceedTheirOwnCap(int cap, bool blocked)
        {
            var definition = Source();
            var test = new Scenario(definition);
            var policy = Policy(cap);
            var genesis = Running(definition);
            var payload = genesis.Payload;
            var start = test.Observe(definition, new ProgressSaveEnvelope(genesis.Header, new ProgressSavePayload(payload.Provenance,
                payload.State, payload.Facts, payload.Time, new ProgressSaveObservation(0, Measurement.Measured, 0, null),
                new ProgressSaveLifecycle(false, true, false, false, 0, null, null),
                new ProgressSaveCapture(payload.Capture.GameplayRevision, 0), payload.Ledger)));
            var closed = test.Closed(definition);
            var original = closed.Payload.Ledger.Intervals.Single();
            var proof = new PolicySource(original.PolicySource.DefinitionIdentity, original.PolicySource.SupportIdentity,
                policy.Policy.OfflinePolicySchema, policy.Version);
            var history = test.Observe(definition, Scenario.ReplaceInterval(closed, new Interval(original.Ordinal, original.Start, original.End,
                original.Diagnostic, original.RawDuration, proof, original.Spans, original.Consumed)));
            if (blocked) { test.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup; }
            var evidence = test.Save.EvaluateOfflineInterval(test.Binding, test.Session.Current.Gameplay.State.Stamp, history, 1, policy, start);
            var timing = OfflineUtcInterval.Measure(evidence);
            var checkedPlan = OfflineIntervalAllocation.Prepare(timing);

            if (cap < 4)
            {
                Assert.That(checkedPlan.Error.Code, Is.EqualTo("InvalidOfflineAllocation"));
                return;
            }

            var result = Valid(checkedPlan);
            var retry = Valid(OfflineIntervalAllocation.Prepare(timing));
            Assert.That(result.Diagnostic == null, Is.EqualTo(!blocked));
            Assert.That(result.Consumed, Is.EqualTo(Seconds(2)));
            Assert.That(result.RemainingApproved, Is.EqualTo(Seconds(2)));
            Assert.That(retry.Approved, Is.EqualTo(Seconds(4)));
            Assert.That(retry.Spans.Single(), Is.SameAs(evidence.Interval.Spans.Single()));
            CollectionAssert.AreEqual(history.File.Read.CopyBytes(), test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [Test]
        public void PausedLiveAbsenceIsExcludedWithoutGrantingAQuota()
        {
            var test = new LifecycleTestData();
            Assert.That(test.Session.SetGameplayPaused(true).IsSuccessful, Is.True);
            Assert.That(test.Session.Suspend().IsSuccessful, Is.True);
            test.Source.Utc += 4 * TimeSpan.TicksPerSecond;
            Assert.That(test.Session.Resume().IsSuccessful, Is.True);
            var allocation = Valid(OfflineIntervalAllocation.Prepare(test.Session.Absence));
            Assert.That(allocation.Absence, Is.SameAs(test.Session.Absence));
            Assert.That(allocation.Approved, Is.EqualTo(ExactValue.Zero));
            Assert.That(allocation.Excluded, Is.EqualTo(Seconds(4)));
            Assert.That(allocation.Spans.Single().Reason, Is.EqualTo("GameplayPauseExcluded"));
        }

        [Test]
        public void RestartRequiresMatchingHistoricalEvidenceToAllocateItsPinnedUtcRange()
        {
            var definition = Source();
            var test = new Scenario(definition);
            var codec = new ProgressSaveDocumentWriter();
            var restore = new SessionProgressRestore(test.Admission, test.Port, codec);
            var original = test.Open(definition);
            test.Port.Put(StorageFileId.Current, Valid(codec.Encode(original)));
            test.Clock.UtcTicks = 86401L * TimeSpan.TicksPerSecond;
            var preparation = Valid(restore.Begin(test.Binding, test.Binding.Owner, "restart"));
            test.Port.UseOperation(preparation.Operation);
            var history = Valid(restore.Read(preparation, (_, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(definition, original))));
            var absence = Valid(restore.Apply(preparation)).Absence;
            var evidence = test.Evaluate(history);
            var held = Valid(OfflineIntervalAllocation.Prepare(absence));
            var approved = Valid(OfflineIntervalAllocation.Prepare(absence, evidence));

            Assert.That(held.Held, Is.EqualTo(Seconds(86401)));
            Assert.That(approved.Absence, Is.SameAs(absence));
            Assert.That(approved.Approved, Is.EqualTo(Seconds(86400)));
            Assert.That(approved.Excluded, Is.EqualTo(ExactValue.One));
            Assert.That(approved.Policy, Is.SameAs(test.Policy));

            var otherRead = test.Evaluate(test.Observe(definition, original));
            Assert.That(OfflineIntervalAllocation.Prepare(absence, otherRead).Error.Code, Is.EqualTo("OfflineStartEvidenceMismatch"));
        }

        [Test]
        public void UnmeasuredIntervalHasNoSyntheticTimedPartition()
        {
            var definition = Source();
            var test = new Scenario(definition);
            var history = test.Observe(definition, test.Open(definition));
            var timing = OfflineUtcInterval.Measure(test.Evaluate(history));
            var result = Valid(OfflineIntervalAllocation.Prepare(timing));
            Assert.That(result.RawDuration, Is.Null);
            Assert.That(result.Spans, Is.Empty);
            Assert.That(result.Diagnostic.Code, Is.EqualTo("OfflineEndEvidenceUnavailable"));
        }

        private static Range Eligible(int from, int to, params string[] items) =>
            new Range(Seconds(from), Seconds(to), OfflineEligibilityStatus.Eligible, null,
                items.Length == 0 ? new[] { "automation-0001" } : items);

        private static ExactValue Seconds(int seconds) => ExactValue.Create(seconds, 1);

        private static OfflinePolicySource Policy(int cap) => ReadPolicy(PolicyText().Replace("\"86400\"", "\"" + cap + "\""));

        private static string PolicyText() => File.ReadAllText(Path.Combine(PrototypeSupplyTestData.Project, "AI", "00_Project", "OFFLINE_POLICY.json"))
            .Replace("\r\n", "\n");

        private static OfflinePolicySource ReadPolicy(string text) =>
            Valid(OfflinePolicySource.Read(Encoding.UTF8.GetBytes(text), new OfflinePolicyJsonReader()));
    }
}
