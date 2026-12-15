using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 044: turns the FBX files of <c>tools/asset-pipeline/blender/wall_details.py</c> into <c>WallDetails.asset</c>, with one slot
    /// per <see cref="WallDetail"/>, and links that asset to <c>WallModules.asset</c>. Reports the piece count, the largest triangle
    /// count and every problem. Callable with <c>-executeMethod CastleArchitect.DualGrid.Editor.WallDetailImporter.Import</c>; throws
    /// when a piece is missing or invalid.
    /// </summary>
    public static class WallDetailImporter
    {
        private const string FolderPath = "Assets/Art/Buildings/Wall";
        private const string SetPath = "Assets/Data/DualModules/WallDetails.asset";
        private const string ModulesPath = "Assets/Data/DualModules/WallModules.asset";

        /// <summary>Import the pieces, fill the set and report problems.</summary>
        [MenuItem("Castle Architect/Dual Grid/Import Wall Details")]
        public static void Import()
        {
            AssetDatabase.Refresh();
            var set = AssetDatabase.LoadAssetAtPath<DualWallDetailSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<DualWallDetailSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            var problems = new List<string>();
            var serialized = new SerializedObject(set);
            SerializedProperty slots = serialized.FindProperty("_slots");
            slots.ClearArray();
            int filled = 0, mostTriangles = 0;
            var details = (WallDetail[])Enum.GetValues(typeof(WallDetail));
            foreach (WallDetail detail in details)
            {
                string path = $"{FolderPath}/{DualWallDetailSet.PieceName(detail)}.fbx";
                Mesh mesh = null;
                if (AssetImporter.GetAtPath(path) is ModelImporter importer)
                {
                    WallModuleImporter.Configure(importer);
                    mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                }
                string problem = DualWallDetailSet.Validate(mesh, detail, set.TriangleBudget(detail));
                if (problem != null) problems.Add($"{path}: {problem}");
                else
                {
                    filled++;
                    mostTriangles = Mathf.Max(mostTriangles, mesh.triangles.Length / 3);
                }
                slots.arraySize++;
                SerializedProperty slot = slots.GetArrayElementAtIndex(slots.arraySize - 1);
                slot.FindPropertyRelative("Piece").intValue = (int)detail;
                slot.FindPropertyRelative("Mesh").objectReferenceValue = problem == null ? mesh : null;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            set.InvalidateCache();

            var moduleSet = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(ModulesPath);
            if (moduleSet == null) problems.Add($"{ModulesPath} is missing, so the details are not linked to it");
            else
            {
                var modules = new SerializedObject(moduleSet);
                modules.FindProperty("_details").objectReferenceValue = set;
                modules.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Wall details imported: {filled} of {details.Length} pieces filled in {SetPath}, {problems.Count} problems; most triangles in one piece: {mostTriangles}");
            if (problems.Count > 0) throw new InvalidOperationException("Wall detail import problems:\n" + string.Join("\n", problems));
        }
    }
}
