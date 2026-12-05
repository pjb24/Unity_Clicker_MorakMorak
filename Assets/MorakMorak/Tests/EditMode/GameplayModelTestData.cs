using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class GameplayModelTestData
    {
        internal const string Identity = "isolated-test-policy-1";
        internal readonly PrototypePolicySnapshot Policy;
        internal readonly FeatureCatalog Catalog;
        internal readonly FeatureAvailabilitySnapshot Availability;
        internal readonly GameplayStamp Stamp;
        internal readonly GameplayStateValidator States;
        internal readonly GameplaySnapshot Initial;

        internal GameplayModelTestData(int firstOwned = 0, int secondOwned = 0, int thirdOwned = 0,
            bool production = true, bool purchase = true, string firstYield = "1", string initialCount = null)
        {
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["initialCount"] = initialCount ?? firstOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PrototypePolicyTestData.Automation(input, 1)["initialCount"] = secondOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PrototypePolicyTestData.Automation(input, 2)["initialCount"] = thirdOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PrototypePolicyTestData.Automation(input)["production"] = firstYield;
            Policy = PrototypePolicyTestData.Valid(input);
            ConfigurationTestData configuration = new ConfigurationTestData();
            Catalog = configuration.Catalog;
            List<FeatureItemRequirement> items = new List<FeatureItemRequirement>();
            StringBuilder contents = new StringBuilder("{\"id\":\"resource-0001\",\"references\":[]}");
            foreach (PrototypePolicySnapshot.Automation row in Policy.Automations.Values)
            {
                contents.Append(",{\"id\":\"").Append(row.Id).Append("\",\"references\":[{\"id\":\"resource-0001\",\"expectedKind\":\"resource\"}]}");
                items.Add(new FeatureItemRequirement(Feature("AutomaticProduction"), row.Id, null, new string[0]));
                items.Add(new FeatureItemRequirement(Feature("AutomationPurchase"), row.Id, null, new string[0]));
            }

            string flags = "{\"id\":\"" + Feature("Resource") + "\",\"requested\":true},"
                + "{\"id\":\"" + Feature("AutomaticProduction") + "\",\"requested\":" + (production ? "true" : "false") + "},"
                + "{\"id\":\"" + Feature("AutomationPurchase") + "\",\"requested\":" + (purchase ? "true" : "false") + "}";
            string text = "{\"definitionSchema\":1,\"gameId\":\"game-0001\",\"contentRevision\":1,\"themeId\":\"theme-0001\",\"featureFlags\":[" + flags + "],\"contents\":[" + contents + "]}";
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration applied = configuration.Apply(workspace, configuration.Open(workspace, text, items: items));
            Availability = applied.Availability;
            Stamp = new GameplayStamp(new GameplayStamp.Scope(), Availability.Stamp, Identity, 0);
            States = new GameplayStateValidator(Catalog, Policy, Identity);
            Initial = Valid(States.CreateInitial(Stamp, new NumericBudget()));
        }

        internal string Feature(string name)
        {
            foreach (FeatureDefinition definition in Catalog.Definitions.Values)
            {
                if (definition.DocumentName == name)
                {
                    return definition.Id;
                }
            }

            throw new ArgumentException(name);
        }

        internal GameplayStamp At(long revision)
        {
            return new GameplayStamp(Stamp.Owner, Stamp.Evaluation, Identity, revision);
        }

        internal ProductionGroup Group(BigInteger quantity, string progress = "0", string id = "automation-0001")
        {
            PrototypePolicySnapshot.Automation row = Policy.Automations[id];
            return new ProductionGroup(row.Id, row.ResourceId, Identity, quantity, row.PeriodSeconds, row.Production, N(progress));
        }

        internal GameStateSnapshot State(GameplayStamp stamp, ExactValue balance, params AutomationState[] replacements)
        {
            Dictionary<string, AutomationState> rows = new Dictionary<string, AutomationState>(StringComparer.Ordinal);
            foreach (AutomationState row in Initial.State.Automations)
            {
                rows.Add(row.ContentId, row);
            }

            foreach (AutomationState row in replacements)
            {
                rows[row.ContentId] = row;
            }

            return new GameStateSnapshot(stamp, Policy.ResourceId, balance, rows.Values);
        }

        internal FactSnapshot Facts(GameplayStamp stamp, BigInteger taps, ExactValue produced = null, ExactValue spent = null,
            params AutomationFacts[] replacements)
        {
            Dictionary<string, AutomationFacts> rows = new Dictionary<string, AutomationFacts>(StringComparer.Ordinal);
            foreach (AutomationFacts row in Initial.Facts.Automations)
            {
                rows.Add(row.ContentId, row);
            }

            foreach (AutomationFacts row in replacements)
            {
                rows[row.ContentId] = row;
            }

            ExactValue tap = ExactValue.Create(taps, 1);
            ExactValue automatic = produced ?? ExactValue.Zero;
            return new FactSnapshot(stamp, Policy.ResourceId, taps, tap, automatic,
                new NumericPolicy(new NumericBudget()).Add(tap, automatic), spent ?? ExactValue.Zero, rows.Values);
        }

        internal static ExactValue N(string text) { return PrototypePolicyTestData.Number(text); }

        internal static T Valid<T>(FeatureValidationResult<T> result) where T : class
        {
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code + " " + result.Error.Field);
            return result.Value;
        }
    }
}
