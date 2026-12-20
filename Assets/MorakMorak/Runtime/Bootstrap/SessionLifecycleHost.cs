using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Bootstrap
{
    // Drives the session supplied by product composition.
    [DisallowMultipleComponent]
    public sealed class SessionLifecycleHost : MonoBehaviour, ISessionBindingHost
    {
        private SessionLifecycleBinding _binding;
        private Action<SessionProgressSave.OfflineAdoptionOutcome> _offlineListener;
        private bool _applicationPaused;
        private bool _bindingChanging;
        private bool _releaseRequested;
        private bool _quitting;
        public GameSessionResult LastResult { get; private set; }
        public SessionProgressSave.OfflineAdoptionOutcome LastOfflineSettlement { get; private set; }
        internal bool IsApplicationPaused => _applicationPaused;

        public FeatureValidationResult<SessionLifecycleBinding> Attach(SessionLifecycleBinding binding, bool replaceExisting = false)
        {
            if (_bindingChanging) { return AttachFailure("SessionHostBindingInProgress"); }
            if (_quitting || !isActiveAndEnabled || binding == null || !binding.IsActive || binding.Lifecycle.State == "Closed")
            {
                return AttachFailure("SessionHostNotReady");
            }
            if (ReferenceEquals(_binding, binding)) { return FeatureValidationResult<SessionLifecycleBinding>.Success(binding); }
            if (_applicationPaused)
            {
                return AttachFailure("SessionHostSuspended");
            }
            var previous = _binding;
            if (previous != null && previous.IsActive && previous.Lifecycle.State != "Closed" && !replaceExisting)
            {
                return AttachFailure("SessionHostAlreadyBound");
            }

            _bindingChanging = true;
            try
            {
                if (previous != null)
                {
                    var closed = previous.Close();
                    if (!closed.IsSuccessful) { return FeatureValidationResult<SessionLifecycleBinding>.Failure(closed.Error); }
                    ClearBinding();
                }
                if (_releaseRequested || _quitting || !isActiveAndEnabled || !binding.IsActive) { return AttachFailure("SessionHostNotReady"); }
                if (_applicationPaused) { return AttachFailure("SessionHostSuspended"); }
                _binding = binding;
                _offlineListener = settlement => OnOfflineSettled(binding, settlement);
                binding.OfflineSettled += _offlineListener;
                return FeatureValidationResult<SessionLifecycleBinding>.Success(binding);
            }
            finally
            {
                _bindingChanging = false;
                if (_releaseRequested)
                {
                    _releaseRequested = false;
                    ReleaseBinding();
                }
            }
        }

        private static FeatureValidationResult<SessionLifecycleBinding> AttachFailure(string code) =>
            FeatureValidationResult<SessionLifecycleBinding>.Failure(new FeatureDiagnostic(code, "host.binding"));

        private void Update()
        {
            SessionLifecycleBinding binding = _binding;
            if (binding != null && !binding.IsActive) { ReleaseBinding(); return; }
            if (binding != null) { Record(binding, binding.Tick()); }
        }

        private void OnApplicationPause(bool paused)
        {
            _applicationPaused = paused;
            SessionLifecycleBinding binding = _binding;
            if (binding != null) { Record(binding, binding.ApplicationPause(paused)); }
        }

        private void OnApplicationFocus(bool focused)
        {
            SessionLifecycleBinding binding = _binding;
            if (binding != null) { Record(binding, binding.ApplicationFocus(focused)); }
        }

        private void Record(SessionLifecycleBinding owner, GameSessionResult result)
        {
            if (ReferenceEquals(owner, _binding)) { LastResult = result; }
        }

        private void OnDisable() { ReleaseBinding(); }
        private void OnDestroy() { ReleaseBinding(); }
        private void OnApplicationQuit()
        {
            _quitting = true;
            ReleaseBinding();
        }

        private void ReleaseBinding()
        {
            if (_bindingChanging)
            {
                _releaseRequested = true;
                return;
            }
            SessionLifecycleBinding binding = _binding;
            if (binding == null) { return; }
            _bindingChanging = true;
            try
            {
                ClearBinding();
                binding.Dispose();
            }
            finally
            {
                _bindingChanging = false;
                _releaseRequested = false;
            }
        }

        private void ClearBinding()
        {
            _binding.OfflineSettled -= _offlineListener;
            _binding = null;
            _offlineListener = null;
            LastResult = null;
            LastOfflineSettlement = null;
        }

        private void OnOfflineSettled(SessionLifecycleBinding owner, SessionProgressSave.OfflineAdoptionOutcome settlement)
        {
            if (!ReferenceEquals(owner, _binding)) { return; }
            LastOfflineSettlement = settlement;
            Debug.Log("[SessionLifecycleHost] Offline settlement " + settlement.OperationId.ToString("N")
                + " acquired=" + settlement.Acquired, this);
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
