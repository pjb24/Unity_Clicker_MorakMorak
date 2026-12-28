using System;
using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class ProgressSaveWritePreparation
    {
        private const string TemporaryField = "storage.temporary";
        private const string QuarantineField = "storage.quarantine";

        public sealed class Staged
        {
            private int _publicationCheckStarted;

            internal Staged(Prepared prepared, StorageFileId file, StorageFileRead verifiedRead, ProgressSaveEnvelope rereadCandidate)
            {
                Prepared = prepared;
                File = file;
                VerifiedRead = verifiedRead;
                RereadCandidate = rereadCandidate;
            }

            public Prepared Prepared { get; }
            public StorageFileId File { get; }
            public StorageFileRead VerifiedRead { get; }
            public ProgressSaveEnvelope RereadCandidate { get; }
            internal bool TryBeginPublicationCheck() => Interlocked.Exchange(ref _publicationCheckStarted, 1) == 0;
        }

        public sealed class StagingResult
        {
            internal StagingResult(StorageFileId file, FeatureDiagnostic diagnostic, StorageMutationResult write = null,
                FeatureValidationResult<StorageFileRead> observed = null, Staged verified = null, FeatureDiagnostic releaseDiagnostic = null,
                StorageMutationResult quarantineWrite = null, FeatureValidationResult<StorageFileRead> quarantineRead = null)
            {
                File = file;
                Diagnostic = diagnostic;
                Write = write;
                Observed = observed;
                Verified = verified;
                ReleaseDiagnostic = releaseDiagnostic;
                QuarantineWrite = quarantineWrite;
                QuarantineRead = quarantineRead;
            }

            public StorageFileId File { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public StorageMutationResult Write { get; }
            public FeatureValidationResult<StorageFileRead> Observed { get; }
            public Staged Verified { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
            public StorageMutationResult QuarantineWrite { get; }
            public FeatureValidationResult<StorageFileRead> QuarantineRead { get; }
        }

        // Consumes the prepared handoff once. A verified result retains its lease for prepublication checks.
        // Failed attempts preserve any evidence and release the lease.
        public StagingResult Stage(Prepared prepared)
        {
            if (prepared == null)
            {
                throw new ArgumentNullException(nameof(prepared));
            }

            var file = StorageFileId.Temporary(prepared.Lease.Operation.OperationId);
            if (!ReferenceEquals(prepared.Writer, this))
            {
                return new StagingResult(file, new FeatureDiagnostic("StorageWritePreparationMismatch", TemporaryField));
            }

            if (!prepared.TryBeginStaging())
            {
                return new StagingResult(file, new FeatureDiagnostic("StorageTemporaryAlreadyAttempted", TemporaryField));
            }

            StagingResult result = null;
            FeatureDiagnostic release = null;
            try
            {
                result = StageUnderLease(prepared, file);
            }
            finally
            {
                if (result == null || result.Verified == null)
                {
                    release = ReleasePublicationLease(prepared.Lease);
                }
            }

            return release == null ? result : new StagingResult(file, result.Diagnostic, result.Write, result.Observed, releaseDiagnostic: release,
                quarantineWrite: result.QuarantineWrite, quarantineRead: result.QuarantineRead);
        }

        private StagingResult StageUnderLease(Prepared prepared, StorageFileId file)
        {
            var operation = prepared.Lease.Operation;
            var diagnostic = CheckPublicationHold(operation.Owner) ?? CheckTicket(operation, prepared.IsActiveTicket);
            if (diagnostic == null && prepared.Publication.Mode == StoragePublishMode.Repair)
            {
                diagnostic = _storage.CheckLease(prepared.Lease)
                    ?? prepared.Observation.Observer.ConfirmUnderLease(prepared.Observation, _storage, prepared.Lease);
            }
            diagnostic = diagnostic ?? operation.Budget.CheckRemaining(0, 0, prepared.StagingTransferBytes);
            if (diagnostic != null)
            {
                return new StagingResult(file, diagnostic);
            }

            if (prepared.DamagedCurrent == null)
            {
                return StageTemporary(prepared, file);
            }

            var quarantine = StorageFileId.Quarantine(operation.OperationId);
            var write = WriteStagedFile(() => _storage.CreateQuarantine(prepared.Lease, prepared.DamagedCurrent.CopyBytes()),
                "StorageQuarantineWriteFailed", QuarantineField);
            var read = ReadVerificationEvidence(() => _storage.Read(operation, quarantine), QuarantineField);
            diagnostic = write.Diagnostic;
            if (write.Status == StorageMutationStatus.Applied)
            {
                diagnostic = (write.ObservedGuarantees & StorageGuarantees.FileFlush) == 0
                    ? new FeatureDiagnostic("StorageQuarantineFlushUnverified", QuarantineField)
                    : VerifyQuarantine(prepared, read) ?? CheckTicket(operation, prepared.IsActiveTicket) ?? _storage.CheckLease(prepared.Lease);
            }

            var temporary = diagnostic == null ? StageTemporary(prepared, file) : new StagingResult(file, diagnostic);
            return new StagingResult(file, temporary.Diagnostic, temporary.Write, temporary.Observed, temporary.Verified,
                quarantineWrite: write, quarantineRead: read);
        }

        private static StorageMutationResult WriteStagedFile(Func<StorageMutationResult> write, string code, string field)
        {
            try
            {
                return write() ?? StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic(code, field, details: "MissingPortResult"));
            }
            catch (Exception error)
            {
                return StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic(code, field, details: error.GetType().Name));
            }
        }

        private StagingResult StageTemporary(Prepared prepared, StorageFileId file)
        {
            var operation = prepared.Lease.Operation;
            var write = WriteStagedFile(() => _storage.CreateTemporary(prepared.Lease, prepared.CopyBytes()),
                "StorageTemporaryWriteFailed", TemporaryField);
            if (write.Status == StorageMutationStatus.NotApplied && write.Diagnostic.Code != "StorageTemporaryExists")
            {
                return new StagingResult(file, write.Diagnostic, write);
            }

            // An interrupted write may leave useful evidence. Observe it without validating it for publication.
            var observed = ReadVerificationEvidence(() => _storage.Read(operation, file), TemporaryField);
            if (write.Status != StorageMutationStatus.Applied)
            {
                return new StagingResult(file, write.Diagnostic, write, observed);
            }

            if ((write.ObservedGuarantees & StorageGuarantees.FileFlush) == 0)
            {
                return new StagingResult(file, new FeatureDiagnostic("StorageTemporaryFlushUnverified", TemporaryField), write, observed);
            }

            var verified = VerifyTemporary(prepared, observed);
            var diagnostic = verified.Error ?? CheckTicket(operation, prepared.IsActiveTicket);
            return diagnostic == null
                ? new StagingResult(file, null, write, observed, new Staged(prepared, file, observed.Value, verified.Value))
                : new StagingResult(file, diagnostic, write, observed);
        }

        private FeatureValidationResult<ProgressSaveEnvelope> VerifyTemporary(Prepared prepared, FeatureValidationResult<StorageFileRead> observed)
        {
            if (!observed.IsValid)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(observed.Error);
            }

            var actual = observed.Value;
            if (!actual.State.Exists)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("StorageTemporaryMissing", TemporaryField));
            }

            byte[] bytes = actual.CopyBytes();
            if (actual.State.Version != prepared.Publication.Temporary.Version || !prepared.MatchesBytes(bytes))
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("StorageTemporaryVersionMismatch", TemporaryField));
            }

            return ValidateRereadCandidate(prepared, bytes, "StorageTemporaryCandidateMismatch", TemporaryField);
        }

        private FeatureValidationResult<ProgressSaveEnvelope> ValidateRereadCandidate(Prepared prepared, byte[] bytes, string mismatchCode, string field)
        {
            if (prepared.ValidateSealedBytes != null) { return prepared.ValidateSealedBytes(bytes, prepared.Work); }

            var owner = prepared.Lease.Operation.Owner;
            var read = _codec.ReadEnvelope(bytes, owner, owner, prepared.Work);
            if (prepared.RecoveryBackup != null)
            {
                var evidence = prepared.RepairEvidence;
                var compatible = _compatibility.Evaluate(read, owner, evidence.Original, prepared.Observation.Target, true, prepared.Work);
                return _compatibility.ValidateRestore(compatible, evidence.VerifiedHistory);
            }

            var candidate = ValidateCandidate(read, owner, prepared.Observation.Target, prepared.OriginalCurrent, prepared.Work);
            if (!candidate.IsValid)
            {
                return candidate;
            }

            // Compare the entire reread candidate's canonical encoding, including capture and ledger.
            var roundTrip = _codec.Encode(candidate.Value, prepared.Work);
            if (!roundTrip.IsValid)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(roundTrip.Error);
            }

            return prepared.MatchesBytes(roundTrip.Value) ? candidate
                : FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic(mismatchCode, field));
        }

        private static FeatureDiagnostic VerifyQuarantine(Prepared prepared, FeatureValidationResult<StorageFileRead> observed)
        {
            if (!observed.IsValid)
            {
                return observed.Error;
            }

            var actual = observed.Value;
            return actual.State.Exists && actual.State.Version == prepared.Publication.Quarantine.Version
                && actual.HasSameBytes(prepared.DamagedCurrent)
                ? null : new FeatureDiagnostic("StorageQuarantineMismatch", QuarantineField);
        }
    }
}
