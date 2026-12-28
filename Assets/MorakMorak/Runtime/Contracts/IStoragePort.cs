using System;

namespace MorakMorak.Contracts
{
    // The caller shares one owner-bound operation across observation, publication and confirmation.
    // The adapter resolves files inside that owner's directory and accounts for all I/O on the operation.
    public interface IStoragePort
    {
        StorageGuarantees GetCapabilities(ProgressSaveKey owner);
        FeatureValidationResult<StorageDirectoryContents> Observe(StorageOperation operation);
        FeatureValidationResult<StorageFileRead> Read(StorageOperation operation, StorageFileId file);
        FeatureValidationResult<StorageLease> AcquireLease(StorageOperation operation);
        StorageMutationResult ReleaseLease(StorageLease lease);

        // Authenticate the active lease and its owner directory for readback after publication.
        FeatureDiagnostic CheckLease(StorageLease lease);

        // CreateNew for the lease's T or Q. Applied requires successful write, flush and close.
        // The adapter must leave input bytes unchanged and report any possible residual file.
        StorageMutationResult CreateTemporary(StorageLease lease, byte[] bytes);
        StorageMutationResult CreateQuarantine(StorageLease lease, byte[] bytes);

        // Authenticate the active lease, its owner directory and its recorded T version.
        // A successful check returns no diagnostic. The caller still has to reread the file.
        FeatureDiagnostic CheckTemporaryOwnership(StorageLease lease, StorageFileState expected);

        // Check all supplied expectations at the operation boundary. A normal rotation retains the
        // exact old C as B. A repair retains B and verified Q. Unsupported guarantees block publication.
        // Report NotApplied only when the call is known to have left the files unchanged.
        // An Applied response reports the observed guarantee and still requires readback.
        StorageMutationResult Publish(StorageLease lease, StoragePublishRequest request);

        // Delete only this lease's T at the expected version. Q is retained as recovery evidence.
        StorageMutationResult RemoveTemporary(StorageLease lease, StorageFileState expected);
    }

    public interface IProgressSavePublicationEvidence
    {
        FeatureValidationResult<StorageFileRead> ReadPublicationEvidence(StorageOperation operation, StoragePublicationEvidence evidence);
    }

    public interface IProgressSaveRepairCapabilities
    {
        // A missing-current repair preserves an existing backup even though its operation uses AtomicCreate.
        StorageGuarantees GetRepairCapabilities(ProgressSaveKey owner, bool hasCurrent);
    }

    [Flags]
    public enum StorageGuarantees
    {
        None = 0,
        CooperativeLease = 1,
        FileFlush = 2,
        DirectorySync = 4,
        AtomicCreate = 8,
        AtomicReplaceWithBackup = 16,
        AtomicRepairPreservingBackup = 32
    }

    // The adapter authenticates the active token when handling a mutation.
    public abstract class StorageLease
    {
        protected StorageLease(StorageOperation operation)
        {
            Operation = operation ?? throw new ArgumentNullException(nameof(operation));
        }

        public StorageOperation Operation { get; }
    }

    public enum StorageMutationStatus
    {
        Applied,
        NotApplied,
        PartiallyApplied,
        OutcomeUnknown
    }

    public sealed class StorageMutationResult
    {
        private StorageMutationResult(StorageMutationStatus status, StorageGuarantees observedGuarantees, FeatureDiagnostic diagnostic)
        {
            Status = status;
            ObservedGuarantees = observedGuarantees;
            Diagnostic = diagnostic;
        }

        // Applied means the port call completed. The caller still has to verify the persisted state.
        public StorageMutationStatus Status { get; }
        public StorageGuarantees ObservedGuarantees { get; }
        public FeatureDiagnostic Diagnostic { get; }

        public static StorageMutationResult Applied(StorageGuarantees observedGuarantees = StorageGuarantees.None)
        {
            return new StorageMutationResult(StorageMutationStatus.Applied, observedGuarantees, null);
        }

        public static StorageMutationResult NotApplied(FeatureDiagnostic diagnostic)
        {
            return new StorageMutationResult(StorageMutationStatus.NotApplied, StorageGuarantees.None,
                diagnostic ?? throw new ArgumentNullException(nameof(diagnostic)));
        }

        // An incomplete call with known effects, such as a newly created but incomplete T.
        public static StorageMutationResult PartiallyApplied(FeatureDiagnostic diagnostic, StorageGuarantees observedGuarantees = StorageGuarantees.None)
        {
            return new StorageMutationResult(StorageMutationStatus.PartiallyApplied, observedGuarantees,
                diagnostic ?? throw new ArgumentNullException(nameof(diagnostic)));
        }

        public static StorageMutationResult OutcomeUnknown(FeatureDiagnostic diagnostic, StorageGuarantees observedGuarantees = StorageGuarantees.None)
        {
            return new StorageMutationResult(StorageMutationStatus.OutcomeUnknown, observedGuarantees,
                diagnostic ?? throw new ArgumentNullException(nameof(diagnostic)));
        }
    }
}
