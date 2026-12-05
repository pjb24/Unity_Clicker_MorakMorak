using System;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class AutomationPurchaseTransition
    {
        private readonly GameplayStateValidator _states;
        private readonly ProgressRecordModel _records;

        public AutomationPurchaseTransition(GameplayStateValidator states)
        {
            if (states == null)
            {
                throw new ArgumentNullException(nameof(states));
            }

            _states = states;
            _records = new ProgressRecordModel(states);
        }

        public FeatureValidationResult<GameTransitionCandidate> CreateCandidate(GameplaySnapshot before, PurchaseAutomationCommand command, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(command != null, "InvalidPurchaseRequest", "command");
                GameplayTransitionRules.CheckExpected(before, command.Expected);
                GameplayModelRules.Require(command.AutomationId != null && _states.Policy.Automations.ContainsKey(command.AutomationId),
                    "InvalidPurchaseRequest", "command.automationId", command.AutomationId);
                GameplayModelRules.Require(command.Quantity != null, "InvalidPurchaseRequest", "command.quantity");
                NumericPolicy numbers = new NumericPolicy(budget);
                GameplayModelRules.Require(numbers.RequireCount(command.Quantity) == BigInteger.One, "InvalidPurchaseRequest", "command.quantity");
                AutomationState requested = Find(before.State, command.AutomationId);
                GameplayModelRules.CountValue(requested.Owned, numbers);
                GameplayModelRules.CountValue(requested.PurchaseIndex, numbers);
                GameplaySnapshot source = _states.CheckPair(before.State, before.Facts, numbers);
                AutomationState current = Find(source.State, command.AutomationId);
                PrototypePolicySnapshot.Automation policy = _states.Policy.Automations[command.AutomationId];
                ExactValue price = PrototypePolicyMath.Price(policy, current.PurchaseIndex, budget);
                GameplayModelRules.Require(numbers.Compare(source.State.Balance, price) >= 0, "InsufficientResource", "purchase.balance", command.AutomationId);
                GameplayStamp next = GameplayTransitionRules.Next(source.State.Stamp);
                ExactValue balance = numbers.Subtract(source.State.Balance, price);
                BigInteger owned = GameplayModelRules.AddCounts(current.Owned, 1, numbers);
                BigInteger index = GameplayModelRules.AddCounts(current.PurchaseIndex, 1, numbers);
                // One cycle per automation kind: additional units join its current progress.
                ExactValue progress = current.Owned.IsZero ? ExactValue.Zero : current.Groups[0].Progress;
                var groups = new[] { new ProductionGroup(current.ContentId, source.State.ResourceId,
                    source.State.Stamp.DefinitionIdentity, owned, policy.PeriodSeconds, policy.Production, progress) };
                List<AutomationState> automations = new List<AutomationState>();
                foreach (AutomationState row in source.State.Automations)
                {
                    automations.Add(row.ContentId == current.ContentId ? new AutomationState(row.ContentId, owned, index, groups) : row);
                }

                GameStateSnapshot after = new GameStateSnapshot(next, source.State.ResourceId, balance, automations);
                FactDelta delta = new FactDelta(source.State.Stamp, next, new[] { GameplayFact.Purchase(current.ContentId, source.State.ResourceId,
                    price, current.Owned, owned, current.PurchaseIndex, index) });
                // Neither the next price nor presentation work participates in this candidate.
                return GameplayTransitionRules.Complete(_records, source, after, delta, ExactValue.Zero, price, budget);
            });
        }

        private static AutomationState Find(GameStateSnapshot state, string id)
        {
            AutomationState found = null;
            foreach (AutomationState row in state.Automations)
            {
                GameplayModelRules.Require(row != null, "InvalidGameplayInput", "state.automations");
                if (row.ContentId == id)
                {
                    GameplayModelRules.Require(found == null, "DuplicateGameplayContent", "state.automations", id);
                    found = row;
                }
            }

            GameplayModelRules.Require(found != null, "InconsistentGameState", "state.automations", id);
            return found;
        }

    }
}
