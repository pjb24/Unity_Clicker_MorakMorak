using System;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class TapResourceTransition
    {
        private readonly GameplayStateValidator _states;
        private readonly ProgressRecordModel _records;

        public TapResourceTransition(GameplayStateValidator states)
        {
            if (states == null)
            {
                throw new ArgumentNullException(nameof(states));
            }

            _states = states;
            _records = new ProgressRecordModel(states);
        }

        public FeatureValidationResult<GameTransitionCandidate> CreateCandidate(GameplaySnapshot before, TapCommand command, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(command != null, "InvalidTapRequest", "command");
                GameplayTransitionRules.CheckExpected(before, command.Expected);
                NumericPolicy numbers = new NumericPolicy(budget);
                GameplaySnapshot source = _states.CheckPair(before.State, before.Facts, numbers);
                GameplayStamp next = GameplayTransitionRules.Next(source.State.Stamp);
                ExactValue amount = _states.Policy.TapAmount;
                ExactValue balance = numbers.Add(source.State.Balance, amount);
                GameStateSnapshot after = new GameStateSnapshot(next, source.State.ResourceId, balance, source.State.Automations);
                FactDelta delta = new FactDelta(source.State.Stamp, next, new[] { GameplayFact.Tap(source.State.ResourceId, amount) });
                return GameplayTransitionRules.Complete(_records, source, after, delta, amount, ExactValue.Zero, budget);
            });
        }
    }
}
