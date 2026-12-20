using System;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class OfflinePolicySource
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        private OfflinePolicySource(string version, OfflinePolicyProfile policy)
        {
            Version = version;
            Policy = policy;
        }

        public string Version { get; }
        public OfflinePolicyProfile Policy { get; }

        public static FeatureValidationResult<OfflinePolicySource> Read(byte[] bytes, IOfflinePolicyCodec codec)
        {
            if (codec == null) { throw new ArgumentNullException(nameof(codec)); }
            if (bytes == null)
            {
                return FeatureValidationResult<OfflinePolicySource>.Failure(new FeatureDiagnostic("OfflinePolicySourceUnavailable", "offline.policySource"));
            }

            if (bytes.Length > SavePolicyDocumentLimits.Policy.MaxUtf8Bytes)
            {
                return FeatureValidationResult<OfflinePolicySource>.Failure(new FeatureDiagnostic("PolicyInputBudgetExceeded", "offline.policySource"));
            }

            var original = (byte[])bytes.Clone();
            string text;
            try { text = Utf8.GetString(original); }
            catch (DecoderFallbackException)
            {
                return FeatureValidationResult<OfflinePolicySource>.Failure(new FeatureDiagnostic("InvalidEncoding", "offline.policySource"));
            }

            var parsed = codec.Parse(text);
            if (!parsed.IsValid) { return FeatureValidationResult<OfflinePolicySource>.Failure(parsed.Error); }

            var policy = new OfflinePolicyValidator().Validate(parsed.Value);
            if (!policy.IsValid) { return FeatureValidationResult<OfflinePolicySource>.Failure(policy.Error); }

            using (var hash = SHA256.Create())
            {
                var version = Convert.ToBase64String(hash.ComputeHash(original));
                return FeatureValidationResult<OfflinePolicySource>.Success(new OfflinePolicySource(version, policy.Value));
            }
        }
    }
}
