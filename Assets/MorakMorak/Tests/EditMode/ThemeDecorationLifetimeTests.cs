using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeDecorationLifetimeTests
    {
        private GameplayStamp _execution;
        private static string[] Slots() { return new[] { "tap-surface", "automation-row", "scene-decoration" }; }
        [SetUp] public void SetUp() { _execution = new GameplayModelTestData().Stamp; }
        private ThemeDecorationLifetime Model(long generation = 0) { return new ThemeDecorationLifetime(_execution, generation); }
        private static ThemeDecorationRequest Begin(ThemeDecorationLifetime model, ThemeDefinitionSnapshot theme = null, IEnumerable<string> slots = null)
        {
            var result = model.BeginRequest(theme, slots);
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            return result.Value;
        }
        private static ThemeDecorationRequest Publish(ThemeDecorationLifetime model, ThemeDefinitionSnapshot theme = null, IEnumerable<string> slots = null)
        {
            var request = Begin(model, theme, slots);
            Assert.That(model.TryMarkPrepared(request), Is.True); Assert.That(model.TryPublish(request), Is.True);
            return request;
        }

        [Test]
        public void PreparingCandidate_IsNotCurrentAndCannotPublishBeforePrepared()
        {
            var model = Model(); var request = Begin(model, ThemeV2TestData.Theme(), Slots());
            Assert.That(request.Generation, Is.EqualTo(1)); Assert.That(request.Execution, Is.SameAs(_execution));
            Assert.That(request.State, Is.EqualTo(ThemeDecorationRequestState.Preparing)); Assert.That(model.Current, Is.Null);
            Assert.That(model.CanPublish(request), Is.False); Assert.That(model.TryPublish(request), Is.False);
            Assert.That(model.Pending, Is.SameAs(request)); Assert.That(model.TryMarkPrepared(request), Is.True);
            Assert.That(model.TryMarkPrepared(request), Is.False); Assert.That(model.CanPublish(request), Is.True);
            Assert.That(model.TryPublish(request), Is.True); Assert.That(model.Pending, Is.Null);
            Assert.That(model.Current, Is.SameAs(request)); Assert.That(request.State, Is.EqualTo(ThemeDecorationRequestState.Published));
            Assert.That(model.TryPublish(request), Is.False); Assert.That(model.TryCancel(request), Is.False);
            Assert.That(model.Current, Is.SameAs(request));
        }

        [Test]
        public void OnlyDeclaredDecorationRolesAreCapturedAndCallerSlotArrayIsDetached()
        {
            var model = Model(); var available = Slots(); var theme = ThemeV2TestData.Theme();
            var request = Begin(model, theme, available); available[0] = "player-action";
            Assert.That(request.Slots.Count, Is.EqualTo(3));
            Assert.That(request.Slots["tap-surface"].Kind, Is.EqualTo(ThemeRoleKind.UiTemplate));
            Assert.That(request.Slots["automation-row"].Kind, Is.EqualTo(ThemeRoleKind.UiTemplate));
            Assert.That(request.Slots["scene-decoration"].Kind, Is.EqualTo(ThemeRoleKind.ObjectPrefab));
            Assert.That(request.Slots.ContainsKey("action-icon"), Is.False); Assert.That(request.Slots.ContainsKey("tap-success-effect"), Is.False);
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, ThemeRoleValue>)request.Slots).Clear());
            Assert.That(request.Slots.Count, Is.EqualTo(3)); Assert.That(request.Theme, Is.SameAs(theme));
        }

        [TestCase(false)] [TestCase(true)]
        public void CancelPreparingOrPreparedCandidate_PreservesPublishedCurrent(bool prepared)
        {
            var model = Model(); var current = Publish(model); var request = Begin(model, ThemeV2TestData.Theme(), Slots());
            if (prepared) { model.TryMarkPrepared(request); }
            Assert.That(model.TryCancel(request), Is.True); Assert.That(model.TryCancel(request), Is.False);
            Assert.That(request.State, Is.EqualTo(ThemeDecorationRequestState.Cancelled)); Assert.That(model.Pending, Is.Null);
            Assert.That(model.Current, Is.SameAs(current)); Assert.That(current.State, Is.EqualTo(ThemeDecorationRequestState.Published));
            Assert.That(model.TryMarkPrepared(request), Is.False); Assert.That(model.TryPublish(request), Is.False);
        }

        [Test]
        public void NewRequestSupersedesPendingAndLateCompletionCannotReplaceCurrent()
        {
            var model = Model(); var current = Publish(model); var old = Begin(model); model.TryMarkPrepared(old);
            var latest = Begin(model, ThemeV2TestData.Theme(), Slots());
            Assert.That(latest.Generation, Is.EqualTo(3)); Assert.That(old.State, Is.EqualTo(ThemeDecorationRequestState.Cancelled));
            Assert.That(model.TryMarkPrepared(old), Is.False); Assert.That(model.TryPublish(old), Is.False); Assert.That(model.TryCancel(old), Is.False);
            Assert.That(model.Pending, Is.SameAs(latest)); Assert.That(model.Current, Is.SameAs(current));
            model.TryMarkPrepared(latest); Assert.That(model.TryPublish(latest), Is.True);
            Assert.That(current.State, Is.EqualTo(ThemeDecorationRequestState.Retired)); Assert.That(model.Current, Is.SameAs(latest));
        }

        [TestCase("missing", "MissingPreparedDecorationSlot")]
        [TestCase("duplicate", "DuplicateThemeDecorationSlot")]
        [TestCase("unknown", "UnknownThemeDecorationSlot")]
        [TestCase("kind", "ThemeRoleKindMismatch")]
        [TestCase("schema", "UnsupportedThemeSchema")]
        [TestCase("identity", "InvalidThemeIdentity")]
        [TestCase("revision", "InvalidThemeIdentity")]
        [TestCase("legacy-slots", "ThemeRoleKindMismatch")]
        [TestCase("key", "InvalidThemeAssetKey")]
        public void InvalidRequest_PreservesCurrentPendingAndGeneration(string mode, string diagnostic)
        {
            var model = Model(); var current = Publish(model); var pending = Begin(model); model.TryMarkPrepared(pending);
            var theme = ThemeV2TestData.Theme(); IEnumerable<string> available = Slots();
            if (mode == "missing") { available = null; }
            if (mode == "duplicate") { available = new[] { "tap-surface", "automation-row", "scene-decoration", "tap-surface" }; }
            if (mode == "unknown") { available = new[] { "player-action" }; }
            if (mode == "kind" || mode == "key")
            {
                var roles = new List<ThemeRoleValue>();
                foreach (var pair in theme.Roles)
                { roles.Add(pair.Key == "tap-surface" ? new ThemeRoleValue(pair.Key, mode == "kind" ? ThemeRoleKind.Audio : ThemeRoleKind.UiTemplate, mode == "key" ? "" : pair.Value.Value) : pair.Value); }
                theme = new ThemeDefinitionSnapshot(2, theme.ThemeId, theme.Revision, roles);
            }
            if (mode == "schema" || mode == "legacy-slots" || mode == "identity" || mode == "revision")
            { theme = new ThemeDefinitionSnapshot(mode == "schema" ? 3 : mode == "legacy-slots" ? 1 : 2, mode == "identity" ? "" : theme.ThemeId, mode == "revision" ? 0 : 1, theme.Roles.Values); }
            var result = model.BeginRequest(theme, available); ThemeTestData.Error(result, diagnostic);
            Assert.That(model.Current, Is.SameAs(current)); Assert.That(model.Pending, Is.SameAs(pending)); Assert.That(model.Generation, Is.EqualTo(2));
            Assert.That(pending.State, Is.EqualTo(ThemeDecorationRequestState.Prepared)); Assert.That(model.TryPublish(pending), Is.True);
        }

        [TestCase("prepare")] [TestCase("publish")] [TestCase("cancel")] [TestCase("retire")]
        public void ForeignOwnerTokenWithSameGeneration_CannotChangeEitherOwner(string action)
        {
            var model = Model(); var current = Publish(model); var pending = Begin(model); model.TryMarkPrepared(pending);
            var other = Model(); var discarded = Begin(other); other.TryCancel(discarded);
            var foreign = Begin(other); if (action != "prepare") { other.TryMarkPrepared(foreign); }
            if (action == "retire") { other.TryPublish(foreign); }
            Assert.That(foreign.Generation, Is.EqualTo(pending.Generation));
            var before = foreign.State;
            bool changed = action == "prepare" ? model.TryMarkPrepared(foreign) : action == "publish" ? model.TryPublish(foreign)
                : action == "cancel" ? model.TryCancel(foreign) : model.TryRetireCurrent(foreign);
            Assert.That(changed, Is.False); Assert.That(foreign.State, Is.EqualTo(before));
            Assert.That(model.Current, Is.SameAs(current)); Assert.That(model.Pending, Is.SameAs(pending));
            Assert.That(action == "retire" ? other.Current : other.Pending, Is.SameAs(foreign));
        }

        [Test]
        public void OldRetirementCannotRetireReplacementAndCurrentRetirementIsIdempotent()
        {
            var model = Model(); var old = Publish(model); var latest = Publish(model);
            Assert.That(model.TryRetireCurrent(old), Is.False); Assert.That(model.Current, Is.SameAs(latest));
            Assert.That(model.TryRetireCurrent(latest), Is.True); Assert.That(model.TryRetireCurrent(latest), Is.False);
            Assert.That(model.Current, Is.Null); Assert.That(latest.State, Is.EqualTo(ThemeDecorationRequestState.Retired));
            Assert.That(model.TryPublish(old), Is.False); Assert.That(model.TryPublish(latest), Is.False);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void OffAndCommonV1V2NeedNoDecorationSlotsAndRetirePreviousDecoration(int schema)
        {
            var model = Model(); var old = Publish(model, ThemeV2TestData.Theme(), Slots());
            var theme = schema == 0 ? null : ThemeV2TestData.Theme(schema == 1 ? "v1" : "v2minimal");
            var neutral = Publish(model, theme);
            Assert.That(neutral.Slots, Is.Empty); Assert.That(neutral.Theme, Is.SameAs(theme));
            Assert.That(model.Current, Is.SameAs(neutral)); Assert.That(old.State, Is.EqualTo(ThemeDecorationRequestState.Retired));
        }

        [TestCase(false)] [TestCase(true)]
        public void GenerationExhaustionCannotWrapOrDiscardLastRequest(bool published)
        {
            var model = Model(long.MaxValue - 1); var last = Begin(model);
            if (published) { model.TryMarkPrepared(last); model.TryPublish(last); }
            ThemeTestData.Error(model.BeginRequest(null, null), "PresentationGenerationExhausted");
            Assert.That(model.Generation, Is.EqualTo(long.MaxValue));
            Assert.That(published ? model.Current : model.Pending, Is.SameAs(last));
            Assert.That(last.State, Is.EqualTo(published ? ThemeDecorationRequestState.Published : ThemeDecorationRequestState.Preparing));
        }

        [TestCase(false)] [TestCase(true)]
        public void CloseRetiresCurrentCancelsPendingAndRejectsLateCallbacks(bool prepared)
        {
            var model = Model(); var current = Publish(model); var pending = Begin(model);
            if (prepared) { model.TryMarkPrepared(pending); }
            model.Dispose(); model.Dispose();
            Assert.That(model.IsClosed, Is.True); Assert.That(model.Current, Is.Null); Assert.That(model.Pending, Is.Null);
            Assert.That(current.State, Is.EqualTo(ThemeDecorationRequestState.Retired)); Assert.That(pending.State, Is.EqualTo(ThemeDecorationRequestState.Cancelled));
            Assert.That(model.TryMarkPrepared(pending), Is.False); Assert.That(model.TryPublish(pending), Is.False);
            Assert.That(model.TryCancel(pending), Is.False); Assert.That(model.TryRetireCurrent(current), Is.False);
            ThemeTestData.Error(model.BeginRequest(null, null), "ThemeDecorationLifetimeClosed");
        }

        [Test]
        public void MissingTokensAndInvalidOwnerInitializationFailWithoutStateChanges()
        {
            Assert.Throws<ArgumentNullException>(() => new ThemeDecorationLifetime(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => Model(-1));
            var model = Model(); var current = Publish(model); var pending = Begin(model);
            Assert.That(model.TryMarkPrepared(null), Is.False); Assert.That(model.TryPublish(null), Is.False);
            Assert.That(model.TryCancel(null), Is.False); Assert.That(model.TryRetireCurrent(null), Is.False);
            Assert.That(model.Current, Is.SameAs(current)); Assert.That(model.Pending, Is.SameAs(pending));
        }
    }
}
