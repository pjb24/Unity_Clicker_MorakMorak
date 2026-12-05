namespace MorakMorak.Contracts
{
    public interface IGameplayQuerySource
    {
        FeatureValidationResult<GameplayQuerySnapshot> ReadGameplay();
    }
}
