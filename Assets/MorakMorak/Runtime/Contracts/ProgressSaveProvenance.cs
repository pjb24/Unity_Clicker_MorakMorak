using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using static MorakMorak.Contracts.ProgressSaveFields;

namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveProvenance
    {
        private const string Path = "#/payload/provenance";
        private const string InvalidCode = "InvalidSaveProvenance";
        private const string ReviewCode = "CompatibilityReviewRequired";
        private const string SourceKeyField = "policySourceKey";
        private static readonly string[] RequiredFields =
        {
            "definitionSchema", "graphRevision", "supportRevision", "identifierPolicyRevision", "registryRevision",
            "configurationIdentity", "graphIdentity", "supportIdentity", "featurePolicyIdentity", "isTestSupport",
            "prototypePolicySchema", "prototypePolicyRevision", "policySourceVersion", "policyIdentity", "definitionIdentity"
        };

        private ProgressSaveProvenance(IDictionary<string, object> fields)
        {
            DefinitionSchema = ReadProvenanceVersion(fields, "definitionSchema");
            GraphRevision = ReadProvenanceVersion(fields, "graphRevision");
            SupportRevision = ReadProvenanceVersion(fields, "supportRevision");
            IdentifierPolicyRevision = ReadProvenanceVersion(fields, "identifierPolicyRevision");
            RegistryRevision = ReadProvenanceVersion(fields, "registryRevision");
            ConfigurationIdentity = ReadText(fields["configurationIdentity"], "configurationIdentity");
            GraphIdentity = ReadText(fields["graphIdentity"], "graphIdentity");
            SupportIdentity = ReadText(fields["supportIdentity"], "supportIdentity");
            FeaturePolicyIdentity = ReadText(fields["featurePolicyIdentity"], "featurePolicyIdentity");
            IsTestSupport = ReadProductSupport(fields["isTestSupport"]);
            PrototypePolicySchema = ReadProvenanceVersion(fields, "prototypePolicySchema");
            PrototypePolicyRevision = ReadProvenanceVersion(fields, "prototypePolicyRevision");
            PolicySourceVersion = ReadSourceVersion(fields["policySourceVersion"]);
            PolicyIdentity = ReadHexIdentity(fields["policyIdentity"], "policyIdentity");
            DefinitionIdentity = ReadHexIdentity(fields["definitionIdentity"], "definitionIdentity");
            if (fields.TryGetValue(SourceKeyField, out object sourceKey))
            {
                PolicySourceKey = ReadText(sourceKey, SourceKeyField);
                if (string.IsNullOrWhiteSpace(PolicySourceKey))
                {
                    throw new InvalidField(InvalidCode, Path + "/" + SourceKeyField);
                }
            }
        }

        public int DefinitionSchema { get; }
        public int GraphRevision { get; }
        public int SupportRevision { get; }
        public int IdentifierPolicyRevision { get; }
        public int RegistryRevision { get; }
        public string ConfigurationIdentity { get; }
        public string GraphIdentity { get; }
        public string SupportIdentity { get; }
        public string FeaturePolicyIdentity { get; }
        public bool IsTestSupport { get; }
        public int PrototypePolicySchema { get; }
        public int PrototypePolicyRevision { get; }
        public string PolicySourceVersion { get; }
        public string PolicyIdentity { get; }
        public string DefinitionIdentity { get; }
        public string PolicySourceKey { get; }

        // Read the stored claims. Compatibility checks compare identities against verified original inputs.
        public static FeatureValidationResult<ProgressSaveProvenance> Read(object value)
        {
            try
            {
                IDictionary<string, object> fields = ReadObject(value, Path, InvalidCode);
                CheckNames(fields, Path, ReviewCode, RequiredFields, SourceKeyField);
                var provenance = new ProgressSaveProvenance(fields);
                RequireSupported(provenance.DefinitionSchema, 1, "definitionSchema", "UnsupportedDefinitionSchema");
                RequireSupported(provenance.PrototypePolicySchema, 1, "prototypePolicySchema", "UnsupportedPrototypePolicySchema");
                RequireSupported(provenance.IdentifierPolicyRevision, 3, "identifierPolicyRevision", ReviewCode);
                return FeatureValidationResult<ProgressSaveProvenance>.Success(provenance);
            }
            catch (InvalidField error)
            {
                return FeatureValidationResult<ProgressSaveProvenance>.Failure(error.Diagnostic);
            }
        }

        private static int ReadProvenanceVersion(IDictionary<string, object> fields, string name)
        {
            return ReadVersion(fields[name], Path + "/" + name, InvalidCode);
        }

        private static void RequireSupported(int version, int supported, string name, string code)
        {
            if (version != supported)
            {
                throw new InvalidField(code, Path + "/" + name);
            }
        }

        private static bool ReadProductSupport(object value)
        {
            const string field = Path + "/isTestSupport";
            if (!(value is bool isTestSupport))
            {
                throw new InvalidField(InvalidCode, field);
            }

            if (isTestSupport)
            {
                throw new InvalidField("TestFeatureSupportNotAllowed", field);
            }

            return isTestSupport;
        }

        private static string ReadText(object value, string name)
        {
            if (!(value is string text))
            {
                throw new InvalidField(InvalidCode, Path + "/" + name);
            }

            return text;
        }

        private static string ReadHexIdentity(object value, string name)
        {
            string text = ReadText(value, name);
            if (!Regex.IsMatch(text, @"\A[0-9a-f]{64}\z"))
            {
                throw new InvalidField(InvalidCode, Path + "/" + name);
            }

            return text;
        }

        private static string ReadSourceVersion(object value)
        {
            const string name = "policySourceVersion";
            string text = ReadText(value, name);
            if (text.Length == 44)
            {
                try
                {
                    byte[] hash = Convert.FromBase64String(text);
                    if (hash.Length == 32 && string.Equals(Convert.ToBase64String(hash), text, StringComparison.Ordinal))
                    {
                        return text;
                    }
                }
                catch (FormatException)
                {
                    throw new InvalidField(InvalidCode, Path + "/" + name);
                }
            }

            throw new InvalidField(InvalidCode, Path + "/" + name);
        }
    }
}
