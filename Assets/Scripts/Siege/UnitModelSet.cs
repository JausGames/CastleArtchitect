using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 076: the low-poly model of each unit type, from <c>tools/asset-pipeline/blender/unit_models.py</c> via
    /// <c>UnitModelImporter</c>. Meshes are in walker heights (the walker is 1 tall), feet on y = 0, origin at the footprint centre,
    /// facing +z and upright; the game scales them by <see cref="SiegeLookSettings.WalkerLook.model_height"/> and adds the lean and
    /// waddle. A type without a mesh keeps its placeholder look.
    /// </summary>
    [CreateAssetMenu(fileName = "UnitModels", menuName = "Castle Architect/Unit Model Set")]
    public sealed class UnitModelSet : ScriptableObject
    {
        private const float FeetTolerance = 0.02f;              // walker heights: the feet stand on y = 0
        private const float MinHeight = 0.5f, MaxHeight = 1.6f; // walker heights: outside this the import scale is wrong

        [Serializable]
        private struct Slot
        {
            public string Type;
            public Mesh Mesh;
        }

        [Tooltip("One mesh per unit type (a name of the roster). A type left out keeps its placeholder look.")]
        [SerializeField] private List<Slot> _slots = new List<Slot>();

        [Tooltip("Largest allowed triangle count of one unit (art bible 5: low poly; slice 1's largest, the ram, has 626).")]
        [SerializeField, Range(100, 2000)] private int _triangleBudget = 700;

        /// <summary>Largest allowed triangle count of one unit.</summary>
        public int TriangleBudget => _triangleBudget;

        /// <summary>The model of unit type <paramref name="type"/>, or null when it has none.</summary>
        public Mesh MeshOf(string type)
        {
            foreach (Slot slot in _slots)
                if (slot.Type == type) return slot.Mesh;
            return null;
        }

        /// <summary>Why <paramref name="mesh"/> cannot be a unit model, or null when it can.</summary>
        public static string Validate(Mesh mesh, int triangleBudget)
        {
            if (mesh == null) return "no mesh";
            if (mesh.subMeshCount != 1) return "more than one sub-mesh";
            if (mesh.normals.Length != mesh.vertexCount) return "no normals";
            int triangles = mesh.triangles.Length / 3;
            if (triangles > triangleBudget) return $"{triangles} triangles, over the budget of {triangleBudget}";
            Bounds bounds = mesh.bounds;
            if (Mathf.Abs(bounds.min.y) > FeetTolerance) return $"the feet are at y = {bounds.min.y:0.###}, not on y = 0";
            if (bounds.size.y < MinHeight || bounds.size.y > MaxHeight)
                return $"{bounds.size.y:0.###} tall, outside {MinHeight} to {MaxHeight} walker heights (wrong import scale?)";
            return null;
        }
    }
}
