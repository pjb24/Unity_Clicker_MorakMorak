using System;

namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveKey
    {
        private ProgressSaveKey(string gameId, string slotId)
        {
            GameId = gameId;
            SlotId = slotId;
            LogicalPath = "saves/" + gameId + "/" + slotId + "/progress.json";
        }

        public string GameId { get; }
        public string SlotId { get; }
        public string LogicalPath { get; }

        public static FeatureValidationResult<ProgressSaveKey> Create(object gameId, object slotId)
        {
            if (IdentifierSyntax.ReadPrefix(gameId) != "game")
            {
                return FeatureValidationResult<ProgressSaveKey>.Failure(new FeatureDiagnostic("InvalidIdentifier", "#/gameId"));
            }

            if (IdentifierSyntax.ReadPrefix(slotId) != "slot")
            {
                return FeatureValidationResult<ProgressSaveKey>.Failure(new FeatureDiagnostic("InvalidIdentifier", "#/slotId"));
            }

            return FeatureValidationResult<ProgressSaveKey>.Success(new ProgressSaveKey((string)gameId, (string)slotId));
        }

        public FeatureDiagnostic CheckOwner(ProgressSaveKey expectedOwner)
        {
            if (expectedOwner == null)
            {
                throw new ArgumentNullException(nameof(expectedOwner));
            }

            if (!string.Equals(GameId, expectedOwner.GameId, StringComparison.Ordinal))
            {
                return new FeatureDiagnostic("SaveOwnerMismatch", "#/gameId");
            }

            if (!string.Equals(SlotId, expectedOwner.SlotId, StringComparison.Ordinal))
            {
                return new FeatureDiagnostic("SaveOwnerMismatch", "#/slotId");
            }

            return null;
        }
    }
}
