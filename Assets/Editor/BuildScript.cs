using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CastleArchitect.EditorTools
{
    /// <summary>
    /// Batch-mode player builds. Run through tools/ci/build-windows.ps1, which launches the editor hidden:
    /// <c>Unity.exe -batchmode -quit -projectPath . -executeMethod CastleArchitect.EditorTools.BuildScript.BuildWindows -buildOutput Builds/Windows/CastleArchitect.exe</c>.
    /// The editor exits 0 when the build succeeds and 1 when it fails.
    /// </summary>
    public static class BuildScript
    {
        /// <summary>The player path used when the command line names none, relative to the project folder.</summary>
        public const string DefaultWindowsOutput = "Builds/Windows/CastleArchitect.exe";

        private const string OutputArgument = "-buildOutput";
        private const string DevelopmentArgument = "-developmentBuild";

        /// <summary>
        /// Builds a 64-bit Windows player of every scene enabled in Build Settings.
        /// Reads <c>-buildOutput &lt;path&gt;</c> (default <see cref="DefaultWindowsOutput"/>) and the
        /// <c>-developmentBuild</c> flag from the command line.
        /// </summary>
        public static void BuildWindows()
        {
            string[] args = Environment.GetCommandLineArgs();
            string output = ReadArgument(args, OutputArgument) ?? DefaultWindowsOutput;
            bool development = args.Contains(DevelopmentArgument);

            BuildReport report = Build(BuildTarget.StandaloneWindows64, output, development);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Builds the enabled Build Settings scenes for <paramref name="target"/> and logs a one-line summary.</summary>
        /// <exception cref="InvalidOperationException">Build Settings has no enabled scene.</exception>
        public static BuildReport Build(BuildTarget target, string outputPath, bool development)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("Build Settings has no enabled scene: nothing to build.");

            string fullPath = Path.GetFullPath(outputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = fullPath,
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = development ? BuildOptions.Development : BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[BuildScript] {summary.result}: {target} -> {fullPath} | {scenes.Length} scene(s), " +
                      $"{summary.totalSize / (1024f * 1024f):F1} MB, {summary.totalErrors} error(s), " +
                      $"{summary.totalWarnings} warning(s), {summary.totalTime.TotalSeconds:F0} s");
            return report;
        }

        /// <summary>Returns the value after <paramref name="name"/> in <paramref name="args"/>, or null when it is absent.</summary>
        public static string ReadArgument(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
