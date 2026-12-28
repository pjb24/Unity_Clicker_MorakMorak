using System;
using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed partial class ProgressSaveFileStore
    {
        private const string LeaseName = "progress.lock";
        private const string LeaseField = "storage.lease";
        private const string TemporaryField = "storage.temporary";
        private const string QuarantineField = "storage.quarantine";
        private const int WriteChunkSize = 64 * 1024;

        // File sharing coordinates cooperating processes. Also guard same-process handles
        // across adapter instances on runtimes where the native lock is process-scoped.
        private static readonly ConcurrentDictionary<string, byte> ActiveLeases =
            new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        public FeatureValidationResult<StorageLease> AcquireLease(StorageOperation operation)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            return ObserveFiles<StorageLease>(() =>
            {
                string directory = FindOwnerDirectory(operation.Owner, create: true);
                string marker = Path.Combine(directory, LeaseName);
                if (!ActiveLeases.TryAdd(marker, 0))
                {
                    throw new ObservationFailure(new FeatureDiagnostic("StorageLeaseUnavailable", LeaseField, details: "ActiveLease"));
                }

                bool acquired = false;
                try
                {
                    FindExistingFile(directory, LeaseName, operation.Budget, LeaseField);
                    RequireBudget(operation.Budget.ObserveFile(LeaseName));
                    // Leave the marker intact. Possession is proved by the exclusive handle.
                    var handle = new FileStream(marker, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    acquired = true;
                    return new FileLease(this, operation, directory, marker, handle);
                }
                finally
                {
                    if (!acquired)
                    {
                        ActiveLeases.TryRemove(marker, out _);
                    }
                }
            }, "StorageLeaseUnavailable", LeaseField);
        }

        public StorageMutationResult ReleaseLease(StorageLease lease)
        {
            if (!IsOwned(lease, out FileLease owned))
            {
                return InvalidLease();
            }

            lock (owned)
            {
                if (owned.Released)
                {
                    return InvalidLease();
                }

                if (owned.PublicationInProgress)
                {
                    return PublicationInProgress();
                }

                owned.Usable = false;
                try
                {
                    owned.Handle.Dispose();
                    owned.Released = true;
                    ActiveLeases.TryRemove(owned.Marker, out _);
                    return StorageMutationResult.Applied();
                }
                catch (Exception error) when (IsStorageError(error))
                {
                    return StorageMutationResult.OutcomeUnknown(Diagnostic("StorageLeaseReleaseFailed", LeaseField, error));
                }
            }
        }

        public StorageMutationResult CreateTemporary(StorageLease lease, byte[] bytes) => CreateEvidence(lease, bytes, quarantine: false);

        public StorageMutationResult CreateQuarantine(StorageLease lease, byte[] bytes) => CreateEvidence(lease, bytes, quarantine: true);

        private StorageMutationResult CreateEvidence(StorageLease lease, byte[] bytes, bool quarantine)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            string field = quarantine ? QuarantineField : TemporaryField;
            string namePrefix = quarantine ? "StorageQuarantine" : "StorageTemporary";
            return WithActiveLease(lease, owned =>
            {
                if (quarantine ? owned.QuarantineAttempted : owned.TemporaryAttempted)
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic(namePrefix + "AlreadyAttempted", field));
                }

                if (bytes.Length > SavePolicyDocumentLimits.Progress.MaxUtf8Bytes)
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("SaveInputBudgetExceeded", field, details: "maxUtf8Bytes"));
                }

                var operation = owned.Operation;
                var observed = Observe(operation);
                if (!observed.IsValid)
                {
                    return StorageMutationResult.NotApplied(observed.Error);
                }

                var destination = quarantine ? StorageFileId.Quarantine(operation.OperationId) : StorageFileId.Temporary(operation.OperationId);
                int evidenceCount = observed.Value.PublicationEvidence.Count;
                foreach (var file in observed.Value.Files)
                {
                    if (file.Role == StorageFileRole.RotationCopy)
                    {
                        return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageRecoveryEvidenceHeld", DirectoryField));
                    }

                    if (file.Equals(destination))
                    {
                        return StorageMutationResult.NotApplied(new FeatureDiagnostic(namePrefix + "Exists", field));
                    }

                    if (file.Role == StorageFileRole.Temporary || file.Role == StorageFileRole.Quarantine)
                    {
                        evidenceCount++;
                    }
                }

                if (evidenceCount >= StorageDirectoryContents.MaximumEvidenceFilesForNewWrites)
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("SaveHistoryBudgetExceeded", field,
                        details: "maxRecoveryEvidenceFilesForNewWrites"));
                }

                RequireBudget(operation.Budget.CheckRemaining(0, 0, bytes.Length));
                string directory = ActiveDirectory(owned);
                string name = FileName(destination);
                RequireBudget(operation.Budget.ObserveFile(name));
                if (quarantine) { owned.QuarantineAttempted = true; }
                else { owned.TemporaryAttempted = true; }
                return WriteEvidence(owned, Path.Combine(directory, name), (byte[])bytes.Clone(), quarantine, field, namePrefix);
            }, field);
        }

        public FeatureDiagnostic CheckLease(StorageLease lease)
        {
            return WithActiveLease(lease, owned =>
            {
                ActiveDirectory(owned);
                return StorageMutationResult.Applied();
            }, LeaseField).Diagnostic;
        }

        public FeatureDiagnostic CheckTemporaryOwnership(StorageLease lease, StorageFileState expected)
        {
            return WithActiveLease(lease, owned =>
            {
                RequireOwnedTemporary(owned, expected);
                ActiveDirectory(owned);
                return StorageMutationResult.Applied();
            }).Diagnostic;
        }

        private static void RequireOwnedTemporary(FileLease lease, StorageFileState expected)
        {
            if (expected == null || !expected.Exists || lease.TemporaryVersion != expected.Version)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageTemporaryOwnershipUnverified", TemporaryField));
            }
        }

        public StorageMutationResult RemoveTemporary(StorageLease lease, StorageFileState expected)
        {
            return WithActiveLease(lease, owned =>
            {
                RequireOwnedTemporary(owned, expected);
                string directory = ActiveDirectory(owned);
                string name = FileName(StorageFileId.Temporary(owned.Operation.OperationId));
                var budget = owned.Operation.Budget;
                string path = FindExistingFile(directory, name, budget, TemporaryField);
                if (path == null || ReadBytes(path, budget, TemporaryField).State.Version != expected.Version)
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageVersionChanged", TemporaryField));
                }

                // The version check and delete run under the cooperative lease.
                try
                {
                    File.Delete(path);
                    owned.TemporaryVersion = null;
                    return StorageMutationResult.Applied();
                }
                catch (Exception error) when (IsStorageError(error))
                {
                    owned.TemporaryVersion = null;
                    return StorageMutationResult.OutcomeUnknown(Diagnostic("StorageTemporaryCleanupFailed", TemporaryField, error));
                }
            });
        }

        private StorageMutationResult WriteEvidence(FileLease owned, string path, byte[] bytes, bool quarantine, string field, string namePrefix)
        {
            var result = WriteEvidenceFile(owned.Operation.Budget, path, bytes, field, namePrefix);
            if (result.Status == StorageMutationStatus.Applied)
            {
                using (var hash = SHA256.Create())
                {
                    string version = Convert.ToBase64String(hash.ComputeHash(bytes));
                    if (quarantine) { owned.QuarantineVersion = version; }
                    else { owned.TemporaryVersion = version; }
                }
            }

            return result;
        }

        private StorageMutationResult WriteEvidenceFile(StorageIoBudget budget, string path, byte[] bytes, string field, string namePrefix)
        {
            bool created = false;
            bool flushed = false;
            string phase = "create";
            try
            {
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1))
                {
                    created = true;
                    phase = "write";
                    var writer = _wrapTemporary(file);
                    try
                    {
                        Transfer(budget, file, writer, bytes);
                        phase = "flush";
                        if (!ReferenceEquals(writer, file))
                        {
                            writer.Flush();
                        }

                        file.Flush(true);
                        flushed = true;
                        phase = "close";
                    }
                    finally
                    {
                        if (!ReferenceEquals(writer, file))
                        {
                            writer.Dispose();
                        }
                    }
                }

                return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
            }
            catch (Exception error) when (IsStorageError(error))
            {
                var diagnostic = Diagnostic(namePrefix + "WriteFailed", field + "/" + phase, error);
                return created
                    ? StorageMutationResult.PartiallyApplied(diagnostic, flushed ? StorageGuarantees.FileFlush : StorageGuarantees.None)
                    : StorageMutationResult.OutcomeUnknown(diagnostic);
            }
        }

        private static void Transfer(StorageIoBudget budget, FileStream file, Stream writer, byte[] bytes)
        {
            for (int offset = 0; offset < bytes.Length;)
            {
                int count = Math.Min(WriteChunkSize, bytes.Length - offset);
                try
                {
                    writer.Write(bytes, offset, count);
                }
                catch (Exception error) when (IsStorageError(error))
                {
                    // A failed write may have transferred a prefix. If its length is not
                    // observable, charge the attempted chunk so the budget cannot be reused.
                    int transferred = count;
                    try
                    {
                        transferred = (int)Math.Min(count, Math.Max(0, file.Length - offset));
                    }
                    catch (Exception lengthError) when (IsStorageError(lengthError)) { }
                    RequireBudget(budget.RecordTransfer(transferred));
                    throw;
                }

                RequireBudget(budget.RecordTransfer(count));
                offset += count;
            }
        }

        private StorageMutationResult WithActiveLease(StorageLease lease, Func<FileLease, StorageMutationResult> action,
            string field = TemporaryField, bool publishing = false)
        {
            if (!IsOwned(lease, out FileLease owned))
            {
                return InvalidLease();
            }

            lock (owned)
            {
                if (!owned.Usable)
                {
                    return InvalidLease();
                }

                // The monitor also allows reentry on the same thread. Keep the in-flight
                // contextual publication's lease and staging state intact during callbacks.
                if (owned.PublicationInProgress)
                {
                    return PublicationInProgress();
                }

                owned.PublicationInProgress = publishing;
                try
                {
                    return action(owned);
                }
                catch (ObservationFailure error)
                {
                    return StorageMutationResult.NotApplied(error.Diagnostic);
                }
                catch (Exception error) when (IsStorageError(error))
                {
                    return StorageMutationResult.NotApplied(Diagnostic("StoragePreparationFailed", field, error));
                }
                finally
                {
                    owned.PublicationInProgress = false;
                }
            }
        }

        private bool IsOwned(StorageLease lease, out FileLease owned)
        {
            owned = lease as FileLease;
            return owned != null && ReferenceEquals(owned.Store, this);
        }

        private string ActiveDirectory(FileLease lease)
        {
            string directory = FindOwnerDirectory(lease.Operation.Owner);
            if (directory == null || !string.Equals(directory, lease.OwnerDirectory, StringComparison.Ordinal))
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageLeaseUnavailable", LeaseField));
            }

            string marker = FindExistingFile(directory, LeaseName, lease.Operation.Budget, LeaseField);
            if (marker == null || !string.Equals(marker, lease.Marker, StringComparison.Ordinal))
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageLeaseUnavailable", LeaseField));
            }

            return directory;
        }

        private static StorageMutationResult InvalidLease()
        {
            return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageLeaseNotOwned", LeaseField));
        }

        private static StorageMutationResult PublicationInProgress() =>
            StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageLeaseUnavailable", LeaseField, details: "PublicationInProgress"));

        private static FeatureDiagnostic Diagnostic(string code, string field, Exception error)
        {
            return new FeatureDiagnostic(code, field, details: error.GetType().Name);
        }

        private sealed class FileLease : StorageLease
        {
            internal FileLease(ProgressSaveFileStore store, StorageOperation operation, string ownerDirectory, string marker, FileStream handle)
                : base(operation)
            {
                Store = store;
                OwnerDirectory = ownerDirectory;
                Marker = marker;
                Handle = handle;
            }

            internal readonly ProgressSaveFileStore Store;
            internal readonly string OwnerDirectory;
            internal readonly string Marker;
            internal readonly FileStream Handle;
            internal bool Usable = true;
            internal bool Released;
            internal bool PublicationInProgress;
            internal bool TemporaryAttempted;
            internal string TemporaryVersion;
            internal bool QuarantineAttempted;
            internal string QuarantineVersion;
        }
    }
}
