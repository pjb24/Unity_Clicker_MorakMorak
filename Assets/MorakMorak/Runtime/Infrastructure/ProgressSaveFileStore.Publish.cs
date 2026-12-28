using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed partial class ProgressSaveFileStore
    {
        private const string PublishField = "storage.publish";
        private const string RotationCopyField = "storage.rotationCopy";

        public StorageMutationResult Publish(StorageLease lease, StoragePublishRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return WithActiveLease(lease, owned =>
            {
                var operation = owned.Operation;
                if ((_contextualPublication != null || request.RetainHistoryEvidence)
                    && !ReferenceEquals(request.Operation, operation))
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageLeaseMismatch", LeaseField));
                }

                RequireOwnedTemporary(owned, request.Temporary);
                string directory = ActiveDirectory(owned);
                var inventory = _contextualPublication != null || request.RetainHistoryEvidence
                    ? CheckPublicationFileRoles(operation, request) : null;

                StorageGuarantees guarantee = request.RequiredPublicationGuarantee;
                bool? repairHasCurrent = request.Mode == StoragePublishMode.Repair ? (bool?)request.Current.Exists : null;
                if ((GetPublicationCapabilities(directory, repairHasCurrent) & guarantee) != guarantee)
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageCapabilityUnavailable", PublishField, details: guarantee.ToString()));
                }

                var budget = operation.Budget;
                var currentRead = ReadExpectedFile(directory, CurrentName, request.Current, budget);
                var previousRead = ReadExpectedFile(directory, PreviousName, request.PreviousNormal, budget);
                int currentLength = currentRead.Length;
                int previousLength = previousRead.Length;
                string temporary = FileName(StorageFileId.Temporary(operation.OperationId));
                int temporaryLength = CheckExpectedFile(directory, temporary, request.Temporary, budget);
                int quarantineLength = 0;
                string quarantine = null;
                if (request.Quarantine != null)
                {
                    RequireOwnedQuarantine(owned, request.Quarantine);
                    quarantine = FileName(StorageFileId.Quarantine(operation.OperationId));
                    quarantineLength = CheckExpectedFile(directory, quarantine, request.Quarantine, budget);
                }

                int historyEntries = MaxPublicationRecords;
                if (request.RetainHistoryEvidence)
                {
                    historyEntries = RetainPublicationEvidence(owned, directory, temporary, request, currentRead, previousRead, inventory);
                    // Contextual rotation repeats these checks in its lease callback and again before replacing C.
                    if (_contextualPublication == null)
                    {
                        currentLength = CheckExpectedFile(directory, CurrentName, request.Current, budget);
                        previousLength = CheckExpectedFile(directory, PreviousName, request.PreviousNormal, budget);
                        temporaryLength = CheckExpectedFile(directory, temporary, request.Temporary, budget);
                    }
                }

                long repairHistoryBytes = 0;
                if (!request.RetainHistoryEvidence && (_contextualPublication != null || request.Mode == StoragePublishMode.Repair))
                {
                    var observation = CheckPublicationFileRoles(operation, request);
                    historyEntries = observation.PublicationEvidence.Count;
                    directory = ActiveDirectory(owned);
                    if (request.Mode == StoragePublishMode.Repair)
                    {
                        repairHistoryBytes = CheckRepairHistory(directory, request, observation, budget);
                    }
                }

                bool backupAfter = request.Mode == StoragePublishMode.Rotate || request.PreviousNormal.Exists;
                int newFiles = (budget.IsFileObserved(CurrentName) ? 0 : 1)
                    + (backupAfter && !budget.IsFileObserved(PreviousName) ? 1 : 0);
                int confirmationFiles = 1 + (backupAfter ? 1 : 0) + (request.Quarantine == null ? 0 : 1);
                // Read the expected files, enumerate them and the marker, and authenticate the lease on both sides.
                int confirmationEntries = 2 * confirmationFiles + 3;
                long confirmationBytes = (long)temporaryLength + quarantineLength
                    + (request.Mode == StoragePublishMode.Rotate ? currentLength : previousLength);
                if (request.Mode == StoragePublishMode.Create)
                {
                    // W6 rechecks C and enumerates C plus the marker after validating the candidate.
                    confirmationEntries += 3;
                    confirmationBytes += temporaryLength;
                }
                if (request.Mode == StoragePublishMode.Rotate)
                {
                    // W6 rereads C and B and enumerates C, B and the marker again. Both listings include history.
                    confirmationEntries += 5 + 2 * historyEntries;
                    confirmationBytes += (long)temporaryLength + currentLength;
                    if (request.RetainHistoryEvidence)
                    {
                        confirmationEntries += 2;
                        confirmationBytes += 2L * temporaryLength;
                    }
                }
                if (request.Mode == StoragePublishMode.Repair)
                {
                    // Read C/B/Q twice, enumerate twice, and reread every retained record on both passes.
                    confirmationEntries += 2 * confirmationFiles + 1 + 4 * historyEntries;
                    confirmationBytes = 2L * (confirmationBytes + repairHistoryBytes);
                }
                RequireBudget(budget.CheckRemaining(confirmationEntries, newFiles, confirmationBytes));
                return DispatchPublication(owned, request, guarantee, directory, temporary, quarantine,
                    confirmationEntries, newFiles, confirmationBytes);
            }, PublishField, publishing: _contextualPublication != null);
        }

        private StorageDirectoryContents CheckPublicationFileRoles(StorageOperation operation, StoragePublishRequest request, bool allowVerifiedCopy = false)
        {
            var observation = Observe(operation);
            if (!observation.IsValid)
            {
                throw new ObservationFailure(observation.Error);
            }

            if (request.Mode == StoragePublishMode.Create && observation.Value.PublicationEvidence.Count != 0)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageRecoveryEvidenceHeld", DirectoryField));
            }

            if (observation.Value.HasUnclassifiedEntries)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageUnclassifiedEntries", DirectoryField));
            }

            var temporary = StorageFileId.Temporary(operation.OperationId);
            var quarantine = request.Quarantine == null ? null : StorageFileId.Quarantine(operation.OperationId);
            foreach (var file in observation.Value.Files)
            {
                if (file.Role == StorageFileRole.RotationCopy)
                {
                    if (allowVerifiedCopy && file.Equals(request.RotationCopy))
                    {
                        continue;
                    }

                    throw new ObservationFailure(new FeatureDiagnostic("StorageRecoveryEvidenceHeld", DirectoryField));
                }

                if (file.Role != StorageFileRole.Current && file.Role != StorageFileRole.PreviousNormal
                    && !file.Equals(temporary) && !file.Equals(quarantine))
                {
                    throw new ObservationFailure(new FeatureDiagnostic("StorageObservationChanged", DirectoryField));
                }
            }

            return observation.Value;
        }

        private static void RequireOwnedQuarantine(FileLease lease, StorageFileState expected)
        {
            if (lease.QuarantineVersion != expected.Version)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageQuarantineOwnershipUnverified", QuarantineField));
            }
        }

        private static long CheckRepairHistory(string directory, StoragePublishRequest request, StorageDirectoryContents observation, StorageIoBudget budget)
        {
            if (!observation.MatchesPublicationEvidence(request.ExpectedRepairHistory))
            {
                throw EvidenceFailure("StorageObservationChanged");
            }

            long transferBytes = 0;
            foreach (var record in request.ExpectedRepairHistory)
            {
                var read = ReadEvidence(directory, record, budget);
                if (!read.State.Exists)
                {
                    throw EvidenceFailure("StorageVersionChanged");
                }
                transferBytes += read.Length;
            }
            return transferBytes;
        }

        private static int CheckExpectedFile(string directory, string name, StorageFileState expected, StorageIoBudget budget) =>
            ReadExpectedFile(directory, name, expected, budget).Length;

        private static StorageFileRead ReadExpectedFile(string directory, string name, StorageFileState expected, StorageIoBudget budget)
        {
            string field = "storage/" + name;
            string file = FindExistingFile(directory, name, budget, field);
            if ((file != null) != expected.Exists)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageVersionChanged", field));
            }

            if (file == null)
            {
                return StorageFileRead.Absent;
            }

            var observed = ReadBytes(file, budget, field);
            if (observed.State.Version != expected.Version)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StorageVersionChanged", field));
            }

            return observed;
        }

        private StorageMutationResult DispatchPublication(FileLease lease, StoragePublishRequest request, StorageGuarantees guarantee,
            string directory, string temporaryName, string quarantineName, int confirmationEntries, int newFiles, long confirmationBytes)
        {
            string temporary = Path.Combine(directory, temporaryName);
            string current = Path.Combine(directory, CurrentName);
            string backup = request.Mode == StoragePublishMode.Rotate ? Path.Combine(directory, PreviousName) : null;
            var evidence = request.ExpectedPublicationEvidence;

            // Once the native call begins, an error can leave different names or versions in place.
            // Do not allow this lease to re-submit or remove its temporary via the preparation path.
            lease.TemporaryVersion = null;
            bool mutationCheckPending = true;
            StorageFileRead originalCurrent = null;
            StorageFileState preparedCopy = null;
            bool copyPreparationStarted = false;
            bool currentChecked = false;
            bool currentConfirmed = false;
            bool backupChecked = false;
            try
            {
                if (_contextualPublication != null)
                {
                    string rotationCopyName = request.RotationCopy == null ? null : FileName(request.RotationCopy);
                    var context = new ProgressSaveFilePublicationContext(_root, directory, lease.Operation, request,
                        CurrentName, PreviousName, temporaryName, quarantineName, confirmationEntries, () =>
                        {
                            if (!Monitor.IsEntered(lease) || !lease.PublicationInProgress || !mutationCheckPending || !lease.Usable)
                            {
                                return InvalidLease().Diagnostic;
                            }

                            mutationCheckPending = false;
                            var diagnostic = CheckBeforeMutation(lease, request, temporaryName, confirmationEntries, newFiles,
                                confirmationBytes, out var currentRead);
                            if (diagnostic == null && rotationCopyName != null)
                            {
                                originalCurrent = currentRead;
                            }

                            return diagnostic;
                        }, rotationCopyName, () =>
                        {
                            if (!Monitor.IsEntered(lease) || !lease.PublicationInProgress || !lease.Usable || originalCurrent == null)
                            {
                                return FeatureValidationResult<StorageFileState>.Failure(InvalidLease().Diagnostic);
                            }

                            var source = originalCurrent;
                            originalCurrent = null;
                            copyPreparationStarted = true;
                            var prepared = PrepareRotationCopy(lease, rotationCopyName, source, confirmationEntries, newFiles, confirmationBytes);
                            preparedCopy = prepared.Value;
                            return prepared;
                        }, afterReplacement =>
                        {
                            if (!Monitor.IsEntered(lease) || !lease.PublicationInProgress || !lease.Usable
                                || preparedCopy == null || currentConfirmed || afterReplacement != currentChecked)
                            {
                                return InvalidLease().Diagnostic;
                            }

                            var diagnostic = CheckRotationCurrent(lease, request, temporaryName, rotationCopyName, preparedCopy,
                                afterReplacement, confirmationEntries, newFiles, confirmationBytes);
                            currentChecked = diagnostic == null && !afterReplacement;
                            currentConfirmed = diagnostic == null && afterReplacement;
                            if (diagnostic != null)
                            {
                                preparedCopy = null;
                            }

                            return diagnostic;
                        }, afterReplacement =>
                        {
                            if (!Monitor.IsEntered(lease) || !lease.PublicationInProgress || !lease.Usable
                                || preparedCopy == null || !currentConfirmed
                                || afterReplacement != backupChecked)
                            {
                                return InvalidLease().Diagnostic;
                            }

                            var diagnostic = CheckRotationBackup(lease, request, temporaryName, rotationCopyName, preparedCopy,
                                afterReplacement, confirmationEntries, newFiles, confirmationBytes);
                            backupChecked = diagnostic == null && !afterReplacement;
                            if (afterReplacement || diagnostic != null)
                            {
                                preparedCopy = null;
                            }

                            return diagnostic;
                        }, publicationEvidenceName: evidence == null ? null : EvidenceName(evidence));
                    var result = _contextualPublication.Publish(context);
                    if (result != null && result.Status == StorageMutationStatus.NotApplied && request.Mode != StoragePublishMode.Repair
                        && !copyPreparationStarted && evidence == null)
                    {
                        // A definitive rejection before rotation evidence preparation leaves T eligible for cleanup.
                        lease.TemporaryVersion = request.Temporary.Version;
                    }

                    return result ?? StorageMutationResult.OutcomeUnknown(
                        new FeatureDiagnostic("StoragePublicationUnknown", PublishField, details: "MissingPortResult"));
                }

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
            catch (Exception error) when (_contextualPublication != null || IsStorageError(error) || error is Win32Exception ||
                error is DllNotFoundException || error is EntryPointNotFoundException || error is BadImageFormatException)
            {
                string details = error is Win32Exception native ? native.NativeErrorCode.ToString(CultureInfo.InvariantCulture) : error.GetType().Name;
                return StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StoragePublicationUnknown", PublishField, details: details));
            }
            finally
            {
                mutationCheckPending = false;
                originalCurrent = null;
                preparedCopy = null;
            }
        }

        private FeatureDiagnostic CheckBeforeMutation(FileLease lease, StoragePublishRequest request, string temporaryName,
            int confirmationEntries, int newFiles, long confirmationBytes, out StorageFileRead current)
        {
            current = null;
            try
            {
                string directory = ActiveDirectory(lease);
                var budget = lease.Operation.Budget;
                var observation = CheckPublicationFileRoles(lease.Operation, request);
                if (request.Mode == StoragePublishMode.Repair)
                {
                    CheckRepairHistory(directory, request, observation, budget);
                    if (request.Quarantine != null)
                    {
                        RequireOwnedQuarantine(lease, request.Quarantine);
                        CheckExpectedFile(directory, FileName(StorageFileId.Quarantine(lease.Operation.OperationId)), request.Quarantine, budget);
                    }
                }
                current = ReadExpectedFile(directory, CurrentName, request.Current, budget);
                CheckExpectedFile(directory, PreviousName, request.PreviousNormal, budget);
                var temporary = ReadExpectedFile(directory, temporaryName, request.Temporary, budget);
                if (request.RetainHistoryEvidence)
                {
                    CheckRetainedPublicationEvidence(directory, request.ExpectedPublicationEvidence, temporary, budget);
                }

                return budget.CheckRemaining(confirmationEntries, newFiles, confirmationBytes);
            }
            catch (ObservationFailure error)
            {
                return error.Diagnostic;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                return Diagnostic("StoragePreparationFailed", PublishField, error);
            }
        }

        private FeatureValidationResult<StorageFileState> PrepareRotationCopy(FileLease lease, string name, StorageFileRead original,
            int confirmationEntries, int newFiles, long confirmationBytes)
        {
            return ObserveFiles(() =>
            {
                string directory = ActiveDirectory(lease);
                var budget = lease.Operation.Budget;
                if (FindExistingFile(directory, name, budget, RotationCopyField) != null)
                {
                    throw new ObservationFailure(new FeatureDiagnostic("StorageRotationCopyExists", RotationCopyField));
                }

                // Account for the copy write and readback, native inspection, and the reserved W6 work.
                RequireBudget(budget.CheckRemaining(confirmationEntries + 2, newFiles + 1, confirmationBytes + 2L * original.Length));
                RequireBudget(budget.ObserveFile(name));
                string path = Path.Combine(directory, name);
                byte[] bytes = original.CopyBytes();
                var written = WriteEvidenceFile(budget, path, bytes, RotationCopyField, "StorageRotationCopy");
                if (written.Status != StorageMutationStatus.Applied)
                {
                    throw new ObservationFailure(written.Diagnostic);
                }

                string copy = FindExistingFile(directory, name, budget, RotationCopyField);
                var read = copy == null ? StorageFileRead.Absent : ReadBytes(copy, budget, RotationCopyField);
                if (!read.State.Exists || read.State.Version != original.State.Version || !bytes.SequenceEqual(read.CopyBytes()))
                {
                    throw new ObservationFailure(new FeatureDiagnostic("StorageRotationCopyMismatch", RotationCopyField));
                }

                return read.State;
            }, "StorageRotationCopyPreparationFailed", RotationCopyField);
        }

        private FeatureDiagnostic CheckRotationCurrent(FileLease lease, StoragePublishRequest request, string temporaryName,
            string copyName, StorageFileState copy, bool afterReplacement, int confirmationEntries, int newFiles, long confirmationBytes)
        {
            var checkedSlot = ObserveFiles(() =>
            {
                string directory = ActiveDirectory(lease);
                var budget = lease.Operation.Budget;
                if (afterReplacement)
                {
                    CheckExpectedFile(directory, CurrentName, request.Temporary, budget);
                    CheckExpectedFile(directory, temporaryName, StorageFileState.Absent, budget);
                    return copy;
                }

                CheckPublicationFileRoles(lease.Operation, request, allowVerifiedCopy: true);
                CheckExpectedFile(directory, CurrentName, request.Current, budget);
                int previousLength = CheckExpectedFile(directory, PreviousName, request.PreviousNormal, budget);
                var temporary = ReadExpectedFile(directory, temporaryName, request.Temporary, budget);
                int copyLength = CheckExpectedFile(directory, copyName, copy, budget);
                if (request.RetainHistoryEvidence)
                {
                    CheckRetainedPublicationEvidence(directory, request.ExpectedPublicationEvidence, temporary, budget);
                }
                // Preserve W6 capacity plus the native identity checks and the post-rename reread.
                // An absent B can use the link path, which inspects both names twice before unlinking.
                int backupEntries = request.PreviousNormal.Exists ? 12 : 16;
                int evidenceChecks = request.RetainHistoryEvidence ? 1 : 0;
                long backupBytes = (long)temporary.Length + previousLength + 2L * copyLength;
                RequireBudget(budget.CheckRemaining(confirmationEntries + 8 + backupEntries + evidenceChecks, newFiles,
                    confirmationBytes + temporary.Length + backupBytes));
                return copy;
            }, "StoragePreparationFailed", PublishField);
            return checkedSlot.Error;
        }

        private FeatureDiagnostic CheckRotationBackup(FileLease lease, StoragePublishRequest request, string temporaryName,
            string copyName, StorageFileState copy, bool afterReplacement, int confirmationEntries, int newFiles, long confirmationBytes)
        {
            var checkedSlot = ObserveFiles(() =>
            {
                string directory = ActiveDirectory(lease);
                var budget = lease.Operation.Budget;
                if (afterReplacement)
                {
                    CheckExpectedFile(directory, PreviousName, copy, budget);
                    CheckExpectedFile(directory, copyName, StorageFileState.Absent, budget);
                    return copy;
                }

                CheckExpectedFile(directory, CurrentName, request.Temporary, budget);
                CheckExpectedFile(directory, temporaryName, StorageFileState.Absent, budget);
                CheckExpectedFile(directory, PreviousName, request.PreviousNormal, budget);
                int copyLength = CheckExpectedFile(directory, copyName, copy, budget);
                int backupEntries = request.PreviousNormal.Exists ? 8 : 12;
                RequireBudget(budget.CheckRemaining(confirmationEntries + backupEntries, newFiles, confirmationBytes + copyLength));
                return copy;
            }, "StoragePreparationFailed", PublishField);
            return checkedSlot.Error;
        }
    }
}
