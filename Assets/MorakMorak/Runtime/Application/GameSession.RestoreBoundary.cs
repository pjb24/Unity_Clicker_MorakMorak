using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        private ProgressSaveAdmission.Ticket _restoreTicket;
        private Holder _restoreHolder;

        internal bool IsOwnerThread => Thread.CurrentThread.ManagedThreadId == _thread;

        internal FeatureDiagnostic EnterRestoreBoundary(ProgressSaveAdmission.Ticket ticket)
        {
            var diagnostic = ticket.Binding.Check();
            if (diagnostic != null)
            {
                return diagnostic;
            }

            if (_restoreTicket != null)
            {
                return Diagnostic("SessionRestoreInProgress", "restore");
            }

            _restoreTicket = ticket;
            _restoreHolder = _holder;
            return null;
        }

        internal FeatureDiagnostic CheckRestoreBoundary(ProgressSaveAdmission.Ticket ticket)
        {
            return ticket.Binding.Check() ?? (ReferenceEquals(_restoreTicket, ticket) && ReferenceEquals(_restoreHolder, _holder)
                ? null : Diagnostic("StaleRestoreTarget", "restore"));
        }

        internal void ExitRestoreBoundary(ProgressSaveAdmission.Ticket ticket)
        {
            if (ReferenceEquals(_restoreTicket, ticket))
            {
                _restoreTicket = null;
                _restoreHolder = null;
            }
        }
    }
}
