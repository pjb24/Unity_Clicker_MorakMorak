using System;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // Display mapping only. Execution permission remains with the composition workspace.
    public sealed class PresentationDisplayPlan
    {
        public DerivedPresentationSnapshot Source
        {
            get;
        }

        public string Title
        {
            get;
        }

        public string ActionLabel
        {
            get;
        }

        public ThemeRgba Background
        {
            get;
        }

        public ThemeRgba Foreground
        {
            get;
        }

        public ThemeRgba Accent
        {
            get;
        }

        public string IconKey
        {
            get;
        }

        public string SoundKey
        {
            get;
        }

        private PresentationDisplayPlan(DerivedPresentationSnapshot source, string title, string label, ThemeRgba background, ThemeRgba foreground, ThemeRgba accent, string icon, string sound)
        {
            Source = source;
            Title = title;
            ActionLabel = label;
            Background = background;
            Foreground = foreground;
            Accent = accent;
            IconKey = icon;
            SoundKey = sound;
        }

        public static FeatureValidationResult<PresentationDisplayPlan> Create(DerivedPresentationSnapshot source)
        {
            if (source == null)
            {
                return Fail("MissingPresentationPlan", "plan");
            }

            if (source.State == ThemePresentationState.NeutralOff || source.State == ThemePresentationState.NeutralUnassigned)
            {
                if (source.Theme != null)
                {
                    return Fail("PresentationStateMismatch", "plan.theme");
                }

                return FeatureValidationResult<PresentationDisplayPlan>.Success(new PresentationDisplayPlan(source, "MorakMorak", "실행 요청", new ThemeRgba(32, 36, 43, 255), new ThemeRgba(255, 255, 255, 255), new ThemeRgba(51, 65, 85, 255), null, null));
            }

            if (source.State != ThemePresentationState.Themed || source.Theme == null)
            {
                return Fail("PresentationStateMismatch", "plan.theme");
            }

            ThemeDefinitionSnapshot theme = source.Theme;
            ThemeRoleValue title, label, background, foreground, accent, icon, sound;
            if (!Read(theme, "title", ThemeRoleKind.Text, out title) || !Read(theme, "action-label", ThemeRoleKind.Text, out label) || !Read(theme, "background", ThemeRoleKind.Color, out background) || !Read(theme, "foreground", ThemeRoleKind.Color, out foreground) || !Read(theme, "accent", ThemeRoleKind.Color, out accent))
            {
                return Fail("InvalidPresentationRole", "plan.theme.roles");
            }

            theme.Roles.TryGetValue("action-icon", out icon);
            theme.Roles.TryGetValue("action-sound", out sound);
            if (icon != null && icon.Kind != ThemeRoleKind.Sprite || sound != null && sound.Kind != ThemeRoleKind.Audio)
            {
                return Fail("InvalidPresentationRole", "plan.theme.roles");
            }

            return FeatureValidationResult<PresentationDisplayPlan>.Success(new PresentationDisplayPlan(source, title.Value, label.Value, background.Color, foreground.Color, accent.Color, icon == null ? null : icon.Value, sound == null ? null : sound.Value));
        }

        private static bool Read(ThemeDefinitionSnapshot theme, string key, ThemeRoleKind kind, out ThemeRoleValue role)
        {
            return theme.Roles.TryGetValue(key, out role) && role != null && role.Kind == kind && (kind != ThemeRoleKind.Color || role.Color != null);
        }

        private static FeatureValidationResult<PresentationDisplayPlan> Fail(string code, string field)
        {
            return FeatureValidationResult<PresentationDisplayPlan>.Failure(new FeatureDiagnostic(code, field));
        }
    }
}
