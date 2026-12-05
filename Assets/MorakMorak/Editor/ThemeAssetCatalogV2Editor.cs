using System;
using System.Collections.Generic;
using MorakMorak.Presentation;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    [CustomEditor(typeof(ThemeAssetCatalogV2))]
    public sealed class ThemeAssetCatalogV2Editor : UnityEditor.Editor
    {
        [SerializeField] private TextAsset _theme;
        [SerializeField] private Shader _hostShader;
        [SerializeField] private Shader _effectShader;
        private string _message;
        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                serializedObject.Update(); EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_descriptor"));
                bool changed = EditorGUI.EndChangeCheck(); serializedObject.ApplyModifiedProperties();
                var catalog = (ThemeAssetCatalogV2)target;
                if (changed) { catalog.ClearValidation(); EditorUtility.SetDirty(catalog); }
                _theme = (TextAsset)EditorGUILayout.ObjectField("대응 테마 JSON", _theme, typeof(TextAsset), false);
                _hostShader = (Shader)EditorGUILayout.ObjectField("Prefab 검증용 호스트 기본 Shader", _hostShader, typeof(Shader), false);
                _effectShader = (Shader)EditorGUILayout.ObjectField("효과 검증용 호스트 Shader", _effectShader, typeof(Shader), false);
                if (GUILayout.Button("참조 해석 / 구조 검증 / 봉인"))
                {
                    var shaders = new List<Shader>();
                    if (_hostShader != null) { shaders.Add(_hostShader); }
                    if (_effectShader != null && _effectShader != _hostShader) { shaders.Add(_effectShader); }
                    var result = ThemeCatalogV2Validation.ValidateAndSeal(catalog, _theme, shaders.ToArray());
                    _message = result.IsValid ? "검증 완료: " + result.Value.Fingerprint : result.Error.Code + " " + result.Error.Field + " " + result.Error.Details;
                }
                EditorGUILayout.LabelField("준비된 참조 수", (catalog.CopyBindings() == null ? 0 : catalog.CopyBindings().Length).ToString());
                if (!string.IsNullOrEmpty(_message)) { EditorGUILayout.HelpBox(_message, MessageType.Info); }
            }
        }
    }
}
