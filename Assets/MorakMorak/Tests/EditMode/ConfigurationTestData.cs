using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class ConfigurationTestData
    {
        internal readonly FeatureCatalog Catalog;
        internal readonly FeatureDependencyGraph Graph;
        internal ConfigurationTestData()
        {
            Catalog = FeatureCatalog.FromIdentifierProfile(PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json")).Value;
            Graph = FeatureDependencyGraph.FromDefinition(PolicyCases.Read("Assets/MorakMorak/Configuration/FeatureDependencies.json"), Catalog).Value;
        }

        internal FeatureSupportInput Support(int revision = 1, bool implemented = true)
        {
            if (!implemented)
            {
                return ImplementedFeatureRegistry.CreateProductSupport();
            }

            List<FeatureSupportInput.Registration> registrations = new List<FeatureSupportInput.Registration>();
            foreach (string id in Catalog.Definitions.Keys)
            {
                registrations.Add(new FeatureSupportInput.Registration(id, "Test.Handler"));
            }

            return new FeatureSupportInput(revision, true, registrations);
        }

        internal PreparedFeatureConfiguration Open(FeatureConfigurationWorkspace workspace, string text, FeatureSupportInput support = null, IEnumerable<FeatureItemRequirement> items = null, FeatureDependencyGraph graph = null, int policyRevision = 1)
        {
            FeatureValidationResult<PreparedFeatureConfiguration> result = workspace.Open(text, items ?? new FeatureItemRequirement[0], Catalog, graph ?? Graph, support ?? Support(), policyRevision);
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            return result.Value;
        }

        internal AppliedFeatureConfiguration Apply(FeatureConfigurationWorkspace workspace, PreparedFeatureConfiguration candidate)
        {
            FeatureValidationResult<AppliedFeatureConfiguration> result = workspace.Apply(candidate, ConfigurationRestoreContext.NewGame());
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            return result.Value;
        }

        internal static FeatureConfigurationWorkspace Workspace(bool allowTest = true)
        {
            return new FeatureConfigurationWorkspace(new ConfigurationJsonCodec(), allowTest);
        }

        internal static string Definition(int revision = 1, bool resource = true, bool automatic = true, bool save = true, string extra = "", string game = "game-0001")
        {
            return "{\"definitionSchema\":1,\"gameId\":\"" + game + "\",\"contentRevision\":" + revision.ToString(CultureInfo.InvariantCulture) + ",\"themeId\":\"theme-0001\",\"featureFlags\":[{\"id\":\"feature-0005\",\"requested\":" + Bool(resource) + "},{\"id\":\"feature-0007\",\"requested\":" + Bool(automatic) + "},{\"id\":\"feature-0003\",\"requested\":true},{\"id\":\"feature-0030\",\"requested\":" + Bool(save) + "}" + extra + "],\"contents\":[]}";
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        internal static void Running(FeatureConfigurationWorkspace workspace)
        {
            Assert.That(workspace.Transition(ConfigurationLifetime.Initializing).IsValid, Is.True);
            Assert.That(workspace.Transition(ConfigurationLifetime.Running).IsValid, Is.True);
        }

        internal static void Error<T>(FeatureValidationResult<T> result, string code)
            where T : class
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
        }
    }
}
