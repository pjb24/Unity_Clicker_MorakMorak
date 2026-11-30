using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class ConfigurationJsonCodec : IConfigurationCodec
    {
        public const int MaximumCharacters = 1048576;
        public const int MaximumDepth = 64;
        public FeatureValidationResult<object> Parse(string text)
        {
            return StrictJson.Parse(text, MaximumCharacters, MaximumDepth, "ConfigurationJsonBudgetExceeded", "definition");
        }
        public FeatureValidationResult<string> Encode(FeatureConfigurationSnapshot configuration)
        {
            if (configuration == null)
            {
                return Fail<string>("MissingFeatureConfiguration", "configuration");
            }

            StringBuilder text = new StringBuilder();
            text.Append("{\"definitionSchema\":").Append(configuration.Revision.DefinitionSchema.ToString(CultureInfo.InvariantCulture));
            text.Append(",\"gameId\":");
            StrictJson.Quote(text, configuration.Revision.GameId);
            text.Append(",\"contentRevision\":").Append(configuration.Revision.ContentRevision.ToString(CultureInfo.InvariantCulture));
            text.Append(",\"themeId\":");
            StrictJson.Quote(text, configuration.ThemeId);
            text.Append(",\"featureFlags\":[");
            List<string> ids = new List<string>(configuration.Features.Keys);
            ids.Sort(StringComparer.Ordinal);
            bool first = true;
            foreach (string id in ids)
            {
                FeatureSelection selection = configuration.Features[id];
                if (!selection.IsExplicit)
                {
                    continue;
                }

                if (!first)
                {
                    text.Append(',');
                }

                first = false;
                text.Append("{\"id\":");
                StrictJson.Quote(text, id);
                text.Append(",\"requested\":").Append(selection.Requested ? "true}" : "false}");
            }

            text.Append("],\"contents\":[");
            first = true;
            foreach (FeatureConfigurationSnapshot.Content content in configuration.Contents)
            {
                if (!first)
                {
                    text.Append(',');
                }

                first = false;
                text.Append("{\"id\":");
                StrictJson.Quote(text, content.Id);
                text.Append(",\"references\":[");
                bool firstReference = true;
                foreach (FeatureConfigurationSnapshot.Reference reference in content.References)
                {
                    if (!firstReference)
                    {
                        text.Append(',');
                    }

                    firstReference = false;
                    text.Append("{\"id\":");
                    StrictJson.Quote(text, reference.Id);
                    text.Append(",\"expectedKind\":");
                    StrictJson.Quote(text, reference.ExpectedKind);
                    text.Append('}');
                }

                text.Append("]}");
            }

            text.Append("]}");
            if (text.Length > MaximumCharacters)
            {
                return Fail<string>("ConfigurationJsonBudgetExceeded", "text");
            }

            return FeatureValidationResult<string>.Success(text.ToString());
        }

        private static FeatureValidationResult<T> Fail<T>(string code, string field)
            where T : class
        {
            return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, field));
        }

    }
}
