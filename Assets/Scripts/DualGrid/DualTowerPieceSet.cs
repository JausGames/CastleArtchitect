using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>The authored half-height tower pieces (story 045). Each name is a slot of <see cref="DualTowerPieceSet"/>.</summary>
    public enum TowerPiece
    {
        /// <summary>Bottom half with a flat closed foot: stands on the ground, or on a block that is not a tower.</summary>
        Foot,

        /// <summary>Bottom half with a bevelled closed underside: nothing stands below.</summary>
        Underside,

        /// <summary>Either half, where the tower goes on: open, with half a joint groove.</summary>
        Joint,

        /// <summary>Top half with a bevelled closed roof.</summary>
        Roof,

        /// <summary>Top half with a flat closed top: a block that is not a tower stands on it.</summary>
        TopFlat,

        /// <summary>The sloped foot round a battered tower, closed, its foot line modelled at distance 2 from the axis.</summary>
        Base,

        /// <summary>The ring of a crown, closed; it stands on a <see cref="TopFlat"/> and carries one <see cref="DualTowerPieceSet.Crenel"/> on each side.</summary>
        Crown,

        /// <summary>The roof of a tower without a crown, closed; it stands on a <see cref="TopFlat"/> and its tip belongs to the axis.</summary>
        Cone
    }

    /// <summary>
    /// Where the octagon shaft of a tower stands (story 045): its size and turn follow from the grid round its point alone, so building
    /// never moves or turns it.
    /// </summary>
    public readonly struct TowerShaft
    {
        /// <summary>The number of sides.</summary>
        public const int Sides = 8;

        /// <summary>The axis: the tower's grid point (XZ).</summary>
        public readonly Vector2 Centre;

        /// <summary>Distance from the axis to every side.</summary>
        public readonly float Apothem;

        /// <summary>Direction of the normal of side 0, in radians from x toward z.</summary>
        public readonly float Turn;

        private TowerShaft(Vector2 centre, float apothem, float turn)
        {
            Centre = centre;
            Apothem = apothem;
            Turn = turn;
        }

        /// <summary>Length of one side, its corner bevels included.</summary>
        public float SideLength => 2f * Apothem * Mathf.Tan(Mathf.PI / Sides);

        /// <summary>The outward normal of the side nearest to <paramref name="direction"/>.</summary>
        public Vector2 NormalToward(Vector2 direction) => Normal(SideToward(direction));

        /// <summary>The outward normal of a side.</summary>
        public Vector2 Normal(int side)
        {
            float angle = Turn + 2f * Mathf.PI / Sides * side;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        /// <summary>The number of the side nearest to <paramref name="direction"/>, 0 to <see cref="Sides"/> - 1.</summary>
        public int SideToward(Vector2 direction)
        {
            int side = Mathf.RoundToInt((Mathf.Atan2(direction.y, direction.x) - Turn) * Sides / (2f * Mathf.PI)) % Sides;
            return side < 0 ? side + Sides : side;
        }

        /// <summary>
        /// The shaft at a grid point. Its area is <paramref name="size"/> times that of the point's dual polygon (the point's quarter of
        /// every quad round it); on the grid border, where part of the polygon is missing, the area it would have all the way round. Its
        /// sides face the neighbouring points as nearly as eight equal sides can.
        /// </summary>
        public static TowerShaft At(GridData grid, QuadTopology topology, int point, float size)
        {
            Vector2 centre = grid.Vertices[point];
            float area = 0f, covered = 0f;
            foreach (int quad in topology.GetVertexQuads(point))
            {
                int[] corners = grid.Quads[quad];
                int corner = Array.IndexOf(corners, point);
                Vector2 next = grid.Vertices[corners[(corner + 1) % 4]] - centre, previous = grid.Vertices[corners[(corner + 3) % 4]] - centre;
                Vector2 middle = (next + previous + grid.Vertices[corners[(corner + 2) % 4]] - centre) * 0.25f;
                area += (Cross(next, middle) + Cross(middle, previous)) * 0.25f; // next and previous reach twice as far as the edge midpoints
                covered += Vector2.Angle(next, previous) * Mathf.Deg2Rad;
            }
            float sin = 0f, cos = 0f;
            foreach (int neighbour in topology.GetVertexNeighbors(point))
            {
                Vector2 toward = grid.Vertices[neighbour] - centre;
                float angle = Mathf.Atan2(toward.y, toward.x) * Sides;
                sin += Mathf.Sin(angle);
                cos += Mathf.Cos(angle);
            }
            float whole = Mathf.Abs(area) * size * 2f * Mathf.PI / covered;
            return new TowerShaft(centre, Mathf.Sqrt(whole / (Sides * Mathf.Tan(Mathf.PI / Sides))), Mathf.Atan2(sin, cos) / Sides);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }

    /// <summary>How the sloped foot of a battered tower stands out from its shaft (story 045).</summary>
    public struct TowerSplay
    {
        /// <summary>Distance from the shaft's sides to the foot line on the ground.</summary>
        public float StepOut;

        /// <summary>The largest share of <see cref="StepOut"/> that the ledge may take.</summary>
        public float LedgeShare;

        /// <summary>Bit k set when side k has no slope: it is drawn back into the shaft, and the sides next to it end there.</summary>
        public int ClosedSides;
    }

    /// <summary>
    /// Read-once copy of one authored tower half and the rule that fits it to a shaft (story 045). Modelled as an octagon with its sides
    /// at distance 1 from the y axis, between the planes y = 0 and y = 1. Fitting moves the eight corners and the two planes; a vertex
    /// keeps its distance to its nearest corner and plane in world units, so bevels and grooves keep their modelled size. On a side too
    /// short for them all of them shrink together. The foot line of <see cref="TowerPiece.Base"/> is modelled at distance 2 and belongs to
    /// corners of its own; a vertex closer to the axis than 0.5 belongs to the axis (the tip of <see cref="TowerPiece.Cone"/>). The slope of a
    /// piece with such a tip depends on the shaft, so its normals lean with it. The same rule is written down in <c>tools/asset-pipeline/blender/tower_pieces.py</c>.
    /// </summary>
    public sealed class TowerHalf
    {
        private const float HalfTurn = Mathf.PI / TowerShaft.Sides; // from the middle of a side to its corner

        private readonly int[] _corners;     // the vertex's nearest corner, between sides k and k + 1; on the foot line k + Sides, at the tip Axis
        private readonly bool[] _upper;      // whether the vertex belongs to the plane y = 1
        private readonly Vector3[] _offsets; // from that corner and plane, in world units
        private readonly Vector3[] _normals;
        private readonly int[] _triangles;
        private readonly float _reach;       // how far bevels reach from a corner along a side
        private readonly float _ledge;       // how far the piece stands out past a side at distance 1
        private readonly float _ledgeTop;    // the highest vertex that stands out that far, over the plane y = 0
        private readonly float _bevelShare;
        private readonly bool _hasTip;
        private const int Axis = 2 * TowerShaft.Sides;
        private static readonly Vector2[] Fitted = new Vector2[Axis + 1]; // scratch: the corners of the shaft being drawn, and its axis

        /// <summary>Wrap mesh data. <paramref name="bevelShare"/> is the largest share of a side that the bevels at its two ends may take together (0 to 1).</summary>
        public TowerHalf(Vector3[] vertices, Vector3[] normals, int[] triangles, float bevelShare)
        {
            _bevelShare = bevelShare;
            _normals = normals;
            _triangles = triangles;
            _corners = new int[vertices.Length];
            _upper = new bool[vertices.Length];
            _offsets = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 vertex = vertices[i];
                int corner = Mathf.RoundToInt(Mathf.Atan2(vertex.z, vertex.x) / (2f * HalfTurn) - 0.5f);
                float angle = (2 * corner + 1) * HalfTurn;
                var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float apothem = Vector2.Dot(new Vector2(vertex.x, vertex.z), outward) * Mathf.Cos(HalfTurn);
                _upper[i] = vertex.y > 0.5f;
                if (apothem < 0.5f)
                {
                    _hasTip = true;
                    _corners[i] = Axis;
                    _offsets[i] = vertex - new Vector3(0f, _upper[i] ? 1f : 0f, 0f);
                    continue;
                }
                bool footLine = apothem > 1.5f;
                _corners[i] = (corner + TowerShaft.Sides) % TowerShaft.Sides + (footLine ? TowerShaft.Sides : 0);
                Vector2 at = outward * ((footLine ? 2f : 1f) / Mathf.Cos(HalfTurn));
                _offsets[i] = vertex - new Vector3(at.x, _upper[i] ? 1f : 0f, at.y);
                var offset = new Vector2(_offsets[i].x, _offsets[i].z);
                // A side leaves the corner half a turn off square to `outward`, so this is the offset measured along the vertex's own side.
                float across = Mathf.Abs(offset.y * outward.x - offset.x * outward.y), inward = -Vector2.Dot(offset, outward);
                _reach = Mathf.Max(_reach, across * Mathf.Cos(HalfTurn) + inward * Mathf.Sin(HalfTurn));
                float past = across * Mathf.Sin(HalfTurn) - inward * Mathf.Cos(HalfTurn);
                if (past > _ledge + 1e-4f) _ledgeTop = 0f;
                _ledge = Mathf.Max(_ledge, past);
                if (past > _ledge - 1e-4f && !_upper[i]) _ledgeTop = Mathf.Max(_ledgeTop, _offsets[i].y);
            }
        }

        /// <summary>Distance from the axis to the furthest side of the piece when it is fitted to a shaft: past the shaft's own side for a cap.</summary>
        public float ApothemOn(TowerShaft shaft) => shaft.Apothem + _ledge * SizeOn(shaft);

        /// <summary>Height of the upper edge of that furthest side over the piece's foot: the eave of a cone.</summary>
        public float EdgeHeightOn(TowerShaft shaft) => _ledgeTop * SizeOn(shaft);

        private float SizeOn(TowerShaft shaft) => Mathf.Min(1f, _bevelShare * shaft.SideLength * 0.5f / _reach);

        /// <summary>Append the half, fitted to a shaft, between the heights <paramref name="bottom"/> and <paramref name="top"/>.</summary>
        public void Append(TowerShaft shaft, float bottom, float top, List<Vector3> vertices, List<Vector3> normals, List<int> triangles,
            TowerSplay splay = default)
        {
            float size = SizeOn(shaft);
            if (splay.StepOut > 0f) size = Mathf.Min(size, splay.LedgeShare * splay.StepOut / _ledge);
            // A corner stands where the lines of its two sides meet. A closed side lies deep enough in the shaft to hide its ledge too.
            float Distance(int side, float stepOut) => shaft.Apothem + ((splay.ClosedSides >> side & 1) != 0 ? -2f * _ledge * size : stepOut);
            for (int corner = 0; corner < Axis; corner++)
            {
                int side = corner % TowerShaft.Sides;
                float stepOut = corner < TowerShaft.Sides ? 0f : splay.StepOut, before = 2f * HalfTurn * side, after = before + 2f * HalfTurn;
                float a = Distance(side, stepOut), b = Distance((side + 1) % TowerShaft.Sides, stepOut);
                Fitted[corner] = new Vector2(a * Mathf.Sin(after) - b * Mathf.Sin(before), b * Mathf.Cos(before) - a * Mathf.Cos(after)) / Mathf.Sin(2f * HalfTurn);
            }
            float cos = Mathf.Cos(shaft.Turn), sin = Mathf.Sin(shaft.Turn);
            int first = vertices.Count;
            for (int i = 0; i < _offsets.Length; i++)
            {
                float x = Fitted[_corners[i]].x + _offsets[i].x * size, z = Fitted[_corners[i]].y + _offsets[i].z * size;
                vertices.Add(new Vector3(shaft.Centre.x + x * cos - z * sin, (_upper[i] ? top : bottom) + _offsets[i].y * size,
                    shaft.Centre.y + x * sin + z * cos));
                Vector3 n = _normals[i];
                // A slope that is stretched to the shaft's width and to another height turns its normal the other way round.
                if (_hasTip) n = new Vector3(n.x * (top - bottom), n.y * shaft.Apothem, n.z * (top - bottom)).normalized;
                normals.Add(new Vector3(n.x * cos - n.z * sin, n.y, n.x * sin + n.z * cos));
            }
            foreach (int index in _triangles) triangles.Add(first + index);
        }
    }

    /// <summary>
    /// The authored pieces of tower shafts (story 045, <c>production/epics/castle-architect/story-045-bevelled-towers.md</c>), one named
    /// slot per <see cref="TowerPiece"/>, filled by <c>TowerPieceImporter</c> from the FBX files of <c>tower_pieces.py</c>.
    /// <see cref="DualWallModuleSet.Towers"/> points to it, so towers follow the authored-walls switch. With a piece missing or invalid,
    /// towers are drawn procedurally.
    /// </summary>
    [CreateAssetMenu(fileName = "TowerPieces", menuName = "Castle Architect/Dual Tower Piece Set")]
    public sealed class DualTowerPieceSet : ScriptableObject
    {
        private const float Tolerance = 1e-4f;

        [Serializable]
        private struct Slot
        {
            public TowerPiece Piece;
            public Mesh Mesh;
        }

        [Tooltip("One mesh per tower piece. With a piece missing, towers are drawn procedurally.")]
        [SerializeField] private List<Slot> _slots = new List<Slot>();

        [Tooltip("One crenel of a crown, modelled like the walls' crenel.")]
        [SerializeField] private Mesh _crenel;

        [Tooltip("Largest allowed triangle count of one complete cap: a cone, or a crown with its crenels.")]
        [SerializeField, Range(50, 800)] private int _capTriangleBudget = 400;

        [Tooltip("Largest allowed triangle count of one piece, all eight sides of one half level.")]
        [SerializeField, Range(50, 800)] private int _triangleBudget = 200;

        [Tooltip("On a tower too narrow for full-size bevels: the largest share of a side that the bevels at its two ends take together.")]
        [SerializeField, Range(0.1f, 0.95f)] private float _bevelShare = 0.9f;

        private TowerHalf[] _halves; // by TowerPiece; null until read, null entries are unusable

        private WallDetailPiece _crenelPiece; // read with _halves

        /// <summary>Largest allowed triangle count of a piece; for a crown and a cone, of the complete cap.</summary>
        public int TriangleBudget(TowerPiece piece) => piece is TowerPiece.Crown or TowerPiece.Cone ? _capTriangleBudget : _triangleBudget;

        /// <summary>One crenel of a crown, fitted like the walls' <see cref="WallDetail.Crenel"/>; null when the set is not usable.</summary>
        public WallDetailPiece Crenel
        {
            get
            {
                if (_halves == null) Read();
                return _crenelPiece;
            }
        }

        /// <summary>Whether every piece exists and is valid. Pieces are read once; each problem logs one warning.</summary>
        public bool IsUsable
        {
            get
            {
                if (_halves == null) Read();
                return Array.IndexOf(_halves, null) < 0 && _crenelPiece != null;
            }
        }

        /// <summary>The half in a slot, or null when its mesh is missing or breaks <see cref="Validate"/>.</summary>
        public TowerHalf GetPiece(TowerPiece piece)
        {
            if (_halves == null) Read();
            return _halves[(int)piece];
        }

        /// <summary>The file and mesh name of a piece, shared with the Blender script.</summary>
        public static string PieceName(TowerPiece piece) => "Tower" + piece;

        /// <summary>The file name of <see cref="Crenel"/>, shared with the Blender script.</summary>
        public const string CrenelName = "TowerCrenel";

        /// <summary>What is wrong with a crown's crenel, or null: the rules of the walls' crenel, and eight of them on the ring within the budget of a cap.</summary>
        public static string ValidateCrenel(Mesh crenel, Mesh ring, int capTriangleBudget)
        {
            string problem = DualWallDetailSet.Validate(crenel, WallDetail.Crenel, capTriangleBudget);
            if (problem != null || ring == null) return problem;
            int cap = (ring.triangles.Length + TowerShaft.Sides * crenel.triangles.Length) / 3;
            return cap > capTriangleBudget ? $"a crown with its crenels has {cap} triangles, over the budget of {capTriangleBudget}" : null;
        }

        private void Read()
        {
            string fault = ValidateCrenel(_crenel, _slots.Find(slot => slot.Piece == TowerPiece.Crown).Mesh, _capTriangleBudget);
            if (fault != null) Debug.LogWarning($"Tower piece {CrenelName} of '{name}': {fault}; towers are drawn procedurally.", this);
            _crenelPiece = fault != null ? null : new WallDetailPiece(_crenel.vertices, _crenel.normals, _crenel.triangles,
                DualWallDetailSet.CagePlanes(WallDetail.Crenel), _bevelShare);
            _halves = new TowerHalf[Enum.GetValues(typeof(TowerPiece)).Length];
            for (int i = 0; i < _halves.Length; i++)
            {
                var piece = (TowerPiece)i;
                Mesh mesh = _slots.Find(slot => slot.Piece == piece).Mesh;
                string problem = Validate(mesh, piece, TriangleBudget(piece));
                if (problem != null) Debug.LogWarning($"Tower piece {PieceName(piece)} of '{name}': {problem}; towers are drawn procedurally.", this);
                else _halves[i] = new TowerHalf(mesh.vertices, mesh.normals, mesh.triangles, _bevelShare);
            }
        }

        /// <summary>
        /// What is wrong with the mesh of a piece, or null: it must be readable, one sub-mesh with normals, within the budget, fill the
        /// height from 0 to 1, have every face wound the way its normals point, and be closed except where the tower goes on.
        /// </summary>
        public static string Validate(Mesh mesh, TowerPiece piece, int triangleBudget)
        {
            if (mesh == null) return "has no mesh";
            if (!mesh.isReadable) return "Read/Write is off";
            if (mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles) return "is not a single triangle sub-mesh";
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            int[] triangles = mesh.triangles;
            if (normals.Length != vertices.Length) return "has no normals";
            if (triangles.Length / 3 > triangleBudget) return $"{triangles.Length / 3} triangles exceed the budget of {triangleBudget}";
            if (Mathf.Abs(mesh.bounds.min.y) > Tolerance || Mathf.Abs(mesh.bounds.max.y - 1f) > Tolerance)
                return $"spans the heights {mesh.bounds.min.y} to {mesh.bounds.max.y} instead of 0 to 1";
            bool openFoot = piece is TowerPiece.Joint or TowerPiece.Roof or TowerPiece.TopFlat, openTop = piece is TowerPiece.Joint or TowerPiece.Foot or TowerPiece.Underside;
            return DualWallDetailSet.FindFault(vertices, normals, triangles,
                (a, b) => (openFoot && Mathf.Max(a.y, b.y) < Tolerance) || (openTop && Mathf.Min(a.y, b.y) > 1f - Tolerance));
        }

        private void OnEnable() => InvalidateCache();

        private void OnValidate() => InvalidateCache();

        /// <summary>Forget the pieces read so far, so the next use reads the meshes again. Needed after a re-import.</summary>
        public void InvalidateCache() => _halves = null;
    }
}
