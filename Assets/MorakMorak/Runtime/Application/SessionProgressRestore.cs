using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    // Prepare on the session owner thread. The caller must end a preparation it does not use.
    public sealed partial class SessionProgressRestore
    {
        private const string Field = "restore";
        private readonly ProgressSaveAdmission _admission;
        private readonly IStoragePort _storage;
        private readonly ProgressSaveStorageObserver _observer;
        private readonly ProgressSaveRecovery _recovery = new ProgressSaveRecovery();

        public SessionProgressRestore(ProgressSaveAdmission admission, IStoragePort storage, IProgressSaveDocumentCodec codec)
        {
            _admission = admission ?? throw new ArgumentNullException(nameof(admission));
            _observer = new ProgressSaveStorageObserver(storage, codec);
            _storage = storage;
        }

        public sealed class Preparation
        {
            internal Preparation(SessionProgressRestore coordinator, ProgressSaveAdmission.Ticket ticket, ProgressSaveObservation entryUtc)
            {
                Coordinator = coordinator;
                Ticket = ticket;
                EntryUtc = entryUtc;
            }

            internal SessionProgressRestore Coordinator { get; }
            internal ProgressSaveAdmission.Ticket Ticket { get; }
            internal bool Busy { get => Ticket.RestoreBusy; set => Ticket.RestoreBusy = value; }
            internal bool Ended { get; set; }
            public StorageOperation Operation => Ticket.Operation;
            public ProgressSaveObservation EntryUtc { get; }
            public Result Basis { get; internal set; }
        }

        public FeatureValidationResult<Preparation> Begin(ProgressSaveAdmission.Binding binding, ProgressSaveKey expectedOwner, string reason)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            if (expectedOwner == null) { throw new ArgumentNullException(nameof(expectedOwner)); }

            var diagnostic = binding.Owner.CheckOwner(expectedOwner);
            if (diagnostic != null)
            {
                return FeatureValidationResult<Preparation>.Failure(diagnostic);
            }

            var request = _admission.RequestRestore(binding, reason);
            if (request.Status != ProgressSaveAdmission.AdmissionStatus.Started)
            {
                return FeatureValidationResult<Preparation>.Failure(request.Diagnostic);
            }

            var ticket = request.Ticket;
            diagnostic = binding.Session.EnterRestoreBoundary(ticket);
            if (diagnostic != null)
            {
                _admission.Complete(ticket);
                return FeatureValidationResult<Preparation>.Failure(diagnostic);
            }

            var preparation = new Preparation(this, ticket, binding.Session.CaptureRestartUtc());
            diagnostic = CheckBoundary(preparation);
            if (diagnostic != null)
            {
                End(preparation);
                return FeatureValidationResult<Preparation>.Failure(diagnostic);
            }

            return FeatureValidationResult<Preparation>.Success(preparation);
        }

        public FeatureValidationResult<Result> Read(Preparation preparation,
            Func<StorageFileId, StorageFileState, ProgressSaveEnvelope, FeatureValidationResult<Evidence>> resolveEvidence = null) =>
            Read(preparation, resolveEvidence, productStartup: false);

        public FeatureValidationResult<Result> ReadProductStartup(Preparation preparation) =>
            Read(preparation, null, productStartup: true);

        private FeatureValidationResult<Result> Read(Preparation preparation,
            Func<StorageFileId, StorageFileState, ProgressSaveEnvelope, FeatureValidationResult<Evidence>> resolveEvidence, bool productStartup)
        {
            return Validate(preparation, basis => basis == null, () =>
            {
                var pinned = _admission.GetOfflineRestoreBasis(preparation.Ticket);
                var source = preparation.Ticket.Binding.Source;
                var observation = productStartup && pinned == null
                    ? _observer.ObserveStartup(preparation.Operation, source)
                    : _observer.Observe(preparation.Operation, source, true,
                        pinned == null ? resolveEvidence : (file, state, _) => ResolveOfflineRestoreEvidence(pinned, file, state));
                var diagnostic = observation.ReleaseDiagnostic ?? observation.Diagnostic ?? CheckBoundary(preparation);
                if (diagnostic != null)
                {
                    return FeatureValidationResult<Result>.Failure(diagnostic);
                }

                var decided = _recovery.Decide(observation, preparation.Ticket.Binding.Source, true, EvidenceState.Clear);
                if (pinned != null && (decided.Status != Decision.ReadReady || decided.WriteBlock != null || !MatchesOfflineRestore(pinned, observation)))
                {
                    return FeatureValidationResult<Result>.Failure(decided.Diagnostic
                        ?? new FeatureDiagnostic("StoragePublicationEvidenceMismatch", Field));
                }
                if (productStartup && pinned == null && decided.Status == Decision.ReadReady
                    && decided.Candidate.Payload.Ledger.GenerationSequence > 1)
                {
                    var backup = observation.Files.SingleOrDefault(row => row.File.Equals(StorageFileId.PreviousNormal));
                    if (backup == null || backup.Status != FileStatus.Valid || !IsImmediateSuccessor(decided.File, backup))
                    {
                        return FeatureValidationResult<Result>.Failure(new FeatureDiagnostic("CompatibilityReviewRequired",
                            "#/payload/ledger", details: "VerifiedPredecessorUnavailable"));
                    }
                }
                return FromDecision(decided);
            });
        }

        private static FeatureValidationResult<Evidence> ResolveOfflineRestoreEvidence(Result pinned, StorageFileId file, StorageFileState state)
        {
            var expected = pinned.Observation.Files.SingleOrDefault(row => row.File.Equals(file));
            return expected != null && expected.Read.State.Version == state.Version && expected.ValidationEvidence != null
                ? FeatureValidationResult<Evidence>.Success(expected.ValidationEvidence)
                : FeatureValidationResult<Evidence>.Failure(new FeatureDiagnostic("StoragePublicationEvidenceMismatch", Field));
        }

        private static bool MatchesOfflineRestore(Result pinned, Observation observed)
        {
            if (pinned.Observation.Files.Count != observed.Files.Count) { return false; }
            foreach (var file in observed.Files)
            {
                var expected = pinned.Observation.Files.SingleOrDefault(row => row.File.Equals(file.File));
                if (expected == null || file.Status != FileStatus.Valid || file.Read.State.Version != expected.Read.State.Version
                    || !file.Read.CopyBytes().SequenceEqual(expected.Read.CopyBytes())) { return false; }
            }
            return true;
        }

        public FeatureValidationResult<Result> SelectBackup(Preparation preparation, string expectedReadVersion)
        {
            return Validate(preparation, basis => basis != null && basis.Status == Decision.BackupAvailable, () =>
                FromDecision(_recovery.SelectBackup(preparation.Basis, expectedReadVersion, preparation.Ticket.Binding.Source, true, EvidenceState.Clear)));
        }

        // Check the pinned bytes/versions and the exact session boundary before handing the basis to a later commit.
        public FeatureValidationResult<Result> Revalidate(Preparation preparation)
        {
            return Validate(preparation, basis => basis != null && basis.Status != Decision.BackupAvailable, () =>
            {
                var basis = preparation.Basis;
                var diagnostic = _observer.Confirm(basis.Observation);
                return diagnostic == null ? FeatureValidationResult<Result>.Success(basis) : FeatureValidationResult<Result>.Failure(diagnostic);
            });
        }

        public FeatureDiagnostic Cancel(Preparation preparation)
        {
            var diagnostic = CheckAccess(preparation);
            if (diagnostic == null)
            {
                End(preparation);
            }

            return diagnostic;
        }

        private FeatureValidationResult<Result> Validate(Preparation preparation, Predicate<Result> allowed,
            Func<FeatureValidationResult<Result>> inspect)
        {
            var diagnostic = CheckAccess(preparation);
            if (diagnostic != null)
            {
                return FeatureValidationResult<Result>.Failure(diagnostic);
            }

            diagnostic = CheckBoundary(preparation);
            if (diagnostic != null)
            {
                End(preparation);
                return FeatureValidationResult<Result>.Failure(diagnostic);
            }

            if (!allowed(preparation.Basis))
            {
                return FeatureValidationResult<Result>.Failure(new FeatureDiagnostic("StorageRestorePhaseMismatch", Field));
            }

            preparation.Busy = true;
            FeatureValidationResult<Result> inspected;
            try
            {
                inspected = inspect();
            }
            catch (Exception error)
            {
                End(preparation, EvidenceState.UnresolvedEvidence);
                return FeatureValidationResult<Result>.Failure(new FeatureDiagnostic("StorageRestoreReadFailed", Field, details: error.GetType().Name));
            }
            finally
            {
                preparation.Busy = false;
            }

            diagnostic = inspected.Error ?? CheckBoundary(preparation);
            if (diagnostic != null)
            {
                var evidence = diagnostic.Code == "StorageLeaseReleaseFailed" ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear;
                End(preparation, evidence);
                return FeatureValidationResult<Result>.Failure(diagnostic);
            }

            preparation.Basis = inspected.Value;
            return inspected;
        }

        private FeatureDiagnostic CheckAccess(Preparation preparation)
        {
            if (preparation == null || !ReferenceEquals(preparation.Coordinator, this))
            {
                return new FeatureDiagnostic("StorageRestoreTicketUnavailable", Field);
            }

            if (!preparation.Ticket.Binding.Session.IsOwnerThread)
            {
                return new FeatureDiagnostic("SessionThreadMismatch", Field);
            }

            if (preparation.Ended || preparation.Busy)
            {
                return new FeatureDiagnostic(preparation.Ended ? "StorageRestoreTicketUnavailable" : "SessionRestoreInProgress", Field);
            }

            return null;
        }

        private FeatureDiagnostic CheckBoundary(Preparation preparation)
        {
            var ticket = preparation.Ticket;
            return ticket.Binding.Session.CheckRestoreBoundary(ticket) ?? (_admission.IsActiveTicket(ticket.Operation)
                ? null : new FeatureDiagnostic("StaleRestoreTarget", Field));
        }

        private void End(Preparation preparation, EvidenceState evidence = EvidenceState.Clear)
        {
            preparation.Ended = true;
            preparation.Basis = null;
            var ticket = preparation.Ticket;
            ticket.Binding.Session.ExitRestoreBoundary(ticket);
            _admission.Complete(ticket, evidence);
        }

        private static FeatureValidationResult<Result> FromDecision(Result basis) =>
            basis.Status == Decision.Held ? FeatureValidationResult<Result>.Failure(basis.Diagnostic)
                : FeatureValidationResult<Result>.Success(basis);
    }
}
