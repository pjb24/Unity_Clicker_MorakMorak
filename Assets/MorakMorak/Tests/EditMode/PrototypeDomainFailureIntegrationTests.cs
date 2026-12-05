using System.Numerics;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeDomainFailureIntegrationTests
    {
        [Test]
        public void ProductBinding_ExposesExactPrefixRetryWithoutReobservingOrReplayingInput()
        {
            using (var run = new ProductDomainTestData(initialKind: 0, production: new string('9', 4096)))
            {
                var before = run.Current;
                GameSessionTestData.Error(run.TickAt(2000), "NumericLimitExceeded");
                GameSessionTestData.Error(run.TapAt(2000), "NumericLimitExceeded");
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Current.Gameplay.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
                int reads = run.Inputs.Clock.Reads;
                GameSessionTestData.Success(run.Product.Binding.Advance(1, GameplayModelTestData.N("1/2")));
                Assert.That(run.Current.Simulation.ToString(), Is.EqualTo("1/2"));
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                GameSessionTestData.Success(run.Product.Binding.Advance(1, GameplayModelTestData.N("1/2")));
                ExactValue maximum = ExactValue.Create(BigInteger.Pow(10, 4096) - 1, 1);
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(maximum));
                Assert.That(run.Current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(maximum));
                Assert.That(run.Current.Simulation, Is.EqualTo(ExactValue.One));
                Assert.That(run.Current.LastCompletedReceipt, Is.EqualTo(0));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                var partial = run.Current;
                GameSessionTestData.Error(run.Product.Binding.Advance(), "NumericLimitExceeded");
                Assert.That(run.Current, Is.SameAs(partial));
                GameSessionTestData.Error(ProductCompositionTestData.Tap(run.Product, 0), "DuplicateGameCommand");
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
            }
        }

        [Test]
        public void ClockReadFailureAndRetry_PreserveRootAndOnlyCaptureFromLastAcceptedAnchor()
        {
            using (var run = new ProductDomainTestData(initialKind: 0))
            {
                GameSessionTestData.Success(run.TapAt(500));
                var before = run.Current;
                run.Inputs.Clock.MonotonicError = "IntegrationClockFailure";
                GameSessionTestData.Error(run.TapAt(1000), "IntegrationClockFailure");
                Assert.That(run.Current, Is.SameAs(before));
                int reads = run.Inputs.Clock.Reads;
                GameSessionTestData.Error(ProductCompositionTestData.Tap(run.Product, 1), "DuplicateGameCommand");
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                run.Inputs.Clock.MonotonicError = null;
                GameSessionTestData.Success(run.TapAt(1500));
                Assert.That(run.Current.Simulation.ToString(), Is.EqualTo("3/2"));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("3/1"));
                Assert.That(run.Current.Gameplay.Facts.TapCount, Is.EqualTo(new BigInteger(2)));
                Assert.That(run.Current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(ExactValue.One));
                Assert.That(run.Current.Gameplay.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("1/2"));
            }
        }

        [Test]
        public void ProductionOff_WithExistingUnitsExcludesPayoutAcrossSuspendResume()
        {
            using (var run = new ProductDomainTestData(initialKind: 0, off: "feature-0007"))
            {
                GameSessionTestData.Success(run.TickAt(10000));
                GameSessionTestData.Success(run.TapAt(10000));
                GameSessionTestData.Error(run.Buy(), "FeatureUnavailable");
                var query = run.Read();
                Assert.That(query.DefinitionProductionRate.Value, Is.EqualTo(ExactValue.One));
                Assert.That(query.AllowedProductionRate.Value, Is.EqualTo(ExactValue.Zero));
                GameSessionTestData.Success(run.Product.Binding.ApplicationPause(true));
                run.Inputs.Clock.Counter = 1000000; run.Inputs.Clock.Utc += 1000000000;
                GameSessionTestData.Success(run.Product.Binding.ApplicationPause(false));
                GameSessionTestData.Success(run.TickAt(1000500));
                Assert.That(run.Current.Simulation.ToString(), Is.EqualTo("21/2"));
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                Assert.That(run.Current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
                Assert.That(run.Current.Gameplay.State.Automations[0].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
                Assert.That(run.Product.Binding.Lifecycle.BoundaryDiagnostic, Is.EqualTo("OfflineProductionDisabled"));
            }
        }

        [Test]
        public void PurchaseOff_DoesNotBlockExistingProductionOrTurnItsIndexIntoOwned()
        {
            using (var run = new ProductDomainTestData(initialKind: 0, off: "feature-0008"))
            {
                GameSessionTestData.Success(run.TickAt(10000));
                var before = run.Current;
                int reads = run.Inputs.Clock.Reads;
                GameSessionTestData.Error(run.Buy(), "FeatureUnavailable");
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                var row = run.Read().Automations[0];
                Assert.That(row.PurchaseAccess.IsAvailable, Is.False);
                Assert.That(row.ProductionAccess.IsAvailable, Is.True);
                Assert.That(row.PurchaseIndex, Is.EqualTo(BigInteger.Zero));
                Assert.That(row.Price.Value.ToString(), Is.EqualTo("10/1"));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("10/1"));
                GameSessionTestData.Success(run.TapAt(10000));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("11/1"));
            }
        }

        [Test]
        public void ClosedBinding_RejectsExactRetryAndLeavesLastPublishedSnapshotUnchanged()
        {
            using (var run = new ProductDomainTestData(initialKind: 0))
            {
                GameSessionTestData.Success(run.TickAt(1000));
                var before = run.Current;
                run.Product.Binding.Dispose();
                GameSessionTestData.Error(run.Product.Binding.Advance(), "SessionBindingInactive");
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            }
        }
    }
}
