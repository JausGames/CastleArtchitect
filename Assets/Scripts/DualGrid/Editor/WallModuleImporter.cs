using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 042: turns the FBX pieces of <c>tools/asset-pipeline/blender/wall_modules.py</c> into <c>WallModules.asset</c>.
    /// Sets Read/Write and the import options the pieces need, assigns each mesh to its slot, and reports every piece the
    /// selection logic can ask for that is missing, and every piece that breaks the closure contract or faces the wrong way.
    /// Callable with <c>-executeMethod CastleArchitect.DualGrid.Editor.WallModuleImporter.Import</c>; throws when anything is wrong.
    /// </summary>
    public static class WallModuleImporter
    {
        private const string FolderPath = "Assets/Art/Buildings/Wall";
        private const string PieceListPath = "tools/asset-pipeline/blender/wall_pieces.txt";
        private const string SetPath = "Assets/Data/DualModules/WallModules.asset";

        /// <summary>Import the pieces, fill the set and report problems.</summary>
        [MenuItem("Castle Architect/Dual Grid/Import Wall Pieces")]
        public static void Import()
        {
            AssetDatabase.Refresh();
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            if (set == null)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<DualWallModuleSet>(), SetPath);
                set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            }

            var problems = new StringBuilder();
            var serialized = new SerializedObject(set);
            SerializedProperty entries = serialized.FindProperty("_entries");
            entries.ClearArray();
            int filled = 0, maxTriangles = 0;
            List<int> required = WallPieceSelector.RequiredSlots();
            foreach (int slot in required)
            {
                bool top = slot >= DualWallModuleSet.TopFlag;
                int code = slot & (DualWallModuleSet.CodeCount - 1);
                string path = $"{FolderPath}/{DualWallModuleSet.PieceName(top, code)}.fbx";
                if (!File.Exists(path)) { problems.AppendLine($"missing piece {path} (the selection logic can ask for it)"); continue; }
                if (!DualWallModuleSet.IsValidCode(code)) { problems.AppendLine($"{path}: not a valid piece code"); continue; }
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer == null) { problems.AppendLine($"{path}: not imported"); continue; }
                Configure(importer);
                Mesh mesh = null;
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is Mesh found) { mesh = found; break; }
                if (mesh == null) { problems.AppendLine($"{path}: no mesh"); continue; }
                string error = Validate(mesh, code, top, set.TriangleBudget);
                if (error != null) { problems.AppendLine($"{path}: invalid piece: {error}"); continue; }
                entries.arraySize++;
                SerializedProperty entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                entry.FindPropertyRelative("Slot").intValue = slot;
                entry.FindPropertyRelative("Mesh").objectReferenceValue = mesh;
                maxTriangles = Mathf.Max(maxTriangles, mesh.triangles.Length / 3);
                filled++;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            set.InvalidateCache();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log($"Wall pieces imported: {filled} of {required.Count} required pieces filled in {SetPath}, {problems.ToString().Split('\n').Length - 1} missing or invalid; most triangles in one piece: {maxTriangles} (budget {set.TriangleBudget})");
            if (problems.Length > 0) throw new InvalidOperationException("Wall piece import problems:\n" + problems);
        }


        /// <summary>
        /// Write the pieces the selector can ask for, one per line (<c>Top 0x1A2B</c>), to the list that
        /// <c>wall_modules.py</c> reads, so the Blender script generates exactly the required set. Callable with
        /// <c>-executeMethod CastleArchitect.DualGrid.Editor.WallModuleImporter.ExportRequiredList</c>.
        /// </summary>
        [MenuItem("Castle Architect/Dual Grid/Export Wall Piece List")]
        public static void ExportRequiredList()
        {
            var lines = new List<string>();
            foreach (int slot in WallPieceSelector.RequiredSlots())
                lines.Add((slot >= DualWallModuleSet.TopFlag ? "Top 0x" : "Bottom 0x") + (slot & (DualWallModuleSet.CodeCount - 1)).ToString("X4"));
            File.WriteAllLines(PieceListPath, lines);
            Debug.Log($"REQUIRED WALL PIECES: {lines.Count} ({lines.FindAll(l => l.StartsWith("Top")).Count} top, {lines.FindAll(l => l.StartsWith("Bottom")).Count} bottom), listed in {PieceListPath}");
        }

        // Read/Write, the file's own normals, no materials, and the file scale applied: a piece is data, not a model to light.
        internal static void Configure(ModelImporter importer)
        {
            importer.isReadable = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.useFileScale = true; // the FBX is in centimetres: 100 units in the file are one module unit
            importer.globalScale = 1f;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.optimizeMeshPolygons = false;
            importer.optimizeMeshVertices = false;
            importer.SaveAndReimport();
        }

        // The closure contract plus orientation: flat roofs must face up and flat undersides down (clockwise seen from outside).
        private static string Validate(Mesh mesh, int code, bool top, int budget)
        {
            if (!mesh.isReadable) return "Read/Write is off";
            if (mesh.subMeshCount != 1) return "more than one sub-mesh";
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            if (mesh.normals.Length != vertices.Length) return "no normals";
            if (!DualWallModuleSet.CheckClosure(vertices, triangles, code, top, budget, out string error)) return error;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                float flat = Mathf.Abs(a.y - b.y) + Mathf.Abs(a.y - c.y);
                if (flat > 1e-4f) continue;
                bool roof = top && Mathf.Abs(a.y - 1f) < 1e-4f, underside = !top && Mathf.Abs(a.y) < 1e-4f;
                if (!roof && !underside) continue;
                float facing = Vector3.Cross(b - a, c - a).y;
                if (roof && facing < 0f) return "a roof triangle faces down (flipped winding or mirrored axes)";
                if (underside && facing > 0f) return "an underside triangle faces up (flipped winding or mirrored axes)";
            }
            return null;
        }
    }
}
