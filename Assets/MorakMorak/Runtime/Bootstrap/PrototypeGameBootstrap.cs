using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEngine;

namespace MorakMorak.Bootstrap
{
    [DisallowMultipleComponent]
    public sealed class PrototypeGameBootstrap : MonoBehaviour
    {
        internal const string ProgressPolicyResource = "ProgressPolicies/";
        private const string PrototypeSlotId = "slot-0001";
        private const string StorageField = "bootstrap.storage";
        private static readonly ProgressSaveAdmission ProgressAdmission = new ProgressSaveAdmission();
        private static readonly Lazy<FeatureValidationResult<IStoragePort>> ProgressStorage = new Lazy<FeatureValidationResult<IStoragePort>>(
            () => CreatePlatformProgressStorage(UnityEngine.Application.persistentDataPath));
        [SerializeField] private TextAsset _identifierProfile = null;
        [SerializeField] private TextAsset _featureGraph = null;
        [SerializeField] private TextAsset _gameRegistry = null;
        [SerializeField] private TextAsset _configuration = null;
        [SerializeField] private TextAsset _policy = null;
        [SerializeField] private SessionLifecycleHost _host = null;
        private PrototypeProductController _controller;
        private string _startupSlotId = PrototypeSlotId;
        private bool _started;
        private bool _restartRequested;
        private bool _quitting;
        private string _repairStatus;
        public PrototypeProductComposition Current { get { return _controller == null ? null : _controller.Current; } }
        public PrototypeProductController.StartupChoice PendingStartup => _controller == null ? null : _controller.PendingStartup;
        public PrototypeProductController.RepairChoice PendingRepair => _controller == null ? null : _controller.PendingRepair;
        public FeatureDiagnostic LastInitializationError { get; private set; }
        internal Func<FeatureValidationResult<IStoragePort>> ResolveProgressStorage { get; set; } = () => ProgressStorage.Value;

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void DisableDevelopmentOverlays()
        {
            Debug.developerConsoleEnabled = false;
            UnityEngine.Rendering.Watermark.showDeveloperWatermark = false;
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string SaveRotationEvidenceExtra = "morakmorak.saveRotationEvidence";
        private const int RestoreReceiptLogLimit = 16;
        private bool _reportSaveRotationEvidence;
        private SessionProgressSave.Outcome _reportedSaveOutcome;
        private SessionProgressRestore.Applied _reportedStartup;
        private FeatureDiagnostic _reportedOfflineDiagnostic;
        private SessionProgressSave.OfflineAdoptionOutcome _reportedSettlement;
#endif

        private void Start()
        {
            _started = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            _reportSaveRotationEvidence = ReadSaveRotationEvidenceFlag();
            if (_reportSaveRotationEvidence) { Debug.Log("[AndroidSaveRotation] observation=enabled"); }
#endif
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            _startupSlotId = AndroidSaveVerification.SlotId;
            ConfigureAndroidSaveVerification();
#endif
            InspectStartup(_startupSlotId);
        }

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
        private static int _verificationConfigured;

        private static void ConfigureAndroidSaveVerification()
        {
            if (Interlocked.Exchange(ref _verificationConfigured, 1) != 0) { return; }

            string command = null;
            string api = "unavailable";
            try
            {
                api = ReadAndroidApiLevel().ToString(CultureInfo.InvariantCulture);
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity == null ? null : activity.Call<AndroidJavaObject>("getIntent");
                if (intent != null) { command = intent.Call<string>("getStringExtra", AndroidSaveVerification.IntentExtra); }
            }
            catch (AndroidJavaException error)
            {
                Debug.LogWarning("[MorakMorak.SaveVerification] startup-probe-failed " + error.Message);
            }

            bool accepted = AndroidSaveVerification.Configure(command, message => Debug.Log(message));
            Debug.Log($"[MorakMorak.SaveVerification] app={UnityEngine.Application.identifier} slot={AndroidSaveVerification.SlotId}"
                + $" api={api}"
                + $" processArchitecture={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}"
                + $" selection={(accepted ? command ?? "observe" : "rejected")}");
        }
#endif

        private void OnEnable() { _restartRequested = _started && !_quitting; }

        private void Update()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_reportSaveRotationEvidence) { ReportSaveRotationEvidence(); }
#endif
            if (!_restartRequested || (_host != null && (!_host.isActiveAndEnabled || _host.IsApplicationPaused))) { return; }
            _restartRequested = false;
            InspectStartup(_startupSlotId);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool ReadSaveRotationEvidenceFlag()
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity == null ? null : activity.Call<AndroidJavaObject>("getIntent");
                return intent != null && intent.Call<bool>("getBooleanExtra", SaveRotationEvidenceExtra, false);
            }
            catch (AndroidJavaException error)
            {
                Debug.LogWarning("[AndroidSaveRotation] intent-error=" + error.GetType().Name);
                return false;
            }
        }

        private void ReportSaveRotationEvidence()
        {
            var product = Current;
            if (product == null) { return; }
            var binding = product.Binding;
            ReportAndroidRestore(product);
            var settlement = binding.LastOfflineSettlement;
            if (settlement != null && !ReferenceEquals(settlement, _reportedSettlement))
            {
                _reportedSettlement = settlement;
                var receipt = settlement.Receipt;
                if (receipt != null)
                {
                    var ledger = settlement.Publication.ConfirmedEnvelope.Payload.Ledger;
                    ReportAndroidReceipt(ledger, receipt, $"adopted operation={settlement.OperationId:N}"
                        + $" current={settlement.Publication.ConfirmedVersion} acquired={settlement.Acquired}");
                }
            }
            var offlineDiagnostic = binding.LastOfflineDiagnostic;
            if (!ReferenceEquals(offlineDiagnostic, _reportedOfflineDiagnostic))
            {
                _reportedOfflineDiagnostic = offlineDiagnostic;
                if (offlineDiagnostic != null)
                {
                    Debug.LogWarning($"[AndroidSaveRestore] offline={offlineDiagnostic.Code} field={offlineDiagnostic.Field}");
                }
            }

            var outcome = binding.LastSaveOutcome;
            if (outcome == null || ReferenceEquals(outcome, _reportedSaveOutcome)) { return; }
            _reportedSaveOutcome = outcome;

            if (outcome.Status != ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed
                || outcome.Evidence != ProgressSaveRecovery.EvidenceState.Clear)
            {
                var diagnostic = binding.LastSaveDiagnostic;
                Debug.LogWarning($"[AndroidSaveRotation] status={outcome.Status} evidence={outcome.Evidence}"
                    + $" diagnostic={(diagnostic == null ? "none" : diagnostic.Code)}");
                return;
            }
            if (outcome.Finalization == null) { return; }
            var verification = outcome.Finalization.Verification;
            var request = verification.Publication.Request.Publication;
            if (request.Mode != StoragePublishMode.Rotate) { return; }

            // W6 has reread the candidate and compared the backup byte for byte with the original current.
            var payload = verification.VerifiedCurrent.Payload;
            var owner = request.Operation.Owner;
            Debug.Log($"[AndroidSaveRotation] game={owner.GameId} slot={owner.SlotId} operation={request.Operation.OperationId:N}"
                + $" status=WriteConfirmed generation={payload.Ledger.GenerationSequence}"
                + $" candidate={request.Temporary.Version} current={verification.Current.Value.State.Version}"
                + $" priorCurrent={request.Current.Version} priorBackup={request.PreviousNormal.Version ?? "none"} backup={verification.Previous.Value.State.Version}"
                + FormatAndroidSaveState(payload));
        }

        private void ReportAndroidRestore(PrototypeProductComposition product)
        {
            var startup = product.StartupProgress;
            if (startup == null || ReferenceEquals(startup, _reportedStartup)) { return; }
            _reportedStartup = startup;
            var basis = startup.Basis;
            var candidate = basis.Candidate;
            if (candidate == null) { return; }

            var owner = product.ProgressOwner;
            var current = basis.Observation.Files.FirstOrDefault(file => file.File.Role == StorageFileRole.Current);
            var backup = basis.Observation.Files.FirstOrDefault(file => file.File.Role == StorageFileRole.PreviousNormal);
            Debug.Log($"[AndroidSaveRestore] game={owner.GameId} slot={owner.SlotId} basis={basis.Status}"
                + $" generation={candidate.Payload.Ledger.GenerationSequence}"
                + $" current={(current == null || current.Read == null ? "unobserved" : current.Read.State.Version ?? "none")}"
                + $" backup={(backup == null || backup.Read == null ? "unobserved" : backup.Read.State.Version ?? "none")}"
                + $" writeBlock={(basis.WriteBlock == null ? "none" : basis.WriteBlock.Code)}"
                + FormatAndroidSaveState(candidate.Payload));

            var ledger = candidate.Payload.Ledger;
            int omitted = Math.Max(0, ledger.Receipts.Count - RestoreReceiptLogLimit);
            Debug.Log($"[AndroidOfflineReceipt] restored generation={ledger.GenerationSequence}"
                + $" detailedReceipts={ledger.Receipts.Count} omitted={omitted}"
                + $" retiredThrough={ledger.Checkpoint.RetiredThroughIntervalOrdinal}"
                + $" checkpointConsumed={ledger.Checkpoint.ConsumedOfflineSeconds}");
            foreach (var receipt in ledger.Receipts.Skip(omitted))
            {
                ReportAndroidReceipt(ledger, receipt, "restored");
            }
        }

        private static void ReportAndroidReceipt(ProgressSaveLedger ledger, ProgressSaveLedger.SettlementReceipt receipt, string context)
        {
            var span = receipt.Span;
            var interval = ledger.Intervals.FirstOrDefault(entry => entry.Ordinal == span.IntervalOrdinal);
            var approved = interval == null ? "unknown" : string.Join(",", interval.Spans
                .Where(entry => entry.Disposition == ProgressSaveLedger.DispositionKind.Approved)
                .Select(entry => $"{entry.RawFrom}-{entry.RawTo}"));
            var production = string.Join(",", receipt.AutomationDeltas.Select(delta => $"{delta.ContentId}:{delta.Produced}"));
            Debug.Log($"[AndroidOfflineReceipt] {context} generation={ledger.GenerationSequence} receiptGeneration={receipt.GenerationId}"
                + $" interval={span.IntervalOrdinal} from={span.From} to={span.To}"
                + $" startUtcTicks={(interval == null ? null : interval.Start.UtcTicks)}"
                + $" endUtcTicks={(interval == null || interval.End == null ? null : interval.End.UtcTicks)}"
                + $" approved={approved} consumed={(interval == null ? "unknown" : interval.Consumed.ToString())}"
                + $" production={production}");
        }

        private static string FormatAndroidSaveState(ProgressSavePayload payload)
        {
            var automations = string.Join(",", payload.State.Automations.Select(automation =>
                $"{automation.ContentId}:{automation.Owned}:{automation.PurchaseIndex}:{string.Join("|", automation.Groups.Select(group => group.Progress))}"));
            return $" balance={payload.State.Balance} automations={automations}"
                + $" utcTicks={payload.Observation.UtcTicks} nextInterval={payload.Ledger.NextIntervalOrdinal}";
        }
#endif

        public FeatureValidationResult<PrototypeProductComposition> InitializeNewGame() =>
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            InitializeNewGame(AndroidSaveVerification.SlotId);
#else
            InitializeNewGame(PrototypeSlotId);
#endif

        public FeatureValidationResult<PrototypeProductComposition> InitializeNewGame(string slotId)
        {
            var choice = PendingStartup;
            return choice != null && choice.Kind == PrototypeProductController.StartupChoiceKind.NewGame && choice.Owner.SlotId == slotId
                ? ConfirmStartup(choice) : Fail("ProductEmptySlotSelectionRequired", "bootstrap.startup");
        }

        public FeatureValidationResult<PrototypeProductComposition> ConfirmStartup(PrototypeProductController.StartupChoice choice)
        {
            if (_host != null && _host.IsApplicationPaused) { return PausedStartup(); }
            return _controller == null ? Fail("ProductStartupChoiceStale", "bootstrap.startup") : Record(_controller.ConfirmStartup(choice));
        }

        public FeatureValidationResult<PrototypeProductComposition> InspectStartup(string slotId)
        {
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            if (slotId != AndroidSaveVerification.SlotId) { return Fail("SaveVerificationSlotRequired", "bootstrap.startup"); }
#endif
            if (_quitting || !isActiveAndEnabled || _host == null || !_host.isActiveAndEnabled) { return Fail("MissingProductHost", "bootstrap.host"); }
            if (Current != null && Current.Binding.Lifecycle.State != "Closed") { return Fail("LiveConfigurationChangeNotSupported", "bootstrap.lifetime"); }
            if (PendingStartup != null && PendingStartup.Owner.SlotId != slotId) { return Fail("ProductStartupChoiceRequired", "bootstrap.startup"); }
            _startupSlotId = slotId;
            if (_host.IsApplicationPaused) { return DeferStartup(); }
            _restartRequested = false;
            var profile = ReadText(_identifierProfile, "bootstrap.identifierProfile");
            if (!profile.IsValid) { return Failure(profile.Error); }
            var graph = ReadText(_featureGraph, "bootstrap.featureGraph");
            if (!graph.IsValid) { return Failure(graph.Error); }
            var registry = ReadText(_gameRegistry, "bootstrap.gameRegistry");
            if (!registry.IsValid) { return Failure(registry.Error); }
            var configuration = ReadText(_configuration, "bootstrap.configuration");
            if (!configuration.IsValid) { return Failure(configuration.Error); }
            if (_policy == null) { return Fail("MissingProductAsset", "bootstrap.policy"); }
            var storage = ResolveProgressStorage();
            if (_host.IsApplicationPaused) { return DeferStartup(); }
            if (!storage.IsValid) { return Failure(storage.Error); }
            if (_controller == null || _controller.IsDisposed)
            {
                var owner = SynchronizationContext.Current;
                _controller = owner == null ? new PrototypeProductController(_host, ProgressAdmission)
                    : new PrototypeProductController(_host, ProgressAdmission, work => Task.Run(work), complete => owner.Post(_ => complete(), null));
            }
            return Record(_controller.InspectStartup(profile.Value, graph.Value, registry.Value, configuration.Value,
                new PrototypePolicyTextAssetSource(_policy, new PrototypePolicyJsonCodec(), "product-policy:" + _policy.name), new StopwatchClockSource(),
                LoadProgressPolicies(), slotId, storage.Value));
        }

        private FeatureValidationResult<PrototypeProductComposition> Record(FeatureValidationResult<PrototypeProductComposition> result)
        {
            var error = result.IsValid || result.Error.Code == "ProductStartupChoiceRequired" ? null : result.Error;
            if (error != null && error.Code == "SessionHostSuspended" && error.Field == "host.binding")
            {
                _restartRequested = true;
                LastInitializationError = null;
                return result;
            }
            LastInitializationError = error;
            if (error != null) { Debug.LogError("[PrototypeGameBootstrap] " + error.Code + " Field=" + error.Field, this); }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_reportSaveRotationEvidence && error != null && error.Code == "CompatibilityReviewRequired" && error.Field == "#/payload/ledger")
            {
                Debug.LogWarning($"[AndroidSaveRestore] ledgerReview={error.Details ?? "unspecified"}");
            }
#endif
            return result;
        }

        private static FeatureValidationResult<PrototypeProductComposition> PausedStartup() =>
            FeatureValidationResult<PrototypeProductComposition>.Failure(new FeatureDiagnostic("SessionHostSuspended", "host.binding"));

        private FeatureValidationResult<PrototypeProductComposition> DeferStartup()
        {
            _restartRequested = PendingStartup == null;
            LastInitializationError = null;
            return PausedStartup();
        }

        internal bool CanShowRepairPrompt => _host != null && _host.isActiveAndEnabled && !_host.IsApplicationPaused;
        internal string RepairStatus => _repairStatus;
        internal void RetryStartup() => InspectStartup(_startupSlotId);
        internal void DismissRepairStatus() => _repairStatus = null;

        internal void ConfirmSaveRepair()
        {
            var choice = PendingRepair;
            if (!CanShowRepairPrompt || choice == null) { return; }

            var result = _controller.ConfirmRepair(choice);
            if (result.IsValid && result.Value.Status == ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed)
            {
                var release = result.Value.ReleaseDiagnostic;
                _repairStatus = release == null ? "Save file repaired. Saving remains on hold."
                    : "Save file repaired. Saving remains on hold. " + release.Code;
            }
            else
            {
                var error = result.IsValid ? result.Value.Diagnostic : result.Error;
                _repairStatus = "Repair could not be confirmed. " + error.Code;
            }
        }

        internal void CancelSaveRepair()
        {
            var choice = PendingRepair;
            if (CanShowRepairPrompt && choice != null) { _controller.CancelRepair(choice); }
        }

        private void OnDisable() { ReleaseController(); }
        private void OnDestroy() { ReleaseController(); }
        private void OnApplicationQuit()
        {
            _quitting = true;
            ReleaseController();
        }

        private void ReleaseController()
        {
            _restartRequested = false;
            _repairStatus = null;
            if (_controller != null) { _controller.Dispose(); }
        }

        internal static FeatureValidationResult<IStoragePort> CreatePlatformProgressStorage(string root)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null) { return StorageAssemblyFailure("ProductStorageUnavailable", StorageField + ".androidRoot", "MissingAndroidActivity"); }
                using var files = activity.Call<AndroidJavaObject>("getFilesDir");
                if (files == null) { return StorageAssemblyFailure("ProductStorageUnavailable", StorageField + ".androidRoot", "MissingAndroidFilesDirectory"); }
                var selected = SelectAndroidProgressRoot(root, files.Call<string>("getCanonicalPath"));
                if (!selected.IsValid) { return FeatureValidationResult<IStoragePort>.Failure(selected.Error); }

                Debug.Log("[AndroidSaveRoot] root=" + selected.Value);
                return CreateProgressStorage(selected.Value, ReadAndroidApiLevel, api => AndroidProgressSavePublication.CreateForPlayer(api,
                    details => Debug.LogWarning("[AndroidSaveCapability] " + details)));
            }
            catch (AndroidJavaException error)
            {
                return StorageAssemblyFailure("ProductStorageUnavailable", StorageField + ".androidRoot", error.GetType().Name);
            }
#else
            return CreateProgressStorage(root);
#endif
        }

        internal static FeatureValidationResult<string> SelectAndroidProgressRoot(string legacyRoot, string internalRoot)
        {
            const string field = StorageField + ".androidRoot";
            try
            {
                if (!Path.IsPathRooted(legacyRoot) || !Path.IsPathRooted(internalRoot))
                {
                    return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("ProductStorageUnavailable", field, details: "InvalidStorageRoot"));
                }

                if (string.Equals(legacyRoot, internalRoot, StringComparison.Ordinal) || !ContainsAndroidSaveEvidence(legacyRoot))
                {
                    return FeatureValidationResult<string>.Success(internalRoot);
                }

                return ContainsAndroidSaveEvidence(internalRoot)
                    ? FeatureValidationResult<string>.Failure(new FeatureDiagnostic("AndroidSaveRootsConflict", field))
                    : FeatureValidationResult<string>.Success(legacyRoot);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is System.Security.SecurityException
                || error is ArgumentException || error is NotSupportedException)
            {
                return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("ProductStorageUnavailable", field, details: error.GetType().Name));
            }
        }

        private static bool ContainsAndroidSaveEvidence(string root)
        {
            // An unavailable root cannot establish that earlier saves are absent.
            if ((File.GetAttributes(root) & FileAttributes.Directory) == 0) { throw new IOException("Invalid Android save root"); }
            var saves = new DirectoryInfo(root).EnumerateFileSystemInfos("saves").SingleOrDefault();
            if (saves == null) { return false; }
            if (!IsOrdinaryDirectory(saves)) { return true; }

            foreach (var game in ((DirectoryInfo)saves).EnumerateFileSystemInfos())
            {
                if (!IsOrdinaryDirectory(game)) { return true; }
                foreach (var slot in ((DirectoryInfo)game).EnumerateFileSystemInfos())
                {
                    if (!IsOrdinaryDirectory(slot)) { return true; }
                    foreach (var entry in ((DirectoryInfo)slot).EnumerateFileSystemInfos())
                    {
                        if (entry.Name != "progress.lock" || !(entry is FileInfo marker)
                            || (marker.Attributes & FileAttributes.ReparsePoint) != 0 || marker.Length != 0) { return true; }
                    }
                }
            }
            return false;
        }

        private static bool IsOrdinaryDirectory(FileSystemInfo entry) =>
            entry is DirectoryInfo && (entry.Attributes & FileAttributes.ReparsePoint) == 0;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static int ReadAndroidApiLevel()
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                return version.GetStatic<int>("SDK_INT");
            }
        }
#endif

        internal static FeatureValidationResult<IStoragePort> CreateProgressStorage(string root, Func<int> readAndroidApiLevel = null,
            Func<int, IContextualProgressSaveFilePublication> createAndroidPublication = null)
        {
            string field = StorageField;
            try
            {
                if (!Path.IsPathRooted(root))
                {
                    return StorageAssemblyFailure("ProductStorageUnavailable", field, "InvalidStorageRoot");
                }
                if (readAndroidApiLevel == null)
                {
                    return FeatureValidationResult<IStoragePort>.Success(new ProgressSaveFileStore(root));
                }

                field = StorageField + ".androidApi";
                int apiLevel = readAndroidApiLevel();
                field = StorageField + ".androidPublication";
                var publication = createAndroidPublication == null ? AndroidProgressSavePublication.CreateForPlayer(apiLevel)
                    : createAndroidPublication(apiLevel);
                if (publication == null)
                {
                    return StorageAssemblyFailure("StorageCapabilityUnavailable", field,
                        "AndroidApiOrAbiUnsupported/SDK_INT=" + apiLevel.ToString(CultureInfo.InvariantCulture));
                }

                field = StorageField;
                return FeatureValidationResult<IStoragePort>.Success(ProgressSaveFileStore.CreateWithPublicationContext(root, publication));
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException
                || error is IOException || error is System.Security.SecurityException || error is UnauthorizedAccessException
                || error is InvalidOperationException || error is DllNotFoundException
#if UNITY_ANDROID && !UNITY_EDITOR
                || error is AndroidJavaException
#endif
                || error is EntryPointNotFoundException || error is BadImageFormatException)
            {
                return StorageAssemblyFailure(field == StorageField ? "ProductStorageUnavailable" : "StorageCapabilityUnavailable",
                    field, error.GetType().Name);
            }
        }

        private static FeatureValidationResult<IStoragePort> StorageAssemblyFailure(string code, string field, string details) =>
            FeatureValidationResult<IStoragePort>.Failure(new FeatureDiagnostic(code, field, details: details));

        private static PrototypeProductPolicies.Inputs LoadProgressPolicies() => new PrototypeProductPolicies.Inputs(
            LoadPolicyBytes("SAVE_POLICY"), LoadPolicyBytes("OFFLINE_POLICY"), LoadPolicyBytes("NUMERIC_POLICY"), LoadPolicyBytes("TIME_POLICY"),
            Resources.LoadAll<TextAsset>(ProgressPolicyResource + "History").Select(asset => asset.bytes).ToArray());

        private static byte[] LoadPolicyBytes(string name)
        {
            var asset = Resources.Load<TextAsset>(ProgressPolicyResource + name);
            return asset == null ? null : asset.bytes;
        }

        private static FeatureValidationResult<string> ReadText(TextAsset asset, string field)
        {
            if (asset == null) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("MissingProductAsset", field)); }
            byte[] bytes = asset.bytes;
            if (bytes.Length > ConfigurationJsonCodec.MaximumCharacters * 4) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("ConfigurationJsonBudgetExceeded", field)); }
            try
            {
                string text = new UTF8Encoding(false, true).GetString(bytes);
                return FeatureValidationResult<string>.Success(text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text);
            }
            catch (DecoderFallbackException) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("InvalidConfigurationEncoding", field)); }
        }

        private FeatureValidationResult<PrototypeProductComposition> Fail(string code, string field) { return Failure(new FeatureDiagnostic(code, field)); }
        private FeatureValidationResult<PrototypeProductComposition> Failure(FeatureDiagnostic error)
        {
            LastInitializationError = error;
            Debug.LogError("[PrototypeGameBootstrap] " + error.Code + " Field=" + error.Field, this);
            return FeatureValidationResult<PrototypeProductComposition>.Failure(error);
        }

#if UNITY_EDITOR
        [ContextMenu("Start Explicit New Game")]
        private void StartExplicitNewGame() { InitializeNewGame(); }

        [ContextMenu("Log Product Snapshot")]
        private void LogProductSnapshot()
        {
            if (Current == null) { Debug.Log("[PrototypeGameBootstrap] Uninitialized", this); return; }
            var query = Current.ReadGameplay();
            if (!query.IsValid) { Debug.Log("[PrototypeGameBootstrap] Query=" + query.Error.Code, this); return; }
            Debug.Log("[PrototypeGameBootstrap] Game=" + Current.Definition.Configuration.Revision.GameId + " SupportRevision="
                + Current.Definition.Configuration.Revision.SupportRevision + " Revision=" + query.Value.Source.State.Stamp.Revision
                + " Balance=" + query.Value.Source.State.Balance + " Theme=" + Current.Definition.PresentationSelection.Mode, this);
        }
#endif
    }
}
