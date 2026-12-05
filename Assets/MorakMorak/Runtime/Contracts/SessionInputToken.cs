using System;

namespace MorakMorak.Contracts
{
    public sealed class SessionInputToken
    {
        public GameplayStamp.Scope Owner { get; }
        public long Generation { get; }

        public SessionInputToken(GameplayStamp.Scope owner, long generation)
        {
            if (owner == null || generation < 0) { throw new ArgumentException("An input token requires a session and generation."); }
            Owner = owner;
            Generation = generation;
        }
    }
}
