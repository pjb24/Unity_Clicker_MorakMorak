using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed partial class ProgressSaveFileStore
    {
        private const string PublishField = "storage.publish";

        public StorageMutationResult Publish(StorageLease lease, StoragePublishRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return WithActiveLease(lease, owned =>
            {
                RequireOwnedTemporary(owned, request.Temporary);
                string directory = ActiveDirectory(owned);
                StorageGuarantees guarantee = request.RequiredPublicationGuarantee;
                if ((_publication.GetCapabilities(directory) & guarantee) != guarantee)
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageCapabilityUnavailable", PublishField, details: guarantee.ToString()));
                }

                var operation = owned.Operation;
                var budget = operation.Budget;
                int currentLength = CheckExpectedFile(directory, CurrentName, request.Current, budget);
                int previousLength = CheckExpectedFile(directory, PreviousName, request.PreviousNormal, budget);
                string temporary = FileName(StorageFileId.Temporary(operation.OperationId));
                int temporaryLength = CheckExpectedFile(directory, temporary, request.Temporary, budget);
                int quarantineLength = 0;
                if (request.Quarantine != null)
                {
                    if (owned.QuarantineVersion != request.Quarantine.Version)
                    {
                        return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageQuarantineOwnershipUnverified", QuarantineField));
                    }

                    string quarantine = FileName(StorageFileId.Quarantine(operation.OperationId));
                    quarantineLength = CheckExpectedFile(directory, quarantine, request.Quarantine, budget);
                }

                if (request.RetainHistoryEvidence)
                {
                    var evidence = RetainPublicationEvidence(operation, directory, temporary, request);
                    currentLength = CheckExpectedFile(directory, CurrentName, request.Current, budget);
                    previousLength = CheckExpectedFile(directory, PreviousName, request.PreviousNormal, budget);
                    temporaryLength = CheckExpectedFile(directory, temporary, request.Temporary, budget);
                    if (!ReadEvidence(directory, evidence, budget).State.Exists) { throw EvidenceFailure("StorageVersionChanged"); }
                }

                bool backupAfter = request.Mode == StoragePublishMode.Rotate || request.PreviousNormal.Exists;
                int newFiles = (budget.IsFileObserved(CurrentName) ? 0 : 1)
                    + (backupAfter && !budget.IsFileObserved(PreviousName) ? 1 : 0);
                int confirmationFiles = 1 + (backupAfter ? 1 : 0) + (request.Quarantine == null ? 0 : 1);
                // Read the expected files, enumerate them and the marker, and authenticate the lease on both sides.
                int confirmationEntries = 2 * confirmationFiles + 3;
                long confirmationBytes = (long)temporaryLength + quarantineLength
                    + (request.Mode == StoragePublishMode.Rotate ? currentLength : previousLength);
                if (request.RetainHistoryEvidence)
                {
                    confirmationBytes += temporaryLength;
                    confirmationEntries += 2;
                }
                RequireBudget(budget.CheckRemaining(confirmationEntries, newFiles, confirmationBytes));
                return DispatchPublication(owned, request, guarantee, directory, temporary);
            }, PublishField);
        }

        private static int CheckExpectedFile(string directory, string name, StorageFileState expected, StorageIoBudget budget)
        {
            string field = "storage/" + name;
            string file = FindExistingFile(directory, name, budget, field);
            if ((file != null) != expected.Exists)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageVersionChanged", field));
            }

            if (file == null)
            {
                return 0;
            }

            var observed = ReadBytes(file, budget, field);
            if (observed.State.Version != expected.Version)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageVersionChanged", field));
            }

            return observed.Length;
        }

        private StorageMutationResult DispatchPublication(FileLease lease, StoragePublishRequest request, StorageGuarantees guarantee,
            string directory, string temporaryName)
        {
            string temporary = Path.Combine(directory, temporaryName);
            string current = Path.Combine(directory, CurrentName);
            string backup = request.Mode == StoragePublishMode.Rotate ? Path.Combine(directory, PreviousName) : null;

            // Once the native call begins, an error can leave different names or versions in place.
            // Do not allow this lease to re-submit or remove its temporary via the preparation path.
            lease.TemporaryVersion = null;
            try
            {
                if (request.Current.Exists)
                {
                    _publication.ReplaceExisting(temporary, current, backup);
                }
                else
                {
                    _publication.MoveNew(temporary, current);
                }

                return StorageMutationResult.Applied(guarantee);
            }
            catch (Exception error) when (IsStorageError(error) || error is Win32Exception ||
                error is DllNotFoundException || error is EntryPointNotFoundException || error is BadImageFormatException)
            {
                string details = error is Win32Exception native ? native.NativeErrorCode.ToString(CultureInfo.InvariantCulture) : error.GetType().Name;
                return StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StoragePublicationUnknown", PublishField, details: details));
            }
        }
    }
}
