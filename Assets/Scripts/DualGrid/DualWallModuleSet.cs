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

        /// <summary>
        /// The groove tag of each vertex, read from the mesh's first UV channel (written by <c>wall_modules.py</c>): x and z of where the
        /// vertex would stand without the course groove, minus where it stands. Zero on a vertex no groove moves. Null for a piece
        /// without a groove tag (placeholders, old meshes). Story 048 rework 4h.
        /// </summary>
        public readonly Vector2[] Groove;

        /// <summary>Wrap already-read mesh data with its groove tag.</summary>
        public WallModule(Vector3[] vertices, Vector3[] normals, int[] triangles, Vector2[] groove) : this(vertices, normals, triangles)
        {
            Groove = groove;
        }
    }

    /// <summary>
    /// The authored half-height wall pieces of stories 042 and 043 (design: <c>production/epics/castle-architect/story-043-stacked-wall-art.md</c>).
    /// A wall quarter is drawn as a bottom piece (module y 0 to 0.5) and a top piece (0.5 to 1), each with its own code
    /// (<see cref="WallPieceSelector"/>); the bits are named below and in <c>tools/asset-pipeline/blender/wall_modules.py</c>, which
    /// must keep the same names and values. Module space: x runs from the quarter's corner toward the next edge midpoint, z toward
    /// the previous one, y is one level. A piece is open on the quad-edge planes x = 0 and z = 0, on x = 1 when no wall stands there,
    /// on z = 1 likewise, on the cut plane y = 0.5, and on the joint plane (y = 1 for a top, y = 0 for a bottom) when
    /// <see cref="CoveredBit"/> is set. Meshes must have Read/Write enabled. The bevel, groove and taper sizes are settings of the
    /// Blender script, not of this class. Only the pieces <see cref="WallPieceSelector.RequiredSlots"/> lists exist, so the slots are
    /// a sparse list of (slot, mesh) entries.
    /// </summary>
    [CreateAssetMenu(fileName = "WallModules", menuName = "Castle Architect/Dual Wall Module Set")]
    public sealed class DualWallModuleSet : ScriptableObject
    {
        /// <summary>Number of codes of one half (15 bits); not all are valid pieces.</summary>
        public const int CodeCount = 1 << 15;

        /// <summary>Added to a code to make the slot of a top piece.</summary>
        public const int TopFlag = CodeCount;

        /// <summary>A wall stands on the next side (plane x = 1).</summary>
        public const int NextBit = 1;

        /// <summary>A wall stands on the previous side (plane z = 1).</summary>
        public const int PreviousBit = 2;

        /// <summary>The vertical corner edge where the next and previous walls meet is bevelled (convex corner, diagonal quarter empty).</summary>
        public const int CornerBit = 4;

        /// <summary>The next wall's course grooves run to the quad-edge plane (z = 0); unset: they taper to sharp before it.</summary>
        public const int NextEdgeBit = 8;

        /// <summary>The next wall's course grooves run to the centre end (z = 1) where a neighbouring quarter continues them; unset: taper.</summary>
        public const int NextCentreBit = 16;

        /// <summary>As <see cref="NextEdgeBit"/> for the previous wall (plane x = 0).</summary>
        public const int PreviousEdgeBit = 32;

        /// <summary>As <see cref="NextCentreBit"/> for the previous wall (x = 1 end).</summary>
        public const int PreviousCentreBit = 64;

        /// <summary>The next wall's end feature (roof bevel of a top, joint groove of a covered half) runs to the plane z = 0; unset: it tapers to sharp.</summary>
        public const int NextEdgeEndBit = 128;

        /// <summary>As <see cref="NextEdgeEndBit"/> for the z = 1 end of the next wall.</summary>
        public const int NextCentreEndBit = 256;

        /// <summary>As <see cref="NextEdgeEndBit"/> for the x = 0 end of the previous wall.</summary>
        public const int PreviousEdgeEndBit = 512;

        /// <summary>As <see cref="NextEdgeEndBit"/> for the x = 1 end of the previous wall.</summary>
        public const int PreviousCentreEndBit = 1024;

        /// <summary>A block lies above (top) or below (bottom): no roof or underside, open on the joint plane.</summary>
        public const int CoveredBit = 2048;

        /// <summary>The next wall has the half's end feature: a bevelled roof edge (uncovered top) or a joint groove half (covered).</summary>
        public const int NextFeatureBit = 4096;

        /// <summary>As <see cref="NextFeatureBit"/> for the previous wall.</summary>
        public const int PreviousFeatureBit = 8192;

        /// <summary>The corner bevel runs to the roof or joint plane (top) or the underside or joint plane (bottom); unset: it tapers to sharp before it.</summary>
        public const int CornerEndBit = 16384;

        private const float Tolerance = 1e-4f;

        [Serializable]
        private struct Entry
        {
            public int Slot;
            public Mesh Mesh;
        }

        [Tooltip("Piece meshes by slot ((top ? 32768 : 0) + code). A missing entry makes the quarter fall back to the procedural prism.")]
        [SerializeField] private List<Entry> _entries = new List<Entry>();

        [Tooltip("Off draws every wall quarter procedurally, exactly as before story 041.")]
        [SerializeField] private bool _useAuthoredWall = true;

        [Tooltip("Largest allowed triangle count of one piece; a piece above it falls back to procedural.")]
        [SerializeField, Range(100, 1500)] private int _triangleBudget = 200;

        [Tooltip("Authored crenels and other details on walls (story 044). Empty, or with authored walls off, they are drawn procedurally.")]
        [SerializeField] private DualWallDetailSet _details;

        [Tooltip("Authored octagon towers (story 045). Empty, or with authored walls off, towers are drawn procedurally.")]
        [SerializeField] private DualTowerPieceSet _towers;

        [Tooltip("Authored gatehouse stone (story 046). Empty, or with authored walls off, gatehouses are drawn procedurally.")]
        [SerializeField] private DualGatePieceSet _gates;

        [SerializeField] private DualHousePieceSet _houses;

        [Tooltip("Authored square keep (story 049). Empty, or with authored walls off, the keep is drawn procedurally, as before.")]
        [SerializeField] private DualKeepPieceSet _keep;

        /// <summary>The plaster kit; absent with authored walls off or an incomplete kit.</summary>
        public DualHousePieceSet Houses => _useAuthoredWall && _houses != null && _houses.IsUsable ? _houses : null;

        private Dictionary<int, Mesh> _meshes;
        private Dictionary<int, WallModule> _cache;
        private int _complete; // 0 not computed, 1 complete, 2 incomplete
        private readonly HashSet<int> _warned = new HashSet<int>();

        /// <summary>Whether wall quarters use their authored pieces (default on).</summary>
        public bool UseAuthoredWall => _useAuthoredWall;

        /// <summary>The detail pieces that go with these walls (story 044); null when authored walls are off or no set is assigned.</summary>
        public DualWallDetailSet Details => _useAuthoredWall ? _details : null;

        /// <summary>The tower pieces that go with these walls (story 045); null when either set is unusable or authored walls are off.</summary>
        public DualTowerPieceSet Towers => _towers != null && IsUsable && _towers.IsUsable ? _towers : null;

        /// <summary>The keep pieces that go with these walls (story 049); null when either set is unusable or authored walls are off.</summary>
        public DualKeepPieceSet Keep => _keep != null && IsUsable && _keep.IsUsable ? _keep : null;

        /// <summary>The gatehouse pieces that go with these walls; null when incomplete or authored walls are off.</summary>
        public DualGatePieceSet Gates => _gates != null && IsUsable && _gates.IsUsable ? _gates : null;

        /// <summary>Largest allowed triangle count of one piece (default 200, art bible 8.4).</summary>
        public int TriangleBudget => _triangleBudget;

        /// <summary>The slot of a piece.</summary>
        public static int Slot(bool top, int code) => (top ? TopFlag : 0) + code;

        /// <summary>
        /// Whether <paramref name="code"/> is a structurally possible piece code: edge, end and feature bits only where the wall exists,
        /// a corner only between two walls, an end feature only where the wall has the feature and its course grooves run to that end,
        /// both centre course bits set where the two walls join, the corner bevel end only with a corner.
        /// </summary>
        public static bool IsValidCode(int code)
        {
            if (code < 0 || code >= CodeCount) return false;
            bool next = (code & NextBit) != 0, previous = (code & PreviousBit) != 0;
            if ((code & CornerBit) != 0 && !(next && previous)) return false;
            if ((code & CornerEndBit) != 0 && (code & CornerBit) == 0) return false;
            if (!next && (code & (NextEdgeBit | NextCentreBit | NextEdgeEndBit | NextCentreEndBit | NextFeatureBit)) != 0) return false;
            if (!previous && (code & (PreviousEdgeBit | PreviousCentreBit | PreviousEdgeEndBit | PreviousCentreEndBit | PreviousFeatureBit)) != 0) return false;
            if (next && previous && (code & (NextCentreBit | PreviousCentreBit)) != (NextCentreBit | PreviousCentreBit)) return false;
            if (!EndsAgree(code, NextEdgeBit, NextEdgeEndBit, NextFeatureBit) || !EndsAgree(code, NextCentreBit, NextCentreEndBit, NextFeatureBit)) return false;
            if (!EndsAgree(code, PreviousEdgeBit, PreviousEdgeEndBit, PreviousFeatureBit) || !EndsAgree(code, PreviousCentreBit, PreviousCentreEndBit, PreviousFeatureBit)) return false;
            return true;
        }

        // An end feature needs the wall's feature and its course grooves at that end.
        private static bool EndsAgree(int code, int courseBit, int endBit, int featureBit) =>
            (code & endBit) == 0 || ((code & courseBit) != 0 && (code & featureBit) != 0);

        /// <summary>The file and mesh name of a piece, shared with the Blender script.</summary>
        public static string PieceName(bool top, int code) => (top ? "WallPieceTop_" : "WallPieceBottom_") + code.ToString("X4");

        /// <summary>The mesh in the slot of a piece, unvalidated (used by the importer and the seam check).</summary>
        public Mesh RawMesh(bool top, int code)
        {
            if (_meshes == null)
            {
                _meshes = new Dictionary<int, Mesh>();
                foreach (Entry entry in _entries) _meshes[entry.Slot] = entry.Mesh;
            }
            return _meshes.TryGetValue(Slot(top, code), out Mesh mesh) ? mesh : null;
        }

        /// <summary>
        /// Whether wall quarters may use this set: authored walls are on and every piece <see cref="WallPieceSelector.RequiredSlots"/>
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
                    foreach (int slot in WallPieceSelector.RequiredSlots())
                    {
                        bool top = slot >= TopFlag;
                        int code = slot & (CodeCount - 1);
                        if (!HasPiece(top, code)) missing.Add(PieceName(top, code));
                    }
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
            if (_cache == null) _cache = new Dictionary<int, WallModule>();
            int slot = Slot(top, code);
            if (_cache.TryGetValue(slot, out WallModule cached)) return cached;
            return _cache[slot] = Read(top, code);
        }

        /// <summary>
        /// Check the closure contract of a piece: vertices inside its half of the unit box, boundary edges only on the open planes,
        /// no edge used twice in the same direction (a flipped or doubled face), and at most <paramref name="triangleBudget"/> triangles.
        /// A covered piece (<see cref="CoveredBit"/>) may also be open on its joint plane, y = 1 for a top and y = 0 for a bottom.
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
            bool next = (code & NextBit) != 0, previous = (code & PreviousBit) != 0, covered = (code & CoveredBit) != 0;
            float jointPlane = top ? 1f : 0f;
            foreach (KeyValuePair<(int, int), int> use in uses)
            {
                if (use.Value != 1) continue;
                (Vector3 p, Vector3 q) = ends[use.Key];
                bool allowed = OnPlane(p.x, q.x, 0f) || OnPlane(p.z, q.z, 0f) || OnPlane(p.y, q.y, 0.5f) ||
                    (!next && OnPlane(p.x, q.x, 1f)) || (!previous && OnPlane(p.z, q.z, 1f)) ||
                    (covered && OnPlane(p.y, q.y, jointPlane));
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
            Vector2[] groove = mesh.uv;
            bool tagged = false;
            if (groove.Length == vertices.Length) foreach (Vector2 tag in groove) if (tag.sqrMagnitude > 0f) { tagged = true; break; }
            return new WallModule(vertices, normals, triangles, tagged ? groove : null);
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
            _meshes = null;
            _cache = null;
            _complete = 0;
            _warned.Clear();
        }
    }

    /// <summary>
    /// Piece selection of stories 042 and 043, pure and engine-free apart from the mask type. Chooses the top and the bottom code of
    /// each wall quarter of a cell separately. Each half looks at its own level and the one level it touches (the level above for the
    /// top, below for the bottom): the next, previous and diagonal quarters on both, whether those are drawn with wall pieces, the
    /// grid border and the ground height. A bevel is kept only on convex edges (of the four quarter-blocks around an edge, only this
    /// one is solid); a joint groove is drawn only where both walls show a face on the same line. Course grooves, the end feature
    /// (roof bevel or joint groove) and the corner bevel each have their own flag where they reach a shared plane: set when the
    /// neighbour continues the same feature, unset when it does not and the feature tapers to sharp before the plane.
    /// </summary>
    public static class WallPieceSelector
    {
        // What the face of a quarter ends in at the half's joint or roof.
        private const int NoFeature = 0, Bevel = 1, Groove = 2;

        /// <summary>
        /// Fill <paramref name="topCodes"/> and <paramref name="bottomCodes"/> (four entries each, by quarter) with the piece codes of
        /// each quarter, or -1 when the quarter stays procedural: not occupied or not a wall (a wall or pier over air gets a bevelled underside, story 043 slice 2). Every piece is assumed to exist:
        /// <see cref="DualWallModuleSet.IsUsable"/> is false unless the whole set is complete.
        /// </summary>
        /// <param name="mask">The cell's occupancy.</param>
        /// <param name="wallQuarters">Bit q set when quarter q has the Wall shape (or is a pier column).</param>
        /// <param name="aboveWalls">Bit q set when the quarter above q is drawn with wall pieces (not the procedurally drawn cut level).</param>
        /// <param name="belowWalls">Bit q set when the quarter below q is drawn with wall pieces.</param>
        /// <param name="level">The cell's level; level 0 stands on the ground.</param>
        /// <param name="borderSides">Bit s set when the quad edge from corner s to s + 1 has no neighbouring quad.</param>
        /// <param name="ground">World ground height per corner, or null for flat.</param>
        /// <param name="topCodes">Receives the four top codes.</param>
        /// <param name="bottomCodes">Receives the four bottom codes.</param>
        public static void Select(DualCellMask mask, int wallQuarters, int aboveWalls, int belowWalls, int level, int borderSides,
            float[] ground, int[] topCodes, int[] bottomCodes)
        {
            int authored = 0;
            for (int q = 0; q < 4; q++)
            {
                topCodes[q] = bottomCodes[q] = -1;
                if (DualCellMask.Has(mask.Here, q) && (wallQuarters >> q & 1) != 0)
                    authored |= 1 << q;
            }
            for (int q = 0; q < 4; q++)
            {
                if ((authored >> q & 1) == 0) continue;
                topCodes[q] = Code(true, q, mask.Here, mask.Above, aboveWalls, authored, borderSides, ground, level > 0);
                bottomCodes[q] = Code(false, q, mask.Here, mask.Below, belowWalls, authored, borderSides, ground, level > 0);
            }
        }

        /// <summary>
        /// The slot (<see cref="DualWallModuleSet.Slot"/>) of every piece <see cref="Select"/> can return for any layout on a cell
        /// (any occupancy, wall subset, neighbouring level, border and ground-step pattern): the pieces the importer must find.
        /// Quarter 0 stands for all four, since the codes are the same under rotation. Sorted, bottom pieces first.
        /// </summary>
        public static List<int> RequiredSlots()
        {
            var found = new SortedSet<int>();
            var ground = new float[4];
            for (int here = 1; here < 16; here += 2)
                for (int walls = 1; walls < 16; walls += 2)
                {
                    if ((walls & ~here) != 0) continue;
                    for (int border = 0; border < 4; border++)
                        for (int steps = 0; steps < 4; steps++)
                        {
                            int borderSides = (border & 1) | (border >> 1) << 3; // sides 0 (next) and 3 (previous) matter
                            ground[1] = (steps & 1) != 0 ? 1f : 0f;
                            ground[3] = (steps & 2) != 0 ? 1f : 0f;
                            for (int other = 0; other < 16; other++)
                                for (int otherWalls = 0; otherWalls < 16; otherWalls++)
                                {
                                    if ((otherWalls & ~other) != 0) continue;
                                    // Every wall quarter is authored, so the walls are the authored quarters.
                                    found.Add(DualWallModuleSet.Slot(true, Code(true, 0, (byte)here, (byte)other, otherWalls, walls, borderSides, ground, false)));
                                    // Bottom: on the ground (level 0, nothing below), over air (above level 0, nothing below this quarter), or covered.
                                    if (other == 0)
                                        found.Add(DualWallModuleSet.Slot(false, Code(false, 0, (byte)here, 0, 0, walls, borderSides, ground, false)));
                                    found.Add(DualWallModuleSet.Slot(false, Code(false, 0, (byte)here, (byte)other, otherWalls, walls, borderSides, ground, true)));
                                }
                        }
                }
            return new List<int>(found);
        }

        // The end of a face: nothing (a sharp edge), a bevelled roof edge, or half a joint groove.
        // `other` is the neighbouring level's nibble (above for a top, below for a bottom), `otherWalls` its wall-piece quarters.
        private static int FaceKind(bool top, int q, int across, byte other, int otherWalls, bool air)
        {
            bool open = !DualCellMask.Has(other, across); // the face runs on into the neighbouring level
            if (!DualCellMask.Has(other, q)) return (top || air) && open ? Bevel : NoFeature; // roof, or an underside over air; the ground has none
            return open && (otherWalls >> q & 1) != 0 ? Groove : NoFeature;           // joint: faces must line up
        }

        private static int Code(bool top, int q, byte here, byte other, int otherWalls, int authored, int borderSides, float[] ground, bool air, bool mirror = false)
        {
            int next = (q + 1) % 4, diagonal = (q + 2) % 4, previous = (q + 3) % 4;
            bool nextWall = !DualCellMask.Has(here, next), previousWall = !DualCellMask.Has(here, previous);
            bool diagonalSolid = DualCellMask.Has(here, diagonal);

            // The neighbouring quarter in this cell continues our wall straight on when it is an authored wall at the same ground
            // height and the wall it would need (the diagonal quarter empty) exists.
            bool Continues(int neighbour) =>
                (authored >> neighbour & 1) != 0 && !diagonalSolid && (ground == null || ground[neighbour] == ground[q]);

            int nextKind = nextWall ? FaceKind(top, q, next, other, otherWalls, air) : NoFeature;
            int previousKind = previousWall ? FaceKind(top, q, previous, other, otherWalls, air) : NoFeature;
            int code = 0;
            if (nextWall)
            {
                code |= DualWallModuleSet.NextBit;
                if (nextKind != NoFeature) code |= DualWallModuleSet.NextFeatureBit;
                if ((borderSides >> q & 1) == 0)
                    code |= DualWallModuleSet.NextEdgeBit | (nextKind != NoFeature ? DualWallModuleSet.NextEdgeEndBit : 0);
                if (previousWall)
                    code |= DualWallModuleSet.NextCentreBit | (nextKind != NoFeature ? DualWallModuleSet.NextCentreEndBit : 0);
                else if (Continues(previous))
                    code |= DualWallModuleSet.NextCentreBit | (nextKind != NoFeature && nextKind == FaceKind(top, previous, diagonal, other, otherWalls, air) ? DualWallModuleSet.NextCentreEndBit : 0);
            }
            if (previousWall)
            {
                code |= DualWallModuleSet.PreviousBit;
                if (previousKind != NoFeature) code |= DualWallModuleSet.PreviousFeatureBit;
                if ((borderSides >> previous & 1) == 0)
                    code |= DualWallModuleSet.PreviousEdgeBit | (previousKind != NoFeature ? DualWallModuleSet.PreviousEdgeEndBit : 0);
                if (nextWall)
                    code |= DualWallModuleSet.PreviousCentreBit | (previousKind != NoFeature ? DualWallModuleSet.PreviousCentreEndBit : 0);
                else if (Continues(next))
                    code |= DualWallModuleSet.PreviousCentreBit | (previousKind != NoFeature && previousKind == FaceKind(top, next, diagonal, other, otherWalls, air) ? DualWallModuleSet.PreviousCentreEndBit : 0);
            }
            if (nextWall && previousWall && !diagonalSolid)
            {
                code |= DualWallModuleSet.CornerBit;
                bool covered = DualCellMask.Has(other, q);
                // Covered: the corner bevel runs on only where the neighbouring level has the same corner as a wall piece. Open: it runs
                // to the roof or the underside when both faces end the same way there.
                bool cornerRuns = covered
                    ? (otherWalls >> q & 1) != 0 && !DualCellMask.Has(other, next) && !DualCellMask.Has(other, previous) && !DualCellMask.Has(other, diagonal)
                    : nextKind == previousKind;
                if (cornerRuns) code |= DualWallModuleSet.CornerEndBit;
            }
            if (!DualCellMask.Has(other, q)) return code;
            code |= DualWallModuleSet.CoveredBit;
            if (mirror || (otherWalls >> q & 1) == 0) return code;
            // A joint groove is seen from both pieces of the joint, which must end it at the same place: it runs to a plane only where
            // the piece on the other side of the joint runs it there too (the same quarter seen from the neighbouring level).
            int seenFromOther = Code(!top, q, other, here, authored, otherWalls, borderSides, ground, air, true);
            const int endBits = DualWallModuleSet.NextEdgeEndBit | DualWallModuleSet.NextCentreEndBit |
                DualWallModuleSet.PreviousEdgeEndBit | DualWallModuleSet.PreviousCentreEndBit;
            return code & ~(endBits & ~seenFromOther);
        }
    }
}
