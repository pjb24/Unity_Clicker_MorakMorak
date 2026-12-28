using System;
using UnityEngine.UIElements;
using StartupChoiceKind = MorakMorak.Bootstrap.PrototypeProductController.StartupChoiceKind;

namespace MorakMorak.Bootstrap
{
    internal sealed class PlayerSavePrompt : IDisposable
    {
        private readonly PrototypeGameBootstrap _bootstrap;
        private readonly VisualElement _overlay;
        private readonly Label _detail;
        private readonly VisualElement _newGame, _restore, _error, _repair, _result;
        private readonly (Button Button, Action Click)[] _actions;
        private VisualElement _shown;

        internal PlayerSavePrompt(VisualElement root, PrototypeGameBootstrap bootstrap)
        {
            _bootstrap = bootstrap;
            _overlay = Require<VisualElement>(root, "player-save-prompt");
            _detail = Require<Label>(_overlay, "save-prompt-detail");
            _newGame = Require<VisualElement>(_overlay, "save-prompt-new");
            _restore = Require<VisualElement>(_overlay, "save-prompt-restore");
            _error = Require<VisualElement>(_overlay, "save-prompt-error");
            _repair = Require<VisualElement>(_overlay, "save-prompt-repair");
            _result = Require<VisualElement>(_overlay, "save-prompt-result");
            _actions = new (Button, Action)[]
            {
                (Require<Button>(_newGame, "save-start"), ConfirmNewGame),
                (Require<Button>(_restore, "save-restore"), ConfirmRestore),
                (Require<Button>(_error, "save-retry"), bootstrap.RetryStartup),
                (Require<Button>(_repair, "save-repair"), bootstrap.ConfirmSaveRepair),
                (Require<Button>(_repair, "save-keep-playing"), bootstrap.CancelSaveRepair),
                (Require<Button>(_result, "save-dismiss"), bootstrap.DismissRepairStatus)
            };
            foreach (var action in _actions) { action.Button.clicked += action.Click; }
        }

        internal bool Refresh()
        {
            var current = _bootstrap.Current;
            if (current != null && current.Binding.IsActive)
            {
                if (!_bootstrap.CanShowRepairPrompt) { return Show(null); }
                var repair = _bootstrap.PendingRepair;
                if (repair != null) { return Show(_repair, repair.Owner.GameId + " / " + repair.Owner.SlotId); }
                return _bootstrap.RepairStatus == null ? Show(null) : Show(_result, _bootstrap.RepairStatus);
            }

            var startup = _bootstrap.PendingStartup;
            if (startup != null)
            {
                return Show(startup.Kind == StartupChoiceKind.NewGame ? _newGame : _restore,
                    startup.Owner.GameId + " / " + startup.Owner.SlotId);
            }

            var error = _bootstrap.LastInitializationError;
            if (error == null) { return Show(null); }
            return Show(_error, string.IsNullOrEmpty(error.Field) ? error.Code : error.Code + "\n" + error.Field);
        }

        private bool Show(VisualElement pane, string detail = "")
        {
            if (!ReferenceEquals(_shown, pane))
            {
                if (_shown != null) { _shown.RemoveFromClassList("save-prompt-visible"); }
                if (pane != null) { pane.AddToClassList("save-prompt-visible"); }
                _overlay.EnableInClassList("save-prompt-visible", pane != null);
                _shown = pane;
            }
            if (_detail.text != detail) { _detail.text = detail; }
            return pane != null;
        }

        private void ConfirmNewGame() => Confirm(StartupChoiceKind.NewGame);
        private void ConfirmRestore() => Confirm(StartupChoiceKind.PreviousNormal);

        private void Confirm(StartupChoiceKind kind)
        {
            var choice = _bootstrap.PendingStartup;
            if (choice != null && choice.Kind == kind) { _bootstrap.ConfirmStartup(choice); }
        }

        public void Dispose()
        {
            foreach (var action in _actions) { action.Button.clicked -= action.Click; }
            Show(null);
        }

        private static T Require<T>(VisualElement root, string name) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException("Missing authored save prompt element: " + name);
    }
}
