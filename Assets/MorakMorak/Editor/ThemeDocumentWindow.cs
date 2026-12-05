using System;
using System.Collections.Generic;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    public sealed class ThemeDocumentWindow : EditorWindow
    {
        [SerializeField] private string _draft = "", _catalogText = "", _path = "", _version = "", _themeId = "theme-0001";
        private ThemeDocumentWorkspace _workspace;
        private FeatureCatalog _catalog;
        private string _message = "v1은 원래 버전으로 저장합니다. v2 전환은 새 대상에 명시적으로 내보내세요.";
        private Vector2 _scroll;
        private GUIStyle _wrappedJson;
        private GUIStyle _wrappedLabel;
        private GUIStyle _wrappedButton;
        [SerializeField] private ThemeAssetCatalogV2 _unityCatalog;
        [SerializeField] private TextAsset _catalogFile;
        [SerializeField] private Shader _hostShader;
        [SerializeField] private string _catalogVersion, _savedCatalogText;
        [MenuItem("MorakMorak/Presentation/Theme Documents (v1-v2)")]
        public static void OpenWindow() { GetWindow<ThemeDocumentWindow>("테마 문서 v1/v2"); }
        private void OnEnable()
        {
            try
            {
                string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
                var profile = new ConfigurationJsonCodec().Parse(File.ReadAllText(Path.Combine(root, "Assets/MorakMorak/Policies/IdentifierProfile.json")));
                if (!profile.IsValid) { _message = profile.Error.Code; return; }
                var catalog = FeatureCatalog.FromIdentifierProfile(profile.Value);
                if (!catalog.IsValid) { _message = catalog.Error.Code; return; }
                _catalog = catalog.Value; _workspace = NewWorkspace();
                string draft = _draft;
                if (!string.IsNullOrEmpty(_path))
                {
                    var store = Store(_path);
                    var read = store.Read(Path.GetFileName(_path));
                    if (read.IsValid && read.Value.Version == _version) { _workspace.Open(store, Path.GetFileName(_path)); }
                    else { _path = ""; _version = ""; _message = "원본 변경/읽기 실패: 초안을 유지했습니다. 다시 열거나 다른 이름으로 저장하세요."; }
                }
                _workspace.SetText(draft); _workspace.SetCatalogText(_catalogText);
            }
            catch (Exception error) { _message = error.Message; }
        }
        private ThemeDocumentWorkspace NewWorkspace() { return new ThemeDocumentWorkspace(_catalog, new PresentationDataCodec()); }
        private void OnGUI()
        {
            if (_workspace == null) { EditorGUILayout.HelpBox(_message, MessageType.Error); return; }
            if (_wrappedJson == null) { _wrappedJson = new GUIStyle(EditorStyles.textArea) { wordWrap = true, richText = false }; }
            if (_wrappedLabel == null) { _wrappedLabel = new GUIStyle(EditorStyles.boldLabel) { wordWrap = true, richText = false }; }
            if (_wrappedButton == null) { _wrappedButton = new GUIStyle(GUI.skin.button) { wordWrap = true, richText = false }; }
            float jsonWidth = Mathf.Max(1, position.width - 24);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(jsonWidth)))
                {
                    DrawDescription("새 문서 Theme ID", jsonWidth);
                    _themeId = EditorGUILayout.TextField(GUIContent.none, _themeId, GUILayout.Width(jsonWidth));
                    if (DrawButton("새 v2 문서", jsonWidth) && Discard()) { NewDocument(); }
                    if (DrawButton("열기 / 다시 열기", jsonWidth) && Discard()) { OpenFile(); }
                    if (DrawButton("테마 Undo", jsonWidth)) { _workspace.Undo(); }
                    if (DrawButton("테마 Redo", jsonWidth)) { _workspace.Redo(); }
                    DrawDescription("테마 JSON (v1/v2)", jsonWidth);
                    float themeHeight = Mathf.Max(220, _wrappedJson.CalcHeight(new GUIContent(_workspace.Text), jsonWidth));
                    string text = EditorGUILayout.TextArea(_workspace.Text, _wrappedJson, GUILayout.Width(jsonWidth), GUILayout.Height(themeHeight));
                    if (text != _workspace.Text) { _workspace.SetText(text); }
                    DrawDescription("v2 카탈로그 descriptor JSON (선언 자원이 있으면 필요)", jsonWidth);
                    float catalogHeight = Mathf.Max(120, _wrappedJson.CalcHeight(new GUIContent(_workspace.CatalogText), jsonWidth));
                    string descriptor = EditorGUILayout.TextArea(_workspace.CatalogText, _wrappedJson, GUILayout.Width(jsonWidth), GUILayout.Height(catalogHeight));
                    if (descriptor != _workspace.CatalogText) { _workspace.SetCatalogText(descriptor); }
                    DrawDescription("카탈로그 JSON 파일", jsonWidth);
                    _catalogFile = (TextAsset)EditorGUILayout.ObjectField(GUIContent.none, _catalogFile, typeof(TextAsset), false, GUILayout.Width(jsonWidth));
                    if (DrawButton("카탈로그 파일 읽기", jsonWidth)) { ReadCatalog(); }
                    if (DrawButton("카탈로그 저장 / 새 파일", jsonWidth)) { SaveCatalog(); }
                    if (DrawButton("검증", jsonWidth)) { Result(_workspace.Validate()); }
                    if (DrawButton("저장", jsonWidth)) { Save(false); }
                    if (DrawButton("다른 이름 저장", jsonWidth)) { Save(true); }
                    if (DrawButton("새 대상에 v2 명시 내보내기", jsonWidth)) { Export(); }
                    EditorGUILayout.Space();
                    DrawDescription("v2 자원 카탈로그", jsonWidth);
                    _unityCatalog = (ThemeAssetCatalogV2)EditorGUILayout.ObjectField(GUIContent.none, _unityCatalog, typeof(ThemeAssetCatalogV2), false, GUILayout.Width(jsonWidth));
                    DrawDescription("호스트 기본 Shader (Prefab만)", jsonWidth);
                    _hostShader = (Shader)EditorGUILayout.ObjectField(GUIContent.none, _hostShader, typeof(Shader), false, GUILayout.Width(jsonWidth));
                    if (DrawButton("새 폴더에 packageSchema 2 내보내기", jsonWidth)) { ExportPackage(); }
                    if (DrawButton("패키지 폴더 검증 (현재 공급 교체 없음)", jsonWidth)) { ValidatePackage(); }
                    DrawDescription("검증됨: " + _workspace.IsValidated + " / 미저장: " + _workspace.IsDirty, jsonWidth);
                    EditorGUILayout.HelpBox(_message ?? "", MessageType.Info);
                }
                EditorGUILayout.EndScrollView();
            }
            _draft = _workspace.Text; _catalogText = _workspace.CatalogText; _version = _workspace.FileVersion;
            SyncUnsavedState();
        }
        private void DrawDescription(string text, float width)
        {
            float height = Mathf.Max(EditorGUIUtility.singleLineHeight, _wrappedLabel.CalcHeight(new GUIContent(text), width));
            EditorGUILayout.LabelField(text, _wrappedLabel, GUILayout.Width(width), GUILayout.Height(height));
        }
        private bool DrawButton(string text, float width)
        {
            float height = Mathf.Max(EditorGUIUtility.singleLineHeight + 6, _wrappedButton.CalcHeight(new GUIContent(text), width));
            return GUILayout.Button(text, _wrappedButton, GUILayout.Width(width), GUILayout.Height(height));
        }
        private void SyncUnsavedState()
        {
            hasUnsavedChanges = _workspace != null && (_workspace.Text.Length > 0 && _workspace.IsDirty || _workspace.CatalogText != (_savedCatalogText ?? ""));
            saveChangesMessage = "테마 또는 카탈로그에 저장하지 않은 초안이 있습니다.";
        }
        public override void SaveChanges()
        {
            if (_workspace == null || EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            if (_workspace.Text.Length > 0 && _workspace.IsDirty) { Save(false); }
            if (_workspace.CatalogText != (_savedCatalogText ?? "")) { SaveCatalog(); }
            SyncUnsavedState();
            if (!hasUnsavedChanges) { base.SaveChanges(); }
        }
        private bool Discard() { return !(_workspace.IsDirty || _workspace.CatalogText != (_savedCatalogText ?? "")) || EditorUtility.DisplayDialog("미저장 초안", "현재 초안을 버리고 진행합니까?", "진행", "취소"); }
        private void ReadCatalog()
        {
            if (_catalogFile == null) { _message = "카탈로그 JSON 파일을 지정하세요."; return; }
            if (_workspace.CatalogText != (_savedCatalogText ?? "") && !EditorUtility.DisplayDialog("카탈로그 초안", "카탈로그 초안을 다시 읽습니까?", "읽기", "취소")) { return; }
            string path = ThemeCatalogV2Validation.PhysicalPath(AssetDatabase.GetAssetPath(_catalogFile));
            var read = Store(path).Read(Path.GetFileName(path));
            if (!read.IsValid) { _message = read.Error.Code; return; }
            _catalogVersion = read.Value.Version; _savedCatalogText = read.Value.Text; _workspace.SetCatalogText(read.Value.Text);
        }
        private void SaveCatalog()
        {
            if (!_workspace.Validate() || _workspace.Catalog == null) { Result(false); return; }
            string path = _catalogFile == null ? EditorUtility.SaveFilePanel("새 카탈로그 JSON", UnityEngine.Application.dataPath, _themeId + "-catalog-v2", "json") : ThemeCatalogV2Validation.PhysicalPath(AssetDatabase.GetAssetPath(_catalogFile));
            if (string.IsNullOrEmpty(path)) { return; }
            if (!Writable(path) || !Path.GetFullPath(path).StartsWith(Path.GetFullPath(UnityEngine.Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) { _message = "Assets 내 원본 JSON 대상이 필요합니다."; return; }
            // An existing file must have been explicitly read before overwriting it.
            var saved = Store(path).Commit(Path.GetFileName(path), _workspace.CatalogText, _catalogFile == null ? null : _catalogVersion);
            if (!saved.IsValid) { _message = saved.Error.Code; return; }
            _catalogVersion = saved.Value.Version; _savedCatalogText = saved.Value.Text; AssetDatabase.Refresh();
            _catalogFile = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets" + path.Substring(UnityEngine.Application.dataPath.Length).Replace('\\', '/'));
            _message = "카탈로그 저장 완료. 자원 카탈로그 Inspector에서 참조를 다시 검증하세요.";
        }
        private void ExportPackage()
        {
            if (!_workspace.Validate()) { Result(false); return; }
            if (_workspace.IsDirty || string.IsNullOrEmpty(_path)) { _message = "v2 테마를 먼저 저장하고 다시 여세요."; return; }
            if (!Path.GetFullPath(_path).StartsWith(Path.GetFullPath(UnityEngine.Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) { _message = "Assets 안에 저장한 v2 테마가 필요합니다."; return; }
            string assetPath = "Assets" + Path.GetFullPath(_path).Substring(UnityEngine.Application.dataPath.Length).Replace('\\', '/');
            var read = Store(_path).Read(Path.GetFileName(_path));
            if (!read.IsValid || read.Value.Version != _workspace.FileVersion) { _message = "원본이 변경되었습니다. 다시 열어 검증하세요."; return; }
            var theme = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            string seed = EditorUtility.OpenFolderPanel("기준 v1/v2 패키지 폴더", UnityEngine.Application.dataPath, "");
            if (string.IsNullOrEmpty(seed)) { return; }
            string target = EditorUtility.SaveFilePanel("새 패키지 폴더 이름 (기존 폴더 금지)", Path.GetDirectoryName(seed), "theme-v2-package", "");
            if (string.IsNullOrEmpty(target)) { return; }
            var result = PresentationPackageV2Exporter.Export(seed, target, theme, _unityCatalog, _hostShader == null ? new Shader[0] : new[] { _hostShader });
            _message = result.IsValid ? "새 패키지 검증/내보내기 완료: " + result.Value : result.Error.Code + " " + result.Error.Field;
            if (result.IsValid) { AssetDatabase.Refresh(); }
        }
        private void ValidatePackage()
        {
            string path = EditorUtility.OpenFolderPanel("검증할 패키지", UnityEngine.Application.dataPath, "");
            if (string.IsNullOrEmpty(path)) { return; }
            var result = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(path));
            _message = result.IsValid ? "전체 패키지 검증 완료 / schema " + result.Value.Manifest.Schema : result.Error.Code + " " + result.Error.Field;
        }
        private void NewDocument()
        {
            var roles = new[] { new ThemeRoleValue("title", ThemeRoleKind.Text, "New theme"), new ThemeRoleValue("action-label", ThemeRoleKind.Text, "탭하여 획득"),
                new ThemeRoleValue("background", ThemeRoleKind.Color, "#20242BFF"), new ThemeRoleValue("foreground", ThemeRoleKind.Color, "#FFFFFFFF"), new ThemeRoleValue("accent", ThemeRoleKind.Color, "#334155FF") };
            var encoded = new PresentationDataCodec().EncodeTheme(new ThemeDefinitionSnapshot(2, _themeId, 1, roles));
            if (!encoded.IsValid) { _message = encoded.Error.Code; return; }
            _workspace = NewWorkspace(); _workspace.SetText(encoded.Value); _path = "";
            _catalogFile = null; _catalogVersion = null; _savedCatalogText = ""; _unityCatalog = null;
            _message = "새 v2 초안입니다. 검증 후 새 파일에 저장하세요.";
        }
        private void OpenFile()
        {
            string path = EditorUtility.OpenFilePanel("테마 JSON 열기", UnityEngine.Application.dataPath, "json");
            if (string.IsNullOrEmpty(path)) { return; }
            var candidate = NewWorkspace(); candidate.SetCatalogText(_workspace.CatalogText);
            if (!candidate.Open(Store(path), Path.GetFileName(path))) { _message = candidate.Error.Code + " " + candidate.Error.Field; return; }
            _workspace = candidate; _path = path; _message = "원본을 읽었습니다. 검증/저장/내보내기는 명시적으로 수행합니다.";
        }
        private void Save(bool saveAs)
        {
            if (!_workspace.Validate()) { Result(false); return; }
            string target = saveAs || string.IsNullOrEmpty(_path) ? EditorUtility.SaveFilePanel("테마 저장", UnityEngine.Application.dataPath, _themeId, "json") : _path;
            if (string.IsNullOrEmpty(target)) { return; }
            if (!Writable(target)) { _message = "프로젝트 내 원본 JSON에 저장하세요. Generated 사본은 덮어쓰지 않습니다."; return; }
            string expected = string.Equals(target, _path, StringComparison.OrdinalIgnoreCase) ? _workspace.FileVersion : null;
            if (_workspace.Save(Store(target), Path.GetFileName(target), expected)) { _path = target; _message = "저장 완료. 원본 schema와 읽은 파일 stamp를 유지했습니다."; AssetDatabase.Refresh(); }
            else { Result(false); }
        }
        private void Export()
        {
            string target = EditorUtility.SaveFilePanel("새 대상에 v2 내보내기 (기존 파일 덮어쓰기 금지)", UnityEngine.Application.dataPath, _themeId + "-v2", "json");
            if (string.IsNullOrEmpty(target)) { return; }
            if (!Writable(target)) { _message = "프로젝트 내 새 JSON 대상이 필요합니다."; return; }
            if (_workspace.ExportV2(Store(target), Path.GetFileName(target), true, running: EditorApplication.isPlayingOrWillChangePlaymode))
            { _message = "별도 v2 파일 내보내기 완료. 원본/현재 초안은 유지했습니다."; AssetDatabase.Refresh(); }
            else { Result(false); }
        }
        private static ConfigurationFileStore Store(string path) { return new ConfigurationFileStore(Path.GetDirectoryName(path)); }
        private static bool Writable(string path)
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(UnityEngine.Application.dataPath)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(path);
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && !full.StartsWith(Path.Combine(root, "Assets/MorakMorak/Generated") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        private void Result(bool success) { _message = success ? "문서/카탈로그 검증 완료 (실제 자원 봉인은 Catalog Inspector에서 수행)." : _workspace.Error == null ? "작업을 수행하지 않았습니다." : _workspace.Error.Code + " " + _workspace.Error.Field; }
    }
}
