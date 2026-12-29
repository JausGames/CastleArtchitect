using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 049: turns the FBX files of <c>tools/asset-pipeline/blender/keep_pieces.py</c> into <c>KeepPieces.asset</c>, with one slot
    /// per <see cref="KeepPiece"/>, and links that asset to <c>WallModules.asset</c>. Callable with
    /// <c>-executeMethod CastleArchitect.DualGrid.Editor.KeepPieceImporter.Import</c>; throws when a piece is missing or invalid.
    /// </summary>
    public static class KeepPieceImporter
    {
        private const string FolderPath = "Assets/Art/Buildings/Keep";
        private const string SetPath = "Assets/Data/DualModules/KeepPieces.asset";
        private const string ModulesPath = "Assets/Data/DualModules/WallModules.asset";

        /// <summary>Import the pieces, fill the set and report the piece count, the largest triangle count and the problems.</summary>
        [MenuItem("Castle Architect/Dual Grid/Import Keep Pieces")]
        public static void Import()
        {
            AssetDatabase.Refresh();
            var set = AssetDatabase.LoadAssetAtPath<DualKeepPieceSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<DualKeepPieceSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            var problems = new List<string>();
            var pieces = (KeepPiece[])Enum.GetValues(typeof(KeepPiece));
            var serialized = new SerializedObject(set);
            SerializedProperty slots = serialized.FindProperty("_slots");
            slots.arraySize = pieces.Length;
            int largest = 0;
            for (int i = 0; i < pieces.Length; i++)
            {
                string path = $"{FolderPath}/{DualKeepPieceSet.PieceName(pieces[i])}.fbx";
                Mesh mesh = null;
                if (AssetImporter.GetAtPath(path) is ModelImporter importer)
                {
                    WallModuleImporter.Configure(importer);
                    mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                }
                string problem = DualKeepPieceSet.Validate(mesh, pieces[i], set.TriangleBudget);
                if (problem != null) problems.Add($"{path}: {problem}");
                if (mesh != null) largest = Math.Max(largest, mesh.triangles.Length / 3);
                SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("Piece").intValue = (int)pieces[i];
                slot.FindPropertyRelative("Mesh").objectReferenceValue = problem == null ? mesh : null;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            set.InvalidateCache();

            var modules = new SerializedObject(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(ModulesPath));
            modules.FindProperty("_keep").objectReferenceValue = set;
            modules.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            Debug.Log($"Keep pieces imported: {pieces.Length - problems.Count} of {pieces.Length} filled in {SetPath}; {problems.Count} problems; " +
                $"largest piece {largest} triangles, at most {set.TriangleBudget}");
            if (problems.Count > 0) throw new InvalidOperationException("Keep piece import problems:\n" + string.Join("\n", problems));
        }
    }
}
