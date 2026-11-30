using System;

namespace MorakMorak.Contracts
{
    public interface IPreparedPresentationView : IDisposable
    {
        bool IsValid
        {
            get;
        }

        // Serialized, synchronous host swap. Failure/exception leaves the old target unchanged.
        // Success returns this lease. No input, callbacks or repaint may run inside publication.
        // Dispose removes only this view, never a replacement, and is normally non-throwing.
        FeatureValidationResult<IPreparedPresentationView> Publish();
    }
}
