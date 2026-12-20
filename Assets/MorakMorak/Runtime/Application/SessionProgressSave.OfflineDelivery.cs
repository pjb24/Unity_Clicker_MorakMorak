using System;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        private bool _reportingOfflineSettlement;

        public sealed class OfflineSettlementDelivery
        {
            internal OfflineSettlementDelivery(OfflineAdoptionOutcome settlement, bool notified, FeatureDiagnostic notificationError)
            {
                Settlement = settlement;
                Notified = notified;
                NotificationError = notificationError;
            }

            public OfflineAdoptionOutcome Settlement { get; }
            public bool Notified { get; }
            public FeatureDiagnostic NotificationError { get; }
        }

        // Delivers the original receipt without touching storage, progress, or the active lane.
        public FeatureValidationResult<OfflineSettlementDelivery> ReportOfflineSettlement(OfflineAdoptionOutcome settlement,
            Action<OfflineAdoptionOutcome> notify)
        {
            if (notify == null) { throw new ArgumentNullException(nameof(notify)); }
            if (settlement == null || settlement.Receipt == null || !ReferenceEquals(settlement.Publication.Staging.Owner, this))
            {
                return FeatureValidationResult<OfflineSettlementDelivery>.Failure(new FeatureDiagnostic("OfflineSettlementResultUnavailable", OfflineWriteField));
            }
            var ticket = settlement.Publication.Staging.Ticket;
            var binding = ticket.Binding;
            if (!binding.Session.IsOwnerThread || _reportingOfflineSettlement)
            {
                return FeatureValidationResult<OfflineSettlementDelivery>.Failure(new FeatureDiagnostic(
                    _reportingOfflineSettlement ? "StorageSaveReportingInProgress" : "SessionThreadMismatch", OfflineWriteField));
            }
            var context = binding.Check();
            if (context != null && context.Code == "SessionRequestInProgress")
            {
                return FeatureValidationResult<OfflineSettlementDelivery>.Failure(context);
            }
            if (!ticket.TryDeliverResult())
            {
                return FeatureValidationResult<OfflineSettlementDelivery>.Failure(new FeatureDiagnostic("StorageSaveResultAlreadyDelivered", OfflineWriteField));
            }

            if (context != null || !_admission.IsCurrentBinding(binding))
            {
                return FeatureValidationResult<OfflineSettlementDelivery>.Success(new OfflineSettlementDelivery(settlement, false, null));
            }
            _reportingOfflineSettlement = true;
            try
            {
                notify(settlement);
                return FeatureValidationResult<OfflineSettlementDelivery>.Success(new OfflineSettlementDelivery(settlement, true, null));
            }
            catch (Exception error)
            {
                var diagnostic = new FeatureDiagnostic("StorageSaveNotificationFailed", OfflineWriteField,
                    targetId: settlement.OperationId.ToString("N"), details: error.GetType().Name);
                return FeatureValidationResult<OfflineSettlementDelivery>.Success(new OfflineSettlementDelivery(settlement, false, diagnostic));
            }
            finally { _reportingOfflineSettlement = false; }
        }
    }
}
