using System.Collections.Generic;
using MorakMorak.Presentation;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    [CustomEditor(typeof(ThemeAssetCatalogV2))]
    public sealed class ThemeAssetCatalogV2Editor : UnityEditor.Editor
    {
        private string _message;

        private void SetPrototypeDefaults(ThemeAssetCatalogV2 catalog)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || catalog.EditorValidationInputsInitialized) { return; }

            const string root = PrototypeThemeSupplyAuthoring.SupplyRoot;
            string themePath;
            switch (AssetDatabase.GetAssetPath(catalog))
            {
                case root + "warm-catalog-v2.asset": themePath = root + "theme-0001.json"; break;
                case root + "cool-catalog-v2.asset": themePath = root + "theme-0002.json"; break;
                default: return;
            }

            var theme = AssetDatabase.LoadAssetAtPath<TextAsset>(themePath);
            var host = AssetDatabase.LoadAssetAtPath<Shader>(PrototypeThemeSupplyAuthoring.DefaultHostShaderPath);
            var effect = AssetDatabase.LoadAssetAtPath<Shader>(PrototypeThemeSupplyAuthoring.DefaultEffectShaderPath);
            if (theme == null || host == null || effect == null) { return; }

            serializedObject.Update();
            serializedObject.FindProperty("_editorValidationTheme").objectReferenceValue = theme;
            serializedObject.FindProperty("_editorValidationHostShader").objectReferenceValue = host;
            serializedObject.FindProperty("_editorValidationEffectShader").objectReferenceValue = effect;
            serializedObject.FindProperty("_editorValidationInputsInitialized").boolValue = true;
            serializedObject.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                var catalog = (ThemeAssetCatalogV2)target;
                SetPrototypeDefaults(catalog);
                serializedObject.Update(); EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_descriptor"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_editorValidationTheme"), new GUIContent("대응 테마 JSON"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_editorValidationHostShader"), new GUIContent("Prefab 검증용 호스트 기본 Shader"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_editorValidationEffectShader"), new GUIContent("효과 검증용 호스트 Shader"));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(catalog, "Change theme catalog validation inputs");
                    serializedObject.FindProperty("_editorValidationInputsInitialized").boolValue = true;
                    serializedObject.ApplyModifiedProperties();
                    catalog.ClearValidation();
                    EditorUtility.SetDirty(catalog);
                    AssetDatabase.SaveAssetIfDirty(catalog);
                    _message = null;
                }

                if (GUILayout.Button("참조 해석 / 구조 검증 / 봉인"))
                {
                    var shaders = new List<Shader>();
                    var host = catalog.EditorValidationHostShader;
                    var effect = catalog.EditorValidationEffectShader;
                    if (host != null) { shaders.Add(host); }
                    if (effect != null && effect != host) { shaders.Add(effect); }
                    var result = ThemeCatalogV2Validation.ValidateAndSeal(catalog, catalog.EditorValidationTheme, shaders.ToArray());
                    if (result.IsValid) { AssetDatabase.SaveAssetIfDirty(catalog); }
                    _message = result.IsValid ? "검증 완료: " + result.Value.Fingerprint : result.Error.Code + " " + result.Error.Field + " " + result.Error.Details;
                }
                EditorGUILayout.LabelField("준비된 참조 수", (catalog.CopyBindings() == null ? 0 : catalog.CopyBindings().Length).ToString());
                if (!string.IsNullOrEmpty(_message)) { EditorGUILayout.HelpBox(_message, MessageType.Info); }
            }
        }
    }
}
