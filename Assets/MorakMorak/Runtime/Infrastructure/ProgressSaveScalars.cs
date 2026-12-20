using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;

namespace MorakMorak.Infrastructure
{
    internal static class ProgressSaveScalars
    {
        internal const string InvalidProvenance = "InvalidSaveProvenance";
        private static readonly string[] OfflineSpanFields = { "intervalOrdinal", "from", "to" };
        private static readonly string[] RatioFields = { "numericSchema", "numerator", "denominator" };

        internal static string ReadId(object value, string prefix, string path)
        {
            if (IdentifierSyntax.ReadPrefix(value) != prefix)
            {
                throw new InvalidField("InvalidIdentifier", path);
            }

            return (string)value;
        }

        internal static string ReadDefinitionIdentity(object value, string path)
        {
            if (!(value is string identity) || !Regex.IsMatch(identity, @"\A[0-9a-f]{64}\z"))
            {
                throw new InvalidField("InvalidShape", path);
            }

            return identity;
        }

        internal static ExactValue ReadRatio(object value, string path, ProgressSaveReadWork work, bool positive = false)
        {
            return ReadRatio(value, path, work.Take(path), positive);
        }

        internal static ExactValue ReadRatio(object value, string path, NumericBudget budget, bool positive = false)
        {
            var fields = Object(value, path);
            Fields(fields, path, RatioFields);
            ExactValue ratio;
            try
            {
                ratio = NumericSavePolicy.Restore(fields["numericSchema"], fields["numerator"], fields["denominator"], budget);
            }
            catch (PolicyException error)
            {
                throw new InvalidField(error.Code, path);
            }

            if (positive && ratio.Numerator.IsZero)
            {
                throw new InvalidField("NonCanonical", path + "/numerator");
            }

            return ratio;
        }

        internal static List<string> ReadProductionIds(object value, string path)
        {
            object[] items = ArrayValue(value, path);
            if (items.Length > PrototypePolicyLimits.MaximumAutomations)
            {
                throw new InvalidField("InvalidShape", path);
            }

            var ids = new List<string>(items.Length);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < items.Length; index++)
            {
                string itemPath = Item(path, index);
                string id = ReadId(items[index], "automation", itemPath);
                if (!seen.Add(id))
                {
                    throw new InvalidField("DuplicateGameplayContent", itemPath);
                }

                ids.Add(id);
            }

            return ids;
        }

        internal static int Compare(ExactValue left, ExactValue right, string path, ProgressSaveReadWork work)
        {
            work.Take(path).Consume();
            return (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);
        }

        internal static ProgressSaveObservation.Measurement ReadMeasurement(object value, string path)
        {
            switch (value as string)
            {
                case "Measured": return ProgressSaveObservation.Measurement.Measured;
                case "Unmeasured": return ProgressSaveObservation.Measurement.Unmeasured;
                default: throw new InvalidField("InvalidShape", path);
            }
        }

        internal static long ReadSequence(object value, string path, bool positive = false)
        {
            string text = value as string;
            if (text == null || text.Length > 19 || !NumericSavePolicy.IsCanonicalDecimal(text, positive)
                || !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long number))
            {
                throw new InvalidField("InvalidTimeSequence", path);
            }

            return number;
        }

        internal static long? ReadUtc(object value, string path)
        {
            if (value == null)
            {
                return null;
            }

            string text = value as string;
            if (text == null || text.Length > 19 || !NumericSavePolicy.IsCanonicalDecimal(text, false)
                || !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long ticks) || ticks > DateTime.MaxValue.Ticks)
            {
                throw new InvalidField("InvalidCount", path);
            }

            return ticks;
        }

        internal static bool ReadFlag(object value, string path)
        {
            if (!(value is bool flag))
            {
                throw new InvalidField("InvalidShape", path);
            }

            return flag;
        }

        internal static string ReadOptionalDiagnostic(object value, string path)
        {
            if (value == null)
            {
                return null;
            }

            string diagnostic = value as string;
            if (string.IsNullOrWhiteSpace(diagnostic))
            {
                throw new InvalidField(InvalidProvenance, path);
            }

            return diagnostic;
        }

        internal static BigInteger ReadCount(object value, string path, bool positive = false)
        {
            string text = value as string;
            if (!NumericSavePolicy.IsCanonicalDecimal(text, positive))
            {
                throw new InvalidField("InvalidCount", path);
            }

            if (text.Length > ExactValue.MaximumDigits)
            {
                throw new InvalidField("NumericLimitExceeded", path);
            }

            return BigInteger.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        internal static void CheckUtcPair(ProgressSaveObservation.Measurement status, long? ticks, string diagnostic, string path)
        {
            bool measured = status == ProgressSaveObservation.Measurement.Measured;
            if (measured != ticks.HasValue)
            {
                throw new InvalidField(InvalidProvenance, path + "/utcTicks");
            }

            if (measured == (diagnostic != null))
            {
                throw new InvalidField(InvalidProvenance, path + "/diagnostic");
            }
        }

        internal static ProgressSaveTime.OfflineSpan ReadOfflineSpan(object value, string path, ProgressSaveReadWork work)
        {
            var fields = Object(value, path);
            Fields(fields, path, OfflineSpanFields);
            long ordinal = ReadSequence(fields["intervalOrdinal"], path + "/intervalOrdinal", positive: true);
            ExactValue from = ReadRatio(fields["from"], path + "/from", work.Take(path + "/from"));
            ExactValue to = ReadRatio(fields["to"], path + "/to", work.Take(path + "/to"), positive: true);
            return new ProgressSaveTime.OfflineSpan(ordinal, from, to);
        }
    }
}
