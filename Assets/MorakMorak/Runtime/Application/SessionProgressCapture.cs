using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // Detached session values that can later be combined with independently admitted ledger evidence.
    public sealed class SessionProgressCapture
    {
        internal SessionProgressCapture(ProgressSaveKey owner, int contentRevision, ProgressSaveProvenance provenance,
            ProgressSaveState state, ProgressSaveFacts facts, ProgressSaveTime time, ProgressSaveObservation observation,
            ProgressSaveLifecycle lifecycle, ProgressSaveCapture capture, GameplayStamp.Scope sessionScope)
        {
            Owner = owner;
            ContentRevision = contentRevision;
            Provenance = provenance;
            State = state;
            Facts = facts;
            Time = time;
            Observation = observation;
            Lifecycle = lifecycle;
            Capture = capture;
            SessionScope = sessionScope;
        }

        public ProgressSaveKey Owner { get; }
        public int ContentRevision { get; }
        public ProgressSaveProvenance Provenance { get; }
        public ProgressSaveState State { get; }
        public ProgressSaveFacts Facts { get; }
        public ProgressSaveTime Time { get; }
        public ProgressSaveObservation Observation { get; }
        public ProgressSaveLifecycle Lifecycle { get; }
        public ProgressSaveCapture Capture { get; }
        internal GameplayStamp.Scope SessionScope { get; }
    }
}
