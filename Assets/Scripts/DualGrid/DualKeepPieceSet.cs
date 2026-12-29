using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>The authored pieces of the square keep (story 049). Each name is a slot of <see cref="DualKeepPieceSet"/>.</summary>
    public enum KeepPiece
    {
        /// <summary>Lower half of a storey: closed flat foot, half the course groove on top (open).</summary>
        Course,

        /// <summary>Upper half of a storey: the other half of the course groove at its foot (open), a bevelled closed top.</summary>
        Ledge,

        /// <summary>One ledge of the keep's foot: a closed slab with bevelled top edges and corners.</summary>
        Step,

        /// <summary>A corner turret: a closed square post with bevelled top and upright edges.</summary>
        Turret,

        /// <summary>The roof: a bevelled rim on a closed flat underside and four flat slopes to the tip, on a cage of three planes across
        /// (the tip on the middle one) and two up (foot and tip).</summary>
        Roof
    }

    /// <summary>
    /// Where the square keep stands (story 049): its size and turn follow from the grid round its point alone, so building never moves or
    /// turns it, and the same point always gets the same square.
    /// </summary>
    public readonly struct KeepPlan
    {
        /// <summary>The keep's grid point (XZ).</summary>
        public readonly Vector2 Centre;

        /// <summary>Distance from the point to every side of the ground storey's body.</summary>
        public readonly float Apothem;

        /// <summary>Direction of the normal of side 0, in radians from x toward z.</summary>
        public readonly float Turn;

        private KeepPlan(Vector2 centre, float apothem, float turn)
        {
            Centre = centre;
            Apothem = apothem;
            Turn = turn;
        }

        /// <summary>Unit direction of the square's first axis (the normal of side 0).</summary>
        public Vector2 AxisU => new Vector2(Mathf.Cos(Turn), Mathf.Sin(Turn));

        /// <summary>Unit direction of the square's second axis (the normal of side 1).</summary>
        public Vector2 AxisW => new Vector2(-Mathf.Sin(Turn), Mathf.Cos(Turn));

        /// <summary>A point in the square's own frame (u along <see cref="AxisU"/>, w along <see cref="AxisW"/>), in the grid plane.</summary>
        public Vector2 At(float u, float w) => Centre + AxisU * u + AxisW * w;

        /// <summary>The outward normal of side <paramref name="side"/> (0 to 3, counter-clockwise from <see cref="AxisU"/>).</summary>
        public Vector2 Normal(int side)
        {
            float angle = Turn + Mathf.PI * 0.5f * side;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        /// <summary>The number of the side whose normal is nearest to <paramref name="direction"/>, 0 to 3.</summary>
        public int SideToward(Vector2 direction)
        {
            int side = Mathf.RoundToInt((Mathf.Atan2(direction.y, direction.x) - Turn) * 2f / Mathf.PI) % 4;
            return side < 0 ? side + 4 : side;
        }

        /// <summary>
        /// The keep at a grid point. Its body's area is <paramref name="size"/> times that of the point's dual polygon (the point's quarter
        /// of every quad round it; on the grid border, the area it would have all the way round), as a tower's (story 045), but never
        /// less than a square of apothem <paramref name="smallest"/>. Its turn follows the longest directions to the neighbouring points:
        /// each neighbour pulls the square's axes toward itself with the square of its distance, so on a stretched cell the sides line up
        /// with the long direction, and on a square cell with the grid lines.
        /// </summary>
        public static KeepPlan At(GridData grid, QuadTopology topology, int point, float size, float smallest)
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
                float angle = Mathf.Atan2(toward.y, toward.x) * 4f, weight = toward.sqrMagnitude;
                sin += Mathf.Sin(angle) * weight;
                cos += Mathf.Cos(angle) * weight;
            }
            float whole = covered > 0f ? Mathf.Abs(area) * size * 2f * Mathf.PI / covered : 0f;
            return new KeepPlan(centre, Mathf.Max(smallest, Mathf.Sqrt(whole) * 0.5f), Mathf.Atan2(sin, cos) / 4f);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }

    /// <summary>
    /// The authored pieces of the square keep (story 049, <c>production/epics/castle-architect/story-049-bevelled-keep.md</c>), one named slot
    /// per <see cref="KeepPiece"/>, filled by <c>KeepPieceImporter</c> from the FBX files of <c>tools/asset-pipeline/blender/keep_pieces.py</c>.
    /// Each piece is modelled on a cage, as the walls' details are (<see cref="WallDetailPiece"/>): the game moves the cage planes to where the
    /// keep needs them and every bevel and groove keeps its modelled size. <see cref="DualWallModuleSet.Keep"/> points to it, so the keep follows
    /// the authored-walls switch. With a piece missing or invalid the keep is drawn procedurally, as before story 049.
    /// </summary>
    [CreateAssetMenu(fileName = "KeepPieces", menuName = "Castle Architect/Dual Keep Piece Set")]
    public sealed class DualKeepPieceSet : ScriptableObject
    {
        private const float Tolerance = 1e-4f;

        [Serializable]
        private struct Slot
        {
            public KeepPiece Piece;
            public Mesh Mesh;
        }

        [Tooltip("One mesh per keep piece. With a piece missing, the keep is drawn procedurally.")]
        [SerializeField] private List<Slot> _slots = new List<Slot>();

        [Tooltip("Largest allowed triangle count of one piece.")]
        [SerializeField, Range(20, 400)] private int _triangleBudget = 100;

        [Tooltip("Largest allowed triangle count of a whole keep of four storeys, crenels and roof included (story 049 AC-9).")]
        [SerializeField, Range(1000, 8000)] private int _keepTriangleBudget = 4000;

        [Tooltip("On a keep part too small for full-size bevels: the largest share of a side that the bevels at its two ends take together.")]
        [SerializeField, Range(0.1f, 0.95f)] private float _bevelShare = 0.9f;

        private WallDetailPiece[] _pieces; // by KeepPiece; null until read, null entries are unusable

        /// <summary>Largest allowed triangle count of one piece.</summary>
        public int TriangleBudget => _triangleBudget;

        /// <summary>Largest allowed triangle count of a whole four-storey keep (story 049 AC-9).</summary>
        public int KeepTriangleBudget => _keepTriangleBudget;

        /// <summary>Whether every piece exists and is valid. Pieces are read once; each problem logs one warning.</summary>
        public bool IsUsable
        {
            get
            {
                if (_pieces == null) Read();
                return Array.IndexOf(_pieces, null) < 0;
            }
        }

        /// <summary>The piece in a slot, or null when its mesh is missing or breaks <see cref="Validate"/>.</summary>
        public WallDetailPiece GetPiece(KeepPiece piece)
        {
            if (_pieces == null) Read();
            return _pieces[(int)piece];
        }

        /// <summary>The file and mesh name of a piece, shared with the Blender script.</summary>
        public static string PieceName(KeepPiece piece) => "Keep" + piece;

        /// <summary>The cage of a piece: the number of planes on each axis.</summary>
        public static Vector3Int CagePlanes(KeepPiece piece) => piece == KeepPiece.Roof ? new Vector3Int(3, 2, 3) : new Vector3Int(2, 2, 2);

        /// <summary>Whether a piece is open on its foot plane (y = 0) or its top plane (y = 1), where the other half of a storey goes on.</summary>
        public static bool OpenFoot(KeepPiece piece) => piece == KeepPiece.Ledge;

        /// <summary>Whether a piece is open on its top plane, where the upper half of its storey goes on.</summary>
        public static bool OpenTop(KeepPiece piece) => piece == KeepPiece.Course;

        private void Read()
        {
            _pieces = new WallDetailPiece[Enum.GetValues(typeof(KeepPiece)).Length];
            for (int i = 0; i < _pieces.Length; i++)
            {
                var piece = (KeepPiece)i;
                Mesh mesh = _slots.Find(slot => slot.Piece == piece).Mesh;
                string problem = Validate(mesh, piece, _triangleBudget);
                if (problem != null) Debug.LogWarning($"Keep piece {PieceName(piece)} of '{name}': {problem}; the keep is drawn procedurally.", this);
                else _pieces[i] = new WallDetailPiece(mesh.vertices, mesh.normals, mesh.triangles, CagePlanes(piece), _bevelShare);
            }
        }

        /// <summary>
        /// What is wrong with the mesh of a piece, or null: it must be readable, one sub-mesh with normals, within the budget, fill its cage,
        /// have every face wound the way its normals point, and be closed except on the plane where the other half of its storey goes on.
        /// </summary>
        public static string Validate(Mesh mesh, KeepPiece piece, int triangleBudget)
        {
            if (mesh == null) return "has no mesh";
            if (!mesh.isReadable) return "Read/Write is off";
            if (mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles) return "is not a single triangle sub-mesh";
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            int[] triangles = mesh.triangles;
            if (normals.Length != vertices.Length) return "has no normals";
            if (triangles.Length / 3 > triangleBudget) return $"{triangles.Length / 3} triangles exceed the budget of {triangleBudget}";
            Vector3 size = CagePlanes(piece) - Vector3Int.one;
            if (mesh.bounds.min.magnitude > Tolerance || (mesh.bounds.max - size).magnitude > Tolerance)
                return $"spans {mesh.bounds.min} to {mesh.bounds.max} instead of its cage, (0, 0, 0) to {size}";
            bool openFoot = OpenFoot(piece), openTop = OpenTop(piece);
            return DualWallDetailSet.FindFault(vertices, normals, triangles,
                (a, b) => (openFoot && Mathf.Max(a.y, b.y) < Tolerance) || (openTop && Mathf.Min(a.y, b.y) > size.y - Tolerance));
        }

        private void OnEnable() => InvalidateCache();

        private void OnValidate() => InvalidateCache();

        /// <summary>Forget the pieces read so far, so the next use reads the meshes again. Needed after a re-import.</summary>
        public void InvalidateCache() => _pieces = null;
    }
}
