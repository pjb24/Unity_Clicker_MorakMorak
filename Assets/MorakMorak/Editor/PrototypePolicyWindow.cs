using System;
using System.Collections.Generic;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    public sealed class PrototypePolicyWindow : EditorWindow
    {
        private const string SourceKey = "Assets/MorakMorak/Policies/PrototypePolicy.json";
        [SerializeField] private string _text = "", _saved = "", _version = "";
        [SerializeField] private int _highWater;
        [SerializeField] private List<PendingNumber> _persistedEdits = new List<PendingNumber>();
        private PrototypePolicyEditorModel _model;
        private readonly Dictionary<string, PendingNumber> _edits = new Dictionary<string, PendingNumber>(StringComparer.Ordinal);
        private Action _command;
        private bool _working;
        private bool _skipEdits;
        private Vector2 _scroll;
        private GUIStyle _wrap;
        private string _operation = "원본을 읽은 후 수치를 편집하세요.";

        [MenuItem("MorakMorak/Configuration/Prototype Balance")]
        public static void OpenWindow()
        {
            GetWindow<PrototypePolicyWindow>("프로토타입 수치");
        }

        private void OnEnable()
        {
            minSize = new Vector2(580, 500);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            _edits.Clear();
            foreach (PendingNumber edit in _persistedEdits)
            {
                _edits[edit.Id + ":" + edit.Field] = edit;
            }
            Queue(Initialize);
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.delayCall -= ExecutePending;
            _command = null;
            FlushEdits(); Persist();
            if (_model != null)
            {
                _model.Dispose();
                _model = null;
            }
        }

        private void Initialize()
        {
            string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            var input = new ConfigurationJsonCodec().Parse(File.ReadAllText(Path.Combine(root, "AI/00_Project/IDENTIFIER_POLICY.json")));
            if (!input.IsValid)
            {
                _operation = Diagnostic(input.Error);
                return;
            }
            var catalog = FeatureCatalog.FromIdentifierProfile(input.Value);
            if (!catalog.IsValid)
            {
                _operation = Diagnostic(catalog.Error);
                return;
            }
            PrototypePolicyEditorModel candidate = new PrototypePolicyEditorModel(new ConfigurationFileStore(root), new PrototypePolicyJsonCodec(), new PrototypePolicyValidator(catalog.Value));
            FeatureValidationResult<PrototypePolicySnapshot> opened = string.IsNullOrEmpty(_version) ? candidate.Open(SourceKey)
                : candidate.Restore(SourceKey, _text, _saved, _version, _highWater);
            if (!opened.IsValid)
            {
                _operation = Diagnostic(opened.Error);
                candidate.Dispose();
                return;
            }
            if (_model != null)
            {
                _model.Dispose();
            }
            _model = candidate;
            _operation = "편집 문서를 준비했습니다. 실행 중 설정이나 게임 상태에는 적용하지 않습니다.";
        }

        private void OnGUI()
        {
            if (_wrap == null) { _wrap = new GUIStyle(EditorStyles.textArea) { wordWrap = true, richText = false }; }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("프로토타입 가격 · 생산 설정", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(SourceKey, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            using (new EditorGUI.DisabledScope(_working || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (_model == null)
                {
                    if (GUILayout.Button("원본 다시 읽기"))
                    {
                        Queue(Initialize);
                    }
                }
                else
                {
                    foreach (PrototypePolicyEditRow row in _model.Rows)
                    {
                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField(row.Name + " (" + row.Id + ")", EditorStyles.boldLabel);
                        Number(row.Id, "basePrice", "초기 가격 B", row.BasePrice);
                        Number(row.Id, "growthRatio", "가격 증가 배율 r (>1)", row.GrowthRatio);
                        Number(row.Id, "production", "개체당 회당 생산량", row.Production);
                        Number(row.Id, "periodSeconds", "생산 주기 (초)", row.PeriodSeconds);
                    }
                    EditorGUILayout.Space();
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("검증"))
                    {
                        Queue(() => Report(_model.Validate()));
                    }
                    if (GUILayout.Button("저장"))
                    {
                        Queue(() => Report(_model.Save()));
                    }
                    if (GUILayout.Button("다시 열기"))
                    {
                        Queue(Reload, true);
                    }
                    using (new EditorGUI.DisabledScope(!_model.CanUndo)) { if (GUILayout.Button("Undo")) { Queue(() => Report(_model.Undo())); } }
                    using (new EditorGUI.DisabledScope(!_model.CanRedo)) { if (GUILayout.Button("Redo")) { Queue(() => Report(_model.Redo())); } }
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.LabelField((_model.IsDirty || _edits.Count > 0 ? "미저장" : "저장 원본과 일치") + " / " + (_model.IsValidated ? "유효 후보" : "검증 필요"));
                    EditorGUILayout.LabelField("관측 최대 policyRevision: " + _model.HighWaterRevision);
                    EditorGUILayout.HelpBox("정수·유한 소수·분수를 입력합니다 (예: 25, 1.5, 6/5). 저장은 명시적으로 수행합니다. 새 Play로 시작할 때 contentRevision을 추가로 올릴 필요는 없습니다. 이전 정의를 보유한 같은 로더에서 변경된 정책을 다시 읽는 경우에는 contentRevision도 올려야 합니다.", MessageType.Info);
                    if (GUILayout.Button("게임 구성 편집기 열기"))
                    {
                        Queue(FeatureConfigurationWindow.OpenWindow);
                    }
                    if (GUILayout.Button("초안 JSON 복사"))
                    {
                        EditorGUIUtility.systemCopyBuffer = _model.Text;
                    }
                    EditorGUILayout.SelectableLabel(_model.Text, _wrap, GUILayout.MinHeight(100));
                }
            }
            string message = _operation + (_model != null && _model.Error != null ? "\n" + Diagnostic(_model.Error) : "");
            EditorGUILayout.SelectableLabel(message, _wrap, GUILayout.MinHeight(70));
            if (GUILayout.Button("진단 복사"))
            {
                EditorGUIUtility.systemCopyBuffer = message;
            }
            EditorGUILayout.EndScrollView();
        }

        private void Number(string id, string field, string label, string value)
        {
            PendingNumber pending;
            string key = id + ":" + field;
            string shown = _edits.TryGetValue(key, out pending) ? pending.Value : value;
            string display = shown ?? "";
            string changed = EditorGUILayout.TextField(label, display);
            if (changed == display)
            {
                return;
            }
            _edits[key] = new PendingNumber(id, field, changed);
            hasUnsavedChanges = true;
            Schedule();
        }

        private bool FlushEdits()
        {
            if (_model == null)
            {
                return true;
            }
            List<PendingNumber> pending = new List<PendingNumber>(_edits.Values);
            _edits.Clear();
            for (int index = 0; index < pending.Count; index++)
            {
                PendingNumber edit = pending[index];
                FeatureValidationResult<string> result = _model.SetNumber(edit.Id, edit.Field, edit.Value);
                if (!result.IsValid)
                {
                    for (int remaining = index; remaining < pending.Count; remaining++)
                    {
                        PendingNumber item = pending[remaining]; _edits[item.Id + ":" + item.Field] = item;
                    }
                    _operation = Diagnostic(result.Error); return false;
                }
            }
            return true;
        }

        private void Reload()
        {
            if ((_model.IsDirty || _edits.Count > 0) && !EditorUtility.DisplayDialog("미저장 변경", "미저장 수치를 버리고 원본을 다시 여시겠습니까?", "다시 열기", "취소"))
            {
                return;
            }
            var result = _model.Open(SourceKey, true);
            if (result.IsValid)
            {
                _edits.Clear();
            }
            Report(result);
        }

        private void Queue(Action command, bool skipEdits = false)
        {
            if (_command != null || _working)
            {
                _operation = "다른 작업이 대기/실행 중입니다.";
                return;
            }
            _command = command; _skipEdits = skipEdits; Schedule();
        }
        private void Schedule()
        {
            EditorApplication.delayCall -= ExecutePending;
            EditorApplication.delayCall += ExecutePending;
        }
        private void ExecutePending()
        {
            EditorApplication.delayCall -= ExecutePending;
            if (_working)
            {
                return;
            }
            Action command = _command; _command = null; _working = true;
            bool skip = _skipEdits; _skipEdits = false;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                {
                    return;
                }
                bool initializing = _model == null;
                if ((skip || FlushEdits()) && command != null)
                {
                    command();
                }
                if (initializing && _model != null)
                {
                    FlushEdits();
                }
            }
            catch (Exception error)
            {
                _operation = error.ToString();
            }
            finally
            {
                _working = false;
                Persist();
                Repaint();
            }
        }
        private void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                EditorApplication.delayCall -= ExecutePending; _command = null; FlushEdits(); Persist();
            }
        }
        private void Persist()
        {
            if (_model == null)
            {
                return;
            }
            _text = _model.Text; _saved = _model.SavedText; _version = _model.FileVersion; _highWater = _model.HighWaterRevision;
            _persistedEdits = new List<PendingNumber>(_edits.Values);
            hasUnsavedChanges = _model.IsDirty || _edits.Count > 0; saveChangesMessage = "프로토타입 수치에 저장하지 않은 변경이 있습니다.";
            EditorUtility.SetDirty(this);
        }
        public override void SaveChanges()
        {
            if (_model == null || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !FlushEdits())
            {
                return;
            }
            EditorApplication.delayCall -= ExecutePending; _command = null;
            FeatureValidationResult<PrototypePolicySnapshot> result = _model.Save(); Report(result); Persist();
            if (result.IsValid)
            {
                base.SaveChanges();
            }
        }
        private void Report<T>(FeatureValidationResult<T> result) where T : class { _operation = result.IsValid ? "작업을 완료했습니다." : Diagnostic(result.Error); }
        private static string Diagnostic(FeatureDiagnostic error)
        {
            return error.Code + "\n" + error.Field + "\n" + error.TargetId + "\n" + error.Details;
        }
        [Serializable]
        private sealed class PendingNumber
        {
            [SerializeField] private string _id, _field, _value;
            internal string Id { get { return _id; } }
            internal string Field { get { return _field; } }
            internal string Value { get { return _value; } }
            internal PendingNumber(string id, string field, string value)
            {
                _id = id;
                _field = field;
                _value = value;
            }
        }
    }
}
