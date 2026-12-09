using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class SessionBindingInput
    {
        internal readonly SessionLifecycleBinding Owner;
        internal readonly SessionInputToken Token;
        public long Generation { get { return Token.Generation; } }
        internal SessionBindingInput(SessionLifecycleBinding owner, SessionInputToken token) { Owner = owner; Token = token; }
    }
}
