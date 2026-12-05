using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class GameplayTransitionTestData
    {
        internal readonly FeatureCatalog Catalog;
        internal readonly PrototypePolicySnapshot Policy;
        internal readonly GameplayStamp Stamp;
        internal readonly GameplayStateValidator States;
        internal readonly GameplaySnapshot Initial;

        internal GameplayTransitionTestData(string price = "10", string ratio = "6/5", int initialOwned = 0)
        {
            GameplayModelTestData context = new GameplayModelTestData();
            Catalog = context.Catalog;
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["basePrice"] = price;
            PrototypePolicyTestData.Automation(input)["growthRatio"] = ratio;
            PrototypePolicyTestData.Automation(input)["initialCount"] = initialOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Policy = PrototypePolicyTestData.Valid(input);
            Stamp = new GameplayStamp(new GameplayStamp.Scope(), context.Stamp.Evaluation, PrototypePolicyIdentity.Compute(Policy), 0);
            States = new GameplayStateValidator(Catalog, Policy, Stamp.DefinitionIdentity);
            Initial = GameplayModelTestData.Valid(States.CreateInitial(Stamp, new NumericBudget()));
        }

        internal GameplayStamp At(long revision)
        {
            return new GameplayStamp(Stamp.Owner, Stamp.Evaluation, Stamp.DefinitionIdentity, revision);
        }

        internal ProductionGroup Group(string id, BigInteger quantity, string progress = "0")
        {
            var row = Policy.Automations[id];
            return new ProductionGroup(id, row.ResourceId, Stamp.DefinitionIdentity, quantity, row.PeriodSeconds, row.Production, N(progress));
        }

        // Synthetic histories satisfy aggregate invariants; they do not simulate earlier purchases.
        internal GameplaySnapshot History(ExactValue balance, BigInteger taps, BigInteger firstN = default(BigInteger),
            BigInteger secondN = default(BigInteger), ExactValue firstSpent = null, ExactValue secondSpent = null, string firstProgress = "0", long revision = 0)
        {
            NumericPolicy numbers = new NumericPolicy(new NumericBudget());
            ExactValue tapAmount = ExactValue.Create(taps, 1);
            ExactValue totalSpent = numbers.Subtract(tapAmount, balance);
            ExactValue spentFirst = firstSpent ?? totalSpent;
            ExactValue spentSecond = secondSpent ?? ExactValue.Zero;
            List<AutomationState> states = new List<AutomationState>();
            List<AutomationFacts> facts = new List<AutomationFacts>();
            int index = 0;
            foreach (PrototypePolicySnapshot.Automation row in Policy.Automations.Values)
            {
                BigInteger n = index == 0 ? firstN : index == 1 ? secondN : BigInteger.Zero;
                BigInteger owned = row.InitialCount + n;
                ExactValue spent = index == 0 ? spentFirst : index == 1 ? spentSecond : ExactValue.Zero;
                List<ProductionGroup> groups = new List<ProductionGroup>();
                if (owned.Sign > 0)
                {
                    groups.Add(Group(row.Id, owned, index == 0 ? firstProgress : "0"));
                }
                states.Add(new AutomationState(row.Id, owned, n, groups));
                facts.Add(new AutomationFacts(row.Id, n, spent, ExactValue.Zero, 0));
                index++;
            }
            GameplayStamp stamp = At(revision);
            return GameplayModelTestData.Valid(States.Validate(new GameStateSnapshot(stamp, Policy.ResourceId, balance, states),
                new FactSnapshot(stamp, Policy.ResourceId, taps, tapAmount, ExactValue.Zero, tapAmount, totalSpent, facts), new NumericBudget()));
        }

        internal PurchaseAutomationCommand Buy(GameplaySnapshot before, string id = "automation-0001")
        {
            return new PurchaseAutomationCommand(before.State.Stamp, id, ExactValue.One);
        }

        internal static ExactValue N(string text)
        {
            return PrototypePolicyTestData.Number(text);
        }
    }
}
