using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Presentation
{
    // Dedicated host region. Hidden candidates are staged with no display or enabled input.
    // Publish changes display styles/token only; hierarchy changes and input refresh happen outside it.
    public sealed class UnityPresentationViewFactory : IPresentationViewFactory, IDisposable
    {
        private const string TemplatePath = "Assets/MorakMorak/UI/PresentationPreviewView.uxml";
        private readonly VisualElement _host;
        private readonly Func<DerivedPresentationSnapshot, FeatureAvailabilitySnapshot, bool> _canRequest;
        private readonly Func<DerivedPresentationSnapshot, FeatureAvailabilitySnapshot, FeatureValidationResult<FeatureExecutionReceipt>> _request;
        private readonly IUnityPresentationFeedbackFactory _feedback;
        private readonly System.Collections.Generic.List<View> _views = new System.Collections.Generic.List<View>();
        private View _active;
        private bool _disposed;
        private bool _requesting;
        public FeatureDiagnostic LastError
        {
            get;
            private set;
        }

        public UnityPresentationViewFactory(VisualElement host, Func<DerivedPresentationSnapshot, FeatureAvailabilitySnapshot, bool> canRequest, Func<DerivedPresentationSnapshot, FeatureAvailabilitySnapshot, FeatureValidationResult<FeatureExecutionReceipt>> request, IUnityPresentationFeedbackFactory feedback = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _canRequest = canRequest ?? throw new ArgumentNullException(nameof(canRequest));
            _request = request ?? throw new ArgumentNullException(nameof(request));
            _feedback = feedback;
        }

        public FeatureValidationResult<IPreparedPresentationView> Prepare(DerivedPresentationSnapshot plan, IPreparedThemeAssets assets, FeatureAvailabilitySnapshot availability)
        {
            if (_disposed)
            {
                return Fail("PresentationViewHostClosed", "host");
            }

            if (assets == null || !assets.IsValid || availability == null)
            {
                return Fail("InvalidPresentationViewInput", "view");
            }

            FeatureValidationResult<PresentationDisplayPlan> mapped = PresentationDisplayPlan.Create(plan);
            if (!mapped.IsValid)
            {
                return FeatureValidationResult<IPreparedPresentationView>.Failure(mapped.Error);
            }

            if (!ReferenceEquals(availability.Stamp.Configuration, plan.Configuration.Revision))
            {
                return Fail("PresentationEvaluationMismatch", "availability");
            }

            PresentationDisplayPlan display = mapped.Value;
            if (plan.Theme == null ? assets.ThemeId != null || assets.ThemeRevision != 0 : assets.ThemeId != plan.Theme.ThemeId || assets.ThemeRevision != plan.Theme.Revision)
            {
                return Fail("ThemeAssetIdentityMismatch", "assets");
            }

            Sprite icon = null;
            AudioClip sound = null;
            if (display.IconKey != null || display.SoundKey != null)
            {
                PreparedUnityThemeAssets unityAssets = assets as PreparedUnityThemeAssets;
                if (unityAssets == null)
                {
                    return Fail("MissingUnityPresentationAssets", "assets");
                }

                if (display.IconKey != null)
                {
                    icon = unityAssets.GetSprite("action-icon");
                    if (icon == null)
                    {
                        return Fail("MissingUnityPresentationIcon", "action-icon");
                    }
                }

                if (display.SoundKey != null)
                {
                    sound = unityAssets.GetAudio("action-sound");
                    if (sound == null)
                    {
                        return Fail("MissingUnityPresentationSound", "action-sound");
                    }
                }
            }

            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(TemplatePath);
            var root = template == null ? null : template.Instantiate().Q<VisualElement>("morak-preview");
            if (root == null || root.Q<Label>("morak-title") == null || root.Q<Label>("morak-availability") == null
                || root.Q<Image>("morak-icon") == null || root.Q<Button>("morak-action") == null)
            {
                return Fail("InvalidPresentationPreviewTemplate", "view.template");
            }

            IUnityPresentationFeedback feedback = null;
            View view = null;
            try
            {
                if (sound != null)
                {
                    if (_feedback == null)
                    {
                        return Fail("MissingPresentationFeedback", "action-sound");
                    }

                    FeatureValidationResult<IUnityPresentationFeedback> prepared = _feedback.Prepare(sound);
                    if (prepared == null)
                    {
                        return Fail("MissingPresentationFeedbackResult", "feedback");
                    }

                    if (!prepared.IsValid)
                    {
                        return FeatureValidationResult<IPreparedPresentationView>.Failure(prepared.Error);
                    }

                    feedback = prepared.Value;
                    foreach (View existing in _views)
                    {
                        if (ReferenceEquals(existing.Feedback, feedback))
                        {
                            feedback = null; // Borrowed lease: this failed attempt must not release it.
                            return Fail("PresentationFeedbackReuseNotAllowed", "feedback");
                        }
                    }

                    if (!feedback.IsValid)
                    {
                        return Fail("InvalidPresentationFeedback", "feedback");
                    }
                }

                view = new View(this, root, display, assets, availability, icon, sound, feedback);
                feedback = null; // Lease now belongs to the view, even if staging fails.
                _views.Add(view);
                _host.Add(view.Root);
                if (!view.IsValid)
                {
                    return Fail("InvalidPreparedPresentation", "view");
                }

                View ready = view;
                view = null;
                return FeatureValidationResult<IPreparedPresentationView>.Success(ready);
            }
            finally
            {
                if (view != null)
                {
                    view.Dispose();
                }

                if (feedback != null)
                {
                    feedback.Dispose();
                }
            }
        }

        public void RefreshInput()
        {
            if (!_disposed && _active != null)
            {
                _active.RefreshInput();
            }
        }

        public FeatureValidationResult<FeatureExecutionReceipt> RequestAction()
        {
            return RequestAction(_active);
        }

        private FeatureValidationResult<FeatureExecutionReceipt> RequestAction(View expected)
        {
            if (_requesting)
            {
                return FeatureValidationResult<FeatureExecutionReceipt>.Failure(new FeatureDiagnostic("PresentationInputInProgress", "input"));
            }

            _requesting = true;
            try
            {
                if (_disposed || expected == null || !ReferenceEquals(expected, _active) || !expected.IsValid || !_canRequest(expected.Display.Source, expected.Availability))
                {
                    LastError = new FeatureDiagnostic("PresentationInputUnavailable", "input");
                    return FeatureValidationResult<FeatureExecutionReceipt>.Failure(LastError);
                }

                // Permission and exact current evaluation are checked again at the application boundary.
                FeatureValidationResult<FeatureExecutionReceipt> result = _request(expected.Display.Source, expected.Availability);
                LastError = result.Error;
                if (result.IsValid && expected.Feedback != null)
                {
                    try
                    {
                        expected.Feedback.Play();
                    }
                    catch (Exception error)
                    {
                        // Execution already committed. Never retry the request to recover a sound effect.
                        LastError = new FeatureDiagnostic("PresentationFeedbackFailed", "feedback", details: error.ToString());
                    }
                }

                RefreshInput();
                return result;
            }
            finally
            {
                _requesting = false;
            }
        }

        public void Dispose()
        {
            if (_requesting)
            {
                throw new InvalidOperationException("PresentationInputInProgress");
            }

            if (_disposed)
            {
                return;
            }

            _disposed = true;
            // Each view unregisters its own input and retires only its own feedback/visual tree.
            Exception failure = null;
            foreach (View view in _views.ToArray())
            {
                try
                {
                    view.Dispose();
                }
                catch (Exception error)
                {
                    failure = error;
                }
            }

            if (failure != null)
            {
                throw new InvalidOperationException("Presentation host cleanup failed.", failure);
            }
        }

        private static Color Color(ThemeRgba color)
        {
            return new Color32(color.Red, color.Green, color.Blue, color.Alpha);
        }

        private static FeatureValidationResult<IPreparedPresentationView> Fail(string code, string field)
        {
            return FeatureValidationResult<IPreparedPresentationView>.Failure(new FeatureDiagnostic(code, field));
        }

        private sealed class View : IPreparedPresentationView
        {
            private readonly UnityPresentationViewFactory _owner;
            private readonly IPreparedThemeAssets _assets;
            private Sprite _icon;
            private AudioClip _sound;
            private readonly bool _hasIcon, _hasSound;
            private bool _disposed, _published;
            internal readonly VisualElement Root;
            internal readonly Button Action;
            internal readonly PresentationDisplayPlan Display;
            internal readonly FeatureAvailabilitySnapshot Availability;
            internal IUnityPresentationFeedback Feedback;
            public bool IsValid
            {
                get
                {
                    return !_disposed && !_owner._disposed && Root.parent == _owner._host && _assets.IsValid && (!_hasIcon || _icon != null) && (!_hasSound || _sound != null) && (Feedback == null || Feedback.IsValid);
                }
            }

            internal View(UnityPresentationViewFactory owner, VisualElement root, PresentationDisplayPlan display, IPreparedThemeAssets assets, FeatureAvailabilitySnapshot availability, Sprite icon, AudioClip sound, IUnityPresentationFeedback feedback)
            {
                _owner = owner;
                Display = display;
                _assets = assets;
                Availability = availability;
                _icon = icon;
                _sound = sound;
                _hasIcon = icon != null;
                _hasSound = sound != null;
                Feedback = feedback;
                Root = root;
                Root.style.display = DisplayStyle.None;
                Root.style.backgroundColor = Color(display.Background);
                Root.style.color = Color(display.Foreground);
                Label title = Root.Q<Label>("morak-title");
                title.text = display.Title;
                title.style.color = Color(display.Foreground);
                Label state = Root.Q<Label>("morak-availability");
                FeatureAvailabilityState actionState;
                if (availability.Features.TryGetValue(PresentationPreviewController.ActionFeatureId, out actionState))
                {
                    state.text = "요청: " + (actionState.Requested ? "On" : "Off") + " | 구현: " + (actionState.IsImplementationSupported ? "지원" : "미구현") + " | 판정: " + (actionState.IsAvailable ? "가용" : "차단");
                    state.style.color = Color(display.Foreground);
                }
                else
                {
                    state.style.display = DisplayStyle.None;
                }

                Image image = Root.Q<Image>("morak-icon");
                image.sprite = icon;
                image.style.display = icon == null ? DisplayStyle.None : DisplayStyle.Flex;

                Action = Root.Q<Button>("morak-action");
                Action.text = display.ActionLabel;
                Action.style.color = Color(display.Foreground);
                Action.style.backgroundColor = Color(display.Accent);
                Action.SetEnabled(false);
                Action.clicked += OnActionClicked;
            }

            public FeatureValidationResult<IPreparedPresentationView> Publish()
            {
                if (!IsValid || _published)
                {
                    return Fail("InvalidPresentationPublication", "view");
                }

                View previous = _owner._active;
                try
                {
                    // Style changes queue rendering; no hierarchy/input/user callback occurs here.
                    if (previous != null)
                    {
                        previous.Root.style.display = DisplayStyle.None;
                    }

                    Root.style.display = DisplayStyle.Flex;
                    _owner._active = this;
                    _published = true;
                    return FeatureValidationResult<IPreparedPresentationView>.Success(this);
                }
                catch
                {
                    Root.style.display = DisplayStyle.None;
                    if (previous != null)
                    {
                        previous.Root.style.display = DisplayStyle.Flex;
                    }

                    throw;
                }
            }

            internal void RefreshInput()
            {
                Action.SetEnabled(IsValid && ReferenceEquals(_owner._active, this) && _owner._canRequest(Display.Source, Availability));
            }

            private void OnActionClicked()
            {
                _owner.RequestAction(this);
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                Action.clicked -= OnActionClicked;
                Action.SetEnabled(false);
                // Clear references to borrowed assets before their lease is released by Application.
                Image image = Root.Q<Image>("morak-icon");
                if (image != null)
                {
                    image.sprite = null;
                }

                _icon = null;
                _sound = null;
                if (ReferenceEquals(_owner._active, this))
                {
                    _owner._active = null;
                }

                _owner._views.Remove(this);
                try
                {
                    Root.RemoveFromHierarchy();
                }
                finally
                {
                    if (Feedback != null)
                    {
                        IUnityPresentationFeedback old = Feedback;
                        Feedback = null;
                        old.Dispose();
                    }
                }
            }
        }
    }
}
