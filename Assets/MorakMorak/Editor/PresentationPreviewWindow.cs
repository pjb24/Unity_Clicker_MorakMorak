using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Editor
{
    // A Scene-independent host for the runtime adapter. Authoring/save/Undo UI belongs to Step 7.
    public sealed class PresentationPreviewWindow : EditorWindow
    {
        [SerializeField]
        private string _game = "game-0001";
        [SerializeField]
        private string _selection = "configured";
        private PresentationPreviewController _controller;
        private UnityPresentationViewFactory _views;
        private VisualElement _preview;
        private VisualElement _controls;
        private Label _status;
        private DropdownField _games, _selections;
        private string _operation = "실제 공급을 읽고 명시적으로 적용하세요.";
        [MenuItem("MorakMorak/Presentation/Runtime Preview")]
        public static void OpenWindow()
        {
            GetWindow<PresentationPreviewWindow>("표현 실행 미리보기");
        }

        private void OnEnable()
        {
            minSize = new Vector2(720, 480);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            CloseRun();
            ReleaseControls();
        }

        private void OnPlayMode(PlayModeStateChange state)
        {
            CloseRun();
            _operation = "Play Mode 전환으로 미리보기를 종료했습니다. 적용/실행 상태를 복원하지 않습니다.";
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                CreateGUI();
            }
            else
            {
                Refresh();
            }
        }

        public void CreateGUI()
        {
            CloseRun();
            ReleaseControls();
            rootVisualElement.Clear();
            _controls = new VisualElement();
            _games = new DropdownField("구성", new List<string>{_game}, 0);
            _games.RegisterValueChangedCallback(OnGameChanged);
            _selections = new DropdownField("표현 선택", new List<string>{_selection}, 0);
            _selections.RegisterValueChangedCallback(OnSelectionChanged);
            _controls.Add(_games);
            _controls.Add(_selections);
            AddCommand("실제 공급 읽기", LoadDraft);
            AddCommand("초안 적용", ApplyDraft);
            AddCommand("실행 시작", StartRun);
            AddCommand("준비 취소", Cancel);
            AddCommand("종료 / 새 미리보기", ResetRun);
            rootVisualElement.Add(_controls);
            Label note = new Label("제품 지원은 빈 목록입니다. On 요청도 미구현으로 남으며 실제 게임 핸들러는 연결하지 않습니다.")
            {enableRichText = false};
            note.style.whiteSpace = WhiteSpace.Normal;
            rootVisualElement.Add(note);
            _status = new Label{enableRichText = false};
            _status.style.whiteSpace = WhiteSpace.Normal;
            rootVisualElement.Add(_status);
            _preview = new VisualElement{name = "runtime-presentation-host"};
            _preview.style.flexGrow = 1;
            rootVisualElement.Add(_preview);
            Refresh();
        }

        private void AddCommand(string label, Action command)
        {
            Button button = new Button(() => RunCommand(command))
            {text = label, enableRichText = false};
            _controls.Add(button);
        }

        private void ReleaseControls()
        {
            if (_games != null)
            {
                _games.UnregisterValueChangedCallback(OnGameChanged);
            }

            if (_selections != null)
            {
                _selections.UnregisterValueChangedCallback(OnSelectionChanged);
            }
        }

        private void EnsureRun()
        {
            if (_controller != null)
            {
                return;
            }

            _views = new UnityPresentationViewFactory(_preview, CanRequest, Request);
            _controller = new PresentationPreviewController(new ConfigurationJsonCodec(), new PresentationDataCodec(), new UnityThemeAssetResolver(new ThemeAssetCatalog[0]), _views);
        }

        private void LoadDraft()
        {
            EnsureRun();
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string folder = Path.Combine(project, "Assets/MorakMorak/Generated/Presentation");
            string name = File.ReadAllText(Path.Combine(folder, "current-package.txt"));
            if (!Regex.IsMatch(name, "\\Apackage-[a-f0-9]{16}\\z"))
            {
                throw new InvalidDataException("Invalid presentation package pointer.");
            }

            FeatureValidationResult<PresentationCompositionDraft> loaded = _controller.Workspace.LoadAndSelect(new PresentationPackageFileSource(Path.Combine(folder, name)), _game, _selection);
            if (!loaded.IsValid)
            {
                _operation = Diagnostic(loaded.Error);
                return;
            }

            _games.choices = new List<string>(loaded.Value.Package.Configurations.Keys);
            _selections.choices = new List<string>(loaded.Value.Package.Selections.Keys);
            _operation = "실제 공급을 검증해 초안으로 읽었습니다. 현재 화면은 적용 전까지 유지됩니다.";
        }

        private void ApplyDraft()
        {
            EnsureRun();
            if (_controller.Workspace.Draft != null && _controller.Workspace.Draft.GameId != _game)
            {
                _operation = "선택한 구성의 공급을 먼저 읽으세요. 다른 gameId는 종료 / 새 미리보기가 필요합니다.";
                return;
            }

            FeatureValidationResult<AppliedPresentationComposition> applied = _controller.ApplyDraft();
            _operation = applied.IsValid ? "같은 구성/판정·테마/에셋 묶음을 적용했습니다." : Diagnostic(applied.Error);
        }

        private void StartRun()
        {
            EnsureRun();
            if (_controller.Workspace.Current == null)
            {
                _operation = "검증된 초안을 먼저 적용하세요.";
                return;
            }

            if (_controller.Workspace.Current.Draft.GameId != _game)
            {
                _operation = "현재 적용과 선택한 구성이 다릅니다. 종료 / 새 미리보기 후 다시 적용하세요.";
                return;
            }

            FeatureValidationResult<FeatureConfigurationWorkspace.ConfigurationLifetimeValue> result = _controller.Start();
            _operation = result.IsValid ? "실행 수명 시작. 테마/구성 교체는 종료 후 새 미리보기에서 수행하세요." : Diagnostic(result.Error);
        }

        private void Cancel()
        {
            EnsureRun();
            FeatureValidationResult<PresentationCompositionDraft> result = _controller.Workspace.Cancel();
            _operation = result.IsValid ? "준비 후보를 취소했습니다. 초안/현재 적용은 유지됩니다." : Diagnostic(result.Error);
        }

        private void ResetRun()
        {
            CloseRun();
            _operation = "진행 데이터 없는 미리보기를 종료했습니다. 선택한 구성으로 공급을 다시 읽으세요.";
        }

        private void OnGameChanged(ChangeEvent<string> change)
        {
            _game = change.newValue;
            _operation = "구성 선택은 아직 미적용입니다. 다른 gameId는 종료 / 새 미리보기 후 공급을 읽으세요.";
            Refresh();
        }

        private void OnSelectionChanged(ChangeEvent<string> change)
        {
            _selection = change.newValue;
            if (_controller != null && _controller.Workspace.Draft != null)
            {
                FeatureValidationResult<PresentationCompositionDraft> result = _controller.Workspace.SelectTheme(_selection);
                _operation = result.IsValid ? "표현 선택을 초안에 반영했습니다. 현재 화면은 명시적 적용까지 유지됩니다." : Diagnostic(result.Error);
            }

            Refresh();
        }

        private bool CanRequest(DerivedPresentationSnapshot plan, FeatureAvailabilitySnapshot availability)
        {
            return _controller != null && _controller.CanRequest(plan, availability);
        }

        private FeatureValidationResult<FeatureExecutionReceipt> Request(DerivedPresentationSnapshot plan, FeatureAvailabilitySnapshot availability)
        {
            if (_controller == null)
            {
                return FeatureValidationResult<FeatureExecutionReceipt>.Failure(new FeatureDiagnostic("PreviewClosed", "execution"));
            }

            FeatureValidationResult<FeatureExecutionReceipt> result = _controller.Request(plan, availability);
            _operation = result.IsValid ? "요청 완료" : Diagnostic(result.Error);
            Refresh();
            return result;
        }

        private void RunCommand(Action command)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                _operation = "Edit Mode에서 미리보기를 사용하세요.";
                Refresh();
                return;
            }

            try
            {
                command();
            }
            catch (Exception error)
            {
                _operation = error.ToString();
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_status == null)
            {
                return;
            }

            bool editing = !EditorApplication.isPlayingOrWillChangePlaymode;
            _controls.SetEnabled(editing);
            bool selectable = editing && (_controller == null || _controller.Workspace.Lifetime == ConfigurationLifetime.Editing || _controller.Workspace.Lifetime == ConfigurationLifetime.Initializing);
            _games.SetEnabled(selectable);
            _selections.SetEnabled(selectable);
            string status = _operation;
            if (_controller != null)
            {
                PresentationCompositionWorkspace workspace = _controller.Workspace;
                status += "\n수명: " + workspace.Lifetime;
                if (workspace.Draft != null)
                {
                    status += " | 초안: " + workspace.Draft.GameId + " / " + workspace.Draft.SelectionKey;
                }

                if (workspace.Current != null)
                {
                    AppliedPresentationComposition current = workspace.Current;
                    status += "\n적용: " + current.Draft.GameId + " / " + current.Plan.State;
                    if (current.Plan.Theme != null)
                    {
                        status += " / " + current.Plan.Theme.ThemeId;
                    }

                    if (current.Plan.Notice != null)
                    {
                        status += " / " + Diagnostic(current.Plan.Notice);
                    }

                    FeatureAvailabilityState tap = current.Configuration.Availability.Features[PresentationPreviewController.ActionFeatureId];
                    status += "\n실행 요청: " + tap.Requested + " | 구현 지원: " + tap.IsImplementationSupported + " | 가용: " + tap.IsAvailable;
                    foreach (FeatureBlockReason reason in tap.BlockReasons)
                    {
                        status += "\n차단: " + reason.Kind + " / " + reason.CauseFeatureId;
                    }
                }

                if (workspace.CleanupError != null)
                {
                    status += "\n" + Diagnostic(workspace.CleanupError);
                }
            }

            if (_views != null)
            {
                _views.RefreshInput();
                if (_views.LastError != null)
                {
                    status += "\n" + Diagnostic(_views.LastError);
                }
            }

            _status.text = status;
        }

        private void CloseRun()
        {
            try
            {
                if (_controller != null)
                {
                    _controller.Dispose();
                }
            }
            finally
            {
                _controller = null;
                try
                {
                    if (_views != null)
                    {
                        _views.Dispose();
                    }
                }
                finally
                {
                    _views = null;
                }
            }
        }

        private static string Diagnostic(FeatureDiagnostic error)
        {
            return error.Code + " | " + error.Field + " | " + error.TargetId + " " + error.Details;
        }
    }
}
