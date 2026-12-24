using CastleArchitect.Mode;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Every player-facing string of the Quit confirm (story 060; UX spec <c>front-end-screens.md</c>, "Strings" and
    /// "States &amp; Variants"). Kept in one class per surface until a localization system exists.
    /// </summary>
    public static class QuitConfirmStrings
    {
        /// <summary>The question.</summary>
        public const string Title = "Quit Castle Architect?";
        /// <summary>Siege, Build or Review, with the autosave (story 086).</summary>
        public const string SiegeSaved = "Your run is saved. Continue picks up right here.";
        /// <summary>Siege, during a wave, with the autosave (story 086).</summary>
        public const string SiegeMidWave = "Your run is saved at the start of each wave. Continue will restart this wave.";
        /// <summary>Sandbox, and Siege until the autosave exists.</summary>
        public const string NotSaved = "This castle is not saved automatically. Ctrl+S saves it first.";
        /// <summary>Quit button.</summary>
        public const string Quit = "Quit";
        /// <summary>Cancel button.</summary>
        public const string Cancel = "Cancel";
        /// <summary>Keycap of Quit.</summary>
        public const string QuitKey = "Q";
        /// <summary>Keycap of Cancel.</summary>
        public const string CancelKey = "Esc";

        /// <summary>
        /// The line under the question for the mode and phase. Siege's two lines need its autosave
        /// (<paramref name="runAutosaved"/>, story 086); until it exists Siege shows the Sandbox line, which is true then.
        /// </summary>
        public static string LineFor(GameMode mode, bool duringWave, bool runAutosaved)
        {
            if (mode == GameMode.Sandbox || !runAutosaved) return NotSaved;
            return duringWave ? SiegeMidWave : SiegeSaved;
        }
    }
}
