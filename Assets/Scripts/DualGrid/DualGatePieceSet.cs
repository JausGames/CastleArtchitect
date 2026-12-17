using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>The authored stone pieces of a gatehouse (story 046, slice 1).</summary>
    public enum GateStonePiece
    {
        /// <summary>The bevelled block, its round arch void, passage vault and horizontal course grooves.</summary>
        Block,

        /// <summary>The raised moulding around the arch, on both faces and down both jambs.</summary>
        Ring,

        /// <summary>Three timber planks filling the round opening.</summary>
        Door,

        /// <summary>The two iron straps across the timber door.</summary>
        DoorBands,

        /// <summary>One bevelled 0.05-square iron bar, repeated to make the portcullis.</summary>
        PortcullisBar
    }

    /// <summary>
    /// A read-once authored gate piece, modelled about the origin from x = -1 to 1, y = 0 to 1 and z = -0.5 to 0.5.
    /// It is fitted to the gate chord at draw time. The opening and moulding therefore remain one authored shape while the block
    /// follows the irregular grid's width and depth.
    /// </summary>
    public sealed class GateStoneMesh
    {
        private readonly GateStonePiece _piece;
        private readonly Vector3[] _vertices;
        private readonly Vector3[] _normals;
        private readonly int[] _triangles;
        private readonly float _modelOpeningRadius;
        private readonly float _modelSpring;
        private readonly float _ringWidth;
        private readonly float _featureReach;
        private readonly float[] _modelX;
        private readonly float[] _fittedX = new float[5];
        private readonly float[] _modelY;
        private readonly float[] _fittedY = new float[5];
        private readonly float[] _modelDoorX;
        private readonly float[] _fittedDoorX = new float[4];
        private readonly float[] _modelDoorY;
        private readonly float[] _fittedDoorY = new float[3];

        public GateStoneMesh(GateStonePiece piece, Mesh mesh, float modelOpeningRadius, float modelSpring, float ringWidth, float featureReach)
        {
            _piece = piece;
            _vertices = mesh.vertices;
            _normals = mesh.normals;
            _triangles = mesh.triangles;
            _modelOpeningRadius = modelOpeningRadius;
            _modelSpring = modelSpring;
            _ringWidth = ringWidth;
            _featureReach = featureReach;
            _modelX = new[] { -1f, -modelOpeningRadius, 0f, modelOpeningRadius, 1f };
            _modelY = new[] { 0f, modelSpring, 0.5f, modelSpring + modelOpeningRadius, 1f };
            _modelDoorX = new[] { -modelOpeningRadius, -modelOpeningRadius / 3f, modelOpeningRadius / 3f, modelOpeningRadius };
            _modelDoorY = new[] { 0f, modelSpring, modelSpring + modelOpeningRadius };
        }

        /// <summary>Number of triangles contributed by this piece.</summary>
        public int TriangleCount => _triangles.Length / 3;

        /// <summary>Append this piece fitted to a gatehouse frame.</summary>
        public void Append(Vector2 centre, Vector2 along, Vector2 outward, float halfWidth, float halfDepth, float openingRadius,
            float spring, float ground, float height,
            List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
            => AppendFitted(centre, along, outward, halfWidth, halfDepth, openingRadius, spring, ground, height, 0f, false,
                vertices, normals, triangles);

        /// <summary>Append a door or its hardware at a fixed depth inside the fitted opening.</summary>
        public void AppendAtDepth(Vector2 centre, Vector2 along, Vector2 outward, float halfWidth, float halfDepth, float openingRadius,
            float spring, float ground, float height, float depthPosition,
            List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
            => AppendFitted(centre, along, outward, halfWidth, halfDepth, openingRadius, spring, ground, height, depthPosition, true,
                vertices, normals, triangles);

        private void AppendFitted(Vector2 centre, Vector2 along, Vector2 outward, float halfWidth, float halfDepth, float openingRadius,
            float spring, float ground, float height, float depthPosition, bool atDepth,
            List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            int first = vertices.Count;
            Vector3 origin = new Vector3(centre.x, ground, centre.y);
            Vector3 xAxis = new Vector3(along.x, 0f, along.y);
            Vector3 zAxis = new Vector3(outward.x, 0f, outward.y);
            _fittedX[0] = -halfWidth;
            _fittedX[1] = -openingRadius;
            _fittedX[2] = 0f;
            _fittedX[3] = openingRadius;
            _fittedX[4] = halfWidth;
            _fittedY[0] = 0f;
            _fittedY[1] = spring;
            _fittedY[2] = height * 0.5f;
            _fittedY[3] = spring + openingRadius;
            _fittedY[4] = height;
            _fittedDoorX[0] = -openingRadius;
            _fittedDoorX[1] = -openingRadius / 3f;
            _fittedDoorX[2] = openingRadius / 3f;
            _fittedDoorX[3] = openingRadius;
            _fittedDoorY[0] = 0f;
            _fittedDoorY[1] = spring;
            _fittedDoorY[2] = spring + openingRadius;
            for (int i = 0; i < _vertices.Length; i++)
            {
                Vector3 p = Fit(_vertices[i], halfWidth, halfDepth, openingRadius, spring, height, depthPosition, atDepth);
                vertices.Add(origin + new Vector3(along.x * p.x + outward.x * p.z, p.y, along.y * p.x + outward.y * p.z));

                // Fitting moves feature planes and preserves offsets from them; it does not scale those offsets. The arch keeps its
                // polar angle too, so the authored local normal remains correct and only needs the gate's turn in XZ.
                Vector3 n = _normals[i];
                normals.Add(new Vector3(along.x * n.x + outward.x * n.z, n.y, along.y * n.x + outward.y * n.z));
            }
            // `outward` is deliberately turned toward the castle exterior. Depending on the ordering of the two wall points this
            // can reflect, rather than rotate, the authored (x, up, z) frame. A reflected mesh needs the winding of every triangle
            // reversed: otherwise its visible door/upright faces are culled and the surviving inside faces receive backwards light.
            AppendTriangles(first, Vector3.Dot(Vector3.Cross(xAxis, Vector3.up), zAxis) < 0f, triangles);
        }

        /// <summary>
        /// Append the canonical portcullis bar between two end planes. Its 0.05-square cross-section and 0.006 bevel stay in world units;
        /// only the span between its end bevels changes. <paramref name="longAxis"/>, <paramref name="widthAxis"/> and
        /// <paramref name="depthAxis"/> are an orthonormal local frame.
        /// </summary>
        public void AppendBar(Vector3 foot, Vector3 longAxis, Vector3 widthAxis, Vector3 depthAxis, float length,
            List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            int first = vertices.Count;
            for (int i = 0; i < _vertices.Length; i++)
            {
                Vector3 p = _vertices[i];
                float along = FitTwoPlanes(p.y, 0f, 1f, 0f, length);
                vertices.Add(foot + longAxis * along + widthAxis * p.x + depthAxis * p.z);
                Vector3 n = _normals[i];
                normals.Add((longAxis * n.y + widthAxis * n.x + depthAxis * n.z).normalized);
            }
            // The canonical bar's axes are (width x, long y, depth z). Horizontal bars swap the first two world axes, while a
            // gate's exterior-facing basis can itself be reflected, so derive winding from the complete mapping in both poses.
            AppendTriangles(first, Vector3.Dot(Vector3.Cross(widthAxis, longAxis), depthAxis) < 0f, triangles);
        }

        private void AppendTriangles(int first, bool reverse, List<int> triangles)
        {
            for (int i = 0; i < _triangles.Length; i += 3)
            {
                triangles.Add(first + _triangles[i]);
                triangles.Add(first + _triangles[i + (reverse ? 2 : 1)]);
                triangles.Add(first + _triangles[i + (reverse ? 1 : 2)]);
            }
        }

        private Vector3 Fit(Vector3 vertex, float halfWidth, float halfDepth, float openingRadius, float spring, float height,
            float depthPosition, bool atDepth)
        {
            float x, y;
            if (_piece == GateStonePiece.Ring)
            {
                // The legs keep their distance from the jamb and stretch only between their rounded foot and the spring. Above the
                // spring every point keeps its radial offset from the authored round arch, so ring width stays modelled and the arch
                // cannot become an ellipse.
                if (vertex.y >= _modelSpring - _ringWidth)
                {
                    float dx = vertex.x;
                    float dy = vertex.y - _modelSpring;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float fitted = openingRadius + (radius - _modelOpeningRadius);
                    float scale = fitted / Mathf.Max(radius, 1e-4f);
                    x = dx * scale;
                    y = spring + dy * scale;
                }
                else
                {
                    x = Mathf.Sign(vertex.x) * (openingRadius + (Mathf.Abs(vertex.x) - _modelOpeningRadius));
                    y = FitTwoPlanes(vertex.y, 0f, _modelSpring, 0f, spring);
                }
            }
            else if (_piece == GateStonePiece.Door)
            {
                x = NearestPlane(vertex.x, _modelDoorX, _fittedDoorX);
                y = NearestPlane(vertex.y, _modelDoorY, _fittedDoorY);
                float dx = vertex.x;
                float dy = vertex.y - _modelSpring;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                if (vertex.y >= _modelSpring - _featureReach &&
                    Mathf.Abs(radius - _modelOpeningRadius) <= _featureReach)
                {
                    float fitted = openingRadius + (radius - _modelOpeningRadius);
                    float scale = fitted / Mathf.Max(radius, 1e-4f);
                    x = dx * scale;
                    y = spring + dy * scale;
                }
            }
            else if (_piece == GateStonePiece.DoorBands)
            {
                x = FitTwoPlanes(vertex.x, -_modelOpeningRadius, _modelOpeningRadius, -openingRadius, openingRadius);
                float centre = vertex.y < 0.24f ? 0.16f : 0.32f;
                float fittedCentre = spring * (centre < 0.24f ? 0.4f : 0.8f);
                y = fittedCentre + vertex.y - centre;
            }
            else
            {
                // Generic stone follows semantic planes. An offset from an outer edge, jamb, centre, course, spring, crown or top
                // remains the same number of world units; only the span between those offsets changes.
                x = NearestPlane(vertex.x, _modelX, _fittedX);
                y = NearestPlane(vertex.y, _modelY, _fittedY);

                float dx = vertex.x;
                float dy = vertex.y - _modelSpring;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                // The boolean bevel around the reveal lies within featureReach of the canonical circle. Map it radially, preserving
                // its offset from the opening, while the spandrel between that reveal and the movable top/course planes stretches.
                if (vertex.y >= _modelSpring - _featureReach &&
                    Mathf.Abs(radius - _modelOpeningRadius) <= _featureReach)
                {
                    float fitted = openingRadius + (radius - _modelOpeningRadius);
                    float scale = fitted / Mathf.Max(radius, 1e-4f);
                    x = dx * scale;
                    y = spring + dy * scale;
                }
            }
            float z = atDepth ? depthPosition + vertex.z
                : FitTwoPlanes(vertex.z, -0.5f, 0.5f, -halfDepth, halfDepth);
            return new Vector3(x, y, z);
        }

        private static float FitTwoPlanes(float value, float modelA, float modelB, float fittedA, float fittedB) =>
            Mathf.Abs(value - modelA) <= Mathf.Abs(value - modelB) ? fittedA + value - modelA : fittedB + value - modelB;

        private static float NearestPlane(float value, float[] model, float[] fitted)
        {
            int nearest = 0;
            float distance = Mathf.Abs(value - model[0]);
            for (int i = 1; i < model.Length; i++)
            {
                float next = Mathf.Abs(value - model[i]);
                if (next >= distance) continue;
                nearest = i;
                distance = next;
            }
            return fitted[nearest] + value - model[nearest];
        }
    }

    /// <summary>
    /// Authored gatehouse stone generated by <c>tools/asset-pipeline/blender/gate_pieces.py</c>. The set is linked from
    /// <see cref="DualWallModuleSet"/>, so the authored-walls switch also controls gates. Missing or invalid pieces fall back to
    /// the story-017 procedural gatehouse without changing its mesh.
    /// </summary>
    [CreateAssetMenu(fileName = "GatePieces", menuName = "Castle Architect/Dual Gate Piece Set")]
    public sealed class DualGatePieceSet : ScriptableObject
    {
        [Serializable]
        private struct Slot
        {
            public GateStonePiece Piece;
            public Mesh Mesh;
        }

        [Tooltip("One mesh per stone piece. A missing piece makes gatehouses fall back to their procedural mesh.")]
        [SerializeField] private List<Slot> _slots = new List<Slot>();

        [Tooltip("Largest allowed triangle count of a complete gatehouse, without crenels.")]
        [SerializeField, Range(100, 1200)] private int _gatehouseTriangleBudget = 1200;

        [Tooltip("Largest allowed triangle count of a plain gate, without crenels.")]
        [SerializeField, Range(100, 800)] private int _plainGateTriangleBudget = 800;

        [Tooltip("Most copies of PortcullisBar a gatehouse may draw: five uprights and two crossbars.")]
        [SerializeField, Range(1, 15)] private int _maxPortcullisBars = 7;

        [Tooltip("Radius of the round opening in the Blender model, before it is fitted to the grid.")]
        [SerializeField, Range(0.1f, 0.8f)] private float _modelOpeningRadius = 0.45f;

        [Tooltip("Height at which the round arch starts in the Blender model.")]
        [SerializeField, Range(0.1f, 0.8f)] private float _modelSpring = 0.4f;

        [Tooltip("Modelled width of the raised arch moulding. Also reserved above the fitted opening so it stays below the roof bevel.")]
        [SerializeField, Range(0.05f, 0.2f)] private float _ringWidth = 0.07f;

        [Tooltip("Largest modelled offset belonging to the reveal bevel around the arch.")]
        [SerializeField, Range(0.01f, 0.15f)] private float _featureReach = 0.075f;

        private GateStoneMesh[] _pieces;

        /// <summary>Largest allowed triangle count of the complete gatehouse stone, without crenels.</summary>
        public int GatehouseTriangleBudget => _gatehouseTriangleBudget;

        /// <summary>Largest allowed triangle count of a plain gate, without crenels.</summary>
        public int PlainGateTriangleBudget => _plainGateTriangleBudget;

        /// <summary>Most portcullis bar copies included in the complete-gatehouse budget.</summary>
        public int MaxPortcullisBars => _maxPortcullisBars;

        /// <summary>The fitted opening leaves at least this much stone over its crown for the moulding.</summary>
        public float RingWidth => _ringWidth;

        /// <summary>File and mesh name shared with the Blender generator.</summary>
        public static string PieceName(GateStonePiece piece) => "GateStone" + piece;

        /// <summary>The imported mesh before it is wrapped, for the importer and validations.</summary>
        public Mesh RawMesh(GateStonePiece piece)
        {
            foreach (Slot slot in _slots)
                if (slot.Piece == piece) return slot.Mesh;
            return null;
        }

        /// <summary>Whether all stone pieces are present, valid, and together within the complete-gatehouse budget.</summary>
        public bool IsUsable
        {
            get
            {
                if (_pieces == null) Read();
                return Array.IndexOf(_pieces, null) < 0;
            }
        }

        /// <summary>A fitted stone piece; callers first check <see cref="IsUsable"/>.</summary>
        public GateStoneMesh GetPiece(GateStonePiece piece)
        {
            if (_pieces == null) Read();
            return _pieces[(int)piece];
        }

        /// <summary>What is wrong with one imported piece, or null.</summary>
        public static string Validate(Mesh mesh, GateStonePiece piece)
        {
            if (mesh == null) return "has no mesh";
            if (!mesh.isReadable) return "Read/Write is off";
            if (mesh.subMeshCount != 1 || mesh.GetTopology(0) != MeshTopology.Triangles) return "is not one triangle sub-mesh";
            if (mesh.normals.Length != mesh.vertexCount) return "has no vertex normals";
            Bounds bounds = mesh.bounds;
            bool wrongBounds;
            switch (piece)
            {
                case GateStonePiece.Block:
                    wrongBounds = bounds.min.x > -0.95f || bounds.max.x < 0.95f || bounds.min.y > 0.01f || bounds.max.y < 0.95f ||
                        bounds.min.z > -0.49f || bounds.max.z < 0.49f;
                    break;
                case GateStonePiece.Ring:
                    wrongBounds = bounds.min.x > -ValidationOpeningRadius || bounds.max.x < ValidationOpeningRadius ||
                        bounds.min.y > 0.01f || bounds.max.y < ValidationSpring + ValidationOpeningRadius ||
                        bounds.min.z > -0.5f || bounds.max.z < 0.5f;
                    break;
                case GateStonePiece.Door:
                    wrongBounds = bounds.min.x > -ValidationOpeningRadius * 0.9f || bounds.max.x < ValidationOpeningRadius * 0.9f ||
                        bounds.min.y > 0.01f || bounds.max.y < ValidationSpring + ValidationOpeningRadius * 0.9f ||
                        bounds.size.z < 0.03f;
                    break;
                case GateStonePiece.DoorBands:
                    wrongBounds = bounds.min.x > -ValidationOpeningRadius * 0.9f || bounds.max.x < ValidationOpeningRadius * 0.9f ||
                        bounds.min.y < 0.1f || bounds.max.y > ValidationSpring ||
                        bounds.min.z < 0.015f || bounds.max.z > 0.055f || bounds.size.z < 0.025f;
                    break;
                default: // the bar is 0.05 square and one model unit long
                    wrongBounds = bounds.min.y > 0.01f || bounds.max.y < 0.99f || bounds.size.x < 0.049f || bounds.size.z < 0.049f;
                    break;
            }
            if (wrongBounds) return $"breaks the canonical {piece} bounds contract: {bounds.min} to {bounds.max}";
            string fault = DualWallDetailSet.FindFault(mesh.vertices, mesh.normals, mesh.triangles, (a, b) => false);
            if (fault != null) return fault;
            return null;
        }

        private const float ValidationOpeningRadius = 0.45f;
        private const float ValidationSpring = 0.4f;

        private void Read()
        {
            var values = (GateStonePiece[])Enum.GetValues(typeof(GateStonePiece));
            _pieces = new GateStoneMesh[values.Length];
            int plainTriangles = 0, barTriangles = 0;
            foreach (GateStonePiece piece in values)
            {
                Mesh mesh = RawMesh(piece);
                string problem = Validate(mesh, piece);
                if (problem != null)
                {
                    Debug.LogWarning($"Gate piece {PieceName(piece)} of '{name}': {problem}; gatehouses are drawn procedurally.", this);
                    continue;
                }
                if (piece == GateStonePiece.PortcullisBar) barTriangles = mesh.triangles.Length / 3;
                else plainTriangles += mesh.triangles.Length / 3;
                _pieces[(int)piece] = new GateStoneMesh(piece, mesh, _modelOpeningRadius, _modelSpring, _ringWidth, _featureReach);
            }
            int gatehouseTriangles = plainTriangles + barTriangles * _maxPortcullisBars;
            if (plainTriangles <= _plainGateTriangleBudget && gatehouseTriangles <= _gatehouseTriangleBudget) return;
            Debug.LogWarning($"Gate pieces of '{name}' make a {plainTriangles}-triangle plain gate (budget {_plainGateTriangleBudget}) and " +
                $"a {gatehouseTriangles}-triangle complete gatehouse (budget {_gatehouseTriangleBudget}); gateways are drawn procedurally.", this);
            Array.Clear(_pieces, 0, _pieces.Length);
        }

        private void OnEnable() => InvalidateCache();
        private void OnValidate() => InvalidateCache();

        /// <summary>Forget wrapped meshes after an import.</summary>
        public void InvalidateCache() => _pieces = null;
    }
}
