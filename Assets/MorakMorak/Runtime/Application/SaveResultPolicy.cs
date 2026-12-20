using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Application
{
    public enum SaveFollowUp
    {
        None,
        NextForegroundOpportunity,
        ActionRequired,
        RecoveryRequired
    }

    internal static class SaveResultPolicy
    {
        internal static SaveFollowUp Classify(SessionProgressSave.Outcome outcome)
        {
            if (outcome.Evidence != EvidenceState.Clear || outcome.Status == PublicationStatus.OutcomeUnknown)
            {
                return SaveFollowUp.RecoveryRequired;
            }

            if (outcome.Status == PublicationStatus.WriteConfirmed)
            {
                return SaveFollowUp.None;
            }

            // Only the in-process pre-acquisition collision has both a known cause and no file effects.
            if (outcome.Staging == null && outcome.Prepublication == null && outcome.Finalization == null
                && outcome.Diagnostic != null && outcome.Diagnostic.Code == "StorageLeaseUnavailable"
                && outcome.Diagnostic.Details == "ActiveLease" && outcome.ReleaseDiagnostic == null)
            {
                return SaveFollowUp.NextForegroundOpportunity;
            }

            return ClassifyFailure(outcome.Diagnostic);
        }

        internal static SaveFollowUp ClassifyFailure(FeatureDiagnostic diagnostic)
        {
            switch (diagnostic == null ? null : diagnostic.Code)
            {
                case null:
                case "StorageWriteTicketInactive":
                case "StorageAdmissionStale":
                case "StorageSaveWorkUnavailable":
                case "StorageNewGameApprovalRequired":
                case "SessionClosed":
                    return SaveFollowUp.None;
                case "StaleSaveCapture":
                case "OfflineSettlementRequired":
                    return SaveFollowUp.NextForegroundOpportunity;
                case "OutcomeUnknown":
                case "StorageRecoveryEvidenceHeld":
                case "StorageMaintenanceRequired":
                case "StorageExplicitRecoveryRequired":
                    return SaveFollowUp.RecoveryRequired;
                default:
                    return SaveFollowUp.ActionRequired;
            }
        }

        internal static EvidenceState FailureEvidence(FeatureDiagnostic diagnostic)
        {
            if (ClassifyFailure(diagnostic) != SaveFollowUp.RecoveryRequired)
            {
                return EvidenceState.Clear;
            }

            return diagnostic.Code == "OutcomeUnknown" ? EvidenceState.PublicationOutcomeUnknown : EvidenceState.UnresolvedEvidence;
        }
    }
}
