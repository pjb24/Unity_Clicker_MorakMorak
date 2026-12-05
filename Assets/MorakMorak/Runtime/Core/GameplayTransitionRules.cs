using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    internal static class GameplayTransitionRules
    {
        internal static void CheckExpected(GameplaySnapshot before, GameplayStamp expected)
        {
            GameplayModelRules.Require(before != null && before.State != null && before.State.Stamp != null,
                "InvalidGameplayInput", "transition.before");
            GameplayModelRules.Require(expected != null, "StaleSessionRevision", "command.expected");
            GameplayModelRules.Require(before.State.Stamp.SameExecution(expected), "SessionOwnerMismatch", "command.owner");
            GameplayModelRules.Require(before.State.Stamp.Revision == expected.Revision, "StaleSessionRevision", "command.revision");
        }

        internal static GameplayStamp Next(GameplayStamp stamp)
        {
            GameplayModelRules.Require(stamp.Revision < long.MaxValue, "SessionRevisionExhausted", "transition.revision");
            return new GameplayStamp(stamp.Owner, stamp.Evaluation, stamp.DefinitionIdentity, checked(stamp.Revision + 1));
        }

        internal static GameTransitionCandidate Complete(ProgressRecordModel records, GameplaySnapshot source, GameStateSnapshot after,
            FactDelta delta, ExactValue acquired, ExactValue spent, NumericBudget budget)
        {
            FeatureValidationResult<GameplaySnapshot> result = records.Apply(source, after, delta, budget);
            if (!result.IsValid)
            {
                FeatureInputReader.Fail(result.Error.Code, result.Error.Field, result.Error.TargetId, result.Error.CauseId);
            }

            return new GameTransitionCandidate(source.State.Stamp, result.Value, delta, acquired, spent);
        }
    }
}
