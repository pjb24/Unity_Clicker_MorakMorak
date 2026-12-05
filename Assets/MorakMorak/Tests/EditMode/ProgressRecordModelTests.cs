using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressRecordModelTests
    {
        [Test]
        public void TapFact_AggregatesOnlyAfterCandidateValidation_WithStatisticsOff()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            Assert.That(data.Availability.Features[data.Feature("GrowthStatistics")].IsAvailable, Is.False);
            GameStateSnapshot after = data.State(data.At(1), ExactValue.One);
            var delta = new FactDelta(data.Stamp, after.Stamp, new[] { GameplayFact.Tap(data.Policy.ResourceId, ExactValue.One) });
            GameplaySnapshot candidate = GameplayModelTestData.Valid(new ProgressRecordModel(data.States).Apply(data.Initial, after, delta, new NumericBudget()));
            Assert.That(candidate.Facts.TapCount, Is.EqualTo(BigInteger.One));
            Assert.That(candidate.Facts.TapAcquired.ToString(), Is.EqualTo("1/1"));
            Assert.That(candidate.Facts.ProductionAcquired.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
            ConfigurationTestData.Error(new ProgressRecordModel(data.States).Apply(candidate, after, delta, new NumericBudget()), "StaleSessionRevision");
        }

        [Test]
        public void PurchaseFact_PreservesExactCostOwnedChangeAndIndependentIndex()
        {
            GameplayModelTestData data = new GameplayModelTestData(5);
            GameplaySnapshot before = GameplayModelTestData.Valid(data.States.Validate(data.State(data.Stamp, GameplayModelTestData.N("10")),
                data.Facts(data.Stamp, 10), new NumericBudget()));
            GameStateSnapshot after = data.State(data.At(1), ExactValue.Zero,
                new AutomationState("automation-0001", 6, 1, new[] { data.Group(6) }));
            GameplayFact fact = GameplayFact.Purchase("automation-0001", data.Policy.ResourceId, GameplayModelTestData.N("10"), 5, 6, 0, 1);
            GameplaySnapshot result = GameplayModelTestData.Valid(new ProgressRecordModel(data.States).Apply(before, after,
                new FactDelta(data.Stamp, after.Stamp, new[] { fact }), new NumericBudget()));
            Assert.That(result.Facts.PurchaseSpent.ToString(), Is.EqualTo("10/1"));
            Assert.That(result.Facts.Automations[0].Purchases, Is.EqualTo(BigInteger.One));
            Assert.That(result.State.Automations[0].Owned, Is.EqualTo(new BigInteger(6)));
            Assert.That(result.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(result.Facts.TapCount, Is.EqualTo(new BigInteger(10)));
            Assert.That(before.State.Balance.ToString(), Is.EqualTo("10/1"));
        }

        [Test]
        public void SharedKindCycle_RecordCompletedUnitCyclesAcrossReceiptsRatherThanFactEvents()
        {
            GameplayModelTestData data = new GameplayModelTestData(3);
            ProductionGroup group = data.Group(3, "1/2");
            AutomationState row = new AutomationState("automation-0001", 3, 0, new[] { group });
            GameplaySnapshot before = GameplayModelTestData.Valid(data.States.Validate(data.State(data.Stamp, ExactValue.Zero, row), data.Initial.Facts, new NumericBudget()));
            GameStateSnapshot after = data.State(data.At(1), GameplayModelTestData.N("6"), row);
            var delta = new FactDelta(data.Stamp, after.Stamp, new[] {
                GameplayFact.Production(group, 1, GameplayModelTestData.N("3"), 1),
                GameplayFact.Production(group, 1, GameplayModelTestData.N("3"), 2) }, 1, 2);
            GameplaySnapshot result = GameplayModelTestData.Valid(new ProgressRecordModel(data.States).Apply(before, after, delta, new NumericBudget()));
            Assert.That(result.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(new BigInteger(6)));
            Assert.That(result.Facts.ProductionAcquired.ToString(), Is.EqualTo("6/1"));
            Assert.That(result.Facts.TapAcquired.ToString(), Is.EqualTo("0/1"));
            Assert.That(result.State.Automations[0].Groups.Count, Is.EqualTo(1));
            Assert.That(result.State.Automations[0].Groups[0].Progress, Is.EqualTo(group.Progress));
            GameplaySnapshot combined = GameplayModelTestData.Valid(new ProgressRecordModel(data.States).Apply(before, after,
                new FactDelta(data.Stamp, after.Stamp, new[] { GameplayFact.Production(group, 2, GameplayModelTestData.N("6"), 1) }, 1, 1), new NumericBudget()));
            Assert.That(combined.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(result.Facts.Automations[0].CompletedUnitCycles));
            Assert.That(combined.Facts.ProductionAcquired, Is.EqualTo(result.Facts.ProductionAcquired));
            Assert.That(combined.Facts.Automations[0].Produced, Is.EqualTo(result.Facts.Automations[0].Produced));
            Assert.That(before.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(before.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void LargeBalance_TinyProductionIsPreservedExactly()
        {
            GameplayModelTestData data = new GameplayModelTestData(1, firstYield: "1/3");
            BigInteger large = BigInteger.Pow(10, 1000);
            GameplaySnapshot before = GameplayModelTestData.Valid(data.States.Validate(data.State(data.Stamp, ExactValue.Create(large, 1)),
                data.Facts(data.Stamp, large), new NumericBudget()));
            ExactValue expected = ExactValue.Create(3 * large + 1, 3);
            GameStateSnapshot after = data.State(data.At(1), expected);
            var delta = new FactDelta(data.Stamp, after.Stamp, new[] { GameplayFact.Production(data.Group(1), 1, GameplayModelTestData.N("1/3"), 1) }, 1, 1);
            GameplaySnapshot result = GameplayModelTestData.Valid(new ProgressRecordModel(data.States).Apply(before, after, delta, new NumericBudget()));
            Assert.That(result.State.Balance.Numerator, Is.EqualTo(3 * large + 1));
            Assert.That(result.State.Balance.Denominator, Is.EqualTo(new BigInteger(3)));
            Assert.That(result.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(BigInteger.One));
            Assert.That(result.Facts.ProductionAcquired.ToString(), Is.EqualTo("1/3"));
            Assert.That(before.State.Balance.Numerator, Is.EqualTo(large));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void NoCompletedProduction_ChangesNoAcquisitionOrCompletionTotals(int includeZeroFact)
        {
            GameplayModelTestData data = new GameplayModelTestData(1);
            GameStateSnapshot after = data.State(data.At(1), ExactValue.Zero,
                new AutomationState("automation-0001", 1, 0, new[] { data.Group(1, "1/2") }));
            GameplayFact[] entries = includeZeroFact == 0 ? new GameplayFact[0]
                : new[] { GameplayFact.Production(data.Group(1), 0, ExactValue.Zero, 1) };
            GameplaySnapshot result = GameplayModelTestData.Valid(new ProgressRecordModel(data.States).Apply(data.Initial, after,
                new FactDelta(data.Stamp, after.Stamp, entries, 1, 1), new NumericBudget()));
            Assert.That(result.Facts.TotalAcquired.ToString(), Is.EqualTo("0/1"));
            Assert.That(result.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(BigInteger.Zero));
            Assert.That(result.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("1/2"));
        }

        [TestCase("duplicate")]
        [TestCase("wrong-amount")]
        [TestCase("too-many-copies")]
        [TestCase("outside-receipt")]
        [TestCase("wrong-resource")]
        [TestCase("null")]
        public void InvalidProductionDelta_LeavesStateAndFactsUnchanged(string kind)
        {
            GameplayModelTestData data = new GameplayModelTestData(1);
            GameplayFact good = GameplayFact.Production(data.Group(1), 1, ExactValue.One, 1);
            List<GameplayFact> entries = new List<GameplayFact> { good };
            if (kind == "duplicate")
            {
                entries.Add(good);
            }
            if (kind == "wrong-amount")
            {
                entries[0] = GameplayFact.Production(data.Group(1), 1, GameplayModelTestData.N("2"), 1);
            }
            if (kind == "too-many-copies")
            {
                entries[0] = GameplayFact.Production(data.Group(2), 1, GameplayModelTestData.N("2"), 1);
            }
            if (kind == "outside-receipt")
            {
                entries[0] = GameplayFact.Production(data.Group(1), 1, ExactValue.One, 2);
            }
            if (kind == "wrong-resource")
            {
                entries[0] = GameplayFact.Tap("resource-0099", ExactValue.One);
            }
            if (kind == "null")
            {
                entries[0] = null;
            }
            FeatureValidationResult<GameplaySnapshot> result = new ProgressRecordModel(data.States).Apply(data.Initial,
                data.State(data.At(1), ExactValue.One), new FactDelta(data.Stamp, data.At(1), entries, 1, 1), new NumericBudget());
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(new[] { "InvalidFactDelta", "InconsistentGameState" }, Does.Contain(result.Error.Code));
            Assert.That(data.Initial.State.Balance.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(BigInteger.Zero));
        }

        [TestCase("owned")]
        [TestCase("index")]
        [TestCase("negative-price")]
        [TestCase("duplicate")]
        public void InvalidPurchaseFact_DoesNotPartiallyIncreaseCounters(string kind)
        {
            GameplayModelTestData data = new GameplayModelTestData();
            GameplaySnapshot before = GameplayModelTestData.Valid(data.States.Validate(data.State(data.Stamp, GameplayModelTestData.N("10")), data.Facts(data.Stamp, 10), new NumericBudget()));
            GameplayFact fact = GameplayFact.Purchase("automation-0001", data.Policy.ResourceId,
                kind == "negative-price" ? ExactValue.Create(-1, 1) : GameplayModelTestData.N("10"), 0, kind == "owned" ? 2 : 1, 0, kind == "index" ? 2 : 1);
            GameStateSnapshot after = data.State(data.At(1), ExactValue.Zero, new AutomationState("automation-0001", 1, 1, new[] { data.Group(1) }));
            GameplayFact[] entries = kind == "duplicate" ? new[] { fact, fact } : new[] { fact };
            FeatureValidationResult<GameplaySnapshot> result = new ProgressRecordModel(data.States).Apply(before, after,
                new FactDelta(data.Stamp, after.Stamp, entries), new NumericBudget());
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(before.State.Balance.ToString(), Is.EqualTo("10/1"));
            Assert.That(before.Facts.PurchaseSpent.ToString(), Is.EqualTo("0/1"));
        }

        [TestCase("tap-total")]
        [TestCase("production-total")]
        [TestCase("spent-total")]
        [TestCase("duplicate-id")]
        [TestCase("missing-id")]
        [TestCase("unknown-id")]
        [TestCase("purchase-index")]
        [TestCase("balance")]
        public void InconsistentFactsAndState_AreRejectedBeforeAggregation(string kind)
        {
            GameplayModelTestData data = new GameplayModelTestData();
            List<AutomationFacts> records = new List<AutomationFacts>(data.Initial.Facts.Automations);
            if (kind == "duplicate-id")
            {
                records[1] = records[0];
            }
            if (kind == "missing-id")
            {
                records.RemoveAt(0);
            }
            if (kind == "unknown-id")
            {
                records[0] = new AutomationFacts("automation-0099", 0, ExactValue.Zero, ExactValue.Zero, 0);
            }
            if (kind == "purchase-index")
            {
                records[0] = new AutomationFacts("automation-0001", 1, ExactValue.One, ExactValue.Zero, 0);
            }
            FactSnapshot facts = new FactSnapshot(data.Stamp, data.Policy.ResourceId, 0, kind == "tap-total" ? ExactValue.One : ExactValue.Zero,
                kind == "production-total" ? ExactValue.One : ExactValue.Zero, ExactValue.Zero, kind == "spent-total" ? ExactValue.One : ExactValue.Zero, records);
            GameStateSnapshot state = kind == "balance" ? data.State(data.Stamp, ExactValue.One) : data.Initial.State;
            FeatureValidationResult<GameplaySnapshot> result = data.States.Validate(state, facts, new NumericBudget());
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
        }

        [Test]
        public void LateAggregateOverflow_PreservesOriginalLargeFactsAndNoCandidateEscapes()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            BigInteger maximum = BigInteger.Pow(10, 4096) - 1;
            ExactValue balance = ExactValue.Create(maximum, 1);
            GameplaySnapshot before = GameplayModelTestData.Valid(data.States.Validate(data.State(data.Stamp, balance), data.Facts(data.Stamp, maximum), new NumericBudget()));
            var delta = new FactDelta(data.Stamp, data.At(1), new[] { GameplayFact.Tap(data.Policy.ResourceId, ExactValue.One) });
            ConfigurationTestData.Error(new ProgressRecordModel(data.States).Apply(before, data.State(data.At(1), balance), delta, new NumericBudget()), "NumericLimitExceeded");
            Assert.That(before.Facts.TapCount, Is.EqualTo(maximum));
            Assert.That(before.State.Balance.Numerator, Is.EqualTo(maximum));
        }

        [TestCase("foreign-owner", "SessionOwnerMismatch")]
        [TestCase("same-revision", "StaleSessionRevision")]
        [TestCase("skipped-revision", "StaleSessionRevision")]
        [TestCase("invalid-receipt", "InvalidTimeSequence")]
        [TestCase("too-many-receipts", "TimeBatchLimitExceeded")]
        public void DeltaContextErrors_ReturnNoCandidate(string kind, string code)
        {
            GameplayModelTestData data = new GameplayModelTestData();
            GameplayStamp next = kind == "foreign-owner" ? new GameplayStamp(new GameplayStamp.Scope(), data.Stamp.Evaluation, GameplayModelTestData.Identity, 1)
                : data.At(kind == "same-revision" ? 0 : kind == "skipped-revision" ? 2 : 1);
            FactDelta delta = new FactDelta(data.Stamp, next, new GameplayFact[0], kind == "invalid-receipt" ? -1 : 1,
                kind == "too-many-receipts" ? 129 : 1);
            ConfigurationTestData.Error(new ProgressRecordModel(data.States).Apply(data.Initial, data.State(next, ExactValue.Zero), delta, new NumericBudget()), code);
        }

        [Test]
        public void RevisionExhaustion_CannotWrapOrPublishAnotherCandidate()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            GameplayStamp stamp = data.At(long.MaxValue);
            GameplaySnapshot before = GameplayModelTestData.Valid(data.States.Validate(data.State(stamp, ExactValue.Zero), data.Facts(stamp, 0), new NumericBudget()));
            var delta = new FactDelta(stamp, stamp, new[] { GameplayFact.Tap(data.Policy.ResourceId, ExactValue.One) });
            ConfigurationTestData.Error(new ProgressRecordModel(data.States).Apply(before, data.State(stamp, ExactValue.One), delta, new NumericBudget()), "SessionRevisionExhausted");
            Assert.That(before.State.Stamp.Revision, Is.EqualTo(long.MaxValue));
            Assert.That(before.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void CandidateBalanceMismatch_DiscardsTheLocallyAggregatedTap()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            GameStateSnapshot wrong = data.State(data.At(1), ExactValue.Zero);
            var delta = new FactDelta(data.Stamp, wrong.Stamp, new[] { GameplayFact.Tap(data.Policy.ResourceId, ExactValue.One) });
            ConfigurationTestData.Error(new ProgressRecordModel(data.States).Apply(data.Initial, wrong, delta, new NumericBudget()), "InconsistentGameState");
            Assert.That(data.Initial.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
            Assert.That(data.Initial.State.Balance.ToString(), Is.EqualTo("0/1"));
        }
    }
}
