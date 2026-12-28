using System;
using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class ProgressSaveWritePreparation
    {
        private const string PublicationField = "storage.publish";

        public enum PublicationStatus
        {
            NotApplied,
            AwaitingVerification,
            OutcomeUnknown,
            WriteConfirmed
        }

        public sealed class PublicationResult
        {
            private int _verificationStarted;

            internal PublicationResult(ReadyToPublish request, PublicationStatus status, FeatureDiagnostic diagnostic,
                StorageMutationResult portResult = null, FeatureDiagnostic releaseDiagnostic = null, StorageMutationResult cleanup = null,
                bool requiresDirectorySync = false)
            {
                Request = request;
                Status = status;
                Diagnostic = diagnostic;
                PortResult = portResult;
                ReleaseDiagnostic = releaseDiagnostic;
                Cleanup = cleanup;
                RequiresDirectorySync = requiresDirectorySync;
            }

            public ReadyToPublish Request { get; }
            public PublicationStatus Status { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public StorageMutationResult PortResult { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
            public StorageMutationResult Cleanup { get; }
            internal bool RequiresDirectorySync { get; }
            internal object FinalizationGate { get; } = new object();
            internal FinalizationResult Finalization { get; set; }
            internal bool TryBeginVerification() => Interlocked.Exchange(ref _verificationStarted, 1) == 0;
        }

        // A ready request can cross the port boundary once. Keep the key fenced until
        // verification or recovery resolves the publication, even if the lease has been released.
        public PublicationResult Publish(ReadyToPublish ready)
        {
            if (ready == null)
            {
                throw new ArgumentNullException(nameof(ready));
            }

            var prepared = ready.Staged.Prepared;
            if (!ReferenceEquals(prepared.Writer, this))
            {
                return new PublicationResult(ready, PublicationStatus.NotApplied,
                    new FeatureDiagnostic("StorageWritePreparationMismatch", PublicationField));
            }

            if (!ready.TryBeginDispatch())
            {
                return new PublicationResult(ready, PublicationStatus.NotApplied,
                    new FeatureDiagnostic("StoragePublicationAlreadyAttempted", PublicationField));
            }

            var operation = ready.Lease.Operation;
            string key = operation.Owner.LogicalPath;
            var status = PublicationStatus.NotApplied;
            FeatureDiagnostic diagnostic = null;
            FeatureDiagnostic release = null;
            StorageMutationResult portResult = null;
            StorageMutationResult cleanup = null;
            var required = ready.Publication.RequiredPublicationGuarantee;
            bool requiresDirectorySync = prepared.RequiresDirectorySync;
            if (requiresDirectorySync)
            {
                required |= StorageGuarantees.DirectorySync;
            }
            try
            {
                diagnostic = CheckCurrentContext(prepared, ready.GetCurrentContext);
                if (diagnostic == null)
                {
                    bool? repairHasCurrent = ready.Publication.Mode == StoragePublishMode.Repair ? (bool?)ready.Publication.Current.Exists : null;
                    diagnostic = CheckPublicationCapabilities(_storage, operation.Owner, required, out var available, repairHasCurrent)
                        ?? CheckCurrentContext(prepared, ready.GetCurrentContext);
                    requiresDirectorySync |= ready.Publication.Mode != StoragePublishMode.Create
                        && (available & StorageGuarantees.DirectorySync) != 0;
                }
                bool ownsHold = _publicationHolds.TryAdd(key, ready);
                if (!ownsHold)
                {
                    diagnostic = diagnostic ?? PublicationHold();
                }

                if (diagnostic == null)
                {
                    portResult = CallPublicationPort(ready);
                    status = ClassifyPublication(required | (requiresDirectorySync ? StorageGuarantees.DirectorySync : StorageGuarantees.None), portResult);
                    diagnostic = portResult.Diagnostic;
                    if (status == PublicationStatus.OutcomeUnknown && diagnostic == null)
                    {
                        diagnostic = new FeatureDiagnostic("StoragePublicationGuaranteeUnverified", PublicationField);
                    }
                }

                if (ownsHold && status == PublicationStatus.NotApplied)
                {
                    cleanup = CleanupRejectedPublication(ready);
                }
            }
            finally
            {
                if (status != PublicationStatus.AwaitingVerification)
                {
                    release = ReleasePublicationLease(ready.Lease);
                    if (cleanup != null && cleanup.Status == StorageMutationStatus.Applied && release == null)
                    {
                        RemovePublicationHold(ready);
                    }
                }
            }

            return new PublicationResult(ready, status, diagnostic, portResult, release, cleanup, requiresDirectorySync);
        }

        private StorageMutationResult CallPublicationPort(ReadyToPublish ready)
        {
            try
            {
                return _storage.Publish(ready.Lease, ready.Publication)
                    ?? StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StoragePublicationUnknown", PublicationField,
                        details: "MissingPortResult"));
            }
            catch (Exception error)
            {
                // The boundary does not reveal whether a throwing port applied the mutation.
                return StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StoragePublicationUnknown", PublicationField,
                    details: error.GetType().Name));
            }
        }

        private static PublicationStatus ClassifyPublication(StorageGuarantees required, StorageMutationResult result)
        {
            if (result.Status == StorageMutationStatus.NotApplied)
            {
                return PublicationStatus.NotApplied;
            }

            return result.Status == StorageMutationStatus.Applied && (result.ObservedGuarantees & required) == required
                ? PublicationStatus.AwaitingVerification : PublicationStatus.OutcomeUnknown;
        }

        private FeatureDiagnostic CheckPublicationHold(ProgressSaveKey owner)
        {
            return _publicationHolds.ContainsKey(owner.LogicalPath) ? PublicationHold() : null;
        }

        private static FeatureDiagnostic PublicationHold() => new FeatureDiagnostic("OutcomeUnknown", PublicationField);
    }
}
