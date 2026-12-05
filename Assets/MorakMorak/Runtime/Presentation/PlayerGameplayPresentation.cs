using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MorakMorak.Application;
using MorakMorak.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Presentation
{
    // One exclusive authored view generation. Caller must retire its previous owner before Prepare.
    public sealed class PlayerGameplayPresentation : IDisposable
    {
        // Weak identity reservations only, not game state. Keep reservations until cleanup has fully returned.
        private static readonly ConditionalWeakTable<VisualElement, PlayerGameplayPresentation> _roots = new ConditionalWeakTable<VisualElement, PlayerGameplayPresentation>();
        private static readonly ConditionalWeakTable<GameObject, PlayerGameplayPresentation> _nativeOwners = new ConditionalWeakTable<GameObject, PlayerGameplayPresentation>();
        private readonly VisualElement _root;
        private readonly List<GameObject> _instances = new List<GameObject>();
        private readonly SessionLifecycleBinding _binding;
        private readonly Func<bool> _canContinue;
        private PreparedPlayerPresentation _context;
        private IThemeDecorationHost _decorations;
        private IDisposable _decorationOwner;
        private IPreparedThemeDecoration _decoration;
        private UnityThemeEffectOutput _output;
        private ThemeEffectCoordinator _coordinator;
        private PlayerPresentationLifetime _lifetime;
        private long _publishedGeneration = -1;
        private bool _published;
        public PlayerGameplayView View { get; private set; }
        public PlayerGameplayController Controller { get; private set; }
        // Borrowed media for host/view compatibility; resources remain owned by this composition.
        public PlayerThemeMedia Media { get { return _context == null ? null : _context.Media; } }
        public long Generation { get { return _context == null ? -1 : _context.Generation; } }
        public bool IsClosed { get; private set; }
        public bool IsPublished { get { return !IsClosed && _published; } }
        public FeatureDiagnostic LastError { get; private set; }
        public FeatureDiagnostic CleanupError { get; private set; }

        private PlayerGameplayPresentation(SessionLifecycleBinding binding, VisualElement root, Func<bool> canContinue)
        { _binding = binding; _root = root; _canContinue = canContinue; }

        public static FeatureValidationResult<PlayerGameplayPresentation> Prepare(PlayerPresentationPreparer preparer, PlayerThemeSource source,
            PlayerPresentationBindings bindings, VisualElement root, SessionLifecycleBinding binding, IGameplayQuerySource query,
            PrototypePolicySnapshot policy, long generation, IMonotonicClockSource clock, Shader[] shaders,
            IUnityPresentationFeedbackFactory audio = null, Func<bool> canContinue = null)
        {
            if (preparer == null || source == null || bindings == null || root == null || binding == null || !binding.IsActive
                || query == null || policy == null || clock == null || shaders == null)
            { return Fail("InvalidPlayerPresentationInput"); }
            PlayerGameplayPresentation reserved;
            if (_roots.TryGetValue(root, out reserved)) { return Fail("PlayerPresentationRootInUse"); }
            var owner = new PlayerGameplayPresentation(binding, root, canContinue);
            try
            {
                _roots.Add(root, owner);
                if (!owner.CanContinue()) { return Fail("PlayerPresentationPreparationCancelled"); }
                var ids = new List<string>(policy.Automations.Keys); ids.Sort(StringComparer.Ordinal);
                var prepared = preparer.Prepare(source, bindings, root, binding.Current.Gameplay.State.Stamp, generation, ids.ToArray(), shaders, audio);
                if (!prepared.IsValid) { return FeatureValidationResult<PlayerGameplayPresentation>.Failure(prepared.Error); }
                owner._context = prepared.Value;
                if (!owner.CanContinue()) { return Fail("PlayerPresentationPreparationCancelled"); }
                var context = owner._context; var slots = context.Bindings;
                var targets = slots.CopyTargets(); var objects = slots.CopyObjects();
                foreach (var item in objects) { owner._instances.Add(item.Instance); }
                foreach (var item in slots.CopyEffects()) { owner._instances.Add(item.Instance); }
                foreach (var instance in owner._instances)
                { if (_nativeOwners.TryGetValue(instance, out reserved)) { owner._instances.Clear(); return Fail("PlayerPresentationSlotInUse"); } }
                foreach (var instance in owner._instances) { _nativeOwners.Add(instance, owner); }
                if (objects.Length > 0)
                {
                    var combined = new UnityThemeDecorationHost(root, targets, slots.CopyUi(), slots.DecorationAnchor, objects, shaders);
                    owner._decorations = combined; owner._decorationOwner = combined;
                }
                else if (targets.Length > 0)
                {
                    var ui = new UnityThemeUiDecorationHost(root, targets, slots.CopyUi());
                    owner._decorations = ui; owner._decorationOwner = ui;
                }
                // Off/v1/undeclared decoration roles need neither a native anchor nor an empty decoration host.
                if (owner._decorations != null)
                {
                    var decoration = owner._decorations.Prepare(context.Theme, context.BorrowedAssets, generation);
                    if (!decoration.IsValid) { return FeatureValidationResult<PlayerGameplayPresentation>.Failure(decoration.Error); }
                    owner._decoration = decoration.Value;
                }
                owner._output = new UnityThemeEffectOutput(context.Theme, context.BorrowedAssets, context.Execution, generation,
                    slots.CopyEffects(), shaders, slots.CopyPanels());
                owner._coordinator = new ThemeEffectCoordinator(context.Execution, generation, context.CopyEffectSettings(), clock, owner._output);
                var publication = owner;
                owner._lifetime = new PlayerPresentationLifetime(context, owner._coordinator, () => publication._publishedGeneration);
                owner.View = new PlayerGameplayView(root, policy, context.Media);
                owner.View.Root.SetEnabled(false); owner.View.Root.AddToClassList("player-inactive");
                owner.Controller = new PlayerGameplayController(binding, query, policy, owner.View, context.Media, owner._lifetime);
                owner.Controller.SetPublicationReady(false);
                if (!owner.CanContinue() || !owner.IsValidFor(binding.Current.Gameplay.State.Stamp)) { return Fail("PlayerPresentationPreparationCancelled"); }
                var result = FeatureValidationResult<PlayerGameplayPresentation>.Success(owner); owner = null; return result;
            }
            catch (Exception error)
            { return FeatureValidationResult<PlayerGameplayPresentation>.Failure(new FeatureDiagnostic("PlayerPresentationCompositionFailed", "player.presentation", details: error.Message)); }
            finally { if (owner != null) { owner.Dispose(); } }
        }
        public bool IsValidFor(GameplayStamp current)
        {
            return !IsClosed && _context != null && _context.IsUsableFor(current, Generation) && _lifetime != null && !_lifetime.IsClosed
                && _output != null && !_output.IsClosed && (_decoration == null || _decoration.IsValid);
        }
        public bool TryPublish(bool modalBlocked = false, bool focused = true, bool paused = false)
        {
            if (IsClosed || _published) { return false; }
            try
            {
                if (!CanContinue() || !IsValidFor(_binding.Current.Gameplay.State.Stamp)) { throw new InvalidOperationException("StalePlayerPresentationCandidate"); }
                Controller.SetApplicationFocused(focused); Controller.SetApplicationPaused(paused);
                View.SetModalBlocked(modalBlocked);
                if (_decoration != null && !_decorations.TryPublish(_decoration, 0)) { throw new InvalidOperationException("PlayerDecorationPublicationFailed"); }
                _publishedGeneration = Generation;
                if (!_lifetime.Activate() || !Media.ActivatePrepared()) { throw new InvalidOperationException("PlayerPresentationActivationFailed"); }
                View.Activate(Controller);
                if (!CanContinue() || !IsValidFor(_binding.Current.Gameplay.State.Stamp)) { throw new InvalidOperationException("PlayerPresentationPublicationCancelled"); }
                _published = true; Controller.SetPublicationReady(true);
                if (!CanContinue() || !IsValidFor(_binding.Current.Gameplay.State.Stamp)) { throw new InvalidOperationException("PlayerPresentationPublicationCancelled"); }
                return true;
            }
            catch (Exception error)
            {
                LastError = new FeatureDiagnostic("PlayerPresentationPublicationFailed", "player.presentation", details: error.Message);
                Dispose(); return false;
            }
        }
        private bool CanContinue() { return !IsClosed && _binding.IsActive && (_canContinue == null || _canContinue()); }
        public void Dispose()
        {
            if (IsClosed) { return; } IsClosed = true; _published = false; _publishedGeneration = -1;
            // Stop native leases while assets are still live. A cleanup error must not skip the remaining owners.
            Release(Controller); Release(View); Release(_lifetime); Release(_coordinator);
            Release(_output); Release(_decoration); Release(_decorationOwner);
            if (_coordinator != null && _coordinator.CleanupError != null) { CleanupError = _coordinator.CleanupError; }
            if (_output != null && _output.CleanupError != null) { CleanupError = _output.CleanupError; }
            var combined = _decorationOwner as UnityThemeDecorationHost;
            if (combined != null && combined.CleanupError != null) { CleanupError = combined.CleanupError; }
            Release(_context); // Media, then resolver lease; never destroy shared Unity originals.
            if (_context != null && _context.CleanupError != null) { CleanupError = _context.CleanupError; }
            foreach (var instance in _instances) { _nativeOwners.Remove(instance); } _instances.Clear();
            PlayerGameplayPresentation owner;
            if (_roots.TryGetValue(_root, out owner) && ReferenceEquals(owner, this)) { _roots.Remove(_root); }
        }
        private void Release(IDisposable resource)
        {
            if (resource == null) { return; }
            try { resource.Dispose(); }
            catch (Exception error) { CleanupError = new FeatureDiagnostic("PlayerPresentationCleanupFailed", "player.presentation", details: error.GetType().Name); }
        }
        private static FeatureValidationResult<PlayerGameplayPresentation> Fail(string code)
        { return FeatureValidationResult<PlayerGameplayPresentation>.Failure(new FeatureDiagnostic(code, "player.presentation")); }
    }
}
