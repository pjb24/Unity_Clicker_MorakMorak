using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    public sealed class ProgressSaveRecovery
    {
        public enum EvidenceState
        {
            Clear,
            PublicationOutcomeUnknown,
            UnresolvedEvidence
        }

        public enum Decision
        {
            Held,
            NoData,
            ReadReady,
            BackupAvailable,
            BackupReady,
            SuccessorReady
        }

        public sealed class Result
        {
            internal Result(Decision status, Observation observation, ObservedFile file = null,
                FeatureDiagnostic diagnostic = null, FeatureDiagnostic writeBlock = null, ObservedFile repairBackup = null)
            {
                Status = status;
                Observation = observation;
                File = file;
                Diagnostic = diagnostic;
                WriteBlock = writeBlock ?? diagnostic;
                RepairBackup = repairBackup ?? file;
            }

            public Decision Status { get; }
            public Observation Observation { get; }
            public ObservedFile File { get; }
            public string ReadVersion { get { return File == null ? null : File.Read.State.Version; } }
            public ProgressSaveEnvelope Candidate
            {
                get { return Status == Decision.ReadReady || Status == Decision.BackupReady || Status == Decision.SuccessorReady ? File.Candidate : null; }
            }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic WriteBlock { get; }
            internal ObservedFile RepairBackup { get; }
        }

        // The caller supplies the known state of previous publication and recovery evidence.
        // A confirmed result only prepares a candidate; the session still owns restore admission.
        public Result Decide(Observation observation, ProgressSaveSource currentTarget, bool localSaveServiceAvailable, EvidenceState evidenceState)
        {
            if (observation == null)
            {
                throw new ArgumentNullException(nameof(observation));
            }

            FeatureDiagnostic hold = CheckAdmission(observation, currentTarget, localSaveServiceAvailable, evidenceState);
            if (hold != null)
            {
                return Held(observation, hold);
            }

            ObservedFile current = null;
            ObservedFile backup = null;
            var temporaries = new List<ObservedFile>();
            foreach (var file in observation.Files)
            {
                if (file.Status != FileStatus.Valid && file.Status != FileStatus.Absent && file.Status != FileStatus.Corrupt)
                {
                    return Held(observation, file.Diagnostic);
                }

                switch (file.File.Role)
                {
                    case StorageFileRole.Current: current = file; break;
                    case StorageFileRole.PreviousNormal: backup = file; break;
                    case StorageFileRole.Temporary: temporaries.Add(file); break;
                    case StorageFileRole.Quarantine:
                        return Held(observation, new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.quarantine"));
                }
            }

            if (current == null || backup == null)
            {
                return Held(observation, new FeatureDiagnostic("StorageObservationIncomplete", "storage.directory"));
            }

            if (current.Status == FileStatus.Valid)
            {
                if (backup.Status == FileStatus.Valid && !SameFile(current, backup) && !IsImmediateSuccessor(current, backup))
                {
                    return Held(observation, RelationConflict("storage.previousNormal"));
                }

                hold = CheckTemporaries(current, backup, temporaries, allowCorrupt: true);
                if (hold != null)
                {
                    return Held(observation, hold);
                }

                var writeBlock = backup.Status == FileStatus.Corrupt || temporaries.Count != 0
                    ? new FeatureDiagnostic("StorageMaintenanceRequired", "storage.directory") : null;
                if (writeBlock == null && backup.Status == FileStatus.Valid && SameFile(current, backup))
                {
                    // A repair can copy the backup to current without proving what followed it.
                    writeBlock = new FeatureDiagnostic("OfflineBackupLineageUnresolved", "storage.previousNormal");
                }
                return Confirm(new Result(Decision.ReadReady, observation, current, writeBlock: writeBlock));
            }

            if (backup.Status == FileStatus.Valid)
            {
                hold = CheckTemporaries(backup, null, temporaries, allowCorrupt: false);
                if (hold != null)
                {
                    return Held(observation, hold);
                }

                var writeBlock = new FeatureDiagnostic("StorageExplicitRecoveryRequired", "storage.previousNormal");
                return Confirm(new Result(Decision.BackupAvailable, observation, backup, writeBlock: writeBlock));
            }

            if (current.Status == FileStatus.Absent && backup.Status == FileStatus.Absent && temporaries.Count == 0)
            {
                return observation.Directory.PublicationEvidence.Count == 0
                    ? Confirm(new Result(Decision.NoData, observation))
                    : Held(observation, new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.directory"));
            }

            return Held(observation, current.Diagnostic ?? backup.Diagnostic
                ?? new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.temporary"));
        }

        public Result SelectBackup(Result offer, string expectedReadVersion, ProgressSaveSource currentTarget, bool localSaveServiceAvailable,
            EvidenceState evidenceState)
        {
            if (offer == null)
            {
                throw new ArgumentNullException(nameof(offer));
            }

            FeatureDiagnostic hold = offer.Diagnostic ?? CheckAdmission(offer.Observation, currentTarget, localSaveServiceAvailable, evidenceState);
            if (hold != null)
            {
                return Held(offer.Observation, hold);
            }

            if (offer.Status != Decision.BackupAvailable || offer.ReadVersion != expectedReadVersion)
            {
                return Held(offer.Observation, new FeatureDiagnostic("StorageBackupSelectionMismatch", "storage.previousNormal"));
            }

            return Confirm(new Result(Decision.BackupReady, offer.Observation, offer.File, writeBlock: offer.WriteBlock));
        }

        private static Result Confirm(Result candidate)
        {
            var observation = candidate.Observation;
            FeatureDiagnostic error = observation.Observer.Confirm(observation);
            return error == null ? candidate : Held(observation, error);
        }

        internal static FeatureDiagnostic CheckAdmission(Observation observation, ProgressSaveSource target, bool serviceAvailable, EvidenceState evidenceState)
        {
            FeatureDiagnostic hold = ExternalHold(evidenceState) ?? observation.Diagnostic;
            if (hold != null)
            {
                return hold;
            }

            return !ReferenceEquals(observation.Target, target)
                ? new FeatureDiagnostic("StorageRecoveryTargetChanged", "restore")
                : ProgressSaveCompatibility.CheckLocalSave(target, serviceAvailable);
        }

        private static FeatureDiagnostic ExternalHold(EvidenceState evidenceState)
        {
            switch (evidenceState)
            {
                case EvidenceState.Clear: return null;
                case EvidenceState.PublicationOutcomeUnknown: return new FeatureDiagnostic("OutcomeUnknown", "storage.publish");
                case EvidenceState.UnresolvedEvidence: return new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.directory");
                default: throw new ArgumentOutOfRangeException(nameof(evidenceState));
            }
        }

        private static FeatureDiagnostic CheckTemporaries(ObservedFile selected, ObservedFile backup,
            IEnumerable<ObservedFile> temporaries, bool allowCorrupt)
        {
            ObservedFile nextGeneration = null;
            foreach (var file in temporaries)
            {
                if (file.Status == FileStatus.Corrupt)
                {
                    if (!allowCorrupt)
                    {
                        return new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.temporary", details: file.File.OperationId.ToString("N"));
                    }

                    continue;
                }

                if (SameFile(file, selected) || (backup != null && backup.Status == FileStatus.Valid && SameFile(file, backup)))
                {
                    continue;
                }

                // A distinct staged successor can remain as evidence. A fork or a different
                // lineage has to be resolved before any candidate is offered.
                if (!IsImmediateSuccessor(file, selected) || (nextGeneration != null && !SameFile(file, nextGeneration)))
                {
                    return RelationConflict("storage.temporary");
                }

                nextGeneration = file;
            }

            return null;
        }

        private static bool SameFile(ObservedFile a, ObservedFile b)
        {
            var left = a.Original.Payload.Ledger;
            var right = b.Original.Payload.Ledger;
            return a.Read.State.Version == b.Read.State.Version && left.LineageId == right.LineageId
                && left.GenerationId == right.GenerationId && left.GenerationSequence == right.GenerationSequence;
        }

        internal static bool IsImmediateSuccessor(ObservedFile next, ObservedFile previous) =>
            IsImmediateSuccessor(next.Original, previous.Original);

        internal static bool IsImmediateSuccessor(ProgressSaveEnvelope next, ProgressSaveEnvelope previous)
        {
            var current = next.Payload.Ledger;
            var parent = previous.Payload.Ledger;
            if (current.LineageId != parent.LineageId || current.ParentGenerationId != parent.GenerationId
                || current.GenerationSequence - 1 != parent.GenerationSequence)
            {
                return false;
            }

            var prior = new Dictionary<long, ProgressSaveLedger.GenerationLink>
            {
                [parent.GenerationSequence] = new ProgressSaveLedger.GenerationLink(parent.GenerationId, parent.GenerationSequence, parent.ParentGenerationId)
            };
            foreach (var link in RetainedLinks(parent))
            {
                if (!prior.TryAdd(link.Sequence, link)) { return false; }
            }

            foreach (var link in RetainedLinks(current))
            {
                if (prior.TryGetValue(link.Sequence, out var earlier)
                    && (link.GenerationId != earlier.GenerationId || link.ParentGenerationId != earlier.ParentGenerationId))
                {
                    return false;
                }
            }

            return true;
        }

        private static IEnumerable<ProgressSaveLedger.GenerationLink> RetainedLinks(ProgressSaveLedger ledger)
        {
            var anchor = ledger.Checkpoint.GenerationAnchor;
            if (anchor != null)
            {
                yield return anchor;
            }

            foreach (var link in ledger.PriorGenerations)
            {
                yield return link;
            }
        }

        private static FeatureDiagnostic RelationConflict(string field)
        {
            return new FeatureDiagnostic("InconsistentSaveHistory", field);
        }

        private static Result Held(Observation observation, FeatureDiagnostic diagnostic)
        {
            return new Result(Decision.Held, observation, diagnostic: diagnostic);
        }
    }
}
