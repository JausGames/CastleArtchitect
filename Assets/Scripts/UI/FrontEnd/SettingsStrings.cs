using System.Globalization;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The Settings screen's strings (story 062; UX spec <c>front-end-screens.md</c>, "Strings", Settings). Kept in one
    /// place so a later localization pass lifts them at once.
    /// </summary>
    public static class SettingsStrings
    {
        /// <summary>The modal's title.</summary>
        public const string Title = "Settings";

        /// <summary>Group headings.</summary>
        public const string Display = "Display", Camera = "Camera", Comfort = "Comfort";

        /// <summary>Row labels.</summary>
        public const string UiScale = "UI scale", AmbientOcclusion = "Ambient occlusion", OrbitSpeed = "Orbit speed",
            ZoomSpeed = "Zoom speed", ReduceMotion = "Reduce motion", Hints = "First-run hints";

        /// <summary>Ambient occlusion values.</summary>
        public const string Full = "Full", Soft = "Soft", Off = "Off";

        /// <summary>The help line under the ambient occlusion row.</summary>
        public const string AmbientOcclusionHelp = "Soft shadows in corners. Lower is flatter and faster.";

        /// <summary>The ambient occlusion row under Constrained lighting quality.</summary>
        public const string AmbientOcclusionLocked = "Off (set by quality)";

        /// <summary>Toggle states.</summary>
        public const string On = "On", OffState = "Off";

        /// <summary>Buttons.</summary>
        public const string ShowAgain = "Show again", RestoreDefaults = "Restore defaults", Back = "Back";

        /// <summary>The Back button's keycap.</summary>
        public const string BackKey = "Esc";

        /// <summary>A percentage value: "125 %".</summary>
        public static string Percent(int percent) => percent.ToString(CultureInfo.InvariantCulture) + " %";
    }
}
