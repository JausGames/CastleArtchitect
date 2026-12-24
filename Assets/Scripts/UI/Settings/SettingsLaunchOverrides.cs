using System;
using System.Collections.Generic;
using System.Globalization;
using CastleArchitect.View;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Launch arguments that override settings for one run, for captures, and are never written to the settings file
    /// (story 059): <c>--ui-scale 100|125|150</c>, <c>--reduce-motion</c>, <c>--ao full|soft|off</c>. Immutable.
    /// </summary>
    public sealed class SettingsLaunchOverrides
    {
        /// <summary><c>--ui-scale &lt;percent&gt;</c>: one of the defaults' UI scale choices.</summary>
        public const string UiScaleArgument = "--ui-scale";

        /// <summary><c>--reduce-motion</c>: snap every UI tween (story 058's gallery argument, read everywhere since 059).</summary>
        public const string ReduceMotionArgument = "--reduce-motion";

        /// <summary><c>--ao full|soft|off</c>: ambient occlusion strength.</summary>
        public const string AmbientOcclusionArgument = "--ao";

        /// <summary>No overrides.</summary>
        public static readonly SettingsLaunchOverrides None = new SettingsLaunchOverrides(null, false, null);

        /// <summary>The UI scale in percent to use instead of the setting, or null.</summary>
        public int? UiScale { get; }

        /// <summary>True when reduce motion is forced on.</summary>
        public bool ReduceMotion { get; }

        /// <summary>The ambient occlusion to use instead of the setting, or null.</summary>
        public AmbientOcclusionStrength? AmbientOcclusion { get; }

        /// <summary>Make overrides directly, for example in a test.</summary>
        public SettingsLaunchOverrides(int? uiScale, bool reduceMotion, AmbientOcclusionStrength? ambientOcclusion)
        {
            UiScale = uiScale;
            ReduceMotion = reduceMotion;
            AmbientOcclusion = ambientOcclusion;
        }

        /// <summary>
        /// Read the overrides from the command line. A value that is missing or not allowed is ignored and reported to
        /// <paramref name="warn"/>.
        /// </summary>
        /// <param name="args">The command line, as <see cref="Environment.GetCommandLineArgs"/> gives it.</param>
        /// <param name="defaults">Gives the allowed UI scales.</param>
        /// <param name="warn">Receives one line per argument that could not be used; may be null.</param>
        public static SettingsLaunchOverrides Parse(IReadOnlyList<string> args, SettingsDefaults defaults, Action<string> warn)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (defaults == null) throw new ArgumentNullException(nameof(defaults));
            int? uiScale = null;
            bool reduceMotion = false;
            AmbientOcclusionStrength? ao = null;
            for (int i = 0; i < args.Count; i++)
            {
                string value = i + 1 < args.Count ? args[i + 1] : null;
                switch (args[i])
                {
                    case ReduceMotionArgument:
                        reduceMotion = true;
                        break;
                    case UiScaleArgument:
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) &&
                            defaults.IsUiScale(percent))
                        {
                            uiScale = percent;
                            i++;
                        }
                        else warn?.Invoke(UiScaleArgument + " needs one of " + string.Join(", ", defaults.UiScaleChoices) +
                            ", got '" + value + "'; ignored.");
                        break;
                    case AmbientOcclusionArgument:
                        if (SettingsDefaults.TryParseAmbientOcclusion(value, out AmbientOcclusionStrength strength))
                        {
                            ao = strength;
                            i++;
                        }
                        else warn?.Invoke(AmbientOcclusionArgument + " needs full, soft or off, got '" + value + "'; ignored.");
                        break;
                }
            }
            return new SettingsLaunchOverrides(uiScale, reduceMotion, ao);
        }
    }
}
