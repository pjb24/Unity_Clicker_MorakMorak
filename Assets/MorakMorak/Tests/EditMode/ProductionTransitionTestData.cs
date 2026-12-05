using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class ProductionTransitionTestData
    {
        internal readonly PrototypePolicySnapshot Policy;
        internal readonly GameplayStateValidator States;
        internal readonly GameplaySnapshot Initial;

        internal ProductionTransitionTestData(int firstOwned = 1, int secondOwned = 0, int thirdOwned = 0, string period = "1", string yield = "1", string secondYield = "10")
        {
            var context = new GameplayModelTestData();
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["initialCount"] = firstOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PrototypePolicyTestData.Automation(input, 1)["initialCount"] = secondOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PrototypePolicyTestData.Automation(input, 2)["initialCount"] = thirdOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PrototypePolicyTestData.Automation(input)["periodSeconds"] = period;
            PrototypePolicyTestData.Automation(input)["production"] = yield;
            PrototypePolicyTestData.Automation(input, 1)["production"] = secondYield;
            Policy = PrototypePolicyTestData.Valid(input);
            var stamp = new GameplayStamp(new GameplayStamp.Scope(), context.Stamp.Evaluation, PrototypePolicyIdentity.Compute(Policy), 0);
            States = new GameplayStateValidator(context.Catalog, Policy, stamp.DefinitionIdentity);
            Initial = GameplayModelTestData.Valid(States.CreateInitial(stamp, new NumericBudget()));
        }

        internal GameplayTimeSegment Segment(GameplaySnapshot snapshot, long receipt, string duration,
            GameplayTimeRoute route = GameplayTimeRoute.Running, string[] ids = null)
        {
            return new GameplayTimeSegment(snapshot.State.Stamp, receipt, route, N(duration), ids ?? new[] { "automation-0001", "automation-0002", "automation-0003" });
        }

        internal SessionTimeState Queue(GameplaySnapshot snapshot, params GameplayTimeSegment[] segments)
        {
            return new SessionTimeState(snapshot.State.Stamp, ExactValue.Zero, ExactValue.Zero, 0, ExactValue.Zero, segments);
        }

        internal ProductionTransitionCandidate Advance(GameplaySnapshot snapshot, SessionTimeState time, int count = 1, string duration = null)
        {
            return GameplayModelTestData.Valid(new AutomaticProductionTransition(States).CreateCandidate(snapshot, time,
                Command(snapshot, time, count, duration), new NumericBudget()));
        }

        internal ProductionAdvanceCommand Command(GameplaySnapshot snapshot, SessionTimeState time, int count = 1, string duration = null)
        {
            return new ProductionAdvanceCommand(snapshot.State.Stamp, time.Pending[0].Receipt, time.HeadConsumed, count, duration == null ? null : N(duration));
        }

        internal GameplaySnapshot Funded(string amount)
        {
            ExactValue value = N(amount);
            return GameplayModelTestData.Valid(States.Validate(new GameStateSnapshot(Initial.State.Stamp, Policy.ResourceId, value, Initial.State.Automations),
                new FactSnapshot(Initial.State.Stamp, Policy.ResourceId, value.Numerator, value, ExactValue.Zero, value, ExactValue.Zero, Initial.Facts.Automations), new NumericBudget()));
        }

        internal static ExactValue N(string text)
        {
            return PrototypePolicyTestData.Number(text);
        }
    }
}
