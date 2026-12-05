using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class PrototypePolicyJsonCodec : IPrototypePolicyCodec
    {
        public FeatureValidationResult<object> Parse(string text)
        {
            return StrictJson.Parse(text, PrototypePolicyLimits.MaximumCharacters, PrototypePolicyLimits.MaximumDepth,
                "PrototypePolicyJsonBudgetExceeded", "prototype");
        }

        public FeatureValidationResult<string> Encode(PrototypePolicySnapshot policy)
        {
            if (policy == null || policy.Automations.Count > PrototypePolicyLimits.MaximumAutomations || policy.Input.Count > 32 || policy.Layout.Count > 32)
            {
                return Fail("MissingPrototypePolicy");
            }

            Dictionary<string, object> resource = new Dictionary<string, object> {
                {"id", policy.ResourceId}, {"displayName", policy.ResourceName},
                {"initialAmount", policy.InitialAmount.ToString()}, {"tapAmount", policy.TapAmount.ToString()} };
            List<object> automations = new List<object>();
            foreach (PrototypePolicySnapshot.Automation row in policy.Automations.Values)
            {
                automations.Add(new Dictionary<string, object> { {"id", row.Id}, {"displayName", row.DisplayName}, {"resourceId", row.ResourceId},
                    {"basePrice", row.BasePrice.ToString()}, {"growthRatio", row.GrowthRatio.ToString()}, {"production", row.Production.ToString()},
                    {"periodSeconds", row.PeriodSeconds.ToString()}, {"initialCount", row.InitialCount.ToString(CultureInfo.InvariantCulture)} });
            }

            Dictionary<string, object> input = new Dictionary<string, object> { {"trigger", "PointerUp"}, {"pointerMode", "FirstUntilAllReleased"},
                {"holdMode", "NoRepeat"}, {"cancelOnExit", true}, {"cancelOnLayoutChange", true} };
            foreach (KeyValuePair<string, ExactValue> row in policy.Input)
            {
                if (input.ContainsKey(row.Key))
                {
                    return Fail("UnknownPrototypeField");
                }
                if (row.Value == null)
                {
                    return Fail("InvalidPrototypeNumber");
                }
                input.Add(row.Key, row.Value.ToString());
            }

            Dictionary<string, object> layout = new Dictionary<string, object>();
            foreach (KeyValuePair<string, ExactValue> row in policy.Layout) { if (row.Value == null) { return Fail("InvalidPrototypeNumber"); } layout.Add(row.Key, row.Value.ToString()); }
            return EncodeValue(new Dictionary<string, object> { {"prototypePolicySchema", 1}, {"policyRevision", policy.Revision},
                {"scope", "prototype-definition"}, {"resource", resource}, {"automations", automations.ToArray()}, {"input", input}, {"layout", layout} });
        }

        public FeatureValidationResult<string> EditNumber(string text, string automationId, string field, string value, int revision)
        {
            FeatureValidationResult<object> parsed = Parse(text);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<string>.Failure(parsed.Error);
            }
            Dictionary<string, object> root = parsed.Value as Dictionary<string, object>;
            if (root == null || revision < 1 || !root.ContainsKey("automations"))
            {
                return Fail("InvalidPrototypeEdit");
            }
            if (automationId != null)
            {
                if (Array.IndexOf(new[] { "basePrice", "growthRatio", "production", "periodSeconds" }, field) < 0 || value == null)
                {
                    return Fail("InvalidPrototypeEdit");
                }

                object[] rows = root["automations"] as object[];
                bool found = false;
                if (rows == null)
                {
                    return Fail("InvalidPrototypeEdit");
                }
                foreach (object row in rows)
                {
                    Dictionary<string, object> item = row as Dictionary<string, object>;
                    if (item != null && item.ContainsKey("id") && (item["id"] as string) == automationId)
                    {
                        if (found)
                        {
                            return Fail("DuplicatePrototypeContent");
                        }
                        found = true;
                        item[field] = value;
                    }
                }

                if (!found)
                {
                    return Fail("UnknownPrototypeContent");
                }
            }

            root["policyRevision"] = revision;
            return EncodeValue(root);
        }

        private FeatureValidationResult<string> EncodeValue(object value)
        {
            StringBuilder output = new StringBuilder();
            Write(output, value);
            if (output.Length > PrototypePolicyLimits.MaximumCharacters)
            {
                return Fail("PrototypePolicyJsonBudgetExceeded");
            }
            string text = output.ToString();
            FeatureValidationResult<object> parsed = Parse(text);
            return parsed.IsValid ? FeatureValidationResult<string>.Success(text) : FeatureValidationResult<string>.Failure(parsed.Error);
        }

        private static void Write(StringBuilder output, object value)
        {
            Dictionary<string, object> fields = value as Dictionary<string, object>;
            object[] items = value as object[];
            if (fields != null)
            {
                output.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> row in new SortedDictionary<string, object>(fields, StringComparer.Ordinal))
                {
                    if (!first)
                    {
                        output.Append(',');
                    }
                    first = false;
                    StrictJson.Quote(output, row.Key); output.Append(':'); Write(output, row.Value);
                }
                output.Append('}');
            }
            else if (items != null)
            {
                output.Append('[');
                for (int index = 0; index < items.Length; index++)
                {
                    if (index > 0)
                    {
                        output.Append(',');
                    }
                    Write(output, items[index]);
                }
                output.Append(']');
            }
            else if (value is string) { StrictJson.Quote(output, (string)value); }
            else if (value is bool) { output.Append((bool)value ? "true" : "false"); }
            else if (value is ConfigurationJsonNumber) { output.Append(((ConfigurationJsonNumber)value).Token); }
            else if (value == null) { output.Append("null"); }
            else
            {
                output.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
        }

        private static FeatureValidationResult<string> Fail(string code)
        {
            return FeatureValidationResult<string>.Failure(new FeatureDiagnostic(code, "prototype"));
        }
    }
}
