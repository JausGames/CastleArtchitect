using System;
using System.Collections.Generic;
using System.Globalization;
using CastleArchitect.Mode;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// What a board started from Title carries into the reloaded play scene (story 061): the button pressed, the
    /// camera view at that moment (the turntable), and the castle file Load castle chose. Read once by the next
    /// <see cref="FrontEndRoot"/>, which plays the Title → play transition from it.
    /// </summary>
    public sealed class TitleArrival
    {
        /// <summary>The button that started the board.</summary>
        public TitleEntry Pressed;
        /// <summary>The mode the board was started in.</summary>
        public GameMode Mode;
        /// <summary>The camera's (yaw, pitch, distance) when the button was pressed.</summary>
        public Vector3 CameraView;
        /// <summary>Whether <see cref="CameraView"/> was read (the old scene had an orbit camera).</summary>
        public bool HasCameraView;
        /// <summary>The castle file to load once the board stands (Load castle), or null.</summary>
        public string CastleFile;
    }

    /// <summary>
    /// Whether the game opens on Title, and what crosses from one play scene to the next when Title starts a board
    /// (story 061). Plain static state reset when the game starts; <see cref="OpensOnTitle"/> is pure, for the tests.
    /// </summary>
    public static class TitleLaunch
    {
        /// <summary><c>--skip-title</c>: start play at launch (tests and other stories' captures).</summary>
        public const string SkipArgument = "--skip-title";

        /// <summary><c>--front-end title</c>: open Title at launch even with other launch arguments.</summary>
        public const string FrontEndArgument = "--front-end";

        /// <summary>The <c>--front-end</c> value that forces Title.</summary>
        public const string TitleValue = "title";

        /// <summary><c>--board-delay &lt;seconds&gt;</c>: hold a board started from Title this long (the loading capture).</summary>
        public const string BoardDelayArgument = "--board-delay";

        /// <summary>
        /// Game arguments that capture, display or feed the Title itself: they keep Title at launch. Any other game argument
        /// stages a demo, a check or a run, and starts play.
        /// </summary>
        private static readonly string[] TitleNeutralArguments =
        {
            "--screenshot", "--after", "--scene", "--hide-hud", "--ui-scale", "--reduce-motion", "--ao", "--lighting-quality",
            "--ui-gallery-scale", BoardDelayArgument, "--save-root", "--title-autosave", "--title-press",
            "--title-seed", "--title-pick"
        };

        private static bool s_launchSeen;
        private static TitleArrival s_arrival;

        /// <summary>
        /// Seconds the last board took to build: from the front end's Awake to its first frame (the grid and every Start), or
        /// -1 before one was measured. Title shows the loading line at once when this is over the threshold.
        /// </summary>
        public static float LastBoardBuildSeconds { get; set; } = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_launchSeen = false;
            s_arrival = null;
            LastBoardBuildSeconds = -1f;
        }

        /// <summary>
        /// True the first time it is called in a run of the game (the launch scene), false afterwards (a scene reloaded by
        /// a new run, Retry, or Title itself).
        /// </summary>
        public static bool TakeLaunch()
        {
            bool first = !s_launchSeen;
            s_launchSeen = true;
            return first;
        }

        /// <summary>Hand <paramref name="arrival"/> to the next play scene.</summary>
        public static void SetArrival(TitleArrival arrival) => s_arrival = arrival;

        /// <summary>Take the arrival handed over by the last Title, or null; it is read once.</summary>
        public static TitleArrival TakeArrival()
        {
            TitleArrival arrival = s_arrival;
            s_arrival = null;
            return arrival;
        }

        /// <summary>
        /// Whether a launch with <paramref name="args"/> opens on Title: yes for a plain launch and for capture or display
        /// arguments only; no with <c>--skip-title</c> or any game argument that stages something (a demo, a check,
        /// <c>--mode</c>, <c>--seed</c>, <c>--front-end paused</c>); <c>--front-end title</c> forces it.
        /// </summary>
        /// <param name="args">The command line, as <see cref="Environment.GetCommandLineArgs"/> gives it (the program first).</param>
        public static bool OpensOnTitle(IReadOnlyList<string> args)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            bool staged = false;
            for (int i = 1; i < args.Count; i++)
            {
                string arg = args[i];
                if (arg == SkipArgument) return false;
                if (arg == FrontEndArgument)
                {
                    string value = i + 1 < args.Count ? args[i + 1] : null;
                    if (value == TitleValue) return true;
                    staged = true;
                    continue;
                }
                if (arg == null || !arg.StartsWith("--", StringComparison.Ordinal)) continue;
                if (Array.IndexOf(TitleNeutralArguments, arg) < 0) staged = true;
            }
            return !staged;
        }

        /// <summary>The <c>--board-delay</c> seconds, or 0.</summary>
        public static float BoardDelay(IReadOnlyList<string> args)
        {
            for (int i = 0; i < args.Count - 1; i++)
                if (args[i] == BoardDelayArgument &&
                    float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds))
                    return Mathf.Max(0f, seconds);
            return 0f;
        }
    }
}
