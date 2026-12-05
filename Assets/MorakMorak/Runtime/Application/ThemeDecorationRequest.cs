using System.Collections.Generic;
using System.Collections.ObjectModel;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // A logical ownership token, not a Unity resource lease or permission to issue game commands.
    public sealed class ThemeDecorationRequest
    {
        internal object Owner { get; }
        public long Generation { get; }
        public GameplayStamp Execution { get; }
        public ThemeDefinitionSnapshot Theme { get; }
        public IReadOnlyDictionary<string, ThemeRoleValue> Slots { get; }
        public ThemeDecorationRequestState State { get; internal set; }

        internal ThemeDecorationRequest(object owner, long generation, GameplayStamp execution,
            ThemeDefinitionSnapshot theme, IDictionary<string, ThemeRoleValue> slots)
        {
            Owner = owner; Generation = generation; Execution = execution; Theme = theme;
            Slots = new ReadOnlyDictionary<string, ThemeRoleValue>(new Dictionary<string, ThemeRoleValue>(slots, System.StringComparer.Ordinal));
            State = ThemeDecorationRequestState.Preparing;
        }
    }
}
