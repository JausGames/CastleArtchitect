using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Mouse placement for the dual-grid sandbox (story 031). Left click places a block on the grid vertex under the
    /// cursor, right click removes one, Ctrl+Z and Ctrl+Y undo and redo, and a line outline shows the vertex region
    /// that a placement would fill. Owns the <see cref="DualGridState"/> and binds it to the <see cref="DualGridView"/>.
    /// </summary>
    public sealed class DualGridPlacementController : MonoBehaviour
    {
        [SerializeField] private GridRenderer _gridRenderer;
        [SerializeField] private UnityEngine.Camera _viewCamera;
        [SerializeField] private DualGridView _view;
        [SerializeField] private BuildSettings _settings = new BuildSettings();
        [SerializeField] private Material _hoverMaterial;
        [SerializeField] private Color _hoverColor = new Color(1f, 0.85f, 0.25f);

        // What the pointer is over: the block it would remove and the empty vertex a placement would fill. A face whose
        // empty side lies off the grid has a solid vertex but no empty one.
        private struct Pick
        {
            public bool HasSolid;
            public VertexAddress Solid;
            public bool HasEmpty;
            public VertexAddress Empty;
        }

        private GridData _grid;
        private QuadTopology _topology;
        private DualGridState _state;
        private readonly Vector2[] _corners = new Vector2[4];
        private GameObject _hoverObject;
        private MeshFilter _hoverFilter;
        private Material _hoverInstance;
        private VertexAddress? _hoverTarget;

        /// <summary>The vertex occupancy being edited.</summary>
        public DualGridState State => _state;

        /// <summary>The reason the last click changed nothing, or <see cref="DualRefusal.None"/> if it succeeded.</summary>
        public DualRefusal LastRefusal { get; private set; }

        private void Start()
        {
            _grid = _gridRenderer.Data;
            _topology = new QuadTopology(_grid);
            _state = new DualGridState(_grid, _topology, _settings);
            _view.Bind(_grid, _topology, _state, _settings.BlockHeight, _gridRenderer.transform);

            _hoverObject = new GameObject("Dual Hover");
            _hoverObject.transform.SetParent(_gridRenderer.transform, false);
            _hoverFilter = _hoverObject.AddComponent<MeshFilter>();
            _hoverFilter.sharedMesh = new Mesh { name = "Dual Hover" };
            _hoverInstance = new Material(_hoverMaterial);
            if (_hoverInstance.HasProperty("_BaseColor")) _hoverInstance.SetColor("_BaseColor", _hoverColor);
            if (_hoverInstance.HasProperty("_Color")) _hoverInstance.SetColor("_Color", _hoverColor);
            _hoverObject.AddComponent<MeshRenderer>().sharedMaterial = _hoverInstance;
            _hoverObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_hoverFilter != null) Destroy(_hoverFilter.sharedMesh);
            if (_hoverInstance != null) Destroy(_hoverInstance);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null)
            {
                bool control = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
                if (control && keyboard.zKey.wasPressedThisFrame) { _state.Undo(); return; }
                if (control && keyboard.yKey.wasPressedThisFrame) { _state.Redo(); return; }
            }
            if (mouse == null) return;

            Pick pick = default;
            bool picked = !mouse.middleButton.isPressed && TryPick(mouse.position.ReadValue(), out pick);
            ShowHover(picked && pick.HasEmpty ? pick.Empty : (VertexAddress?)null);
            if (!picked) return;

            DualRefusal refusal;
            if (mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
            {
                if (pick.HasEmpty) _state.TryPlace(pick.Empty, out refusal);
                else refusal = DualRefusal.OffBoard;
            }
            else if (mouse.rightButton.wasPressedThisFrame && !mouse.leftButton.isPressed)
            {
                if (pick.HasSolid) _state.TryRemove(pick.Solid, out refusal);
                else refusal = DualRefusal.Empty;
            }
            else return;

            LastRefusal = refusal;
            if (refusal != DualRefusal.None) Debug.Log("Dual grid: refused, " + refusal);
        }

        // Nearest of: a top face (a plane y = k * BlockHeight inside a quarter whose block one level down is occupied and
        // whose own level is empty), a wall face of an occupied quarter, and the ground.
        private bool TryPick(Vector2 screenPosition, out Pick pick)
        {
            pick = default;
            if (screenPosition.x < 0f || screenPosition.y < 0f ||
                screenPosition.x >= Screen.width || screenPosition.y >= Screen.height) return false;
            Transform gridTransform = _gridRenderer.transform;
            Ray viewRay = _viewCamera.ScreenPointToRay(screenPosition);
            var ray = new Ray(gridTransform.InverseTransformPoint(viewRay.origin),
                gridTransform.InverseTransformDirection(viewRay.direction));
            float height = _settings.BlockHeight;
            float nearest = float.PositiveInfinity;

            for (int plane = 1; plane <= _state.LevelCap; plane++)
            {
                if (!new Plane(Vector3.up, new Vector3(0f, plane * height, 0f)).Raycast(ray, out float distance) ||
                    distance >= nearest) continue;
                Vector3 point = ray.GetPoint(distance);
                if (!TryNearestVertex(new Vector2(point.x, point.z), out int vertex)) continue;
                var solid = new VertexAddress(vertex, plane - 1);
                var empty = new VertexAddress(vertex, plane);
                if (!_state.Contains(solid) || _state.Contains(empty)) continue;
                nearest = distance;
                pick = new Pick { HasSolid = true, Solid = solid, HasEmpty = true, Empty = empty };
            }

            foreach (VertexAddress solid in _state.Occupied)
                foreach (int quad in _topology.GetVertexQuads(solid.VertexIndex))
                    TestWalls(ray, quad, solid, ref nearest, ref pick);

            if (GridRenderer.TryRaycastGround(_grid, ray, out int groundQuad, out float groundDistance) &&
                groundDistance < nearest)
            {
                Vector3 point = ray.GetPoint(groundDistance);
                int vertex = NearestVertexInQuad(groundQuad, new Vector2(point.x, point.z));
                pick = new Pick { HasEmpty = true, Empty = new VertexAddress(vertex, 0) };
                return true;
            }
            return pick.HasSolid;
        }

        // The wall faces of the occupied quarter at `solid` inside `quad`: toward each empty neighbouring quarter, and
        // along each grid-border edge (whose empty side is off the board).
        private void TestWalls(Ray ray, int quad, VertexAddress solid, ref float nearest, ref Pick pick)
        {
            int[] corners = _grid.Quads[quad];
            int corner = _state.CornerIndex(quad, solid.VertexIndex);
            int next = (corner + 1) % 4, previous = (corner + 3) % 4;
            FillCorners(quad);
            Vector2 cornerPoint = QuadMath.Bilinear(_corners, QuadMath.UnitCorner(corner));
            Vector2 nextMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(corner));
            Vector2 previousMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(previous));
            Vector2 centre = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);

            var nextVertex = new VertexAddress(corners[next], solid.Level);
            if (!_state.Contains(nextVertex))
                TestWall(ray, nextMid, centre, solid, true, nextVertex, ref nearest, ref pick);
            var previousVertex = new VertexAddress(corners[previous], solid.Level);
            if (!_state.Contains(previousVertex))
                TestWall(ray, centre, previousMid, solid, true, previousVertex, ref nearest, ref pick);
            if (_topology.GetNeighbor(quad, corner) < 0)
                TestWall(ray, cornerPoint, nextMid, solid, false, default, ref nearest, ref pick);
            if (_topology.GetNeighbor(quad, previous) < 0)
                TestWall(ray, previousMid, cornerPoint, solid, false, default, ref nearest, ref pick);
        }

        private void TestWall(Ray ray, Vector2 a, Vector2 b, VertexAddress solid, bool hasEmpty, VertexAddress empty,
            ref float nearest, ref Pick pick)
        {
            Vector2 origin = new Vector2(ray.origin.x, ray.origin.z);
            Vector2 direction = new Vector2(ray.direction.x, ray.direction.z);
            Vector2 along = b - a, toStart = a - origin;
            float denominator = Cross(direction, along);
            if (denominator == 0f) return;
            float distance = Cross(toStart, along) / denominator;
            float fraction = Cross(toStart, direction) / denominator;
            if (distance <= 0f || distance >= nearest || fraction < 0f || fraction > 1f) return;
            float y = ray.origin.y + distance * ray.direction.y;
            float floor = solid.Level * _settings.BlockHeight;
            if (y < floor || y > floor + _settings.BlockHeight) return;
            nearest = distance;
            pick = new Pick { HasSolid = true, Solid = solid, HasEmpty = hasEmpty, Empty = empty };
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private bool TryNearestVertex(Vector2 flat, out int vertex)
        {
            for (int quad = 0; quad < _grid.Quads.Count; quad++)
            {
                if (!QuadMath.ContainsPoint(_grid, quad, flat)) continue;
                vertex = NearestVertexInQuad(quad, flat);
                return true;
            }
            vertex = -1;
            return false;
        }

        private int NearestVertexInQuad(int quad, Vector2 flat)
        {
            FillCorners(quad);
            Vector2 unit = QuadMath.InverseBilinear(_corners, flat);
            return _grid.Quads[quad][QuadMath.NearestCorner(unit.x, unit.y)];
        }

        private void FillCorners(int quad)
        {
            int[] corners = _grid.Quads[quad];
            for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
        }

        private void ShowHover(VertexAddress? target)
        {
            if (target.Equals(_hoverTarget)) return;
            _hoverTarget = target;
            _hoverObject.SetActive(target.HasValue);
            if (!target.HasValue) return;

            VertexAddress vertex = target.Value;
            float bottom = vertex.Level * _settings.BlockHeight;
            float top = bottom + _settings.BlockHeight;
            var points = new List<Vector3>();
            var indices = new List<int>();

            // One outline segment: a loop edge at the bottom and top, and a post at each end.
            void Segment(Vector2 a, Vector2 b)
            {
                int start = points.Count;
                points.Add(new Vector3(a.x, bottom, a.y)); points.Add(new Vector3(b.x, bottom, b.y));
                points.Add(new Vector3(a.x, top, a.y)); points.Add(new Vector3(b.x, top, b.y));
                indices.AddRange(new[] { start, start + 1, start + 2, start + 3, start, start + 2, start + 1, start + 3 });
            }

            // The region's boundary inside each incident quad is its two half-midlines, plus any border half-edge.
            foreach (int quad in _topology.GetVertexQuads(vertex.VertexIndex))
            {
                int corner = _state.CornerIndex(quad, vertex.VertexIndex);
                int previous = (corner + 3) % 4;
                FillCorners(quad);
                Vector2 cornerPoint = QuadMath.Bilinear(_corners, QuadMath.UnitCorner(corner));
                Vector2 nextMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(corner));
                Vector2 previousMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(previous));
                Vector2 centre = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
                Segment(nextMid, centre);
                Segment(centre, previousMid);
                if (_topology.GetNeighbor(quad, corner) < 0) Segment(cornerPoint, nextMid);
                if (_topology.GetNeighbor(quad, previous) < 0) Segment(previousMid, cornerPoint);
            }

            Mesh mesh = _hoverFilter.sharedMesh;
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
            mesh.RecalculateBounds();
        }
    }
}
