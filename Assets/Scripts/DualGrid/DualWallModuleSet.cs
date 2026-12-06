using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Read-once copy of one authored wall module (story 041): vertices and normals in module space (the unit box, see
    /// <c>design/quick-specs/authored-wall-modules-2026-12-05.md</c> rule 3) and triangles that wind clockwise from outside.
    /// </summary>
    public sealed class WallModule
    {
        /// <summary>Module-space vertex positions.</summary>
        public readonly Vector3[] Vertices;

        /// <summary>Module-space vertex normals, one per vertex.</summary>
        public readonly Vector3[] Normals;

        /// <summary>Triangle indices into <see cref="Vertices"/>.</summary>
        public readonly int[] Triangles;

        /// <summary>Wrap already-read mesh data.</summary>
        public WallModule(Vector3[] vertices, Vector3[] normals, int[] triangles)
        {
            Vertices = vertices;
            Normals = normals;
            Triangles = triangles;
        }
    }

    /// <summary>
    /// The 16 authored wall-quarter modules (story 041, spec <c>authored-wall-modules-2026-12-05.md</c>) as a key to mesh
    /// table, plus the two knobs of the authored path. The key is <c>R | U&lt;&lt;1 | N&lt;&lt;2 | P&lt;&lt;3</c>: roof open,
    /// underside open, wall on the next side, wall on the previous side. Each mesh lives in the unit box (x toward the next
    /// midpoint, z toward the previous midpoint, y one level) and is open on the planes whose flag is false, and on the two
    /// quad-edge planes x = 0 and z = 0, which neighbouring quarters share. Meshes must have Read/Write enabled.
    /// </summary>
    [CreateAssetMenu(fileName = "WallModules", menuName = "Castle Architect/Dual Wall Module Set")]
    public sealed class DualWallModuleSet : ScriptableObject
    {
        /// <summary>Number of modules: one per combination of the four flags.</summary>
        public const int ModuleCount = 16;

        /// <summary>Flag bit of the roof being open.</summary>
        public const int RoofBit = 1;

        /// <summary>Flag bit of the underside being open.</summary>
        public const int UndersideBit = 2;

        /// <summary>Flag bit of a wall on the next side (plane x = 1).</summary>
        public const int NextBit = 4;

        /// <summary>Flag bit of a wall on the previous side (plane z = 1).</summary>
        public const int PreviousBit = 8;

        private const float Tolerance = 1e-4f;

        [Tooltip("Module meshes indexed by key R | U<<1 | N<<2 | P<<3. A missing entry falls back to the procedural quarter.")]
        [SerializeField] private Mesh[] _modules = new Mesh[ModuleCount];

        [Tooltip("Off draws every wall quarter procedurally, exactly as before story 041.")]
        [SerializeField] private bool _useAuthoredWall = true;

        [Tooltip("Largest allowed triangle count of one module; a module above it falls back to procedural.")]
        [SerializeField, Range(100, 1500)] private int _triangleBudget = 400;

        private WallModule[] _cache;
        private bool[] _cached;
        private readonly HashSet<int> _warned = new HashSet<int>();

        /// <summary>Whether wall quarters use their authored module (knob <c>UseAuthoredWall</c>, default on).</summary>
        public bool UseAuthoredWall => _useAuthoredWall;

        /// <summary>Largest allowed triangle count of one module (default 400).</summary>
        public int TriangleBudget => _triangleBudget;

        /// <summary>The key of the module a Wall quarter needs (spec rule 2).</summary>
        /// <param name="mask">The cell's occupancy.</param>
        /// <param name="quarter">The quarter, 0-3; it must be in <c>mask.Here</c>.</param>
        public static int Key(DualCellMask mask, int quarter)
        {
            int key = 0;
            if (!DualCellMask.Has(mask.Above, quarter)) key |= RoofBit;
            if (!DualCellMask.Has(mask.Below, quarter)) key |= UndersideBit;
            if (!DualCellMask.Has(mask.Here, (quarter + 1) % 4)) key |= NextBit;
            if (!DualCellMask.Has(mask.Here, (quarter + 3) % 4)) key |= PreviousBit;
            return key;
        }

        /// <summary>
        /// The cached module for <paramref name="key"/>, or null when the set has no usable mesh for it (missing, not
        /// readable, over the triangle budget or breaking the closure contract). Logs one warning per key. The mesh is read
        /// once; later calls are lookups.
        /// </summary>
        public WallModule GetModule(int key)
        {
            if (_cache == null)
            {
                _cache = new WallModule[ModuleCount];
                _cached = new bool[ModuleCount];
            }
            if (_cached[key]) return _cache[key];
            _cached[key] = true;
            _cache[key] = Read(key);
            return _cache[key];
        }

        /// <summary>
        /// Check the closure contract of a module (spec rule 4): every vertex inside the unit box, boundary edges only on
        /// the planes whose flag is false (and on the quad-edge planes x = 0 and z = 0), and at most
        /// <paramref name="triangleBudget"/> triangles.
        /// </summary>
        /// <param name="error">Describes the first violation; null when the module passes.</param>
        public static bool CheckClosure(Vector3[] vertices, int[] triangles, int key, int triangleBudget, out string error)
        {
            error = null;
            if (triangles.Length / 3 > triangleBudget)
            {
                error = $"{triangles.Length / 3} triangles exceed the budget of {triangleBudget}";
                return false;
            }
            foreach (Vector3 v in vertices)
                if (v.x < -Tolerance || v.y < -Tolerance || v.z < -Tolerance ||
                    v.x > 1f + Tolerance || v.y > 1f + Tolerance || v.z > 1f + Tolerance)
                {
                    error = $"vertex {v} is outside the unit box";
                    return false;
                }

            // Weld vertices by position, then count how many triangles use each edge: one means a boundary edge.
            var welded = new Dictionary<Vector3Int, int>();
            var ids = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i] / Tolerance;
                var cell = new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
                if (!welded.TryGetValue(cell, out ids[i])) welded.Add(cell, ids[i] = welded.Count);
            }
            var uses = new Dictionary<(int, int), int>();
            var ends = new Dictionary<(int, int), (Vector3, Vector3)>();
            for (int t = 0; t < triangles.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = triangles[t + e], b = triangles[t + (e + 1) % 3];
                    (int, int) edge = ids[a] < ids[b] ? (ids[a], ids[b]) : (ids[b], ids[a]);
                    uses.TryGetValue(edge, out int count);
                    uses[edge] = count + 1;
                    ends[edge] = (vertices[a], vertices[b]);
                }
            foreach (KeyValuePair<(int, int), int> use in uses)
            {
                if (use.Value != 1) continue;
                (Vector3 p, Vector3 q) = ends[use.Key];
                bool allowed = OnPlane(p.x, q.x, 0f) || OnPlane(p.z, q.z, 0f) ||
                    ((key & RoofBit) == 0 && OnPlane(p.y, q.y, 1f)) ||
                    ((key & UndersideBit) == 0 && OnPlane(p.y, q.y, 0f)) ||
                    ((key & NextBit) == 0 && OnPlane(p.x, q.x, 1f)) ||
                    ((key & PreviousBit) == 0 && OnPlane(p.z, q.z, 1f));
                if (allowed) continue;
                error = $"open edge {p} - {q} lies on no open plane";
                return false;
            }
            return true;
        }

        private static bool OnPlane(float a, float b, float plane) =>
            Mathf.Abs(a - plane) < Tolerance && Mathf.Abs(b - plane) < Tolerance;

        private WallModule Read(int key)
        {
            Mesh mesh = _modules != null && key < _modules.Length ? _modules[key] : null;
            if (mesh == null) return Warn(key, "has no mesh");
            if (!mesh.isReadable) return Warn(key, "has a mesh without Read/Write enabled");
            if (mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles)
                return Warn(key, "has a mesh that is not a single triangle sub-mesh");
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            Vector3[] normals = mesh.normals;
            if (normals.Length != vertices.Length) return Warn(key, "has a mesh without normals");
            if (!CheckClosure(vertices, triangles, key, _triangleBudget, out string error)) return Warn(key, "is invalid: " + error);
            return new WallModule(vertices, normals, triangles);
        }

        private WallModule Warn(int key, string problem)
        {
            if (_warned.Add(key)) Debug.LogWarning($"Wall module {key} of '{name}' {problem}; using the procedural quarter.", this);
            return null;
        }

        private void OnEnable() => ResetCache();

        private void OnValidate() => ResetCache();

        private void ResetCache()
        {
            _cache = null;
            _cached = null;
            _warned.Clear();
        }
    }
}
