namespace MorakMorak.Contracts
{
    // Keeps non-integer/oversized JSON numbers exact; version validators reject this token type.
    public sealed class ConfigurationJsonNumber
    {
        public string Token
        {
            get;
        }

        public ConfigurationJsonNumber(string token)
        {
            Token = token;
        }
    }
}
