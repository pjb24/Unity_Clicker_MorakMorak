using System;

namespace MorakMorak.Contracts
{
    // A value context, not permission to execute. GameSession owns the live root later.
    public sealed class GameplayStamp
    {
        public Scope Owner { get; }
        public FeatureEvaluationStamp Evaluation { get; }
        public string DefinitionIdentity { get; }
        public long Revision { get; }

        public GameplayStamp(Scope owner, FeatureEvaluationStamp evaluation, string definitionIdentity, long revision)
        {
            if (owner == null || evaluation == null)
            {
                throw new ArgumentNullException("gameplay context");
            }

            if (string.IsNullOrWhiteSpace(definitionIdentity) || definitionIdentity.Length > GameplayStateLimits.MaximumIdentityCharacters || revision < 0)
            {
                throw new ArgumentException("A gameplay context requires an identity and nonnegative revision.");
            }

            Owner = owner;
            Evaluation = evaluation;
            DefinitionIdentity = definitionIdentity;
            Revision = revision;
        }

        public bool SameExecution(GameplayStamp other)
        {
            return other != null && ReferenceEquals(Owner, other.Owner) && ReferenceEquals(Evaluation, other.Evaluation)
                && string.Equals(DefinitionIdentity, other.DefinitionIdentity, StringComparison.Ordinal);
        }

        public bool Matches(GameplayStamp other)
        {
            return SameExecution(other) && Revision == other.Revision;
        }

        public sealed class Scope { }
    }
}
