using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerPresentationResourceIntegrationTests
    {
        private sealed class Resolver : IThemeAssetResolver
        {
            private readonly IThemeAssetResolver _inner;
            internal readonly List<IPreparedThemeAssets> Leases = new List<IPreparedThemeAssets>();
            internal Resolver(IThemeAssetResolver inner) { _inner = inner; }
            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            {
                var result = _inner.Prepare(theme);
                if (result.IsValid) { Leases.Add(result.Value); }
                return result;
            }
            internal void AssertClosed()
            { foreach (var lease in Leases) { Assert.That(lease.IsValid, Is.False, "No retired resolver lease may survive."); } }
        }
        private sealed class Audio : IUnityPresentationFeedbackFactory
        {
            internal int Plays, Releases;
            internal Action OnRelease;
            internal AudioClip LastClip;
            public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
            { Assert.That(clip != null, Is.True); LastClip = clip; return FeatureValidationResult<IUnityPresentationFeedback>.Success(new Lease(this)); }
            private sealed class Lease : IUnityPresentationFeedback
            {
                private readonly Audio _owner; private bool _closed;
                internal Lease(Audio owner) { _owner = owner; }
                public bool IsValid { get { return !_closed; } }
                public void Play() { Assert.That(_closed, Is.False); _owner.Plays++; }
                public void Dispose()
                {
                    if (_closed) { return; } _closed = true; _owner.Releases++;
                    if (_owner.OnRelease != null) { _owner.OnRelease(); }
                }
            }
        }
        private sealed class Pose
        {
            private readonly Transform _target, _parent;
            private readonly Vector3 _position, _scale;
            private readonly Quaternion _rotation;
            private readonly bool _active;
            internal Pose(Transform target)
            {
                _target = target; _parent = target.parent; _position = target.localPosition;
                _scale = target.localScale; _rotation = target.localRotation; _active = target.gameObject.activeSelf;
            }
            internal void AssertUnchanged()
            {
                Assert.That(_target != null, Is.True); Assert.That(_target.parent, Is.SameAs(_parent));
                Assert.That(_target.localPosition, Is.EqualTo(_position)); Assert.That(_target.localRotation, Is.EqualTo(_rotation));
                Assert.That(_target.localScale, Is.EqualTo(_scale)); Assert.That(_target.gameObject.activeSelf, Is.EqualTo(_active));
            }
        }
        private sealed class Originals
        {
            private readonly List<Pose> _poses = new List<Pose>();
            private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
            private readonly ThemeAssetCatalog _catalog;
            private readonly ThemeAssetCatalog.Entry[] _entries;
            private readonly Camera _camera;
            private readonly Matrix4x4 _projection, _view;
            private readonly Rect _rect, _pixels;
            private readonly Sprite _icon;
            private readonly Texture2D _texture;
            private readonly Rect _spriteRect;
            private readonly Vector2 _pivot;
            private readonly AudioClip _clip;
            private readonly int _samples, _frequency, _channels;
            internal Sprite Icon { get { return _icon; } }
            internal AudioClip Clip { get { return _clip; } }
            internal Originals(PlayerGameplayPresentationTests.Fixture f, int theme)
            {
                foreach (var target in new[] { f.ObjectSource.transform, f.EffectSource.transform, f.Anchor, f.Camera.transform }) { _poses.Add(new Pose(target)); }
                foreach (var obj in f.Objects) { _poses.Add(new Pose(obj.transform)); }
                foreach (var pool in f.Effects) { foreach (var obj in pool) { _poses.Add(new Pose(obj.transform)); } }
                _camera = f.Camera; _projection = _camera.projectionMatrix; _view = _camera.worldToCameraMatrix;
                _rect = _camera.rect; _pixels = _camera.pixelRect;
                string variant = theme == 0 ? "Warm" : "Cool";
                _assets.Add(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/Tests/EditMode/ThemeUiSlots/" + variant + ".uxml"));
                var catalog = AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>("Assets/MorakMorak/Art/ThemeMedia/" + variant.ToLowerInvariant() + "-catalog.asset");
                _assets.Add(catalog); _catalog = catalog; _entries = catalog.CopyEntries();
                foreach (var entry in _entries)
                {
                    _assets.Add(entry.Asset);
                    if (entry.Kind == ThemeRoleKind.Sprite) { _icon = (Sprite)entry.Asset; }
                    if (entry.Kind == ThemeRoleKind.Audio) { _clip = (AudioClip)entry.Asset; }
                }
                Assert.That(_icon != null && _clip != null, Is.True);
                _texture = _icon.texture; _spriteRect = _icon.rect; _pivot = _icon.pivot;
                _samples = _clip.samples; _frequency = _clip.frequency; _channels = _clip.channels;
            }
            internal void AssertAssetsAlive()
            {
                foreach (var asset in _assets) { Assert.That(asset != null, Is.True); }
                var entries = _catalog.CopyEntries(); Assert.That(entries.Length, Is.EqualTo(_entries.Length));
                for (int i = 0; i < entries.Length; i++)
                {
                    Assert.That(entries[i].Key, Is.EqualTo(_entries[i].Key)); Assert.That(entries[i].Kind, Is.EqualTo(_entries[i].Kind));
                    Assert.That(entries[i].Asset, Is.SameAs(_entries[i].Asset));
                }
                Assert.That(_icon.texture, Is.SameAs(_texture)); Assert.That(_icon.rect, Is.EqualTo(_spriteRect)); Assert.That(_icon.pivot, Is.EqualTo(_pivot));
                Assert.That(_clip.samples, Is.EqualTo(_samples)); Assert.That(_clip.frequency, Is.EqualTo(_frequency)); Assert.That(_clip.channels, Is.EqualTo(_channels));
            }
            internal void AssertRestored()
            {
                AssertAssetsAlive(); foreach (var pose in _poses) { pose.AssertUnchanged(); }
                Assert.That(_camera.projectionMatrix, Is.EqualTo(_projection)); Assert.That(_camera.worldToCameraMatrix, Is.EqualTo(_view));
                Assert.That(_camera.rect, Is.EqualTo(_rect)); Assert.That(_camera.pixelRect, Is.EqualTo(_pixels));
            }
        }
        private static PlayerThemeSource Track(PlayerThemeSource source, out Resolver resolver)
        { resolver = new Resolver(source.Resolver); return new PlayerThemeSource(source.Theme, resolver, source.ExpectedCatalog); }
        private static GameSessionResult Tap(PlayerGameplayPresentation owner)
        {
            owner.Controller.Down(1, 10, 10, "tap");
            return owner.Controller.Up(1, 10, 10, "tap", PlayerEffectPosition.Capture(new Vector2(100, 100), new Rect(0, 0, 400, 400), new Vector2(10, 10), new Rect(0, 0, 40, 40)));
        }
        private static void Publish(PlayerGameplayPresentationTests.Fixture f, PlayerGameplayPresentation owner)
        { Assert.That(owner.TryPublish(), Is.True); f.Layout(); Assert.That(owner.View.InputBlocked, Is.False); }
        [TestCase("anchor-local", false)]
        [TestCase("anchor-local", true)]
        [TestCase("panel-local", false)]
        [TestCase("panel-local", true)]
        public void AudioCleanupCallback_NativeEffectsEndBeforeAssetsAndThrowCannotStrandReservations(string space, bool throwing)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            {
                var originals = new Originals(f, 0); Resolver resolver;
                var source = Track(f.Source(space: space, media: true), out resolver); var bindings = f.Bindings(space: space);
                var audio = new Audio(); var owner = GameplayModelTestData.Valid(f.Prepare(source, bindings, audio: audio));
                Publish(f, owner); GameSessionTestData.Success(Tap(owner));
                Assert.That(f.Effects[0][0].activeSelf, Is.True); Assert.That(audio.Plays, Is.EqualTo(1));
                Assert.That(owner.Media.Icon, Is.SameAs(originals.Icon)); Assert.That(audio.LastClip, Is.SameAs(originals.Clip));
                int observed = 0; AssertionException callbackFailure = null;
                audio.OnRelease = () =>
                {
                    try
                    {
                    observed++; Assert.That(owner.IsClosed, Is.True); Assert.That(Tap(owner), Is.Null);
                    Assert.That(f.Effects[0][0].activeSelf, Is.False, "Native effects must stop while their resolver assets are still valid.");
                    Assert.That(resolver.Leases[0].IsValid, Is.True); Assert.That(owner.Media.IsValid, Is.True);
                    originals.AssertAssetsAlive(); owner.Dispose();
                    ThemeTestData.Error(f.Prepare(source, bindings, 2, audio), "PlayerPresentationRootInUse");
                    }
                    catch (AssertionException error) { callbackFailure = error; throw; }
                    if (throwing) { throw new InvalidOperationException("injected audio cleanup"); }
                };
                owner.Dispose(); owner.Dispose();
                Assert.That(callbackFailure, Is.Null, "Cleanup diagnostics must not hide a failed callback assertion.");
                Assert.That(observed, Is.EqualTo(1)); Assert.That(audio.Releases, Is.EqualTo(1));
                Assert.That(owner.Controller.LastDiagnostic == null ? null : owner.Controller.LastDiagnostic.Code,
                    Is.EqualTo(throwing ? "PlayerAudioCancellationFailed" : null));
                Assert.That(owner.Media.IsValid, Is.False); resolver.AssertClosed(); originals.AssertRestored();
                Assert.That(f.Root.Q<Image>("player-action-icon").sprite, Is.Null);
                var nextAudio = new Audio(); var next = GameplayModelTestData.Valid(f.Prepare(source, bindings, 2, nextAudio));
                Publish(f, next); GameSessionTestData.Success(Tap(next)); owner.Dispose();
                Assert.That(f.Objects[0].activeSelf && f.Effects[0][0].activeSelf, Is.True);
                next.Dispose(); Assert.That(nextAudio.Releases, Is.EqualTo(1)); resolver.AssertClosed(); originals.AssertRestored();
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("2"));
            }
        }
        [TestCase("anchor-local")]
        [TestCase("panel-local")]
        public void BoundedFailureCancelAndReplacement_PreserveOriginalsAndReacquireTheSameSlots(string space)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var other = new PlayerGameplayPresentationTests.Fixture())
            {
                f.ObjectSource.transform.localPosition = new Vector3(2, 3, 4);
                f.EffectSource.transform.localScale = new Vector3(2, 3, 4);
                foreach (var pool in f.Effects) { foreach (var obj in pool) { obj.transform.localPosition = new Vector3(0.2f, 0.3f, 0); } }
                var warm = new Originals(f, 0); var cool = new Originals(f, 1);
                var retired = new List<PlayerGameplayPresentation>(); long generation = 0;
                // Three deterministic passes cover Warm -> Cool -> Warm and reuse the exact Warm instances.
                for (int pass = 0; pass < 3; pass++)
                {
                    int theme = pass % 2; Resolver resolver;
                    var source = Track(f.Source(theme, space: space, media: true), out resolver);
                    var bindings = f.Bindings(theme, space: space); var audio = new Audio();
                    var failed = f.Prepare(source, new PlayerPresentationBindings(), ++generation, audio);
                    Assert.That(failed.IsValid, Is.False); Assert.That(resolver.Leases.Count, Is.EqualTo(1));
                    resolver.AssertClosed(); warm.AssertRestored(); cool.AssertRestored();
                    bool current = true;
                    var cancelled = GameplayModelTestData.Valid(f.Prepare(source, bindings, ++generation, audio, () => current));
                    current = false; Assert.That(cancelled.TryPublish(), Is.False); Assert.That(cancelled.IsClosed, Is.True);
                    resolver.AssertClosed(); warm.AssertRestored(); cool.AssertRestored();
                    var owner = GameplayModelTestData.Valid(f.Prepare(source, bindings, ++generation, audio));
                    // Both owners are still visually inactive: native identity, rather than active-state validation, must reject sharing.
                    ThemeTestData.Error(other.Prepare(source, bindings, generation, audio), "PlayerPresentationSlotInUse");
                    Publish(f, owner); GameSessionTestData.Success(Tap(owner));
                    foreach (var old in retired) { old.Dispose(); Assert.That(Tap(old), Is.Null); }
                    ThemeTestData.Error(f.Prepare(source, bindings, generation + 1, audio), "PlayerPresentationRootInUse");
                    Assert.That(owner.IsPublished && owner.Media.IsValid, Is.True);
                    Assert.That(f.Objects[theme].activeSelf && f.Effects[theme][0].activeSelf, Is.True);
                    Assert.That(f.Objects[1 - theme].activeSelf || f.Effects[1 - theme][0].activeSelf, Is.False);
                    warm.AssertAssetsAlive(); cool.AssertAssetsAlive();
                    var originals = theme == 0 ? warm : cool;
                    Assert.That(f.Root.Q<Image>("player-action-icon").sprite, Is.SameAs(originals.Icon));
                    Assert.That(owner.Media.Icon, Is.SameAs(originals.Icon)); Assert.That(audio.LastClip, Is.SameAs(originals.Clip));
                    owner.Dispose(); owner.Dispose(); retired.Add(owner);
                    Assert.That(audio.Plays, Is.EqualTo(1)); Assert.That(audio.Releases, Is.EqualTo(1));
                    Assert.That(owner.CleanupError, Is.Null); resolver.AssertClosed();
                    warm.AssertRestored(); cool.AssertRestored();
                    Assert.That(f.Root.Q<Image>("player-action-icon").sprite, Is.Null);
                    Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo((pass + 1).ToString()));
                }
            }
        }
    }
}
