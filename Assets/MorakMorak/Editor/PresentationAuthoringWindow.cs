using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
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
    public sealed class PresentationAuthoringWindow : EditorWindow
    {
        [SerializeField]
        private int _documentIndex;
        [SerializeField]
        private string _text = "", _saved = "", _version = "", _path = "";
        [SerializeField]
        private bool _hasSaved;
        [SerializeField]
        private string _documentIdentity = "";
        [SerializeField]
        private string _game = "game-0001", _selection = "configured";
        private PresentationDocumentEditorModel _model;
        private PreparedPresentationPackage _package;
        private PresentationPackageFileSource _source;
        private readonly List<PresentationPackageEntry> _documents = new List<PresentationPackageEntry>();
        private PresentationPreviewController _preview;
        private UnityPresentationViewFactory _views;
        private VisualElement _viewHost;
        private string _operation = "문서를 선택하고 검증 후 명시적으로 적용/저장하세요.";
        private string _appliedText, _appliedIdentity;
        private Vector2 _scroll;
        private IMGUIContainer _editorViewport;
        private GUIStyle _wrappedInput;
        private Action _pendingCommand;
        private string _pendingText;
        private bool _executingCommand;
        private string ProjectRoot
        {
            get
            {
                return Path.GetDirectoryName(UnityEngine.Application.dataPath);
            }
        }

        [MenuItem("MorakMorak/Presentation/Authoring")]
        public static void OpenWindow()
        {
            GetWindow<PresentationAuthoringWindow>("표현 제작");
        }

        private void OnEnable()
        {
            minSize = new Vector2(850, 700);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.delayCall -= ExecutePendingCommand;
            _pendingCommand = null;
            FlushPendingText();
            Persist();
            ClosePreview();
        }

        public void CreateGUI()
        {
            Persist();
            ClosePreview();
            rootVisualElement.Clear();
            _editorViewport = new IMGUIContainer(DrawEditor);
            _editorViewport.style.flexGrow = 1;
            rootVisualElement.Add(_editorViewport);
            _viewHost = new VisualElement();
            rootVisualElement.Add(_viewHost);
            try
            {
                LoadSupply();
                string identity = Identity(_documents[_documentIndex]);
                _model = NewModel(_documents[_documentIndex]);
                if (_documentIdentity == identity)
                {
                    _model.Restore(_text, _saved, _hasSaved, _version);
                }
                else
                {
                    Template();
                }

                _operation = "편집 초안만 복원했습니다. 검증/적용·실행 표식은 복원하지 않습니다.";
            }
            catch (Exception error)
            {
                _model = null;
                _operation = error.ToString();
            }
        }

        private void LoadSupply()
        {
            string folder = Path.Combine(ProjectRoot, "Assets/MorakMorak/Generated/Presentation");
            string name = File.ReadAllText(Path.Combine(folder, "current-package.txt"));
            if (!Regex.IsMatch(name, "\\Apackage-[a-f0-9]{16}\\z"))
            {
                throw new InvalidDataException("Invalid package pointer.");
            }

            _source = new PresentationPackageFileSource(Path.Combine(folder, name));
            FeatureValidationResult<PreparedPresentationPackage> result = new PresentationPackageLoader(new PresentationDataCodec()).Load(_source);
            if (!result.IsValid)
            {
                throw new InvalidDataException(Diagnostic(result.Error));
            }

            _package = result.Value;
            _documents.Clear();
            foreach (PresentationPackageEntry entry in _package.Manifest.Entries)
            {
                if (entry.Kind == PresentationDocumentKind.Configuration || entry.Kind == PresentationDocumentKind.Theme || entry.Kind == PresentationDocumentKind.Selection)
                {
                    _documents.Add(entry);
                }
            }

            _documentIndex = Math.Max(0, Math.Min(_documentIndex, _documents.Count - 1));
        }

        private PresentationDocumentEditorModel NewModel(PresentationPackageEntry entry)
        {
            return new PresentationDocumentEditorModel(_package, entry.Kind, entry.Key, new ConfigurationJsonCodec(), new PresentationDataCodec());
        }

        private void DrawEditor()
        {
            if (_wrappedInput == null)
            {
                _wrappedInput = new GUIStyle(EditorStyles.textArea)
                {wordWrap = true, richText = false};
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("표현/구성 JSON 제작 — 제품 지원은 빈 목록", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Feature Settings는 기능 구성 전용입니다. 이 창은 구성·테마·표현 선택을 함께 편집하고 공통 뷰로 미리보기합니다.", MessageType.Info);
            if (GUILayout.Button("v1/v2 테마 문서·카탈로그·패키지 편집 창")) { ThemeDocumentWindow.OpenWindow(); }
            DrawWrappedText(_operation, 55);
            if (GUILayout.Button("작업/오류 전체 복사"))
            {
                EditorGUIUtility.systemCopyBuffer = AllDiagnostics();
            }

            if (_model == null)
            {
                if (GUILayout.Button("공급 다시 읽기"))
                {
                    QueueCommand(CreateGUI);
                }

                EditorGUILayout.EndScrollView();
                return;
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || _executingCommand || _pendingCommand != null || _pendingText != null))
            {
                string[] names = _documents.ConvertAll(entry => entry.Kind + " / " + entry.Key).ToArray();
                int index = EditorGUILayout.Popup("편집 문서", _documentIndex, names);
                if (index != _documentIndex)
                {
                    QueueCommand(() =>
                    {
                        if (!ConfirmDiscard())
                        {
                            return;
                        }

                        CancelPrepared();
                        _documentIndex = index;
                        _model = NewModel(_documents[index]);
                        Template();
                    }

                    );
                }

                PresentationPackageEntry current = _documents[_documentIndex];
                DrawWrappedText("원본: " + current.SourcePath + "\n생성 입력: " + current.PayloadPath + "\n편집 파일: " + _path, 53);
                using (new EditorGUILayout.HorizontalScope())
                {
                    Command("실제 템플릿 / 새 초안", () =>
                    {
                        if (ConfirmDiscard())
                        {
                            Template();
                        }
                    }

                    );
                    Command("원본 열기", () => OpenFile(Path.Combine(ProjectRoot, current.SourcePath)));
                    Command("다른 JSON 열기", () => OpenFile(EditorUtility.OpenFilePanel("같은 종류/ID의 JSON 열기", ProjectRoot, "json")));
                }

                string draft = _pendingText ?? _model.Text;
                float textWidth = TextWidth();
                float textHeight = Mathf.Max(150, _wrappedInput.CalcHeight(new GUIContent(draft), textWidth));
                string text = EditorGUILayout.TextArea(draft, _wrappedInput, GUILayout.Width(textWidth), GUILayout.Height(textHeight));
                if (text != draft)
                {
                    QueueText(text);
                }

                EditorGUILayout.HelpBox("자동 줄바꿈은 화면 표시만 바꿉니다. LF 정리는 실제 CRLF/CR 줄 끝을 LF로 통일하며 JSON 정렬이나 긴 줄 나누기가 아닙니다.", MessageType.None);
                using (new EditorGUILayout.HorizontalScope())
                {
                    Command("줄바꿈 LF 정리", () =>
                    {
                        CancelPrepared();
                        _model.Edit(_model.Text.Replace("\r\n", "\n").Replace("\r", "\n"));
                    }

                    );
                    Command("JSON 전체 복사", () => EditorGUIUtility.systemCopyBuffer = _model.Text);
                    using (new EditorGUI.DisabledScope(!_model.CanUndo))
                    {
                        Command("Undo", () =>
                        {
                            CancelPrepared();
                            _model.Undo();
                        }

                        );
                    }

                    using (new EditorGUI.DisabledScope(!_model.CanRedo))
                    {
                        Command("Redo", () =>
                        {
                            CancelPrepared();
                            _model.Redo();
                        }

                        );
                    }
                }

                DrawChoice("미리보기 구성", _game, new List<string>(_package.Configurations.Keys), value => _game = value);
                DrawChoice("미리보기 표현", _selection, new List<string>(_package.Selections.Keys), value => _selection = value);
                EditorGUILayout.LabelField("검증: " + _model.IsValidated + " | 미저장: " + _model.IsDirty + " | 현재 내용 적용: " + (_preview != null && _preview.Workspace.Current != null && _appliedText == _model.Text && _appliedIdentity == Identity(current) && _preview.Workspace.Current.Draft.GameId == (current.Kind == PresentationDocumentKind.Configuration ? current.Key : _game) && _preview.Workspace.Current.Draft.SelectionKey == (current.Kind == PresentationDocumentKind.Selection ? current.Key : _selection)));
                if (_model.Error != null)
                {
                    DrawWrappedText(Diagnostic(_model.Error), 42);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    Command("검증 / 비활성 준비", ValidatePreview);
                    using (new EditorGUI.DisabledScope(!_model.IsValidated || _preview == null || _preview.Workspace.Prepared == null))
                    {
                        Command("명시적 Apply", ApplyPreview);
                    }

                    Command("취소 (초안/현재 유지)", () =>
                    {
                        CancelPrepared();
                        _operation = "준비 후보를 취소했습니다. 편집 초안과 현재 적용은 유지합니다.";
                    }

                    );
                    Command("미리보기 종료", () =>
                    {
                        ClosePreview();
                        _operation = "미리보기를 종료했습니다. 편집 초안은 보존합니다.";
                    }

                    );
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    Command("저장", () => SaveFile(false));
                    Command("다른 이름 저장", () => SaveFile(true));
                    Command("저장한 원본 → 배포 내보내기", ExportPackage);
                    Command("공급 다시 읽기", () =>
                    {
                        if (ConfirmDiscard())
                        {
                            _model = null;
                            _documentIdentity = "";
                            CreateGUI();
                        }
                    }

                    );
                }

                foreach (FeatureConfigurationRow row in _model.Rows)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(!row.CanEdit || !_model.IsValidated))
                        {
                            bool value = EditorGUILayout.ToggleLeft(row.Definition.Id + " 요청", row.State != null && row.State.Requested);
                            if (row.State != null && value != row.State.Requested)
                            {
                                QueueCommand(() =>
                                {
                                    CancelPrepared();
                                    _model.SetRequested(row.Definition.Id, value);
                                }

                                );
                            }

                            Command("기본값", () =>
                            {
                                CancelPrepared();
                                _model.SetRequested(row.Definition.Id, false, true);
                            }

                            );
                        }
                    }

                    DrawWrappedText(row.ReasonsText, 34);
                }

                if (_preview != null && _preview.Workspace.Current != null)
                {
                    AppliedPresentationComposition applied = _preview.Workspace.Current;
                    EditorGUILayout.LabelField("현재: " + applied.Draft.GameId + " / " + applied.Plan.State + " / " + applied.Draft.SelectionKey);
                    if (applied.Plan.Notice != null)
                    {
                        EditorGUILayout.LabelField(Diagnostic(applied.Plan.Notice));
                    }

                    if (_preview.Workspace.CleanupError != null)
                    {
                        EditorGUILayout.LabelField(Diagnostic(_preview.Workspace.CleanupError));
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private float TextWidth()
        {
            float width = _editorViewport == null ? 0 : _editorViewport.contentRect.width;
            float available = width > 0 ? Mathf.Min(width, position.width) : position.width;
            return Mathf.Max(120, available - 48);
        }

        private void DrawWrappedText(string text, float minimumHeight)
        {
            float width = TextWidth();
            float height = Mathf.Max(minimumHeight, _wrappedInput.CalcHeight(new GUIContent(text), width));
            EditorGUILayout.SelectableLabel(text, _wrappedInput, GUILayout.Width(width), GUILayout.Height(height));
        }

        private void DrawChoice(string label, string value, List<string> choices, Action<string> select)
        {
            int old = Math.Max(0, choices.IndexOf(value));
            int selected = EditorGUILayout.Popup(label, old, choices.ToArray());
            if (selected != old)
            {
                string choice = choices[selected];
                QueueCommand(() =>
                {
                    CancelPrepared();
                    select(choice);
                }

                );
            }
        }

        private void Command(string label, Action action)
        {
            if (!GUILayout.Button(label))
            {
                return;
            }

            QueueCommand(action);
        }

        // Modal dialogs, model changes and visual-tree replacement run after all IMGUI groups close.
        private void QueueCommand(Action action)
        {
            if (_pendingCommand != null || _executingCommand)
            {
                return;
            }

            _pendingCommand = action;
            SchedulePendingCommand();
        }

        private void QueueText(string text)
        {
            _pendingText = text;
            SchedulePendingCommand();
        }

        private void SchedulePendingCommand()
        {
            EditorApplication.delayCall -= ExecutePendingCommand;
            EditorApplication.delayCall += ExecutePendingCommand;
        }

        private bool FlushPendingText()
        {
            string text = _pendingText;
            _pendingText = null;
            if (text == null || _model == null)
            {
                return true;
            }

            CancelPrepared();
            if (_model.Edit(text))
            {
                return true;
            }

            _operation = Diagnostic(_model.Error);
            return false;
        }

        private void ExecutePendingCommand()
        {
            EditorApplication.delayCall -= ExecutePendingCommand;
            if (_executingCommand)
            {
                return;
            }

            Action action = _pendingCommand;
            _pendingCommand = null;
            _executingCommand = true;
            try
            {
                if (!FlushPendingText())
                {
                    return;
                }

                if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
                {
                    if (action != null)
                    {
                        action();
                    }
                }
            }
            catch (Exception error)
            {
                _operation = error.ToString();
            }
            finally
            {
                _executingCommand = false;
                Persist();
                Repaint();
            }
        }

        private void Template()
        {
            CancelPrepared();
            PresentationPackageEntry entry = _documents[_documentIndex];
            FeatureValidationResult<PresentationPackageFile> file = _source.Read(entry.PayloadPath);
            if (!file.IsValid)
            {
                _operation = Diagnostic(file.Error);
                return;
            }

            _model.Restore(new UTF8Encoding(false, true).GetString(file.Value.CopyBytes()), null, false, null);
            _path = "";
            _operation = "실제 생성 입력을 미저장 초안으로 복사했습니다. 검증/저장은 명시적으로 수행하세요.";
            Persist();
        }

        private bool ConfirmDiscard()
        {
            return !_model.IsDirty || EditorUtility.DisplayDialog("미저장 초안", "저장하지 않은 변경을 버리고 계속하시겠습니까?", "계속", "취소");
        }

        private void OpenFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !ConfirmDiscard())
            {
                return;
            }

            CancelPrepared();
            ConfigurationFileStore files = new ConfigurationFileStore(Path.GetDirectoryName(path));
            if (_model.Load(files, Path.GetFileName(path)))
            {
                _path = path;
                _operation = "원본을 검증해 열었습니다. 자동 적용하지 않습니다.";
            }
            else
            {
                _operation = Diagnostic(_model.Error);
            }
        }

        private void EnsurePreview()
        {
            if (_preview != null)
            {
                return;
            }

            _views = new UnityPresentationViewFactory(_viewHost, (p, a) => _preview != null && _preview.CanRequest(p, a), (p, a) => _preview.Request(p, a));
            _preview = new PresentationPreviewController(new ConfigurationJsonCodec(), new PresentationDataCodec(), new UnityThemeAssetResolver(new ThemeAssetCatalog[0]), _views);
        }

        private void ValidatePreview()
        {
            CancelPrepared();
            if (!_model.Validate())
            {
                _operation = Diagnostic(_model.Error);
                return;
            }

            PresentationPackageEntry entry = _documents[_documentIndex];
            PresentationPackageOverlaySource overlay = new PresentationPackageOverlaySource(_source, _package.Manifest, new Dictionary<string, string>{{entry.PayloadPath, _model.Text}});
            EnsurePreview();
            string game = entry.Kind == PresentationDocumentKind.Configuration ? entry.Key : _game;
            string selection = entry.Kind == PresentationDocumentKind.Selection ? entry.Key : _selection;
            if (entry.Kind == PresentationDocumentKind.Theme)
            {
                selection = null;
                foreach (KeyValuePair<string, ThemeSelectionSnapshot> choice in _package.Selections)
                {
                    if (choice.Value.Mode == ThemeSelectionMode.Explicit && choice.Value.ThemeId == entry.Key)
                    {
                        selection = choice.Key;
                        break;
                    }
                }

                if (selection == null)
                {
                    _operation = "편집 테마를 가리키는 명시 선택 원본이 필요합니다.";
                    return;
                }

                _selection = selection;
            }

            FeatureValidationResult<PresentationCompositionDraft> draft = _preview.Workspace.LoadAndSelect(overlay, game, selection);
            if (!draft.IsValid)
            {
                _operation = Diagnostic(draft.Error) + "\n다른 gameId는 미리보기 종료 후 다시 검증하세요.";
                return;
            }

            FeatureValidationResult<PreparedPresentationComposition> prepared = _preview.Workspace.Prepare(ConfigurationRestoreContext.NewGame());
            _operation = prepared.IsValid ? "같은 공급/구성/테마의 비활성 후보를 준비했습니다. 아직 미적용입니다." : Diagnostic(prepared.Error);
        }

        private void ApplyPreview()
        {
            if (!_model.IsValidated || _preview == null)
            {
                return;
            }

            FeatureValidationResult<AppliedPresentationComposition> result = _preview.Workspace.Apply(_preview.Workspace.Prepared);
            if (!result.IsValid)
            {
                _operation = Diagnostic(result.Error);
                return;
            }

            _appliedText = _model.Text;
            _appliedIdentity = Identity(_documents[_documentIndex]);
            _views.RefreshInput();
            _operation = "공통 뷰로 적용했습니다. 제품 지원/핸들러는 비어 있어 실행 입력은 차단됩니다.";
        }

        private void CancelPrepared()
        {
            if (_preview != null && _preview.Workspace.Draft != null)
            {
                _preview.Workspace.Cancel();
            }
        }

        private void ClosePreview()
        {
            try
            {
                if (_preview != null)
                {
                    _preview.Dispose();
                }
            }
            finally
            {
                _preview = null;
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

            _appliedText = null;
            _appliedIdentity = null;
        }

        private bool SaveFile(bool saveAs)
        {
            if (_model == null || !_model.IsValidated)
            {
                _operation = "현재 문서를 먼저 검증하세요.";
                return false;
            }

            string target = saveAs || string.IsNullOrEmpty(_path) ? EditorUtility.SaveFilePanel("검증된 JSON 저장", ProjectRoot, _model.Key, "json") : _path;
            if (string.IsNullOrEmpty(target))
            {
                return false;
            }

            string generated = Path.GetFullPath(Path.Combine(ProjectRoot, "Assets/MorakMorak/Generated")).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (Path.GetFullPath(target).StartsWith(generated, StringComparison.OrdinalIgnoreCase))
            {
                _operation = "생성 사본에 직접 저장하지 마세요. 원본 저장 후 배포 내보내기를 사용하세요.";
                return false;
            }

            foreach (PresentationPackageEntry entry in _documents)
            {
                if (string.Equals(Path.GetFullPath(target), Path.GetFullPath(Path.Combine(ProjectRoot, entry.SourcePath)), StringComparison.OrdinalIgnoreCase) && Identity(entry) != Identity(_documents[_documentIndex]))
                {
                    _operation = "다른 종류/ID의 등록 원본은 덮어쓸 수 없습니다.";
                    return false;
                }
            }

            ConfigurationFileStore store = new ConfigurationFileStore(Path.GetDirectoryName(target));
            string key = Path.GetFileName(target);
            string expected = target == _path && _model.HasSaved ? _model.FileVersion : null;
            if (expected == null)
            {
                FeatureValidationResult<ConfigurationFileSnapshot> existing = store.Read(key);
                if (existing.IsValid)
                {
                    if (!EditorUtility.DisplayDialog("기존 JSON 덮어쓰기", target + "\n검증한 편집본으로 덮어쓰시겠습니까?", "덮어쓰기", "취소"))
                    {
                        return false;
                    }

                    expected = existing.Value.Version;
                }
                else if (existing.Error.Code != "ConfigurationFileNotFound")
                {
                    _operation = Diagnostic(existing.Error);
                    return false;
                }
            }

            if (!_model.SaveTo(store, key, expected))
            {
                _operation = Diagnostic(_model.Error);
                return false;
            }

            _path = target;
            _operation = "검증된 문서를 저장했습니다. 배포 생성물은 아직 변경하지 않았습니다.";
            Persist();
            return true;
        }

        private void ExportPackage()
        {
            string source = Path.GetFullPath(Path.Combine(ProjectRoot, _documents[_documentIndex].SourcePath));
            if (_model.IsDirty || !_model.HasSaved || !_model.IsValidated || !string.Equals(source, _path, StringComparison.OrdinalIgnoreCase))
            {
                _operation = "현재 문서를 등록 원본 경로에 검증/저장한 뒤 내보내세요: " + source;
                return;
            }

            string script = Path.Combine(ProjectRoot, "Tools/Validation/Export-PresentationPackage.ps1");
            ProcessStartInfo start = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -ProjectRoot \"" + ProjectRoot + "\"")
            {UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardOutput = true, RedirectStandardError = true};
            using (Process process = Process.Start(start))
            {
                System.Threading.Tasks.Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(30000))
                {
                    process.Kill();
                    throw new TimeoutException("배포 내보내기 시간이 초과되었습니다. 원본/기존 pointer를 확인하세요.");
                }

                _operation = "배포 내보내기 종료: " + process.ExitCode + "\n" + output.Result + "\n" + error.Result;
            }
        // Export never silently applies or replaces the editing/runtime owner.
        }

        private void OnPlayMode(PlayModeStateChange state)
        {
            EditorApplication.delayCall -= ExecutePendingCommand;
            _pendingCommand = null;
            FlushPendingText();
            CancelPrepared();
            ClosePreview();
            _operation = "Play Mode 전환으로 적용/실행 표식을 해제했습니다. 편집 초안은 보존합니다.";
            Persist();
            Repaint();
        }

        private void Persist()
        {
            if (_model == null)
            {
                return;
            }

            bool changed = _text != _model.Text || _saved != _model.SavedText || _hasSaved != _model.HasSaved || _version != _model.FileVersion || _documentIdentity != Identity(_documents[_documentIndex]);
            _text = _model.Text;
            _saved = _model.SavedText;
            _hasSaved = _model.HasSaved;
            _version = _model.FileVersion;
            _documentIdentity = Identity(_documents[_documentIndex]);
            hasUnsavedChanges = _model.IsDirty;
            saveChangesMessage = "표현 제작 초안에 저장하지 않은 변경이 있습니다.";
            if (changed)
            {
                EditorUtility.SetDirty(this);
            }
        }

        public override void SaveChanges()
        {
            if (!FlushPendingText())
            {
                return;
            }

            if (SaveFile(false))
            {
                base.SaveChanges();
            }
        }

        private static string Identity(PresentationPackageEntry entry)
        {
            return entry.Kind + ":" + entry.Key;
        }

        private string AllDiagnostics()
        {
            StringBuilder text = new StringBuilder(_operation);
            text.AppendLine().Append("파일: ").Append(_path);
            if (_model != null)
            {
                if (_model.Error != null)
                {
                    text.AppendLine().Append(Diagnostic(_model.Error));
                }

                foreach (FeatureConfigurationRow row in _model.Rows)
                {
                    text.AppendLine().Append(row.Definition.Id).AppendLine().Append(row.ReasonsText);
                }
            }

            if (_preview != null && _preview.Workspace.Current != null)
            {
                FeatureDiagnostic notice = _preview.Workspace.Current.Plan.Notice;
                if (notice != null)
                {
                    text.AppendLine().Append(Diagnostic(notice));
                }

                if (_preview.Workspace.CleanupError != null)
                {
                    text.AppendLine().Append(Diagnostic(_preview.Workspace.CleanupError));
                }
            }

            return text.ToString();
        }

        private static string Diagnostic(FeatureDiagnostic error)
        {
            return error.Code + " | " + error.Field + " | " + error.TargetId + "\n" + error.Details;
        }
    }
}
