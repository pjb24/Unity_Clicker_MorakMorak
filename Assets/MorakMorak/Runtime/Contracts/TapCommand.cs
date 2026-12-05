namespace MorakMorak.Contracts
{
    // Constructed after valid input recognition. This does not grant session permission.
    public sealed class TapCommand
    {
        public GameplayStamp Expected { get; }

        public TapCommand(GameplayStamp expected)
        {
            Expected = expected;
        }
    }
}
