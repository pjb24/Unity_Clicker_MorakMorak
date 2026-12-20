using System;

namespace MorakMorak.Contracts
{
    public sealed class ProgressSavePayload
    {
        public ProgressSavePayload(ProgressSaveProvenance provenance, ProgressSaveState state, ProgressSaveFacts facts,
            ProgressSaveTime time, ProgressSaveObservation observation, ProgressSaveLifecycle lifecycle,
            ProgressSaveCapture capture, ProgressSaveLedger ledger)
        {
            Provenance = provenance ?? throw new ArgumentNullException(nameof(provenance));
            State = state ?? throw new ArgumentNullException(nameof(state));
            Facts = facts ?? throw new ArgumentNullException(nameof(facts));
            Time = time ?? throw new ArgumentNullException(nameof(time));
            Observation = observation ?? throw new ArgumentNullException(nameof(observation));
            Lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
            Capture = capture ?? throw new ArgumentNullException(nameof(capture));
            Ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        }

        public ProgressSaveProvenance Provenance { get; }
        public ProgressSaveState State { get; }
        public ProgressSaveFacts Facts { get; }
        public ProgressSaveTime Time { get; }
        public ProgressSaveObservation Observation { get; }
        public ProgressSaveLifecycle Lifecycle { get; }
        public ProgressSaveCapture Capture { get; }
        public ProgressSaveLedger Ledger { get; }
    }
}
