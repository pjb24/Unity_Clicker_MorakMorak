using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public interface ISessionBindingHost
    {
        // Failure must preserve the prior binding. Success transfers binding lifetime to the host.
        FeatureValidationResult<SessionLifecycleBinding> Attach(SessionLifecycleBinding binding, bool replaceExisting = false);
    }
}
