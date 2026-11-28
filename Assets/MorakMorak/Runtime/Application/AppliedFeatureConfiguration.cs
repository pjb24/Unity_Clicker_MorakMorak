using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class AppliedFeatureConfiguration
    {
        public PreparedFeatureConfiguration Candidate
        {
            get;
        }

        public FeatureAvailabilitySnapshot Availability
        {
            get;
        }

        internal AppliedFeatureConfiguration(PreparedFeatureConfiguration candidate, FeatureAvailabilitySnapshot availability)
        {
            Candidate = candidate;
            Availability = availability;
        }
    }
}
