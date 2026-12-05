namespace MorakMorak.Contracts
{
    public sealed class SessionLifecycleSnapshot
    {
        public string State { get; }
        public bool TimeFaulted { get; }
        public long InputGeneration { get; }
        public string BoundaryDiagnostic { get; }
        // Null means no measured closed wall interval: none, still open, or unmeasurable.
        public ExactValue ExcludedWallDuration { get; }

        public SessionLifecycleSnapshot(string state, bool timeFaulted, long inputGeneration, string boundaryDiagnostic, ExactValue excludedWallDuration)
        {
            State = state; TimeFaulted = timeFaulted; InputGeneration = inputGeneration;
            BoundaryDiagnostic = boundaryDiagnostic; ExcludedWallDuration = excludedWallDuration;
        }
    }
}
