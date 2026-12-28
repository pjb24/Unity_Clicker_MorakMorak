using System;
using System.Collections.Generic;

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
        public StoragePublishRequest(StorageOperation operation, StoragePublishMode mode, StorageFileState current,
            StorageFileState previousNormal, StorageFileState temporary, StorageFileState quarantine = null,
            bool retainHistoryEvidence = false, IReadOnlyList<StoragePublicationEvidence> expectedRepairHistory = null,
            IReadOnlyList<StoragePublicationEvidence> expectedRotationHistory = null)
            : this(mode, current, previousNormal, temporary, quarantine, retainHistoryEvidence)
        {
            Operation = operation ?? throw new ArgumentNullException(nameof(operation));
            if (mode == StoragePublishMode.Rotate)
            {
                RotationCopy = StorageFileId.RotationCopy(operation.OperationId);
            }
            if (mode == StoragePublishMode.Repair && expectedRepairHistory != null)
            {
                ExpectedRepairHistory = new List<StoragePublicationEvidence>(expectedRepairHistory).AsReadOnly();
            }
            if (RetainHistoryEvidence && expectedRotationHistory != null)
            {
                ExpectedRotationHistory = new List<StoragePublicationEvidence>(expectedRotationHistory).AsReadOnly();
            }
        }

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

            bool validMode = (mode == StoragePublishMode.Create && !current.Exists && !previousNormal.Exists && quarantine == null)
                || (mode == StoragePublishMode.Rotate && current.Exists && quarantine == null)
                || (mode == StoragePublishMode.Repair && previousNormal.Exists && (current.Exists
                    ? quarantine != null && quarantine.Exists && quarantine.Version == current.Version : quarantine == null));
            if (!temporary.Exists || !validMode)
            {
                throw new ArgumentException("File expectations do not match the publication mode.");
            }
            if (retainHistoryEvidence && mode == StoragePublishMode.Rotate)
            {
                ExpectedPublicationEvidence = new StoragePublicationEvidence(Temporary, Current, PreviousNormal);
            }
        }

        // Contextual publication and history retention require the same operation instance as the lease.
        public StorageOperation Operation { get; }
        public StoragePublishMode Mode { get; }
        public StorageFileState Current { get; }
        public StorageFileState PreviousNormal { get; }
        public StorageFileState Temporary { get; }
        public StorageFileState Quarantine { get; }
        // Names the expected work file. A matching name alone does not prove it was created by this lease.
        public StorageFileId RotationCopy { get; }
        public bool RetainHistoryEvidence => ExpectedPublicationEvidence != null;
        public StoragePublicationEvidence ExpectedPublicationEvidence { get; }
        // The verified pre-rotation inventory authorizes retirement of a superseded record.
        public IReadOnlyList<StoragePublicationEvidence> ExpectedRotationHistory { get; }
        public IReadOnlyList<StoragePublicationEvidence> ExpectedRepairHistory { get; } = Array.Empty<StoragePublicationEvidence>();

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
