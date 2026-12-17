using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Imports story 046's Blender-authored gate stone, fills <c>GatePieces.asset</c>, and links it to the wall modules.
    /// Callable with <c>-executeMethod CastleArchitect.DualGrid.Editor.GatePieceImporter.Import</c>.
    /// </summary>
    public static class GatePieceImporter
    {
        private const string FolderPath = "Assets/Art/Buildings/Gate";
        private const string SetPath = "Assets/Data/DualModules/GatePieces.asset";
        private const string ModulesPath = "Assets/Data/DualModules/WallModules.asset";

        /// <summary>Import, validate, link, and report every gate stone piece.</summary>
        [MenuItem("Castle Architect/Dual Grid/Import Gate Pieces")]
        public static void Import()
        {
            AssetDatabase.Refresh();
            var set = AssetDatabase.LoadAssetAtPath<DualGatePieceSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<DualGatePieceSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            var problems = new List<string>();
            var serialized = new SerializedObject(set);
            SerializedProperty slots = serialized.FindProperty("_slots");
            GateStonePiece[] pieces = (GateStonePiece[])Enum.GetValues(typeof(GateStonePiece));
            slots.arraySize = pieces.Length;
            int filled = 0, largest = 0, plain = 0, bar = 0;
            for (int i = 0; i < pieces.Length; i++)
            {
                string path = $"{FolderPath}/{DualGatePieceSet.PieceName(pieces[i])}.fbx";
                Mesh mesh = null;
                if (AssetImporter.GetAtPath(path) is ModelImporter importer)
                {
                    WallModuleImporter.Configure(importer);
                    mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                }
                string problem = DualGatePieceSet.Validate(mesh, pieces[i]);
                if (problem != null) problems.Add($"{path}: {problem}");
                else
                {
                    int triangles = mesh.triangles.Length / 3;
                    filled++;
                    if (pieces[i] == GateStonePiece.PortcullisBar) bar = triangles;
                    else plain += triangles;
                    largest = Mathf.Max(largest, triangles);
                }
                SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("Piece").intValue = (int)pieces[i];
                slot.FindPropertyRelative("Mesh").objectReferenceValue = problem == null ? mesh : null;
            }
            int complete = plain + bar * set.MaxPortcullisBars;
            if (plain > set.PlainGateTriangleBudget)
                problems.Add($"plain gate has {plain} triangles, over the budget of {set.PlainGateTriangleBudget}");
            if (complete > set.GatehouseTriangleBudget)
                problems.Add($"complete gatehouse has {complete} triangles, over the budget of {set.GatehouseTriangleBudget}");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            set.InvalidateCache();

            var moduleSet = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(ModulesPath);
            if (moduleSet == null) problems.Add($"{ModulesPath} is missing, so gate pieces are not linked");
            else
            {
                var modules = new SerializedObject(moduleSet);
                modules.FindProperty("_gates").objectReferenceValue = problems.Count == 0 ? set : null;
                modules.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Gate pieces imported: {filled} of {pieces.Length} pieces in {SetPath}; largest {largest} triangles; " +
                $"plain gate {plain} of {set.PlainGateTriangleBudget}; complete gatehouse {complete} of {set.GatehouseTriangleBudget}; " +
                $"{problems.Count} problems");
            if (problems.Count > 0) throw new InvalidOperationException("Gate piece import problems:\n" + string.Join("\n", problems));
        }
    }
}
