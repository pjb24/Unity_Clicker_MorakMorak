using System;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    // Authoring window only: never loads a Scene, progress file or live game session.
    public sealed class FeatureConfigurationWindow : EditorWindow
    {
        // Example identifiers are not newly issued product identifiers.
        private const string StarterTemplate = @"{
  ""definitionSchema"": 1,
  ""gameId"": ""game-0001"",
  ""contentRevision"": 1,
  ""themeId"": ""theme-0001"",
  ""featureFlags"": [],
  ""contents"": []
}";
        [SerializeField]
        private string _draft = "";
        [SerializeField]
        private string _saved = "";
        [SerializeField]
        private string _filePath = "";
        [SerializeField]
        private string _fileVersion = "";
        [SerializeField]
        private bool _hasSaved;
        private FeatureConfigurationEditorModel _model;
        private FeatureCatalog _catalog;
        private string _initializationError;
        private string _operation = "구성 JSON을 열거나 아래에 입력한 뒤 검증하세요.";
        private Vector2 _scroll;
        private bool _showJson = true;
        private bool _showApplied;
        private GUIStyle _wrappedInput;
        [MenuItem("MorakMorak/Configuration/Feature Settings")]
        public static void OpenWindow()
        {
            GetWindow<FeatureConfigurationWindow>("기능 설정");
        }

        private void OnEnable()
        {
            minSize = new Vector2(720, 500);
            EditorApplication.playModeStateChanged += OnPlayMode;
            try
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
                ConfigurationFileStore files = new ConfigurationFileStore(root);
                ConfigurationJsonCodec codec = new ConfigurationJsonCodec();
                FeatureValidationResult<ConfigurationFileSnapshot> policy = files.Read("AI/00_Project/IDENTIFIER_POLICY.json");
                FeatureValidationResult<ConfigurationFileSnapshot> dependencies = files.Read("Assets/MorakMorak/Configuration/FeatureDependencies.json");
                if (!policy.IsValid || !dependencies.IsValid)
                {
                    throw new InvalidOperationException(!policy.IsValid ? Diagnostic(policy.Error) : Diagnostic(dependencies.Error));
                }

                FeatureValidationResult<object> policyJson = codec.Parse(policy.Value.Text);
                FeatureValidationResult<object> graphJson = codec.Parse(dependencies.Value.Text);
                if (!policyJson.IsValid || !graphJson.IsValid)
                {
                    throw new InvalidOperationException(!policyJson.IsValid ? Diagnostic(policyJson.Error) : Diagnostic(graphJson.Error));
                }

                FeatureValidationResult<FeatureCatalog> catalog = FeatureCatalog.FromIdentifierProfile(policyJson.Value);
                if (!catalog.IsValid)
                {
                    throw new InvalidOperationException(Diagnostic(catalog.Error));
                }

                _catalog = catalog.Value;
                FeatureValidationResult<FeatureDependencyGraph> graph = FeatureDependencyGraph.FromDefinition(graphJson.Value, _catalog);
                if (!graph.IsValid)
                {
                    throw new InvalidOperationException(Diagnostic(graph.Error));
                }

                _model = new FeatureConfigurationEditorModel(_catalog, graph.Value, ImplementedFeatureRegistry.CreatePreviewSupport(), codec, new FeatureItemRequirement[0]);
                _model.RestoreEditorDraft(_draft, _saved, _hasSaved, _fileVersion);
                _initializationError = null;
                _operation = _model.Text.Length == 0 ? "새 초안을 누르면 시작 템플릿을 제공합니다. 예시 ID는 실제 발급한 ID로 교체하세요." : "편집 초안 복원. 적용 상태는 복원하지 않습니다. 필요하면 검증 후 다시 적용하세요.";
                Persist();
            }
            catch (Exception exception)
            {
                _model = null;
                _initializationError = exception.GetType().Name + ": " + exception.Message;
            }
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            Persist();
        }

        private void OnPlayMode(PlayModeStateChange state)
        {
            if (_model != null)
            {
                _model.SetPlayMode(EditorApplication.isPlayingOrWillChangePlaymode);
            }

            Repaint();
        }

        private void OnGUI()
        {
            if (_model == null)
            {
                EditorGUILayout.HelpBox("구성 환경을 읽지 못했습니다. " + _initializationError, MessageType.Error);
                if (GUILayout.Button("다시 읽기"))
                {
                    EditorApplication.playModeStateChanged -= OnPlayMode;
                    OnEnable();
                }

                return;
            }

            _model.SetPlayMode(EditorApplication.isPlayingOrWillChangePlaymode);
            if (_wrappedInput == null)
            {
                _wrappedInput = new GUIStyle(EditorStyles.textArea)
                {wordWrap = true};
            }

            HandleHistoryKeys();
            EditorGUILayout.LabelField("제작자 기능 설정", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Apply는 이 창의 새 게임 검토용 스냅샷만 교체합니다. 실행 중 게임/진행 데이터에는 연결하지 않습니다. 플레이 중에는 Apply를 거부합니다.", MessageType.Info);
            EditorGUILayout.LabelField("파일", string.IsNullOrEmpty(_filePath) ? "미지정" : _filePath);
            EditorGUILayout.LabelField("저장", _model.IsDirty ? "미저장 변경 있음" : "변경 없음");
            EditorGUILayout.LabelField("편집 / 미적용", _model.Preview == null ? "검증 필요 (기능 상태 미확정)" : Stamp(_model.Preview.Preview));
            EditorGUILayout.LabelField("적용 여부", _model.HasUnappliedChanges ? "현재 초안 미적용" : "현재 검증 후보 적용됨");
            EditorGUILayout.LabelField("적용", _model.Applied == null ? "적용 없음" : Stamp(_model.Applied.Availability));
            EditorGUILayout.LabelField("호환 검토", "새 게임 검토 전용. 기존 진행 데이터 호환/이관 검토는 제공하지 않습니다.");
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("새 초안"))
            {
                NewDraft();
            }

            if (GUILayout.Button("열기 / 재열기"))
            {
                OpenFile();
            }

            if (GUILayout.Button("검증"))
            {
                Report(_model.Validate(), "검증 완료 · 아직 적용되지 않았습니다.");
            }

            using (new EditorGUI.DisabledScope(!_model.CanApply))
            {
                if (GUILayout.Button("Apply"))
                {
                    Report(_model.Apply(), "이 창의 검토 스냅샷에 적용했습니다.");
                }
            }

            using (new EditorGUI.DisabledScope(_model.Preview == null))
            {
                if (GUILayout.Button("저장"))
                {
                    SaveFile(false);
                }

                if (GUILayout.Button("다른 이름 저장"))
                {
                    SaveFile(true);
                }
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!_model.CanUndo))
            {
                if (GUILayout.Button("Undo"))
                {
                    Report(_model.Undo(), "Undo · 재적용/저장 필요");
                }
            }

            using (new EditorGUI.DisabledScope(!_model.CanRedo))
            {
                if (GUILayout.Button("Redo"))
                {
                    Report(_model.Redo(), "Redo · 재적용/저장 필요");
                }
            }

            EditorGUILayout.EndHorizontal();
            if (_model.IsPlaying)
            {
                EditorGUILayout.HelpBox("플레이 중 Apply는 지원하지 않습니다.", MessageType.Warning);
            }

            DrawCopyableText(_operation, "작업 메시지 전체 복사");
            if (_model.Error != null)
            {
                EditorGUILayout.HelpBox("정의/작업 오류: " + _model.Error.Code, MessageType.Error);
                DrawCopyableText("정의/작업 오류 (일반적인 기능 차단과 별개): " + Diagnostic(_model.Error), "오류 메시지 전체 복사");
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            _showJson = EditorGUILayout.Foldout(_showJson, "구성 JSON 초안 · 자동 저장/자동 적용 없음");
            if (_showJson)
            {
                string changed = EditorGUILayout.TextArea(_model.Text, _wrappedInput, GUILayout.Width(Mathf.Max(120, position.width - 40)), GUILayout.MinHeight(120));
                if (changed != _model.Text)
                {
                    Report(_model.ReplaceText(changed), "초안 변경 · 검증 필요");
                }
            }

            string editId = null;
            bool editRequested = false;
            bool reset = false;
            foreach (FeatureConfigurationRow row in _model.Rows)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(row.Definition.DocumentName + " · " + row.Definition.Id, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("분류", row.Classification);
                if (row.State == null)
                {
                    EditorGUILayout.LabelField("요청 / 구현 / 실제 상태", "검증 필요");
                }
                else
                {
                    using (new EditorGUI.DisabledScope(!row.CanEdit))
                    {
                        bool requested = EditorGUILayout.Toggle("요청 체크값", row.State.Requested);
                        if (requested != row.State.Requested)
                        {
                            editId = row.Definition.Id;
                            editRequested = requested;
                        }

                        if (GUILayout.Button("기본값으로 복원"))
                        {
                            editId = row.Definition.Id;
                            reset = true;
                        }
                    }

                    EditorGUILayout.LabelField("선택 출처", row.State.IsExplicit ? "명시 선택" : "기본값");
                    EditorGUILayout.LabelField("구현 지원", row.State.IsImplementationSupported ? "지원" : "미구현");
                    EditorGUILayout.LabelField("실제 사용 가능", row.State.IsAvailable ? "가능" : "불가");
                }

                EditorGUILayout.LabelField("비고 · 모든 차단 원인/경로", EditorStyles.boldLabel);
                DrawCopyableText(row.ReasonsText);
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.HelpBox("현재 연결된 콘텐츠 항목 없음. 항목 정의 입력이 제공되면 같은 판정 결과를 표시합니다.", MessageType.Info);
            _showApplied = EditorGUILayout.Foldout(_showApplied, "적용된 검토 스냅샷 (현재 편집/미리보기와 별도)");
            if (_showApplied && _model.Applied != null)
            {
                foreach (FeatureAvailabilityState state in _model.Applied.Availability.Features.Values)
                {
                    EditorGUILayout.LabelField(state.FeatureId + " · 요청 " + state.Requested + " · 사용 가능 " + state.IsAvailable, EditorStyles.boldLabel);
                    DrawCopyableText(FeatureConfigurationRow.Describe(state.BlockReasons, _catalog));
                }
            }

            EditorGUILayout.EndScrollView();
            // Mutate only after all rows have been drawn.
            if (editId != null)
            {
                Report(_model.SetRequested(editId, editRequested, reset), "요청값 변경 · 재적용/저장 필요");
            }
        }

        private void HandleHistoryKeys()
        {
            Event current = Event.current;
            if (current.type != EventType.KeyDown || !(current.control || current.command))
            {
                return;
            }

            if (current.keyCode == KeyCode.Z)
            {
                Report(current.shift ? _model.Redo() : _model.Undo(), "편집 이력 복원 · 재적용/저장 필요");
                current.Use();
            }
            else if (current.keyCode == KeyCode.Y)
            {
                Report(_model.Redo(), "Redo · 재적용/저장 필요");
                current.Use();
            }
        }

        private void DrawCopyableText(string text, string copyLabel = "원인/경로 전체 복사")
        {
            float width = Mathf.Max(120, position.width - 80);
            float height = Mathf.Max(EditorGUIUtility.singleLineHeight + 8, _wrappedInput.CalcHeight(new GUIContent(text), width));
            // Read-only input styling permits text selection without changing evaluator output.
            EditorGUILayout.SelectableLabel(text, _wrappedInput, GUILayout.Width(width), GUILayout.Height(height));
            if (GUILayout.Button(copyLabel))
            {
                EditorGUIUtility.systemCopyBuffer = text;
            }
        }

        private bool CanDiscard()
        {
            return !_model.IsDirty || EditorUtility.DisplayDialog("초안 변경", "저장하지 않은 초안을 버리고 계속하시겠습니까?", "계속", "취소");
        }

        private void NewDraft()
        {
            if (!CanDiscard())
            {
                return;
            }

            _filePath = "";
            _model.RestoreEditorDraft("", null, false, null);
            _showJson = true;
            Report(_model.ReplaceText(StarterTemplate), "시작 템플릿을 넣었습니다. gameId/themeId는 예시이며 실제 발급한 ID로 교체하고 검증하세요. featureFlags가 비어 있으면 선택 기능 기본 Off·필수 기반 On입니다. 자동 저장/적용하지 않습니다.");
        }

        private void OpenFile()
        {
            string selected = EditorUtility.OpenFilePanel("구성 JSON 열기", UnityEngine.Application.dataPath, "json");
            if (string.IsNullOrEmpty(selected) || !CanDiscard())
            {
                return;
            }

            FileOperation(() =>
            {
                bool loaded = _model.Load(new ConfigurationFileStore(Path.GetDirectoryName(selected)), Path.GetFileName(selected));
                if (loaded)
                {
                    _filePath = selected;
                }

                Report(loaded, "파일을 검증해 열었습니다. 자동 적용하지 않습니다.");
            }

            );
        }

        private void SaveFile(bool saveAs)
        {
            bool create = saveAs || string.IsNullOrEmpty(_filePath);
            string selected = create ? EditorUtility.SaveFilePanel("새 구성 JSON 저장", UnityEngine.Application.dataPath, "FeatureConfiguration", "json") : _filePath;
            if (string.IsNullOrEmpty(selected))
            {
                return;
            }

            FileOperation(() =>
            {
                ConfigurationFileStore store = new ConfigurationFileStore(Path.GetDirectoryName(selected));
                string key = Path.GetFileName(selected);
                bool saved;
                if (create && File.Exists(selected))
                {
                    FeatureValidationResult<ConfigurationFileSnapshot> observed = store.Read(key);
                    if (!observed.IsValid)
                    {
                        _operation = "저장 대상 파일을 읽지 못했습니다: " + Diagnostic(observed.Error);
                        Repaint();
                        return;
                    }

                    if (!EditorUtility.DisplayDialog("기존 구성 덮어쓰기", selected + "\n현재 편집한 구성으로 덮어쓰시겠습니까?", "덮어쓰기", "취소"))
                    {
                        return;
                    }

                    saved = _model.SaveTo(store, key, observed.Value.Version);
                }
                else
                {
                    saved = _model.Save(store, key, create);
                }

                if (saved)
                {
                    _filePath = selected;
                }

                Report(saved, "구성을 저장했습니다. 적용 상태는 바뀌지 않습니다.");
            }

            );
        }

        private void FileOperation(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                _operation = "파일 작업 실패: " + exception.GetType().Name + " · " + exception.Message;
                Repaint();
            }
        }

        private void Report(bool success, string message)
        {
            _operation = success ? message : "요청한 작업을 완료하지 못했습니다. " + (_model.Error == null ? "오류/검증 상태를 확인하세요." : Diagnostic(_model.Error));
            Persist();
            Repaint();
        }

        private void Persist()
        {
            if (_model == null)
            {
                return;
            }

            _draft = _model.Text;
            _saved = _model.SavedText;
            _hasSaved = _model.HasSavedDocument;
            _fileVersion = _model.FileVersion;
            hasUnsavedChanges = _model.IsDirty;
            saveChangesMessage = "기능 설정 초안에 저장하지 않은 변경이 있습니다.";
            EditorUtility.SetDirty(this);
        }

        public override void SaveChanges()
        {
            if (_model == null)
            {
                return;
            }

            SaveFile(false);
            if (!_model.IsDirty)
            {
                base.SaveChanges();
            }
        }

        private static string Stamp(FeatureAvailabilitySnapshot value)
        {
            return "구성 " + value.Stamp.Configuration.ContentRevision + " · 평가 " + value.Stamp.EvaluationRevision;
        }

        private static string Diagnostic(FeatureDiagnostic error)
        {
            return error.Code + " · " + error.Field + " · 대상 " + error.TargetId + " · 원인 " + error.CauseId + " · " + string.Join(" → ", error.DependencyPath) + (string.IsNullOrEmpty(error.Details) ? "" : "\n" + error.Details);
        }
    }
}
