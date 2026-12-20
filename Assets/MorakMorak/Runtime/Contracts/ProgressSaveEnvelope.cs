using System;

namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveEnvelope
    {
        public ProgressSaveEnvelope(ProgressSaveEnvelopeHeader header, ProgressSavePayload payload)
        {
            Header = header ?? throw new ArgumentNullException(nameof(header));
            Payload = payload ?? throw new ArgumentNullException(nameof(payload));
        }

        public ProgressSaveEnvelopeHeader Header { get; }
        public ProgressSavePayload Payload { get; }
    }
}
