using System.Globalization;
using CastleArchitect.Mode;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Every player-facing string of the Pause modal (story 060; UX spec <c>front-end-screens.md</c>, "Strings"). Kept in
    /// one class per surface until a localization system exists, so a later pass lifts them at once.
    /// </summary>
    public static class PauseStrings
    {
        /// <summary>The modal's title.</summary>
        public const string Title = "Paused";
        /// <summary>Resume button.</summary>
        public const string Resume = "Resume";
        /// <summary>Settings button (story 062).</summary>
        public const string Settings = "Settings";
        /// <summary>Controls button (story 063).</summary>
        public const string Controls = "Controls";
        /// <summary>Units button (story 066).</summary>
        public const string Units = "Units";
        /// <summary>Title screen button (hidden during an attack).</summary>
        public const string TitleScreen = "Title screen";
        /// <summary>Quit button.</summary>
        public const string Quit = "Quit";

        /// <summary>Keycap hints of the buttons.</summary>
        public const string ResumeKey = "Esc";
        /// <summary>Keycap of Settings.</summary>
        public const string SettingsKey = "S";
        /// <summary>Keycap of Controls.</summary>
        public const string ControlsKey = "H";
        /// <summary>Keycap of Units.</summary>
        public const string UnitsKey = "U";
        /// <summary>Keycap of Title screen.</summary>
        public const string TitleScreenKey = "T";
        /// <summary>Keycap of Quit.</summary>
        public const string QuitKey = "Q";

        private const string SiegeLine = "Siege · wave {0} · board {1}";
        private const string SandboxLine = "Sandbox · board {0}";

        /// <summary>
        /// The status line: "Siege · wave {n} · board {seed}" or "Sandbox · board {seed}". <paramref name="wave"/> counts from 1.
        /// </summary>
        public static string Status(GameMode mode, int wave, int seed)
        {
            string board = seed.ToString(CultureInfo.InvariantCulture);
            return mode == GameMode.Sandbox
                ? string.Format(CultureInfo.InvariantCulture, SandboxLine, board)
                : string.Format(CultureInfo.InvariantCulture, SiegeLine, wave.ToString(CultureInfo.InvariantCulture), board);
        }
    }
}
