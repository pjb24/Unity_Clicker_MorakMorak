using MorakMorak.Application;
using MorakMorak.Contracts;

namespace MorakMorak.Bootstrap
{
    public sealed partial class PrototypeProductController
    {
        public enum StartupChoiceKind { NewGame, PreviousNormal }

        public sealed class StartupChoice
        {
            internal StartupChoice(ProgressSaveKey owner, StartupChoiceKind kind, string readVersion)
            {
                Owner = owner;
                Kind = kind;
                ReadVersion = readVersion;
            }

            public ProgressSaveKey Owner { get; }
            public StartupChoiceKind Kind { get; }
            public string ReadVersion { get; }
        }

        private PrototypeProductComposition _pending;
        private SessionProgressRestore.Preparation _preparation;
        public StartupChoice PendingStartup { get; private set; }

        public FeatureValidationResult<PrototypeProductComposition> InspectStartup(string profile, string graph, string registry,
            string configuration, IPrototypePolicySource policy, IClockSource clock, PrototypeProductPolicies.Inputs progressPolicies,
            string slotId, IStoragePort progressStorage) =>
            Initialize(profile, graph, registry, configuration, policy, clock, progressPolicies, slotId, progressStorage, inspectStorage: true);

        private FeatureValidationResult<PrototypeProductComposition> Inspect(PrototypeProductComposition candidate)
        {
            var progress = candidate.Progress;
            if (progress == null) { return Fail("ProductStorageUnavailable"); }
            var begun = progress.Restore.Begin(progress.Binding, candidate.ProgressOwner, "ProductStartup");
            if (!begun.IsValid) { return Failure(begun.Error); }
            var read = progress.Restore.ReadProductStartup(begun.Value);
            if (!read.IsValid) { return Failure(read.Error); }

            if (read.Value.Status == ProgressSaveRecovery.Decision.ReadReady)
            {
                return PublishApplied(candidate, progress.Restore.Apply(begun.Value));
            }
            if (read.Value.Status != ProgressSaveRecovery.Decision.NoData && read.Value.Status != ProgressSaveRecovery.Decision.BackupAvailable)
            {
                return Fail("ProductStartupRecoveryHeld");
            }

            if (read.Value.Status == ProgressSaveRecovery.Decision.NoData)
            {
                var capability = candidate.CheckProgressPublication(StorageGuarantees.AtomicCreate);
                if (capability != null) { return Failure(capability); }
            }

            _pending = candidate;
            _preparation = begun.Value;
            PendingStartup = new StartupChoice(candidate.ProgressOwner,
                read.Value.Status == ProgressSaveRecovery.Decision.NoData ? StartupChoiceKind.NewGame : StartupChoiceKind.PreviousNormal,
                read.Value.ReadVersion);
            return Fail("ProductStartupChoiceRequired");
        }

        public FeatureValidationResult<PrototypeProductComposition> ConfirmStartup(StartupChoice choice)
        {
            var blocked = CheckInitialization();
            if (blocked != null) { return blocked; }
            if (choice == null || !ReferenceEquals(choice, PendingStartup)) { return Fail("ProductStartupChoiceStale"); }

            _busy = true;
            var candidate = _pending;
            var preparation = _preparation;
            ClearPending();
            try
            {
                var restore = candidate.Progress.Restore;
                if (choice.Kind == StartupChoiceKind.NewGame)
                {
                    return PublishApplied(candidate, restore.StartNewGame(preparation, choice.Owner));
                }
                var selected = restore.SelectBackup(preparation, choice.ReadVersion);
                return selected.IsValid ? PublishApplied(candidate, restore.Apply(preparation)) : Failure(selected.Error);
            }
            finally
            {
                try { DisposeUnpublished(candidate); }
                finally { _busy = false; }
            }
        }

        public bool CancelStartup(StartupChoice choice)
        {
            if (_busy || choice == null || !ReferenceEquals(choice, PendingStartup)) { return false; }
            _busy = true;
            try { ReleasePending(); }
            finally { _busy = false; }
            return true;
        }

        private FeatureValidationResult<PrototypeProductComposition> PublishApplied(PrototypeProductComposition candidate,
            FeatureValidationResult<SessionProgressRestore.Applied> applied)
        {
            if (!applied.IsValid) { return Failure(applied.Error); }
            if (applied.Value.ReleaseDiagnostic != null) { return Failure(applied.Value.ReleaseDiagnostic); }
            candidate.StartupProgress = applied.Value;
            return Publish(candidate);
        }

        private void ReleasePending()
        {
            var candidate = _pending;
            var preparation = _preparation;
            ClearPending();
            if (candidate == null) { return; }
            try { candidate.Progress.Restore.Cancel(preparation); }
            finally { candidate.Dispose(); }
        }

        private void ClearPending()
        {
            _pending = null;
            _preparation = null;
            PendingStartup = null;
        }
    }
}
