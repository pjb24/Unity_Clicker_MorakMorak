using System;

namespace MorakMorak.Contracts
{
    public sealed class SessionReadSnapshot
    {
        public GameplaySnapshot Gameplay { get; }
        public ExactValue ActivePlay { get; }
        public ExactValue Simulation { get; }
        public long LastCompletedReceipt { get; }

        public SessionReadSnapshot(GameplaySnapshot gameplay, SessionTimeState time)
        {
            if (gameplay == null || time == null || !gameplay.State.Stamp.Matches(time.Stamp))
            {
                throw new ArgumentException("A session read requires one published revision.");
            }
            Gameplay = gameplay;
            ActivePlay = time.ActivePlay;
            Simulation = time.Simulation;
            LastCompletedReceipt = time.LastCompletedReceipt;
        }
    }
}
