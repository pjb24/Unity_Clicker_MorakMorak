using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class SessionTimeState
    {
        public const int MaximumPendingSegments = 4096;
        public GameplayStamp Stamp { get; }
        public ExactValue ActivePlay { get; }
        public ExactValue Simulation { get; }
        public long LastCompletedReceipt { get; }
        public ExactValue HeadConsumed { get; }
        public IReadOnlyList<GameplayTimeSegment> Pending { get; }

        public SessionTimeState(GameplayStamp stamp, ExactValue activePlay, ExactValue simulation, long lastCompletedReceipt,
            ExactValue headConsumed, IEnumerable<GameplayTimeSegment> pending)
        {
            Stamp = stamp;
            ActivePlay = activePlay;
            Simulation = simulation;
            LastCompletedReceipt = lastCompletedReceipt;
            HeadConsumed = headConsumed;
            Pending = GameplayStateLimits.Copy(pending, MaximumPendingSegments);
        }
    }
}
