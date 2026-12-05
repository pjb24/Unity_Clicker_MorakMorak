using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // Serialized pure state transitions. The future host prepares/disposes resources outside this model.
    // This does not revalidate a theme document or prove that an actual preauthored Unity slot exists.
    public sealed class ThemeDecorationLifetime : IDisposable
    {
        private readonly object _owner = new object();
        private readonly GameplayStamp _execution;
        private long _generation;
        public ThemeDecorationRequest Pending { get; private set; }
        public ThemeDecorationRequest Current { get; private set; }
        public long Generation { get { return _generation; } }
        public bool IsClosed { get; private set; }

        // A host may continue its existing view generation when binding a new lifetime owner.
        public ThemeDecorationLifetime(GameplayStamp execution, long initialGeneration = 0)
        {
            if (execution == null) { throw new ArgumentNullException(nameof(execution)); }
            if (initialGeneration < 0) { throw new ArgumentOutOfRangeException(nameof(initialGeneration)); }
            _execution = execution; _generation = initialGeneration;
        }

        // theme=null is Off/neutral. Slot names describe host-provided roles, never Scene paths.
        // Validation failure preserves both the previous Current and any pending request.
        public FeatureValidationResult<ThemeDecorationRequest> BeginRequest(ThemeDefinitionSnapshot theme, IEnumerable<string> availableSlotRoles)
        {
            if (IsClosed) { return Fail("ThemeDecorationLifetimeClosed"); }
            if (theme != null)
            {
                if (theme.Schema != 1 && theme.Schema != 2) { return Fail("UnsupportedThemeSchema"); }
                if (string.IsNullOrWhiteSpace(theme.ThemeId) || theme.Revision < 1) { return Fail("InvalidThemeIdentity"); }
            }
            var available = new HashSet<string>(StringComparer.Ordinal);
            if (availableSlotRoles != null)
            {
                foreach (string role in availableSlotRoles)
                {
                    // Only three role names are accepted; duplicates also terminate input inspection.
                    if (!IsSlot(role)) { return Fail("UnknownThemeDecorationSlot"); }
                    if (!available.Add(role)) { return Fail("DuplicateThemeDecorationSlot"); }
                }
            }
            var slots = new Dictionary<string, ThemeRoleValue>(StringComparer.Ordinal);
            if (theme != null)
            {
                foreach (string role in new[] { "tap-surface", "automation-row", "scene-decoration" })
                {
                    ThemeRoleValue value;
                    if (!theme.Roles.TryGetValue(role, out value)) { continue; }
                    ThemeRoleKind expected = role == "scene-decoration" ? ThemeRoleKind.ObjectPrefab : ThemeRoleKind.UiTemplate;
                    if (theme.Schema != 2 || value.Kind != expected) { return Fail("ThemeRoleKindMismatch", role); }
                    if (string.IsNullOrWhiteSpace(value.Value)) { return Fail("InvalidThemeAssetKey", role); }
                    if (!available.Contains(role)) { return Fail("MissingPreparedDecorationSlot", role); }
                    slots.Add(role, value);
                }
            }
            if (_generation == long.MaxValue) { return Fail("PresentationGenerationExhausted"); }
            var request = new ThemeDecorationRequest(_owner, _generation + 1, _execution, theme, slots);
            if (Pending != null) { Pending.State = ThemeDecorationRequestState.Cancelled; }
            _generation = request.Generation; Pending = request;
            return FeatureValidationResult<ThemeDecorationRequest>.Success(request);
        }

        public bool TryMarkPrepared(ThemeDecorationRequest request)
        {
            if (!IsPending(request) || request.State != ThemeDecorationRequestState.Preparing) { return false; }
            request.State = ThemeDecorationRequestState.Prepared;
            return true;
        }

        public bool CanPublish(ThemeDecorationRequest request)
        { return IsPending(request) && request.State == ThemeDecorationRequestState.Prepared; }

        // No callbacks or failing external work may occur between the host swap and this transition.
        public bool TryPublish(ThemeDecorationRequest request)
        {
            if (!CanPublish(request)) { return false; }
            if (Current != null) { Current.State = ThemeDecorationRequestState.Retired; }
            request.State = ThemeDecorationRequestState.Published;
            Current = request; Pending = null;
            return true;
        }

        public bool TryCancel(ThemeDecorationRequest request)
        {
            if (!IsPending(request)) { return false; }
            request.State = ThemeDecorationRequestState.Cancelled; Pending = null;
            return true;
        }

        // Completion/cleanup of an old lease must never retire a replacement.
        public bool TryRetireCurrent(ThemeDecorationRequest expectedCurrent)
        {
            if (IsClosed || expectedCurrent == null || !ReferenceEquals(expectedCurrent.Owner, _owner)
                || !ReferenceEquals(expectedCurrent, Current)) { return false; }
            expectedCurrent.State = ThemeDecorationRequestState.Retired; Current = null;
            return true;
        }

        public void Dispose()
        {
            if (IsClosed) { return; }
            IsClosed = true;
            if (Pending != null) { Pending.State = ThemeDecorationRequestState.Cancelled; Pending = null; }
            if (Current != null) { Current.State = ThemeDecorationRequestState.Retired; Current = null; }
        }

        private bool IsPending(ThemeDecorationRequest request)
        {
            return !IsClosed && request != null && ReferenceEquals(request.Owner, _owner)
                && ReferenceEquals(request, Pending) && request.Generation == _generation;
        }
        private static bool IsSlot(string role)
        { return role == "tap-surface" || role == "automation-row" || role == "scene-decoration"; }
        private static FeatureValidationResult<ThemeDecorationRequest> Fail(string code, string role = null)
        { return FeatureValidationResult<ThemeDecorationRequest>.Failure(new FeatureDiagnostic(code, "theme.decoration.slots", causeId: role)); }
    }
}
