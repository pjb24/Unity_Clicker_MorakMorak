using System.Numerics;

namespace MorakMorak.Contracts
{
    public sealed class PrototypeProductionProjection
    {
        public BigInteger Completed { get; }
        public ExactValue Progress { get; }
        public ExactValue Production { get; }

        public PrototypeProductionProjection(BigInteger completed, ExactValue progress, ExactValue production)
        {
            Completed = completed;
            Progress = progress;
            Production = production;
        }
    }
}
