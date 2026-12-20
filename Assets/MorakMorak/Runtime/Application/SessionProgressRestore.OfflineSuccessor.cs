using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressRestore
    {
        // This changes only the restore selection. The original C and B remain
        // pinned by the observation for both restore and explicit repair.
        public FeatureValidationResult<Result> SelectOfflineSuccessor(Preparation preparation,
            SessionProgressSave.OfflinePublicationOutcome confirmed)
        {
            return Validate(preparation, basis => basis != null && basis.Status == Decision.BackupReady, () =>
            {
                var basis = preparation.Basis;
                var binding = preparation.Ticket.Binding;
                if (confirmed == null || confirmed.Status != ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed)
                {
                    return SuccessorRejected("OfflineSuccessorUnverified");
                }

                var written = confirmed.Finalization.Verification.Publication.Request.Staged.Prepared;
                var backup = basis.File;
                var predecessor = written.OriginalCurrent;
                if (!written.Observation.Observer.UsesStorage(_storage) || binding.Owner.CheckOwner(confirmed.Owner) != null
                    || basis.Observation.Files.Count != 2 || predecessor == null || backup.VerifiedRestore == null
                    || backup.Read.State.Version != predecessor.Read.State.Version
                    || !backup.Read.CopyBytes().SequenceEqual(predecessor.Read.CopyBytes())
                    || !_admission.AllowsRecoverySuccessor(binding, backup.Read.State.Version, confirmed.ConfirmedVersion))
                {
                    return SuccessorRejected("InconsistentSaveHistory");
                }

                var readback = confirmed.ReconciledBasis == null ? confirmed.Finalization.Verification.Current.Value : confirmed.ReconciledBasis.File.Read;
                var candidate = confirmed.ConfirmedEnvelope;
                var source = confirmed.Staging.Settlement == null ? predecessor.ValidationEvidence.Original : confirmed.Staging.Ticket.Binding.Source;
                var compatibility = new ProgressSaveCompatibility();
                var compatible = compatibility.Evaluate(FeatureValidationResult<ProgressSaveEnvelope>.Success(candidate), binding.Owner, source, binding.Source, true);
                var verified = compatibility.ValidateRestore(compatible, written.Candidate, out var proof);
                if (!verified.IsValid) { return FeatureValidationResult<Result>.Failure(verified.Error); }

                var successor = new ObservedFile(StorageFileId.Current, FileStatus.Valid, readback, original: candidate,
                    candidate: candidate, pendingHeadBlock: compatible.PendingHeadBlock, validationEvidence: new Evidence(source, written.Candidate),
                    verifiedRestore: proof);
                if (!IsImmediateSuccessor(successor, backup)) { return SuccessorRejected("InconsistentSaveHistory"); }

                var diagnostic = _observer.Confirm(basis.Observation, preparation.Operation);
                return diagnostic == null ? FeatureValidationResult<Result>.Success(new Result(Decision.SuccessorReady, basis.Observation,
                    successor, writeBlock: basis.WriteBlock, repairBackup: backup)) : FeatureValidationResult<Result>.Failure(diagnostic);
            });
        }

        private static FeatureValidationResult<Result> SuccessorRejected(string code) =>
            FeatureValidationResult<Result>.Failure(new FeatureDiagnostic(code, "#/payload/ledger"));
    }
}
