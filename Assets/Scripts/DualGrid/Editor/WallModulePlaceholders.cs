using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// PLACEHOLDER wall modules for story 041 until a modeller delivers the real 16
    /// (<c>design/quick-specs/authored-wall-modules-2026-12-05.md</c>). Each module is the quarter's open prism with its
    /// faces drawn as recessed panels (roof and underside one panel, each side two stacked panels, so the seam between them
    /// reads as a course line). Every face keeps a flush outer rim, so neighbouring quarters join with no gap whatever
    /// their flags. To replace one: assign the real mesh to that slot of <c>WallModules.asset</c>; regenerating only touches
    /// empty slots and slots that still hold a placeholder.
    /// </summary>
    public static class WallModulePlaceholders
    {
        private const string FolderPath = "Assets/Data/DualModules";
        private const string PlaceholderFolderPath = FolderPath + "/Placeholder";
        private const string SetPath = FolderPath + "/WallModules.asset";

        private const float Inset = 0.1f;
        private const float Depth = 0.08f;
        private const float CourseSplit = 0.5f;

        /// <summary>
        /// Create or refresh <c>WallModules.asset</c> and its placeholder meshes. Callable with
        /// <c>-executeMethod CastleArchitect.DualGrid.Editor.WallModulePlaceholders.Generate</c>.
        /// </summary>
        [MenuItem("Castle Architect/Dual Grid/Generate Placeholder Wall Modules")]
        public static void Generate()
        {
            EnsureFolder(FolderPath);
            EnsureFolder(PlaceholderFolderPath);

            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<DualWallModuleSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            var serialized = new SerializedObject(set);
            SerializedProperty modules = serialized.FindProperty("_modules");
            modules.arraySize = DualWallModuleSet.ModuleCount;

            for (int key = 0; key < DualWallModuleSet.ModuleCount; key++)
            {
                SerializedProperty slot = modules.GetArrayElementAtIndex(key);
                var current = slot.objectReferenceValue as Mesh;
                string currentPath = current != null ? AssetDatabase.GetAssetPath(current) : null;
                if (current != null && !currentPath.StartsWith(PlaceholderFolderPath, StringComparison.Ordinal)) continue;

                Mesh built = Build(key);
                if (!DualWallModuleSet.CheckClosure(built.vertices, built.triangles, key, set.TriangleBudget, out string error))
                    throw new InvalidOperationException($"Placeholder wall module {key} breaks the closure contract: {error}");
                string path = $"{PlaceholderFolderPath}/PlaceholderWallModule_{key:00}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing == null) AssetDatabase.CreateAsset(built, path);
                else
                {
                    EditorUtility.CopySerialized(built, existing);
                    UnityEngine.Object.DestroyImmediate(built);
                    built = existing;
                    EditorUtility.SetDirty(existing);
                }
                slot.objectReferenceValue = built;
            }
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log("Placeholder wall modules written: " + SetPath);
        }

        /// <summary>
        /// The placeholder mesh of one key (<c>R | U&lt;&lt;1 | N&lt;&lt;2 | P&lt;&lt;3</c>), in module space, with flat
        /// normals. Key 0 is an empty mesh: a quarter enclosed on all four sides needs no faces.
        /// </summary>
        public static Mesh Build(int key)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 x = Vector3.right, y = Vector3.up, z = Vector3.forward;
            if ((key & DualWallModuleSet.RoofBit) != 0)
                Panel(vertices, triangles, y, x, z, y, 0f, 1f, 0f, 1f);
            if ((key & DualWallModuleSet.UndersideBit) != 0)
                Panel(vertices, triangles, Vector3.zero, x, z, -y, 0f, 1f, 0f, 1f);
            if ((key & DualWallModuleSet.NextBit) != 0)
            {
                Panel(vertices, triangles, x, z, y, x, 0f, 1f, 0f, CourseSplit);
                Panel(vertices, triangles, x, z, y, x, 0f, 1f, CourseSplit, 1f);
            }
            if ((key & DualWallModuleSet.PreviousBit) != 0)
            {
                Panel(vertices, triangles, z, x, y, z, 0f, 1f, 0f, CourseSplit);
                Panel(vertices, triangles, z, x, y, z, 0f, 1f, CourseSplit, 1f);
            }

            var mesh = new Mesh { name = $"PlaceholderWallModule_{key:00}" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // One face rectangle (u0..u1, v0..v1 on origin + u * uAxis + v * vAxis) with a flush rim and a recessed inner panel.
        private static void Panel(List<Vector3> vertices, List<int> triangles, Vector3 origin, Vector3 uAxis, Vector3 vAxis,
            Vector3 outward, float u0, float u1, float v0, float v1)
        {
            Vector3 At(float u, float v) => origin + u * uAxis + v * vAxis;
            Vector3 Sunk(float u, float v) => At(u, v) - outward * Depth;
            Vector3[] rim = { At(u0, v0), At(u1, v0), At(u1, v1), At(u0, v1) };
            Vector3[] inner =
            {
                Sunk(u0 + Inset, v0 + Inset), Sunk(u1 - Inset, v0 + Inset),
                Sunk(u1 - Inset, v1 - Inset), Sunk(u0 + Inset, v1 - Inset)
            };
            for (int i = 0; i < 4; i++)
                Quad(vertices, triangles, outward, rim[i], rim[(i + 1) % 4], inner[(i + 1) % 4], inner[i]);
            Quad(vertices, triangles, outward, inner[0], inner[1], inner[2], inner[3]);
        }

        // A quad with four unshared vertices, wound clockwise seen from outside (Unity's front face), whatever order given.
        private static void Quad(List<Vector3> vertices, List<int> triangles, Vector3 outward,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
            {
                Vector3 swap = b;
                b = d;
                d = swap;
            }
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
        }
    }
}
