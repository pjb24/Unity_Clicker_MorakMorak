using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypePolicyValidatorTests
    {
        [Test]
        public void ActualDefinition_ProjectsExactPricesProductionAndInputWithoutGrantingSupport()
        {
            var parsed = new MorakMorak.Infrastructure.PrototypePolicyJsonCodec().Parse(PrototypePolicyTestData.SourceText());
            Assert.That(parsed.IsValid, Is.True);
            var input = (Dictionary<string, object>)parsed.Value;
            PrototypePolicySnapshot policy = PrototypePolicyTestData.Valid(input);
            Dictionary<string, object> row = PrototypePolicyTestData.Automation(input);
            PrototypePolicySnapshot.Automation definition = policy.Automations[(string)row["id"]];
            Assert.That(PrototypePolicyMath.Price(definition, 0, new NumericBudget()), Is.EqualTo(PrototypePolicyTestData.Number((string)row["basePrice"])));
            PrototypeProductionProjection result = PrototypePolicyMath.Production(definition, ExactValue.Zero,
                PrototypePolicyTestData.Number((string)row["periodSeconds"]), 1, new NumericBudget());
            Assert.That(result.Completed, Is.EqualTo(System.Numerics.BigInteger.One));
            Assert.That(result.Production, Is.EqualTo(PrototypePolicyTestData.Number((string)row["production"])));
            Assert.That(policy.Layout["topWeight"], Is.EqualTo(PrototypePolicyTestData.Number((string)PrototypePolicyTestData.Object(input, "layout")["topWeight"])));
            Assert.That(policy.Input["successSeconds"], Is.EqualTo(PrototypePolicyTestData.Number((string)PrototypePolicyTestData.Object(input, "input")["successSeconds"])));
            Assert.That(ImplementedFeatureRegistry.CreateProductSupport().Registrations.Count, Is.EqualTo(0));
        }

        [TestCase("prototypePolicySchema")]
        [TestCase("policyRevision")]
        [TestCase("scope")]
        [TestCase("resource")]
        [TestCase("automations")]
        [TestCase("input")]
        [TestCase("layout")]
        public void MissingRootField_RejectsWithoutPartialCandidate(string field)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            input.Remove(field);
            PrototypePolicyTestData.Error(input, "MissingField", "prototype." + field);
            Assert.That(input.ContainsKey(field), Is.False);
        }

        [TestCase("root", "prototype.extra")]
        [TestCase("resource", "prototype.resource.extra")]
        [TestCase("automation", "prototype.automations[0].extra")]
        [TestCase("input", "prototype.input.extra")]
        [TestCase("layout", "prototype.layout.extra")]
        public void UnknownFields_RejectInsteadOfSilentlyDiscarding(string location, string path)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            Dictionary<string, object> map = location == "root" ? input : location == "automation" ? PrototypePolicyTestData.Automation(input) : PrototypePolicyTestData.Object(input, location);
            map["extra"] = "unchanged";
            PrototypePolicyTestData.Error(input, "UnknownConfigurationField", path);
            Assert.That(map["extra"], Is.EqualTo("unchanged"));
        }

        [TestCase("basePrice", "0", "NonPositivePrototypeNumber")]
        [TestCase("basePrice", "-1", "InvalidSign")]
        [TestCase("basePrice", "1/0", "ZeroDenominator")]
        [TestCase("basePrice", "NaN", "InvalidSyntax")]
        [TestCase("growthRatio", "1", "InvalidPricePolicy")]
        [TestCase("growthRatio", "1/2", "InvalidPricePolicy")]
        [TestCase("production", "0", "NonPositivePrototypeNumber")]
        [TestCase("periodSeconds", "0", "NonPositivePrototypeNumber")]
        [TestCase("periodSeconds", "-1", "InvalidSign")]
        [TestCase("initialCount", "1/2", "InvalidCount")]
        [TestCase("initialCount", "-1", "InvalidSign")]
        [TestCase("basePrice", "1e4096", "NumericLimitExceeded")]
        public void InvalidAutomationNumber_ReportsFieldAndPreservesSource(string field, string value, string code)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            Dictionary<string, object> row = PrototypePolicyTestData.Automation(input);
            row[field] = value;
            PrototypePolicyTestData.Error(input, code, "prototype.automations[0]." + field);
            Assert.That(row[field], Is.EqualTo(value));
        }

        [TestCase(10)]
        [TestCase(true)]
        [TestCase(null)]
        public void AmountMustBeExactText_NotJsonNumericOrBoolean(object value)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["basePrice"] = value;
            PrototypePolicyTestData.Error(input, "InvalidPrototypeNumber", "prototype.automations[0].basePrice");
        }

        [TestCase(2, "UnsupportedPrototypePolicySchema")]
        [TestCase(0, "InvalidVersion")]
        [TestCase("1", "InvalidVersion")]
        [TestCase(true, "InvalidVersion")]
        public void SchemaIsExplicit_UnsupportedInputIsNotMigrated(object version, string code)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            input["prototypePolicySchema"] = version;
            PrototypePolicyTestData.Error(input, code, "prototype.prototypePolicySchema");
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(2147483648L)]
        [TestCase("1")]
        public void InvalidRevision_IsNotCoerced(object revision)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            input["policyRevision"] = revision;
            PrototypePolicyTestData.Error(input, "InvalidVersion", "prototype.policyRevision");
        }

        [TestCase("product")]
        [TestCase("editor-demo")]
        [TestCase(null)]
        [TestCase(true)]
        public void ScopeCannotPromotePrototypeValuesToProductSupport(object scope)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            input["scope"] = scope;
            PrototypePolicyTestData.Error(input, "UnsupportedPrototypePolicyScope", "prototype.scope");
        }

        [TestCase("automation-0000", "InvalidIdentifier")]
        [TestCase("automation-10000", "InvalidIdentifier")]
        [TestCase("item-0001", "PrototypeContentKindMismatch")]
        [TestCase("automation-0002", "DuplicatePrototypeContent")]
        public void InvalidOrDuplicateContentIdentity_IsRejected(string id, string code)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["id"] = id;
            PrototypePolicyTestData.Error(input, code, id == "automation-0002" ? "prototype.automations[1].id" : "prototype.automations[0].id");
        }

        [TestCase("resource-0002", "UnknownPrototypeResource")]
        [TestCase("automation-0002", "PrototypeContentKindMismatch")]
        public void ResourceReference_MustExistAndHaveResourceKind(string reference, string code)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["resourceId"] = reference;
            PrototypePolicyTestData.Error(input, code, "prototype.automations[0].resourceId");
        }

        [TestCase("trigger", "PointerDown")]
        [TestCase("trigger", true)]
        [TestCase("pointerMode", "AllPointers")]
        [TestCase("holdMode", "Repeat")]
        [TestCase("cancelOnExit", false)]
        [TestCase("cancelOnLayoutChange", "true")]
        public void UnsupportedInputBehavior_IsNotSilentlyAccepted(string field, object value)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Object(input, "input")[field] = value;
            PrototypePolicyTestData.Error(input, "UnsupportedPrototypeInputPolicy", "prototype.input." + field);
        }

        [TestCase("minimumWidth", "47", "InconsistentPrototypeLayout")]
        [TestCase("minimumHeight", "385", "InconsistentPrototypeLayout")]
        [TestCase("rowMinimum", "47", "InconsistentPrototypeLayout")]
        [TestCase("topWeight", "1/5", "InconsistentPrototypeLayout")]
        [TestCase("topWeight", "2", "InvalidLayoutWeight")]
        [TestCase("minimumWidth", "1/2", "InvalidCount")]
        [TestCase("minimumWidth", "16385", "PrototypePolicyRangeExceeded")]
        public void LayoutCrossConstraints_RejectContradictoryDefinitions(string field, string value, string code)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Object(input, "layout")[field] = value;
            string path = code == "InconsistentPrototypeLayout" && (field == "minimumHeight" || field == "topWeight") ? "prototype.layout" : "prototype.layout." + field;
            PrototypePolicyTestData.Error(input, code, path);
        }

        [TestCase("maximumMovement", "0", "NonPositivePrototypeNumber")]
        [TestCase("maximumMovement", "16385", "PrototypePolicyRangeExceeded")]
        [TestCase("successSeconds", "5001/1000", "PrototypePolicyRangeExceeded")]
        public void InputNumericRanges_AreValidated(string field, string value, string code)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Object(input, "input")[field] = value;
            PrototypePolicyTestData.Error(input, code, "prototype.input." + field);
        }

        [TestCase("initialAmount", "1")]
        [TestCase("tapAmount", "2")]
        public void InitialResourceAndTap_KeepExistingPrototypeRequirements(string field, string value)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Object(input, "resource")[field] = value;
            PrototypePolicyTestData.Error(input, "InvalidPrototypeInitialState", "prototype.resource." + field);
        }

        [Test]
        public void ValidAlternateAndFractionalValues_AffectCalculationsAndDetachFromMutableInput()
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            Dictionary<string, object> row = PrototypePolicyTestData.Automation(input);
            row["basePrice"] = "25";
            row["growthRatio"] = "1.5";
            row["periodSeconds"] = "1/3";
            row["production"] = "1/7";
            PrototypePolicySnapshot value = PrototypePolicyTestData.Valid(input);
            row["basePrice"] = "999";
            ((object[])input["automations"])[0] = null;
            PrototypePolicyTestData.Object(input, "input")["maximumMovement"] = "1";
            Assert.That(PrototypePolicyMath.Price(value.Automations["automation-0001"], 2, new NumericBudget()).ToString(), Is.EqualTo("225/4"));
            Assert.That(PrototypePolicyMath.Production(value.Automations["automation-0001"], ExactValue.Zero, ExactValue.One, 2, new NumericBudget()).Production.ToString(), Is.EqualTo("6/7"));
            Assert.That(value.Input["maximumMovement"].ToString(), Is.EqualTo("12/1"));
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, ExactValue>)value.Layout).Add("new", ExactValue.One));
        }

        [TestCase(64, true)]
        [TestCase(65, false)]
        [TestCase(0, false)]
        public void AutomationDefinitionCount_HasExplicitBudget(int count, bool valid)
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            Dictionary<string, object> template = PrototypePolicyTestData.Automation(input);
            object[] rows = new object[count];
            for (int index = 0; index < count; index++)
            {
                Dictionary<string, object> row = new Dictionary<string, object>(template);
                row["id"] = "automation-" + (index + 1).ToString("D4", CultureInfo.InvariantCulture);
                rows[index] = row;
            }

            input["automations"] = rows;
            FeatureValidationResult<PrototypePolicySnapshot> result = PrototypePolicyTestData.Validator().Validate(input);
            Assert.That(result.IsValid, Is.EqualTo(valid));
            if (!valid)
            {
                Assert.That(result.Error.Code, Is.EqualTo("PrototypeAutomationBudgetExceeded"));
            }
        }

        [Test]
        public void CyclicOrOversizedDetachedGraphs_AreBoundedBeforeSchemaInspection()
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            input["cycle"] = input;
            FeatureValidationResult<PrototypePolicySnapshot> cyclic = PrototypePolicyTestData.Validator().Validate(input);
            Assert.That(cyclic.Value, Is.Null);
            Assert.That(cyclic.Error.Code, Is.EqualTo("PrototypePolicyBudgetExceeded"));
            Assert.That(input["cycle"], Is.SameAs(input));
            input.Remove("cycle");
            input["nodes"] = new object[PrototypePolicyLimits.MaximumNodes + 1];
            Assert.That(PrototypePolicyTestData.Validator().Validate(input).Error.Code, Is.EqualTo("PrototypePolicyBudgetExceeded"));
        }

        [Test]
        public void InvalidUnicodeAndOversizedNames_AreDiagnosedWithoutModifyingSource()
        {
            Dictionary<string, object> input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["displayName"] = "\ud800";
            Assert.That(PrototypePolicyTestData.Validator().Validate(input).Error.Code, Is.EqualTo("InvalidPrototypeUnicode"));
            PrototypePolicyTestData.Automation(input)["displayName"] = new string('x', 129);
            PrototypePolicyTestData.Error(input, "InvalidPrototypeName", "prototype.automations[0].displayName");
        }
    }
}
