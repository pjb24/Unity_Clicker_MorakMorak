using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    internal sealed class ConfigurationBundleIdentity
    {
        internal readonly string Definition;
        internal readonly string Graph;
        internal readonly string Support;
        internal readonly string Policy;
        internal ConfigurationBundleIdentity(FeatureConfigurationSnapshot configuration, FeatureDependencyGraph graph, FeatureCatalog catalog)
        {
            Definition = ContentDefinition(configuration);
            List<string> parts = new List<string>();
            foreach (FeatureDependency edge in graph.Dependencies)
            {
                parts.Add(Row(edge.FeatureId, edge.RequiredFeatureId, edge.Kind.ToString()));
            }

            foreach (string id in graph.FeatureIds)
            {
                parts.Add(Row("node", id));
            }

            Graph = Set(parts);
            parts.Clear();
            foreach (FeatureSupportInput.Registration registration in configuration.Support)
            {
                parts.Add(Row(registration.FeatureId, registration.ImplementationKey));
            }

            Support = Row(configuration.IsTestSupport ? "Test" : "Product", Set(parts));
            parts.Clear();
            foreach (FeatureDefinition definition in catalog.Definitions.Values)
            {
                parts.Add(Row(definition.Id, definition.DocumentName, definition.IsRequiredFoundation ? "Required" : "Optional"));
            }

            Policy = Set(parts);
        }

        internal static string ContentDefinition(FeatureConfigurationSnapshot configuration, Func<string, string> map = null)
        {
            List<string> parts = new List<string>();
            foreach (FeatureSelection selection in configuration.Features.Values)
            {
                if (selection.IsExplicit)
                {
                    parts.Add(Row(selection.FeatureId, selection.Requested ? "On" : "Off"));
                }
            }

            foreach (FeatureConfigurationSnapshot.Content content in configuration.Contents)
            {
                List<string> references = new List<string>();
                foreach (FeatureConfigurationSnapshot.Reference reference in content.References)
                {
                    references.Add(Row(map == null ? reference.Id : map(reference.Id), reference.ExpectedKind));
                }

                parts.Add(Row("content", map == null ? content.Id : map(content.Id), Set(references)));
            }

            foreach (FeatureItemRequirement item in configuration.Items)
            {
                parts.Add(Row("item", item.OwnerFeatureId, map == null ? item.ContentId : map(item.ContentId), item.AreaKey, Set(item.AdditionalFeatureIds)));
            }

            return Set(parts);
        }

        internal static string Row(params string[] values)
        {
            StringBuilder result = new StringBuilder();
            foreach (string value in values)
            {
                if (value == null)
                {
                    result.Append("-1:");
                }
                else
                {
                    result.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
                }
            }

            return result.ToString();
        }

        private static string Set(IEnumerable<string> values)
        {
            List<string> sorted = new List<string>(values);
            sorted.Sort(StringComparer.Ordinal);
            return Row(sorted.ToArray());
        }
    }
}
