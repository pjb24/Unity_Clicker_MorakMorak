using System;
using System.Numerics;
using System.Threading;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class GameSessionTests
    {
        [Test]
        public void InitialAndTap_PublishOneCoherentRootWithoutChangingPriorSnapshot()
        {
            var data = new GameSessionTestData();
            var before = data.Session.Current;
            int publications = 0;
            data.Session.Published += current =>
            {
                publications++;
                Assert.That(current, Is.SameAs(data.Session.Current));
                Assert.That(current.Gameplay.State.Stamp.Matches(current.Gameplay.Facts.Stamp), Is.True);
                Assert.That(current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            };
            var result = data.Tap(0);
            GameSessionTestData.Success(result);
            Assert.That(result.NotificationErrors.Count, Is.EqualTo(0));
            Assert.That(result.InputPublished, Is.True);
            Assert.That(publications, Is.EqualTo(1));
            Assert.That(result.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(1));
            Assert.That(before.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(before.Gameplay.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
            Assert.That(data.Source.Reads, Is.EqualTo(1));
        }

        [Test]
        public void NineTenTapsAndPurchase_CommitExactStateFactsAndTimeTogether()
        {
            var data = new GameSessionTestData();
            data.Taps(9);
            var before = data.Session.Current;
            GameSessionTestData.Error(data.Buy(9), "InsufficientResource");
            Assert.That(data.Session.Current, Is.SameAs(before));
            GameSessionTestData.Success(data.Tap(10));
            GameSessionTestData.Success(data.Buy(11));
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(data.Session.Current.Gameplay.State.Automations[0].Owned, Is.EqualTo(BigInteger.One));
            Assert.That(data.Session.Current.Gameplay.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(data.Session.Current.Gameplay.Facts.PurchaseSpent.ToString(), Is.EqualTo("10/1"));
            Assert.That(data.Session.Current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(data.Session.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(11));
        }

        [TestCase("tap")]
        [TestCase("purchase")]
        [TestCase("resource")]
        [TestCase("item")]
        public void BlockedInput_StopsBeforeObservationAndNumericHandler(string kind)
        {
            var data = new GameSessionTestData(tap: kind != "tap", purchase: kind != "purchase", resource: kind != "resource", blockedPurchase: kind == "item");
            var before = data.Session.Current;
            var budget = new NumericBudget();
            var result = kind == "purchase" || kind == "item"
                ? data.Session.Purchase(before.Gameplay.State.Stamp, 0, "automation-0001", ExactValue.One, budget) : data.Tap(0, budget);
            GameSessionTestData.Error(result, kind == "item" ? "FeatureItemUnavailable" : "FeatureUnavailable");
            Assert.That(data.Source.Reads, Is.EqualTo(0));
            Assert.That(budget.Operations, Is.EqualTo(0));
            Assert.That(data.Session.Current, Is.SameAs(before));
        }

        [TestCase("owner", "SessionOwnerMismatch")]
        [TestCase("revision", "StaleSessionRevision")]
        [TestCase("evaluation", "SessionOwnerMismatch")]
        [TestCase("definition", "SessionOwnerMismatch")]
        [TestCase("missing", "StaleSessionRevision")]
        public void InvalidInputContext_IsNotRebasedByProduction(string kind, string code)
        {
            var data = new GameSessionTestData(firstOwned: 1);
            var stamp = data.Session.Current.Gameplay.State.Stamp;
            var other = new GameSessionTestData();
            var expected = kind == "missing" ? null : new GameplayStamp(kind == "owner" ? other.Session.Current.Gameplay.State.Stamp.Owner : stamp.Owner,
                kind == "evaluation" ? other.Session.Current.Gameplay.State.Stamp.Evaluation : stamp.Evaluation,
                kind == "definition" ? "other-policy" : stamp.DefinitionIdentity, kind == "revision" ? 1 : 0);
            data.Source.Counter = 1000;
            GameSessionTestData.Error(data.Session.Tap(expected, 0), code);
            Assert.That(data.Source.Reads, Is.EqualTo(0));
            Assert.That(data.Session.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(0));
        }

        [Test]
        public void FailedAdmittedCommand_ConsumesSequenceButAllowsExplicitNewSequenceRetry()
        {
            var data = new GameSessionTestData();
            GameSessionTestData.Error(data.Buy(0), "InsufficientResource");
            GameSessionTestData.Error(data.Tap(0), "DuplicateGameCommand");
            GameSessionTestData.Success(data.Tap(1));
            GameSessionTestData.Error(data.Tap(1), "DuplicateGameCommand");
            Assert.That(data.Session.Current.Gameplay.Facts.TapCount, Is.EqualTo(BigInteger.One));
        }

        [Test]
        public void CommandSequenceMax_DoesNotWrapOrAutomaticallyRetry()
        {
            var data = new GameSessionTestData();
            GameSessionTestData.Success(data.Tap(long.MaxValue));
            GameSessionTestData.Error(data.Tap(0), "DuplicateGameCommand");
            GameSessionTestData.Error(data.Tap(long.MaxValue), "DuplicateGameCommand");
            var next = new GameSessionTestData();
            GameSessionTestData.Error(next.Tap(-1), "InvalidGameCommandSequence");
            Assert.That(next.Source.Reads, Is.EqualTo(0));
        }

        [Test]
        public void NotificationFailure_IsSeparateAndDoesNotRepeatPublishedCommand()
        {
            var data = new GameSessionTestData();
            int later = 0;
            GameSessionResult nested = null;
            data.Session.Published += current => { nested = data.Session.Tap(current.Gameplay.State.Stamp, 1); throw new InvalidOperationException(); };
            data.Session.Published += current => later++;
            var result = data.Tap(0);
            GameSessionTestData.Success(result);
            GameSessionTestData.Error(nested, "SessionRequestInProgress");
            Assert.That(result.NotificationErrors.Count, Is.EqualTo(1));
            Assert.That(later, Is.EqualTo(1));
            GameSessionTestData.Error(data.Tap(0), "DuplicateGameCommand");
            Assert.That(data.Session.Current.Gameplay.Facts.TapCount, Is.EqualTo(BigInteger.One));
        }

        [Test]
        public void ClockCallback_ReentryCannotPublishObserveOrClose()
        {
            var data = new GameSessionTestData();
            GameSessionResult nested = null, observed = null, closed = null;
            data.Source.OnRead = () => { nested = data.Tap(1); observed = data.Session.Observe(); closed = data.Session.Close(); };
            GameSessionTestData.Success(data.Tap(0));
            GameSessionTestData.Error(nested, "SessionRequestInProgress");
            GameSessionTestData.Error(observed, "SessionRequestInProgress");
            GameSessionTestData.Error(closed, "SessionRequestInProgress");
            Assert.That(data.Session.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(1));
        }

        [Test]
        public void WrongThread_IsRejectedWithoutCallingClockOrHandler()
        {
            var data = new GameSessionTestData();
            GameSessionResult result = null;
            var thread = new Thread(() => result = data.Tap(0));
            thread.Start(); thread.Join();
            GameSessionTestData.Error(result, "SessionThreadMismatch");
            Assert.That(data.Source.Reads, Is.EqualTo(0));
        }

        [Test]
        public void PauseAndClose_GateInputsAndPreservePublishedProgress()
        {
            var data = new GameSessionTestData();
            GameSessionTestData.Success(data.Tap(0));
            var before = data.Session.Current;
            GameSessionTestData.Success(data.Session.SetGameplayPaused(true));
            GameSessionTestData.Error(data.Tap(1), "GameplayPaused");
            Assert.That(data.Session.Current, Is.SameAs(before));
            GameSessionTestData.Success(data.Session.SetGameplayPaused(false));
            GameSessionTestData.Success(data.Tap(1));
            GameSessionTestData.Success(data.Session.Close());
            var closed = data.Session.Current;
            GameSessionTestData.Error(data.Tap(2), "SessionClosed");
            GameSessionTestData.Error(data.Session.Observe(), "SessionClosed");
            GameSessionTestData.Error(data.Session.Advance(), "SessionClosed");
            Assert.That(data.Session.Current, Is.SameAs(closed));
        }

        [Test]
        public void SharedBudgetFailureBeforePublication_LeavesRootAndNotificationsUntouched()
        {
            var data = new GameSessionTestData();
            var probe = new NumericBudget();
            GameSessionTestData.Success(data.Tap(0, probe));
            var target = new GameSessionTestData();
            int publications = 0;
            target.Session.Published += current => publications++;
            var before = target.Session.Current;
            var limited = new NumericBudget();
            for (int index = 0; index < NumericBudget.MaximumOperations - probe.Operations + 1; index++) { limited.Consume(); }
            GameSessionTestData.Error(target.Tap(0, limited), "OperationBudgetExceeded");
            Assert.That(publications, Is.EqualTo(0));
            Assert.That(target.Session.Current, Is.SameAs(before));
            GameSessionTestData.Error(target.Tap(0), "DuplicateGameCommand");
            GameSessionTestData.Success(target.Tap(1));
        }

        [Test]
        public void TestSupportAndCorruptDefinition_AreRejectedWithoutResettingExistingSession()
        {
            var data = new GameSessionTestData();
            GameSessionTestData.Success(data.Tap(0));
            var before = data.Session.Current;
            ConfigurationTestData.Error(GameSession.Create(data.Definition, data.Supply.Configuration.Catalog, data.Supply.Configuration.Graph,
                new ConfigurationJsonCodec(), data.Source), "TestFeatureSupportNotAllowed");
            var original = data.Definition;
            var corrupt = new PrototypeGameDefinition(original.Configuration, original.Policy, original.RegistryRevision, original.PolicySourceKey,
                original.PolicySourceVersion, original.PolicyIdentity, "wrong-identity", original.PresentationSelection);
            ConfigurationTestData.Error(GameSession.Create(corrupt, data.Supply.Configuration.Catalog, data.Supply.Configuration.Graph,
                new ConfigurationJsonCodec(), data.Source, true), "StaleGameplayDefinition");
            Assert.That(data.Session.Current, Is.SameAs(before));
            Assert.That(ImplementedFeatureRegistry.CreateProductSupport().Registrations.Count, Is.EqualTo(5));
        }
    }
}
