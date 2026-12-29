using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveGameplayValidationTests
    {
        private const string FirstId = "automation-0001";
        private const string SecondId = "automation-0002";
        private static readonly ExactValue Half = ExactValue.Create(1, 2);
        private static readonly ExactValue Ten = ExactValue.Create(10, 1);

        [Test]
        public void ValidateGameplay_UsesOriginalDefinitionAndMatchesRowsById_PreservingExactCandidate()
        {
            var source = Source();
            var envelope = Candidate(source);
            byte[] bytes = GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(envelope));
            var originalBytes = (byte[])bytes.Clone();
            var work = new ProgressSaveValidationWork();
            var owner = envelope.Header.Owner;
            var reader = new ProgressSaveDocumentReader();
            var read = reader.ReadEnvelope(bytes, owner, owner, work);
            var compatibility = new ProgressSaveCompatibility();
            var compatible = compatibility.Evaluate(read, owner, source, source, true, work);
            int readAndCompatibilityOperations = work.NumericOperations;

            var result = compatibility.ValidateGameplay(compatible);

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value, Is.SameAs(read.Value));
            Assert.That(result.Value.Payload.State.Balance, Is.EqualTo(Half));
            Assert.That(envelope.Payload.Facts.Automations[0].ContentId, Is.EqualTo("automation-0003"));
            Assert.That(result.Value.Payload.State.Automations[0].Groups[0].Progress, Is.EqualTo(Half));
            Assert.That(result.Value.Payload.State.Automations[0].Owned, Is.EqualTo(new BigInteger(3)));
            Assert.That(result.Value.Payload.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(readAndCompatibilityOperations, Is.GreaterThan(0));
            Assert.That(work.NumericOperations, Is.GreaterThan(readAndCompatibilityOperations));
            CollectionAssert.AreEqual(originalBytes, bytes);
            Assert.That(Validate(envelope, source).IsValid, Is.True); // Detached input also works in its original row order.
        }

        [Test]
        public void ValidateGameplay_V1RoundTripKeepsHistoricalFractionalPurchaseSpend()
        {
            var source = Source();
            var template = Candidate(source);
            var original = template.Payload;
            var resource = original.State.ResourceId;
            var definition = source.Definition.Policy.Automations[FirstId];
            var legacySpend = ExactValue.Create(21, 2);
            var acquired = ExactValue.Create(30, 1);
            var balance = ExactValue.Create(39, 2);
            var group = new ProductionGroup(FirstId, resource, source.Provenance.DefinitionIdentity,
                3, definition.PeriodSeconds, definition.Production, ExactValue.Zero);
            var state = new ProgressSaveState(resource, balance, original.State.Automations.Select(row => row.ContentId == FirstId
                ? new AutomationState(FirstId, 3, 1, new[] { group }) : row));
            var facts = new ProgressSaveFacts(resource, 30, acquired, ExactValue.Zero, acquired, legacySpend,
                original.Facts.Automations.Select(row => row.ContentId == FirstId
                    ? new AutomationFacts(FirstId, 1, legacySpend, ExactValue.Zero, 0) : row));
            var envelope = new ProgressSaveEnvelope(template.Header, new ProgressSavePayload(original.Provenance, state, facts,
                original.Time, original.Observation, original.Lifecycle, original.Capture, original.Ledger));
            var bytes = GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(envelope));
            var originalBytes = (byte[])bytes.Clone();
            var owner = envelope.Header.Owner;
            var read = new ProgressSaveDocumentReader().ReadEnvelope(bytes, owner, owner);

            var validated = GameplayModelTestData.Valid(Validate(GameplayModelTestData.Valid(read), source));

            Assert.That(validated.Payload.State.Balance, Is.EqualTo(balance));
            var savedAutomation = validated.Payload.State.Automations.Single(row => row.ContentId == FirstId);
            Assert.That(savedAutomation.Owned, Is.EqualTo(new BigInteger(3)));
            Assert.That(savedAutomation.PurchaseIndex, Is.EqualTo(BigInteger.One));
            var savedFacts = validated.Payload.Facts.Automations.Single(row => row.ContentId == FirstId);
            Assert.That(savedFacts.Purchases, Is.EqualTo(BigInteger.One));
            Assert.That(savedFacts.Spent, Is.EqualTo(legacySpend));
            Assert.That(validated.Payload.Facts.PurchaseSpent, Is.EqualTo(legacySpend));
            CollectionAssert.AreEqual(originalBytes, bytes);
        }

        [TestCase("state-missing", "InconsistentGameState", "state.automations")]
        [TestCase("facts-duplicate", "DuplicateGameplayContent", "facts.automations")]
        [TestCase("quantity", "InconsistentGameState", "state.groups.quantity")]
        [TestCase("period", "UnsupportedPeriodTransition", "group.period")]
        [TestCase("production", "StaleGameplayDefinition", "group.production")]
        [TestCase("definition", "StaleGameplayDefinition", "group.definitionIdentity")]
        [TestCase("progress-at-period", "InvalidProgress", "group.progress")]
        [TestCase("index", "InconsistentGameState", "facts.purchases")]
        [TestCase("owned", "InconsistentGameState", "state.owned")]
        [TestCase("spent-with-zero-purchases", "InconsistentGameState", "facts.spent")]
        [TestCase("spend-total", "InconsistentGameState", "facts.purchaseSpent")]
        [TestCase("tap", "InconsistentGameState", "facts.tapCount")]
        [TestCase("total", "InconsistentGameState", "facts.totalAcquired")]
        [TestCase("balance", "InconsistentGameState", "state.balance")]
        [TestCase("cycles", "InconsistentGameState", "facts.completedUnitCycles")]
        [TestCase("production-total", "InconsistentGameState", "facts.productionAcquired")]
        public void ValidateGameplay_RejectsContradictionsWithoutRecreatingFields(string fault, string code, string field)
        {
            var source = Source();
            var envelope = Candidate(source, fault);
            var state = envelope.Payload.State;
            var facts = envelope.Payload.Facts;

            AssertFailure(Validate(envelope, source), code, field);
            Assert.That(envelope.Payload.State, Is.SameAs(state));
            Assert.That(envelope.Payload.Facts, Is.SameAs(facts));
        }

        [Test]
        public void ValidateGameplay_PropagatesCompatibilityHoldBeforeUsingGameplayBudget()
        {
            var source = Source();
            var envelope = Candidate(source);
            var work = new ProgressSaveValidationWork();
            var gate = new ProgressSaveCompatibility();
            var held = gate.Evaluate(FeatureValidationResult<ProgressSaveEnvelope>.Success(envelope), envelope.Header.Owner, null, source, true, work);

            AssertFailure(gate.ValidateGameplay(held), "CompatibilityReviewRequired", "#/payload/provenance");
            Assert.That(work.NumericOperations, Is.Zero);
        }

        [Test]
        public void ValidateGameplay_LeavesOfflineEffectForLedgerVerificationButStillChecksRunningOnlyRows()
        {
            var source = Source();
            Assert.That(Validate(Candidate(source, offline: true), source).IsValid, Is.True);
            AssertFailure(Validate(Candidate(source, "offline-unrelated-cycles", offline: true), source),
                "InconsistentGameState", "facts.completedUnitCycles");
        }

        [Test]
        public void ValidateGameplay_VisitExhaustionSharesCompatibilityBudgetAndReturnsNoCandidate()
        {
            var source = Source();
            var envelope = Candidate(source);
            var work = new ProgressSaveValidationWork();
            var gate = new ProgressSaveCompatibility();
            var compatible = gate.Evaluate(FeatureValidationResult<ProgressSaveEnvelope>.Success(envelope), envelope.Header.Owner, source, source, true, work);
            Assert.That(compatible.Status, Is.EqualTo(ProgressSaveCompatibility.Decision.ContinueValidation));
            Assert.That(work.Visits, Is.GreaterThan(0));
            work.Visit("#", ProgressSaveValidationWork.MaximumVisits - work.Visits);

            var result = gate.ValidateGameplay(compatible);

            AssertFailure(result, "SaveValidationBudgetExceeded", "#/payload");
            Assert.That(result.Error.Details, Is.EqualTo("maxStructuralAndReferenceVisits"));
            Assert.That(work.NumericOperations, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ValidateGameplay_HonorsCumulativeNumericCeiling(bool exhaust)
        {
            var source = Source();
            var envelope = Candidate(source);
            var baseline = new ProgressSaveValidationWork();
            Assert.That(Validate(envelope, source, baseline).IsValid, Is.True);
            var work = new ProgressSaveValidationWork();
            int remaining = baseline.NumericOperations - (exhaust ? 1 : 0);
            for (var index = 0; index < ProgressSaveValidationWork.MaximumNumericOperations - remaining; index++)
            {
                work.TakeNumericBatch("#").Consume();
            }

            var result = Validate(envelope, source, work);

            Assert.That(work.NumericOperations, Is.EqualTo(ProgressSaveValidationWork.MaximumNumericOperations));
            if (exhaust)
            {
                AssertFailure(result, "SaveValidationBudgetExceeded", "#/payload");
                Assert.That(result.Error.Details, Is.EqualTo("maxNumericPrimitiveOperationsAcrossBatches"));
                return;
            }

            Assert.That(result.Value, Is.SameAs(envelope));
        }

        [Test]
        public void ValidateGameplay_RollsToNextNumericBatchWithinOneValidation()
        {
            var source = Source();
            var envelope = Candidate(source);
            var work = new ProgressSaveValidationWork();
            for (var index = 0; index < NumericBudget.MaximumOperations - 1; index++)
            {
                work.TakeNumericBatch("#").Consume();
            }

            Assert.That(Validate(envelope, source, work).Value, Is.SameAs(envelope));
            Assert.That(work.NumericOperations, Is.GreaterThan(NumericBudget.MaximumOperations));
        }

        internal static ProgressSaveSource Source(int revision = 1, Func<string, string> configurationChange = null,
            Func<string, string> policyChange = null, Func<string, string> registryChange = null,
            Action<List<FeatureSupportInput.Registration>> changeSupport = null)
        {
            var data = new PrototypeSupplyTestData();
            var codec = new ConfigurationJsonCodec();
            string configuration = PrototypeSupplyTestData.ConfigurationText(revision).Replace("\"featureFlags\": [",
                "\"featureFlags\": [{\"id\":\"feature-0030\",\"requested\":true},");
            string policy = PrototypePolicyTestData.FixtureText().Replace(
                "\"production\":\"1\",\"periodSeconds\":\"1\",\"initialCount\":\"0\"",
                "\"production\":\"1/2\",\"periodSeconds\":\"5/3\",\"initialCount\":\"2\"");
            if (configurationChange != null)
            {
                configuration = configurationChange(configuration);
            }

            if (policyChange != null)
            {
                policy = policyChange(policy);
            }
            var support = new List<FeatureSupportInput.Registration>(PrototypeSupplyTestData.RevisionTwoSupport().Registrations)
            {
                new FeatureSupportInput.Registration("feature-0030", "Test.SavePort")
            };
            if (changeSupport != null)
            {
                changeSupport(support);
            }
            var registry = registryChange == null ? data.Registry : GameplayModelTestData.Valid(ProductGameRegistry.Validate(
                codec.Parse(registryChange(PrototypeSupplyTestData.RegistryText())).Value, data.Configuration.Catalog));
            return GameplayModelTestData.Valid(ProgressSaveSource.Prepare(codec.Parse(configuration).Value,
                Encoding.UTF8.GetBytes(policy), "policy.json", data.Codec, data.Configuration.Catalog, data.Configuration.Graph,
                registry, new FeatureSupportInput(2, false, support)));
        }

        internal static ProgressSaveEnvelope Candidate(ProgressSaveSource source, string fault = null, bool offline = false)
        {
            var owner = ProgressSaveKey.Create("game-0003", "slot-0001").Value;
            string file = Path.Combine(PrototypeSupplyTestData.Project, "Tools", "Validation", "Fixtures", "FullProgressSaveV1.json");
            var read = GameplayModelTestData.Valid(new ProgressSaveDocumentReader().ReadEnvelope(File.ReadAllBytes(file), owner, owner));
            var original = read.Payload;
            var policy = source.Definition.Policy;
            string id = source.Provenance.DefinitionIdentity;
            string resource = policy.ResourceId;
            var def = policy.Automations[FirstId];
            int owned = fault == "owned" ? 4 : 3;
            var group = new ProductionGroup(FirstId, resource, fault == "definition" ? new string('0', 64) : id,
                fault == "quantity" ? 1 : owned, fault == "period" ? ExactValue.One : def.PeriodSeconds,
                fault == "production" ? ExactValue.One : def.Production, fault == "progress-at-period" ? def.PeriodSeconds : Half);
            var rows = policy.Automations.Keys.Select(key => key == FirstId
                ? new AutomationState(key, owned, fault == "index" ? 2 : 1, new[] { group })
                : new AutomationState(key, 0, 0, Array.Empty<ProductionGroup>())).ToList();
            if (fault == "state-missing")
            {
                rows.RemoveAt(rows.Count - 1);
            }

            var produced = offline ? ExactValue.Create(1, 4) : Half;
            var records = policy.Automations.Keys.Reverse().Select(key => key == FirstId
                ? new AutomationFacts(key, 1, fault == "spend-total" ? ExactValue.One : Ten, produced, fault == "cycles" ? 2 : 1)
                : new AutomationFacts(key, 0, fault == "spent-with-zero-purchases" && key == SecondId ? ExactValue.One : ExactValue.Zero,
                    ExactValue.Zero, fault == "offline-unrelated-cycles" && key == SecondId ? 1 : 0)).ToList();
            if (fault == "facts-duplicate")
            {
                records[0] = records[1];
            }

            var productionTotal = fault == "production-total" ? ExactValue.One : produced;
            var numbers = new NumericPolicy(new NumericBudget());
            var total = fault == "total" ? Ten : numbers.Add(Ten, productionTotal);
            var state = new ProgressSaveState(resource, fault == "balance" ? ExactValue.Zero : numbers.Subtract(total, Ten), rows);
            var facts = new ProgressSaveFacts(resource, fault == "tap" ? 9 : 10, Ten, productionTotal, total, Ten, records);
            var ledger = original.Ledger;
            if (offline)
            {
                var span = new ProgressSaveTime.OfflineSpan(1, ExactValue.Zero, ExactValue.One);
                var receipt = new ProgressSaveLedger.SettlementReceipt(span, ledger.GenerationId, 0,
                    new[] { new ProgressSaveLedger.ProductionDelta(FirstId, 1, produced) });
                ledger = new ProgressSaveLedger(ledger.LineageId, ledger.GenerationId, ledger.GenerationSequence, ledger.ParentGenerationId,
                    ledger.NextIntervalOrdinal, ledger.Checkpoint, ledger.PriorGenerations, ledger.Intervals, new[] { receipt });
            }

            var header = ProgressSaveEnvelopeHeader.ForWrite(owner, source.Definition.Configuration.Revision.ContentRevision);
            return new ProgressSaveEnvelope(header, new ProgressSavePayload(source.Provenance, state, facts, original.Time,
                original.Observation, original.Lifecycle, original.Capture, ledger));
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> Validate(ProgressSaveEnvelope envelope, ProgressSaveSource source,
            ProgressSaveValidationWork work = null)
        {
            var gate = new ProgressSaveCompatibility();
            return gate.ValidateGameplay(gate.Evaluate(FeatureValidationResult<ProgressSaveEnvelope>.Success(envelope), envelope.Header.Owner,
                source, source, true, work));
        }

        private static void AssertFailure(FeatureValidationResult<ProgressSaveEnvelope> result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }
    }
}
