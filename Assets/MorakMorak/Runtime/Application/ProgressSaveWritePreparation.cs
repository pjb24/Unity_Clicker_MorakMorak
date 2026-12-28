using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    public sealed partial class ProgressSaveWritePreparation
    {
        private static readonly ConditionalWeakTable<IStoragePort, ConcurrentDictionary<string, ReadyToPublish>> PublicationHolds =
            new ConditionalWeakTable<IStoragePort, ConcurrentDictionary<string, ReadyToPublish>>();
        private readonly IStoragePort _storage;
        private readonly IProgressSaveDocumentCodec _codec;
        private readonly ConcurrentDictionary<string, ReadyToPublish> _publicationHolds;
        private readonly ProgressSaveCompatibility _compatibility = new ProgressSaveCompatibility();

        public ProgressSaveWritePreparation(IStoragePort storage, IProgressSaveDocumentCodec codec)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _publicationHolds = PublicationHolds.GetOrCreateValue(_storage);
        }

        public sealed class Request
        {
            public Request(StorageOperation operation, object sessionIdentity, StoragePublishMode mode, ProgressSaveRecovery.Result recovery,
                StorageFileState expectedCurrent, StorageFileState expectedPrevious, ProgressSaveEnvelope candidate)
                : this(operation, sessionIdentity, mode, recovery, expectedCurrent, expectedPrevious, candidate, null, null)
            {
            }

            internal Request(StorageOperation operation, object sessionIdentity, StoragePublishMode mode, ProgressSaveRecovery.Result recovery,
                StorageFileState expectedCurrent, StorageFileState expectedPrevious, ProgressSaveEnvelope candidate, byte[] sealedBytes,
                Func<byte[], ProgressSaveValidationWork, FeatureValidationResult<ProgressSaveEnvelope>> validateSealedBytes)
            {
                Operation = operation ?? throw new ArgumentNullException(nameof(operation));
                SessionIdentity = sessionIdentity ?? throw new ArgumentNullException(nameof(sessionIdentity));
                Mode = mode;
                Recovery = recovery ?? throw new ArgumentNullException(nameof(recovery));
                ExpectedCurrent = expectedCurrent ?? throw new ArgumentNullException(nameof(expectedCurrent));
                ExpectedPrevious = expectedPrevious ?? throw new ArgumentNullException(nameof(expectedPrevious));
                Candidate = candidate ?? throw new ArgumentNullException(nameof(candidate));
                SealedBytes = sealedBytes;
                ValidateSealedBytes = validateSealedBytes;
            }

            public StorageOperation Operation { get; }
            public object SessionIdentity { get; }
            public StoragePublishMode Mode { get; }
            public ProgressSaveRecovery.Result Recovery { get; }
            public StorageFileState ExpectedCurrent { get; }
            public StorageFileState ExpectedPrevious { get; }
            public ProgressSaveEnvelope Candidate { get; }
            internal byte[] SealedBytes { get; }
            internal Func<byte[], ProgressSaveValidationWork, FeatureValidationResult<ProgressSaveEnvelope>> ValidateSealedBytes { get; }
            internal bool RequiresPublicationHistory => Mode == StoragePublishMode.Rotate
                && ProgressSaveRestoreValidator.RequiresStartupHistory(Candidate.Payload.Ledger);
        }

        public sealed class Prepared
        {
            private readonly byte[] _bytes;
            private int _stagingStarted;

            internal Prepared(ProgressSaveWritePreparation writer, StorageLease lease, Request request, byte[] bytes,
                Func<StorageOperation, bool> isActiveTicket, ProgressSaveValidationWork work, bool requiresDirectorySync)
            {
                Writer = writer;
                IsActiveTicket = isActiveTicket;
                Work = work;
                RequiresDirectorySync = requiresDirectorySync;
                Lease = lease;
                SessionIdentity = request.SessionIdentity;
                Observation = request.Recovery.Observation;
                bool repair = request.Mode == StoragePublishMode.Repair;
                OriginalCurrent = repair ? null : request.Recovery.File;
                RecoveryBackup = repair ? request.Recovery.RepairBackup : null;
                RepairEvidence = repair ? request.Recovery.File.ValidationEvidence : null;
                DamagedCurrent = repair && request.ExpectedCurrent.Exists
                    ? Observation.Files.First(file => file.File.Equals(StorageFileId.Current)).Read : null;
                Candidate = request.Candidate;
                ValidateSealedBytes = request.ValidateSealedBytes;
                _bytes = (byte[])bytes.Clone();
                using (var hash = SHA256.Create())
                {
                    var version = StorageFileState.Present(Convert.ToBase64String(hash.ComputeHash(_bytes)));
                    Publication = new StoragePublishRequest(request.Operation, request.Mode, request.ExpectedCurrent, request.ExpectedPrevious, version,
                        DamagedCurrent == null ? null : DamagedCurrent.State,
                        request.RequiresPublicationHistory,
                        expectedRepairHistory: repair ? Observation.Directory.PublicationEvidence : null,
                        expectedRotationHistory: request.RequiresPublicationHistory ? Observation.Directory.PublicationEvidence : null);
                }
            }

            internal ProgressSaveWritePreparation Writer { get; }
            internal object SessionIdentity { get; }
            internal Func<StorageOperation, bool> IsActiveTicket { get; }
            internal ProgressSaveValidationWork Work { get; }
            internal bool RequiresDirectorySync { get; }
            public StorageLease Lease { get; }
            public Observation Observation { get; }
            public ObservedFile OriginalCurrent { get; }
            public ObservedFile RecoveryBackup { get; }
            internal Evidence RepairEvidence { get; }
            public StorageFileRead DamagedCurrent { get; }
            public ProgressSaveEnvelope Candidate { get; }
            internal Func<byte[], ProgressSaveValidationWork, FeatureValidationResult<ProgressSaveEnvelope>> ValidateSealedBytes { get; }
            public StoragePublishRequest Publication { get; }
            public int Length => _bytes.Length;
            internal long StagingTransferBytes => 2L * (Length + (DamagedCurrent == null ? 0 : DamagedCurrent.Length));
            public byte[] CopyBytes() => (byte[])_bytes.Clone();
            internal bool MatchesBytes(byte[] bytes) => _bytes.SequenceEqual(bytes);
            internal bool TryBeginStaging() => Interlocked.Exchange(ref _stagingStarted, 1) == 0;
        }

        public sealed class Result
        {
            internal Result(Prepared candidate, FeatureDiagnostic diagnostic, FeatureDiagnostic releaseDiagnostic = null)
            {
                Candidate = candidate;
                Diagnostic = diagnostic ?? releaseDiagnostic;
                ReleaseDiagnostic = releaseDiagnostic;
            }

            public Prepared Candidate { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
        }

        // The caller owns the write lane and checks the active owner-bound ticket.
        // A successful handoff transfers responsibility for releasing Lease to that caller.
        public Result Prepare(Request request, ProgressSaveSource currentTarget, bool localSaveServiceAvailable,
            Func<StorageOperation, bool> isActiveTicket, ProgressSaveRecovery.EvidenceState evidenceState, ProgressSaveValidationWork work = null)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (isActiveTicket == null)
            {
                throw new ArgumentNullException(nameof(isActiveTicket));
            }

            var operation = request.Operation;
            var observation = request.Recovery.Observation;
            var diagnostic = operation.Owner.CheckOwner(observation.Operation.Owner) ?? request.Candidate.Header.Owner.CheckOwner(operation.Owner)
                ?? CheckPublicationHold(operation.Owner)
                ?? CheckTicket(operation, isActiveTicket)
                ?? ProgressSaveRecovery.CheckAdmission(observation, currentTarget, localSaveServiceAvailable, evidenceState)
                ?? CheckExpectedFiles(request);
            if (diagnostic != null)
            {
                return new Result(null, diagnostic);
            }

            var publicationGuarantee = !request.ExpectedCurrent.Exists ? StorageGuarantees.AtomicCreate
                : request.Mode == StoragePublishMode.Repair ? StorageGuarantees.AtomicRepairPreservingBackup
                : StorageGuarantees.AtomicReplaceWithBackup;
            bool? repairHasCurrent = request.Mode == StoragePublishMode.Repair ? (bool?)request.ExpectedCurrent.Exists : null;
            diagnostic = CheckPublicationCapabilities(_storage, operation.Owner, publicationGuarantee, out var available, repairHasCurrent);
            if (diagnostic != null)
            {
                return new Result(null, diagnostic);
            }

            var lease = _storage.AcquireLease(operation);
            if (!lease.IsValid)
            {
                return new Result(null, lease.Error);
            }

            FeatureValidationResult<Prepared> attempted = null;
            FeatureDiagnostic release = null;
            try
            {
                bool requiresDirectorySync = request.Mode != StoragePublishMode.Create && (available & StorageGuarantees.DirectorySync) != 0;
                attempted = PrepareUnderLease(lease.Value, request, currentTarget, isActiveTicket,
                    work ?? new ProgressSaveValidationWork(), requiresDirectorySync);
            }
            finally
            {
                if (attempted == null || !attempted.IsValid)
                {
                    release = ReleasePublicationLease(lease.Value);
                }
            }

            return new Result(attempted.Value, attempted.Error, release);
        }

        public static FeatureDiagnostic CheckPublicationCapabilities(IStoragePort storage, ProgressSaveKey owner, StorageGuarantees publication) =>
            CheckPublicationCapabilities(storage, owner, publication, out _);

        private static FeatureDiagnostic CheckPublicationCapabilities(IStoragePort storage, ProgressSaveKey owner,
            StorageGuarantees publication, out StorageGuarantees available, bool? repairHasCurrent = null)
        {
            var required = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | publication;
            available = StorageGuarantees.None;
            try
            {
                if (repairHasCurrent.HasValue)
                {
                    if (storage is IProgressSaveRepairCapabilities repair)
                    {
                        available = repair.GetRepairCapabilities(owner, repairHasCurrent.Value);
                    }
                }
                else if (storage != null)
                {
                    available = storage.GetCapabilities(owner);
                }
                return (available & required) == required ? null
                    : new FeatureDiagnostic("StorageCapabilityUnavailable", "storage", details: required.ToString());
            }
            catch (Exception error)
            {
                return new FeatureDiagnostic("StorageCapabilityUnavailable", "storage", details: error.GetType().Name);
            }
        }

        private FeatureValidationResult<Prepared> PrepareUnderLease(StorageLease lease, Request request, ProgressSaveSource target,
            Func<StorageOperation, bool> isActiveTicket, ProgressSaveValidationWork work, bool requiresDirectorySync)
        {
            var observation = request.Recovery.Observation;
            if (!ReferenceEquals(lease.Operation, request.Operation))
            {
                return FeatureValidationResult<Prepared>.Failure(new FeatureDiagnostic("StorageLeaseMismatch", "storage.lease"));
            }

            var diagnostic = CheckPublicationHold(request.Operation.Owner) ?? CheckTicket(request.Operation, isActiveTicket)
                ?? observation.Observer.ConfirmUnderLease(observation, _storage, lease);
            if (diagnostic != null)
            {
                return FeatureValidationResult<Prepared>.Failure(diagnostic);
            }

            byte[] bytes;
            if (request.Mode == StoragePublishMode.Repair)
            {
                // Keep the exact bytes of the explicitly selected, independently validated recovery file.
                bytes = request.Recovery.File.Read.CopyBytes();
            }
            else if (request.ValidateSealedBytes != null)
            {
                bytes = request.SealedBytes;
                if (bytes == null)
                {
                    var encoded = _codec.Encode(request.Candidate, work);
                    if (!encoded.IsValid) { return FeatureValidationResult<Prepared>.Failure(encoded.Error); }
                    bytes = encoded.Value;
                }
                var validated = request.ValidateSealedBytes(bytes, work);
                if (!validated.IsValid) { return FeatureValidationResult<Prepared>.Failure(validated.Error); }
            }
            else
            {
                // The codec checks structural validity before the domain validators traverse the DTO.
                var encoded = _codec.Encode(request.Candidate, work);
                if (!encoded.IsValid)
                {
                    return FeatureValidationResult<Prepared>.Failure(encoded.Error);
                }

                var validated = ValidateCandidate(FeatureValidationResult<ProgressSaveEnvelope>.Success(request.Candidate),
                    request.Operation.Owner, target, request.Recovery.File, work);
                if (!validated.IsValid)
                {
                    return FeatureValidationResult<Prepared>.Failure(validated.Error);
                }

                bytes = encoded.Value;
            }

            int length = bytes.Length;
            if (length == 0 || length > SavePolicyDocumentLimits.Progress.MaxUtf8Bytes)
            {
                return FeatureValidationResult<Prepared>.Failure(new FeatureDiagnostic("InvalidSaveByteLength", "storage.temporary"));
            }

            if (request.RequiresPublicationHistory && !(_storage is IProgressSavePublicationEvidence))
            {
                return FeatureValidationResult<Prepared>.Failure(
                    new FeatureDiagnostic("StorageCapabilityUnavailable", "storage.publicationEvidence"));
            }

            var prepared = new Prepared(this, lease, request, bytes, isActiveTicket, work, requiresDirectorySync);
            diagnostic = request.Operation.Budget.CheckRemaining(0, 0, prepared.StagingTransferBytes);
            if (diagnostic != null)
            {
                return FeatureValidationResult<Prepared>.Failure(diagnostic);
            }

            diagnostic = CheckTicket(request.Operation, isActiveTicket);
            return diagnostic == null ? FeatureValidationResult<Prepared>.Success(prepared) : FeatureValidationResult<Prepared>.Failure(diagnostic);
        }

        private FeatureValidationResult<ProgressSaveEnvelope> ValidateCandidate(FeatureValidationResult<ProgressSaveEnvelope> read,
            ProgressSaveKey owner, ProgressSaveSource source, ObservedFile original, ProgressSaveValidationWork work)
        {
            var compatible = _compatibility.Evaluate(read, owner, source, source, true, work);
            return ProgressSaveCompatibility.ValidateNormalWrite(compatible, original == null ? null : original.Original);
        }

        private static FeatureDiagnostic CheckExpectedFiles(Request request)
        {
            var recovery = request.Recovery;
            bool repair = request.Mode == StoragePublishMode.Repair;
            if (!repair && recovery.WriteBlock != null)
            {
                return recovery.WriteBlock;
            }

            bool validMode = (request.Mode == StoragePublishMode.Create && recovery.Status == ProgressSaveRecovery.Decision.NoData)
                || (request.Mode == StoragePublishMode.Rotate && recovery.Status == ProgressSaveRecovery.Decision.ReadReady)
                || (repair && (recovery.Status == ProgressSaveRecovery.Decision.BackupReady
                    || recovery.Status == ProgressSaveRecovery.Decision.SuccessorReady) && ReferenceEquals(request.Candidate, recovery.Candidate));
            if (!validMode)
            {
                return new FeatureDiagnostic("StorageWriteIntentMismatch", "storage.publish");
            }

            if (repair)
            {
                var admission = CheckRepairSelection(request);
                if (admission != null)
                {
                    return admission;
                }
            }

            foreach (var file in recovery.Observation.Files)
            {
                StorageFileState expected;
                switch (file.File.Role)
                {
                    case StorageFileRole.Current: expected = request.ExpectedCurrent; break;
                    case StorageFileRole.PreviousNormal: expected = request.ExpectedPrevious; break;
                    default: return new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.directory");
                }

                var observed = file.Read.State;
                if (repair && file.File.Role == StorageFileRole.Current && file.Status != FileStatus.Corrupt && file.Status != FileStatus.Absent)
                {
                    return new FeatureDiagnostic("StorageWriteIntentMismatch", "storage.current");
                }
                if (observed.Exists != expected.Exists || observed.Version != expected.Version)
                {
                    return new FeatureDiagnostic("StorageVersionChanged", file.File.Role == StorageFileRole.Current
                        ? "storage.current" : "storage.previousNormal");
                }
            }

            return null;
        }

        private static FeatureDiagnostic CheckRepairSelection(Request request)
        {
            var recovery = request.Recovery;
            if (request.Operation.OperationId == recovery.Observation.Operation.OperationId)
            {
                return new FeatureDiagnostic("StorageRepairRequiresNewOperation", "storage.ticket");
            }

            var backup = recovery.RepairBackup;
            if (backup == null || !backup.File.Equals(StorageFileId.PreviousNormal)
                || backup.Status != FileStatus.Valid || backup.VerifiedRestore == null
                || !recovery.Observation.Files.Contains(backup))
            {
                return new FeatureDiagnostic("StorageWriteIntentMismatch", "storage.previousNormal");
            }

            var selected = recovery.File;
            bool verifiedSelection = recovery.Status == ProgressSaveRecovery.Decision.BackupReady
                ? ReferenceEquals(selected, backup)
                : selected.File.Equals(StorageFileId.Current) && selected.Status == FileStatus.Valid && selected.VerifiedRestore != null
                    && ProgressSaveRecovery.IsImmediateSuccessor(selected, backup);
            return verifiedSelection ? null : new FeatureDiagnostic("StorageWriteIntentMismatch", "storage.publish");
        }

        private static FeatureDiagnostic CheckTicket(StorageOperation operation, Func<StorageOperation, bool> isActiveTicket)
        {
            return isActiveTicket(operation) ? null : new FeatureDiagnostic("StorageWriteTicketInactive", "storage.ticket");
        }
    }
}
