using System;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveGameplayReaderTests
    {
        [Test]
        public void ReadStateAndFacts_ExactValuesAndZeroRows_PreservesIndependentFields()
        {
            var reader = new ProgressSaveGameplayReader();
            var budget = new NumericBudget();
            var state = reader.ReadState(State(), budget);
            var facts = reader.ReadFacts(Facts(), budget);

            Assert.That(state.IsValid, Is.True);
            Assert.That(facts.IsValid, Is.True);
            Assert.That(state.Value.ResourceId, Is.EqualTo("resource-0001"));
            Assert.That(state.Value.Balance, Is.EqualTo(ExactValue.Create(5, 3)));
            Assert.That(state.Value.Automations[0].ContentId, Is.EqualTo("automation-0002"));
            Assert.That(state.Value.Automations[0].Groups, Is.Empty);
            Assert.That(state.Value.Automations[1].Owned, Is.EqualTo(new BigInteger(3)));
            Assert.That(state.Value.Automations[1].PurchaseIndex, Is.EqualTo(BigInteger.One));
            ProductionGroup group = state.Value.Automations[1].Groups[0];
            Assert.That(group.AutomationId, Is.EqualTo("automation-0001"));
            Assert.That(group.ResourceId, Is.EqualTo("resource-0001"));
            Assert.That(group.DefinitionIdentity, Is.EqualTo(new string('a', 64)));
            Assert.That(group.Quantity, Is.EqualTo(new BigInteger(3)));
            Assert.That(group.Period, Is.EqualTo(ExactValue.Create(7, 3)));
            Assert.That(group.Production, Is.EqualTo(ExactValue.Create(2, 3)));
            Assert.That(group.Progress, Is.EqualTo(ExactValue.Create(1, 7)));
            Assert.That(facts.Value.TapCount, Is.EqualTo(new BigInteger(2)));
            Assert.That(facts.Value.TapAcquired, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(facts.Value.ProductionAcquired, Is.EqualTo(ExactValue.Create(2, 3)));
            Assert.That(facts.Value.TotalAcquired, Is.EqualTo(ExactValue.Create(8, 3)));
            Assert.That(facts.Value.PurchaseSpent, Is.EqualTo(ExactValue.One));
            Assert.That(facts.Value.Automations[0].Purchases, Is.EqualTo(BigInteger.Zero));
            Assert.That(facts.Value.Automations[1].Spent, Is.EqualTo(ExactValue.One));
            Assert.That(facts.Value.Automations[1].Produced, Is.EqualTo(ExactValue.Create(2, 3)));
            Assert.That(facts.Value.Automations[1].CompletedUnitCycles, Is.EqualTo(BigInteger.One));
        }

        [Test]
        public void ReadStateAndFacts_MutableInputChanged_ResultsStayDetached()
        {
            var reader = new ProgressSaveGameplayReader();
            var stateFields = State();
            var factFields = Facts();
            var stateRows = (object[])stateFields["automations"];
            var factRows = (object[])factFields["automations"];
            var state = reader.ReadState(stateFields, new NumericBudget()).Value;
            var facts = reader.ReadFacts(factFields, new NumericBudget()).Value;

            ((Dictionary<string, object>)GroupFields(stateFields)["progress"])["numerator"] = "0";
            ((Dictionary<string, object>)factRows[1])["completedUnitCycles"] = "9";
            stateRows[1] = null;
            factRows[1] = null;
            stateFields.Clear();
            factFields.Clear();

            Assert.That(state.Automations[1].Groups[0].Progress, Is.EqualTo(ExactValue.Create(1, 7)));
            Assert.That(facts.Automations[1].CompletedUnitCycles, Is.EqualTo(BigInteger.One));
        }

        [Test]
        public void ConstructStateAndFacts_MutableCollections_CopyCallerRows()
        {
            var stateRows = new List<AutomationState>
            {
                new AutomationState("automation-0001", BigInteger.Zero, BigInteger.Zero, Array.Empty<ProductionGroup>())
            };
            var factRows = new List<AutomationFacts>
            {
                new AutomationFacts("automation-0001", BigInteger.Zero, ExactValue.Zero, ExactValue.Zero, BigInteger.Zero)
            };
            var state = new ProgressSaveState("resource-0001", ExactValue.Zero, stateRows);
            var facts = new ProgressSaveFacts("resource-0001", BigInteger.Zero, ExactValue.Zero, ExactValue.Zero,
                ExactValue.Zero, ExactValue.Zero, factRows);
            stateRows.Clear();
            factRows.Clear();

            Assert.That(state.Automations.Count, Is.EqualTo(1));
            Assert.That(facts.Automations.Count, Is.EqualTo(1));
            Assert.That(((IList<AutomationState>)state.Automations).IsReadOnly, Is.True);
            Assert.That(((IList<AutomationFacts>)facts.Automations).IsReadOnly, Is.True);
        }

        [TestCase("resourceId")]
        [TestCase("balance")]
        [TestCase("automations")]
        public void ReadState_MissingRequiredField_Rejects(string name)
        {
            var fields = State();
            fields.Remove(name);
            AssertFailure(new ProgressSaveGameplayReader().ReadState(fields, new NumericBudget()), "MissingField", "#/payload/state/" + name);
        }

        [TestCase("resourceId")]
        [TestCase("tapCount")]
        [TestCase("tapAcquired")]
        [TestCase("productionAcquired")]
        [TestCase("totalAcquired")]
        [TestCase("purchaseSpent")]
        [TestCase("automations")]
        public void ReadFacts_MissingRequiredField_Rejects(string name)
        {
            var fields = Facts();
            fields.Remove(name);
            AssertFailure(new ProgressSaveGameplayReader().ReadFacts(fields, new NumericBudget()), "MissingField", "#/payload/facts/" + name);
        }

        [TestCase(null)]
        [TestCase(1)]
        [TestCase("01")]
        [TestCase("-1")]
        [TestCase(" 1")]
        [TestCase("1/2")]
        public void ReadFacts_NoncanonicalCount_Rejects(object value)
        {
            var fields = Facts();
            fields["tapCount"] = value;
            AssertFailure(new ProgressSaveGameplayReader().ReadFacts(fields, new NumericBudget()), "InvalidCount", "#/payload/facts/tapCount");
        }

        [Test]
        public void ReadFacts_CanonicalCountBound_Preserves4096DigitsAndRejects4097()
        {
            var reader = new ProgressSaveGameplayReader();
            var fields = Facts();
            string digits = new string('9', 4096);
            fields["tapCount"] = digits;
            Assert.That(reader.ReadFacts(fields, new NumericBudget()).Value.TapCount, Is.EqualTo(BigInteger.Pow(10, 4096) - 1));
            fields["tapCount"] = digits + "9";
            AssertFailure(reader.ReadFacts(fields, new NumericBudget()), "NumericLimitExceeded", "#/payload/facts/tapCount");
        }

        [TestCase("1", "0", 1, "NonCanonical")]
        [TestCase("0", "2", 1, "NonCanonical")]
        [TestCase("2", "4", 1, "NonCanonical")]
        [TestCase("-1", "2", 1, "NonCanonical")]
        [TestCase("1", "2", 2, "UnsupportedNumericSchema")]
        public void ReadState_InvalidExactValue_ReportsPolicyDiagnostic(string numerator, string denominator, int schema, string code)
        {
            var fields = State();
            var ratio = Ratio(numerator, denominator);
            ratio["numericSchema"] = schema;
            fields["balance"] = ratio;
            AssertFailure(new ProgressSaveGameplayReader().ReadState(fields, new NumericBudget()), code, "#/payload/state/balance");
        }

        [TestCase("automationId", "resource-0001", "InvalidIdentifier", "")]
        [TestCase("resourceId", "automation-0001", "InvalidIdentifier", "")]
        [TestCase("definitionIdentity", "missing-hash", "InvalidShape", "")]
        [TestCase("quantity", "0", "InvalidCount", "")]
        [TestCase("period", null, "NonCanonical", "/numerator")]
        [TestCase("production", null, "NonCanonical", "/numerator")]
        public void ReadState_InvalidGroupScalar_RejectsAtNestedPath(string field, string value, string code, string suffix)
        {
            var fields = State();
            GroupFields(fields)[field] = value == null ? (object)Ratio("0", "1") : value;
            AssertFailure(new ProgressSaveGameplayReader().ReadState(fields, new NumericBudget()), code,
                "#/payload/state/automations/1/groups/0/" + field + suffix);
        }

        [Test]
        public void ReadState_GroupArrayNullOrTooLarge_RejectsWithoutInventingGroups()
        {
            var fields = State();
            var row = (Dictionary<string, object>)((object[])fields["automations"])[1];
            object group = ((object[])row["groups"])[0];
            var reader = new ProgressSaveGameplayReader();
            const string path = "#/payload/state/automations/1/groups";
            row["groups"] = null;
            AssertFailure(reader.ReadState(fields, new NumericBudget()), "InvalidShape", path);
            row["groups"] = new[] {group, group};
            AssertFailure(reader.ReadState(fields, new NumericBudget()), "InvalidShape", path);
        }

        [Test]
        public void ReadStateAndFacts_MissingNestedFields_ReportFullPaths()
        {
            var state = State();
            var facts = Facts();
            GroupFields(state).Remove("progress");
            ((Dictionary<string, object>)((object[])facts["automations"])[1]).Remove("completedUnitCycles");
            var reader = new ProgressSaveGameplayReader();
            AssertFailure(reader.ReadState(state, new NumericBudget()), "MissingField", "#/payload/state/automations/1/groups/0/progress");
            AssertFailure(reader.ReadFacts(facts, new NumericBudget()), "MissingField", "#/payload/facts/automations/1/completedUnitCycles");
        }

        [Test]
        public void ReadStateAndFacts_AutomationArrayAboveLimit_RejectsBeforeReadingRows()
        {
            var state = State();
            var facts = Facts();
            state["automations"] = new object[65];
            facts["automations"] = new object[65];
            var reader = new ProgressSaveGameplayReader();
            AssertFailure(reader.ReadState(state, new NumericBudget()), "InvalidShape", "#/payload/state/automations");
            AssertFailure(reader.ReadFacts(facts, new NumericBudget()), "InvalidShape", "#/payload/facts/automations");
        }

        [Test]
        public void ReadStateAndFacts_DuplicateAutomationId_RejectsWithoutMerging()
        {
            var state = State();
            var facts = Facts();
            var stateRows = (object[])state["automations"];
            var factRows = (object[])facts["automations"];
            stateRows[1] = stateRows[0];
            factRows[1] = factRows[0];
            var reader = new ProgressSaveGameplayReader();
            AssertFailure(reader.ReadState(state, new NumericBudget()), "DuplicateGameplayContent", "#/payload/state/automations/1/contentId");
            AssertFailure(reader.ReadFacts(facts, new NumericBudget()), "DuplicateGameplayContent", "#/payload/facts/automations/1/contentId");
        }

        [Test]
        public void ReadStateAndFacts_SharedBudget_RejectsWhenSecondReadExhaustsIt()
        {
            var budget = new NumericBudget();
            for (int index = 0; index < NumericBudget.MaximumOperations - 4; index++)
            {
                budget.Consume();
            }

            var reader = new ProgressSaveGameplayReader();
            Assert.That(reader.ReadState(State(), budget).IsValid, Is.True);
            AssertFailure(reader.ReadFacts(Facts(), budget), "OperationBudgetExceeded", "#/payload/facts/tapAcquired");
        }

        private static Dictionary<string, object> State()
        {
            var group = new Dictionary<string, object>
            {
                ["automationId"] = "automation-0001", ["resourceId"] = "resource-0001", ["definitionIdentity"] = new string('a', 64),
                ["quantity"] = "3", ["period"] = Ratio("7", "3"), ["production"] = Ratio("2", "3"), ["progress"] = Ratio("1", "7")
            };
            return new Dictionary<string, object>
            {
                ["resourceId"] = "resource-0001", ["balance"] = Ratio("5", "3"),
                ["automations"] = new object[]
                {
                    new Dictionary<string, object> { ["contentId"] = "automation-0002", ["owned"] = "0", ["purchaseIndex"] = "0", ["groups"] = Array.Empty<object>() },
                    new Dictionary<string, object> { ["contentId"] = "automation-0001", ["owned"] = "3", ["purchaseIndex"] = "1", ["groups"] = new object[] { group } }
                }
            };
        }

        private static Dictionary<string, object> Facts()
        {
            return new Dictionary<string, object>
            {
                ["resourceId"] = "resource-0001", ["tapCount"] = "2", ["tapAcquired"] = Ratio("2", "1"),
                ["productionAcquired"] = Ratio("2", "3"), ["totalAcquired"] = Ratio("8", "3"), ["purchaseSpent"] = Ratio("1", "1"),
                ["automations"] = new object[]
                {
                    new Dictionary<string, object> { ["contentId"] = "automation-0002", ["purchases"] = "0", ["spent"] = Ratio("0", "1"), ["produced"] = Ratio("0", "1"), ["completedUnitCycles"] = "0" },
                    new Dictionary<string, object> { ["contentId"] = "automation-0001", ["purchases"] = "1", ["spent"] = Ratio("1", "1"), ["produced"] = Ratio("2", "3"), ["completedUnitCycles"] = "1" }
                }
            };
        }

        private static Dictionary<string, object> GroupFields(Dictionary<string, object> state)
        {
            var row = (Dictionary<string, object>)((object[])state["automations"])[1];
            return (Dictionary<string, object>)((object[])row["groups"])[0];
        }

        private static Dictionary<string, object> Ratio(string numerator, string denominator)
        {
            return new Dictionary<string, object> { ["numericSchema"] = 1, ["numerator"] = numerator, ["denominator"] = denominator };
        }

        private static void AssertFailure<T>(FeatureValidationResult<T> result, string code, string path) where T : class
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(path));
        }
    }
}
