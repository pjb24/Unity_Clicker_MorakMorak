namespace MorakMorak.Contracts
{
    // Domain value pair only; this is not the Application SessionSnapshot publisher.
    public sealed class GameplaySnapshot
    {
        public GameStateSnapshot State { get; }
        public FactSnapshot Facts { get; }

        public GameplaySnapshot(GameStateSnapshot state, FactSnapshot facts)
        {
            State = state;
            Facts = facts;
        }
    }
}
