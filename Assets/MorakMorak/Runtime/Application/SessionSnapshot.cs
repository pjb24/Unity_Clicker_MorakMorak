using System;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class SessionSnapshot
    {
        public AppliedFeatureConfiguration Applied { get; }
        public PrototypeGameDefinition Definition { get; }
        public GameplaySnapshot Gameplay { get; }
        public SessionTimeState Time { get; }
        public SessionReadSnapshot Read { get; }

        internal SessionSnapshot(AppliedFeatureConfiguration applied, PrototypeGameDefinition definition, GameplaySnapshot gameplay, SessionTimeState time)
        {
            if (applied == null || definition == null || gameplay == null || time == null
                || !ReferenceEquals(gameplay.State.Stamp.Evaluation, applied.Availability.Stamp)
                || gameplay.State.Stamp.DefinitionIdentity != definition.DefinitionIdentity || !gameplay.State.Stamp.Matches(time.Stamp))
            {
                throw new ArgumentException("A session root requires one applied definition and gameplay/time context.");
            }
            Applied = applied;
            Definition = definition;
            Gameplay = gameplay;
            Time = time;
            Read = new SessionReadSnapshot(gameplay, time);
        }
    }
}
