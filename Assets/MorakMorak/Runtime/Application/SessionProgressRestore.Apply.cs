using System;
using System.Collections.Generic;
using System.Threading;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressRestore
    {
        public sealed class Applied
        {
            private int _repairStarted;

            internal Applied(ProgressSaveAdmission.Binding binding, Result basis, SessionReadSnapshot snapshot, SessionInputToken inputToken, FeatureDiagnostic releaseDiagnostic,
                IReadOnlyList<FeatureDiagnostic> notificationErrors, ProgressSaveAdmission.Intent initialSave, SessionAbsence absence)
            {
                Binding = binding;
                Basis = basis;
                Snapshot = snapshot;
                InputToken = inputToken;
                ReleaseDiagnostic = releaseDiagnostic;
                NotificationErrors = notificationErrors;
                InitialSave = initialSave;
                Absence = absence;
            }

            public Result Basis { get; }
            public SessionReadSnapshot Snapshot { get; }
            public SessionInputToken InputToken { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
            public IReadOnlyList<FeatureDiagnostic> NotificationErrors { get; }
            public ProgressSaveAdmission.Intent InitialSave { get; }
            public SessionAbsence Absence { get; }
            internal ProgressSaveAdmission.Binding Binding { get; }
            internal bool TryBeginRepair() => Interlocked.Exchange(ref _repairStarted, 1) == 0;
        }

        public FeatureValidationResult<Applied> Apply(Preparation preparation, NumericBudget budget = null) =>
            Commit(preparation, null, budget ?? new NumericBudget());

        // Explicit approval is specific to the key shown for this confirmed empty slot.
        public FeatureValidationResult<Applied> StartNewGame(Preparation preparation, ProgressSaveKey expectedOwner, NumericBudget budget = null)
        {
            if (expectedOwner == null) { throw new ArgumentNullException(nameof(expectedOwner)); }
            return Commit(preparation, expectedOwner, budget ?? new NumericBudget());
        }

        private FeatureValidationResult<Applied> Commit(Preparation preparation, ProgressSaveKey newGameOwner, NumericBudget budget)
        {
            var diagnostic = CheckAccess(preparation);
            if (diagnostic != null) { return FeatureValidationResult<Applied>.Failure(diagnostic); }

            diagnostic = CheckBoundary(preparation);
            if (diagnostic != null)
            {
                End(preparation);
                return FeatureValidationResult<Applied>.Failure(diagnostic);
            }

            var basis = preparation.Basis;
            bool newGame = newGameOwner != null;
            if (basis == null || (newGame ? basis.Status != Decision.NoData : basis.Candidate == null))
            {
                return FeatureValidationResult<Applied>.Failure(new FeatureDiagnostic("StorageRestorePhaseMismatch", Field));
            }

            var ticket = preparation.Ticket;
            diagnostic = newGame ? ticket.Binding.Owner.CheckOwner(newGameOwner) : null;
            if (diagnostic != null) { return FeatureValidationResult<Applied>.Failure(diagnostic); }

            var session = ticket.Binding.Session;
            preparation.Busy = true;
            GameSession.PreparedRestore prepared;
            FeatureDiagnostic releaseDiagnostic = null;
            ProgressSaveAdmission.Intent initialSave = null;
            bool inspectingFiles = false;
            var evidence = EvidenceState.Clear;
            try
            {
                if (newGame)
                {
                    diagnostic = ProgressSaveWritePreparation.CheckPublicationCapabilities(_storage, ticket.Binding.Owner, StorageGuarantees.AtomicCreate);
                    if (diagnostic != null) { return FeatureValidationResult<Applied>.Failure(diagnostic); }
                }

                var combined = newGame ? session.PrepareNewGame(ticket, budget) : session.PrepareRestore(ticket, basis, preparation.EntryUtc, budget);
                if (!combined.IsValid) { return FeatureValidationResult<Applied>.Failure(combined.Error); }
                prepared = combined.Value;
                diagnostic = CheckBoundary(preparation);
                if (diagnostic != null) { return FeatureValidationResult<Applied>.Failure(diagnostic); }

                inspectingFiles = true;
                var acquired = _storage.AcquireLease(ticket.Operation);
                if (!acquired.IsValid) { return FeatureValidationResult<Applied>.Failure(acquired.Error); }

                var lease = acquired.Value;
                if (!ReferenceEquals(lease.Operation, ticket.Operation))
                {
                    evidence = EvidenceState.UnresolvedEvidence;
                    return FeatureValidationResult<Applied>.Failure(new FeatureDiagnostic("StorageLeaseMismatch", "storage.lease"));
                }

                try
                {
                    diagnostic = _observer.ConfirmUnderLease(basis.Observation, _storage, lease)
                        ?? (newGame ? ProgressSaveWritePreparation.CheckPublicationCapabilities(_storage,
                            ticket.Binding.Owner, StorageGuarantees.AtomicCreate) : null)
                        ?? _storage.CheckLease(lease)
                        ?? _admission.CommitRestore(ticket, prepared, basis, out initialSave);
                    if (diagnostic != null) { return FeatureValidationResult<Applied>.Failure(diagnostic); }
                }
                finally
                {
                    releaseDiagnostic = ReleaseRestoreLease(lease);
                    if (releaseDiagnostic != null) { evidence = EvidenceState.UnresolvedEvidence; }
                }
            }
            catch (Exception error)
            {
                if (inspectingFiles) { evidence = EvidenceState.UnresolvedEvidence; }
                return FeatureValidationResult<Applied>.Failure(new FeatureDiagnostic("StorageRestoreInterrupted", Field, details: error.GetType().Name));
            }
            finally
            {
                preparation.Busy = false;
                End(preparation, evidence);
            }

            return FeatureValidationResult<Applied>.Success(new Applied(ticket.Binding, basis, prepared.Root.Read, prepared.InputToken,
                releaseDiagnostic, session.NotifyRestore(prepared), initialSave, prepared.Absence));
        }

        private FeatureDiagnostic ReleaseRestoreLease(StorageLease lease)
        {
            const string field = "storage.lease";
            try
            {
                var release = _storage.ReleaseLease(lease);
                if (release != null && release.Status == StorageMutationStatus.Applied) { return null; }
                return (release == null ? null : release.Diagnostic) ?? new FeatureDiagnostic("StorageLeaseReleaseFailed", field);
            }
            catch (Exception error)
            {
                return new FeatureDiagnostic("StorageLeaseReleaseFailed", field, details: error.GetType().Name);
            }
        }
    }
}
