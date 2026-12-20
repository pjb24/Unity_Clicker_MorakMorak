using System;

namespace MorakMorak.Contracts
{
    public enum StoragePublishMode
    {
        Create,
        Rotate,
        Repair
    }

    public sealed class StoragePublishRequest
    {
        // T and Q are the files owned by the lease's operation. An occupied repair target requires
        // a verified copy of the exact old C in Q. The adapter must recheck these expectations.
        public StoragePublishRequest(StoragePublishMode mode, StorageFileState current, StorageFileState previousNormal,
            StorageFileState temporary, StorageFileState quarantine = null, bool retainHistoryEvidence = false)
        {
            Current = current ?? throw new ArgumentNullException(nameof(current));
            PreviousNormal = previousNormal ?? throw new ArgumentNullException(nameof(previousNormal));
            Temporary = temporary ?? throw new ArgumentNullException(nameof(temporary));
            Mode = mode;
            Quarantine = quarantine;
            RetainHistoryEvidence = retainHistoryEvidence && mode == StoragePublishMode.Rotate;

            bool validMode = (mode == StoragePublishMode.Create && !current.Exists && !previousNormal.Exists && quarantine == null)
                || (mode == StoragePublishMode.Rotate && current.Exists && quarantine == null)
                || (mode == StoragePublishMode.Repair && previousNormal.Exists && (current.Exists
                    ? quarantine != null && quarantine.Exists && quarantine.Version == current.Version : quarantine == null));
            if (!temporary.Exists || !validMode)
            {
                throw new ArgumentException("File expectations do not match the publication mode.");
            }
        }

        public StoragePublishMode Mode { get; }
        public StorageFileState Current { get; }
        public StorageFileState PreviousNormal { get; }
        public StorageFileState Temporary { get; }
        public StorageFileState Quarantine { get; }
        public bool RetainHistoryEvidence { get; }

        public StorageGuarantees RequiredPublicationGuarantee
        {
            get
            {
                if (!Current.Exists)
                {
                    return StorageGuarantees.AtomicCreate;
                }

                return Mode == StoragePublishMode.Repair ? StorageGuarantees.AtomicRepairPreservingBackup
                    : StorageGuarantees.AtomicReplaceWithBackup;
            }
        }
    }
}
