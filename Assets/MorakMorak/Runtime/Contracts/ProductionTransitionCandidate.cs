using System;

namespace MorakMorak.Contracts
{
    public sealed class ProductionTransitionCandidate
    {
        public GameTransitionCandidate Gameplay { get; }
        public SessionTimeState InputTime { get; }
        public SessionTimeState Time { get; }

        public ProductionTransitionCandidate(GameTransitionCandidate gameplay, SessionTimeState inputTime, SessionTimeState time)
        {
            if (gameplay == null || inputTime == null || time == null)
            {
                throw new ArgumentNullException("production candidate values");
            }
            Gameplay = gameplay;
            InputTime = inputTime;
            Time = time;
        }
    }
}
