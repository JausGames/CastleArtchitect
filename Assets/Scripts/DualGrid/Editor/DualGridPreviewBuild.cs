using System;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>Creates the dual-grid sandbox scene through Unity Editor APIs (story 031).</summary>
    public static class DualGridPreviewBuild
    {
        private const string ScenePath = "Assets/Scripts/DualGrid/DualGridPreview.unity";
        private const string StoneMaterialPath = "Assets/Scripts/DualGrid/DualGridStone.mat";
        private const string HoverMaterialPath = "Assets/Scripts/DualGrid/DualGridHover.mat";
        private const string WallModulesPath = "Assets/Data/DualModules/WallModules.asset";
        private const string PlayerPath = "Builds/DualGridPreview/DualGridPreview.exe";

        /// <summary>
        /// Build and save the preview scene with the grid, camera, light, view and controller wired, plus its stone and
        /// hover materials. Callable with <c>-executeMethod CastleArchitect.DualGrid.Editor.DualGridPreviewBuild.CreatePreviewScene</c>.
        /// </summary>
        [MenuItem("Castle Architect/Dual Grid/Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Grid/GridGround.mat");
            Material lines = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Grid/GridLines.mat");
            if (ground == null || lines == null)
                throw new InvalidOperationException("Story 001 grid materials are required for the dual-grid preview.");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null) throw new InvalidOperationException("URP shaders are unavailable.");
            Material stone = EnsureMaterial(StoneMaterialPath, lit, new Color(0.66f, 0.68f, 0.65f));
            Material hover = EnsureMaterial(HoverMaterialPath, unlit, new Color(1f, 0.85f, 0.25f));
            AssetDatabase.SaveAssets();

            var gridObject = new GameObject("Castle Ground");
            GridRenderer gridRenderer = gridObject.AddComponent<GridRenderer>();
            gridRenderer.SetMaterials(ground, lines);

            var cameraObject = new GameObject("Orbit Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<UnityEngine.Camera>();
            camera.orthographic = false;
            camera.fieldOfView = 42f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.61f, 0.69f, 0.72f);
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
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.65f, 0.68f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.48f, 0.53f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.29f, 0.32f);

            var viewObject = new GameObject("Dual Grid View");
            DualGridView view = viewObject.AddComponent<DualGridView>();
            SetReference(view, "_material", stone);

            // Story 041: authored-versus-procedural wall comparison, shown with M or --module-compare.
            var compareObject = new GameObject("Wall Module Compare");
            DualWallModuleCompare compare = compareObject.AddComponent<DualWallModuleCompare>();
            if (AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(WallModulesPath) == null) WallModulePlaceholders.Generate();
            SetReference(compare, "_modules", AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(WallModulesPath));
            SetReference(compare, "_material", stone);

            var controllerObject = new GameObject("Dual Grid Placement");
            DualGridPlacementController controller = controllerObject.AddComponent<DualGridPlacementController>();
            SetReference(controller, "_gridRenderer", gridRenderer);
            SetReference(controller, "_viewCamera", camera);
            SetReference(controller, "_view", view);
            SetReference(controller, "_hoverMaterial", hover);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save dual-grid preview scene: " + ScenePath);
            Debug.Log("Dual-grid preview scene saved: " + ScenePath);
        }

        /// <summary>Create the scene and build a Windows player of it for screenshots (<c>--dual-demo</c>).</summary>
        [MenuItem("Castle Architect/Dual Grid/Build Preview Player")]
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
                throw new InvalidOperationException("Dual-grid preview build failed: " + report.summary.result);
            Debug.Log("Dual-grid preview player built: " + PlayerPath);
        }

        private static void SetReference(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
    }
}
