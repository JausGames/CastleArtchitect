using System;
using System.Collections.Generic;
using System.Globalization;

namespace CastleArchitect.Mode
{
    /// <summary>
    /// What a run is (story 070): its <see cref="GameMode"/> and the seed of its board. Built once at startup from the
    /// launch arguments by <see cref="Parse"/> and handed to the systems that differ by mode; they read this object, never
    /// the command line. Immutable, and not a singleton: whoever builds it passes it on.
    /// </summary>
    public sealed class RunSettings
    {
        /// <summary><c>--mode siege|sandbox</c>: the game mode. Missing or unknown: <see cref="GameMode.Siege"/>.</summary>
        public const string ModeArgument = "--mode";

        /// <summary><c>--seed &lt;n&gt;</c>: the board seed, a whole number. Missing or not a number: a random seed.</summary>
        public const string SeedArgument = "--seed";

        /// <summary>Game launch arguments start with two dashes; Unity's own (<c>-logFile</c>, <c>-screen-width</c>) with one.</summary>
        private const string GameArgumentPrefix = "--";

        /// <summary>
        /// Game arguments that only capture or hide what is on screen (<c>ScreenshotOnArg</c>, <c>--hide-hud</c>). They
        /// stage nothing on the board, so they do not keep the scene seed.
        /// </summary>
        private static readonly string[] CaptureArguments = { "--screenshot", "--after", "--scene", "--hide-hud" };

        /// <summary>The game mode of this run.</summary>
        public GameMode Mode { get; }

        /// <summary>The board seed (<c>GridSettings.Seed</c>) of this run.</summary>
        public int Seed { get; }

        /// <summary>Where <see cref="Seed"/> came from.</summary>
        public SeedSource Source { get; }

        /// <summary>Whether the player typed the seed. A typed seed always builds the same board.</summary>
        public bool SeedTyped => Source == SeedSource.Typed;

        /// <summary>Make run settings directly, for example in a test or from the menu later.</summary>
        public RunSettings(GameMode mode, int seed, SeedSource source)
        {
            Mode = mode;
            Seed = seed;
            Source = source;
        }

        /// <summary>
        /// Read the run settings from launch arguments. <c>--mode</c> picks the mode; <c>--seed</c> picks the seed. With no
        /// usable seed the run gets <paramref name="randomSeed"/>, except when another game argument (one starting with
        /// <c>--</c>, such as <c>--siege-demo</c> or <c>--lighting-castle</c>) stages a demo or validation: that keeps
        /// <paramref name="sceneSeed"/>, the board the stage was laid out on. The capture arguments (<c>--screenshot</c>,
        /// <c>--after</c>, <c>--scene</c>, <c>--hide-hud</c>) stage nothing and do not count. Every fallback is reported to
        /// <paramref name="warn"/> with its reason.
        /// </summary>
        /// <param name="args">The command line, as <see cref="Environment.GetCommandLineArgs"/> gives it (the program first).</param>
        /// <param name="sceneSeed">The seed the scene's grid was authored with.</param>
        /// <param name="randomSeed">Gives a new random seed; called only when one is needed.</param>
        /// <param name="warn">Receives one line for each argument that could not be used; may be null.</param>
        public static RunSettings Parse(IReadOnlyList<string> args, int sceneSeed, Func<int> randomSeed, Action<string> warn)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (randomSeed == null) throw new ArgumentNullException(nameof(randomSeed));

            GameMode mode = GameMode.Siege;
            int? typedSeed = null;
            bool staged = false;
            for (int i = 0; i < args.Count; i++)
            {
                string arg = args[i];
                if (arg == ModeArgument || arg == SeedArgument)
                {
                    string value = i + 1 < args.Count ? args[i + 1] : null;
                    if (value != null && !value.StartsWith(GameArgumentPrefix, StringComparison.Ordinal)) i++;
                    else value = null;
                    if (arg == ModeArgument) mode = ParseMode(value, warn);
                    else typedSeed = ParseSeed(value, warn) ?? typedSeed;
                }
                else if (arg != null && arg.StartsWith(GameArgumentPrefix, StringComparison.Ordinal) &&
                         Array.IndexOf(CaptureArguments, arg) < 0)
                {
                    staged = true;
                }
            }

            if (typedSeed.HasValue) return new RunSettings(mode, typedSeed.Value, SeedSource.Typed);
            if (staged) return new RunSettings(mode, sceneSeed, SeedSource.Scene);
            return new RunSettings(mode, randomSeed(), SeedSource.Random);
        }

        /// <summary>A new random non-negative seed, different on every call (not tied to the clock).</summary>
        public static int NewRandomSeed() => Guid.NewGuid().GetHashCode() & int.MaxValue;

        /// <summary>One line for the log and, later, the HUD: for example <c>Run: Siege, seed 1234 (typed)</c>.</summary>
        public string Describe() =>
            "Run: " + Mode + ", seed " + Seed.ToString(CultureInfo.InvariantCulture) + " (" + SourceWord(Source) + ")";

        private static string SourceWord(SeedSource source)
        {
            switch (source)
            {
                case SeedSource.Typed: return "typed";
                case SeedSource.Scene: return "scene seed, kept for a staged launch";
                default: return "random";
            }
        }

        private static GameMode ParseMode(string value, Action<string> warn)
        {
            if (string.Equals(value, "siege", StringComparison.OrdinalIgnoreCase)) return GameMode.Siege;
            if (string.Equals(value, "sandbox", StringComparison.OrdinalIgnoreCase)) return GameMode.Sandbox;
            warn?.Invoke(value == null
                ? ModeArgument + " has no value (expected siege or sandbox); starting in Siege."
                : ModeArgument + " '" + value + "' is not a mode (expected siege or sandbox); starting in Siege.");
            return GameMode.Siege;
        }

        private static int? ParseSeed(string value, Action<string> warn)
        {
            if (value != null && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
                return seed;
            warn?.Invoke(value == null
                ? SeedArgument + " has no value (expected a whole number); ignoring it."
                : SeedArgument + " '" + value + "' is not a whole number; ignoring it.");
            return null;
        }
    }
}
