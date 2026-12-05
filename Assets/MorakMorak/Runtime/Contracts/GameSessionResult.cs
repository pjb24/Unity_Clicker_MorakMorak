using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    // A failed input can follow a separately committed production settlement.
    public sealed class GameSessionResult
    {
        public bool IsSuccessful { get { return Error == null; } }
        public FeatureDiagnostic Error { get; }
        public SessionReadSnapshot Current { get; }
        public long EntryRevision { get; }
        public long SettlementRevision { get; }
        public bool InputPublished { get; }
        public IReadOnlyList<FeatureDiagnostic> NotificationErrors { get; }

        public GameSessionResult(FeatureDiagnostic error, SessionReadSnapshot current, long entryRevision, long settlementRevision,
            bool inputPublished, IEnumerable<FeatureDiagnostic> notificationErrors)
        {
            Error = error;
            Current = current;
            EntryRevision = entryRevision;
            SettlementRevision = settlementRevision;
            InputPublished = inputPublished;
            NotificationErrors = new List<FeatureDiagnostic>(notificationErrors).AsReadOnly();
        }
    }
}
