using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class PrototypeSupplyTestData
    {
        internal readonly ConfigurationTestData Configuration = new ConfigurationTestData();
        internal readonly PrototypePolicyJsonCodec Codec = new PrototypePolicyJsonCodec();
        internal readonly ProductGameRegistry Registry;
        internal readonly PrototypeGameDefinitionValidator Validator;
        internal PrototypeSupplyTestData()
        {
            Registry = GameplayModelTestData.Valid(ProductGameRegistry.Validate(new ConfigurationJsonCodec().Parse(RegistryText()).Value, Configuration.Catalog));
            Validator = new PrototypeGameDefinitionValidator(Configuration.Catalog, Configuration.Graph, Registry, 3);
        }
        internal static string Project { get { return Path.GetDirectoryName(UnityEngine.Application.dataPath); } }
        internal static string RegistryText()
        {
            return File.ReadAllText(Path.Combine(Project, "Assets/MorakMorak/Policies/ProductGameRegistry.json"));
        }
        internal static FeatureSupportInput RevisionTwoSupport() => new FeatureSupportInput(2, false,
            ImplementedFeatureRegistry.CreateProductSupport().Registrations.Where(entry =>
                entry.FeatureId != "feature-0003" && entry.FeatureId != "feature-0030"));
        internal static string ConfigurationText(int revision = 1)
        {
            return File.ReadAllText(Path.Combine(Project, "Tools/Validation/Fixtures/PrototypeGameDefinition.json")).Replace("\"contentRevision\": 1", "\"contentRevision\": " + revision);
        }
        internal PrototypePolicyDocument Document(string text = null)
        {
            text = text ?? PrototypePolicyTestData.FixtureText();
            return new PrototypePolicyDocument("policy.json", Hash(text), text, Codec.Parse(text).Value);
        }
        internal static string Hash(string text)
        {
            using (SHA256 hash = SHA256.Create())
            {
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text)));
            }
        }
        internal sealed class Source : IPrototypePolicySource
        {
            internal PrototypePolicyDocument Document;
            internal FeatureDiagnostic Error;
            internal Action OnRead;
            internal int Reads;
            public FeatureValidationResult<PrototypePolicyDocument> Read()
            {
                Reads++; if (OnRead != null) { OnRead(); }
                return Error == null ? FeatureValidationResult<PrototypePolicyDocument>.Success(Document) : FeatureValidationResult<PrototypePolicyDocument>.Failure(Error);
            }
        }
        internal sealed class Store : IConfigurationStore
        {
            internal string Text = PrototypePolicyTestData.FixtureText();
            internal string Failure;
            internal int Commits;
            internal Action OnCommit;
            public FeatureValidationResult<ConfigurationFileSnapshot> Read(string key)
            {
                return FeatureValidationResult<ConfigurationFileSnapshot>.Success(new ConfigurationFileSnapshot(Text, Hash(Text)));
            }
            public FeatureValidationResult<ConfigurationFileSnapshot> Commit(string key, string text, string expectedVersion)
            {
                Commits++; if (OnCommit != null) { OnCommit(); }
                string failure = Failure ?? (Hash(Text) == expectedVersion ? null : "ConfigurationWriteConflict");
                if (failure != null)
                {
                    return FeatureValidationResult<ConfigurationFileSnapshot>.Failure(new FeatureDiagnostic(failure, key));
                }
                Text = text; return Read(key);
            }
        }
    }
}
