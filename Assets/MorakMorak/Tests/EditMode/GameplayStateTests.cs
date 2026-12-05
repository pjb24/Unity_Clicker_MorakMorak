using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class GameplayStateTests
    {
        [Test]
        public void InitialState_ZeroBalancesAndNoUnownedGroups_HasMatchingEmptyFacts()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            Assert.That(data.Initial.State.Balance.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Policy.TapAmount.ToString(), Is.EqualTo("1/1"));
            Assert.That(data.Initial.Facts.TotalAcquired.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.State.Stamp, Is.SameAs(data.Initial.Facts.Stamp));
            foreach (AutomationState row in data.Initial.State.Automations)
            {
                Assert.That(row.Owned, Is.EqualTo(BigInteger.Zero));
                Assert.That(row.PurchaseIndex, Is.EqualTo(BigInteger.Zero));
                Assert.That(row.Groups, Is.Empty);
            }
        }

        [Test]
        public void InitialOwnedCopies_AreNotPurchasesOrImmediateProduction()
        {
            GameplayModelTestData data = new GameplayModelTestData(7);
            AutomationState row = data.Initial.State.Automations[0];
            Assert.That(row.Owned, Is.EqualTo(new BigInteger(7)));
            Assert.That(row.PurchaseIndex, Is.EqualTo(BigInteger.Zero));
            Assert.That(row.Groups[0].Quantity, Is.EqualTo(new BigInteger(7)));
            Assert.That(row.Groups[0].Progress.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void CallerCollectionsAndReadOnlyViews_CannotMutateNestedSnapshots()
        {
            GameplayModelTestData data = new GameplayModelTestData(1);
            List<ProductionGroup> groups = new List<ProductionGroup> { data.Group(1) };
            AutomationState row = new AutomationState("automation-0001", 1, 0, groups);
            List<AutomationState> rows = new List<AutomationState> { row };
            GameStateSnapshot state = new GameStateSnapshot(data.Stamp, data.Policy.ResourceId, ExactValue.Zero, rows);
            List<AutomationFacts> records = new List<AutomationFacts>(data.Initial.Facts.Automations);
            FactSnapshot facts = new FactSnapshot(data.Stamp, data.Policy.ResourceId, 0, ExactValue.Zero, ExactValue.Zero, ExactValue.Zero, ExactValue.Zero, records);
            List<GameplayFact> entries = new List<GameplayFact> { GameplayFact.Tap(data.Policy.ResourceId, ExactValue.One) };
            FactDelta delta = new FactDelta(data.Stamp, data.At(1), entries);
            groups.Clear(); rows.Clear(); records.Clear(); entries.Clear();
            Assert.That(state.Automations.Count, Is.EqualTo(1));
            Assert.That(state.Automations[0].Groups[0].Quantity, Is.EqualTo(BigInteger.One));
            Assert.That(facts.Automations.Count, Is.EqualTo(3));
            Assert.That(delta.Entries.Count, Is.EqualTo(1));
            Assert.Throws<NotSupportedException>(() => ((IList)row.Groups).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList)state.Automations).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList)facts.Automations).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList)delta.Entries).Clear());
        }

        [TestCase("-1", "0")]
        [TestCase("1/2", "0")]
        [TestCase("0", "-1")]
        [TestCase("0", "3/2")]
        public void ExactCountBoundary_RejectsNegativeAndFractionalQuantities(string owned, string index)
        {
            GameplayModelTestData data = new GameplayModelTestData();
            ExactValue count = owned == "-1" ? ExactValue.Create(-1, 1) : GameplayModelTestData.N(owned);
            ExactValue n = index == "-1" ? ExactValue.Create(-1, 1) : GameplayModelTestData.N(index);
            ConfigurationTestData.Error(data.States.CreateAutomation("automation-0001", count, n, new ProductionGroup[0], new NumericBudget()), "InvalidCount");
            Assert.That(data.Initial.State.Automations[0].Owned, Is.EqualTo(BigInteger.Zero));
        }

        [TestCase("negative-owned", "InvalidCount")]
        [TestCase("negative-index", "InvalidCount")]
        [TestCase("zero-group", "InvalidCount")]
        [TestCase("negative-group", "InvalidCount")]
        [TestCase("progress-equal-period", "InvalidProgress")]
        [TestCase("progress-after-period", "InvalidProgress")]
        [TestCase("negative-progress", "InvalidGameplayAmount")]
        [TestCase("different-period", "UnsupportedPeriodTransition")]
        [TestCase("zero-period", "InvalidGameplayAmount")]
        [TestCase("different-yield", "StaleGameplayDefinition")]
        [TestCase("wrong-resource", "UnknownContentReference")]
        [TestCase("wrong-owner", "UnknownContentReference")]
        [TestCase("wrong-definition", "StaleGameplayDefinition")]
        [TestCase("owned-mismatch", "InconsistentGameState")]
        public void InvalidGroupOrCount_ReturnsNoCandidateAndPreservesInput(string kind, string error)
        {
            GameplayModelTestData data = new GameplayModelTestData(1);
            ProductionGroup group = data.Group(kind == "zero-group" ? 0 : kind == "negative-group" ? -1 : 1);
            ExactValue progress = kind == "negative-progress" ? ExactValue.Create(-1, 1) : kind == "progress-equal-period" ? ExactValue.One
                : kind == "progress-after-period" ? GameplayModelTestData.N("1001/1000") : group.Progress;
            group = new ProductionGroup(kind == "wrong-owner" ? "automation-0002" : group.AutomationId,
                kind == "wrong-resource" ? "resource-0002" : group.ResourceId,
                kind == "wrong-definition" ? "other" : group.DefinitionIdentity, group.Quantity,
                kind == "zero-period" ? ExactValue.Zero : kind == "different-period" ? GameplayModelTestData.N("2") : group.Period,
                kind == "different-yield" ? GameplayModelTestData.N("2") : group.Production, progress);
            AutomationState row = new AutomationState("automation-0001", kind == "negative-owned" ? -1 : kind == "owned-mismatch" ? 2 : 1,
                kind == "negative-index" ? -1 : 0, new[] { group });
            GameStateSnapshot input = data.State(data.Stamp, ExactValue.Zero, row);
            ConfigurationTestData.Error(data.States.Validate(input, data.Initial.Facts, new NumericBudget()), error);
            Assert.That(data.Initial.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("0/1"));
            Assert.That(input.Automations[0], Is.SameAs(row));
        }

        [TestCase("0")]
        [TestCase("1/2")]
        public void MultipleCyclesForOneKind_AreRejectedWithoutChoosingOrAveragingProgress(string progress)
        {
            GameplayModelTestData data = new GameplayModelTestData(2);
            var row = new AutomationState("automation-0001", 2, 0, new[] { data.Group(1), data.Group(1, progress) });
            ConfigurationTestData.Error(data.States.Validate(data.State(data.Stamp, ExactValue.Zero, row), data.Initial.Facts, new NumericBudget()), "InconsistentGameState");
            Assert.That(row.Groups.Count, Is.EqualTo(2));
            Assert.That(row.Groups[1].Progress, Is.EqualTo(GameplayModelTestData.N(progress)));
        }

        [TestCase("duplicate", "DuplicateGameplayContent")]
        [TestCase("unknown", "UnknownContentReference")]
        [TestCase("missing", "InconsistentGameState")]
        [TestCase("resource", "UnknownContentReference")]
        [TestCase("negative-balance", "InvalidGameplayAmount")]
        [TestCase("null-row", "InvalidGameplayInput")]
        public void InvalidStateReferences_DoNotReturnPartialState(string kind, string error)
        {
            GameplayModelTestData data = new GameplayModelTestData();
            List<AutomationState> rows = new List<AutomationState>(data.Initial.State.Automations);
            if (kind == "duplicate")
            {
                rows[1] = rows[0];
            }
            if (kind == "unknown")
            {
                rows[0] = new AutomationState("automation-0099", 0, 0, new ProductionGroup[0]);
            }
            if (kind == "missing")
            {
                rows.RemoveAt(0);
            }
            if (kind == "null-row")
            {
                rows[0] = null;
            }
            var state = new GameStateSnapshot(data.Stamp, kind == "resource" ? "resource-0002" : data.Policy.ResourceId,
                kind == "negative-balance" ? ExactValue.Create(-1, 1) : ExactValue.Zero, rows);
            ConfigurationTestData.Error(data.States.Validate(state, data.Initial.Facts, new NumericBudget()), error);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SameNumbersInDifferentContext_CannotPairStateAndFacts(int kind)
        {
            GameplayModelTestData data = new GameplayModelTestData();
            GameplayStamp foreign = kind == 0 ? new GameplayStamp(new GameplayStamp.Scope(), data.Stamp.Evaluation, GameplayModelTestData.Identity, 0)
                : kind == 1 ? data.At(1) : new GameplayStamp(data.Stamp.Owner,
                    new FeatureEvaluationStamp(data.Stamp.Evaluation.Configuration, new FeatureEvaluationStamp.Scope(), 1), GameplayModelTestData.Identity, 0);
            ConfigurationTestData.Error(data.States.Validate(data.Initial.State, data.Facts(foreign, 0), new NumericBudget()), "StaleSessionRevision");
        }

        [Test]
        public void StructuralLimits_StopUnboundedEnumerationAndGlobalGroupOverflow()
        {
            int observed = 0;
            Assert.That(Assert.Throws<PolicyException>(() => new AutomationState("automation-0001", 0, 0, Unbounded(() => observed++))).Code,
                Is.EqualTo("GameplayCollectionLimitExceeded"));
            Assert.That(observed, Is.EqualTo(1025));
            GameplayModelTestData data = new GameplayModelTestData();
            List<ProductionGroup> first = new List<ProductionGroup>();
            List<ProductionGroup> second = new List<ProductionGroup>();
            for (int index = 0; index < 513; index++)
            {
                first.Add(data.Group(1)); second.Add(data.Group(1, id: "automation-0002"));
            }

            GameStateSnapshot state = data.State(data.Stamp, ExactValue.Zero,
                new AutomationState("automation-0001", 513, 0, first), new AutomationState("automation-0002", 513, 0, second));
            ConfigurationTestData.Error(data.States.Validate(state, data.Initial.Facts, new NumericBudget()), "ProductionGroupLimitExceeded");
        }

        [Test]
        public void OversizedCountAndSharedBudget_ReturnNoCandidate()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            var row = new AutomationState("automation-0001", BigInteger.Pow(10, 4096), 0, new ProductionGroup[0]);
            ConfigurationTestData.Error(data.States.Validate(data.State(data.Stamp, ExactValue.Zero, row), data.Initial.Facts, new NumericBudget()), "NumericLimitExceeded");
            NumericBudget budget = new NumericBudget();
            for (int index = 0; index < 1023; index++)
            {
                budget.Consume();
            }
            ConfigurationTestData.Error(data.States.Validate(data.Initial.State, data.Initial.Facts, budget), "OperationBudgetExceeded");
            Assert.That(budget.Operations, Is.EqualTo(1024));
        }

        [Test]
        public void LegacyIndependentCycles_AreRejectedWithoutPartialConversion()
        {
            GameplayModelTestData data = new GameplayModelTestData(80);
            List<ProductionGroup> groups = new List<ProductionGroup>();
            for (int index = 79; index >= 0; index--)
            {
                groups.Add(new ProductionGroup("automation-0001", data.Policy.ResourceId, GameplayModelTestData.Identity, 1,
                    ExactValue.One, ExactValue.One, ExactValue.Create(index, 100)));
            }

            var row = new AutomationState("automation-0001", 80, 0, groups);
            ConfigurationTestData.Error(data.States.Validate(data.State(data.Stamp, ExactValue.Zero, row), data.Initial.Facts, new NumericBudget()), "InconsistentGameState");
            Assert.That(row.Groups.Count, Is.EqualTo(80));
            Assert.That(row.Groups[0].Progress.ToString(), Is.EqualTo("79/100"));
            Assert.That(data.Initial.State.Automations[0].Groups.Count, Is.EqualTo(1));
        }

        private static IEnumerable<ProductionGroup> Unbounded(Action observed)
        {
            while (true)
            {
                observed();
                yield return null;
            }
        }
    }
}
