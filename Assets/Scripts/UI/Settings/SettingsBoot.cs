using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Builds the game's settings store and applier before the first scene loads (story 059): reads the defaults from
    /// <c>Resources/SettingsDefaults</c> and the player's file from <c>Application.persistentDataPath</c>, applies the UI
    /// settings at once and the camera and lighting settings on every scene load. The Settings screen (story 062) and the
    /// hints (064) reach the store through <see cref="Store"/>; everything else takes the store by injection.
    /// </summary>
    public static class SettingsBoot
    {
        /// <summary>The Resources path of the defaults file (<c>Assets/Data/UI/Resources/SettingsDefaults.json</c>).</summary>
        public const string DefaultsResource = "SettingsDefaults";

        /// <summary>
        /// The game's settings, or null before the first launch or when the defaults file is missing. In the editor with
        /// domain reload off, the last play session's store stays here until the next one replaces it.
        /// </summary>
        public static SettingsStore Store { get; private set; }

        /// <summary>The game's settings applier, or null when <see cref="Store"/> is.</summary>
        public static SettingsApplier Applier { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Applier?.Dispose();
            Store = null;
            Applier = null;

            var asset = Resources.Load<TextAsset>(DefaultsResource);
            if (asset == null)
            {
                Debug.LogError("Settings: Resources/" + DefaultsResource + " was not found; settings are not applied.");
                return;
            }
            SettingsDefaults defaults = SettingsDefaults.Parse(asset.text);
            Action<string> warn = line => Debug.LogWarning("Settings: " + line);
            Store = new SettingsStore(defaults, new FileSettingsStorage(Folder(Environment.GetCommandLineArgs())), warn);
            Debug.Log(Store.LoadedFromFile
                ? "Settings: read " + Store.Location + "."
                : "Settings: no settings file at " + Store.Location + "; using the defaults.");
            SettingsLaunchOverrides overrides = SettingsLaunchOverrides.Parse(Environment.GetCommandLineArgs(), defaults, warn);
            Applier = new SettingsApplier(Store, overrides, line => Debug.Log(line));
            Applier.ApplyUi();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>
        /// The folder of the settings file: <c>--settings-folder &lt;dir&gt;</c> when given (captures and restart checks, story
        /// 062, so they never touch the player's own file), else <c>Application.persistentDataPath</c>.
        /// </summary>
        public static string Folder(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == SettingsFolderArgument && !string.IsNullOrEmpty(args[i + 1])) return args[i + 1];
            return Application.persistentDataPath;
        }

        /// <summary>The launch argument that moves the settings file to another folder.</summary>
        public const string SettingsFolderArgument = "--settings-folder";

        // After the scene's Awake and before its Start, so the lighting controller starts with the player's AO.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Applier?.ApplyScene();
    }
}
