using System;
using MorakMorak.Application;
using MorakMorak.Contracts;

namespace MorakMorak.Bootstrap
{
    // Prepare everything before host attachment, then publish one controller reference.
    public sealed class PrototypeProductController : IDisposable
    {
        private readonly ISessionBindingHost _host;
        private bool _busy;
        private bool _disposed;
        public PrototypeProductComposition Current { get; private set; }
        public bool IsDisposed { get { return _disposed; } }

        public PrototypeProductController(ISessionBindingHost host)
        {
            if (host == null) { throw new ArgumentNullException(nameof(host)); }
            _host = host;
        }

        public FeatureValidationResult<PrototypeProductComposition> InitializeNewGame(string profile, string graph, string registry,
            string configuration, IPrototypePolicySource policy, IClockSource clock)
        {
            if (_busy) { return Fail("ProductInitializationInProgress"); }
            if (_disposed) { return Fail("ProductControllerClosed"); }
            if (Current != null && Current.Binding.Lifecycle.State != "Closed") { return Fail("LiveConfigurationChangeNotSupported"); }
            _busy = true;
            try
            {
                var candidate = PrototypeProductComposition.Prepare(profile, graph, registry, configuration, policy, clock);
                if (!candidate.IsValid) { return candidate; }
                FeatureValidationResult<SessionLifecycleBinding> attached;
                try { attached = _host.Attach(candidate.Value.Binding); }
                catch (Exception error)
                {
                    candidate.Value.Dispose();
                    return FeatureValidationResult<PrototypeProductComposition>.Failure(new FeatureDiagnostic("ProductHostAttachFailed", "product.host", details: error.GetType().Name));
                }
                if (attached == null)
                {
                    candidate.Value.Dispose();
                    return Fail("MissingProductHostResult");
                }
                if (!attached.IsValid)
                {
                    candidate.Value.Dispose();
                    return FeatureValidationResult<PrototypeProductComposition>.Failure(attached.Error);
                }
                Current = candidate.Value;
                return candidate;
            }
            finally { _busy = false; }
        }

        public void Dispose()
        {
            if (_disposed) { return; }
            if (_busy) { throw new InvalidOperationException("ProductInitializationInProgress"); }
            _busy = true;
            try
            {
                if (Current != null) { Current.Dispose(); }
                _disposed = true;
            }
            finally { _busy = false; }
        }

        private static FeatureValidationResult<PrototypeProductComposition> Fail(string code)
        {
            return FeatureValidationResult<PrototypeProductComposition>.Failure(new FeatureDiagnostic(code, "product.initialization"));
        }
    }
}
