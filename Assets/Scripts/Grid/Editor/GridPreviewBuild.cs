using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleArchitect.Grid.Editor
{
    /// <summary>Creates a preview scene through the Unity editor and validates the generated grid.</summary>
    public static class GridPreviewBuild
    {
        private const string ScenePath = "Assets/Scripts/Grid/GridPreview.unity";
        private const string GroundMaterialPath = "Assets/Scripts/Grid/GridGround.mat";
        private const string LineMaterialPath = "Assets/Scripts/Grid/GridLines.mat";
        private const string PlayerPath = "Builds/GridPreview/GridPreview.exe";

        /// <summary>Create and save a scene that directly shows the generated ground grid.</summary>
        [MenuItem("Castle Architect/Grid/Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ground = new GameObject("Irregular Quad Grid");
            var renderer = ground.AddComponent<GridRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable in the editor.");
            Material groundMaterial = EnsureMaterial(GroundMaterialPath, shader, new Color(0.78f, 0.77f, 0.65f));
            Material lineMaterial = EnsureMaterial(LineMaterialPath, shader, new Color(0.24f, 0.33f, 0.31f));
            AssetDatabase.SaveAssets();
            renderer.SetMaterials(groundMaterial, lineMaterial);

            var cameraObject = new GameObject("Grid Preview Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 11f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.16f, 0.18f);
            cameraObject.transform.position = new Vector3(0f, 24f, -17f);
            cameraObject.transform.LookAt(Vector3.zero);

            var lightObject = new GameObject("Sun");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save grid preview scene: " + ScenePath);
            Debug.Log("Grid preview scene saved: " + ScenePath);
        }

        private static Material EnsureMaterial(string path, Shader shader, Color color)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Validate deterministic output, four-sided canonical convex quads and a stable checksum.</summary>
        [MenuItem("Castle Architect/Grid/Validate Grid")]
        public static void ValidateGrid()
        {
            var settings = new GridSettings();
            var region = new Vector2Int(13, -7);
            GridData first = GridGenerator.Generate(settings, region);
            GridData second = GridGenerator.Generate(settings, region);
            if (first.Vertices.Count == 0 || first.Quads.Count == 0)
                throw new InvalidOperationException("Grid is empty.");
            if (first.ComputeChecksum() != second.ComputeChecksum())
                throw new InvalidOperationException("The same seed and region gave different grids.");
            foreach (int[] quad in first.Quads)
            {
                if (quad.Length != 4) throw new InvalidOperationException("Non-quad polygon.");
                Vector2 firstCorner = first.Vertices[quad[0]];
                for (int i = 0; i < 4; i++)
                {
                    int a = quad[i], b = quad[(i + 1) % 4], c = quad[(i + 2) % 4];
                    if (a == b || b == c || a == c)
                        throw new InvalidOperationException("Repeated quad corner.");
                    Vector2 point = first.Vertices[a];
                    if (point.x < firstCorner.x || (point.x == firstCorner.x && point.y < firstCorner.y))
                        throw new InvalidOperationException("Non-canonical first corner.");
                    Vector2 ab = first.Vertices[b] - point;
                    Vector2 bc = first.Vertices[c] - first.Vertices[b];
                    if (ab.x * bc.y - ab.y * bc.x <= 0.000001f)
                        throw new InvalidOperationException("Degenerate or clockwise quad.");
                }
            }
            Debug.Log($"Grid validation passed: {first.Vertices.Count} vertices, {first.Quads.Count} quads, checksum {first.ComputeChecksum():X16}");
        }

        /// <summary>Validate, create the preview scene and build a windowed Windows player for visual evidence.</summary>
        [MenuItem("Castle Architect/Grid/Build Preview Player")]
        public static void BuildPreviewPlayer()
        {
            ValidateGrid();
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
                throw new InvalidOperationException("Grid preview build failed: " + report.summary.result);
            Debug.Log("Grid preview player built: " + PlayerPath);
        }
    }
}
