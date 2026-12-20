using System;
using System.Linq;
using System.Security.Cryptography;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class OfflineSettlementWriteCandidate
    {
        private readonly byte[] _bytes;

        internal OfflineSettlementWriteCandidate(SessionProgressSave coordinator, OfflineSettlementQueueCandidate queue,
            ProgressSaveEnvelope envelope, byte[] bytes)
        {
            Coordinator = coordinator;
            Queue = queue;
            Envelope = envelope;
            _bytes = (byte[])bytes.Clone();
            using (var hash = SHA256.Create())
            {
                Version = Convert.ToBase64String(hash.ComputeHash(_bytes));
            }
        }

        internal SessionProgressSave Coordinator { get; }
        public OfflineSettlementQueueCandidate Queue { get; }
        public ProgressSaveEnvelope Envelope { get; }
        public string ExpectedCurrentVersion => Queue.Boundary.Basis.ReadVersion;
        public string Version { get; }
        public ProgressSaveLedger.SettlementReceipt Receipt => Envelope.Payload.Ledger.Receipts.Last();
        public byte[] CopyBytes() => (byte[])_bytes.Clone();
        internal bool MatchesBytes(byte[] bytes) => _bytes.SequenceEqual(bytes);
    }
}
