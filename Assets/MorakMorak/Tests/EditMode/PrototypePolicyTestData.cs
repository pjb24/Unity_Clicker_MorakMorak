using System.Collections.Generic;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    internal static class PrototypePolicyTestData
    {
        internal static string SourceText()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            return File.ReadAllText(Path.Combine(project, "Assets/MorakMorak/Policies/PrototypePolicy.json"));
        }

        internal static Dictionary<string, object> Input()
        {
            FeatureValidationResult<object> result = new PrototypePolicyJsonCodec().Parse(FixtureText());
            Assert.That(result.IsValid, Is.True);
            return (Dictionary<string, object>)result.Value;
        }

        internal static string FixtureText()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            return File.ReadAllText(Path.Combine(project, "Tools/Validation/Fixtures/PrototypePolicyDefinition.json"));
        }

        internal static Dictionary<string, object> Object(Dictionary<string, object> source, string field)
        {
            return (Dictionary<string, object>)source[field];
        }

        internal static Dictionary<string, object> Automation(Dictionary<string, object> source, int index = 0)
        {
            return (Dictionary<string, object>)((object[])source["automations"])[index];
        }

        internal static PrototypePolicyValidator Validator()
        {
            return new PrototypePolicyValidator(FeatureCatalog.FromIdentifierProfile(PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json")).Value);
        }

        internal static PrototypePolicySnapshot Valid(Dictionary<string, object> source = null)
        {
            FeatureValidationResult<PrototypePolicySnapshot> result = Validator().Validate(source ?? Input());
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code + " " + result.Error.Field);
            return result.Value;
        }

        internal static ExactValue Number(string text)
        {
            return new NumericPolicy(new NumericBudget()).Parse(text);
        }

        internal static void Error(Dictionary<string, object> source, string code, string field)
        {
            FeatureValidationResult<PrototypePolicySnapshot> result = Validator().Validate(source);
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }
    }
}
