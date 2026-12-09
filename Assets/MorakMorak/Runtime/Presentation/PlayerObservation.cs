using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    // One immutable read, not a publisher, input trace or pending-time dump.
    public sealed class PlayerObservation
    {
        public string Status { get; }
        public SessionReadSnapshot Current { get; }
        public SessionLifecycleSnapshot Lifecycle { get; }
        public Display View { get; }
        public long PresentationGeneration { get; }
        public bool Focused { get; }
        public bool Paused { get; }
        internal PlayerObservation(string status, SessionReadSnapshot current, SessionLifecycleSnapshot lifecycle,
            Display view, long generation, bool focused, bool paused)
        { Status = status; Current = current; Lifecycle = lifecycle; View = view; PresentationGeneration = generation; Focused = focused; Paused = paused; }

        public sealed class Display
        {
            public GameplayQuerySnapshot Query { get; }
            public string Balance { get; }
            public string Production { get; }
            public string Diagnostic { get; }
            public bool InputBlocked { get; }
            public long DownCount { get; }
            public long UpCount { get; }
            public long LastCompletedUpCount { get; }
            public string LastPointerOutcome { get; }
            public string LastAction { get; }
            public long? LastInputGeneration { get; }
            public GameSessionResult LastResult { get; }
            public IReadOnlyList<DisplayRow> Rows { get; }
            public Display(GameplayQuerySnapshot query, string balance, string production, string diagnostic, bool blocked,
                long down, long up, string outcome, string action, long? inputGeneration, GameSessionResult result, IEnumerable<DisplayRow> rows, long lastCompletedUpCount)
            {
                Query = query; Balance = balance; Production = production; Diagnostic = diagnostic; InputBlocked = blocked;
                DownCount = down; UpCount = up; LastPointerOutcome = outcome; LastAction = action;
                LastCompletedUpCount = lastCompletedUpCount;
                LastInputGeneration = inputGeneration; LastResult = result;
                Rows = new List<DisplayRow>(rows).AsReadOnly();
            }
        }
        public sealed class DisplayRow
        {
            public string ContentId { get; }
            public string Info { get; }
            public string Caption { get; }
            public bool Enabled { get; }
            public DisplayRow(string id, string info, string caption, bool enabled)
            { ContentId = id; Info = info; Caption = caption; Enabled = enabled; }
        }
    }
}
