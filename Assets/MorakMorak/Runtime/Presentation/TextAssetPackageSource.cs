using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    public sealed class TextAssetPackageSource : IPresentationPackageSource
    {
        private readonly TextAsset _manifest;
        private readonly Dictionary<string, TextAsset> _payloads = new Dictionary<string, TextAsset>(StringComparer.Ordinal);
        private readonly bool _invalid;
        public TextAssetPackageSource(TextAsset manifest, IEnumerable<KeyValuePair<string, TextAsset>> payloads)
        {
            if (payloads == null)
            {
                throw new ArgumentNullException(nameof(payloads));
            }

            _manifest = manifest;
            foreach (KeyValuePair<string, TextAsset> row in payloads)
            {
                if (string.IsNullOrEmpty(row.Key) || _payloads.ContainsKey(row.Key))
                {
                    _invalid = true;
                    continue;
                }

                _payloads.Add(row.Key, row.Value);
            }
        }

        public FeatureValidationResult<PresentationPackageFile> ReadManifest()
        {
            return ReadAsset(_manifest, "manifest.json", PresentationDataLimits.ManifestBytes);
        }

        public FeatureValidationResult<PresentationPackageFile> Read(string relativePath)
        {
            TextAsset asset;
            if (relativePath == null || !_payloads.TryGetValue(relativePath, out asset))
            {
                return FeatureValidationResult<PresentationPackageFile>.Failure(new FeatureDiagnostic("MissingPresentationPayload", "payloadPath", relativePath));
            }

            return ReadAsset(asset, relativePath, PresentationDataLimits.MaximumAssetBytes);
        }

        private FeatureValidationResult<PresentationPackageFile> ReadAsset(TextAsset asset, string field, int maximum)
        {
            if (_invalid || asset == null)
            {
                return FeatureValidationResult<PresentationPackageFile>.Failure(new FeatureDiagnostic("InvalidTextAssetPackage", field));
            }

            byte[] bytes = asset.bytes;
            if (bytes.Length > maximum)
            {
                return FeatureValidationResult<PresentationPackageFile>.Failure(new FeatureDiagnostic("PresentationPayloadBudgetExceeded", field));
            }

            return FeatureValidationResult<PresentationPackageFile>.Success(new PresentationPackageFile(bytes));
        }
    }
}
