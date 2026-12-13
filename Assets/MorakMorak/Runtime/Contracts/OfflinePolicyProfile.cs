using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class OfflinePolicyProfile
    {
        public IReadOnlyDictionary<string, object> Fields { get; }
        public int OfflinePolicySchema { get { return (int)(long)Fields["offlinePolicySchema"]; } }
        public IReadOnlyDictionary<string, object> Settlement
        {
            get { return (IReadOnlyDictionary<string, object>)Fields["settlement"]; }
        }
        public IReadOnlyDictionary<string, object> Cap
        {
            get { return (IReadOnlyDictionary<string, object>)Settlement["cap"]; }
        }
        public ExactValue Rate { get { return (ExactValue)Settlement["rate"]; } }
        public ExactValue ActivePlayDelta { get { return (ExactValue)Settlement["activePlayDelta"]; } }
        public string CapMode { get { return (string)Cap["mode"]; } }
        public ExactValue CapSeconds
        {
            get { return Cap.TryGetValue("seconds", out object seconds) ? (ExactValue)seconds : null; }
        }

        public OfflinePolicyProfile(IReadOnlyDictionary<string, object> fields)
        {
            Fields = PolicyProfileFields.Freeze(fields, allowNull: true);
        }
    }
}
