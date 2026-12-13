using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Read-once copy of one authored wall piece (story 041, reworked by story 042): vertices and normals in module space
    /// (the unit box, see <c>design/quick-specs/authored-wall-modules-2026-12-05.md</c> rule 3) and triangles that wind
    /// clockwise from outside.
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
    /// The authored half-height wall pieces of story 042 (design: <c>production/epics/castle-architect/story-042-bevelled-wall-proof.md</c>).
    /// A wall quarter is drawn as a bottom piece (module y 0 to 0.5) and a top piece (0.5 to 1) that share one 7-bit code
    /// (<see cref="NextBit"/> and the other bits below), so 17 shapes per half. Module space: x runs from the quarter's corner toward
    /// the next edge midpoint, z toward the previous one, y is one level. A piece is open on the quad-edge planes x = 0 and z = 0,
    /// on x = 1 when no wall stands there, on z = 1 likewise, and on the cut plane y = 0.5. Meshes must have Read/Write enabled.
    /// The bevel, course and taper sizes are settings of <c>tools/asset-pipeline/blender/wall_modules.py</c>, not of this class.
    /// </summary>
    [CreateAssetMenu(fileName = "WallModules", menuName = "Castle Architect/Dual Wall Module Set")]
    public sealed class DualWallModuleSet : ScriptableObject
    {
        /// <summary>Number of codes (7 bits); not all are valid pieces.</summary>
        public const int CodeCount = 128;

        /// <summary>A wall stands on the next side (plane x = 1).</summary>
        public const int NextBit = 1;

        /// <summary>A wall stands on the previous side (plane z = 1).</summary>
        public const int PreviousBit = 2;

        /// <summary>The vertical corner edge where the next and previous walls meet is bevelled (convex corner, diagonal quarter empty).</summary>
        public const int CornerBit = 4;

        /// <summary>The next wall's bevel and course lines run to the quad-edge plane (z = 0); unset: they taper to sharp before it.</summary>
        public const int NextEdgeBit = 8;

        /// <summary>The next wall's bevel runs to the centre end (z = 1) where a neighbouring quarter continues it; unset: taper.</summary>
        public const int NextCentreBit = 16;

        /// <summary>As <see cref="NextEdgeBit"/> for the previous wall (plane x = 0).</summary>
        public const int PreviousEdgeBit = 32;

        /// <summary>As <see cref="NextCentreBit"/> for the previous wall (x = 1 end).</summary>
        public const int PreviousCentreBit = 64;

        private const float Tolerance = 1e-4f;

        [Tooltip("Piece meshes indexed by (top ? 128 : 0) + code. A missing entry makes the quarter fall back to the procedural prism.")]
        [SerializeField] private Mesh[] _pieces = new Mesh[2 * CodeCount];

        [Tooltip("Off draws every wall quarter procedurally, exactly as before story 041.")]
        [SerializeField] private bool _useAuthoredWall = true;

        [Tooltip("Largest allowed triangle count of one piece; a piece above it falls back to procedural.")]
        [SerializeField, Range(100, 1500)] private int _triangleBudget = 200;

        private WallModule[] _cache;
        private bool[] _cached;
        private int _complete; // 0 not computed, 1 complete, 2 incomplete
        private readonly HashSet<int> _warned = new HashSet<int>();

        /// <summary>Whether wall quarters use their authored pieces (default on).</summary>
        public bool UseAuthoredWall => _useAuthoredWall;

        /// <summary>Largest allowed triangle count of one piece (default 200, art bible 8.4).</summary>
        public int TriangleBudget => _triangleBudget;

        /// <summary>The slot array index of a piece.</summary>
        public static int Slot(bool top, int code) => (top ? CodeCount : 0) + code;

        /// <summary>Whether <paramref name="code"/> is a canonical piece code: edge bits only where the wall exists, a corner only between two walls.</summary>
        public static bool IsValidCode(int code)
        {
            if (code < 0 || code >= CodeCount) return false;
            bool next = (code & NextBit) != 0, previous = (code & PreviousBit) != 0;
            if ((code & CornerBit) != 0 && !(next && previous)) return false;
            if (!next && (code & (NextEdgeBit | NextCentreBit)) != 0) return false;
            if (!previous && (code & (PreviousEdgeBit | PreviousCentreBit)) != 0) return false;
            if (next && previous && (code & (NextCentreBit | PreviousCentreBit)) != (NextCentreBit | PreviousCentreBit)) return false;
            return true;
        }

        /// <summary>The file and mesh name of a piece, shared with the Blender script.</summary>
        public static string PieceName(bool top, int code) => (top ? "WallPieceTop_" : "WallPieceBottom_") + code.ToString("X2");

        /// <summary>The mesh in the slot of a piece, unvalidated (used by the importer and the seam check).</summary>
        public Mesh RawMesh(bool top, int code) => _pieces != null && Slot(top, code) < _pieces.Length ? _pieces[Slot(top, code)] : null;

        /// <summary>
        /// Whether wall quarters may use this set: authored walls are on and every piece <see cref="WallPieceSelector.RequiredCodes"/>
        /// can ask for exists and is valid. An incomplete set could open seams between cells, so it is treated as unavailable as a whole
        /// (every wall procedural, one warning logged). Computed once and cached.
        /// </summary>
        public bool IsUsable
        {
            get
            {
                if (!_useAuthoredWall) return false;
                if (_complete == 0)
                {
                    var missing = new List<string>();
                    foreach (int code in WallPieceSelector.RequiredCodes())
                        foreach (bool top in new[] { false, true })
                            if (!HasPiece(top, code)) missing.Add(PieceName(top, code));
                    _complete = missing.Count == 0 ? 1 : 2;
                    if (missing.Count > 0)
                        Debug.LogWarning($"Wall module set '{name}' is incomplete ({missing.Count} missing or invalid: {string.Join(", ", missing)}); every wall is drawn procedurally.", this);
                }
                return _complete == 1;
            }
        }

        /// <summary>Whether a usable piece exists for <paramref name="code"/> (see <see cref="GetPiece"/>).</summary>
        public bool HasPiece(bool top, int code) => GetPiece(top, code) != null;

        /// <summary>
        /// The cached piece, or null when the set has no usable mesh for it (missing, not readable, over the triangle budget or
        /// breaking the closure contract). Logs one warning per piece. The mesh is read once; later calls are lookups.
        /// </summary>
        public WallModule GetPiece(bool top, int code)
        {
            if (code < 0 || code >= CodeCount) return null;
            if (_cache == null)
            {
                _cache = new WallModule[2 * CodeCount];
                _cached = new bool[2 * CodeCount];
            }
            int slot = Slot(top, code);
            if (_cached[slot]) return _cache[slot];
            _cached[slot] = true;
            _cache[slot] = Read(top, code);
            return _cache[slot];
        }

        /// <summary>
        /// Check the closure contract of a piece: vertices inside its half of the unit box, boundary edges only on the open planes,
        /// no edge used twice in the same direction (a flipped or doubled face), and at most <paramref name="triangleBudget"/> triangles.
        /// </summary>
        /// <param name="error">Describes the first violation; null when the piece passes.</param>
        public static bool CheckClosure(Vector3[] vertices, int[] triangles, int code, bool top, int triangleBudget, out string error)
        {
            error = null;
            if (triangles.Length / 3 > triangleBudget)
            {
                error = $"{triangles.Length / 3} triangles exceed the budget of {triangleBudget}";
                return false;
            }
            float yMin = top ? 0.5f : 0f, yMax = top ? 1f : 0.5f;
            foreach (Vector3 v in vertices)
                if (v.x < -Tolerance || v.z < -Tolerance || v.y < yMin - Tolerance ||
                    v.x > 1f + Tolerance || v.z > 1f + Tolerance || v.y > yMax + Tolerance)
                {
                    error = $"vertex {v} is outside the piece's box";
                    return false;
                }

            var welded = new Dictionary<Vector3Int, int>();
            var ids = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i] / Tolerance;
                var cell = new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
                if (!welded.TryGetValue(cell, out ids[i])) welded.Add(cell, ids[i] = welded.Count);
            }
            var uses = new Dictionary<(int, int), int>();
            var directed = new HashSet<(int, int)>();
            var ends = new Dictionary<(int, int), (Vector3, Vector3)>();
            for (int t = 0; t < triangles.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = triangles[t + e], b = triangles[t + (e + 1) % 3];
                    if (ids[a] == ids[b]) continue; // a collapsed edge of a degenerate triangle
                    if (!directed.Add((ids[a], ids[b])))
                    {
                        error = $"edge {vertices[a]} - {vertices[b]} is used twice in the same direction (flipped or doubled face)";
                        return false;
                    }
                    (int, int) edge = ids[a] < ids[b] ? (ids[a], ids[b]) : (ids[b], ids[a]);
                    uses.TryGetValue(edge, out int count);
                    uses[edge] = count + 1;
                    ends[edge] = (vertices[a], vertices[b]);
                }
            bool next = (code & NextBit) != 0, previous = (code & PreviousBit) != 0;
            foreach (KeyValuePair<(int, int), int> use in uses)
            {
                if (use.Value != 1) continue;
                (Vector3 p, Vector3 q) = ends[use.Key];
                bool allowed = OnPlane(p.x, q.x, 0f) || OnPlane(p.z, q.z, 0f) || OnPlane(p.y, q.y, 0.5f) ||
                    (!next && OnPlane(p.x, q.x, 1f)) || (!previous && OnPlane(p.z, q.z, 1f));
                if (allowed) continue;
                error = $"open edge {p} - {q} lies on no open plane";
                return false;
            }
            return true;
        }

        private static bool OnPlane(float a, float b, float plane) =>
            Mathf.Abs(a - plane) < Tolerance && Mathf.Abs(b - plane) < Tolerance;

        private WallModule Read(bool top, int code)
        {
            Mesh mesh = RawMesh(top, code);
            if (mesh == null) return Warn(top, code, "has no mesh");
            if (!mesh.isReadable) return Warn(top, code, "has a mesh without Read/Write enabled");
            if (mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles)
                return Warn(top, code, "has a mesh that is not a single triangle sub-mesh");
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            Vector3[] normals = mesh.normals;
            if (normals.Length != vertices.Length) return Warn(top, code, "has a mesh without normals");
            if (!CheckClosure(vertices, triangles, code, top, _triangleBudget, out string error)) return Warn(top, code, "is invalid: " + error);
            return new WallModule(vertices, normals, triangles);
        }

        private WallModule Warn(bool top, int code, string problem)
        {
            if (_warned.Add(Slot(top, code))) Debug.LogWarning($"Wall piece {PieceName(top, code)} of '{name}' {problem}; using the procedural quarter.", this);
            return null;
        }

        private void OnEnable() => InvalidateCache();

        private void OnValidate() => InvalidateCache();

        /// <summary>Forget the cached pieces, so the next use reads the meshes again. Needed after a re-import: the references do not change, so Unity does not call <c>OnValidate</c>.</summary>
        public void InvalidateCache()
        {
            _cache = null;
            _cached = null;
            _complete = 0;
            _warned.Clear();
        }
    }

    /// <summary>
    /// Story 042 piece selection, pure and engine-free apart from the mask type. Chooses the code of each wall quarter of a cell
    /// from its neighbours: the next and previous quarter, the diagonal one, the levels above and below, the grid border and
    /// the ground height. A bevel is kept only on convex edges; where a bevelled edge reaches a shared plane that its neighbour
    /// does not continue (a quarter that is not an authored wall, one with no usable piece, a ground step, a grid border, or an
    /// inner corner) the code leaves the end bit unset and the piece tapers to sharp before the plane.
    /// </summary>
    public static class WallPieceSelector
    {
        /// <summary>
        /// Fill <paramref name="codes"/> (four entries, by quarter) with the piece code of each quarter, or -1 when the quarter
        /// stays procedural: not occupied, not a wall, or stacked (the level above or below holds the same corner, out of scope for
        /// story 042). Every piece is assumed to exist: <see cref="DualWallModuleSet.IsUsable"/> is false unless the whole set is complete.
        /// </summary>
        /// <param name="mask">The cell's occupancy.</param>
        /// <param name="wallQuarters">Bit q set when quarter q has the Wall shape.</param>
        /// <param name="borderSides">Bit s set when the quad edge from corner s to s + 1 has no neighbouring quad.</param>
        /// <param name="ground">World ground height per corner, or null for flat.</param>
        /// <param name="codes">Receives the four codes.</param>
        public static void Select(DualCellMask mask, int wallQuarters, int borderSides, float[] ground, int[] codes)
        {
            int authored = 0;
            for (int q = 0; q < 4; q++)
            {
                codes[q] = -1;
                if (DualCellMask.Has(mask.Here, q) && (wallQuarters >> q & 1) != 0 &&
                    !DualCellMask.Has(mask.Above, q) && !DualCellMask.Has(mask.Below, q))
                    authored |= 1 << q;
            }
            for (int q = 0; q < 4; q++)
                if ((authored >> q & 1) != 0) codes[q] = Code(mask, authored, borderSides, ground, q);
        }

        /// <summary>
        /// Every code <see cref="Select"/> can return for any layout on a cell (any occupancy, wall subset, border and ground-step
        /// pattern, with every piece available and nothing stacked): the pieces the importer must find.
        /// </summary>
        public static List<int> RequiredCodes()
        {
            var found = new SortedSet<int>();
            var codes = new int[4];
            var ground = new float[4];
            for (int here = 1; here < 16; here++)
                for (int walls = 0; walls < 16; walls++)
                {
                    if ((walls & ~here) != 0) continue;
                    for (int border = 0; border < 16; border++)
                        for (int steps = 0; steps < 16; steps++)
                        {
                            for (int q = 0; q < 4; q++) ground[q] = (steps >> q & 1) != 0 ? 1f : 0f;
                            Select(new DualCellMask((byte)here, 0, 0), walls, border, ground, codes);
                            foreach (int code in codes) if (code >= 0) found.Add(code);
                        }
                }
            return new List<int>(found);
        }

        private static int Code(DualCellMask mask, int authored, int borderSides, float[] ground, int q)
        {
            int next = (q + 1) % 4, diagonal = (q + 2) % 4, previous = (q + 3) % 4;
            bool nextWall = !DualCellMask.Has(mask.Here, next), previousWall = !DualCellMask.Has(mask.Here, previous);
            bool diagonalSolid = DualCellMask.Has(mask.Here, diagonal);

            // The neighbouring quarter in this cell continues our wall straight on when it is an authored wall at the same ground
            // height and the wall it would need (the diagonal quarter empty) exists.
            bool Continues(int other) =>
                (authored >> other & 1) != 0 && !diagonalSolid && (ground == null || ground[other] == ground[q]);

            int code = 0;
            if (nextWall)
            {
                code |= DualWallModuleSet.NextBit;
                if ((borderSides >> q & 1) == 0) code |= DualWallModuleSet.NextEdgeBit;
                if (previousWall || Continues(previous)) code |= DualWallModuleSet.NextCentreBit;
            }
            if (previousWall)
            {
                code |= DualWallModuleSet.PreviousBit;
                if ((borderSides >> previous & 1) == 0) code |= DualWallModuleSet.PreviousEdgeBit;
                if (nextWall || Continues(next)) code |= DualWallModuleSet.PreviousCentreBit;
            }
            if (nextWall && previousWall && !diagonalSolid) code |= DualWallModuleSet.CornerBit;
            return code;
        }
    }
}
