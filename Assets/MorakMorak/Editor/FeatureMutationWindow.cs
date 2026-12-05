using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    // Explicit user actions only. Uses the existing CLI backend's byte backup/restore contract.
    public sealed class FeatureMutationWindow : EditorWindow
    {
        [Serializable]
        private sealed class Inspection
        {
            public int SchemaVersion = 0;
            public string Mode = "";
            public bool BackupExists = false;
            public string SourceState = "";
            public bool RestoreBlocked = false;
            public int Phase2MutationCount = 0;
            public Entry[] Mutations = null;
            public string[] Errors = null;
            public bool TestsExecuted = false;
        }

        [Serializable]
        private sealed class Entry
        {
            public string id = "";
            public string test = "";
            public string expected = "";
            public string path = "";
            public string caseSelector = "";
        }

        private Inspection _inspection;
        [SerializeField]
        private string _message = "적용 → 지정 테스트의 예상 실패 확인 → 복원 → 같은 테스트 성공 확인 순서로 사용하세요.";
        private Vector2 _scroll;
        private GUIStyle _wrappedOutput;
        [SerializeField]
        private bool _timedOut;
        [SerializeField]
        private int _pendingProcessId;
        private const string PendingProcessKey = "MorakMorak.FeatureMutation.PendingProcessId";
        private static string ProjectRoot
        {
            get
            {
                return Path.GetDirectoryName(UnityEngine.Application.dataPath);
            }
        }

        private static string StatePath
        {
            get
            {
                return Path.Combine(ProjectRoot, "Library/MorakMorakFeatureMutation.json");
            }
        }

        [MenuItem("MorakMorak/Feature Tests/Mutation Tools")]
        public static void OpenWindow()
        {
            GetWindow<FeatureMutationWindow>("기능/표현 결함 테스트");
        }

        [MenuItem("MorakMorak/Presentation/Mutation Tools")]
        public static void OpenPresentationWindow()
        {
            OpenWindow();
        }

        private void OnEnable()
        {
            minSize = new Vector2(600, 460);
            if (_pendingProcessId <= 0) { _pendingProcessId = SessionState.GetInt(PendingProcessKey, 0); }
            if (_pendingProcessId > 0) { _timedOut = true; }
            _inspection = null;
            Run("Inspect", null);
        }

        private void OnGUI()
        {
            Inspection displayed = _inspection;
            if (_wrappedOutput == null)
            {
                _wrappedOutput = new GUIStyle(EditorStyles.textArea)
                {wordWrap = true};
            }

            EditorGUILayout.HelpBox("이 도구는 테스트용으로 제품 소스 하나를 임시 변경합니다. 테스트는 직접 Test Runner에서 실행하세요. 기존 Policy Tests 메뉴와 동시에 사용하지 마세요. 마지막에는 반드시 복원하세요.", MessageType.Warning);
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;
            bool active = File.Exists(StatePath);
            bool policyActive = File.Exists(Path.Combine(ProjectRoot, "Library/MorakMorakPolicyMutation.json"));
            EditorGUILayout.LabelField("복원 백업", active ? "있음 · 복원 필요" : "없음");
            EditorGUILayout.LabelField("백엔드 상태", _inspection == null ? "확인 필요" : _inspection.Mode);
            if (_inspection != null && _inspection.BackupExists)
            {
                EditorGUILayout.LabelField("원본 상태", _inspection.SourceState);
                if (_inspection.RestoreBlocked)
                {
                    EditorGUILayout.HelpBox("적용 뒤 코드가 편집되었습니다. 편집 내용을 보존한 채 충돌을 정리하고 상태를 다시 확인하세요. 자동 복원은 차단되어 있습니다.", MessageType.Warning);
                }
            }
            if (policyActive) { EditorGUILayout.HelpBox("Policy Tests의 변이를 먼저 복원하세요.", MessageType.Info); }
            if (_timedOut) { EditorGUILayout.HelpBox("이전 백엔드의 종료가 확인될 때까지 적용/복원을 차단합니다. 현재 상태 확인으로 다시 확인할 수 있습니다.", MessageType.Info); }
            if (_inspection != null && _inspection.Phase2MutationCount == 0)
            {
                EditorGUILayout.HelpBox("현재 Roadmap 02 Phase 2 실험은 아직 등록되지 않았습니다.", MessageType.Info);
            }
            if (busy)
            {
                EditorGUILayout.HelpBox("Play Mode·컴파일·에셋 갱신이 끝난 뒤 사용하세요.", MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(busy))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("현재 상태 확인 / 목록 다시 읽기"))
                {
                    Run("Inspect", null);
                }

                using (new EditorGUI.DisabledScope(!active || policyActive || _timedOut || _inspection == null || !_inspection.BackupExists || _inspection.RestoreBlocked))
                {
                    if (GUILayout.Button("원본으로 복원"))
                    {
                        Run("Restore", null);
                    }
                }

                EditorGUILayout.EndHorizontal();
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            using (new EditorGUI.DisabledScope(busy))
            {
                if (displayed != null)
                {
                    foreach (Entry entry in displayed.Mutations)
                    {
                        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                        EditorGUILayout.LabelField(entry.id, EditorStyles.boldLabel);
                        Copyable(entry.test);
                        Copyable(entry.path);
                        if (!string.IsNullOrEmpty(entry.caseSelector)) { Copyable("대상 사례: " + entry.caseSelector); }
                        if (GUILayout.Button("테스트 이름 복사"))
                        {
                            EditorGUIUtility.systemCopyBuffer = entry.test;
                        }

                        EditorGUILayout.HelpBox(entry.expected, MessageType.Info);
                        using (new EditorGUI.DisabledScope(active || policyActive || _timedOut || _inspection == null || _inspection.BackupExists || _inspection.Mode != "None"))
                        {
                            if (GUILayout.Button("이 결함 적용") && EditorUtility.DisplayDialog("테스트 결함 적용", entry.id + "을 적용합니다. 지정 테스트의 예상 실패를 확인한 뒤 원본으로 복원하세요.", "적용", "취소"))
                            {
                                Run("Apply", entry.id);
                            }
                        }

                        EditorGUILayout.EndVertical();
                    }
                }
            }

            EditorGUILayout.LabelField("작업 결과", EditorStyles.boldLabel);
            Copyable(_message);
            if (GUILayout.Button("작업 결과 복사"))
            {
                EditorGUIUtility.systemCopyBuffer = _message;
            }

            EditorGUILayout.EndScrollView();
        }

        private void Copyable(string text)
        {
            if (text == null) { text = ""; }
            float width = Mathf.Max(120, position.width - 60);
            float height = Mathf.Max(40, _wrappedOutput.CalcHeight(new GUIContent(text), width));
            EditorGUILayout.SelectableLabel(text, _wrappedOutput, GUILayout.Width(width), GUILayout.Height(height));
        }

        private static string Quote(string value)
        {
            if (value.IndexOfAny(new[]{'"', '\r', '\n', '\0'}) >= 0)
            {
                throw new ArgumentException("지원하지 않는 명령 인수입니다.");
            }

            return "\"" + value + "\"";
        }

        private void Run(string mode, string mutation)
        {
            try
            {
                if (mode != "Inspect" && mode != "Restore" && mode != "Apply")
                {
                    throw new ArgumentException("Unknown mode");
                }

                ConfirmPendingProcessExit();
                if (mode != "Inspect" && (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || _timedOut || _inspection == null))
                {
                    throw new InvalidOperationException("현재 상태와 이전 백엔드 종료를 확인한 뒤 사용하세요.");
                }
                if (mode == "Apply" && (!Listed(mutation) || File.Exists(StatePath) || _inspection.BackupExists || _inspection.Mode != "None"))
                {
                    throw new InvalidOperationException("현재 검증된 목록의 항목을 선택하고 기존 변이를 먼저 복원하세요.");
                }
                if (mode == "Restore" && (!_inspection.BackupExists || _inspection.RestoreBlocked)) { throw new InvalidOperationException("복원 가능한 백업이 없습니다. 현재 상태를 다시 확인하세요."); }
                Command result = ExecuteBackend(mode, mutation);
                _message = result.Display;
                _inspection = null;
                if (mode == "Inspect") { AcceptInspection(result); }
                else
                {
                    string actionResult = _message;
                    try
                    {
                        Command inspection = ExecuteBackend("Inspect", null);
                        _message = actionResult + "\n\n현재 상태 재확인\n" + inspection.Display;
                        AcceptInspection(inspection);
                    }
                    finally { if (result.ExitCode == 0) { AssetDatabase.Refresh(); } }
                }
            }
            catch (Exception exception)
            {
                _inspection = null;
                _message += "\n도구 실행 실패: " + exception.GetType().Name + " · " + exception.Message;
            }
            finally
            {
                EditorUtility.SetDirty(this);
                Repaint();
            }
        }

        private bool Listed(string id)
        {
            if (_inspection == null || id == null) { return false; }
            foreach (Entry entry in _inspection.Mutations) { if (entry.id == id) { return true; } }
            return false;
        }

        private void AcceptInspection(Command command)
        {
            if (command.ExitCode != 0 || !string.IsNullOrWhiteSpace(command.Error)) { throw new InvalidOperationException("백엔드 상태 확인이 실패했습니다."); }
            Inspection value = JsonUtility.FromJson<Inspection>(command.Output);
            if (value == null || value.SchemaVersion != 1 || value.Errors == null || value.Errors.Length != 0 || value.Mutations == null || value.TestsExecuted
                || string.IsNullOrEmpty(value.Mode) || (value.BackupExists ? value.Mode == "None" : value.Mode != "None"))
            { throw new InvalidOperationException("지원하지 않거나 불완전한 백엔드 상태입니다."); }
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (Entry entry in value.Mutations)
            {
                if (entry == null || string.IsNullOrEmpty(entry.id) || string.IsNullOrEmpty(entry.path) || string.IsNullOrEmpty(entry.test) || string.IsNullOrEmpty(entry.expected) || !ids.Add(entry.id))
                { throw new InvalidOperationException("백엔드 결함 목록이 불완전합니다."); }
            }
            if (value.BackupExists && value.SourceState != "Mutated" && value.SourceState != "Original" && value.SourceState != "Edited") { throw new InvalidOperationException("알 수 없는 원본 상태입니다."); }
            if (value.BackupExists && !ids.Contains(value.Mode)) { throw new InvalidOperationException("활성 결함이 현재 목록에 없습니다."); }
            if (value.BackupExists && value.RestoreBlocked != (value.SourceState == "Edited")) { throw new InvalidOperationException("복원 상태가 일치하지 않습니다."); }
            _inspection = value;
        }

        private void ConfirmPendingProcessExit()
        {
            if (!_timedOut || _pendingProcessId <= 0) { return; }
            try { using (Process process = Process.GetProcessById(_pendingProcessId)) { if (!process.HasExited) { return; } } }
            catch (ArgumentException) { }
            _pendingProcessId = 0; _timedOut = false; SessionState.SetInt(PendingProcessKey, 0);
        }

        private sealed class Command
        {
            internal int ExitCode;
            internal string Output, Error;
            internal string Display { get { return "종료 코드 " + ExitCode + "\n" + Output + "\n" + Error; } }
        }

        private Command ExecuteBackend(string mode, string mutation)
        {
            string script = Path.Combine(ProjectRoot, "Tools/Validation/Invoke-FeatureMutation.ps1");
            var start = new ProcessStartInfo{FileName = "powershell.exe", Arguments = "-NoProfile -ExecutionPolicy Bypass -File " + Quote(script) + " -Utf8Output -ProjectRoot " + Quote(ProjectRoot) + " -Mode " + mode + (mutation == null ? "" : " -Mutation " + Quote(mutation)), WorkingDirectory = ProjectRoot, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8};
            using (Process process = Process.Start(start))
            {
                if (process == null) { throw new InvalidOperationException("결함 도구를 시작하지 못했습니다."); }
                var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(10000))
                {
                    _timedOut = true; _pendingProcessId = process.Id;
                    SessionState.SetInt(PendingProcessKey, _pendingProcessId);
                    throw new TimeoutException("백엔드를 강제 종료하지 않았습니다. 프로세스 " + process.Id + " 종료 뒤 현재 상태를 확인하세요. 백업/편집 내용은 보존하세요.");
                }
                return new Command{ExitCode = process.ExitCode, Output = output.GetAwaiter().GetResult(), Error = error.GetAwaiter().GetResult()};
            }
        }
    }
}
