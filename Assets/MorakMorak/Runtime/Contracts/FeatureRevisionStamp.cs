using System;

namespace MorakMorak.Contracts
{
    public sealed class FeatureRevisionStamp
    {
        public string GameId { get; }
        public int DefinitionSchema { get; }
        public int ContentRevision { get; }
        public int GraphRevision { get; }
        public int SupportRevision { get; }
        public int PolicyRevision { get; }

        public FeatureRevisionStamp(string gameId, int definitionSchema, int contentRevision, int graphRevision, int supportRevision, int policyRevision)
        {
            if (string.IsNullOrEmpty(gameId) || definitionSchema < 1 || contentRevision < 1 || graphRevision < 1 || supportRevision < 1 || policyRevision < 1)
            {
                throw new ArgumentException("A revision stamp requires an owner and positive versions.");
            }

            GameId = gameId;
            DefinitionSchema = definitionSchema;
            ContentRevision = contentRevision;
            GraphRevision = graphRevision;
            SupportRevision = supportRevision;
            PolicyRevision = policyRevision;
        }
    }
}
