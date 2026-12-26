using System;
using CastleArchitect.Building;
using CastleArchitect.Building.Editor;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleArchitect.Siege.Editor
{
    /// <summary>Creates and builds the Siege preview scene (Story 005): placement preview plus phases, waves and HUD.</summary>
    public static class SiegePreviewBuild
    {
        private const string ScenePath = "Assets/Scripts/Siege/SiegePreview.unity";
        private const string WaveDataPath = "Assets/Data/Waves/WaveData.json";
        private const string LookDataPath = "Assets/Data/Siege/SiegeLookData.json";
        private const string EconomyDataPath = "Assets/Data/Siege/EconomyData.json"; // story 080
        private const string RewardDataPath = "Assets/Data/Siege/RewardData.json"; // story 083
        // Art bible 4.1 hexes (CastleVisualStyle.Palette is internal to the game assembly).
        private const string SiegeIndigoHex = "#2E3A8F";
        private const string EmberGoldHex = "#FFB43C";
        private const float ShotEmissionIntensity = 1f; // above ~1.5 bloom and tonemapping clip the gold to white
        private const float MatteSmoothness = 0.08f;
        private const string TowerDataPath = "Assets/Data/Towers/TowerData.json";
        private const string ShotMaterialPath = "Assets/Scripts/Siege/TowerShotPreview.mat";
        private const string WalkerMaterialPath = "Assets/Scripts/Siege/WalkerPreview.mat";
        internal const string DecorMaterialPath = "Assets/Scripts/Siege/DecorMatte.mat";
        internal const string DecorGlowMaterialPath = "Assets/Scripts/Siege/DecorGlow.mat";
        private const string PlayerPath = "Builds/SiegePreview/SiegePreview.exe";

        /// <summary>Build the placement preview scene, add the siege objects, and save it as the Siege preview.</summary>
        [MenuItem("Castle Architect/Siege/Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            // Reuses the placement preview's grid, camera, light, palette and materials, then saves under a new path.
            BlockPlacementPreviewBuild.CreatePreviewScene();

            var placement = UnityEngine.Object.FindFirstObjectByType<BlockPlacementController>();
            var grid = UnityEngine.Object.FindFirstObjectByType<GridRenderer>();
            var sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            UnityEngine.Camera view = UnityEngine.Camera.main;

            AssetDatabase.ImportAsset(WaveDataPath);
            var waveData = AssetDatabase.LoadAssetAtPath<TextAsset>(WaveDataPath);
            if (waveData == null) throw new InvalidOperationException("Missing wave data: " + WaveDataPath);

            var siege = new GameObject("Siege");
            var director = siege.AddComponent<SiegeDirector>();
            AssetDatabase.ImportAsset(LookDataPath);
            var lookData = AssetDatabase.LoadAssetAtPath<TextAsset>(LookDataPath);
            if (lookData == null) throw new InvalidOperationException("Missing siege look data: " + LookDataPath);
            AssetDatabase.ImportAsset(EconomyDataPath);
            var economyData = AssetDatabase.LoadAssetAtPath<TextAsset>(EconomyDataPath);
            if (economyData == null) throw new InvalidOperationException("Missing economy data: " + EconomyDataPath);
            AssetDatabase.ImportAsset(RewardDataPath);
            var rewardData = AssetDatabase.LoadAssetAtPath<TextAsset>(RewardDataPath);
            if (rewardData == null) throw new InvalidOperationException("Missing reward data: " + RewardDataPath);
            // Story 076: the unit models; without the set (UnitModelImporter not run) every unit keeps its placeholder look.
            var unitModels = AssetDatabase.LoadAssetAtPath<UnitModelSet>(UnitModelImporter.SetPath);
            if (unitModels == null) Debug.LogWarning("No unit models at " + UnitModelImporter.SetPath + ": units keep their placeholder looks.");
            director.Configure(placement, grid, waveData, EnsureWalkerMaterial(), lookData,
                EnsureDecorMaterial(DecorMaterialPath, false), EnsureDecorMaterial(DecorGlowMaterialPath, true), economyData, rewardData,
                unitModels);
            // One lighting authority: the data-driven controller, fed by the phase (story 009; replaces PhaseAtmosphere).
            var lighting = CastleArchitect.View.Editor.StateLightingBuild.AddController("build");
            siege.AddComponent<SiegePhaseLighting>().Configure(director, lighting);
            siege.AddComponent<HudFrame>().Configure(director);
            siege.AddComponent<HealthDamageView>().Configure(director, grid);
            siege.AddComponent<EndScreens>().Configure(director);
            // Story 060: the front end (Title, Playing, Paused), the one reader of Esc, Pause and the Quit confirm.
            siege.AddComponent<FrontEndRoot>().Configure(director);
            AssetDatabase.ImportAsset(TowerDataPath);
            var towerData = AssetDatabase.LoadAssetAtPath<TextAsset>(TowerDataPath);
            if (towerData == null) throw new InvalidOperationException("Missing tower data: " + TowerDataPath);
            siege.AddComponent<TowerFireController>().Configure(director, grid, towerData, EnsureShotMaterial());

            if (!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath))
                throw new InvalidOperationException("Could not save siege preview scene: " + ScenePath);
            EnsureInBuildSettings();
            Debug.Log("Siege preview scene saved: " + ScenePath);
        }

        // The win-screen restart reloads the active scene, which Play mode only allows for a scene in the build list.
        private static void EnsureInBuildSettings()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            foreach (EditorBuildSettingsScene scene in scenes)
                if (scene.path == ScenePath) return;
            var updated = new EditorBuildSettingsScene[scenes.Length + 1];
            Array.Copy(scenes, updated, scenes.Length);
            updated[scenes.Length] = new EditorBuildSettingsScene(ScenePath, true);
            EditorBuildSettings.scenes = updated;
        }

        private static Material EnsureWalkerMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(WalkerMaterialPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, WalkerMaterialPath);
            }
            ColorUtility.TryParseHtmlString(SiegeIndigoHex, out Color indigo);
            material.color = indigo;
            material.SetFloat("_Smoothness", MatteSmoothness); // flat Indigo, matte (art bible 5)
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        /// <summary>Create or refresh the two decor material assets (story 030).</summary>
        [MenuItem("Castle Architect/Siege/Create Decor Materials")]
        public static void CreateDecorMaterials()
        {
            EnsureDecorMaterial(DecorMaterialPath, false);
            EnsureDecorMaterial(DecorGlowMaterialPath, true);
        }

        // Matte URP Lit with GPU instancing ticked on the asset, so a player build keeps the instancing shader variants. The glow
        // one is Ember Gold, emission only.
        private static Material EnsureDecorMaterial(string path, bool glow)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.enableInstancing = true;
            material.SetFloat("_Smoothness", MatteSmoothness);
            material.SetFloat("_Metallic", 0f);
            if (glow)
            {
                ColorUtility.TryParseHtmlString(EmberGoldHex, out Color gold);
                material.color = Color.black; // emission only: the sun on top of it would clip the gold to white
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", gold.linear * ShotEmissionIntensity); // an HDR property: not converted for us
            }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        // Ember Gold with emission (kept near 1 so the hue survives) so the shot reads against the ground and the indigo walkers (art bible 4.3).
        private static Material EnsureShotMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ShotMaterialPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, ShotMaterialPath);
            }
            ColorUtility.TryParseHtmlString(EmberGoldHex, out Color glow);
            material.color = glow;
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", glow * ShotEmissionIntensity);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        /// <summary>Create the scene and build a Windows player of it for screenshots.</summary>
        [MenuItem("Castle Architect/Siege/Build Preview Player")]
        public static void BuildPreviewPlayer()
        {
            CreatePreviewScene();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Siege preview build failed: " + report.summary.result);
            Debug.Log("Siege preview player built: " + PlayerPath);
        }
    }
}
