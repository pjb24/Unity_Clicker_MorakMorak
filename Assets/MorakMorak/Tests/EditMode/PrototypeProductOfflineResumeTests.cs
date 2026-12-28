using System;
using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using Fixture = MorakMorak.Tests.EditMode.PrototypeProductLifecycleSaveTests.Fixture;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductOfflineResumeTests
    {
        [Test]
        public void ResumeVerifiesTheFileAndPublishesRewardBeforeReopeningInput()
        {
            using (var test = new Fixture())
            {
                var binding = StartWithAutomation(test);
                Suspend(test, binding);
                var start = binding.LastSaveOutcome.Finalization.Verification.VerifiedCurrent.Payload.Ledger.Intervals.Single();
                Assert.That(start.End, Is.Null);
                Assert.That(start.PolicySource.OfflinePolicyVersion, Is.EqualTo(test.Data.Controller.Current.ProgressPolicies.Offline.Version));
                int notifications = 0;
                binding.OfflineSettled += outcome =>
                {
                    notifications++;
                    Assert.That(test.Port.Stored(StorageFileId.Current).State.Version, Is.EqualTo(outcome.Basis.ReadVersion));
                    Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(N("4")));
                    Assert.That(binding.CaptureInput().IsValid, Is.False);
                };

                Resume(test, binding);
                Assert.That(binding.CaptureInput().Error.Code, Is.EqualTo("OfflineSettlementRequired"));
                Success(binding.ApplicationPause(false));
                Success(binding.Tick());
                Assert.That(binding.LastOfflineSettlement.Acquired, Is.EqualTo(N("4")));
                Assert.That(binding.LastOfflineSettlement.Receipt.Span.From, Is.EqualTo(ExactValue.Zero));
                Assert.That(binding.LastOfflineSettlement.Receipt.Span.To, Is.EqualTo(N("4")));
                Assert.That(binding.LastOfflineDiagnostic, Is.Null);
                Success(binding.Tick());
                Assert.That(binding.CaptureInput().IsValid, Is.True);
                Success(binding.ApplicationPause(false));
                Success(binding.Tick());
                Assert.That(notifications, Is.EqualTo(1));
                Assert.That(test.Publishes, Is.EqualTo(2));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(N("4")));
            }
        }

        [Test]
        public void ResumeDrainsPendingForegroundSegmentsBeforeSettlingOffline()
        {
            using (var test = new Fixture())
            {
                var binding = StartWithAutomation(test);
                var session = test.Data.Controller.Current.Progress.Binding.Session;
                const int pendingSegments = 30;
                for (int index = 0; index < pendingSegments; index++)
                {
                    test.Data.Clock.Counter += test.Data.Clock.Frequency;
                    Success(session.Observe());
                }
                Suspend(test, binding);
                var suspended = binding.LastSaveOutcome.Finalization.Verification.VerifiedCurrent.Payload;
                Assert.That(suspended.Time.Pending.Count, Is.EqualTo(pendingSegments));
                long receiptBefore = binding.Current.LastCompletedReceipt;
                int notifications = 0;
                binding.OfflineSettled += _ => notifications++;

                Resume(test, binding);
                Success(binding.Tick());
                Assert.That(binding.Current.LastCompletedReceipt, Is.EqualTo(receiptBefore + 1));
                Assert.That(binding.LastOfflineSettlement, Is.Null);
                Assert.That(binding.LastOfflineDiagnostic, Is.Null);

                for (int index = 0; index <= pendingSegments && binding.LastOfflineSettlement == null; index++)
                {
                    Success(binding.Tick());
                }
                Assert.That(binding.LastOfflineSettlement, Is.Not.Null);
                Assert.That(binding.LastOfflineSettlement.Acquired, Is.EqualTo(N("4")));
                Assert.That(notifications, Is.EqualTo(1));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(N("34")));
                Success(binding.Tick());
                Assert.That(binding.CaptureInput().IsValid, Is.True);
            }
        }

        [Test]
        public void ForegroundTicksDrainPendingSegmentsBeforeObservingMoreTime()
        {
            using (var test = new Fixture())
            {
                var binding = StartWithAutomation(test);
                var session = test.Data.Controller.Current.Progress.Binding.Session;
                const int pendingSegments = 3;
                for (int index = 0; index < pendingSegments; index++)
                {
                    test.Data.Clock.Counter += test.Data.Clock.Frequency;
                    Success(session.Observe());
                }

                int reads = test.Data.Clock.Reads;
                long receiptBefore = binding.Current.LastCompletedReceipt;
                for (int index = 1; index <= pendingSegments; index++)
                {
                    test.Data.Clock.Counter += test.Data.Clock.Frequency;
                    Success(binding.Tick());
                    Assert.That(test.Data.Clock.Reads, Is.EqualTo(reads));
                    Assert.That(binding.Current.LastCompletedReceipt, Is.EqualTo(receiptBefore + index));
                }
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(N("3")));

                test.Data.Clock.Counter += test.Data.Clock.Frequency;
                Success(binding.Tick());
                Assert.That(binding.Current.LastCompletedReceipt, Is.EqualTo(receiptBefore + pendingSegments + 1));
                Assert.That(binding.Current.Simulation, Is.EqualTo(N("7")));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(N("7")));
            }
        }

        [TestCase("capability")]
        [TestCase("unknown")]
        public void UnavailableOrUnknownFileOutcomePreservesTheOriginalBoundaryWithoutPayment(string fault)
        {
            using (var test = new Fixture())
            {
                var binding = StartWithAutomation(test);
                Suspend(test, binding);
                var bytes = test.Port.Stored(StorageFileId.Current).CopyBytes();
                int notifications = 0;
                binding.OfflineSettled += _ => notifications++;
                if (fault == "capability") { test.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup; }
                else { test.PublicationFailure = "unknown"; }

                Resume(test, binding);
                Success(binding.Tick());
                Success(binding.ApplicationPause(false));
                Success(binding.Tick());

                Assert.That(binding.LastOfflineDiagnostic.Code, Is.EqualTo(fault == "capability"
                    ? "StorageCapabilityUnavailable" : "StoragePublicationUnknown"));
                Assert.That(notifications, Is.Zero);
                Assert.That(binding.LastOfflineSettlement, Is.Null);
                Assert.That(binding.CaptureInput().IsValid, Is.False);
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                Assert.That(test.Publishes, Is.EqualTo(fault == "capability" ? 1 : 2));
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
            }
        }

        [Test]
        public void ExplicitOfflineOffClosesTheBoundaryWithoutAReceiptAndReopensInput()
        {
            using (var test = new Fixture())
            {
                test.Data.FlagOff("feature-0003");
                var binding = test.Start();
                Suspend(test, binding);
                Resume(test, binding);
                Success(binding.Tick());
                Success(binding.Tick());
                var ledger = binding.LastSaveOutcome.Finalization.Verification.VerifiedCurrent.Payload.Ledger;
                Assert.That(ledger.Intervals.Single().Spans.Single().Disposition, Is.EqualTo(ProgressSaveLedger.DispositionKind.Excluded));
                Assert.That(ledger.Receipts, Is.Empty);
                Assert.That(binding.LastOfflineSettlement, Is.Null);
                Assert.That(binding.CaptureInput().IsValid, Is.True);
            }
        }

        [Test]
        public void RestartFromAnUnconsumedSuspendUsesItsRecordedBoundary()
        {
            using (var test = new Fixture())
            {
                var previous = StartWithAutomation(test);
                Suspend(test, previous);
                Success(previous.Close());
                Assert.That(test.Publishes, Is.EqualTo(1));
                var original = ProductCompositionTestData.ReadProgressPolicy("OFFLINE_POLICY");
                var text = Encoding.UTF8.GetString(original);
                const string initialRate = "\"numerator\": \"1\"";
                int rate = text.IndexOf(initialRate, text.IndexOf("\"rate\": {", StringComparison.Ordinal), StringComparison.Ordinal);
                string changed = text.Substring(0, rate) + "\"numerator\": \"2\"" + text.Substring(rate + initialRate.Length);
                test.Data.ProgressPolicies = new PrototypeProductPolicies.Inputs(ProductCompositionTestData.ReadProgressPolicy("SAVE_POLICY"),
                    Encoding.UTF8.GetBytes(changed), ProductCompositionTestData.ReadProgressPolicy("NUMERIC_POLICY"),
                    ProductCompositionTestData.ReadProgressPolicy("TIME_POLICY"), new[] { original });
                test.Data.Clock.Utc += 4 * TimeSpan.TicksPerSecond;
                var resumed = Valid(test.Inspect()).Binding;
                Assert.That(test.Data.Controller.Current.ProgressPolicies.Offline.Policy.Rate, Is.EqualTo(N("2")));
                Assert.That(resumed.CaptureInput().Error.Code, Is.EqualTo("OfflineSettlementRequired"));
                for (int index = 0; index < 3 && resumed.LastOfflineSettlement == null; index++) { Success(resumed.Tick()); }
                Assert.That(resumed.LastOfflineSettlement.Acquired, Is.EqualTo(N("4")));
                Assert.That(resumed.LastOfflineSettlement.Receipt.Span.IntervalOrdinal, Is.EqualTo(1));
            }
        }

        private static SessionLifecycleBinding StartWithAutomation(Fixture test)
        {
            var binding = test.Start();
            var product = test.Data.Controller.Current;
            for (int sequence = 0; sequence < 10; sequence++) { Success(ProductCompositionTestData.Tap(product, sequence)); }
            Success(ProductCompositionTestData.Buy(product, 10));
            return binding;
        }

        private static void Suspend(Fixture test, SessionLifecycleBinding binding)
        {
            Success(binding.ApplicationPause(true));
            Assert.That(test.Publishes, Is.EqualTo(1));
            Assert.That(binding.LastSaveOutcome.Status, Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed));
        }

        private static void Resume(Fixture test, SessionLifecycleBinding binding)
        {
            test.Data.Clock.Utc += 4 * TimeSpan.TicksPerSecond;
            Success(binding.ApplicationPause(false));
        }
    }
}
