using System;
using System.Linq;
using System.Security.Cryptography;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class OfflineHistoryWriteCandidate
    {
        private readonly byte[] _bytes;

        internal OfflineHistoryWriteCandidate(SessionProgressSave coordinator, ProgressSaveAdmission.Binding binding,
            ProgressSaveRecovery.Result basis, OfflineHistoryCompaction projection, object session, byte[] bytes)
        {
            Coordinator = coordinator;
            Binding = binding;
            Basis = basis;
            Projection = projection;
            Session = session;
            _bytes = (byte[])bytes.Clone();
            using (var hash = SHA256.Create())
            {
                Version = Convert.ToBase64String(hash.ComputeHash(_bytes));
            }
        }

        internal SessionProgressSave Coordinator { get; }
        internal ProgressSaveAdmission.Binding Binding { get; }
        internal OfflineHistoryCompaction Projection { get; }
        internal object Session { get; }
        public ProgressSaveRecovery.Result Basis { get; }
        public ProgressSaveEnvelope Envelope => Projection.Envelope;
        public string ExpectedCurrentVersion => Basis.ReadVersion;
        public string Version { get; }
        public byte[] CopyBytes() => (byte[])_bytes.Clone();
        internal bool MatchesBytes(byte[] bytes) => _bytes.SequenceEqual(bytes);
    }
}
