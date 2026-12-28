using System;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    [Flags]
    internal enum AndroidSavePublicationModes
    {
        None = 0,
        Create = 1,
        Rotate = 2,
        RepairMissing = 4,
        RepairOccupied = 8
    }

    internal interface IAndroidSavePublicationModes
    {
        AndroidSavePublicationModes ImplementedModes { get; }

        // Runs synchronously under the store's lease and returns after the first failure.
        StorageMutationResult Publish(AndroidSavePublicationExecution execution);
    }

    public sealed class AndroidProgressSavePublication : IContextualProgressSaveFilePublication, IContextualProgressSaveRepairCapabilities
    {
        private const string PublishField = "storage.publish";
        private readonly IAndroidSaveFileOperations _files;
        private readonly AndroidSavePathProbe _probe;
        private readonly IAndroidSavePublicationModes _modes;
        private readonly Action<string> _reportCapabilityFailure;

        internal AndroidProgressSavePublication(IAndroidSaveFileOperations files) : this(files, new DefaultModes()) { }

        internal AndroidProgressSavePublication(IAndroidSaveFileOperations files, IAndroidSavePublicationModes modes,
            Action<string> reportCapabilityFailure = null)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _probe = new AndroidSavePathProbe(files);
            _modes = modes;
            _reportCapabilityFailure = reportCapabilityFailure;
        }

        // A null result means the platform or ABI is outside the native factory's scope.
        public static AndroidProgressSavePublication CreateForPlayer(int apiLevel, Action<string> reportCapabilityFailure = null)
        {
            var files = AndroidSaveFileOperations.CreateForPlayer(apiLevel);
            return files == null ? null : new AndroidProgressSavePublication(files, new DefaultModes(), reportCapabilityFailure);
        }

        public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory)
        {
            var supported = ProbeModes(rootDirectory, ownerDirectory, ImplementedModes);
            if (supported == AndroidSavePublicationModes.None)
            {
                return StorageGuarantees.None;
            }

            var guarantees = StorageGuarantees.DirectorySync;
            if ((supported & AndroidSavePublicationModes.Create) != 0)
            {
                guarantees |= StorageGuarantees.AtomicCreate;
            }
            if ((supported & AndroidSavePublicationModes.Rotate) != 0)
            {
                guarantees |= StorageGuarantees.AtomicReplaceWithBackup;
            }
            if ((supported & AndroidSavePublicationModes.RepairOccupied) != 0)
            {
                guarantees |= StorageGuarantees.AtomicRepairPreservingBackup;
            }
            return guarantees;
        }

        public StorageGuarantees GetRepairCapabilities(string rootDirectory, string ownerDirectory, bool hasCurrent)
        {
            var mode = hasCurrent ? AndroidSavePublicationModes.RepairOccupied : AndroidSavePublicationModes.RepairMissing;
            return ProbeModes(rootDirectory, ownerDirectory, ImplementedModes & mode) == mode
                ? StorageGuarantees.DirectorySync | (hasCurrent ? StorageGuarantees.AtomicRepairPreservingBackup : StorageGuarantees.AtomicCreate)
                : StorageGuarantees.None;
        }

        private AndroidSavePublicationModes ProbeModes(string rootDirectory, string ownerDirectory, AndroidSavePublicationModes implemented)
        {
            if (implemented == AndroidSavePublicationModes.None) { return AndroidSavePublicationModes.None; }
            try
            {
                var support = _probe.Check(rootDirectory, ownerDirectory);
                var supported = SupportedModes(implemented, support);
                if (_reportCapabilityFailure != null && (implemented & AndroidSavePublicationModes.Create) != 0
                    && (supported & AndroidSavePublicationModes.Create) == 0)
                {
                    _reportCapabilityFailure($"required=AtomicCreate supported={supported} phase={support.PathPhase ?? "PublicationOperations"}"
                        + $" pathErrno={support.PathError} renameErrno={support.RenameError}"
                        + $" noReplaceErrno={support.NoReplaceError} linkErrno={support.LinkAndUnlinkError}");
                }
                return supported;
            }
            catch (Exception error) when (IsNativeUnavailable(error))
            {
                if (_reportCapabilityFailure != null)
                {
                    _reportCapabilityFailure("phase=NativeAvailability error=" + error.GetType().Name);
                }
                return AndroidSavePublicationModes.None;
            }
        }

        public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var mode = RequestedMode(context.Request);
            var owner = context.Operation.Owner;
            string expectedDirectory = context.RootDirectory + "/saves/" + owner.GameId + "/" + owner.SlotId;
            if (!string.Equals(context.OwnerDirectory, expectedDirectory, StringComparison.Ordinal))
            {
                return StorageMutationResult.NotApplied(Failure("StorageCapabilityUnavailable", "OwnerDirectory", AndroidSaveErrno.Invalid));
            }

            var implemented = ImplementedModes;
            if ((implemented & mode) == 0)
            {
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageCapabilityUnavailable", PublishField,
                    details: mode.ToString()));
            }

            AndroidSaveDirectory directory;
            AndroidSavePathSupport support;
            try
            {
                support = _probe.Check(context.RootDirectory, context.OwnerDirectory);
                if ((SupportedModes(implemented, support) & mode) == 0)
                {
                    return StorageMutationResult.NotApplied(Failure("StorageCapabilityUnavailable", mode.ToString(),
                        support.PathError != 0 ? support.PathError : OperationError(mode, support)));
                }

                int error = AndroidSaveDirectory.Open(_files, context.RootDirectory, context.OwnerDirectory,
                    allowMissing: false, out directory);
                if (error != 0)
                {
                    return StorageMutationResult.NotApplied(Failure("StorageCapabilityUnavailable", "OpenDirectory", error));
                }
            }
            catch (Exception error) when (IsNativeUnavailable(error))
            {
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageCapabilityUnavailable", PublishField,
                    details: error.GetType().Name));
            }

            var execution = new AndroidSavePublicationExecution(_files, directory, context, support);
            StorageMutationResult result;
            int closeError;
            try
            {
                result = execution.SyncDirectory();
                if (result == null)
                {
                    result = mode == AndroidSavePublicationModes.RepairOccupied
                        ? execution.PublishRepairOccupiedCurrent(() => CheckBeforeMutation(context, directory))
                        : CheckBeforeMutation(context, directory) ?? CheckEntries(context, directory);
                }
                if (result == null && mode == AndroidSavePublicationModes.Rotate)
                {
                    result = PrepareRotationCopy(context, directory) ?? execution.ReplaceRotationCurrent();
                }

                if (result == null)
                {
                    StorageMutationResult published;
                    switch (mode)
                    {
                        case AndroidSavePublicationModes.Rotate:
                            published = execution.PublishRotationBackup() ?? StorageMutationResult.Applied(StorageGuarantees.AtomicReplaceWithBackup);
                            break;
                        case AndroidSavePublicationModes.RepairMissing:
                            published = execution.PublishRepairMissingCurrent() ?? StorageMutationResult.Applied(StorageGuarantees.AtomicCreate);
                            break;
                        case AndroidSavePublicationModes.RepairOccupied:
                            published = StorageMutationResult.Applied(StorageGuarantees.AtomicRepairPreservingBackup);
                            break;
                        default:
                            published = _modes.Publish(execution);
                            break;
                    }
                    result = execution.Finish(published);
                }
            }
            finally
            {
                closeError = directory.Close();
            }

            if (closeError != 0 && result.Status == StorageMutationStatus.Applied)
            {
                return StorageMutationResult.OutcomeUnknown(Failure("StoragePublicationCloseFailed", "CloseDirectory", closeError),
                    StorageGuarantees.DirectorySync);
            }

            return result;
        }

        internal static FeatureDiagnostic Failure(string code, string phase, int error) =>
            new FeatureDiagnostic(code, PublishField, details: phase + "/" + error.ToString(CultureInfo.InvariantCulture));

        private AndroidSavePublicationModes ImplementedModes => _modes == null ? AndroidSavePublicationModes.None : _modes.ImplementedModes;

        private static AndroidSavePublicationModes SupportedModes(AndroidSavePublicationModes implemented, AndroidSavePathSupport support)
        {
            if (support.PathError != 0)
            {
                return AndroidSavePublicationModes.None;
            }

            var supported = AndroidSavePublicationModes.None;
            bool canCreateName = support.NoReplaceError == 0 || (support.RenameNoReplaceUnsupported && support.LinkAndUnlinkError == 0);
            if (canCreateName)
            {
                supported |= AndroidSavePublicationModes.Create | AndroidSavePublicationModes.RepairMissing;
                if (support.RenameError == 0)
                {
                    supported |= AndroidSavePublicationModes.Rotate;
                }
            }
            if (support.RenameError == 0)
            {
                supported |= AndroidSavePublicationModes.RepairOccupied;
            }

            return supported & implemented;
        }

        private static AndroidSavePublicationModes RequestedMode(StoragePublishRequest request)
        {
            switch (request.Mode)
            {
                case StoragePublishMode.Create:
                    return AndroidSavePublicationModes.Create;
                case StoragePublishMode.Rotate:
                    return AndroidSavePublicationModes.Rotate;
                default:
                    return request.Current.Exists ? AndroidSavePublicationModes.RepairOccupied : AndroidSavePublicationModes.RepairMissing;
            }
        }

        private static int OperationError(AndroidSavePublicationModes mode, AndroidSavePathSupport support)
        {
            if ((mode == AndroidSavePublicationModes.Rotate || mode == AndroidSavePublicationModes.RepairOccupied) && support.RenameError != 0)
            {
                return support.RenameError;
            }
            if (mode != AndroidSavePublicationModes.RepairOccupied && !support.RenameNoReplaceUnsupported)
            {
                return support.NoReplaceError;
            }

            return support.LinkAndUnlinkError;
        }

        private static StorageMutationResult CheckBeforeMutation(ProgressSaveFilePublicationContext context, AndroidSaveDirectory directory)
        {
            var check = context.CheckBeforeMutation;
            var diagnostic = check == null ? new FeatureDiagnostic("StorageLeaseNotOwned", "storage.lease") : check();
            if (diagnostic != null)
            {
                return StorageMutationResult.NotApplied(diagnostic);
            }

            return CheckTarget(context, directory);
        }

        private static StorageMutationResult PrepareRotationCopy(ProgressSaveFilePublicationContext context, AndroidSaveDirectory directory)
        {
            var prepare = context.PrepareRotationCopy;
            if (prepare == null)
            {
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageRotationCopyOwnershipUnverified", PublishField));
            }

            var prepared = prepare();
            if (!prepared.IsValid)
            {
                return StorageMutationResult.NotApplied(prepared.Error);
            }
            if (!prepared.Value.Exists || prepared.Value.Version != context.Request.Current.Version)
            {
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageRotationCopyMismatch", PublishField));
            }

            return CheckTarget(context, directory)
                ?? CheckEntry(directory, context.RotationCopyName, prepared.Value, context.Operation.Budget);
        }

        private static StorageMutationResult CheckTarget(ProgressSaveFilePublicationContext context, AndroidSaveDirectory directory)
        {
            int error = directory.CheckTarget(context.RootDirectory, context.OwnerDirectory);
            return error == 0 ? null : StorageMutationResult.NotApplied(Failure("StorageLeaseUnavailable", "OpenDirectory", error));
        }

        private static StorageMutationResult CheckEntries(ProgressSaveFilePublicationContext context, AndroidSaveDirectory directory)
        {
            var request = context.Request;
            var budget = context.Operation.Budget;
            int entryCount = request.Quarantine == null ? 3 : 4;
            var diagnostic = budget.CheckRemaining(context.ConfirmationEntries + entryCount, 0, 0);
            if (diagnostic != null)
            {
                return StorageMutationResult.NotApplied(diagnostic);
            }

            return CheckEntry(directory, context.CurrentName, request.Current, budget)
                ?? CheckEntry(directory, context.PreviousNormalName, request.PreviousNormal, budget)
                ?? CheckEntry(directory, context.TemporaryName, request.Temporary, budget)
                ?? (request.Quarantine == null ? null : CheckEntry(directory, context.QuarantineName, request.Quarantine, budget));
        }

        private static StorageMutationResult CheckEntry(AndroidSaveDirectory directory, string name, StorageFileState expected,
            StorageIoBudget budget)
        {
            var diagnostic = budget.ExamineDirectoryEntry();
            if (diagnostic != null)
            {
                return StorageMutationResult.NotApplied(diagnostic);
            }

            int error = directory.InspectFile(name, out _);
            if (error == 0 || error == AndroidSaveErrno.Missing)
            {
                return (error == 0) == expected.Exists ? null
                    : StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageVersionChanged", "storage/" + name));
            }

            return StorageMutationResult.NotApplied(Failure("StorageCapabilityUnavailable", name, error));
        }

        private static bool IsNativeUnavailable(Exception error) => error is DllNotFoundException
            || error is EntryPointNotFoundException || error is BadImageFormatException;

        private sealed class DefaultModes : IAndroidSavePublicationModes
        {
            public AndroidSavePublicationModes ImplementedModes => AndroidSavePublicationModes.Create | AndroidSavePublicationModes.Rotate
                | AndroidSavePublicationModes.RepairMissing | AndroidSavePublicationModes.RepairOccupied;

            // Rotation and repair run through the adapter's checked paths.
            public StorageMutationResult Publish(AndroidSavePublicationExecution execution)
            {
                var context = execution.Context;
                var result = execution.Support.NoReplaceError == 0
                    ? execution.RenameNoReplace(context.TemporaryName, context.CurrentName)
                    : execution.CreateWithHardLink();
                return result ?? StorageMutationResult.Applied(StorageGuarantees.AtomicCreate);
            }
        }
    }
}
