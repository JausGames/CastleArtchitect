using System;
using System.Globalization;
using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>
    /// Launch arguments for run-and-observe and frame-time capture of the per-state lighting:
    /// <c>--lighting-state build|test|review|menu|win|lose</c> locks a state, <c>--hide-hud</c> hides every IMGUI panel,
    /// <c>--lighting-quality per_state|full|constrained</c> overrides the data file's quality,
    /// <c>--lighting-castle</c> stages a demo castle, and <c>--lighting-bench SECONDS --lighting-bench-out PATH</c>
    /// records the average frame time of each state.
    /// </summary>
    public static class LightingLaunchOptions
    {
        /// <summary>The value after <paramref name="name"/> on the command line, or null.</summary>
        public static string Value(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        /// <summary>Whether the flag is on the command line.</summary>
        public static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        /// <summary>Apply every lighting launch argument to a controller. Does nothing when none is present.</summary>
        public static void Apply(StateLightingController controller)
        {
            string quality = Value("--lighting-quality");
            if (quality != null) controller.SetQuality(LightingProfileSet.ParseQuality(quality));
            string state = Value("--lighting-state");
            if (state != null) controller.ForceState(state, true);
            if (Has("--hide-hud")) controller.gameObject.AddComponent<LightingHudHider>();
            string camera = Value("--lighting-camera");
            if (camera != null) controller.gameObject.AddComponent<LightingCameraOverride>().Argument = camera;
            if (Has("--lighting-castle")) controller.gameObject.AddComponent<LightingDemoCastle>();
            if (float.TryParse(Value("--lighting-bench"), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out float seconds) && seconds > 0f)
            {
                var recorder = controller.gameObject.AddComponent<LightingFrameTimeRecorder>();
                recorder.Begin(controller, seconds, Value("--lighting-bench-out"));
            }
        }
    }
}
