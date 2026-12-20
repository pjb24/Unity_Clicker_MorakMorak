using System;
using System.Collections.Generic;
using static MorakMorak.Contracts.ProgressSaveFields;

namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveEnvelopeHeader
    {
        private const int SupportedSaveSchema = 1;
        private const int SupportedNumericSchema = 1;
        private const int SupportedTimeSchema = 1;
        private static readonly string[] RequiredFields =
        {
            "saveSchema", "gameId", "slotId", "contentRevision", "numericSchema", "timeSchema", "payload"
        };

        private ProgressSaveEnvelopeHeader(ProgressSaveKey owner, int contentRevision)
        {
            Owner = owner;
            ContentRevision = contentRevision;
        }

        public ProgressSaveKey Owner { get; }
        public int SaveSchema { get { return SupportedSaveSchema; } }
        public int ContentRevision { get; }
        public int NumericSchema { get { return SupportedNumericSchema; } }
        public int TimeSchema { get { return SupportedTimeSchema; } }

        public static ProgressSaveEnvelopeHeader ForWrite(ProgressSaveKey owner, int contentRevision)
        {
            if (contentRevision < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(contentRevision));
            }

            return new ProgressSaveEnvelopeHeader(owner ?? throw new ArgumentNullException(nameof(owner)), contentRevision);
        }

        // Admit the owner's envelope before a caller reads any payload fields.
        public static FeatureValidationResult<ProgressSaveEnvelopeHeader> Read(object value, ProgressSaveKey expectedOwner)
        {
            if (expectedOwner == null)
            {
                throw new ArgumentNullException(nameof(expectedOwner));
            }

            try
            {
                IDictionary<string, object> fields = ReadObject(value, "#", "InvalidShape");
                CheckNames(fields, "#", "MissingField", RequiredFields);
                var owner = ProgressSaveKey.Create(fields["gameId"], fields["slotId"]);
                if (!owner.IsValid)
                {
                    return FeatureValidationResult<ProgressSaveEnvelopeHeader>.Failure(owner.Error);
                }

                FeatureDiagnostic mismatch = owner.Value.CheckOwner(expectedOwner);
                if (mismatch != null)
                {
                    return FeatureValidationResult<ProgressSaveEnvelopeHeader>.Failure(mismatch);
                }

                RequireSupported(fields, "saveSchema", SupportedSaveSchema, "UnsupportedSaveSchema");
                RequireSupported(fields, "numericSchema", SupportedNumericSchema, "UnsupportedNumericSchema");
                RequireSupported(fields, "timeSchema", SupportedTimeSchema, "UnsupportedTimeSchema");
                int contentRevision = ReadVersion(fields["contentRevision"], "#/contentRevision", "InvalidVersion");
                ReadObject(fields["payload"], "#/payload", "InvalidShape");
                return FeatureValidationResult<ProgressSaveEnvelopeHeader>.Success(new ProgressSaveEnvelopeHeader(owner.Value, contentRevision));
            }
            catch (InvalidField error)
            {
                return FeatureValidationResult<ProgressSaveEnvelopeHeader>.Failure(error.Diagnostic);
            }
        }

        private static void RequireSupported(IDictionary<string, object> fields, string name, int supported, string code)
        {
            string path = "#/" + name;
            if (ReadVersion(fields[name], path, "InvalidVersion") != supported)
            {
                throw new InvalidField(code, path);
            }
        }
    }
}
