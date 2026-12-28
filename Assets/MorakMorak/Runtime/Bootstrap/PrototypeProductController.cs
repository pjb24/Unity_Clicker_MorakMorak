using System;
using MorakMorak.Application;
using MorakMorak.Contracts;

namespace MorakMorak.Bootstrap
{
    // Prepare everything before host attachment, then publish one controller reference.
    public sealed partial class PrototypeProductController : IDisposable
    {
        private readonly ISessionBindingHost _host;
        private readonly ProgressSaveAdmission _progressAdmission;
        private readonly Action<Action> _dispatchSave;
        private readonly Action<Action> _deliverSave;
        private bool _busy;
        private bool _disposed;
        public PrototypeProductComposition Current { get; private set; }
        public bool IsDisposed { get { return _disposed; } }

        public PrototypeProductController(ISessionBindingHost host, ProgressSaveAdmission progressAdmission = null,
            Action<Action> dispatchSave = null, Action<Action> deliverSave = null)
        {
            if (host == null) { throw new ArgumentNullException(nameof(host)); }
            _host = host;
            _progressAdmission = progressAdmission ?? new ProgressSaveAdmission();
            _dispatchSave = dispatchSave;
            _deliverSave = deliverSave;
        }

        internal FeatureValidationResult<PrototypeProductComposition> InitializeSession(string profile, string graph, string registry,
            string configuration, IPrototypePolicySource policy, IClockSource clock, PrototypeProductPolicies.Inputs progressPolicies,
            string slotId, IStoragePort progressStorage) =>
            Initialize(profile, graph, registry, configuration, policy, clock, progressPolicies, slotId, progressStorage, inspectStorage: false);

        private FeatureValidationResult<PrototypeProductComposition> Initialize(string profile, string graph, string registry,
            string configuration, IPrototypePolicySource policy, IClockSource clock, PrototypeProductPolicies.Inputs progressPolicies,
            string slotId, IStoragePort progressStorage, bool inspectStorage)
        {
            var blocked = CheckInitialization();
            if (blocked != null) { return blocked; }
            if (PendingStartup != null) { return Fail("ProductStartupChoiceRequired"); }
            _busy = true;
            try
            {
                var candidate = PrototypeProductComposition.Prepare(profile, graph, registry, configuration, policy, clock, progressPolicies,
                    slotId, progressStorage, _progressAdmission);
                if (!candidate.IsValid) { return candidate; }
                try { return inspectStorage ? Inspect(candidate.Value) : Publish(candidate.Value); }
                finally { DisposeUnpublished(candidate.Value); }
            }
            finally { _busy = false; }
        }

        private FeatureValidationResult<PrototypeProductComposition> Publish(PrototypeProductComposition candidate)
        {
            FeatureValidationResult<SessionLifecycleBinding> attached;
            try { attached = _host.Attach(candidate.Binding); }
            catch (Exception error)
            {
                return Failure(new FeatureDiagnostic("ProductHostAttachFailed", "product.host", details: error.GetType().Name));
            }
            if (attached == null) { return Fail("MissingProductHostResult"); }
            if (!attached.IsValid) { return Failure(attached.Error); }
            if (!ReferenceEquals(attached.Value, candidate.Binding) || !candidate.Binding.IsActive || !candidate.ConfirmProgressBinding())
            {
                return Fail("ProductHostBindingMismatch");
            }
            if (candidate.StartupProgress != null)
            {
                var saving = candidate.Binding.EnableProductSaving(candidate.StartupProgress, _dispatchSave, _deliverSave,
                    candidate.ProgressPolicies.Offline, candidate.ProgressPolicies.FindOfflinePolicy);
                if (saving != null) { return Failure(saving); }
            }
            PendingRepair = null;
            Current = candidate;
            return FeatureValidationResult<PrototypeProductComposition>.Success(candidate);
        }

        private void DisposeUnpublished(PrototypeProductComposition candidate)
        {
            if (!ReferenceEquals(Current, candidate) && !ReferenceEquals(_pending, candidate)) { candidate.Dispose(); }
        }

        private FeatureValidationResult<PrototypeProductComposition> CheckInitialization()
        {
            if (_busy) { return Fail("ProductInitializationInProgress"); }
            if (_disposed) { return Fail("ProductControllerClosed"); }
            return Current != null && Current.Binding.Lifecycle.State != "Closed" ? Fail("LiveConfigurationChangeNotSupported") : null;
        }

        public void Dispose()
        {
            if (_disposed) { return; }
            if (_busy) { throw new InvalidOperationException("ProductInitializationInProgress"); }
            _busy = true;
            try
            {
                ReleasePending();
                PendingRepair = null;
                if (Current != null) { Current.Dispose(); }
                _disposed = true;
            }
            finally { _busy = false; }
        }

        private static FeatureValidationResult<PrototypeProductComposition> Failure(FeatureDiagnostic error) =>
            FeatureValidationResult<PrototypeProductComposition>.Failure(error);

        private static FeatureValidationResult<PrototypeProductComposition> Fail(string code)
        {
            return FeatureValidationResult<PrototypeProductComposition>.Failure(new FeatureDiagnostic(code, "product.initialization"));
        }
    }
}
