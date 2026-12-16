using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 045: turns the FBX files of <c>tools/asset-pipeline/blender/tower_pieces.py</c> into <c>TowerPieces.asset</c>, with one slot
    /// per <see cref="TowerPiece"/>, and links that asset to <c>WallModules.asset</c>. Callable with
    /// <c>-executeMethod CastleArchitect.DualGrid.Editor.TowerPieceImporter.Import</c>; throws when a piece is missing or invalid.
    /// </summary>
    public static class TowerPieceImporter
    {
        private const string FolderPath = "Assets/Art/Buildings/Tower";
        private const string SetPath = "Assets/Data/DualModules/TowerPieces.asset";
        private const string ModulesPath = "Assets/Data/DualModules/WallModules.asset";

        /// <summary>Import the pieces, fill the set and report problems.</summary>
        [MenuItem("Castle Architect/Dual Grid/Import Tower Pieces")]
        public static void Import()
        {
            AssetDatabase.Refresh();
            var set = AssetDatabase.LoadAssetAtPath<DualTowerPieceSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<DualTowerPieceSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            var problems = new List<string>();
            var pieces = (TowerPiece[])Enum.GetValues(typeof(TowerPiece));
            var serialized = new SerializedObject(set);
            SerializedProperty slots = serialized.FindProperty("_slots");
            slots.arraySize = pieces.Length;
            Mesh Load(string name, out string path)
            {
                path = $"{FolderPath}/{name}.fbx";
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return null;
                WallModuleImporter.Configure(importer);
                return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
            }
            var meshes = new Dictionary<TowerPiece, Mesh>();
            for (int i = 0; i < pieces.Length; i++)
            {
                Mesh mesh = Load(DualTowerPieceSet.PieceName(pieces[i]), out string path);
                meshes.Add(pieces[i], mesh);
                string problem = DualTowerPieceSet.Validate(mesh, pieces[i], set.TriangleBudget(pieces[i]));
                if (problem != null) problems.Add($"{path}: {problem}");
                SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("Piece").intValue = (int)pieces[i];
                slot.FindPropertyRelative("Mesh").objectReferenceValue = problem == null ? mesh : null;
            }
            Mesh crenel = Load(DualTowerPieceSet.CrenelName, out string crenelPath);
            string crenelProblem = DualTowerPieceSet.ValidateCrenel(crenel, meshes[TowerPiece.Crown], set.TriangleBudget(TowerPiece.Crown));
            if (crenelProblem != null) problems.Add($"{crenelPath}: {crenelProblem}");
            serialized.FindProperty("_crenel").objectReferenceValue = crenelProblem == null ? crenel : null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            set.InvalidateCache();

            var modules = new SerializedObject(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(ModulesPath));
            modules.FindProperty("_towers").objectReferenceValue = set;
            modules.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            int Triangles(Mesh mesh) => mesh == null ? 0 : mesh.triangles.Length / 3;
            int crown = Triangles(meshes[TowerPiece.Crown]) + TowerShaft.Sides * Triangles(crenel);
            Debug.Log($"Tower pieces imported: {pieces.Length + 1 - problems.Count} of {pieces.Length + 1} filled in {SetPath}; {problems.Count} problems; " +
                $"largest piece {meshes.Values.Append(crenel).Max(Triangles)} triangles; complete caps: crown {crown} " +
                $"({Triangles(meshes[TowerPiece.Crown])} + {TowerShaft.Sides} x {Triangles(crenel)}), cone {Triangles(meshes[TowerPiece.Cone])}, " +
                $"at most {set.TriangleBudget(TowerPiece.Cone)}");
            if (problems.Count > 0) throw new InvalidOperationException("Tower piece import problems:\n" + string.Join("\n", problems));
        }
    }
}
