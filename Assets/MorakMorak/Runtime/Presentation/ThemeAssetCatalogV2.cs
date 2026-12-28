using System;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    [CreateAssetMenu(menuName = "MorakMorak/Theme Asset Catalog V2")]
    public sealed class ThemeAssetCatalogV2 : ScriptableObject
    {
        [Serializable]
        public sealed class Binding
        {
            [SerializeField] private string _guid;
            [SerializeField] private string _fileId;
            [SerializeField] private UnityEngine.Object _asset;
            public string Guid { get { return _guid; } }
            public string FileId { get { return _fileId; } }
            public string Identity { get { return _guid + ":" + _fileId; } }
            public UnityEngine.Object Asset { get { return _asset; } }
            public Binding(string guid, string fileId, UnityEngine.Object asset) { _guid = guid; _fileId = fileId; _asset = asset; }
        }
        [SerializeField] private TextAsset _descriptor;
        [SerializeField] private Binding[] _bindings = new Binding[0];
        [SerializeField, HideInInspector] private string _validatedFingerprint;
        [SerializeField, HideInInspector] private UnityEngine.Object[] _validatedAssets = new UnityEngine.Object[0];
        [SerializeField, HideInInspector] private string[] _validatedIdentities = new string[0];
        public TextAsset Descriptor { get { return _descriptor; } }
        public Binding[] CopyBindings() { return _bindings == null ? null : (Binding[])_bindings.Clone(); }
        public bool IsValidatedFor(ThemeAssetCatalogSnapshot snapshot)
        {
            if (snapshot == null || _descriptor == null || _validatedFingerprint != snapshot.Fingerprint || _bindings == null
                || _validatedAssets == null || _validatedIdentities == null || _bindings.Length != _validatedAssets.Length || _bindings.Length != _validatedIdentities.Length) { return false; }
            if (_bindings.Length > ThemeV2Limits.Entries + ThemeV2Limits.TotalDependencies) { return false; }
            for (int index = 0; index < _bindings.Length; index++)
            {
                if (_bindings[index] == null || _bindings[index].Asset == null || _bindings[index].Asset != _validatedAssets[index] || _bindings[index].Identity != _validatedIdentities[index]) { return false; }
            }
            return true;
        }
#if UNITY_EDITOR
        [SerializeField] private bool _editorValidationInputsInitialized = false;
        [SerializeField] private TextAsset _editorValidationTheme = null;
        [SerializeField] private Shader _editorValidationHostShader = null;
        [SerializeField] private Shader _editorValidationEffectShader = null;

        public bool EditorValidationInputsInitialized => _editorValidationInputsInitialized;
        public TextAsset EditorValidationTheme => _editorValidationTheme;
        public Shader EditorValidationHostShader => _editorValidationHostShader;
        public Shader EditorValidationEffectShader => _editorValidationEffectShader;

        // Editor owns Undo/dirty/save. Never mutates a live catalogue or a shared original.
        public void Configure(TextAsset descriptor, Binding[] bindings)
        {
            if (UnityEngine.Application.isPlaying) { throw new InvalidOperationException("LiveThemeApplyNotSupported"); }
            _descriptor = descriptor; _bindings = bindings == null ? null : (Binding[])bindings.Clone(); ClearValidation();
        }
        public void ClearValidation() { _validatedFingerprint = null; _validatedAssets = new UnityEngine.Object[0]; _validatedIdentities = new string[0]; }
        public void RecordEditorValidation(string fingerprint)
        {
            if (UnityEngine.Application.isPlaying || _bindings == null || string.IsNullOrEmpty(fingerprint)) { throw new InvalidOperationException("InvalidThemeValidationProof"); }
            _validatedAssets = new UnityEngine.Object[_bindings.Length]; _validatedIdentities = new string[_bindings.Length];
            for (int index = 0; index < _bindings.Length; index++) { _validatedAssets[index] = _bindings[index].Asset; _validatedIdentities[index] = _bindings[index].Identity; }
            _validatedFingerprint = fingerprint;
        }
#endif
    }
}
