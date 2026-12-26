using System;
using System.Collections.Generic;
using CastleArchitect.Mode;

namespace CastleArchitect.UI
{
    /// <summary>
    /// What the command line says about hints (story 064). A staged launch (captures, checks, demos) neither uses up the
    /// player's first-run hints nor loses its Enter to one.
    /// </summary>
    public readonly struct HintLaunch
    {
        /// <summary><c>--hint &lt;id&gt;</c>: show that one hint and write nothing.</summary>
        public const string ForceArgument = "--hint";

        /// <summary><c>--hints</c>: hints run as for a player, also in a staged launch.</summary>
        public const string NaturalArgument = "--hints";

        private const string GameArgumentPrefix = "--"; // Unity's own arguments start with one dash

        /// <summary>Whether hints show as for a player.</summary>
        public readonly bool Natural;

        /// <summary>The id of <c>--hint</c>, or null.</summary>
        public readonly string ForcedId;

        private HintLaunch(bool natural, string forcedId)
        {
            Natural = natural;
            ForcedId = forcedId;
        }

        /// <summary>
        /// Read the command line. Hints run unless a game argument other than <c>--mode</c>, <c>--seed</c>, <c>--hint</c>
        /// and <c>--hints</c> is there; <c>--hints</c> turns them on regardless.
        /// </summary>
        public static HintLaunch Parse(IReadOnlyList<string> args)
        {
            bool staged = false, asked = false;
            string forced = null;
            for (int i = 0; i < args.Count; i++)
            {
                string arg = args[i];
                if (arg == NaturalArgument) asked = true;
                else if (arg == ForceArgument)
                {
                    if (i + 1 < args.Count) forced = args[++i];
                }
                else if (arg != RunSettings.ModeArgument && arg != RunSettings.SeedArgument &&
                         arg.StartsWith(GameArgumentPrefix, StringComparison.Ordinal))
                    staged = true;
            }
            return new HintLaunch(asked || !staged, forced);
        }
    }
}
