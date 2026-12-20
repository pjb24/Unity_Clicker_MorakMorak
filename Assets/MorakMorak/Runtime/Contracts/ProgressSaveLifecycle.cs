namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveLifecycle
    {
        public ProgressSaveLifecycle(bool paused, bool suspended, bool closed, bool timeFaulted, long? wallStartUtcTicks,
            string boundaryDiagnostic, ExactValue excludedWallDuration)
        {
            Paused = paused;
            Suspended = suspended;
            Closed = closed;
            TimeFaulted = timeFaulted;
            WallStartUtcTicks = wallStartUtcTicks;
            BoundaryDiagnostic = boundaryDiagnostic;
            ExcludedWallDuration = excludedWallDuration;
        }

        public bool Paused { get; }
        public bool Suspended { get; }
        public bool Closed { get; }
        public bool TimeFaulted { get; }
        public long? WallStartUtcTicks { get; }
        public string BoundaryDiagnostic { get; }
        public ExactValue ExcludedWallDuration { get; }
    }
}
