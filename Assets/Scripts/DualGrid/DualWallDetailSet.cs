using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>The authored pieces of wall details (story 044). Each name is a slot of <see cref="DualWallDetailSet"/>.</summary>
    public enum WallDetail
    {
        /// <summary>A crenel: x along the wall, z from the outer to the inner face.</summary>
        Crenel,

        /// <summary>The one crenel of an outer corner: two legs from the corner, outer faces on plane 0, inner faces on 1, leg ends on 2.</summary>
        CrenelCorner,

        /// <summary>A stair step: x from its front (where it is climbed) to its back, z across the stair, y from its foot to its tread.</summary>
        Step,

        /// <summary>A stair landing: x from the flight to its far end, z across the stair, y from its foot to its top.</summary>
        Landing,

        /// <summary>The stone frame of a tower door: x along the face (planes 0 and 3 outside, 1 and 2 at the opening), y from the walkway
        /// to the top of the opening (1) and of the frame (2), z from inside the tower (0) to the front (1).</summary>
        DoorFrame,

        /// <summary>The timber door in that frame: planks between the x planes, y from the walkway to the top, z from back to front.</summary>
        Door,

        /// <summary>A flared side of a battered wall: x along the wall face from the edge midpoint to the quad centre, z from the face
        /// to the foot line, y from the ground to the top of the ledge. Both ends flat and closed.</summary>
        FlareSide,

        /// <summary>The same flared side, finished at x plane 1 with the corner bevel: where the flare stops.</summary>
        FlareEnd,

        /// <summary>The outer corner of a flare: x and z each from the wall's corner to the foot line of one of the two sides it joins.</summary>
        FlareCorner
    }

    /// <summary>
    /// Read-once copy of one authored detail piece and the rule that fits it to an irregular cell (story 044,
    /// <c>production/epics/castle-architect/story-044-bevelled-wall-details.md</c>). A piece is modelled on a cage: planes at the whole
    /// numbers 0, 1, 2... on each axis, y up. Fitting moves the planes; every vertex keeps its distance to its nearest plane, in world
    /// units, so bevels stay at their modelled size and only the parts between them stretch. Where a cell (or the gap between two height
    /// planes) is too narrow for the bevels at both ends of a side, all bevels of the piece shrink together until they fit. The same rule is written down in
    /// <c>tools/asset-pipeline/blender/wall_details.py</c>.
    /// </summary>
    public sealed class WallDetailPiece
    {
        private readonly int[] _nodes;       // index of the vertex's cage upright: x plane + z plane * planes along x
        private readonly int[] _heights;     // index of its y plane
        private readonly Vector3[] _offsets; // from those planes, in world units
        private readonly Vector3[] _normals;
        private readonly int[] _triangles;
        private readonly int _planesX, _planesZ;
        private readonly float _bevelShare;
        private readonly List<Side> _sides = new List<Side>();
        private readonly List<(int Lower, float Reach)> _rises = new List<(int, float)>(); // bevels between height plane Lower and the next
        private readonly Vector2[] _alongX, _alongZ; // unit directions of the cage lines of the cell being fitted
        private readonly bool _alongLines;
        private readonly float _lineShare;           // with _alongLines: the largest share of a cage line its bevels may take together
        private readonly float[] _sizeX, _sizeZ;     // with _alongLines: the bevel size on each x line (index z) and z line (index x)
        private float _rise;                         // with _alongLines: the bevel size set by the height planes

        // Two neighbouring cage uprights with geometry on them, and how far the bevels at each reach toward the other.
        private const float LeastSkew = 0.01f; // a cage folded flat would divide by zero
        private const float OffsetTolerance = 1e-5f; // an offset this small is a vertex on its plane (imported positions carry float noise)

        private struct Side
        {
            public int From, To;
            public float FromReach, ToReach;
            public bool AlongX; // on an x line (index Line = its z plane), else on a z line (Line = its x plane)
            public int Line;
        }

        /// <summary>
        /// Wrap mesh data modelled on a cage with <paramref name="planes"/> planes on each axis. <paramref name="bevelShare"/> is the
        /// largest share of a side that the bevels at its two ends may take together (0 to 1). With <paramref name="alongLines"/>, a
        /// vertex's offsets are measured along the cage lines through its upright instead of square to them, and bevels shrink line by
        /// line: what lies on a cage line then depends on that line alone, so two pieces sharing an end line in different cells meet
        /// exactly (flares, whose runs continue across quad edges into the next piece). The bevels on a line then take at most
        /// <paramref name="lineShare"/> of it, so they scale with a narrow cell and keep their modelled size on a wide one; a height
        /// offset scales with the line its vertex is offset along.
        /// </summary>
        public WallDetailPiece(Vector3[] vertices, Vector3[] normals, int[] triangles, Vector3Int planes, float bevelShare, bool alongLines = false,
            float lineShare = 0.9f)
        {
            _bevelShare = bevelShare;
            _alongLines = alongLines;
            _lineShare = lineShare;
            _sizeX = new float[planes.z];
            _sizeZ = new float[planes.x];
            _planesX = planes.x;
            _planesZ = planes.z;
            _alongX = new Vector2[planes.z];
            _alongZ = new Vector2[planes.x];
            _nodes = new int[vertices.Length];
            _heights = new int[vertices.Length];
            _offsets = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int plane = Vector3Int.RoundToInt(vertices[i]);
                _nodes[i] = plane.x + plane.z * planes.x;
                _heights[i] = plane.y;
                _offsets[i] = vertices[i] - plane;
            }
            _normals = normals;
            _triangles = triangles;
            for (int z = 0; z < planes.z; z++) AddSides(z * planes.x, 1, planes.x, Vector3.right);
            for (int x = 0; x < planes.x; x++) AddSides(x, planes.x, planes.z, Vector3.forward);
            for (int lower = 0; lower + 1 < planes.y; lower++)
            {
                float reach = 0f;
                for (int i = 0; i < vertices.Length; i++)
                    if (_heights[i] == lower) reach = Mathf.Max(reach, _offsets[i].y);
                float above = 0f;
                for (int i = 0; i < vertices.Length; i++)
                    if (_heights[i] == lower + 1) above = Mathf.Max(above, -_offsets[i].y);
                if (reach > 0f && above > 0f) _rises.Add((lower, reach + above));
            }
        }

        // The sides on one cage line: `count` uprights from node `first`, `step` apart, along `axis`.
        private void AddSides(int first, int step, int count, Vector3 axis)
        {
            int from = -1;
            float fromReach = 0f;
            for (int node = first; node < first + step * count; node += step)
            {
                float forward = 0f, back = 0f;
                bool used = false;
                for (int i = 0; i < _nodes.Length; i++)
                {
                    if (_nodes[i] != node) continue;
                    used = true;
                    forward = Mathf.Max(forward, Vector3.Dot(_offsets[i], axis));
                    back = Mathf.Max(back, -Vector3.Dot(_offsets[i], axis));
                }
                if (!used) continue;
                if (from >= 0 && fromReach + back > 0f)
                    _sides.Add(new Side { From = from, To = node, FromReach = fromReach, ToReach = back, AlongX = axis == Vector3.right,
                        Line = axis == Vector3.right ? first / _planesX : first });
                from = node;
                fromReach = forward;
            }
        }

        /// <summary>Number of triangles.</summary>
        public int TriangleCount => _triangles.Length / 3;

        /// <summary>
        /// Append the piece, fitted to a cell: the cage upright on planes (x, z) stands at <paramref name="cage"/>[x + z * planes along x]
        /// (XZ) and y plane i lies at <paramref name="heights"/>[i]. Bevels keep their size across skewed corners too, because offsets
        /// are measured square to the cage lines; only on a side too short for them do they shrink. A mirrored cage is wound the other way round, so faces still point outward.
        /// </summary>
        public void Append(Vector2[] cage, float[] heights, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            for (int z = 0; z < _planesZ; z++) _alongX[z] = (cage[(z + 1) * _planesX - 1] - cage[z * _planesX]).normalized;
            for (int x = 0; x < _planesX; x++) _alongZ[x] = (cage[x + (_planesZ - 1) * _planesX] - cage[x]).normalized;
            float side = Mathf.Sign(Cross(_alongX[0], _alongZ[0])), size = 1f;
            foreach (Side each in _sides)
                size = Mathf.Min(size, _bevelShare * Vector2.Distance(cage[each.From], cage[each.To]) /
                    (each.FromReach / Skew(each.From) + each.ToReach / Skew(each.To)));
            foreach ((int lower, float reach) in _rises)
                size = Mathf.Min(size, _bevelShare * (heights[lower + 1] - heights[lower]) / reach);
            if (_alongLines) FitLines(cage, heights);
            int first = vertices.Count;
            for (int i = 0; i < _nodes.Length; i++)
            {
                Vector2 u = _alongX[_nodes[i] / _planesX], w = _alongZ[_nodes[i] % _planesX];
                Vector3 offset = _offsets[i] * size, n = _normals[i];
                Vector2 flat = cage[_nodes[i]] + (u * offset.x + w * offset.z) / Skew(_nodes[i]);
                if (_alongLines)
                {
                    float sizeX = _sizeX[_nodes[i] / _planesX], sizeZ = _sizeZ[_nodes[i] % _planesX], sizeY = _rise;
                    if (Mathf.Abs(_offsets[i].x) > OffsetTolerance) sizeY = Mathf.Min(sizeY, sizeX);
                    if (Mathf.Abs(_offsets[i].z) > OffsetTolerance) sizeY = Mathf.Min(sizeY, sizeZ);
                    offset = new Vector3(_offsets[i].x * sizeX, _offsets[i].y * sizeY, _offsets[i].z * sizeZ);
                    flat = cage[_nodes[i]] + u * offset.x + w * offset.z;
                }
                vertices.Add(new Vector3(flat.x, heights[_heights[i]] + offset.y, flat.y));
                // A face across x stands on a z line of the cage, and the other way round: its normal is square to that line.
                Vector2 normal = new Vector2(w.y, -w.x) * (side * n.x) + new Vector2(-u.y, u.x) * (side * n.z);
                normals.Add(new Vector3(normal.x, n.y, normal.y).normalized);
            }
            for (int i = 0; i < _triangles.Length; i += 3)
            {
                triangles.Add(first + _triangles[i]);
                triangles.Add(first + _triangles[side > 0f ? i + 1 : i + 2]);
                triangles.Add(first + _triangles[side > 0f ? i + 2 : i + 1]);
            }
        }

        // Bevel sizes line by line (_alongLines): each line's own sides, measured along it, and the height planes, which every line shares.
        private void FitLines(Vector2[] cage, float[] heights)
        {
            _rise = 1f;
            foreach ((int lower, float reach) in _rises) _rise = Mathf.Min(_rise, _bevelShare * (heights[lower + 1] - heights[lower]) / reach);
            for (int z = 0; z < _planesZ; z++) _sizeX[z] = _rise;
            for (int x = 0; x < _planesX; x++) _sizeZ[x] = _rise;
            foreach (Side each in _sides)
            {
                float fit = _lineShare * Vector2.Distance(cage[each.From], cage[each.To]) / (each.FromReach + each.ToReach);
                if (each.AlongX) _sizeX[each.Line] = Mathf.Min(_sizeX[each.Line], fit);
                else _sizeZ[each.Line] = Mathf.Min(_sizeZ[each.Line], fit);
            }
        }

        // The sine of the angle between the cage lines at an upright: 1 for a square corner.
        private float Skew(int node) => Mathf.Max(LeastSkew, Mathf.Abs(Cross(_alongX[node / _planesX], _alongZ[node % _planesX])));

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }

    /// <summary>
    /// The authored detail pieces that sit on walls (story 044), one named slot per <see cref="WallDetail"/>, filled by
    /// <c>WallDetailImporter</c> from the FBX files of <c>wall_details.py</c>. <see cref="DualWallModuleSet.Details"/> points to it, so
    /// details follow the authored-walls switch. A kind of detail whose pieces are not all usable is drawn procedurally.
    /// </summary>
    [CreateAssetMenu(fileName = "WallDetails", menuName = "Castle Architect/Dual Wall Detail Set")]
    public sealed class DualWallDetailSet : ScriptableObject
    {
        private const float Tolerance = 1e-4f;

        [Serializable]
        private struct Slot
        {
            public WallDetail Piece;
            public Mesh Mesh;
        }

        [Tooltip("One mesh per detail piece. With a piece missing, that kind of detail is drawn procedurally.")]
        [SerializeField] private List<Slot> _slots = new List<Slot>();

        [Tooltip("Largest allowed triangle count of a crenel piece.")]
        [SerializeField, Range(10, 200)] private int _crenelTriangleBudget = 64;

        [Tooltip("Largest allowed triangle count of any other piece: steps, landings, door frames and doors.")]
        [SerializeField, Range(10, 500)] private int _detailTriangleBudget = 200;

        [Tooltip("Where a cell is too narrow for full-size bevels: the largest share of a side that the bevels at its two ends take together.")]
        [SerializeField, Range(0.1f, 0.95f)] private float _bevelShare = 0.9f;

        [Tooltip("Flares: the largest share of a run's width that the ledge and its bevels take together. A narrow run on a squashed cell gets a " +
            "narrower ledge, closer to the procedural slope; a run at least ledge / share wide keeps the modelled ledge (0.04) and bevel (0.025).")]
        [SerializeField, Range(0.1f, 0.95f)] private float _flareLedgeShare = 0.5f;

        /// <summary>The largest share of a flare's width that its ledge takes; the foot of a battered tower (story 045) keeps to it too.</summary>
        public float FlareLedgeShare => _flareLedgeShare;

        private Dictionary<WallDetail, WallDetailPiece> _pieces;

        /// <summary>Whether crenels can be drawn from pieces: the crenel and its corner are both usable.</summary>
        public bool HasCrenels => GetPiece(WallDetail.Crenel) != null && GetPiece(WallDetail.CrenelCorner) != null;

        /// <summary>Whether stairs can be drawn from pieces: the step and the landing are both usable.</summary>
        public bool HasStairs => GetPiece(WallDetail.Step) != null && GetPiece(WallDetail.Landing) != null;

        /// <summary>Whether tower doors can be drawn from pieces: the frame and the door are both usable.</summary>
        public bool HasDoors => GetPiece(WallDetail.DoorFrame) != null && GetPiece(WallDetail.Door) != null;

        /// <summary>Whether wall flares can be drawn from pieces: side, end and corner are all usable.</summary>
        public bool HasFlares => GetPiece(WallDetail.FlareSide) != null && GetPiece(WallDetail.FlareEnd) != null && GetPiece(WallDetail.FlareCorner) != null;

        /// <summary>Largest allowed triangle count of <paramref name="detail"/>.</summary>
        public int TriangleBudget(WallDetail detail) =>
            detail == WallDetail.Crenel || detail == WallDetail.CrenelCorner ? _crenelTriangleBudget : _detailTriangleBudget;

        /// <summary>The largest share of a side that the bevels at its two ends may take together; bevels shrink below their modelled size to keep it.</summary>
        public float BevelShare => _bevelShare;

        /// <summary>The number of cage planes of a piece on each axis.</summary>
        public static Vector3Int CagePlanes(WallDetail detail)
        {
            switch (detail)
            {
                case WallDetail.CrenelCorner: return new Vector3Int(3, 2, 3);
                case WallDetail.DoorFrame: return new Vector3Int(4, 3, 2);
                case WallDetail.Door: return new Vector3Int(4, 2, 2);
                default: return new Vector3Int(2, 2, 2);
            }
        }

        /// <summary>Whether a piece is fitted along its cage lines (see <see cref="WallDetailPiece"/>): the flares, which meet the next
        /// piece on a shared end line where the cells on either side are skewed differently.</summary>
        public static bool FitsAlongLines(WallDetail detail) =>
            detail == WallDetail.FlareSide || detail == WallDetail.FlareEnd || detail == WallDetail.FlareCorner;

        /// <summary>The file and mesh name of a piece, shared with the Blender script.</summary>
        public static string PieceName(WallDetail detail) => "WallDetail" + detail;

        /// <summary>The mesh in a slot, unvalidated; null when the slot is missing or empty.</summary>
        public Mesh RawMesh(WallDetail detail)
        {
            foreach (Slot slot in _slots)
                if (slot.Piece == detail) return slot.Mesh;
            return null;
        }

        /// <summary>The piece in a slot, or null (with one warning) when its mesh is missing or breaks <see cref="Validate"/>. Read once.</summary>
        public WallDetailPiece GetPiece(WallDetail detail)
        {
            if (_pieces == null) _pieces = new Dictionary<WallDetail, WallDetailPiece>();
            if (_pieces.TryGetValue(detail, out WallDetailPiece piece)) return piece;
            Mesh mesh = RawMesh(detail);
            string problem = Validate(mesh, detail, TriangleBudget(detail));
            if (problem != null) Debug.LogWarning($"Wall detail {PieceName(detail)} of '{name}': {problem}; that detail is drawn procedurally.", this);
            return _pieces[detail] = problem == null
                ? new WallDetailPiece(mesh.vertices, mesh.normals, mesh.triangles, CagePlanes(detail), _bevelShare, FitsAlongLines(detail),
                    _flareLedgeShare) : null;
        }

        /// <summary>
        /// What is wrong with the mesh of a piece, or null: it must be readable, one sub-mesh with normals, within the budget, fill its
        /// cage exactly, have every face wound the way its normals point, and be closed except on the foot plane y = 0.
        /// </summary>
        public static string Validate(Mesh mesh, WallDetail detail, int triangleBudget)
        {
            if (mesh == null) return "has no mesh";
            if (!mesh.isReadable) return "Read/Write is off";
            if (mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles) return "is not a single triangle sub-mesh";
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            int[] triangles = mesh.triangles;
            if (normals.Length != vertices.Length) return "has no normals";
            if (triangles.Length / 3 > triangleBudget) return $"{triangles.Length / 3} triangles exceed the budget of {triangleBudget}";
            Vector3 size = CagePlanes(detail) - Vector3Int.one;
            if (mesh.bounds.min.magnitude > Tolerance || (mesh.bounds.max - size).magnitude > Tolerance)
                return $"spans {mesh.bounds.min} to {mesh.bounds.max} instead of its cage, (0, 0, 0) to {size}";
            return FindFault(vertices, normals, triangles, (a, b) => a.y <= Tolerance && b.y <= Tolerance);
        }

        // The first face wound against its normals, edge used twice in one direction, or open edge that `mayBeOpen` does not allow; null when there is none.
        internal static string FindFault(Vector3[] vertices, Vector3[] normals, int[] triangles, Func<Vector3, Vector3, bool> mayBeOpen)
        {
            var welded = new Dictionary<Vector3Int, int>();
            var ids = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int cell = Vector3Int.RoundToInt(vertices[i] / Tolerance);
                if (!welded.TryGetValue(cell, out ids[i])) welded.Add(cell, ids[i] = welded.Count);
            }
            var edges = new Dictionary<(int, int), (Vector3 From, Vector3 To)>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                Vector3 facing = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                if (Vector3.Dot(facing, normals[a] + normals[b] + normals[c]) <= 0f) return $"the face at {vertices[a]} is wound against its normals";
                foreach ((int from, int to) in new[] { (a, b), (b, c), (c, a) })
                    if (!edges.TryAdd((ids[from], ids[to]), (vertices[from], vertices[to])))
                        return $"edge {vertices[from]} - {vertices[to]} is used twice in the same direction (flipped or doubled face)";
            }
            foreach (KeyValuePair<(int From, int To), (Vector3 From, Vector3 To)> edge in edges)
                if (!edges.ContainsKey((edge.Key.To, edge.Key.From)) && !mayBeOpen(edge.Value.From, edge.Value.To))
                    return $"open edge {edge.Value.From} - {edge.Value.To}";
            return null;
        }

        private void OnEnable() => InvalidateCache();

        private void OnValidate() => InvalidateCache();

        /// <summary>Forget the pieces read so far, so the next use reads the meshes again. Needed after a re-import.</summary>
        public void InvalidateCache() => _pieces = null;
    }
}
