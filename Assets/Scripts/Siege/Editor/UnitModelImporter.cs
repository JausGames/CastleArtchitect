using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.DualGrid.Editor;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Siege.Editor
{
    /// <summary>
    /// Story 076: turns the FBX files of <c>tools/asset-pipeline/blender/unit_models.py</c> into <c>UnitModels.asset</c>, one slot per
    /// type of <see cref="UnitRoster.TypeNames"/>, with the building pieces' import settings (no materials, cameras, lights or
    /// animation). Callable with <c>-executeMethod CastleArchitect.Siege.Editor.UnitModelImporter.Import</c>; logs the count, the
    /// largest triangle count and the problems (AC-3), and throws when there is a problem.
    /// </summary>
    public static class UnitModelImporter
    {
        /// <summary>Where the unit FBX files are, one per type, named after the type with a capital first letter.</summary>
        public const string FolderPath = "Assets/Art/Units";

        /// <summary>The model set the Siege preview scene hands to the director.</summary>
        public const string SetPath = "Assets/Data/Siege/UnitModels.asset";

        /// <summary>Import the models, fill the set and report problems.</summary>
        [MenuItem("Castle Architect/Siege/Import Unit Models")]
        public static void Import()
        {
            AssetDatabase.Refresh();
            var set = AssetDatabase.LoadAssetAtPath<UnitModelSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<UnitModelSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            var problems = new List<string>();
            var triangles = new List<(string Type, int Count)>();
            string[] types = UnitRoster.TypeNames;
            var serialized = new SerializedObject(set);
            SerializedProperty slots = serialized.FindProperty("_slots");
            slots.arraySize = types.Length;
            for (int i = 0; i < types.Length; i++)
            {
                string path = $"{FolderPath}/{char.ToUpperInvariant(types[i][0])}{types[i].Substring(1)}.fbx";
                Mesh mesh = null;
                string problem;
                if (AssetImporter.GetAtPath(path) is ModelImporter importer)
                {
                    WallModuleImporter.Configure(importer);
                    Mesh[] meshes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
                    mesh = meshes.FirstOrDefault();
                    problem = meshes.Length > 1 ? $"{meshes.Length} meshes, not one" : UnitModelSet.Validate(mesh, set.TriangleBudget);
                }
                else problem = "no model file";
                if (problem != null) problems.Add($"{path}: {problem}");
                else triangles.Add((types[i], mesh.triangles.Length / 3));
                SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("Type").stringValue = types[i];
                slot.FindPropertyRelative("Mesh").objectReferenceValue = problem == null ? mesh : null;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            (string Type, int Count) largest = triangles.OrderByDescending(t => t.Count).FirstOrDefault();
            Debug.Log($"Unit models imported: {triangles.Count} of {types.Length} filled in {SetPath}; {problems.Count} problems; " +
                $"largest {largest.Count} triangles ({largest.Type}), budget {set.TriangleBudget}; " +
                string.Join(", ", triangles.Select(t => $"{t.Type} {t.Count}")));
            if (problems.Count > 0) throw new InvalidOperationException("Unit model import problems:\n" + string.Join("\n", problems));
        }
    }
}
