using System;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // One cadence belongs to one session binding. The host evaluates it on the session owner thread.
    public sealed partial class SessionSaveRequests
    {
        private const string Field = "storage.schedule";
        private readonly ProgressSaveAdmission.Binding _binding;
        private readonly SessionProgressSave _save;
        private readonly IMonotonicClockSource _clock;
        private readonly ExactValue _interval;
        private TimePolicy.ClockSample _anchor;
        private object _foregroundEpoch;
        private GameplayStamp.Scope _executionScope;
        private ExactValue _elapsed = ExactValue.Zero;
        private bool _evaluating;
        internal bool HostWritePending { get; set; }
        internal SessionProgressSave Save => _save;
        internal ProgressSaveAdmission.Binding Binding => _binding;
        internal OfflinePolicySource OfflinePolicy { get; set; }

        public SessionSaveRequests(ProgressSaveAdmission.Binding binding, SessionProgressSave save, IMonotonicClockSource clock, SavePolicyProfile policy)
        {
            _binding = binding ?? throw new ArgumentNullException(nameof(binding));
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            var validated = new SavePolicyValidator().Validate(policy);
            if (!validated.IsValid)
            {
                throw new ArgumentException(validated.Error.Code, nameof(policy));
            }

            _interval = validated.Value.AutomaticForegroundIntervalSeconds;
        }

        public enum EvaluationStatus { Waiting, Inactive, Unchanged, Requested, Deferred }

        public sealed class Evaluation
        {
            internal Evaluation(EvaluationStatus status, ProgressSaveAdmission.Result request = null, FeatureDiagnostic diagnostic = null)
            {
                Status = status;
                Request = request;
                Diagnostic = diagnostic;
            }

            public EvaluationStatus Status { get; }
            public ProgressSaveAdmission.Result Request { get; }
            public FeatureDiagnostic Diagnostic { get; }
        }

        public ProgressSaveAdmission.Result RequestManual(string reason) =>
            _delivering ? DeliveryBusyAdmission() : _save.Admission.RequestManualSave(_binding, reason, HostWritePending);

        public ProgressSaveAdmission.Result TakePending()
        {
            if (_delivering) { return DeliveryBusyAdmission(); }
            return HostWritePending
                ? new ProgressSaveAdmission.Result(ProgressSaveAdmission.AdmissionStatus.Deferred,
                    diagnostic: new FeatureDiagnostic("StorageAdmissionBusy", Field))
                : _save.Admission.TakePending(_binding, skipUnchangedAutomatic: !_save.HasUnsavedProgress(_binding));
        }

        public FeatureValidationResult<SessionProgressSave.Work> Seal(ProgressSaveAdmission.Ticket ticket, StoragePublishMode mode,
            ProgressSaveRecovery.Result basis, NumericBudget budget = null)
        {
            if (ticket == null)
            {
                throw new ArgumentNullException(nameof(ticket));
            }

            if (_delivering)
            {
                return FeatureValidationResult<SessionProgressSave.Work>.Failure(DeliveryBusy());
            }

            return ReferenceEquals(ticket.Binding, _binding)
                ? _save.Seal(ticket, mode, basis, budget, observeForeground: !ticket.Intents.All(intent => intent.IsLifecycle),
                    openingPolicy: OfflinePolicy)
                : FeatureValidationResult<SessionProgressSave.Work>.Failure(new FeatureDiagnostic("StorageAdmissionStale", Field));
        }

        public Evaluation EvaluateForeground(NumericBudget budget = null)
        {
            if (_delivering)
            {
                return Deferred(DeliveryBusy());
            }

            var diagnostic = _binding.Check();
            if (diagnostic != null || !_save.Admission.IsCurrentBinding(_binding) || _evaluating)
            {
                return Deferred(diagnostic ?? new FeatureDiagnostic(_evaluating ? "SaveScheduleInProgress" : "StorageAdmissionStale", Field));
            }

            var session = _binding.Session;
            if (!session.HasSaveForeground)
            {
                return new Evaluation(EvaluationStatus.Inactive);
            }

            _evaluating = true;
            try
            {
                return EvaluateSample(session, budget ?? new NumericBudget());
            }
            finally
            {
                _evaluating = false;
            }
        }

        private Evaluation EvaluateSample(GameSession session, NumericBudget budget)
        {
            var epoch = session.SaveForegroundEpoch;
            var execution = session.Current.Gameplay.State.Stamp.Owner;
            var read = ReadClock();
            if (!read.IsValid)
            {
                return Deferred(read.Error);
            }

            if (!ReferenceEquals(epoch, session.SaveForegroundEpoch) || !_save.Admission.IsCurrentBinding(_binding) || !session.HasSaveForeground)
            {
                return Deferred(new FeatureDiagnostic("SaveScheduleContextChanged", Field));
            }

            var sample = read.Value;
            var current = new TimePolicy.ClockSample(sample.Epoch, sample.Counter, sample.Frequency);
            bool sameExecution = ReferenceEquals(execution, _executionScope);
            ExactValue next = sameExecution ? _elapsed : ExactValue.Zero;
            bool due;
            try
            {
                var numbers = new NumericPolicy(budget);
                if (sameExecution && _anchor != null && ReferenceEquals(epoch, _foregroundEpoch))
                {
                    next = numbers.Add(next, new TimePolicy(numbers).MonotonicDelta(_anchor, current));
                }

                due = numbers.Compare(next, _interval) >= 0;
            }
            catch (PolicyException error)
            {
                return Deferred(new FeatureDiagnostic(error.Code, Field));
            }

            _anchor = current;
            _foregroundEpoch = epoch;
            _executionScope = execution;
            // Each evaluated opportunity advances the cadence, including an unchanged or deferred one.
            _elapsed = due ? ExactValue.Zero : next;
            if (!due)
            {
                return new Evaluation(EvaluationStatus.Waiting);
            }

            if (!_save.HasUnsavedProgress(_binding))
            {
                return new Evaluation(EvaluationStatus.Unchanged);
            }

            var request = _save.Admission.RequestAutomaticSave(_binding, HostWritePending);
            return new Evaluation(request.Status == ProgressSaveAdmission.AdmissionStatus.Deferred ? EvaluationStatus.Deferred : EvaluationStatus.Requested,
                request, request.Diagnostic);
        }

        private FeatureValidationResult<MonotonicClockSample> ReadClock()
        {
            try
            {
                var read = _clock.ReadMonotonic();
                if (read == null)
                {
                    return ClockFailure("TimeSourceUnavailable");
                }

                if (!read.IsValid)
                {
                    return read;
                }

                var sample = read.Value;
                if (string.IsNullOrWhiteSpace(sample.Epoch))
                {
                    return ClockFailure("ClockDomainMismatch");
                }

                return sample.Frequency <= 0 ? ClockFailure("InvalidFrequency") : read;
            }
            catch (Exception error)
            {
                return FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic("TimeSourceUnavailable", Field,
                    details: error.GetType().Name));
            }
        }

        private static FeatureValidationResult<MonotonicClockSample> ClockFailure(string code) =>
            FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic(code, Field));

        private static Evaluation Deferred(FeatureDiagnostic diagnostic) => new Evaluation(EvaluationStatus.Deferred, diagnostic: diagnostic);
    }
}
