using System;

namespace MorakMorak.Contracts
{
    // A fully checked domain proposal. GameSession must still check/publish it atomically.
    public sealed class GameTransitionCandidate
    {
        public GameplayStamp Input { get; }
        public GameplaySnapshot Snapshot { get; }
        public FactDelta Delta { get; }
        public ExactValue Acquired { get; }
        public ExactValue Spent { get; }

        public GameTransitionCandidate(GameplayStamp input, GameplaySnapshot snapshot, FactDelta delta, ExactValue acquired, ExactValue spent)
        {
            if (input == null || snapshot == null || delta == null || acquired == null || spent == null)
            {
                throw new ArgumentNullException("transition candidate values");
            }

            Input = input;
            Snapshot = snapshot;
            Delta = delta;
            Acquired = acquired;
            Spent = spent;
        }
    }
}
