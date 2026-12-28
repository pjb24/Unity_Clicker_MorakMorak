using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed partial class ProgressSaveFileStore : IStoragePort, IProgressSavePublicationEvidence, IProgressSaveRepairCapabilities
    {
        private const string DirectoryField = "storage.directory";
        private const string CurrentName = "progress.json";
        private const string PreviousName = "progress.last-good.json";
        private const string ProgressPrefix = "progress.";
        private const string TemporarySuffix = ".tmp";
        private const string QuarantineSuffix = ".quarantine";
        private const string RotationCopySuffix = ".rotation-copy";
        private readonly string _root;
        private readonly Func<FileStream, Stream> _wrapTemporary;
        private readonly IProgressSaveFilePublication _publication;
        private readonly IContextualProgressSaveFilePublication _contextualPublication;

        public ProgressSaveFileStore(string root) : this(root, stream => stream, new WindowsProgressSavePublication()) { }

        public ProgressSaveFileStore(string root, Func<FileStream, Stream> wrapTemporary)
            : this(root, wrapTemporary, new WindowsProgressSavePublication()) { }

        public ProgressSaveFileStore(string root, IProgressSaveFilePublication publication)
            : this(root, stream => stream, publication) { }

        public static ProgressSaveFileStore CreateWithPublicationContext(string root, IContextualProgressSaveFilePublication publication) =>
            CreateWithPublicationContext(root, publication, stream => stream);

        internal static ProgressSaveFileStore CreateWithPublicationContext(string root, IContextualProgressSaveFilePublication publication,
            Func<FileStream, Stream> wrapTemporary)
        {
            if (publication == null)
            {
                throw new ArgumentNullException(nameof(publication));
            }

            return new ProgressSaveFileStore(root, wrapTemporary, publication: null, contextualPublication: publication);
        }

        private ProgressSaveFileStore(string root, Func<FileStream, Stream> wrapTemporary, IProgressSaveFilePublication publication,
            IContextualProgressSaveFilePublication contextualPublication = null)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                throw new ArgumentException("A storage root is required.", nameof(root));
            }

            string fullPath = Path.GetFullPath(root);
            string pathRoot = Path.GetPathRoot(fullPath);
            if (contextualPublication != null)
            {
                string suppliedPath = root.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
                if (!Path.IsPathRooted(suppliedPath) || !string.Equals(Path.GetPathRoot(suppliedPath), pathRoot,
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("A fully qualified storage root is required.", nameof(root));
                }
            }

            _root = fullPath == pathRoot ? fullPath
                : fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            _wrapTemporary = wrapTemporary ?? throw new ArgumentNullException(nameof(wrapTemporary));
            if (publication == null && contextualPublication == null)
            {
                throw new ArgumentNullException(nameof(publication));
            }

            _publication = publication;
            _contextualPublication = contextualPublication;
        }

        public StorageGuarantees GetCapabilities(ProgressSaveKey owner) => GetCapabilities(owner, repairHasCurrent: null);

        public StorageGuarantees GetRepairCapabilities(ProgressSaveKey owner, bool hasCurrent) => GetCapabilities(owner, hasCurrent);

        private StorageGuarantees GetCapabilities(ProgressSaveKey owner, bool? repairHasCurrent)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            const StorageGuarantees staging = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush;
            try
            {
                string ownerDirectory = Path.Combine(_root, "saves", owner.GameId, owner.SlotId);
                if (_contextualPublication != null)
                {
                    // Check the existing path components without creating the slot for a capability query.
                    ownerDirectory = FindOwnerDirectory(owner) ?? ownerDirectory;
                }

                return staging | GetPublicationCapabilities(ownerDirectory, repairHasCurrent);
            }
            catch (ObservationFailure) when (_contextualPublication != null)
            {
                return StorageGuarantees.None;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                return _contextualPublication == null ? staging : StorageGuarantees.None;
            }
        }

        private StorageGuarantees GetPublicationCapabilities(string ownerDirectory, bool? repairHasCurrent)
        {
            if (_contextualPublication == null) { return _publication.GetCapabilities(ownerDirectory); }
            if (!repairHasCurrent.HasValue) { return _contextualPublication.GetCapabilities(_root, ownerDirectory); }
            return _contextualPublication is IContextualProgressSaveRepairCapabilities repair
                ? repair.GetRepairCapabilities(_root, ownerDirectory, repairHasCurrent.Value) : StorageGuarantees.None;
        }

        public FeatureValidationResult<StorageDirectoryContents> Observe(StorageOperation operation)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            return ObserveFiles(() =>
            {
                string directory = FindOwnerDirectory(operation.Owner);
                var files = new List<StorageFileId>();
                var publications = new List<StoragePublicationEvidence>();
                bool hasUnknownEntries = false;
                if (directory != null)
                {
                    foreach (string path in Directory.EnumerateFileSystemEntries(directory))
                    {
                        RequireBudget(operation.Budget.ExamineDirectoryEntry());
                        string name = Path.GetFileName(path);
                        if (name == LeaseName)
                        {
                            RequireBudget(operation.Budget.ObserveFile(name));
                            RequireEntryKind(path, directory: false, field: LeaseField);
                            continue;
                        }

                        var file = ReadRole(name);
                        if (file == null)
                        {
                            var publication = ReadEvidenceName(name);
                            if (publication != null)
                            {
                                RequireBudget(operation.Budget.ObserveFile(name));
                                RequireEntryKind(path, directory: false, field: PublicationEvidenceField);
                                publications.Add(publication);
                                continue;
                            }
                            hasUnknownEntries = true;
                            continue;
                        }

                        RequireBudget(operation.Budget.ObserveFile(name));
                        RequireEntryKind(path, directory: false, field: DirectoryField);
                        files.Add(file);
                    }
                }

                if (publications.Count > MaxPublicationRecords)
                {
                    throw new ObservationFailure(new FeatureDiagnostic("SaveHistoryBudgetExceeded", PublicationEvidenceField));
                }

                if (publications.Select(row => row.Candidate.Version).Distinct(StringComparer.Ordinal).Count() != publications.Count)
                {
                    throw EvidenceFailure("CompatibilityReviewRequired", "DuplicatePublicationCandidate");
                }

                bool hasProgress = files.Contains(StorageFileId.Current) || files.Contains(StorageFileId.PreviousNormal);
                return new StorageDirectoryContents(files, hasUnknownEntries || (!hasProgress && publications.Count != 0), publications);
            }, "StorageObservationFailed", DirectoryField);
        }

        public FeatureValidationResult<StorageFileRead> Read(StorageOperation operation, StorageFileId file)
        {
            if (operation == null || file == null)
            {
                throw new ArgumentNullException("storage read input");
            }

            string name = FileName(file);
            string field = "storage/" + name;
            return ObserveFiles(() =>
            {
                string directory = FindOwnerDirectory(operation.Owner);
                if (directory == null)
                {
                    return StorageFileRead.Absent;
                }

                string path = FindExistingFile(directory, name, operation.Budget, field);
                return path == null ? StorageFileRead.Absent : ReadBytes(path, operation.Budget, field);
            }, "StorageReadFailed", field);
        }

        private string FindOwnerDirectory(ProgressSaveKey owner, bool create = false)
        {
            string path = _root;
            if (!DirectoryPresent(path, create))
            {
                return null;
            }

            foreach (string part in new[] { "saves", owner.GameId, owner.SlotId })
            {
                path = Path.Combine(path, part);
                if (!DirectoryPresent(path, create))
                {
                    return null;
                }
            }

            return path;
        }

        private static bool DirectoryPresent(string path, bool create)
        {
            try
            {
                RequireEntryKind(path, directory: true, field: DirectoryField);
                return true;
            }
            catch (IOException error) when (error is FileNotFoundException || error is DirectoryNotFoundException)
            {
                if (!create)
                {
                    return false;
                }

                Directory.CreateDirectory(path);
                RequireEntryKind(path, directory: true, field: DirectoryField);
                return true;
            }
        }

        private static void RequireEntryKind(string path, bool directory, string field)
        {
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0 ||
                ((attributes & FileAttributes.Directory) != 0) != directory)
            {
                throw new ObservationFailure(new FeatureDiagnostic("StoragePathRejected", field));
            }
        }

        private static string FindExistingFile(string directory, string name, StorageIoBudget budget, string field)
        {
            // Verify the actual entry spelling, even on a case-insensitive file system.
            string match = null;
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory, name))
            {
                RequireBudget(budget.ExamineDirectoryEntry());
                if (!string.Equals(Path.GetFileName(entry), name, StringComparison.Ordinal) || match != null)
                {
                    throw new ObservationFailure(new FeatureDiagnostic("StoragePathRejected", field));
                }

                match = entry;
            }

            if (match != null)
            {
                RequireBudget(budget.ObserveFile(name));
                RequireEntryKind(match, directory: false, field: field);
            }

            return match;
        }

        private static StorageFileRead ReadBytes(string path, StorageIoBudget budget, string field)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long length = stream.Length;
                if (length > SavePolicyDocumentLimits.Progress.MaxUtf8Bytes)
                {
                    throw new ObservationFailure(new FeatureDiagnostic("SaveInputBudgetExceeded", field, details: "maxUtf8Bytes"));
                }

                RequireBudget(budget.CheckRemaining(0, 0, length));
                var bytes = new byte[(int)length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int count = stream.Read(bytes, offset, bytes.Length - offset);
                    if (count == 0)
                    {
                        throw new ObservationFailure(new FeatureDiagnostic("StorageVersionChanged", field));
                    }

                    RequireBudget(budget.RecordTransfer(count));
                    offset += count;
                }

                if (stream.Length != length)
                {
                    throw new ObservationFailure(new FeatureDiagnostic("StorageVersionChanged", field));
                }

                using (var hash = SHA256.Create())
                {
                    return StorageFileRead.Present(bytes, Convert.ToBase64String(hash.ComputeHash(bytes)));
                }
            }
        }

        private static string FileName(StorageFileId file)
        {
            switch (file.Role)
            {
                case StorageFileRole.Current: return CurrentName;
                case StorageFileRole.PreviousNormal: return PreviousName;
                case StorageFileRole.Temporary: return ProgressPrefix + file.OperationId.ToString("N") + TemporarySuffix;
                case StorageFileRole.Quarantine: return ProgressPrefix + file.OperationId.ToString("N") + QuarantineSuffix;
                case StorageFileRole.RotationCopy: return ProgressPrefix + file.OperationId.ToString("N") + RotationCopySuffix;
                default: throw new ArgumentOutOfRangeException(nameof(file));
            }
        }

        private static StorageFileId ReadRole(string name)
        {
            if (name == CurrentName)
            {
                return StorageFileId.Current;
            }

            if (name == PreviousName)
            {
                return StorageFileId.PreviousNormal;
            }

            if (!name.StartsWith(ProgressPrefix, StringComparison.Ordinal) ||
                name.Length < ProgressPrefix.Length + 32 ||
                !Guid.TryParseExact(name.Substring(ProgressPrefix.Length, 32), "N", out Guid ticket) || ticket == Guid.Empty)
            {
                return null;
            }

            var temporary = StorageFileId.Temporary(ticket);
            if (name == FileName(temporary))
            {
                return temporary;
            }

            var quarantine = StorageFileId.Quarantine(ticket);
            if (name == FileName(quarantine))
            {
                return quarantine;
            }

            var rotationCopy = StorageFileId.RotationCopy(ticket);
            return name == FileName(rotationCopy) ? rotationCopy : null;
        }

        private static FeatureValidationResult<T> ObserveFiles<T>(Func<T> observe, string code, string field) where T : class
        {
            try
            {
                return FeatureValidationResult<T>.Success(observe());
            }
            catch (ObservationFailure error)
            {
                return FeatureValidationResult<T>.Failure(error.Diagnostic);
            }
            catch (Exception error) when (IsStorageError(error))
            {
                return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, field, details: error.GetType().Name));
            }
        }

        private static bool IsStorageError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is SecurityException || error is NotSupportedException;
        }

        private static void RequireBudget(FeatureDiagnostic error)
        {
            if (error != null)
            {
                throw new ObservationFailure(error);
            }
        }


        private sealed class ObservationFailure : Exception
        {
            internal ObservationFailure(FeatureDiagnostic diagnostic)
            {
                Diagnostic = diagnostic;
            }

            internal FeatureDiagnostic Diagnostic { get; }
        }
    }
}
