namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveCapture
    {
        public ProgressSaveCapture(long gameplayRevision, long observationRevision)
        {
            GameplayRevision = gameplayRevision;
            ObservationRevision = observationRevision;
        }

        public long GameplayRevision { get; }
        public long ObservationRevision { get; }
    }
}
