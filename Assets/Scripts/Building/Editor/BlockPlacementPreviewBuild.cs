using System;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.View;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleArchitect.Building.Editor
{
    /// <summary>Creates a playable block-placement preview through Unity Editor APIs.</summary>
    public static class BlockPlacementPreviewBuild
    {
        private const string ScenePath = "Assets/Scripts/Building/BlockPlacementPreview.unity";
        private const string PalettePath = "Assets/Scripts/Building/PreviewBlockPalette.asset";
        private const string MaterialDirectory = "Assets/Scripts/Building/";
        private const string PlayerPath = "Builds/BlockPlacementPreview/BlockPlacementPreview.exe";
        private const string PlacementReasonsPath = "Assets/Data/Building/PlacementReasons.json";
        private const string BuildToolsPath = "Assets/Data/Building/BuildTools.json";

        /// <summary>Create the preview scene and saved palette/material assets without editing scene YAML.</summary>
        [MenuItem("Castle Architect/Building/Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Grid/GridGround.mat");
            Material lines = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Grid/GridLines.mat");
            if (ground == null || lines == null)
                throw new InvalidOperationException("Story 001 grid materials are required for the placement preview.");

            Shader blockShader = Shader.Find("Universal Render Pipeline/Lit");
            if (blockShader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
            BlockPalette palette = EnsurePalette(blockShader);
            AssetDatabase.SaveAssets();

            var gridObject = new GameObject("Castle Ground");
            GridRenderer gridRenderer = gridObject.AddComponent<GridRenderer>();
            gridRenderer.SetMaterials(ground, lines);

            var cameraObject = new GameObject("Orbit Camera") { tag = "MainCamera" };
            var view = cameraObject.AddComponent<UnityEngine.Camera>();
            view.orthographic = false;
            view.fieldOfView = 42f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.61f, 0.69f, 0.72f);
            var orbit = cameraObject.AddComponent<OrbitCamera>();
            orbit.SetTarget(gridObject.transform);
            orbit.SetView(28f, 62f, 25f);

            var lightObject = new GameObject("Sun");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.91f, 0.82f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.55f;
            RenderSettings.ambientSkyColor = new Color(0.65f, 0.68f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.48f, 0.53f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.29f, 0.32f);
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var controllerObject = new GameObject("Block Placement");
            var controller = controllerObject.AddComponent<BlockPlacementController>();
            AssetDatabase.ImportAsset(PlacementReasonsPath);
            var reasons = AssetDatabase.LoadAssetAtPath<TextAsset>(PlacementReasonsPath);
            if (reasons == null) throw new InvalidOperationException("Missing placement reasons: " + PlacementReasonsPath);
            AssetDatabase.ImportAsset(BuildToolsPath);
            var buildTools = AssetDatabase.LoadAssetAtPath<TextAsset>(BuildToolsPath);
            if (buildTools == null) throw new InvalidOperationException("Missing build tools data: " + BuildToolsPath);
            // Story 034: the castle is a VertexCastleState (created by the controller) drawn by a DualCastleView.
            var castleView = new GameObject("Dual Castle").AddComponent<CastleArchitect.DualGrid.DualCastleView>();
            // Story 042: the authored wall pieces; kept here so regenerating the scene does not lose them.
            const string WallModulesPath = "Assets/Data/DualModules/WallModules.asset";
            var wallModules = AssetDatabase.LoadAssetAtPath<CastleArchitect.DualGrid.DualWallModuleSet>(WallModulesPath);
            if (wallModules == null) throw new InvalidOperationException("Missing wall module set: " + WallModulesPath);
            var castleViewSerialized = new SerializedObject(castleView);
            castleViewSerialized.FindProperty("_wallModules").objectReferenceValue = wallModules;
            castleViewSerialized.ApplyModifiedPropertiesWithoutUndo();
            controller.Configure(gridRenderer, palette, view, true, reasons, buildTools, castleView);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save placement preview scene: " + ScenePath);
            Debug.Log("Block placement preview scene saved: " + ScenePath);
        }

        private static BlockPalette EnsurePalette(Shader shader)
        {
            BlockPalette palette = AssetDatabase.LoadAssetAtPath<BlockPalette>(PalettePath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<BlockPalette>();
                AssetDatabase.CreateAsset(palette, PalettePath);
            }
            // Story 003c: one building type plus the keep. The wall material is reused for the building block.
            palette.SetDefinitions(new[]
            {
                new BlockDefinition(CastleLayouts.Building, "Building", false,
                    EnsureMaterial(MaterialDirectory + "WallPreview.mat", shader, new Color(0.66f, 0.68f, 0.65f))),
                new BlockDefinition(CastleLayouts.Keep, "Keep", true,
                    EnsureMaterial(MaterialDirectory + "KeepPreview.mat", shader, new Color(0.85f, 0.72f, 0.39f)))
            });
            EditorUtility.SetDirty(palette);
            return palette;
        }

        private static Material EnsureMaterial(string path, Shader shader, Color color)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Create the scene and build its Windows player for visual evidence.</summary>
        [MenuItem("Castle Architect/Building/Build Preview Player")]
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
                throw new InvalidOperationException("Placement preview build failed: " + report.summary.result);
            Debug.Log("Block placement preview player built: " + PlayerPath);
        }
    }

    /// <summary>Type ids of the preview palette.</summary>
    internal static class CastleLayouts
    {
        /// <summary>The single building type id used by the preview palette.</summary>
        public const string Building = "building";
        /// <summary>The keep type id used by the preview palette.</summary>
        public const string Keep = "keep";
    }
}
