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
        private sealed class Manifest
        {
            public int schemaVersion = 0;
            public Entry[] mutations = new Entry[0];
        }

        [Serializable]
        private sealed class Entry
        {
            public string id = "";
            public string test = "";
            public string expected = "";
        }

        private Manifest _manifest;
        [SerializeField]
        private string _message = "적용 → 지정 테스트의 예상 실패 확인 → 복원 → 같은 테스트 성공 확인 순서로 사용하세요.";
        private Vector2 _scroll;
        private GUIStyle _wrappedOutput;
        [SerializeField]
        private bool _timedOut;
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
            try
            {
                _manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(ProjectRoot, "Tools/Validation/Phase02Verification.json")));
                Manifest presentation = JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(ProjectRoot, "Tools/Validation/Phase03Verification.json")));
                if (_manifest == null || _manifest.schemaVersion != 1 || _manifest.mutations == null || _manifest.mutations.Length != 3)
                {
                    throw new InvalidOperationException("지원하지 않는 결함 목록입니다.");
                }

                if (presentation == null || presentation.schemaVersion != 1 || presentation.mutations == null || presentation.mutations.Length != 5)
                {
                    throw new InvalidOperationException("지원하지 않는 표현 결함 목록입니다.");
                }

                System.Collections.Generic.List<Entry> entries = new System.Collections.Generic.List<Entry>(_manifest.mutations);
                entries.AddRange(presentation.mutations);
                _manifest.mutations = entries.ToArray();
            }
            catch (Exception exception)
            {
                _manifest = null;
                _message = "결함 목록 읽기 실패: " + exception.Message;
            }
        }

        private void OnGUI()
        {
            if (_wrappedOutput == null)
            {
                _wrappedOutput = new GUIStyle(EditorStyles.textArea)
                {wordWrap = true};
            }

            EditorGUILayout.HelpBox("이 도구는 테스트용으로 제품 소스 하나를 임시 변경합니다. 테스트는 직접 Test Runner에서 실행하세요. 기존 Policy Tests 메뉴와 동시에 사용하지 마세요. 마지막에는 반드시 복원하세요.", MessageType.Warning);
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;
            bool active = File.Exists(StatePath);
            EditorGUILayout.LabelField("복원 백업", active ? "있음 · 복원 필요" : "없음");
            if (busy)
            {
                EditorGUILayout.HelpBox("Play Mode·컴파일·에셋 갱신이 끝난 뒤 사용하세요.", MessageType.Info);
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            using (new EditorGUI.DisabledScope(busy))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("현재 상태 확인"))
                {
                    Run("Inspect", null);
                }

                using (new EditorGUI.DisabledScope(!active || _timedOut))
                {
                    if (GUILayout.Button("원본으로 복원"))
                    {
                        Run("Restore", null);
                    }
                }

                EditorGUILayout.EndHorizontal();
                if (_manifest != null)
                {
                    foreach (Entry entry in _manifest.mutations)
                    {
                        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                        EditorGUILayout.LabelField(entry.id, EditorStyles.boldLabel);
                        Copyable(entry.test);
                        if (GUILayout.Button("테스트 이름 복사"))
                        {
                            EditorGUIUtility.systemCopyBuffer = entry.test;
                        }

                        EditorGUILayout.HelpBox(entry.expected, MessageType.Info);
                        using (new EditorGUI.DisabledScope(active || _timedOut))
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

                if (mutation != null && mutation != "ClearChildRequest" && mutation != "IgnoreAdditionalDependency" && mutation != "AllowUnimplementedOn" && mutation != "ThemeOffChangesRequests" && mutation != "AllowThemeBehaviorField" && mutation != "AllowMissingThemeRole" && mutation != "AllowMissingThemeAsset" && mutation != "AcceptStalePresentationRequest")
                {
                    throw new ArgumentException("Unknown mutation");
                }

                string script = Path.Combine(ProjectRoot, "Tools/Validation/Invoke-FeatureMutation.ps1");
                ProcessStartInfo start = new ProcessStartInfo{FileName = "powershell.exe", Arguments = "-NoProfile -ExecutionPolicy Bypass -File " + Quote(script) + " -Utf8Output -ProjectRoot " + Quote(ProjectRoot) + " -Mode " + mode + (mutation == null ? "" : " -Mutation " + mutation), WorkingDirectory = ProjectRoot, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8};
                using (Process process = Process.Start(start))
                {
                    if (process == null)
                    {
                        throw new InvalidOperationException("결함 도구를 시작하지 못했습니다.");
                    }

                    System.Threading.Tasks.Task<string> output = process.StandardOutput.ReadToEndAsync();
                    System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(10000))
                    {
                        _timedOut = true;
                        _message = "처리 시간이 초과되었습니다. 백엔드를 강제 종료하지 않았습니다. 프로세스 " + process.Id + " 종료를 확인한 뒤 창을 다시 열어 상태를 확인하세요. 백업/사용자 편집을 삭제하지 마세요.";
                        return;
                    }

                    _message = "종료 코드 " + process.ExitCode + "\n" + output.GetAwaiter().GetResult() + "\n" + error.GetAwaiter().GetResult();
                    if (process.ExitCode == 0 && mode != "Inspect")
                    {
                        AssetDatabase.Refresh();
                    }
                }
            }
            catch (Exception exception)
            {
                _message = "도구 실행 실패: " + exception.GetType().Name + " · " + exception.Message;
            }
            finally
            {
                EditorUtility.SetDirty(this);
                Repaint();
            }
        }
    }
}
