namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveObservation
    {
        public ProgressSaveObservation(long revision, Measurement utcStatus, long? utcTicks, string diagnostic)
        {
            Revision = revision;
            UtcStatus = utcStatus;
            UtcTicks = utcTicks;
            Diagnostic = diagnostic;
        }

        public long Revision { get; }
        public Measurement UtcStatus { get; }
        public long? UtcTicks { get; }
        public string Diagnostic { get; }

        public enum Measurement
        {
            Measured,
            Unmeasured
        }
    }
}
