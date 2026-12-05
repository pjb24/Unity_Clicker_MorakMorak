using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionLifecycleBindingTests
    {
        [Test]
        public void BorrowedBindingReplacement_RejectsOldPointerAndLateCallsWithoutClosingSharedSession()
        {
            var data = new LifecycleTestData(0);
            var old = new SessionLifecycleBinding(data.Session, false);
            var input = GameplayModelTestData.Valid(old.CaptureInput());
            old.Dispose(); old.Dispose();
            var replacement = new SessionLifecycleBinding(data.Session, false);
            GameSessionTestData.Error(old.Tick(), "SessionBindingInactive");
            GameSessionTestData.Error(replacement.Tap(input, replacement.Current.Gameplay.State.Stamp, 0), "StaleSessionBinding");
            Assert.That(data.Source.Reads, Is.EqualTo(0));
            var fresh = GameplayModelTestData.Valid(replacement.CaptureInput());
            GameSessionTestData.Success(replacement.Tap(fresh, replacement.Current.Gameplay.State.Stamp, 0));
            Assert.That(replacement.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void FocusAndPauseInvalidateGestureTokensWithoutConsumingRejectedInputSequence()
        {
            var data = new LifecycleTestData(0);
            var binding = new SessionLifecycleBinding(data.Session);
            var old = GameplayModelTestData.Valid(binding.CaptureInput());
            GameSessionTestData.Success(binding.ApplicationFocus(false));
            GameSessionTestData.Error(binding.Tap(old, binding.Current.Gameplay.State.Stamp, 0), "StaleSessionInput");
            var resumed = GameplayModelTestData.Valid(binding.CaptureInput());
            GameSessionTestData.Success(binding.GameplayPause(true));
            GameSessionTestData.Success(binding.GameplayPause(false));
            GameSessionTestData.Error(binding.Tap(resumed, binding.Current.Gameplay.State.Stamp, 0), "StaleSessionInput");
            GameSessionTestData.Success(binding.Tap(GameplayModelTestData.Valid(binding.CaptureInput()), binding.Current.Gameplay.State.Stamp, 0));
        }

        [Test]
        public void OwnedDispose_ClosesOnceAndStopsAllLateLifetimeCallbacks()
        {
            var data = new LifecycleTestData();
            var binding = new SessionLifecycleBinding(data.Session);
            GameSessionTestData.Success(binding.Tick());
            int reads = data.Source.Reads;
            int cancelled = 0;
            data.Session.InputCancelled += token => cancelled++;
            binding.Dispose(); binding.Dispose();
            Assert.That(binding.IsActive, Is.False);
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Closed"));
            Assert.That(cancelled, Is.EqualTo(1));
            GameSessionTestData.Error(binding.Tick(), "SessionBindingInactive");
            GameSessionTestData.Error(binding.ApplicationPause(false), "SessionBindingInactive");
            GameSessionTestData.Error(binding.ApplicationFocus(false), "SessionBindingInactive");
            Assert.That(data.Source.Reads, Is.EqualTo(reads));
        }

        [Test]
        public void DisposeDuringPublication_DefersOwnedCloseUntilTheRequestHasFinished()
        {
            var data = new LifecycleTestData(0);
            var binding = new SessionLifecycleBinding(data.Session);
            data.Session.Published += current => binding.Dispose();
            var token = GameplayModelTestData.Valid(binding.CaptureInput());
            var result = binding.Tap(token, binding.Current.Gameplay.State.Stamp, 0);
            GameSessionTestData.Success(result);
            Assert.That(result.NotificationErrors.Count, Is.EqualTo(0));
            Assert.That(binding.IsActive, Is.False);
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Closed"));
            Assert.That(result.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            GameSessionTestData.Error(binding.Tick(), "SessionBindingInactive");
        }

        [Test]
        public void ClockReentry_CannotDispatchDuplicateHostRequests()
        {
            var data = new LifecycleTestData();
            var binding = new SessionLifecycleBinding(data.Session);
            GameSessionResult nested = null;
            data.Source.OnRead = () => nested = binding.ApplicationPause(true);
            GameSessionTestData.Success(binding.Tick());
            GameSessionTestData.Error(nested, "SessionBindingRequestInProgress");
            Assert.That(binding.Lifecycle.State, Is.EqualTo("Running"));
            Assert.That(data.Source.Reads, Is.EqualTo(1));
            Assert.That(data.Source.UtcReads, Is.EqualTo(0));
        }

        [Test]
        public void SeparateSessionBindings_DoNotReuseAnotherSessionsInputOwner()
        {
            var first = new LifecycleTestData(0);
            var second = new LifecycleTestData(0);
            var old = new SessionLifecycleBinding(first.Session);
            var replacement = new SessionLifecycleBinding(second.Session);
            var token = GameplayModelTestData.Valid(old.CaptureInput());
            old.Dispose();
            GameSessionTestData.Error(replacement.Tap(token, replacement.Current.Gameplay.State.Stamp, 0), "StaleSessionBinding");
            Assert.That(second.Source.Reads, Is.EqualTo(0));
            Assert.That(second.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
        }
    }
}
