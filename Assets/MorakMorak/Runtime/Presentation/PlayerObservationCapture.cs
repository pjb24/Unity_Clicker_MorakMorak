using System;
using MorakMorak.Application;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    public static class PlayerObservationCapture
    {
        // The caller owns the Host/binding/root/view/epoch lease. No retries, clock reads or commands.
        public static PlayerObservation Read(SessionLifecycleBinding binding, PlayerGameplayView view, long generation,
            bool focused, bool paused, Func<bool> isCurrent)
        {
            string status = "Unbound";
            SessionReadSnapshot root = null; SessionLifecycleSnapshot life = null; PlayerObservation.Display display = null;
            try
            {
                if (binding != null && view != null && isCurrent != null && binding.IsActive)
                {
                    status = "SourceChanged";
                    if (isCurrent())
                    {
                        root = binding.Current; life = binding.Lifecycle;
                        long renderVersion = view.ObservationRenderVersion;
                        display = view.ReadObservationDisplay();
                        status = display == null ? "Unbound" : display.Query == null ? "ViewNotRendered"
                            : !root.Gameplay.State.Stamp.Matches(root.Gameplay.Facts.Stamp)
                                || !root.Gameplay.State.Stamp.Matches(display.Query.Source.State.Stamp)
                                || !root.Gameplay.State.Stamp.Matches(display.Query.Source.Facts.Stamp)
                                || !ReferenceEquals(root.Gameplay.State.Stamp.Evaluation, display.Query.Availability.Stamp) ? "StaleView"
                            : display.UpCount != display.LastCompletedUpCount ? "Partial" : "Valid";
                        if (!isCurrent() || !binding.IsActive || !ReferenceEquals(root, binding.Current) || !SameLife(life, binding.Lifecycle)
                            || renderVersion != view.ObservationRenderVersion || display != null && display.UpCount != view.PointerUpCount
                            || !ReferenceEquals(display == null ? null : display.Query, view.CompletedObservationQuery))
                        { status = "SourceChanged"; }
                    }
                }
            }
            catch (Exception) { status = "SourceChanged"; }
            return new PlayerObservation(status, root, life, display, generation, focused, paused);
        }
        private static bool SameLife(SessionLifecycleSnapshot left, SessionLifecycleSnapshot right)
        {
            return left.State == right.State && left.InputGeneration == right.InputGeneration && left.TimeFaulted == right.TimeFaulted
                && left.BoundaryDiagnostic == right.BoundaryDiagnostic && Equals(left.ExcludedWallDuration, right.ExcludedWallDuration);
        }
    }
}
