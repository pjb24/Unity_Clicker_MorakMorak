using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class SessionBindingInput
    {
        internal readonly SessionLifecycleBinding Owner;
        internal readonly SessionInputToken Token;
        internal SessionBindingInput(SessionLifecycleBinding owner, SessionInputToken token) { Owner = owner; Token = token; }
    }
}
