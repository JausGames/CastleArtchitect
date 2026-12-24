using System.Globalization;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Every player-facing string of the Title screen and the new-board confirm (story 061; UX spec
    /// <c>front-end-screens.md</c>, "Strings"). Kept in one class per surface until a localization system exists, so a
    /// later pass lifts them at once.
    /// </summary>
    public static class TitleStrings
    {
        /// <summary>The game's name at the top of the column.</summary>
        public const string GameName = "Castle Architect";
        /// <summary>Resume (only when Title was opened from play).</summary>
        public const string Resume = "Resume";
        /// <summary>Continue run, before its wave (story 086 fills it).</summary>
        public const string ContinueFormat = "Continue run · wave {0}";
        /// <summary>The line that replaces Continue when the autosave cannot be read.</summary>
        public const string SaveUnreadable = "Your saved run could not be read.";
        /// <summary>Under the pressed button while a board takes longer than the loading threshold to build.</summary>
        public const string Loading = "Building the board…";
        /// <summary>New Siege run.</summary>
        public const string NewSiege = "New Siege run";
        /// <summary>The line under New Siege run.</summary>
        public const string NewSiegeLine = "Endless waves. Build with credits, pick rewards.";
        /// <summary>Sandbox.</summary>
        public const string Sandbox = "Sandbox";
        /// <summary>The line under Sandbox.</summary>
        public const string SandboxLine = "Build freely. Stage any attack.";
        /// <summary>The seed field's label.</summary>
        public const string Board = "Board";
        /// <summary>The seed field's placeholder while no seed is typed.</summary>
        public const string Random = "Random";
        /// <summary>Load castle.</summary>
        public const string LoadCastle = "Load castle";
        /// <summary>Under Load castle, and in its list, when there is no saved castle.</summary>
        public const string NoSavedCastles = "No saved castles";
        /// <summary>The castle list's hint when opened from Title.</summary>
        public const string LoadCastleHint = "Opens the castle in Sandbox, on the board it was built on";
        /// <summary>Settings (story 062).</summary>
        public const string Settings = "Settings";
        /// <summary>Controls (story 063).</summary>
        public const string Controls = "Controls";
        /// <summary>Units (story 066).</summary>
        public const string Units = "Units";
        /// <summary>Quit.</summary>
        public const string Quit = "Quit";

        /// <summary>Keycap of Resume.</summary>
        public const string ResumeKey = "Esc";
        /// <summary>Keycap of Continue run.</summary>
        public const string ContinueKey = "Enter";
        /// <summary>Keycap of New Siege run.</summary>
        public const string NewSiegeKey = "N";
        /// <summary>Keycap of Sandbox.</summary>
        public const string SandboxKey = "B";
        /// <summary>Keycap of Load castle.</summary>
        public const string LoadCastleKey = "Ctrl+O";
        /// <summary>Keycap of Settings.</summary>
        public const string SettingsKey = "S";
        /// <summary>Keycap of Controls.</summary>
        public const string ControlsKey = "H";
        /// <summary>Keycap of Units.</summary>
        public const string UnitsKey = "U";
        /// <summary>Keycap of Quit.</summary>
        public const string QuitKey = "Q";

        /// <summary>The new-board confirm when a Siege run would be lost.</summary>
        public const string RunLostFormat = "Start a new run? Your run at wave {0} will be lost.";
        /// <summary>The new-board confirm when an unsaved castle would be lost.</summary>
        public const string CastleUnsaved = "Start an empty board? This castle is not saved. Ctrl+S saves it first.";
        /// <summary>The confirm's Start button.</summary>
        public const string Start = "Start";
        /// <summary>The confirm's Cancel button.</summary>
        public const string Cancel = "Cancel";
        /// <summary>Keycap of Start.</summary>
        public const string StartKey = "Enter";
        /// <summary>Keycap of Cancel.</summary>
        public const string CancelKey = "Esc";

        /// <summary>"Continue run · wave {n}".</summary>
        public static string Continue(int wave) =>
            string.Format(CultureInfo.InvariantCulture, ContinueFormat, wave.ToString(CultureInfo.InvariantCulture));

        /// <summary>"Start a new run? Your run at wave {n} will be lost."</summary>
        public static string RunLost(int wave) =>
            string.Format(CultureInfo.InvariantCulture, RunLostFormat, wave.ToString(CultureInfo.InvariantCulture));
    }
}
