using System.Numerics;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeGrowthIntegrationTests
    {
        [TestCase(999, "0/1", "22/1")]
        [TestCase(1000, "1/1", "23/1")]
        [TestCase(1001, "1/1", "23/1")]
        public void AdditionalPurchase_AroundKindBoundarySettlesOldQuantityBeforeInput(long milliseconds, string producedAtBuy, string balanceAtBoundary)
        {
            using (var run = new ProductDomainTestData(initialKind: 0))
            {
                for (int count = 0; count < 30; count++) { GameSessionTestData.Success(run.TapAt(0)); }
                run.Inputs.Clock.Counter = milliseconds;
                GameSessionTestData.Success(run.Buy());
                Assert.That(run.Current.Gameplay.Facts.ProductionAcquired.ToString(), Is.EqualTo(producedAtBuy));
                Assert.That(run.Current.Gameplay.State.Automations[0].Groups.Count, Is.EqualTo(1));
                Assert.That(run.Current.Gameplay.State.Automations[0].Groups[0].Quantity, Is.EqualTo(new BigInteger(2)));
                Assert.That(run.Current.Gameplay.State.Automations[0].Groups[0].Progress,
                    Is.EqualTo(ExactValue.Create(milliseconds % 1000, 1000)));
                GameSessionTestData.Success(run.TickAt(milliseconds < 1000 ? 1000 : 2000));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo(balanceAtBoundary));
                Assert.That(run.Current.Gameplay.State.Automations[0].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
                Assert.That(run.Current.Gameplay.Facts.Automations[0].CompletedUnitCycles,
                    Is.EqualTo(new BigInteger(milliseconds < 1000 ? 2 : 3)));
            }
        }

        [Test]
        public void HalfSecondTaps_FirstOfEachKindMatchPhaseOneFixedMilestones()
        {
            using (var run = new ProductDomainTestData())
            {
                string[] ids = { "automation-0001", "automation-0002", "automation-0003" };
                int[] thresholds = { 10, 100, 1000 };
                long[] expectedPurchases = { 5000, 38500, 164500 };
                int next = 0;
                long firstProduction = -1;
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                for (int halfSecond = 1; halfSecond <= 329; halfSecond++)
                {
                    long now = halfSecond * 500L;
                    GameSessionTestData.Success(run.TapAt(now));
                    var facts = run.Current.Gameplay.Facts;
                    if (firstProduction < 0 && facts.ProductionAcquired.Numerator.Sign > 0) { firstProduction = now; }
                    if (halfSecond == 9)
                    {
                        var before = run.Current;
                        GameSessionTestData.Error(run.Buy(), "InsufficientResource");
                        Assert.That(run.Current, Is.SameAs(before));
                        Assert.That(facts.TapCount, Is.EqualTo(new BigInteger(9)));
                    }
                    ExactValue balance = run.Current.Gameplay.State.Balance;
                    // Independent threshold cross-multiplication; no production/price formula is used as the oracle.
                    if (next < 3 && balance.Numerator >= thresholds[next] * balance.Denominator)
                    {
                        Assert.That(now, Is.EqualTo(expectedPurchases[next]));
                        ExactValue simulation = run.Current.Simulation;
                        GameSessionTestData.Success(run.Buy(ids[next]));
                        Assert.That(run.Current.Simulation, Is.EqualTo(simulation));
                        Assert.That(run.Current.Gameplay.State.Automations[next].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
                        next++;
                    }
                }
                Assert.That(next, Is.EqualTo(3));
                Assert.That(firstProduction, Is.EqualTo(6000));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("8/1"));
                Assert.That(run.Current.Simulation.ToString(), Is.EqualTo("329/2"));
                Assert.That(run.Current.Gameplay.Facts.TapCount, Is.EqualTo(new BigInteger(329)));
                Assert.That(run.Current.Gameplay.Facts.TapAcquired.ToString(), Is.EqualTo("329/1"));
                Assert.That(run.Current.Gameplay.Facts.ProductionAcquired.ToString(), Is.EqualTo("789/1"));
                Assert.That(run.Current.Gameplay.Facts.TotalAcquired.ToString(), Is.EqualTo("1118/1"));
                Assert.That(run.Current.Gameplay.Facts.PurchaseSpent.ToString(), Is.EqualTo("1110/1"));
                foreach (var row in run.Current.Gameplay.State.Automations)
                {
                    Assert.That(row.Owned, Is.EqualTo(BigInteger.One));
                    Assert.That(row.PurchaseIndex, Is.EqualTo(BigInteger.One));
                }
                var query = run.Read();
                Assert.That(query.Automations[0].Price.Value.ToString(), Is.EqualTo("12/1"));
                Assert.That(query.Automations[1].Price.Value.ToString(), Is.EqualTo("120/1"));
                Assert.That(query.Automations[2].Price.Value.ToString(), Is.EqualTo("1200/1"));
            }
        }

        [TestCase(0, 10, "10/1", "10/1")]
        [TestCase(1, 5, "50/1", "100/1")]
        [TestCase(2, 2, "200/1", "1000/1")]
        public void SingleInitialUnit_TenSecondsMatchesIndependentCycleAndPayout(int kind, int cycles, string payout, string nextPrice)
        {
            using (var run = new ProductDomainTestData(initialKind: kind))
            {
                GameSessionTestData.Success(run.TickAt(10000));
                var state = run.Current.Gameplay.State;
                var facts = run.Current.Gameplay.Facts;
                Assert.That(state.Balance.ToString(), Is.EqualTo(payout));
                Assert.That(facts.ProductionAcquired.ToString(), Is.EqualTo(payout));
                Assert.That(facts.Automations[kind].CompletedUnitCycles, Is.EqualTo(new BigInteger(cycles)));
                Assert.That(state.Automations[kind].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
                Assert.That(state.Automations[kind].PurchaseIndex, Is.EqualTo(BigInteger.Zero));
                Assert.That(facts.TapCount, Is.EqualTo(BigInteger.Zero));
                Assert.That(facts.PurchaseSpent, Is.EqualTo(ExactValue.Zero));
                Assert.That(run.Current.Simulation.ToString(), Is.EqualTo("10/1"));
                Assert.That(run.Read().Automations[kind].Price.Value.ToString(), Is.EqualTo(nextPrice));
            }
        }

        [Test]
        public void RepeatedAndOtherKindPurchases_KeepIndependentIndicesAndAggregateProduction()
        {
            using (var run = new ProductDomainTestData())
            {
                for (int count = 0; count < 150; count++) { GameSessionTestData.Success(run.TapAt(0)); }
                GameSessionTestData.Success(run.Buy());
                GameSessionTestData.Success(run.Buy());
                GameSessionTestData.Success(run.Buy("automation-0002"));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("28/1"));
                Assert.That(run.Current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
                GameSessionTestData.Success(run.TickAt(2000));
                var query = run.Read();
                Assert.That(query.Source.State.Balance.ToString(), Is.EqualTo("42/1"));
                Assert.That(query.Source.Facts.ProductionAcquired.ToString(), Is.EqualTo("14/1"));
                Assert.That(query.Source.Facts.PurchaseSpent.ToString(), Is.EqualTo("122/1"));
                Assert.That(query.Automations[0].Owned, Is.EqualTo(new BigInteger(2)));
                Assert.That(query.Automations[0].PurchaseIndex, Is.EqualTo(new BigInteger(2)));
                Assert.That(query.Automations[0].Price.Value.ToString(), Is.EqualTo("72/5"));
                Assert.That(query.Automations[1].PurchaseIndex, Is.EqualTo(BigInteger.One));
                Assert.That(query.Automations[1].Price.Value.ToString(), Is.EqualTo("120/1"));
                Assert.That(query.Source.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(new BigInteger(4)));
                Assert.That(query.Source.Facts.Automations[1].CompletedUnitCycles, Is.EqualTo(BigInteger.One));
            }
        }

        [Test]
        public void AlternateExactSettings_ReachTheSameComposedCommandAndQueryPorts()
        {
            using (var run = new ProductDomainTestData(basePrice: "25", ratio: "3/2", production: "2/3", period: "3/2"))
            {
                for (int count = 0; count < 100; count++) { GameSessionTestData.Success(run.TapAt(0)); }
                GameSessionTestData.Success(run.Buy());
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("75/1"));
                Assert.That(run.Read().Automations[0].Price.Value.ToString(), Is.EqualTo("75/2"));
                GameSessionTestData.Success(run.TickAt(4500));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("77/1"));
                Assert.That(run.Current.Gameplay.Facts.ProductionAcquired.ToString(), Is.EqualTo("2/1"));
                Assert.That(run.Current.Gameplay.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(new BigInteger(3)));
                Assert.That(run.Read().Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            }
        }
    }
}
