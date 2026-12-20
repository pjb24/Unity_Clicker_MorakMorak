using System.Text.RegularExpressions;

namespace MorakMorak.Contracts
{
    public static class IdentifierSyntax
    {
        public static string ReadPrefix(object value)
        {
            string text = value as string;
            if (text == null || text.Length > 96)
            {
                return null;
            }

            Match match = Regex.Match(text, @"\A(?<prefix>[a-z]+(?:-[a-z]+)*)-(?<number>[0-9]{4})\z");
            return match.Success && match.Groups["number"].Value != "0000" ? match.Groups["prefix"].Value : null;
        }
    }
}
