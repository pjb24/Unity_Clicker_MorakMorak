using System;

namespace MorakMorak.Contracts
{
    public sealed class PolicyException : Exception
    {
        public string Code
        {
            get;
        }

        public PolicyException(string code): base(code)
        {
            Code = code;
        }
    }
}
