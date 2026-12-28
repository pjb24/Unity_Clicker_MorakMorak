using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public interface IContextualProgressSaveFilePublication
    {
        // Capability queries can run before the owner directory exists.
        StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory);

        // The store holds the active lease for this synchronous call. Report the
        // actual effects and guarantees without retaining the operation or reentering lease-scoped methods.
        StorageMutationResult Publish(ProgressSaveFilePublicationContext context);
    }

    public interface IContextualProgressSaveRepairCapabilities
    {
        StorageGuarantees GetRepairCapabilities(string rootDirectory, string ownerDirectory, bool hasCurrent);
    }
}
