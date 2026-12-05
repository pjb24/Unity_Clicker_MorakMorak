using MorakMorak.Application;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Bootstrap
{
    // Composition supplies a binding in Step 8. This component never creates a new game implicitly.
    [DisallowMultipleComponent]
    public sealed class SessionLifecycleHost : MonoBehaviour, ISessionBindingHost
    {
        private SessionLifecycleBinding _binding;
        private bool _applicationPaused;
        public GameSessionResult LastResult { get; private set; }

        public FeatureValidationResult<SessionLifecycleBinding> Attach(SessionLifecycleBinding binding, bool replaceExisting = false)
        {
            if (!isActiveAndEnabled || binding == null || !binding.IsActive || binding.Lifecycle.State == "Closed")
            {
                return FeatureValidationResult<SessionLifecycleBinding>.Failure(new FeatureDiagnostic("SessionHostNotReady", "host.binding"));
            }
            if (ReferenceEquals(_binding, binding)) { return FeatureValidationResult<SessionLifecycleBinding>.Success(binding); }
            if (_applicationPaused)
            {
                return FeatureValidationResult<SessionLifecycleBinding>.Failure(new FeatureDiagnostic("SessionHostSuspended", "host.binding"));
            }
            if (_binding != null)
            {
                if (_binding.IsActive && _binding.Lifecycle.State != "Closed" && !replaceExisting)
                {
                    return FeatureValidationResult<SessionLifecycleBinding>.Failure(new FeatureDiagnostic("SessionHostAlreadyBound", "host.binding"));
                }
                GameSessionResult closed = _binding.Close();
                if (!closed.IsSuccessful) { return FeatureValidationResult<SessionLifecycleBinding>.Failure(closed.Error); }
            }
            _binding = binding;
            return FeatureValidationResult<SessionLifecycleBinding>.Success(binding);
        }

        private void Update()
        {
            SessionLifecycleBinding binding = _binding;
            if (binding != null) { LastResult = binding.Tick(); }
        }

        private void OnApplicationPause(bool paused)
        {
            _applicationPaused = paused;
            SessionLifecycleBinding binding = _binding;
            if (binding != null) { LastResult = binding.ApplicationPause(paused); }
        }

        private void OnApplicationFocus(bool focused)
        {
            SessionLifecycleBinding binding = _binding;
            if (binding != null) { LastResult = binding.ApplicationFocus(focused); }
        }

        private void OnDisable() { ReleaseBinding(); }
        private void OnDestroy() { ReleaseBinding(); }
        private void OnApplicationQuit() { ReleaseBinding(); }

        private void ReleaseBinding()
        {
            SessionLifecycleBinding binding = _binding;
            if (binding == null) { return; }
            binding.Dispose();
            _binding = null;
        }

#if UNITY_EDITOR
        [ContextMenu("Log Session Lifecycle")]
        private void LogLifecycle()
        {
            SessionLifecycleBinding binding = _binding;
            if (binding == null)
            {
                Debug.Log("[SessionLifecycleHost] State=Unbound", this);
                return;
            }
            SessionLifecycleSnapshot state = binding.Lifecycle;
            string error = LastResult == null || LastResult.Error == null ? "None" : LastResult.Error.Code;
            string excluded = state.ExcludedWallDuration == null ? "UnmeasuredOrNone" : state.ExcludedWallDuration.ToString();
            Debug.Log("[SessionLifecycleHost] State=" + state.State + " Generation=" + state.InputGeneration
                + " Faulted=" + state.TimeFaulted + " Simulation=" + binding.Current.Simulation
                + " LastError=" + error + " Boundary=" + state.BoundaryDiagnostic + " ExcludedWall=" + excluded, this);
        }
#endif
    }
}
