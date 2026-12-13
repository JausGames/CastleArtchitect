using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 041's placeholder wall modules are retired by story 042: the set now holds the Blender-made half-height pieces
    /// that <see cref="WallModuleImporter"/> fills. This class only keeps the entry point that <c>DualGridPreviewBuild</c> calls,
    /// and creates an empty <c>WallModules.asset</c> when none exists.
    /// </summary>
    public static class WallModulePlaceholders
    {
        private const string SetPath = "Assets/Data/DualModules/WallModules.asset";

        /// <summary>Create <c>WallModules.asset</c> if it is missing; run <see cref="WallModuleImporter.Import"/> to fill it.</summary>
        [MenuItem("Castle Architect/Dual Grid/Generate Placeholder Wall Modules")]
        public static void Generate()
        {
            if (AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<DualWallModuleSet>(), SetPath);
            AssetDatabase.SaveAssets();
        }
    }
}
