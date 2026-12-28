using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionOfflineProductionCalculationTests
    {
        private const string First = "automation-0001";

        [TestCase("0", "1", "1", "1/6", 1, "0")]
        [TestCase("1", "1", "1", "1/6", 1, "3/2")]
        [TestCase("2", "3", "1", "1/6", 1, "1")]
        [TestCase("2", "3", "2/3", "3/2", 0, "0")]
        [TestCase("2", "3", "5/6", "0", 1, "1")]
        public void VerifiedHeadUsesOriginalRateForCompletedCycles(string numerator, string denominator, string duration,
            string remainder, int completed, string acquired)
        {
            var test = new Fixture(numerator, denominator);
            var before = test.Game.Session.Current;
            var result = Valid(test.Calculate(N(duration)));
            var item = result.Production.Items.Single();
            var after = result.Production.Automations.Single(row => row.ContentId == First).Groups.Single();
            Assert.That(result.Head.Gameplay, Is.SameAs(before.Gameplay));
            Assert.That(result.Head.Span.From, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.Head.Span.To, Is.EqualTo(N(duration)));
            Assert.That(result.Head.Range.Allocation.Policy, Is.SameAs(test.Game.Policy));
            Assert.That(item.CompletedCycles, Is.EqualTo(new BigInteger(completed)));
            Assert.That(item.Delta.CompletedUnitCycles, Is.EqualTo(new BigInteger(3 * completed)));
            Assert.That(item.Delta.Produced, Is.EqualTo(N(acquired)));
            Assert.That(item.Progress, Is.EqualTo(N(remainder)));
            Assert.That(after.Progress, Is.EqualTo(N(remainder)));
            Assert.That(after.Production, Is.EqualTo(N("1/2")));
            Assert.That(after.Period, Is.EqualTo(N("5/3")));
            Assert.That(result.Production.Acquired, Is.EqualTo(N(acquired)));
            Assert.That(result.Production.Balance, Is.EqualTo(new NumericPolicy(new NumericBudget()).Add(before.Gameplay.State.Balance, N(acquired))));
            test.AssertUnchanged(before);
        }

        [Test]
        public void CappedSettlementRecordsOnlyApprovedProductionAndConsumption()
        {
            var test = new Fixture("2", "3", elapsed: 4, capSeconds: 1);
            var game = test.Game;
            var before = game.Session.Current;
            var stamp = before.Gameplay.State.Stamp;
            var approved = ExactValue.One;
            Assert.That(test.Allocation.Approved, Is.EqualTo(approved));
            Assert.That(test.Allocation.Excluded, Is.EqualTo(N("3")));
            Assert.That(game.Save.PrepareOfflineSettlement(game.Binding, stamp, test.Allocation, ExactValue.Zero, N("4")).Error.Code,
                Is.EqualTo("InvalidDuration"));

            var calculation = Valid(test.Calculate(approved));
            var item = calculation.Production.Items.Single();
            Assert.That(item.CompletedCycles, Is.EqualTo(BigInteger.One));
            Assert.That(item.Progress, Is.EqualTo(N("1/6")));
            Assert.That(calculation.Production.Acquired, Is.EqualTo(ExactValue.One));

            var settlement = Valid(game.Save.PrepareOfflineSettlement(game.Binding, stamp, test.Allocation, ExactValue.Zero, approved));
            var write = Valid(game.Save.PrepareOfflineSettlementWrite(game.Binding, settlement));
            var ledger = write.Envelope.Payload.Ledger;
            var receipt = ledger.Receipts.Single();
            var delta = receipt.AutomationDeltas.Single();
            Assert.That(receipt.Span.IntervalOrdinal, Is.EqualTo(ledger.Intervals.Single().Ordinal));
            Assert.That(receipt.Span.From, Is.EqualTo(ExactValue.Zero));
            Assert.That(receipt.Span.To, Is.EqualTo(approved));
            Assert.That(ledger.Intervals.Single().Consumed, Is.EqualTo(approved));
            Assert.That(delta.ContentId, Is.EqualTo(First));
            Assert.That(delta.CompletedUnitCycles, Is.EqualTo(new BigInteger(3)));
            Assert.That(delta.Produced, Is.EqualTo(ExactValue.One));
            test.AssertUnchanged(before);
        }

        [TestCase("0")]
        [TestCase("1")]
        [TestCase("2/3")]
        public void SplittingAnIdenticalApprovedDurationMatchesOneCalculation(string rate)
        {
            var policy = Source().Definition.Policy.Automations[First];
            var originalProgress = N("5/6");
            var batch = PrototypePolicyMath.OfflineProduction(policy, originalProgress, N("5"), 3, new NumericBudget(), N(rate));
            var budget = new NumericBudget();
            var numbers = new NumericPolicy(budget);
            var progress = originalProgress;
            var completed = BigInteger.Zero;
            var weighted = BigInteger.Zero;
            var paid = ExactValue.Zero;
            foreach (string part in new[] { "1/3", "4/3", "10/3" })
            {
                var step = PrototypePolicyMath.OfflineProduction(policy, progress, N(part), 3, budget, N(rate));
                progress = step.Progress;
                completed += step.CompletedCycles;
                weighted += step.Delta.CompletedUnitCycles;
                paid = numbers.Add(paid, step.Delta.Produced);
            }
            Assert.That(batch.CompletedCycles, Is.EqualTo(new BigInteger(3)));
            Assert.That(weighted, Is.EqualTo(new BigInteger(9)));
            Assert.That(completed, Is.EqualTo(batch.CompletedCycles));
            Assert.That(weighted, Is.EqualTo(batch.Delta.CompletedUnitCycles));
            Assert.That(paid, Is.EqualTo(batch.Delta.Produced));
            Assert.That(progress, Is.EqualTo(batch.Progress));
        }

        [Test]
        public void ZeroOwnedAndItemsOutsideApprovalKeepTheirProductionState()
        {
            var data = new GameplayModelTestData(secondOwned: 1);
            var model = new OfflineProductionModel(data.States);
            var result = Valid(model.Calculate(data.Initial, new[] { First }, N("12"), ExactValue.One, new NumericBudget()));
            var zero = result.Automations.Single(row => row.ContentId == First);
            var owned = result.Automations.Single(row => row.ContentId == "automation-0002");
            Assert.That(zero.Owned.IsZero, Is.True);
            Assert.That(zero.Groups, Is.Empty);
            Assert.That(owned.Groups.Single().Progress, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.Items, Is.Empty);
            Assert.That(result.Acquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.Balance, Is.EqualTo(data.Initial.State.Balance));
        }

        [Test]
        public void SharedBudgetCanFailInProductionAfterPreparingTheHead()
        {
            var test = new Fixture("2", "3");
            var before = test.Game.Session.Current;
            var headBudget = new NumericBudget();
            Valid(test.Game.Save.PrepareOfflineHead(test.Game.Binding, before.Gameplay.State.Stamp,
                test.Allocation, ExactValue.Zero, ExactValue.One, headBudget));
            var budget = new NumericBudget();
            while (budget.Operations < NumericBudget.MaximumOperations - headBudget.Operations) { budget.Consume(); }
            Assert.That(test.Calculate(ExactValue.One, budget).Error.Code, Is.EqualTo("OperationBudgetExceeded"));
            Assert.That(budget.Operations, Is.EqualTo(NumericBudget.MaximumOperations));
            test.AssertUnchanged(before);
            Assert.That(Valid(test.Calculate(ExactValue.One)).Head.Span.From, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void OverflowingPayoutPreservesApprovalFactsTimeAndOriginalSave()
        {
            var test = new Fixture(new string('9', ExactValue.MaximumDigits), "1");
            var before = test.Game.Session.Current;
            Assert.That(test.Calculate(N("4")).Error.Code, Is.EqualTo("NumericLimitExceeded"));
            test.AssertUnchanged(before);
            var shorter = Valid(test.Calculate(N("1/3")));
            Assert.That(shorter.Production.Acquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(shorter.Head.Span.From, Is.EqualTo(ExactValue.Zero));
        }

        internal sealed class Fixture
        {
            internal readonly Scenario Game;
            internal readonly OfflineIntervalAllocation Allocation;
            private readonly byte[] _original;

            internal Fixture(string numerator, string denominator, int elapsed = 4, int capSeconds = 86400, ProgressSaveSource source = null)
            {
                string path = Path.Combine(PrototypeSupplyTestData.Project, "AI", "00_Project", "OFFLINE_POLICY.json");
                string policyText = File.ReadAllText(path);
                policyText = policyText.Replace("\"numerator\": \"86400\"", "\"numerator\": \"" + capSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"");
                int rateStart = policyText.IndexOf("\"rate\": {", policyText.IndexOf("\"settlement\": {", StringComparison.Ordinal), StringComparison.Ordinal);
                int rateEnd = policyText.IndexOf('}', rateStart);
                string rateField = "\"rate\":{\"numericSchema\":1,\"numerator\":\"" + numerator + "\",\"denominator\":\"" + denominator + "\"}";
                var policy = Valid(OfflinePolicySource.Read(Encoding.UTF8.GetBytes(policyText.Substring(0, rateStart)
                    + rateField + policyText.Substring(rateEnd + 1)), new OfflinePolicyJsonReader()));
                source = source ?? Source();
                Game = new Scenario(source, policy: policy);
                Game.Clock.UtcTicks = elapsed * TimeSpan.TicksPerSecond;
                var basis = SessionOfflineQueueTests.Restore(Game, source, Game.Open(source));
                _original = Game.Port.Stored(StorageFileId.Current).CopyBytes();
                Allocation = Valid(OfflineIntervalAllocation.Prepare(Game.Session.Absence, Game.Evaluate(basis)));
                Valid(Game.Save.QueueOfflineInterval(Game.Binding, Game.Session.Current.Gameplay.State.Stamp, Allocation));
                Assert.That(Game.Session.Advance(1).IsSuccessful, Is.True);
            }

            internal FeatureValidationResult<OfflineProductionCalculation> Calculate(ExactValue duration, NumericBudget budget = null) =>
                Game.Save.PrepareOfflineProduction(Game.Binding, Game.Session.Current.Gameplay.State.Stamp,
                    Allocation, ExactValue.Zero, duration, budget);

            internal void AssertUnchanged(SessionReadSnapshot source)
            {
                Assert.That(Game.Session.Current, Is.SameAs(source));
                Assert.That(Game.Session.Current.Gameplay.Facts, Is.SameAs(source.Gameplay.Facts));
                Assert.That(Allocation.Consumed, Is.EqualTo(ExactValue.Zero));
                CollectionAssert.AreEqual(_original, Game.Port.Stored(StorageFileId.Current).CopyBytes());
            }
        }
    }
}
