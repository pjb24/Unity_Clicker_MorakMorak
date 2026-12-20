using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductControllerTests
    {
        [TestCase("configuration")]
        [TestCase("policy")]
        [TestCase("clock")]
        [TestCase("host")]
        [TestCase("host-throw")]
        public void InitializationFailure_DoesNotPublishAndDisposesAPreparedCandidate(string kind)
        {
            var data = new ProductCompositionTestData();
            if (kind == "configuration") { data.Configuration = "{"; }
            if (kind == "policy") { data.Policy.Error = new FeatureDiagnostic("PolicyPortFailure", "fake.policy"); }
            if (kind == "clock") { data.Clock.MonotonicError = "ClockPortFailure"; }
            if (kind == "host") { data.Target.Failure = "HostNotReady"; }
            if (kind == "host-throw") { data.Target.Throw = true; }
            var result = data.Initialize();
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(data.Controller.Current, Is.Null);
            Assert.That(data.Target.Current, Is.Null);
            if (data.Target.Candidate != null)
            {
                Assert.That(data.Target.Candidate.IsActive, Is.False);
                Assert.That(data.Target.Candidate.Lifecycle.State, Is.EqualTo("Closed"));
            }
        }

        [Test]
        public void LiveConfigurationOrFlagsApply_IsRejectedBeforeSourceReadsAndPreservesRoot()
        {
            var data = new ProductCompositionTestData();
            var before = GameplayModelTestData.Valid(data.Initialize());
            GameSessionTestData.Success(ProductCompositionTestData.Tap(before, 0));
            var root = before.Binding.Current;
            int policyReads = data.Policy.Reads, clockReads = data.Clock.Reads;
            data.FlagOff("feature-0006");
            ConfigurationTestData.Error(data.Initialize(), "LiveConfigurationChangeNotSupported");
            data.Configuration = "{";
            ConfigurationTestData.Error(data.Initialize(), "LiveConfigurationChangeNotSupported");
            Assert.That(data.Controller.Current, Is.SameAs(before));
            Assert.That(before.Binding.Current, Is.SameAs(root));
            Assert.That(data.Policy.Reads, Is.EqualTo(policyReads));
            Assert.That(data.Clock.Reads, Is.EqualTo(clockReads));
            Assert.That(data.Target.Calls, Is.EqualTo(1));
        }

        [TestCase("policy")]
        [TestCase("host")]
        public void FailedExplicitNewGame_PreservesPreviousClosedSnapshot(string kind)
        {
            var data = new ProductCompositionTestData();
            var before = GameplayModelTestData.Valid(data.Initialize());
            GameSessionTestData.Success(ProductCompositionTestData.Tap(before, 0));
            var root = before.Binding.Current;
            before.Dispose();
            if (kind == "policy") { data.Policy.Error = new FeatureDiagnostic("PolicyPortFailure", "fake.policy"); }
            else { data.Target.Failure = "HostNotReady"; }
            Assert.That(data.Initialize().IsValid, Is.False);
            Assert.That(data.Controller.Current, Is.SameAs(before));
            Assert.That(before.Binding.Current, Is.SameAs(root));
            Assert.That(root.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void SourceAndHostReentry_CannotInitializeASecondExecution()
        {
            var data = new ProductCompositionTestData();
            FeatureValidationResult<MorakMorak.Bootstrap.PrototypeProductComposition> nested = null;
            data.Policy.OnRead = () => nested = data.Initialize();
            var product = GameplayModelTestData.Valid(data.Initialize());
            ConfigurationTestData.Error(nested, "ProductInitializationInProgress");
            product.Dispose(); data.Policy.OnRead = null;
            data.Target.OnAttach = () => nested = data.Initialize();
            GameplayModelTestData.Valid(data.Initialize());
            ConfigurationTestData.Error(nested, "ProductInitializationInProgress");
            Assert.That(data.Target.Calls, Is.EqualTo(2));
        }

        [Test]
        public void ExplicitNewExecutionAndDifferentTheme_DoNotAcceptOldBindingOrInput()
        {
            var data = new ProductCompositionTestData();
            var first = GameplayModelTestData.Valid(data.Initialize());
            var oldInput = GameplayModelTestData.Valid(first.Binding.CaptureInput());
            var oldStamp = first.Binding.Current.Gameplay.State.Stamp;
            first.Dispose();
            data.Configuration = data.Configuration.Replace("theme-0001", "theme-0002");
            var next = GameplayModelTestData.Valid(data.Initialize());
            Assert.That(next.Definition.PresentationSelection.Mode, Is.EqualTo(ThemeSelectionMode.Off));
            Assert.That(next.Binding.Current.Gameplay.State.Stamp.Owner, Is.Not.SameAs(oldStamp.Owner));
            GameSessionTestData.Error(next.Binding.Tap(oldInput, next.Binding.Current.Gameplay.State.Stamp, 0), "StaleSessionBinding");
            var input = GameplayModelTestData.Valid(next.Binding.CaptureInput());
            GameSessionTestData.Error(next.Binding.Tap(input, oldStamp, 0), "SessionOwnerMismatch");
            GameSessionTestData.Success(ProductCompositionTestData.Tap(next, 0));
        }

        [TestCase("game-0001")]
        [TestCase("game-0002")]
        [TestCase("game-9999")]
        public void UnregisteredOrReservedGame_CannotAcquireProductSupport(string game)
        {
            var data = new ProductCompositionTestData();
            data.Configuration = data.Configuration.Replace("game-0003", game);
            ConfigurationTestData.Error(data.Initialize(), "UnregisteredProductGame");
            Assert.That(data.Target.Calls, Is.EqualTo(0));
        }

        [Test]
        public void AnotherHostOwner_IsNotClosedOrReplacedByDefault()
        {
            var data = new ProductCompositionTestData();
            var first = GameplayModelTestData.Valid(data.Initialize());
            var another = new MorakMorak.Bootstrap.PrototypeProductController(data.Target);
            var rejected = another.InitializeSession(data.Profile, data.Graph, data.Registry, data.Configuration, data.Policy, data.Clock,
                data.ProgressPolicies, data.SlotId, data.ProgressStorage);
            ConfigurationTestData.Error(rejected, "SessionHostAlreadyBound");
            Assert.That(data.Target.Current, Is.SameAs(first.Binding));
            Assert.That(first.Binding.Lifecycle.State, Is.EqualTo("Running"));
            Assert.That(data.Target.Candidate.IsActive, Is.False);
            Assert.That(another.Current, Is.Null);
        }

        [Test]
        public void TwoRegisteredGames_RejectCrossGameContextWithoutChangingEitherRoot()
        {
            var firstData = new ProductCompositionTestData();
            var secondData = new ProductCompositionTestData();
            // A local registry fixture only; no product ID is issued into repository data.
            secondData.Registry = secondData.Registry.Replace("\"entries\": [", "\"entries\": [{\"id\":\"game-0004\",\"scope\":\"product\",\"status\":\"active\"},");
            secondData.Configuration = secondData.Configuration.Replace("game-0003", "game-0004");
            var first = GameplayModelTestData.Valid(firstData.Initialize());
            var second = GameplayModelTestData.Valid(secondData.Initialize());
            var before = second.Binding.Current;
            var input = GameplayModelTestData.Valid(second.Binding.CaptureInput());
            int reads = secondData.Clock.Reads;
            GameSessionTestData.Error(second.Binding.Tap(input, first.Binding.Current.Gameplay.State.Stamp, 0), "SessionOwnerMismatch");
            Assert.That(second.Binding.Current, Is.SameAs(before));
            Assert.That(secondData.Clock.Reads, Is.EqualTo(reads));
            GameSessionTestData.Success(ProductCompositionTestData.Tap(first, 0));
            Assert.That(second.Binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void ControllerDispose_IsIdempotentAndDoesNotRestartOrQueryClosedGame()
        {
            var data = new ProductCompositionTestData();
            var product = GameplayModelTestData.Valid(data.Initialize());
            data.Controller.Dispose(); data.Controller.Dispose();
            ConfigurationTestData.Error(product.ReadGameplay(), "SessionClosed");
            ConfigurationTestData.Error(data.Initialize(), "ProductControllerClosed");
            GameSessionTestData.Error(product.Binding.Tick(), "SessionBindingInactive");
        }
    }
}
