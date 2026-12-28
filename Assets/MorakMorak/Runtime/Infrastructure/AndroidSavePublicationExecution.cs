using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    internal sealed class AndroidSavePublicationExecution
    {
        private readonly IAndroidSaveFileOperations _files;
        private readonly AndroidSaveDirectory _directory;
        private bool _namesChanged;
        private bool _directorySynced;
        private StorageMutationResult _failure;
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
        private int _completedDirectorySyncs;
#endif

        internal AndroidSavePublicationExecution(IAndroidSaveFileOperations files, AndroidSaveDirectory directory,
            ProgressSaveFilePublicationContext context, AndroidSavePathSupport support)
        {
            _files = files;
            _directory = directory;
            Context = context;
            Support = support;
        }

        internal ProgressSaveFilePublicationContext Context { get; }
        internal AndroidSavePathSupport Support { get; }

        // A successful step returns null. A failed step stops further native mutations on this execution.
        internal StorageMutationResult RenameNoReplace(string source, string destination) =>
            Change(source, destination, "RenameNoReplace", _files.RenameNoReplace, Support.NoReplaceError,
                noReplace: true, invalidFlagIsUnsupported: true);

        internal StorageMutationResult Rename(string source, string destination) =>
            Change(source, destination, "Rename", _files.Rename, Support.RenameError, noReplace: false);

        internal StorageMutationResult Link(string source, string destination) =>
            Change(source, destination, "Link", _files.Link, Support.LinkAndUnlinkError, noReplace: true);

        internal StorageMutationResult CreateWithHardLink()
        {
            string temporary = Context.TemporaryName;
            string current = Context.CurrentName;
            // Inspect T before linking and both names before and after syncing C.
            const int IdentityChecks = 5;
            var budget = Context.Operation.Budget.CheckRemaining(Context.ConfirmationEntries + IdentityChecks, 0, 0);
            if (budget != null)
            {
                return Reject(budget);
            }

            return ReadLinkIdentity(temporary, out var original) ?? LinkAndRemoveSource(temporary, current, original);
        }

        private StorageMutationResult LinkAndRemoveSource(string source, string destination, AndroidSaveEntry original,
            Func<StorageMutationResult> checkBeforeUnlink = null)
        {
            return Link(source, destination)
                ?? VerifyLinks(source, destination, original)
                ?? SyncDirectory()
                ?? VerifyLinks(source, destination, original)
                ?? (checkBeforeUnlink == null ? null : checkBeforeUnlink())
                ?? Unlink(source);
        }

        internal StorageMutationResult PublishRepairMissingCurrent()
        {
            string temporary = Context.TemporaryName;
            string current = Context.CurrentName;
            string backup = Context.PreviousNormalName;
            bool useLink = Support.NoReplaceError != 0;
            // Inspect T and B first, and C, B and the absence of T after publishing. The link
            // path also checks both links twice and B again before removing the temporary name.
            int identityChecks = useLink ? 10 : 5;
            var budget = Context.Operation.Budget.CheckRemaining(Context.ConfirmationEntries + identityChecks, 0, 0);
            if (budget != null)
            {
                return Reject(budget);
            }

            return InspectExpectedFile(temporary, exists: true, out var staged)
                ?? InspectExpectedFile(backup, exists: true, out var originalBackup)
                ?? (useLink ? LinkAndRemoveSource(temporary, current, staged, () => CheckPublishedBackup(backup, originalBackup))
                    : RenameNoReplace(temporary, current))
                ?? SyncDirectory()
                ?? CheckFileIdentity(current, staged, "StoragePublishedCurrentMismatch", "storage.current")
                ?? CheckPublishedBackup(backup, originalBackup)
                ?? InspectExpectedFile(temporary, exists: false, out _);
        }

        internal StorageMutationResult PublishRepairOccupiedCurrent(Func<StorageMutationResult> checkBeforeMutation)
        {
            string temporary = Context.TemporaryName;
            string current = Context.CurrentName;
            string backup = Context.PreviousNormalName;
            string quarantine = Context.QuarantineName;
            // Read four names on each side of the managed version check and again after replacement.
            const int FilesPerPass = 4;
            var budget = Context.Operation.Budget;
            var diagnostic = budget.CheckRemaining(Context.ConfirmationEntries + 3 * FilesPerPass, 0, 0);
            if (diagnostic != null) { return Reject(diagnostic); }

            AndroidSaveEntry originalBackup = default;
            AndroidSaveEntry originalQuarantine = default;
            AndroidSaveEntry staged = default;
            var failure = InspectExpectedFile(current, exists: true, out var damaged)
                ?? InspectExpectedFile(backup, exists: true, out originalBackup)
                ?? InspectExpectedFile(quarantine, exists: true, out originalQuarantine)
                ?? InspectExpectedFile(temporary, exists: true, out staged);
            if (failure != null) { return failure; }

            // Inspection already requires the same device and mount for all four entries.
            var inodes = new HashSet<ulong> { damaged.Inode, originalBackup.Inode, originalQuarantine.Inode, staged.Inode };
            if (inodes.Count != 4)
            {
                return Reject(new FeatureDiagnostic("StorageRepairFileIdentityConflict", "storage.directory"));
            }

            failure = checkBeforeMutation();
            if (failure != null) { return failure; }
            diagnostic = budget.CheckRemaining(Context.ConfirmationEntries + 2 * FilesPerPass, 0, 0);
            if (diagnostic != null) { return Reject(diagnostic); }

            return CheckFileIdentity(current, damaged, "StorageVersionChanged", "storage.current")
                ?? CheckFileIdentity(backup, originalBackup, "StorageVersionChanged", "storage.previousNormal")
                ?? CheckFileIdentity(quarantine, originalQuarantine, "StorageVersionChanged", "storage.quarantine")
                ?? CheckFileIdentity(temporary, staged, "StorageVersionChanged", "storage.temporary")
                ?? Rename(temporary, current)
                ?? SyncDirectory()
                ?? CheckFileIdentity(current, staged, "StoragePublishedCurrentMismatch", "storage.current")
                ?? CheckPublishedBackup(backup, originalBackup)
                ?? CheckFileIdentity(quarantine, originalQuarantine, "StorageQuarantineMismatch", "storage.quarantine")
                ?? InspectExpectedFile(temporary, exists: false, out _);
        }

        private StorageMutationResult CheckPublishedBackup(string backup, AndroidSaveEntry original) =>
            CheckFileIdentity(backup, original, "StoragePublishedBackupMismatch", "storage.previousNormal");

        private StorageMutationResult CheckFileIdentity(string name, AndroidSaveEntry original, string code, string field)
        {
            return InspectExpectedFile(name, exists: true, out var published)
                ?? (original.SameFile(published) ? null : RecordIdentityFailure(new FeatureDiagnostic(code, field)));
        }

        internal StorageMutationResult ReplaceRotationCurrent()
        {
            string evidence = Context.Request.RetainHistoryEvidence ? Context.PublicationEvidenceName : null;
            AndroidSaveEntry retained = default;
            if (Context.Request.RetainHistoryEvidence)
            {
                if (evidence == null)
                {
                    return Reject(new FeatureDiagnostic("StorageVersionChanged", "storage.publicationEvidence"));
                }

                var budget = Context.Operation.Budget.CheckRemaining(Context.ConfirmationEntries + 2, 0, 0);
                if (budget != null) { return Reject(budget); }

                // The record and the rotation copy have been closed. Include both names in this slot sync.
                var inspection = InspectExpectedFile(evidence, exists: true, out retained);
                if (inspection != null) { return inspection; }
            }

            var result = SyncDirectory() ?? CheckRotationCurrent(afterReplacement: false);
            if (result != null)
            {
                return result;
            }

            return InspectExpectedFile(Context.CurrentName, exists: true, out _)
                ?? InspectExpectedFile(Context.PreviousNormalName, Context.Request.PreviousNormal.Exists, out _)
                ?? InspectExpectedFile(Context.RotationCopyName, exists: true, out _)
                ?? (evidence == null ? null : CheckFileIdentity(evidence, retained, "StorageVersionChanged", "storage.publicationEvidence"))
                ?? InspectAndReplaceRotationCurrent(evidence == null ? (AndroidSaveEntry?)null : retained);
        }

        internal StorageMutationResult PublishRotationBackup()
        {
            var result = CheckRotationBackup(afterReplacement: false)
                ?? InspectExpectedFile(Context.CurrentName, exists: true, out _)
                ?? InspectExpectedFile(Context.TemporaryName, exists: false, out _)
                ?? InspectExpectedFile(Context.PreviousNormalName, Context.Request.PreviousNormal.Exists, out _);
            if (result != null)
            {
                return result;
            }

            string copy = Context.RotationCopyName;
            string backup = Context.PreviousNormalName;
            result = InspectExpectedFile(copy, exists: true, out var original)
                ?? PublishRotationBackupName(copy, backup, original)
                ?? SyncDirectory();
            if (result != null)
            {
                if (result.Status == StorageMutationStatus.PartiallyApplied)
                {
                    // Even a definitive refusal to change B leaves a completed C replacement.
                    _failure = StorageMutationResult.OutcomeUnknown(result.Diagnostic);
                    return _failure;
                }

                return result;
            }

            result = InspectExpectedFile(backup, exists: true, out var published);
            if (result != null)
            {
                return result;
            }
            if (!original.SameFile(published))
            {
                return RecordIdentityFailure(new FeatureDiagnostic("StoragePublishedBackupMismatch", "storage.previousNormal"));
            }

            return InspectExpectedFile(copy, exists: false, out _) ?? CheckRotationBackup(afterReplacement: true);
        }

        private StorageMutationResult PublishRotationBackupName(string copy, string backup, AndroidSaveEntry original)
        {
            if (Context.Request.PreviousNormal.Exists)
            {
                return Rename(copy, backup);
            }

            return Support.NoReplaceError == 0 ? RenameNoReplace(copy, backup) : LinkAndRemoveSource(copy, backup, original);
        }

        private StorageMutationResult InspectAndReplaceRotationCurrent(AndroidSaveEntry? retained)
        {
            string temporary = Context.TemporaryName;
            string current = Context.CurrentName;
            var result = InspectExpectedFile(temporary, exists: true, out var staged)
                ?? (retained.HasValue && retained.Value.SameFile(staged)
                    ? RecordIdentityFailure(new FeatureDiagnostic("StoragePublicationEvidenceIdentityConflict", "storage.publicationEvidence")) : null)
                ?? Rename(temporary, current)
                ?? SyncDirectory();
            if (result != null)
            {
                return result;
            }

            result = InspectExpectedFile(current, exists: true, out var published);
            if (result != null)
            {
                return result;
            }
            if (!staged.SameFile(published))
            {
                return RecordIdentityFailure(new FeatureDiagnostic("StoragePublishedCurrentMismatch", "storage.current"));
            }

            return InspectExpectedFile(temporary, exists: false, out _) ?? CheckRotationCurrent(afterReplacement: true);
        }

        private StorageMutationResult CheckRotationCurrent(bool afterReplacement)
        {
            return CheckRotationPhase(Context.CheckRotationCurrent, afterReplacement);
        }

        private StorageMutationResult CheckRotationBackup(bool afterReplacement)
        {
            return CheckRotationPhase(Context.CheckRotationBackup, afterReplacement);
        }

        private StorageMutationResult CheckRotationPhase(Func<bool, FeatureDiagnostic> check, bool afterReplacement)
        {
            var diagnostic = check == null ? new FeatureDiagnostic("StorageRotationCopyOwnershipUnverified", "storage.rotationCopy")
                : check(afterReplacement);
            if (diagnostic != null)
            {
                return RecordIdentityFailure(diagnostic);
            }

            int error = _directory.CheckTarget(Context.RootDirectory, Context.OwnerDirectory);
            return error == 0 ? null : RecordIdentityFailure(
                AndroidProgressSavePublication.Failure("StorageLeaseUnavailable", "OpenDirectory", error));
        }

        private StorageMutationResult InspectExpectedFile(string name, bool exists, out AndroidSaveEntry entry)
        {
            entry = default;
            var budget = Context.Operation.Budget.ExamineDirectoryEntry();
            if (budget != null)
            {
                return RecordIdentityFailure(budget);
            }

            int error = _directory.InspectFile(name, out entry);
            return error == (exists ? 0 : AndroidSaveErrno.Missing) ? null : RecordIdentityFailure(
                AndroidProgressSavePublication.Failure("StorageVersionChanged", name, error));
        }

        internal StorageMutationResult Unlink(string name)
        {
            if (_failure != null)
            {
                return _failure;
            }

            if (!AndroidSaveDirectory.IsName(name))
            {
                return Reject(AndroidProgressSavePublication.Failure("StoragePublicationRejected", "Unlink", AndroidSaveErrno.Invalid));
            }

            int error = _files.Unlink(_directory.Target, name);
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            if (error == 0 && (name == Context.TemporaryName || name == Context.RotationCopyName))
            {
                ObserveNameChange(AndroidSaveVerification.AfterSourceRemoval, "Unlink", name);
            }
#endif
            return ChangedOrUnknown("Unlink", error);
        }

        internal StorageMutationResult SyncDirectory()
        {
            if (_failure != null)
            {
                return _failure;
            }

            int error = _directory.SyncTree();
            if (error == 0)
            {
                _directorySynced = true;
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
                _completedDirectorySyncs++;
#endif
            }
            else
            {
                var diagnostic = AndroidProgressSavePublication.Failure("StorageDirectorySyncFailed", "DirectorySync", error);
                _failure = _namesChanged ? StorageMutationResult.OutcomeUnknown(diagnostic) : StorageMutationResult.NotApplied(diagnostic);
            }

            return _failure;
        }

        internal StorageMutationResult Finish(StorageMutationResult result)
        {
            if (_failure != null)
            {
                return _failure;
            }

            if (result == null)
            {
                return StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StoragePublicationUnknown", "storage.publish",
                    details: "MissingModeResult"));
            }

            switch (result.Status)
            {
                case StorageMutationStatus.NotApplied:
                    return _namesChanged ? StorageMutationResult.OutcomeUnknown(result.Diagnostic) : result;
                case StorageMutationStatus.PartiallyApplied:
                    return StorageMutationResult.PartiallyApplied(result.Diagnostic);
                case StorageMutationStatus.OutcomeUnknown:
                    return StorageMutationResult.OutcomeUnknown(result.Diagnostic);
                case StorageMutationStatus.Applied:
                    // Only this boundary reports the final sync and the completed mode's guarantee.
                    var required = Context.Request.RequiredPublicationGuarantee;
                    if (!_namesChanged || (result.ObservedGuarantees & required) != required)
                    {
                        return StorageMutationResult.OutcomeUnknown(
                            new FeatureDiagnostic("StoragePublicationGuaranteeUnverified", "storage.publish"));
                    }

                    return (_directorySynced ? null : SyncDirectory()) ?? StorageMutationResult.Applied(
                        required | StorageGuarantees.DirectorySync);
                default:
                    return StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StoragePublicationUnknown", "storage.publish"));
            }
        }

        private StorageMutationResult VerifyLinks(string temporary, string current, AndroidSaveEntry original)
        {
            var error = ReadLinkIdentity(temporary, out var staged);
            if (error != null)
            {
                return error;
            }

            error = ReadLinkIdentity(current, out var published);
            return error ?? (original.SameFile(staged) && original.SameFile(published) ? null
                : RecordIdentityFailure(new FeatureDiagnostic("StorageLinkIdentityUnverified", "storage.publish")));
        }

        private StorageMutationResult ReadLinkIdentity(string name, out AndroidSaveEntry entry)
        {
            entry = default;
            var budget = Context.Operation.Budget.ExamineDirectoryEntry();
            if (budget != null)
            {
                return RecordIdentityFailure(budget);
            }

            int error = _directory.InspectFile(name, out entry);
            return error == 0 ? null : RecordIdentityFailure(
                AndroidProgressSavePublication.Failure("StorageLinkIdentityUnverified", name, error));
        }

        private StorageMutationResult RecordIdentityFailure(FeatureDiagnostic diagnostic)
        {
            _failure = _namesChanged ? StorageMutationResult.OutcomeUnknown(diagnostic) : StorageMutationResult.NotApplied(diagnostic);
            return _failure;
        }

        private StorageMutationResult Change(string source, string destination, string phase, Func<int, string, string, int> change,
            int supportError, bool noReplace, bool invalidFlagIsUnsupported = false)
        {
            if (_failure != null)
            {
                return _failure;
            }

            if (!AndroidSaveDirectory.IsName(source) || !AndroidSaveDirectory.IsName(destination) || source == destination)
            {
                return Reject(AndroidProgressSavePublication.Failure("StoragePublicationRejected", phase, AndroidSaveErrno.Invalid));
            }
            if (supportError != 0)
            {
                return Reject(AndroidProgressSavePublication.Failure("StorageCapabilityUnavailable", phase, supportError));
            }

            int error = change(_directory.Target, source, destination);
            if (noReplace && error == AndroidSaveErrno.Exists)
            {
                return Reject(AndroidProgressSavePublication.Failure("StoragePublicationConflict", phase, error));
            }
            if (error == AndroidSaveErrno.NoSystemCall || error == AndroidSaveErrno.NotSupported || error == AndroidSaveErrno.CrossDevice
                || (invalidFlagIsUnsupported && error == AndroidSaveErrno.Invalid))
            {
                return Reject(AndroidProgressSavePublication.Failure("StorageCapabilityUnavailable", phase, error));
            }

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            if (error == 0 && destination == Context.CurrentName)
            {
                ObserveNameChange(AndroidSaveVerification.AfterCurrentName, phase, destination);
            }
            else if (error == 0 && destination == Context.PreviousNormalName)
            {
                ObserveNameChange(AndroidSaveVerification.AfterBackupName, phase, destination);
            }
#endif
            return ChangedOrUnknown(phase, error);
        }

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
        private void ObserveNameChange(string point, string operation, string name)
        {
            AndroidSaveVerification.StopAt(Context.Request, point,
                $"native={operation} name={name} result=0 completedDirectorySyncs={_completedDirectorySyncs} nextSync=not-entered");
        }
#endif

        private StorageMutationResult ChangedOrUnknown(string phase, int error)
        {
            if (error == 0)
            {
                _namesChanged = true;
                _directorySynced = false;
            }
            else
            {
                _failure = StorageMutationResult.OutcomeUnknown(
                    AndroidProgressSavePublication.Failure("StoragePublicationUnknown", phase, error));
            }

            return _failure;
        }

        private StorageMutationResult Reject(FeatureDiagnostic diagnostic)
        {
            _failure = _namesChanged ? StorageMutationResult.PartiallyApplied(diagnostic) : StorageMutationResult.NotApplied(diagnostic);
            return _failure;
        }
    }
}
