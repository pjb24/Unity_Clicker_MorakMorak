using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class StorageOperation
    {
        public StorageOperation(ProgressSaveKey owner, Guid operationId)
        {
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            if (operationId == Guid.Empty)
            {
                throw new ArgumentException("An operation requires a nonempty ticket.", nameof(operationId));
            }

            OperationId = operationId;
            Budget = new StorageIoBudget();
        }

        public ProgressSaveKey Owner { get; }
        public Guid OperationId { get; }
        public StorageIoBudget Budget { get; }
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
        internal bool IsVerificationSettlement { get; set; }
#endif
    }

    // The owner serializes the steps of one operation. Repeated observation consumes entries/bytes
    // again and uses the same canonical entry identity for the distinct file count.
    public sealed class StorageIoBudget
    {
        public const int MaximumDirectoryEntries = 128;
        public const int MaximumFiles = 16;
        public const long MaximumReadWriteBytes = 268435456;
        private readonly HashSet<string> _observedFiles = new HashSet<string>(StringComparer.Ordinal);

        public int DirectoryEntriesExamined { get; private set; }
        public int FilesObserved { get { return _observedFiles.Count; } }
        public long ReadWriteBytes { get; private set; }

        public bool IsFileObserved(string entryIdentity) => _observedFiles.Contains(entryIdentity);

        public FeatureDiagnostic CheckRemaining(int additionalEntries, int newFiles, long transferBytes)
        {
            if (additionalEntries < 0 || newFiles < 0 || transferBytes < 0)
            {
                throw new ArgumentOutOfRangeException("storage budget");
            }

            if (additionalEntries > MaximumDirectoryEntries - DirectoryEntriesExamined)
            {
                return Exceeded("maxDirectoryEntriesExamined");
            }

            if (newFiles > MaximumFiles - FilesObserved)
            {
                return Exceeded("maxFilesObserved");
            }

            return transferBytes > MaximumReadWriteBytes - ReadWriteBytes ? Exceeded("maxReadWriteBytes") : null;
        }

        public FeatureDiagnostic ExamineDirectoryEntry()
        {
            var error = CheckRemaining(1, 0, 0);
            if (error == null)
            {
                DirectoryEntriesExamined++;
            }

            return error;
        }

        // The adapter supplies a stable entry identity from the owner's directory, including
        // entries outside recognized roles when it actually inspects their file metadata.
        public FeatureDiagnostic ObserveFile(string entryIdentity)
        {
            if (string.IsNullOrEmpty(entryIdentity))
            {
                throw new ArgumentException("An observed entry requires an identity.", nameof(entryIdentity));
            }

            bool known = _observedFiles.Contains(entryIdentity);
            var error = CheckRemaining(0, known ? 0 : 1, 0);
            if (error == null)
            {
                _observedFiles.Add(entryIdentity);
            }

            return error;
        }

        // Check space before attempting transfer; account for every byte actually transferred,
        // including rereads and bytes confirmed before an interrupted transfer.
        public FeatureDiagnostic RecordTransfer(long bytes)
        {
            var error = CheckRemaining(0, 0, bytes);
            if (error == null)
            {
                ReadWriteBytes += bytes;
            }

            return error;
        }

        private static FeatureDiagnostic Exceeded(string limit)
        {
            return new FeatureDiagnostic("SaveIoBudgetExceeded", "storage", details: limit);
        }
    }
}
