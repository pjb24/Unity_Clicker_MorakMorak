using System;
using System.Collections.Generic;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class IdentifierPolicyTests
    {
        [TestCaseSource(typeof(PolicyCases), nameof(PolicyCases.Identifier))]
        public void IdentifierPolicy_FixedCase_MatchesValueOrError(Dictionary<string, object> document)
        {
            PolicyCases.AssertCase(document, () => Evaluate(document));
        }

        internal static IdentifierPolicy CreatePolicy()
        {
            Dictionary<string, object> profile = PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json");
            Dictionary<string, string> categories = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (object value in (object[])profile["categories"])
            {
                Dictionary<string, object> category = PolicyCases.Object(value);
                if ((string)category["identifierKind"] == "content")
                {
                    categories.Add((string)category["prefix"], (string)category["contentKind"]);
                }
            }

            List<string> features = new List<string>();
            foreach (object value in (object[])profile["featureRegistry"])
            {
                features.Add((string)PolicyCases.Object(value)["id"]);
            }

            List<string> themes = new List<string>();
            foreach (object value in (object[])profile["themeIds"])
            {
                themes.Add((string)value);
            }

            return new IdentifierPolicy(new IdentifierCatalog(categories, features, themes));
        }

        private static string Evaluate(Dictionary<string, object> document)
        {
            IdentifierPolicy policy = CreatePolicy();
            switch (PolicyCases.Text(document, "operation"))
            {
                case "Identifier":
                    policy.Validate(PolicyCases.Get(document, "value"), PolicyCases.Text(document, "kind"));
                    return "Valid";
                case "Definition":
                    policy.ValidateDefinition(document["definition"]);
                    return "Valid";
                case "GameRegistry":
                    policy.ValidateGames(document["ids"]);
                    return "Valid";
                case "SaveKey":
                    return policy.SaveKey(document["gameId"], document["slotId"]);
                case "Envelope":
                    policy.ValidateEnvelope(document["envelope"], document["definition"], document["slotId"]);
                    return "ValidHeader";
                case "Rename":
                    policy.ValidateRename(document["plan"], document["source"], document["target"]);
                    return "ValidPlan";
                case "StableKey":
                    policy.ValidateDefinition(document["before"]);
                    policy.ValidateDefinition(document["after"]);
                    Dictionary<string, object> before = PolicyCases.Object(document["before"]);
                    Dictionary<string, object> after = PolicyCases.Object(document["after"]);
                    Assert.That(PolicyCases.Object(((object[])before["contents"])[0])["id"], Is.EqualTo(PolicyCases.Object(((object[])after["contents"])[0])["id"]));
                    string first = policy.SaveKey(before["gameId"], document["slotId"]);
                    string second = policy.SaveKey(after["gameId"], document["slotId"]);
                    Assert.That(second, Is.EqualTo(first));
                    return second;
                default:
                    throw new InvalidOperationException("Unknown identifier test operation");
            }
        }
    }
}
