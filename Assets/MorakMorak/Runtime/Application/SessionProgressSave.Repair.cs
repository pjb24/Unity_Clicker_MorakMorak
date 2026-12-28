using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        // Explicit file repair runs after the restore ticket has completed. It does not adopt a new live save basis.
        public FeatureValidationResult<FinalizationResult> RepairRestoredBackup(ProgressSaveAdmission.Binding binding,
            SessionProgressRestore.Applied restoration)
        {
            const string RepairField = "storage.repair";
            if (binding == null || restoration == null || !ReferenceEquals(binding, restoration.Binding)
                || (restoration.Basis.Status != Decision.BackupReady && restoration.Basis.Status != Decision.SuccessorReady)
                || !restoration.Snapshot.Gameplay.State.Stamp.SameExecution(binding.Session.Current.Gameplay.State.Stamp)
                || !binding.Session.HasSaveForeground || restoration.ReleaseDiagnostic != null)
            {
                return FeatureValidationResult<FinalizationResult>.Failure(new FeatureDiagnostic("StorageRepairApprovalStale", RepairField));
            }

            var basis = restoration.Basis;
            if (!basis.Observation.Observer.UsesStorage(_storage) || !restoration.TryBeginRepair())
            {
                return FeatureValidationResult<FinalizationResult>.Failure(new FeatureDiagnostic("StorageRepairApprovalStale", RepairField));
            }

            var admission = _admission.RequestRepair(binding);
            var ticket = admission.Ticket;
            if (ticket == null) { return FeatureValidationResult<FinalizationResult>.Failure(admission.Diagnostic); }

            var evidence = EvidenceState.Clear;
            bool publishing = false;
            try
            {
                var context = _admission.GetWriteContext(ticket.Operation);
                if (context == null)
                {
                    return FeatureValidationResult<FinalizationResult>.Failure(new FeatureDiagnostic("StorageWriteTicketInactive", RepairField));
                }

                var observed = basis.Observation.Files;
                var request = new Request(ticket.Operation, binding, StoragePublishMode.Repair, basis,
                    observed.First(row => row.File.Equals(StorageFileId.Current)).Read.State, basis.RepairBackup.Read.State, basis.Candidate);
                var prepared = _writer.Prepare(request, context.Target, context.LocalSaveServiceAvailable,
                    _admission.IsActiveWriteTicket, context.EvidenceState);
                if (prepared.Candidate == null)
                {
                    if (prepared.ReleaseDiagnostic != null) { evidence = EvidenceState.UnresolvedEvidence; }
                    return FeatureValidationResult<FinalizationResult>.Failure(prepared.Diagnostic);
                }

                evidence = EvidenceState.UnresolvedEvidence;
                var staged = _writer.Stage(prepared.Candidate);
                if (staged.Verified == null)
                {
                    if (staged.ReleaseDiagnostic == null && staged.QuarantineWrite == null
                        && staged.Observed == null && (staged.Write == null || staged.Write.Status == StorageMutationStatus.NotApplied))
                    {
                        evidence = EvidenceState.Clear;
                    }
                    return FeatureValidationResult<FinalizationResult>.Failure(staged.Diagnostic);
                }

                var ready = _writer.ConfirmForPublication(staged.Verified, _admission.GetWriteContext);
                if (ready.Ready == null) { return FeatureValidationResult<FinalizationResult>.Failure(ready.Diagnostic); }

                publishing = true;
                var final = _writer.FinalizePublication(_writer.VerifyPublication(_writer.Publish(ready.Ready)));
                evidence = final.EvidenceState;
                return FeatureValidationResult<FinalizationResult>.Success(final);
            }
            catch (Exception error)
            {
                evidence = publishing ? EvidenceState.PublicationOutcomeUnknown : EvidenceState.UnresolvedEvidence;
                return FeatureValidationResult<FinalizationResult>.Failure(
                    new FeatureDiagnostic("StorageRepairInterrupted", RepairField, details: error.GetType().Name));
            }
            finally
            {
                _admission.Complete(ticket, evidence);
            }
        }
    }
}
