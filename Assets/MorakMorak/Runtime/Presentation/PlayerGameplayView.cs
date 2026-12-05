using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Presentation
{
    // Binds an authored UIDocument tree. This adapter never creates, clones or removes visual elements.
    public sealed class PlayerGameplayView : IPlayerGameplayView, IDisposable
    {
        private readonly VisualElement _eventHost, _top, _tap;
        private readonly ScrollView _bottom;
        private readonly Label _balance, _production, _amount, _diagnostic;
        private readonly VisualElement _overlay;
        private readonly Image _icon;
        private readonly PrototypePolicySnapshot _policy;
        private readonly PlayerThemeMedia _media;
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>(StringComparer.Ordinal);
        private readonly Dictionary<string, Label> _rows = new Dictionary<string, Label>(StringComparer.Ordinal);
        private readonly HashSet<int> _captured = new HashSet<int>();
        private readonly List<VisualElement> _captureReceivers = new List<VisualElement>();
        private IVisualElementScheduledItem _pulseTimer, _amountTimer;
        private object _feedbackToken;
        private string _pressed, _pulse;
        private bool _disposed, _supported, _modal;
        private Rect _safeRect;
        private PlayerGameplayController _controller;
        public VisualElement Root { get; }
        public VisualElement DecorationSlot { get; }
        public long PointerDownCount { get; private set; }
        public long PointerUpCount { get; private set; }
        public string LastPointerOutcome { get; private set; } = "None";
        public string DisplayedBalance { get { return _balance.text; } }
        public bool InputBlocked { get { return !_supported || _modal; } }

        public PlayerGameplayView(VisualElement host, PrototypePolicySnapshot policy, PlayerThemeMedia media = null)
        {
            _eventHost = host ?? throw new ArgumentNullException(nameof(host));
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _media = media;
            Root = Require<VisualElement>(host, "morak-player");
            _top = Require<VisualElement>(Root, "player-top");
            _tap = Require<VisualElement>(Root, "player-tap");
            _bottom = Require<ScrollView>(Root, "player-bottom");
            _balance = Require<Label>(_top, "player-balance");
            _production = Require<Label>(_top, "player-production");
            _amount = Require<Label>(_tap, "player-amount");
            _diagnostic = Require<Label>(_bottom, "player-diagnostic");
            _overlay = Require<VisualElement>(Root, "player-overlay");
            DecorationSlot = Require<VisualElement>(_tap, "player-decoration");
            _icon = Require<Image>(DecorationSlot, "player-action-icon");
            if (Root.Query<Button>(className: "player-buy").ToList().Count != policy.Automations.Count
                || Root.Query<VisualElement>(className: "player-row").ToList().Count != policy.Automations.Count)
            {
                throw new InvalidOperationException("Authored player rows must match the policy. Edit UXML before changing content.");
            }
            foreach (var item in policy.Automations.Values)
            {
                var row = Require<VisualElement>(_bottom, "row-" + item.Id);
                var button = Require<Button>(row, "buy-" + item.Id);
                var label = Require<Label>(row, "info-" + item.Id);
                if (!row.ClassListContains("player-row") || !button.ClassListContains("player-buy"))
                {
                    throw new InvalidOperationException("Missing authored row/button classes: " + item.Id);
                }
                _buttons.Add(item.Id, button); _rows.Add(item.Id, label);
            }
            _amount.text = "";
            Root.RegisterCallback<GeometryChangedEvent>(OnGeometry);
            Root.RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }
        private static T Require<T>(VisualElement host, string name) where T : VisualElement
        {
            var matches = host.Query<T>(name).ToList();
            if (matches.Count != 1) { throw new InvalidOperationException("Expected one authored " + typeof(T).Name + ": " + name); }
            return matches[0];
        }
        public void Activate(PlayerGameplayController controller)
        {
            if (_disposed || _controller != null) { throw new InvalidOperationException("Player view is already bound or closed."); }
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            ApplyMediaIcon();
            _eventHost.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            _eventHost.RegisterCallback<PointerMoveEvent>(OnRootMove, TrickleDown.TrickleDown);
            _eventHost.RegisterCallback<PointerUpEvent>(OnRootUp, TrickleDown.TrickleDown);
            _eventHost.RegisterCallback<PointerCancelEvent>(OnRootCancel, TrickleDown.TrickleDown);
            _eventHost.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut, TrickleDown.TrickleDown);
            // Unity 6000.3 skips ancestor callbacks while a pointer is captured. Listen on the actual
            // targets too, including Button/ScrollView internals, without processing uncaptured events twice.
            foreach (var receiver in Root.Query<VisualElement>().ToList())
            {
                if (ReferenceEquals(receiver, _eventHost)) { continue; }
                receiver.RegisterCallback<PointerMoveEvent>(OnTargetMove, TrickleDown.TrickleDown);
                receiver.RegisterCallback<PointerUpEvent>(OnTargetUp, TrickleDown.TrickleDown);
                receiver.RegisterCallback<PointerCancelEvent>(OnTargetCancel, TrickleDown.TrickleDown);
                _captureReceivers.Add(receiver);
            }
            Root.SetEnabled(true); Root.RemoveFromClassList("player-inactive"); ApplyGeometry();
        }
        // Use the stable dispatch target, not mutable capture state: ScrollView may release capture
        // in its own earlier callback. Ancestors only handle targets outside our registered subtree.
        private bool HasTargetReceiver(EventBase evt)
        {
            var target = evt.target as VisualElement;
            // Normal Up/Cancel skips disabled targets; the enabled document ancestor must release the lock.
            return target != null && target.enabledInHierarchy && _captureReceivers.Contains(target);
        }
        private void OnRootMove(PointerMoveEvent evt) { if (!HasTargetReceiver(evt)) { OnMove(evt); } }
        private void OnRootUp(PointerUpEvent evt) { if (!HasTargetReceiver(evt)) { OnUp(evt); } }
        private void OnRootCancel(PointerCancelEvent evt) { if (!HasTargetReceiver(evt)) { OnCancel(evt); } }
        private void OnTargetMove(PointerMoveEvent evt) { if (ReferenceEquals(evt.currentTarget, evt.target)) { OnMove(evt); } }
        private void OnTargetUp(PointerUpEvent evt) { if (ReferenceEquals(evt.currentTarget, evt.target)) { OnUp(evt); } }
        private void OnTargetCancel(PointerCancelEvent evt) { if (ReferenceEquals(evt.currentTarget, evt.target)) { OnCancel(evt); } }
        public void UpdateSafeArea(Rect safeRect)
        {
            if (_disposed || _safeRect == safeRect) { return; }
            _safeRect = safeRect; CancelInput();
            if (_disposed) { return; }
            Root.style.left = safeRect.x; Root.style.top = safeRect.y;
            Root.style.width = safeRect.width; Root.style.height = safeRect.height;
        }
        public void SetModalBlocked(bool blocked)
        {
            if (_disposed || _modal == blocked) { return; }
            _modal = blocked; CancelInput(); if (!_disposed) { ApplyGeometry(); }
        }
        private void OnGeometry(GeometryChangedEvent evt) { if (!_disposed) { CancelInput(); if (!_disposed) { ApplyGeometry(); } } }
        private void ApplyGeometry()
        {
            var layout = new PlayerLayout(_policy, Root.contentRect.width, Root.contentRect.height);
            _supported = layout.IsSupported;
            // Authored USS owns region geometry; policy supplies only the supported-size gate.
            bool blocked = !_supported || _modal;
            Root.EnableInClassList("player-blocked", blocked);
            if (_controller != null) { _controller.SetBlocked(blocked); }
        }
        private string Pick(Vector2 position)
        {
            if (!_supported || _modal || _eventHost.panel == null) { return null; }
            VisualElement hit = _eventHost.panel.Pick(position);
            for (VisualElement node = hit; node != null; node = node.parent)
            {
                if (ReferenceEquals(node, _tap)) { return PlayerPointerModel.TapAction; }
                foreach (var button in _buttons) { if (ReferenceEquals(node, button.Value)) { return button.Key; } }
                if (ReferenceEquals(node, Root)) { break; }
            }
            return null;
        }
        private void OnDown(PointerDownEvent evt)
        {
            if (_disposed || _controller == null) { return; }
            PointerDownCount++;
            string target = Pick(evt.position);
            int id = evt.button == 0 ? evt.pointerId : -(evt.pointerId * 8 + evt.button + 1);
            _controller.Down(id, evt.position.x, evt.position.y, target, evt.button == 0);
            if (target == PlayerPointerModel.TapAction && _controller.IsPressed && _controller.Owns(evt.pointerId))
            {
                _captured.Add(evt.pointerId); _tap.CapturePointer(evt.pointerId); evt.StopPropagation();
            }
        }
        private void OnMove(PointerMoveEvent evt)
        {
            if (!_disposed && _controller != null) { _controller.Move(evt.pointerId, evt.position.x, evt.position.y, Pick(evt.position)); }
        }
        private void OnUp(PointerUpEvent evt)
        {
            if (_disposed || _controller == null) { return; }
            PointerUpCount++;
            bool captured = _captured.Remove(evt.pointerId);
            int id = evt.button == 0 ? evt.pointerId : -(evt.pointerId * 8 + evt.button + 1);
            string action = Pick(evt.position);
            var effectPosition = CaptureEffectPosition(action, evt.position);
            var result = _controller.Up(id, evt.position.x, evt.position.y, action, effectPosition);
            LastPointerOutcome = result == null ? "CancelledOrNotOwned" : !result.IsSuccessful ? result.Error.Code
                : result.InputPublished ? "InputPublished" : "NoInputPublication";
            if (captured) { _tap.ReleasePointer(evt.pointerId); evt.StopPropagation(); }
        }
        public PlayerEffectPosition CaptureEffectPosition(string action, Vector2 panelPosition)
        {
            if (_disposed || _eventHost.panel == null) { return null; }
            VisualElement slot;
            if (action == PlayerPointerModel.TapAction) { slot = _tap; }
            else
            {
                Button button;
                if (action == null || !_buttons.TryGetValue(action, out button)) { return null; }
                slot = button;
            }
            return PlayerEffectPosition.Capture(panelPosition, _eventHost.panel.visualTree.worldBound,
                slot.WorldToLocal(panelPosition), new Rect(0, 0, slot.layout.width, slot.layout.height));
        }
        private void OnCancel(PointerCancelEvent evt)
        {
            if (_disposed || _controller == null) { return; }
            _controller.Release(evt.pointerId);
            if (_captured.Remove(evt.pointerId)) { _tap.ReleasePointer(evt.pointerId); }
        }
        private void OnCaptureOut(PointerCaptureOutEvent evt)
        {
            if (_disposed || _controller == null) { return; }
            // A deferred capture-out from an old scroll target must not cancel a newly pressed tap.
            if (ReferenceEquals(evt.target, _tap))
            {
                _captured.Remove(evt.pointerId);
                _controller.CaptureLost(evt.pointerId, PlayerPointerModel.TapAction);
                return;
            }
            foreach (var button in _buttons)
            {
                if (ReferenceEquals(evt.target, button.Value)) { _controller.CaptureLost(evt.pointerId, button.Key); return; }
            }
        }
        public void CancelInput()
        {
            if (_disposed) { return; }
            CancelInputCore();
        }
        private void CancelInputCore(bool closing = false)
        {
            if (_controller != null) { _controller.Cancel(); }
            if (!closing && _disposed) { return; }
            foreach (int pointer in new List<int>(_captured)) { _tap.ReleasePointer(pointer); }
            _captured.Clear();
            if (!closing && _disposed) { return; }
            CancelFeedbackCore();
        }
        private void OnDetach(DetachFromPanelEvent evt)
        { if (!_disposed && ReferenceEquals(evt.target, Root)) { CancelInput(); if (_controller != null) { _controller.ClosePresentation(); } } }
        public void Render(GameplayQuerySnapshot query, bool running)
        {
            if (_disposed) { return; }
            ApplyMediaIcon();
            var budget = new NumericBudget();
            _balance.text = _policy.ResourceName + "  " + NumberFormatter.Format(query.Source.State.Balance, budget);
            _production.text = query.AllowedProductionRate.IsValid ? "초당 생산  " + NumberFormatter.Format(query.AllowedProductionRate.Value, budget)
                : "생산 조회: " + query.AllowedProductionRate.Error.Code;
            bool tapAvailable = query.Availability.Features["feature-0006"].IsAvailable;
            _tap.SetEnabled(running && tapAvailable);
            foreach (var row in query.Automations)
            {
                string price = row.Price.IsValid ? NumberFormatter.Format(row.Price.Value, budget) : row.Price.Error.Code;
                _rows[row.ContentId].text = _policy.Automations[row.ContentId].DisplayName + "  보유 "
                    + NumberFormatter.Format(ExactValue.Create(row.Owned, 1), budget) + "\n가격 " + price;
                ExactValue balance = query.Source.State.Balance;
                bool affordable = row.Price.IsValid && balance.Numerator * row.Price.Value.Denominator >= row.Price.Value.Numerator * balance.Denominator;
                _buttons[row.ContentId].SetEnabled(running && row.PurchaseAccess.IsAvailable && affordable);
                _buttons[row.ContentId].tooltip = !row.Price.IsValid ? row.Price.Error.Code : !row.PurchaseAccess.IsAvailable ? "구매 기능이 차단되었습니다." : !affordable ? "재화가 부족합니다." : "1개 구매";
            }
        }
        public void SetPressed(string action)
        {
            if (_disposed) { return; }
            _pressed = action; Paint();
            if (action == null)
            {
                var pointers = new List<int>(_captured); _captured.Clear();
                foreach (int pointer in pointers) { _tap.ReleasePointer(pointer); }
            }
        }
        public void CancelFeedback()
        {
            if (_disposed) { return; }
            CancelFeedbackCore();
        }
        private void CancelFeedbackCore()
        {
            _feedbackToken = null;
            if (_pulseTimer != null) { _pulseTimer.Pause(); }
            if (_amountTimer != null) { _amountTimer.Pause(); }
            _pulse = null; _amount.text = ""; Paint();
        }
        private void Paint()
        {
            _tap.EnableInClassList("player-pressed", _pressed == PlayerPointerModel.TapAction);
            _tap.EnableInClassList("player-success", _pulse == PlayerPointerModel.TapAction);
            foreach (var button in _buttons)
            {
                button.Value.EnableInClassList("player-pressed", _pressed == button.Key);
                button.Value.EnableInClassList("player-success", _pulse == button.Key);
            }
        }
        public void ShowSuccess(string action, ExactValue amount)
        {
            if (_disposed) { return; }
            if (_pulseTimer != null) { _pulseTimer.Pause(); }
            if (_amountTimer != null) { _amountTimer.Pause(); }
            _diagnostic.text = ""; _pulse = action; Paint();
            _amount.text = (action == PlayerPointerModel.TapAction ? "+" : "구매 -") + NumberFormatter.Format(amount, new NumericBudget());
            object token = new object(); _feedbackToken = token;
            _pulseTimer = Root.schedule.Execute(() => { if (!_disposed && ReferenceEquals(token, _feedbackToken)) { _pulse = null; Paint(); } }).StartingIn(Milliseconds("successSeconds"));
            _amountTimer = Root.schedule.Execute(() => { if (!_disposed && ReferenceEquals(token, _feedbackToken)) { _amount.text = ""; } }).StartingIn(Milliseconds("amountLabelSeconds"));
        }
        private long Milliseconds(string key) { return (long)Math.Ceiling(PlayerLayout.Units(_policy.Input[key]) * 1000); }
        public void ShowDiagnostic(FeatureDiagnostic diagnostic) { if (!_disposed) { _diagnostic.text = diagnostic.Code + "\n" + diagnostic.Field; } }
        private void ApplyMediaIcon()
        {
            if (_media != null && !_media.IsValid) { throw new InvalidOperationException("PlayerThemeAssetsInvalidated"); }
            _icon.sprite = _media == null ? null : _media.Icon;
        }
        public void Dispose()
        {
            if (_disposed) { return; }
            _disposed = true; CancelInputCore(true);
            if (_controller != null) { _controller.ClosePresentation(); }
            if (_pulseTimer != null) { _pulseTimer.Pause(); }
            if (_amountTimer != null) { _amountTimer.Pause(); }
            _eventHost.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            _eventHost.UnregisterCallback<PointerMoveEvent>(OnRootMove, TrickleDown.TrickleDown);
            _eventHost.UnregisterCallback<PointerUpEvent>(OnRootUp, TrickleDown.TrickleDown);
            _eventHost.UnregisterCallback<PointerCancelEvent>(OnRootCancel, TrickleDown.TrickleDown);
            _eventHost.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut, TrickleDown.TrickleDown);
            foreach (var receiver in _captureReceivers)
            {
                receiver.UnregisterCallback<PointerMoveEvent>(OnTargetMove, TrickleDown.TrickleDown);
                receiver.UnregisterCallback<PointerUpEvent>(OnTargetUp, TrickleDown.TrickleDown);
                receiver.UnregisterCallback<PointerCancelEvent>(OnTargetCancel, TrickleDown.TrickleDown);
            }
            _captureReceivers.Clear();
            Root.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
            Root.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
            _controller = null; Root.SetEnabled(false); Root.AddToClassList("player-inactive");
            _icon.sprite = null;
        }
    }
}
