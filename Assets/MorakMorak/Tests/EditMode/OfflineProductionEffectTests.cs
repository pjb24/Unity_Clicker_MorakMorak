using System;
using System.Linq;
using System.Numerics;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineProductionEffectTests
    {
        private const string First = "automation-0001";
        private const string Boost = "feature-0017";

        [TestCase("19/10", "2", 1, "9/10", "Active", "1/10")]
        [TestCase("2", "3", 2, "0", "Expired", "0")]
        [TestCase("21/10", "3", 2, "1/10", "Expired", "0")]
        public void CompletionAtExpiryUsesTheNewRate(string elapsed, string payout, int count, string progress, string status, string remaining)
        {
            var test = new EffectFixture();
            var verified = test.Verify(Effect("a", "9", "12", "2"));
            var result = Valid(test.Calculate(elapsed, "1", verified));
            var item = result.Items.Single();
            Assert.That(item.CompletedCycles, Is.EqualTo(new BigInteger(count)));
            Assert.That(item.Progress, Is.EqualTo(N(progress)));
            Assert.That(item.Delta.Produced, Is.EqualTo(N(payout)));
            Assert.That(result.Timers.Single().Status, Is.EqualTo(status));
            Assert.That(result.Timers.Single().Remaining, Is.EqualTo(N(remaining)));
            Assert.That(test.Before.State.Automations[0].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void ANewEffectAtTheSameBoundarySuppliesTheCompletionPayout()
        {
            var test = new EffectFixture();
            var verified = test.Verify(Effect("a", "9", "11", "2"), Effect("b", "11", "12", "3"));
            var result = Valid(test.Calculate("2", "1/2", verified));
            Assert.That(result.Items.Single().CompletedCycles, Is.EqualTo(new BigInteger(2)));
            Assert.That(result.Acquired, Is.EqualTo(N("2")));
            Assert.That(result.Timers.Select(timer => timer.Status), Is.EqualTo(new[] { "Expired", "Expired" }));
        }

        [Test]
        public void FutureStartAndZeroPayoutUseOnlyApprovedSimulation()
        {
            var test = new EffectFixture();
            var verified = test.Verify(Effect("future", "11", "12", "3"));
            var excluded = Valid(test.Calculate("0", "1", verified));
            Assert.That(excluded.Simulation, Is.EqualTo(N("10")));
            Assert.That(excluded.Timers.Single().Status, Is.EqualTo("NotStarted"));
            Assert.That(excluded.Timers.Single().Remaining, Is.EqualTo(ExactValue.One));
            Assert.That(excluded.Items, Is.Empty);

            var starts = Valid(test.Calculate("1", "1", verified));
            Assert.That(starts.Acquired, Is.EqualTo(N("3")));
            Assert.That(starts.Timers.Single().Status, Is.EqualTo("Active"));
            var zero = Valid(test.Calculate("2", "0", verified));
            Assert.That(zero.Simulation, Is.EqualTo(N("12")));
            Assert.That(zero.Items.Single().Delta.CompletedUnitCycles, Is.EqualTo(new BigInteger(2)));
            Assert.That(zero.Acquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(zero.Timers.Single().Status, Is.EqualTo("Expired"));
        }

        [TestCase("unknown", "UnsupportedOfflineEffect")]
        [TestCase("unsupported-original", "UnsupportedOfflineEffect")]
        [TestCase("unsupported-current", "UnsupportedOfflineEffect")]
        [TestCase("version", "OfflineEffectEvidenceMismatch")]
        [TestCase("definition", "OfflineEffectEvidenceMismatch")]
        [TestCase("overlap", "UnsupportedOfflineEffectOverlap")]
        public void UnverifiedEffectsHoldTheWholeProjection(string fault, string code)
        {
            var test = new EffectFixture();
            var record = Effect("a", "9", "12", "2", fault == "unknown" ? "feature-0099" : Boost,
                fault == "definition" ? "other-definition" : Identity);
            var records = fault == "overlap" ? new[] { record, Effect("b", "11", "13", "4") } : new[] { record };
            var confirmed = records.Select(row => Copy(row, fault == "version" ? "other-version" : row.SourceVersion)).ToArray();
            var evidence = VerifiedOfflineEffects.Verify(test.Before.State.Stamp, N("10"), records, confirmed,
                test.Availability(fault != "unsupported-original"), test.Availability(fault != "unsupported-current"),
                test.Data.Catalog, new NumericBudget());
            Assert.That(evidence.Error.Code, Is.EqualTo(code));
            var result = test.Calculate("2", "1", evidence);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Value, Is.Null);
            Assert.That(test.Before.State.Automations[0].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
            Assert.That(test.Before.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void AVerifiedTimelineCannotMoveToAnotherSimulationCursor()
        {
            var test = new EffectFixture();
            var verified = test.Verify(Effect("a", "9", "12", "2"));
            var result = test.Model.CalculateAtSimulation(test.Before, new[] { First }, N("2"), ExactValue.One,
                N("11"), verified, new NumericBudget());
            Assert.That(result.Error.Code, Is.EqualTo("OfflineEffectEvidenceMismatch"));
        }

        [Test]
        public void OverflowAfterTimerProjectionHoldsTheWholeResult()
        {
            var test = new EffectFixture();
            var verified = test.Verify(Effect("a", "9", "13", "8" + new string('9', ExactValue.MaximumDigits - 1)));
            var failed = test.Calculate("2", "1", verified);
            Assert.That(failed.Error.Code, Is.EqualTo("NumericLimitExceeded"));
            Assert.That(failed.Value, Is.Null);
            var retried = Valid(test.Calculate("1", "1", verified));
            Assert.That(retried.Timers.Single().Remaining, Is.EqualTo(N("2")));
            Assert.That(retried.Items.Single().CompletedCycles, Is.EqualTo(BigInteger.One));
        }

        [Test]
        public void V1HeadUsesApprovedTimeAndKeepsInputBehindUnpublishedProduction()
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("0", "1", elapsed: 86405);
            var before = test.Game.Session.Current;
            var result = Valid(test.Calculate(N("86400")));
            Assert.That(result.Production.Acquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.Production.Simulation, Is.EqualTo(N("86406")));
            Assert.That(result.Production.Timers, Is.Empty);
            Assert.That(test.Allocation.Excluded, Is.EqualTo(N("5")));
            Assert.That(test.Game.Session.Tap(before.Gameplay.State.Stamp, 0).Error.Code, Is.EqualTo("OfflineSettlementRequired"));
            test.AssertUnchanged(before);
        }

        [Test]
        public void UnknownPersistedEffectBlockIsHeldWithOriginalBytes()
        {
            var source = OfflineIntervalEligibilityTests.Source();
            var test = new OfflineIntervalEligibilityTests.Scenario(source);
            var codec = new ProgressSaveDocumentWriter();
            var bytes = Valid(codec.Encode(ProgressSaveRestoreValidationTests.Running(source)));
            var original = Encoding.UTF8.GetString(bytes);
            var withEffects = original.Replace("\"payload\":{", "\"payload\":{\"effects\":[{\"id\":\"unknown\"}],");
            Assert.That(withEffects, Is.Not.EqualTo(original));
            bytes = Encoding.UTF8.GetBytes(withEffects);
            test.Port.Put(StorageFileId.Current, bytes);
            var session = test.Session.Current;
            var restore = new SessionProgressRestore(test.Admission, test.Port, codec);
            var preparation = Valid(restore.Begin(test.Binding, test.Binding.Owner, "effect restore test"));
            test.Port.UseOperation(preparation.Operation);
            var result = restore.Read(preparation);
            Assert.That(result.Error.Code, Is.EqualTo("UnknownField"));
            Assert.That(result.Error.Field, Is.EqualTo("#/payload/effects"));
            Assert.That(test.Session.Current, Is.SameAs(session));
            CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        private static OfflineProductionEffect Effect(string id, string start, string expires, string multiplier,
            string feature = Boost, string definition = Identity) =>
            new OfflineProductionEffect(id, feature, "verified-source", definition, First, N(start), N(expires), N(multiplier));

        private static OfflineProductionEffect Copy(OfflineProductionEffect row, string version) =>
            new OfflineProductionEffect(row.Id, row.FeatureId, version, row.DefinitionIdentity, row.AutomationId, row.Start, row.Expires, row.Multiplier);

        private sealed class EffectFixture
        {
            internal readonly GameplayModelTestData Data = new GameplayModelTestData(firstOwned: 1);
            internal GameplaySnapshot Before => Data.Initial;
            internal OfflineProductionModel Model => new OfflineProductionModel(Data.States);

            internal FeatureAvailabilitySnapshot Availability(bool supported) => new FeatureAvailabilitySnapshot(Before.State.Stamp.Evaluation, true,
                new System.Collections.Generic.Dictionary<string, FeatureAvailabilityState>
                {
                    [Boost] = new FeatureAvailabilityState(new FeatureSelection(Boost, true, true, supported), Array.Empty<FeatureBlockReason>())
                }, 0);

            internal FeatureValidationResult<VerifiedOfflineEffects> Verify(params OfflineProductionEffect[] records) =>
                VerifiedOfflineEffects.Verify(Before.State.Stamp, N("10"), records, records.Select(row => Copy(row, row.SourceVersion)).ToArray(),
                    Availability(true), Availability(true), Data.Catalog, new NumericBudget());

            internal FeatureValidationResult<OfflineProductionProjection> Calculate(string duration, string rate,
                FeatureValidationResult<VerifiedOfflineEffects> effects) =>
                Model.CalculateAtSimulation(Before, new[] { First }, N(duration), N(rate), N("10"), effects, new NumericBudget());
        }
    }
}
