using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class FailurePreservationTests
    {
        [TestCase("feature")]
        [TestCase("theme")]
        public void Catalog_DuplicateRegistryEntry_IsRejected(string kind)
        {
            string[] duplicate = {kind + "-0001", kind + "-0001"};
            PolicyException error = Assert.Throws<PolicyException>(() => new IdentifierCatalog(new Dictionary<string, string>(), kind == "feature" ? duplicate : new string[0], kind == "theme" ? duplicate : new string[0]));
            Assert.That(error.Code, Is.EqualTo(kind == "feature" ? "DuplicateFeatureRegistryEntry" : "DuplicateThemeRegistryEntry"));
        }

        [TestCase("game", "resource")]
        [TestCase("resource", "unknown-kind")]
        public void Catalog_InvalidCategoryRegistration_IsRejected(string prefix, string contentKind)
        {
            PolicyException error = Assert.Throws<PolicyException>(() => new IdentifierCatalog(new Dictionary<string, string>{{prefix, contentKind}}, new string[0], new string[0]));
            Assert.That(error.Code, Is.EqualTo("InvalidCategoryRegistry"));
        }

        [Test]
        public void PendingTime_OperationBudgetFailure_PreservesOriginalState()
        {
            NumericBudget budget = new NumericBudget();
            NumericPolicy numbers = new NumericPolicy(budget);
            PendingTimeState original = new PendingTimeState(ExactValue.One, new[]{ExactValue.One, ExactValue.One}, 0);
            for (int index = 0; index < NumericBudget.MaximumOperations; index++)
            {
                numbers.Compare(ExactValue.One, ExactValue.One);
            }

            PolicyException error = Assert.Throws<PolicyException>(() => original.Apply(1, 2, true, numbers));
            Assert.That(error.Code, Is.EqualTo("OperationBudgetExceeded"));
            Assert.That(original.Committed.ToString(), Is.EqualTo("1/1"));
            Assert.That(original.Pending.Count, Is.EqualTo(2));
            Assert.That(original.LastSequence, Is.Zero);
        }

        [Test]
        public void ClockCapture_BudgetFailure_PreservesAnchorAndPending()
        {
            NumericBudget budget = new NumericBudget();
            NumericPolicy numbers = new NumericPolicy(budget);
            TimePolicy time = new TimePolicy(numbers);
            ClockCaptureState original = new ClockCaptureState(new TimePolicy.ClockSample("clock", 1, 3), ExactValue.One);
            for (int index = 0; index < NumericBudget.MaximumOperations; index++)
            {
                numbers.Compare(ExactValue.One, ExactValue.One);
            }

            Assert.Throws<PolicyException>(() => original.Observe(new TimePolicy.ClockSample("clock", 2, 3), time, numbers));
            Assert.That(original.Anchor.Counter, Is.EqualTo(1));
            Assert.That(original.Pending.ToString(), Is.EqualTo("1/1"));
        }

        [Test]
        public void PendingTime_RepeatedReceipt_DoesNotApplyElapsedTwice()
        {
            NumericPolicy numbers = new NumericPolicy(new NumericBudget());
            PendingTimeState original = new PendingTimeState(ExactValue.Zero, new[]{ExactValue.One}, 0);
            PendingTimeState.ApplyResult first = original.Apply(1, 1, true, numbers);
            PendingTimeState.ApplyResult repeated = first.Candidate.Apply(1, 0, true, numbers);
            Assert.That(repeated.Status, Is.EqualTo("AlreadyApplied"));
            Assert.That(repeated.Candidate, Is.SameAs(first.Candidate));
            Assert.That(repeated.Candidate.Committed.ToString(), Is.EqualTo("1/1"));
        }

        [Test]
        public void Catalog_SourceCollectionChanges_DoNotChangeRegisteredIdentity()
        {
            Dictionary<string, string> categories = new Dictionary<string, string>{{"resource", "resource"}};
            IdentifierPolicy policy = new IdentifierPolicy(new IdentifierCatalog(categories, new string[0], new string[0]));
            categories.Clear();
            Assert.DoesNotThrow(() => policy.Validate("resource-0001", "content"));
        }
    }
}
