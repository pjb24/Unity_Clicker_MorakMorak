using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public interface IRestoredProgressEvidence
    {
        ExactValue ConsumedOfflineTime { get; }
    }

    public sealed class SessionTimeState
    {
        public const int MaximumPendingSegments = 4096;
        public GameplayStamp Stamp { get; }
        public ExactValue ActivePlay { get; }
        public ExactValue Simulation { get; }
        public long LastCompletedReceipt { get; }
        public ExactValue HeadConsumed { get; }
        public IReadOnlyList<GameplayTimeSegment> Pending { get; }
        public IRestoredProgressEvidence RestoreEvidence { get; }

        public SessionTimeState(GameplayStamp stamp, ExactValue activePlay, ExactValue simulation, long lastCompletedReceipt,
            ExactValue headConsumed, IEnumerable<GameplayTimeSegment> pending, IRestoredProgressEvidence restoreEvidence = null)
        {
            Stamp = stamp;
            ActivePlay = activePlay;
            Simulation = simulation;
            LastCompletedReceipt = lastCompletedReceipt;
            HeadConsumed = headConsumed;
            Pending = GameplayStateLimits.Copy(pending, MaximumPendingSegments);
            RestoreEvidence = restoreEvidence;
        }
    }
}
