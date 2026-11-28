using System;

namespace MorakMorak.Contracts
{
    // Scope identity is an opaque pure value, never a Unity object, path or clock token.
    public sealed class FeatureEvaluationStamp
    {
        public FeatureRevisionStamp Configuration { get; }
        public Scope Owner { get; }
        public int EvaluationRevision { get; }

        public FeatureEvaluationStamp(FeatureRevisionStamp configuration, Scope owner, int evaluationRevision)
        {
            if (configuration == null || owner == null)
            {
                throw new ArgumentNullException("evaluation input");
            }

            if (evaluationRevision < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(evaluationRevision));
            }

            Configuration = configuration;
            Owner = owner;
            EvaluationRevision = evaluationRevision;
        }

        public sealed class Scope { }
    }
}
