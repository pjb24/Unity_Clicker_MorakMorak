#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
using System;
using System.Runtime.CompilerServices;
using System.Threading;

[assembly: InternalsVisibleTo("MorakMorak.Application")]
[assembly: InternalsVisibleTo("MorakMorak.Bootstrap")]
[assembly: InternalsVisibleTo("MorakMorak.Infrastructure")]

namespace MorakMorak.Contracts
{
    internal static class AndroidSaveVerification
    {
        internal const string SlotId = "slot-0002";
        internal const string IntentExtra = "morakmorak.saveVerification";
        internal const string BeforeW4 = "before-w4";
        internal const string AfterCurrentName = "after-current-name";
        internal const string AfterBackupName = "after-backup-name";
        internal const string AfterSourceRemoval = "after-source-removal";
        internal const string BeforeW6 = "before-w6";
        internal const string AfterW6 = "after-w6";

        private static Selection _selection;

        internal static bool Configure(string command, Action<string> log)
        {
            if (string.IsNullOrEmpty(command) || command == "observe") { return true; }

            var parts = command.Split(':');
            if (parts.Length != 2) { return false; }
            bool settlement = parts[0] == "settlement";
            StoragePublishMode mode;
            switch (parts[0])
            {
                case "create": mode = StoragePublishMode.Create; break;
                case "rotate":
                case "settlement": mode = StoragePublishMode.Rotate; break;
                case "repair": mode = StoragePublishMode.Repair; break;
                default: return false;
            }

            string point = parts[1];
            bool supported = point == BeforeW4 || point == AfterCurrentName || point == AfterSourceRemoval || point == BeforeW6
                || (point == AfterBackupName && mode == StoragePublishMode.Rotate)
                || (point == AfterW6 && settlement);
            return supported && Interlocked.CompareExchange(ref _selection, new Selection(mode, settlement, point, log), null) == null;
        }

        internal static bool IsSelected(StoragePublishRequest request, string point)
        {
            var selection = Volatile.Read(ref _selection);
            var operation = request.Operation;
            return selection != null && Volatile.Read(ref selection.Triggered) == 0
                && selection.Point == point && selection.Mode == request.Mode && operation != null
                && selection.Settlement == operation.IsVerificationSettlement
                && operation.Owner.GameId == "game-0003" && operation.Owner.SlotId == SlotId;
        }

        internal static void StopAt(StoragePublishRequest request, string point, string observation)
        {
            if (!IsSelected(request, point)) { return; }
            var selection = Volatile.Read(ref _selection);
            if (Interlocked.Exchange(ref selection.Triggered, 1) != 0) { return; }

            var operation = request.Operation;
            selection.Log($"[MorakMorak.SaveVerification] checkpoint={point} game={operation.Owner.GameId} slot={operation.Owner.SlotId}"
                + $" operation={operation.OperationId:N} mode={request.Mode} settlement={selection.Settlement}"
                + $" candidate={request.Temporary.Version} current={request.Current.Version ?? "none"}"
                + $" previous={request.PreviousNormal.Version ?? "none"} {observation}");
            // Keep the selected call at the boundary until the operator terminates the test process.
            Thread.Sleep(Timeout.Infinite);
        }

        private sealed class Selection
        {
            internal Selection(StoragePublishMode mode, bool settlement, string point, Action<string> log)
            {
                Mode = mode;
                Settlement = settlement;
                Point = point;
                Log = log;
            }

            internal readonly StoragePublishMode Mode;
            internal readonly bool Settlement;
            internal readonly string Point;
            internal readonly Action<string> Log;
            internal int Triggered;
        }
    }
}
#endif
