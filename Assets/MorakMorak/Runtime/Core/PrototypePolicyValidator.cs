using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class PrototypePolicyValidator
    {
        private readonly IdentifierPolicy _identifiers;

        public PrototypePolicyValidator(FeatureCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _identifiers = catalog.IdentifierRules;
        }

        public FeatureValidationResult<PrototypePolicySnapshot> Validate(object value)
        {
            string path = "prototype";
            string target = null;
            NumericPolicy numbers = new NumericPolicy(new NumericBudget());
            try
            {
                DefinitionValueBudget.CheckBudget(value, path, PrototypePolicyLimits.MaximumCharacters,
                    PrototypePolicyLimits.MaximumDepth, PrototypePolicyLimits.MaximumNodes, "PrototypePolicyBudgetExceeded", "InvalidPrototypeUnicode");
                Dictionary<string, object> root = Fields(value, path, "prototypePolicySchema", "policyRevision", "scope", "resource", "automations", "input", "layout");
                if (FeatureInputReader.Version(root["prototypePolicySchema"], path + ".prototypePolicySchema") != 1)
                {
                    FeatureInputReader.Fail("UnsupportedPrototypePolicySchema", path + ".prototypePolicySchema");
                }

                int revision = FeatureInputReader.Version(root["policyRevision"], path + ".policyRevision");
                RequireToken(root["scope"], "prototype-definition", path + ".scope", "UnsupportedPrototypePolicyScope");
                path = "prototype.resource";
                Dictionary<string, object> resource = Fields(root["resource"], path, "id", "displayName", "initialAmount", "tapAmount");
                string resourceId = ContentId(resource["id"], "resource", path + ".id");
                string resourceName = Name(resource["displayName"], path + ".displayName");
                target = resourceId;
                ExactValue initial = Amount(resource["initialAmount"], path + ".initialAmount", numbers, false);
                ExactValue tap = Amount(resource["tapAmount"], path + ".tapAmount", numbers, true);
                if (!initial.Numerator.IsZero)
                {
                    FeatureInputReader.Fail("InvalidPrototypeInitialState", path + ".initialAmount", resourceId);
                }

                if (numbers.Compare(tap, ExactValue.One) != 0)
                {
                    FeatureInputReader.Fail("InvalidPrototypeInitialState", path + ".tapAmount", resourceId);
                }

                path = "prototype.automations";
                object[] values = FeatureInputReader.ArrayValue(root["automations"], path);
                if (values.Length < 1 || values.Length > PrototypePolicyLimits.MaximumAutomations)
                {
                    FeatureInputReader.Fail("PrototypeAutomationBudgetExceeded", path);
                }

                List<PrototypePolicySnapshot.Automation> automations = new List<PrototypePolicySnapshot.Automation>();
                HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal) { resourceId };
                for (int index = 0; index < values.Length; index++)
                {
                    path = "prototype.automations[" + index.ToString(CultureInfo.InvariantCulture) + "]";
                    Dictionary<string, object> row = Fields(values[index], path, "id", "displayName", "resourceId", "basePrice", "growthRatio", "production", "periodSeconds", "initialCount");
                    target = ContentId(row["id"], "automation", path + ".id");
                    if (!ids.Add(target))
                    {
                        FeatureInputReader.Fail("DuplicatePrototypeContent", path + ".id", target);
                    }

                    string name = Name(row["displayName"], path + ".displayName");
                    string reference = ContentId(row["resourceId"], "resource", path + ".resourceId");
                    if (reference != resourceId)
                    {
                        FeatureInputReader.Fail("UnknownPrototypeResource", path + ".resourceId", target, reference);
                    }

                    ExactValue price = Amount(row["basePrice"], path + ".basePrice", numbers, true);
                    ExactValue ratio = Amount(row["growthRatio"], path + ".growthRatio", numbers, true);
                    if (numbers.Compare(ratio, ExactValue.One) <= 0)
                    {
                        FeatureInputReader.Fail("InvalidPricePolicy", path + ".growthRatio", target);
                    }

                    ExactValue production = Amount(row["production"], path + ".production", numbers, true);
                    ExactValue period = Amount(row["periodSeconds"], path + ".periodSeconds", numbers, true);
                    ExactValue count = Amount(row["initialCount"], path + ".initialCount", numbers, false);
                    path += ".initialCount";
                    BigInteger initialCount = numbers.RequireCount(count);
                    automations.Add(new PrototypePolicySnapshot.Automation(target, name, reference, price, ratio, production, period, initialCount));
                }

                target = null;
                path = "prototype.input";
                Dictionary<string, object> input = Fields(root["input"], path, "trigger", "pointerMode", "holdMode", "cancelOnExit", "cancelOnLayoutChange", "maximumMovement", "successSeconds", "amountLabelSeconds");
                RequireToken(input["trigger"], "PointerUp", path + ".trigger");
                RequireToken(input["pointerMode"], "FirstUntilAllReleased", path + ".pointerMode");
                RequireToken(input["holdMode"], "NoRepeat", path + ".holdMode");
                foreach (string flag in new[] { "cancelOnExit", "cancelOnLayoutChange" })
                {
                    if (!(input[flag] is bool) || !(bool)input[flag])
                    {
                        FeatureInputReader.Fail("UnsupportedPrototypeInputPolicy", path + "." + flag);
                    }
                }

                Dictionary<string, ExactValue> inputValues = new Dictionary<string, ExactValue>(StringComparer.Ordinal);
                foreach (string field in new[] { "maximumMovement", "successSeconds", "amountLabelSeconds" })
                {
                    ExactValue number = Amount(input[field], path + "." + field, numbers, true);
                    int maximum = field == "maximumMovement" ? PrototypePolicyLimits.MaximumUiUnits : PrototypePolicyLimits.MaximumFeedbackSeconds;
                    if (numbers.Compare(number, ExactValue.Create(maximum, 1)) > 0)
                    {
                        FeatureInputReader.Fail("PrototypePolicyRangeExceeded", path + "." + field);
                    }

                    inputValues.Add(field, number);
                }

                path = "prototype.layout";
                string[] dimensions = { "minimumWidth", "minimumHeight", "topMinimum", "centerMinimum", "bottomMinimum", "rowMinimum", "touchMinimum" };
                Dictionary<string, object> layout = Fields(root["layout"], path, "minimumWidth", "minimumHeight", "topMinimum", "centerMinimum", "bottomMinimum", "rowMinimum", "touchMinimum", "topWeight", "centerWeight", "bottomWeight");
                Dictionary<string, ExactValue> layoutValues = new Dictionary<string, ExactValue>(StringComparer.Ordinal);
                foreach (string field in dimensions)
                {
                    ExactValue number = Amount(layout[field], path + "." + field, numbers, true);
                    path = "prototype.layout." + field;
                    numbers.RequireCount(number);
                    if (numbers.Compare(number, ExactValue.Create(PrototypePolicyLimits.MaximumUiUnits, 1)) > 0)
                    {
                        FeatureInputReader.Fail("PrototypePolicyRangeExceeded", path);
                    }

                    layoutValues.Add(field, number);
                    path = "prototype.layout";
                }

                ExactValue sum = ExactValue.Zero;
                foreach (string field in new[] { "topWeight", "centerWeight", "bottomWeight" })
                {
                    ExactValue weight = Amount(layout[field], path + "." + field, numbers, true);
                    if (numbers.Compare(weight, ExactValue.One) > 0)
                    {
                        FeatureInputReader.Fail("InvalidLayoutWeight", path + "." + field);
                    }

                    layoutValues.Add(field, weight);
                    sum = numbers.Add(sum, weight);
                }

                ExactValue minimumHeight = numbers.Add(numbers.Add(layoutValues["topMinimum"], layoutValues["centerMinimum"]), layoutValues["bottomMinimum"]);
                if (numbers.Compare(sum, ExactValue.One) != 0 || numbers.Compare(minimumHeight, layoutValues["minimumHeight"]) != 0)
                {
                    FeatureInputReader.Fail("InconsistentPrototypeLayout", path);
                }

                foreach (string field in new[] { "minimumWidth", "centerMinimum", "bottomMinimum", "rowMinimum" })
                {
                    if (numbers.Compare(layoutValues[field], layoutValues["touchMinimum"]) < 0)
                    {
                        FeatureInputReader.Fail("InconsistentPrototypeLayout", path + "." + field);
                    }
                }

                return FeatureValidationResult<PrototypePolicySnapshot>.Success(new PrototypePolicySnapshot(revision, resourceId, resourceName, initial, tap, automations, inputValues, layoutValues));
            }
            catch (FeatureInputReader.InputError error)
            {
                FeatureDiagnostic diagnostic = error.Diagnostic;
                return FeatureValidationResult<PrototypePolicySnapshot>.Failure(new FeatureDiagnostic(diagnostic.Code, diagnostic.Field, diagnostic.TargetId ?? target, diagnostic.CauseId));
            }
            catch (PolicyException error)
            {
                return FeatureValidationResult<PrototypePolicySnapshot>.Failure(new FeatureDiagnostic(error.Code, path, target));
            }
        }

        private static Dictionary<string, object> Fields(object value, string field, params string[] fields)
        {
            return FeatureInputReader.Object(value, field, false, fields);
        }

        private string ContentId(object value, string expectedKind, string field)
        {
            string id = FeatureInputReader.Identifier(value, "content", field, _identifiers);
            if (_identifiers.ContentKind(id) != expectedKind)
            {
                FeatureInputReader.Fail("PrototypeContentKindMismatch", field, id);
            }

            return id;
        }

        private static string Name(object value, string field)
        {
            string text = FeatureInputReader.Text(value, field);
            if (text.Length > 128 || text.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0)
            {
                FeatureInputReader.Fail("InvalidPrototypeName", field);
            }

            return text;
        }

        private static void RequireToken(object value, string token, string field, string code = "UnsupportedPrototypeInputPolicy")
        {
            if (!(value is string) || (string)value != token)
            {
                FeatureInputReader.Fail(code, field);
            }
        }

        private static ExactValue Amount(object value, string field, NumericPolicy numbers, bool positive)
        {
            string text = value as string;
            if (text == null)
            {
                FeatureInputReader.Fail("InvalidPrototypeNumber", field);
            }

            try
            {
                ExactValue number = numbers.Parse(text);
                if (positive && number.Numerator.IsZero)
                {
                    FeatureInputReader.Fail("NonPositivePrototypeNumber", field);
                }

                return number;
            }
            catch (PolicyException error)
            {
                FeatureInputReader.Fail(error.Code, field);
                throw;
            }
        }
    }
}
