using System;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    public sealed class PrototypePolicyTextAssetSource : IPrototypePolicySource
    {
        private readonly TextAsset _asset;
        private readonly IPrototypePolicyCodec _codec;
        private readonly string _key;

        public PrototypePolicyTextAssetSource(TextAsset asset, IPrototypePolicyCodec codec, string key)
        {
            if (codec == null)
            {
                throw new ArgumentNullException(nameof(codec));
            }
            _asset = asset; _codec = codec; _key = key;
        }

        public FeatureValidationResult<PrototypePolicyDocument> Read()
        {
            if (_asset == null || string.IsNullOrWhiteSpace(_key))
            {
                return Fail("MissingPrototypePolicyAsset");
            }
            byte[] bytes = _asset.bytes;
            if (bytes.Length > PrototypePolicyLimits.MaximumCharacters * 4)
            {
                return Fail("PrototypePolicyJsonBudgetExceeded");
            }
            string text;
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException)
            {
                return Fail("InvalidConfigurationEncoding");
            }
            if (text.Length > 0 && text[0] == '\uFEFF')
            {
                text = text.Substring(1);
            }
            FeatureValidationResult<object> parsed = _codec.Parse(text);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<PrototypePolicyDocument>.Failure(parsed.Error);
            }
            using (SHA256 hash = SHA256.Create())
            {
                string version = Convert.ToBase64String(hash.ComputeHash(bytes));
                return FeatureValidationResult<PrototypePolicyDocument>.Success(new PrototypePolicyDocument(_key, version, text, parsed.Value));
            }
        }

        private static FeatureValidationResult<PrototypePolicyDocument> Fail(string code)
        {
            return FeatureValidationResult<PrototypePolicyDocument>.Failure(new FeatureDiagnostic(code, "policy.asset"));
        }
    }
}
