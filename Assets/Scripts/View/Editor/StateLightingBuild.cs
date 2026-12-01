using System;
using CastleArchitect.Grid;
using CastleArchitect.TileSolver.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CastleArchitect.View.Editor
{
    /// <summary>
    /// Editor helpers for the per-state lighting (story 009): sets up the URP renderer (SSAO feature, soft shadows),
    /// adds the <see cref="StateLightingController"/> to a scene, and builds the gallery player.
    /// </summary>
    public static class StateLightingBuild
    {
        private const string DataPath = "Assets/Data/Lighting/LightingProfiles.json";
        private const string RendererPath = "Assets/Settings/URP-Renderer.asset";
        private const string PipelinePath = "Assets/Settings/URP-Pipeline.asset";
        private const string GalleryScenePath = "Assets/Scripts/TileSolver/BuildingGallery.unity";
        private const string GalleryPlayerPath = "Builds/BuildingGallery/BuildingGallery.exe";

        /// <summary>
        /// Make the URP renderer ready: soft shadows on in the pipeline asset, and one SSAO renderer feature whose
        /// strength comes from the lighting data file (its settings are internal to URP, so they are set here once).
        /// </summary>
        [MenuItem("Castle Architect/Lighting/Configure Renderer")]
        public static void ConfigureRenderer()
        {
            AssetDatabase.ImportAsset(DataPath);
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            if (data == null) throw new InvalidOperationException("Missing lighting data: " + DataPath);
            LightingProfileSet profiles = LightingProfileSet.Parse(data.text);

            var pipeline = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(PipelinePath);
            if (pipeline == null) throw new InvalidOperationException("Missing URP pipeline asset: " + PipelinePath);
            var pipelineObject = new SerializedObject(pipeline);
            SerializedProperty soft = pipelineObject.FindProperty("m_SoftShadowsSupported");
            if (soft == null) throw new InvalidOperationException("URP pipeline asset has no m_SoftShadowsSupported.");
            soft.boolValue = true;
            pipelineObject.ApplyModifiedPropertiesWithoutUndo();

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null) throw new InvalidOperationException("Missing URP renderer asset: " + RendererPath);
            ScreenSpaceAmbientOcclusion ssao = null;
            foreach (ScriptableRendererFeature feature in rendererData.rendererFeatures)
                if (feature is ScreenSpaceAmbientOcclusion existing) ssao = existing;
            if (ssao == null)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ssao, rendererData);
                var rendererObject = new SerializedObject(rendererData);
                SerializedProperty features = rendererObject.FindProperty("m_RendererFeatures");
                SerializedProperty map = rendererObject.FindProperty("m_RendererFeatureMap");
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId))
                    throw new InvalidOperationException("Could not get the SSAO feature file id.");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                rendererObject.ApplyModifiedPropertiesWithoutUndo();
            }
            var ssaoObject = new SerializedObject(ssao);
            ssaoObject.FindProperty("m_Settings.Intensity").floatValue = profiles.SsaoIntensity;
            ssaoObject.FindProperty("m_Settings.Radius").floatValue = profiles.SsaoRadius;
            ssaoObject.FindProperty("m_Settings.DirectLightingStrength").floatValue = profiles.SsaoDirectLightingStrength;
            ssaoObject.ApplyModifiedPropertiesWithoutUndo();
            ssao.SetActive(true);
            EnsureExemptFeature(rendererData);
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(ssao);
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            Debug.Log("Lighting renderer configured: soft shadows on, SSAO feature present.");
        }

        // The RenderObjects feature that redraws the grade-exempt layer after post-processing (story 009a). Created
        // off; the controller switches it on for states with grade_exempt.
        private static void EnsureExemptFeature(UniversalRendererData rendererData)
        {
            RenderObjects pass = null;
            foreach (ScriptableRendererFeature feature in rendererData.rendererFeatures)
                if (feature is RenderObjects existing && existing.name == GradeExempt.FeatureName) pass = existing;
            bool created = pass == null;
            if (created)
            {
                pass = ScriptableObject.CreateInstance<RenderObjects>();
                pass.name = GradeExempt.FeatureName;
                AssetDatabase.AddObjectToAsset(pass, rendererData);
            }
            pass.settings.Event = RenderPassEvent.AfterRenderingPostProcessing;
            pass.settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            pass.settings.filterSettings.LayerMask = GradeExempt.Mask;
            if (created)
            {
                var rendererObject = new SerializedObject(rendererData);
                SerializedProperty features = rendererObject.FindProperty("m_RendererFeatures");
                SerializedProperty map = rendererObject.FindProperty("m_RendererFeatureMap");
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(pass, out string _, out long localId))
                    throw new InvalidOperationException("Could not get the exempt feature file id.");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = pass;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                rendererObject.ApplyModifiedPropertiesWithoutUndo();
                pass.SetActive(false);
            }
            EditorUtility.SetDirty(pass);
        }

        /// <summary>
        /// Add (or reuse) the state lighting controller in the open scene and start it in <paramref name="initialState"/>.
        /// Safe to call twice: the second call only changes the initial state.
        /// </summary>
        public static StateLightingController AddController(string initialState)
        {
            ConfigureRenderer();
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            var sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            UnityEngine.Camera view = UnityEngine.Camera.main;
            var grid = UnityEngine.Object.FindFirstObjectByType<GridRenderer>();
            if (sun == null || view == null)
                throw new InvalidOperationException("Lighting needs a sun light and a main camera in the scene.");
            var controller = UnityEngine.Object.FindFirstObjectByType<StateLightingController>();
            if (controller == null) controller = new GameObject("State Lighting").AddComponent<StateLightingController>();
            controller.Configure(data, sun, view, grid, rendererData, initialState);
            if (!controller.HasState(initialState))
                throw new InvalidOperationException("Unknown lighting state: " + initialState);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>Create the building gallery scene (Menu state) and build a Windows player of it for screenshots.</summary>
        [MenuItem("Castle Architect/Lighting/Build Gallery Player")]
        public static void BuildGalleryPlayer()
        {
            Building.Editor.BlockPlacementPreviewBuild.CreatePreviewScene();
            TileSolverPreviewBuild.CreatePreviewScene();
            TileSolverPreviewBuild.CreateBuildingGallery();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { GalleryScenePath },
                locationPathName = GalleryPlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Gallery player build failed: " + report.summary.result);
            Debug.Log("Gallery player built: " + GalleryPlayerPath);
        }
    }
}
