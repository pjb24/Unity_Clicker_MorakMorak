using System;
using System.Collections.Generic;
using MorakMorak.Bootstrap;
using MorakMorak.Infrastructure;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    [CustomEditor(typeof(PlayerGameplayHost))]
    public sealed class PlayerGameplayHostEditor : UnityEditor.Editor
    {
        private readonly List<TextAsset> _selections = new List<TextAsset>();
        private readonly List<string> _labels = new List<string>();
        private bool _showResources, _showBindings;

        private void OnEnable() { RefreshChoices(); }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawPropertiesExcluding(serializedObject, "m_Script", "_themeSelection", "_themeDefinitions", "_themeCatalogs", "_themeCatalogsV2", "_themeHostShaders", "_themeAudioSource", "_presentationBindings");
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("테마", EditorStyles.boldLabel);
                DrawSelection();
                _showBindings = EditorGUILayout.Foldout(_showBindings, "사전 제작 장식·효과 연결", true);
                if (_showBindings)
                {
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("_presentationBindings"), new GUIContent("연결 설정"), true);
                    EditorGUILayout.HelpBox("Play 전에 제작한 슬롯·원본·Camera를 연결하세요. 선택 테마가 선언한 장식·효과만 사용하며, 연결 누락 시 생성으로 보충하지 않고 진단합니다.", MessageType.Info);
                }
                _showResources = EditorGUILayout.Foldout(_showResources, "테마 리소스 연결", true);
                if (_showResources)
                {
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("_themeDefinitions"), new GUIContent("테마 정의"), true);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("_themeCatalogs"), new GUIContent("에셋 카탈로그"), true);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("_themeCatalogsV2"), new GUIContent("v2 에셋 카탈로그"), true);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("_themeHostShaders"), new GUIContent("호스트 기본 Shader"), true);
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("_themeAudioSource"), new GUIContent("전용 오디오 소스"));
                    if (GUILayout.Button("테마 목록 새로 고침")) { RefreshChoices(); }
                }
            }
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawSelection()
        {
            SerializedProperty property = serializedObject.FindProperty("_themeSelection");
            TextAsset current = property.objectReferenceValue as TextAsset;
            int index = _selections.IndexOf(current);
            // Preserve direct external selections without offering inherited/default modes again.
            var labels = new List<string>(_labels);
            if (index < 0 && current != null)
            {
                var external = Read(current);
                object mode;
                if (external != null && external.TryGetValue("mode", out mode) && (mode as string == "Off" || mode as string == "Explicit"))
                { index = labels.Count; labels.Add("현재 외부 선택: " + current.name); }
            }
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUILayout.Popup("사용할 테마", index, labels.ToArray());
            if (EditorGUI.EndChangeCheck() && selected >= 0 && selected < _selections.Count)
            {
                property.objectReferenceValue = _selections[selected];
            }
            if (index < 0) { EditorGUILayout.HelpBox("사용 안함(Off) 또는 사용할 테마를 직접 선택하세요.", MessageType.Info); }
        }

        private void RefreshChoices()
        {
            _selections.Clear(); _labels.Clear();
            var titles = new Dictionary<string, string>(StringComparer.Ordinal);
            SerializedProperty definitions = serializedObject.FindProperty("_themeDefinitions");
            for (int index = 0; index < definitions.arraySize; index++)
            {
                var definition = Read(definitions.GetArrayElementAtIndex(index).objectReferenceValue as TextAsset);
                if (definition == null || !definition.ContainsKey("themeId") || !definition.ContainsKey("roles")) { continue; }
                string id = definition["themeId"] as string;
                object[] roles = definition["roles"] as object[];
                if (id == null || roles == null) { continue; }
                foreach (object value in roles)
                {
                    var role = value as Dictionary<string, object>;
                    if (role != null && role.ContainsKey("key") && role["key"] as string == "title" && role.ContainsKey("value"))
                    {
                        string title = role["value"] as string;
                        if (!string.IsNullOrWhiteSpace(title)) { titles[id] = title; }
                    }
                }
            }
            string[] guids = AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets/MorakMorak/Authoring/Selections" });
            Array.Sort(guids, StringComparer.Ordinal);
            foreach (string guid in guids)
            {
                TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(guid));
                var selection = Read(asset);
                if (selection == null || !selection.ContainsKey("mode")) { continue; }
                string mode = selection["mode"] as string;
                string label;
                if (mode == "Off") { label = "사용 안함 (Off)"; }
                else if (mode == "Explicit" && selection.ContainsKey("themeId") && selection["themeId"] is string)
                {
                    string id = (string)selection["themeId"]; string title;
                    label = titles.TryGetValue(id, out title) ? title + " (" + id + ")" : id;
                }
                else { continue; }
                _selections.Add(asset); _labels.Add(label);
            }
        }

        private static Dictionary<string, object> Read(TextAsset asset)
        {
            if (asset == null) { return null; }
            var parsed = new ConfigurationJsonCodec().Parse(asset.text);
            return parsed.IsValid ? parsed.Value as Dictionary<string, object> : null;
        }
    }
}
