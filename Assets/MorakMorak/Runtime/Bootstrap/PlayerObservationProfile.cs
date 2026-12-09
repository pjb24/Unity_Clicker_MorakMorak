using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;

namespace MorakMorak.Bootstrap
{
    public sealed class PlayerObservationProfile
    {
        public const string ResourceKey = "Diagnostics/PlayerObservation";
        public bool Enabled { get; }
        private PlayerObservationProfile(bool enabled) { Enabled = enabled; }
        // Missing is intentionally disabled. Malformed/unknown settings are never enabled by fallback.
        public static FeatureValidationResult<PlayerObservationProfile> Read(string text)
        {
            if (text == null) { return FeatureValidationResult<PlayerObservationProfile>.Success(new PlayerObservationProfile(false)); }
            if (text.Length <= 256)
            {
                var parsed = new ConfigurationJsonCodec().Parse(text);
                var fields = parsed.IsValid ? parsed.Value as IDictionary<string, object> : null;
                object schema, enabled;
                if (fields != null && fields.Count == 2 && fields.TryGetValue("schemaVersion", out schema)
                    && schema is long && (long)schema == 1
                    && fields.TryGetValue("enabled", out enabled) && enabled is bool)
                { return FeatureValidationResult<PlayerObservationProfile>.Success(new PlayerObservationProfile((bool)enabled)); }
            }
            return FeatureValidationResult<PlayerObservationProfile>.Failure(new FeatureDiagnostic("InvalidPlayerObservationProfile", ResourceKey));
        }
    }
}
