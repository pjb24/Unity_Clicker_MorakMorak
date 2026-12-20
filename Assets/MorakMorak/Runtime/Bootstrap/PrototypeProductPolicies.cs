using System;
using System.Collections.Generic;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;

namespace MorakMorak.Bootstrap
{
    public sealed class PrototypeProductPolicies
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly Dictionary<string, OfflinePolicySource> _offlineByVersion;

        public sealed class Inputs
        {
            public Inputs(byte[] save, byte[] offline, byte[] numeric, byte[] time, IReadOnlyList<byte[]> historicalOffline = null)
            {
                Save = save;
                Offline = offline;
                Numeric = numeric;
                Time = time;
                HistoricalOffline = historicalOffline ?? Array.Empty<byte[]>();
            }

            internal byte[] Save { get; }
            internal byte[] Offline { get; }
            internal byte[] Numeric { get; }
            internal byte[] Time { get; }
            internal IReadOnlyList<byte[]> HistoricalOffline { get; }
        }

        private PrototypeProductPolicies(SavePolicyProfile save, OfflinePolicySource offline, Dictionary<string, OfflinePolicySource> offlineByVersion)
        {
            Save = save;
            Offline = offline;
            _offlineByVersion = offlineByVersion;
        }

        public SavePolicyProfile Save { get; }
        public OfflinePolicySource Offline { get; }

        public OfflinePolicySource FindOfflinePolicy(string version) => version != null && _offlineByVersion.TryGetValue(version, out var policy)
            ? policy : null;

        internal static FeatureValidationResult<PrototypeProductPolicies> Prepare(Inputs inputs, object identifier, object graph)
        {
            if (inputs == null) { return Failure(new FeatureDiagnostic("MissingProductAsset", "product.progressPolicies")); }
            var saveText = ReadText(inputs.Save, "product.savePolicy");
            if (!saveText.IsValid) { return Failure(saveText.Error); }
            var save = new SavePolicyJsonReader().Parse(saveText.Value);
            if (!save.IsValid) { return Failure(save.Error); }
            var offlineCodec = new OfflinePolicyJsonReader();
            var offline = OfflinePolicySource.Read(inputs.Offline, offlineCodec);
            if (!offline.IsValid) { return Failure(offline.Error); }
            var numericText = ReadText(inputs.Numeric, "product.numericPolicy");
            if (!numericText.IsValid) { return Failure(numericText.Error); }
            var numeric = SavePolicyJsonReader.ParseReferenceDocument(numericText.Value);
            if (!numeric.IsValid) { return Failure(numeric.Error); }
            var timeText = ReadText(inputs.Time, "product.timePolicy");
            if (!timeText.IsValid) { return Failure(timeText.Error); }
            var time = SavePolicyJsonReader.ParseReferenceDocument(timeText.Value);
            if (!time.IsValid) { return Failure(time.Error); }

            var validator = new SaveOfflinePolicyValidator();
            var checkedProfiles = validator.Validate(save.Value, offline.Value.Policy, numeric.Value, time.Value, identifier, graph);
            if (!checkedProfiles.IsValid) { return Failure(checkedProfiles.Error); }

            var policies = new Dictionary<string, OfflinePolicySource>(StringComparer.Ordinal) { [offline.Value.Version] = offline.Value };
            foreach (var bytes in inputs.HistoricalOffline)
            {
                var historical = OfflinePolicySource.Read(bytes, offlineCodec);
                if (!historical.IsValid) { return Failure(historical.Error); }
                if (policies.ContainsKey(historical.Value.Version)) { continue; }
                var compatible = validator.Validate(save.Value, historical.Value.Policy, numeric.Value, time.Value, identifier, graph);
                if (!compatible.IsValid) { return Failure(compatible.Error); }
                policies.Add(historical.Value.Version, historical.Value);
            }

            return FeatureValidationResult<PrototypeProductPolicies>.Success(new PrototypeProductPolicies(save.Value, offline.Value, policies));
        }

        private static FeatureValidationResult<string> ReadText(byte[] bytes, string field)
        {
            if (bytes == null) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("MissingProductAsset", field)); }
            var limits = SavePolicyDocumentLimits.Policy;
            if (bytes.Length > limits.MaxUtf8Bytes)
            {
                return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("PolicyInputBudgetExceeded", field));
            }
            try
            {
                string text = Utf8.GetString(bytes);
                if (text.Length > limits.MaxDecodedUtf16Units)
                {
                    return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("PolicyInputBudgetExceeded", field));
                }
                return FeatureValidationResult<string>.Success(text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text);
            }
            catch (DecoderFallbackException)
            {
                return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("InvalidEncoding", field));
            }
        }

        private static FeatureValidationResult<PrototypeProductPolicies> Failure(FeatureDiagnostic error) =>
            FeatureValidationResult<PrototypeProductPolicies>.Failure(error);
    }
}
