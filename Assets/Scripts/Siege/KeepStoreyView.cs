using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Draws the growing keep (story 023, <c>design/game-brief.md</c> expansion item 21, art bible 4.3). The keep's own block is
    /// the dual mesh's. On top of it each storey the castle has earned (<see cref="HealthModel.KeepStoreys"/>) is a prism of the
    /// keep point's real footprint (the dual polygon of edge midpoints and quad centres round the point, as
    /// <c>DualCastleView.AddPlinth</c> uses), scaled about the point by <c>(1 - step_inset)</c> per storey, so each sits fully
    /// inside the one below with an even ledge. The cap is the top storey's footprint scaled by <c>(1 + cap_overhang)</c>, in
    /// Verdigris; the storeys use the keep's own material. One mesh with flat-shaded faces, rebuilt only when the storeys, the keep
    /// point, its ground, whether the cap is free or the cutaway's plane (story 025, which the mesh stops at) change. The pennant is drawn by <see cref="HealthDamageView"/> from
    /// <see cref="GetPole"/>. Look values: <see cref="SiegeLookSettings.KeepLook"/>.
    /// Story 049: with authored walls on and the keep's pieces usable, the square bevelled keep is drawn by <see cref="DualCastleView"/> from
    /// the storeys and looks this view hands it (<see cref="DualCastleView.SetKeepLayout"/>), and this view draws nothing itself.
    /// </summary>
    public sealed class KeepStoreyView : MonoBehaviour
    {
        private const float CutTolerance = 1e-4f; // rounding slack when a storey ends exactly on the cut plane

        private SiegeDirector _director;
        private GridRenderer _grid;
        private VertexCastleState _castle;
        private CutawayState _cutaway;
        private DualCastleView _view; // story 049: draws the authored keep
        private Mesh _mesh;
        private readonly List<Vector2> _footprint = new List<Vector2>();
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<int> _storeyTriangles = new List<int>();
        private readonly List<int> _capTriangles = new List<int>();
        private readonly List<int> _cutTriangles = new List<int>();
        // What the mesh shows now.
        private int _drawnStoreys;
        private VertexAddress _drawnKeep;
        private float _drawnBottom;
        private bool _drawnCap;
        private float _drawnPlane;
        private bool _drawnAuthored;

        /// <summary>Start following the castle and draw its keep now.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid)
        {
            _director = director;
            _grid = grid;
            _castle = director.Placement.VertexState;
            _view = FindFirstObjectByType<DualCastleView>();
            _mesh = new Mesh { name = "Keep storeys" };
            var body = new GameObject("Keep Storeys");
            body.transform.SetParent(grid.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            body.AddComponent<MeshRenderer>().sharedMaterials =
                new[] { director.Placement.Palette.Keep.Material, CastleVisualStyle.Verdigris, director.Placement.CutCapMaterial };
            _castle.StateChanged += Rebuild;
            _cutaway = director.Placement.Cutaway;
            _cutaway.Changed += Rebuild;
            Rebuild();
        }

        private void OnDestroy()
        {
            if (_castle != null) _castle.StateChanged -= Rebuild;
            if (_cutaway != null) _cutaway.Changed -= Rebuild;
            if (_mesh != null) Destroy(_mesh);
        }

        /// <summary>
        /// The pennant pole in grid-local height. It starts at the top of the keep (cap included), or at the top of whatever
        /// stands on the keep's point above it, and ends <c>pole_margin</c> blocks above the highest of that and the tallest tower
        /// top (art bible 4.3: the keep is the tallest silhouette, so where a tower is higher the pole carries the pennant
        /// above it).
        /// </summary>
        public void GetPole(out float baseHeight, out float topHeight)
        {
            baseHeight = Mathf.Max(KeepTop(), StackTopOnKeepPoint());
            topHeight = Mathf.Max(baseHeight, TallestTowerTop()) + _director.Look.Keep.pole_margin * _director.Placement.BlockHeight;
        }

        /// <summary>Height of the top of the keep's highest storey, or of its cap when one is drawn, in grid-local units; of the authored keep's
        /// turrets, or its top storey when a block stands on it (story 049).</summary>
        public float KeepTop()
        {
            if (Authored) return _view.KeepTopHeight();
            SiegeLookSettings.KeepLook look = _director.Look.Keep;
            float height = _director.Placement.BlockHeight;
            int storeys = _director.Health.KeepStoreys;
            return KeepBottom() + height + (storeys - 1) * look.storey_height * height +
                (CapFree(storeys) ? look.cap_height * height : 0f);
        }

        /// <summary>
        /// Height of the highest point of any tower, in grid-local units; zero when there is no tower. Story 049 (item 6): a tower's crown or
        /// cone and its pennant count too, so the keep's flag stays above every tower, cone and pennant on the board.
        /// </summary>
        public float TallestTowerTop()
        {
            float tallest = 0f, height = _director.Placement.BlockHeight;
            int pennantFrom = _director.Look.Decor.banner_min_height;
            float pennant = _director.Look.Decor.pennant_height * height;
            foreach (var block in _castle.Blocks)
            {
                if (_castle.Classify(block.Key) != CellShape.Tower) continue;
                float top = LevelBottom(block.Key) + height;
                var above = new VertexAddress(block.Key.VertexIndex, block.Key.Level + 1);
                if (!_castle.Contains(above))
                {
                    // The tower's top block: its cap, and the pennant of story 030 on a tower at least banner_min_height blocks tall.
                    top += _director.Placement.TowerCapTop(block.Key);
                    if (block.Key.Level + 1 >= pennantFrom) top += pennant;
                }
                tallest = Mathf.Max(tallest, top);
            }
            return tallest;
        }

        // Top of the highest block or column above the keep's top storey on the keep's own point; zero when there is none.
        private float StackTopOnKeepPoint()
        {
            VertexAddress keep = _castle.KeepVertex;
            float top = 0f;
            for (int level = keep.Level + _director.Health.KeepStoreys; level < _castle.LevelCap; level++)
            {
                var above = new VertexAddress(keep.VertexIndex, level);
                if (_castle.Contains(above) || _castle.IsColumn(above))
                    top = LevelBottom(above) + _director.Placement.BlockHeight;
            }
            return top;
        }

        // The cap sits on the top storey unless a block or column is directly on it.
        private bool CapFree(int storeys)
        {
            VertexAddress keep = _castle.KeepVertex;
            var above = new VertexAddress(keep.VertexIndex, keep.Level + storeys);
            return !_castle.Contains(above) && !_castle.IsColumn(above);
        }

        private float LevelBottom(VertexAddress vertex) =>
            _castle.GroundLevel(vertex.VertexIndex) * _grid.Data.TerrainLevelHeight +
            vertex.Level * _director.Placement.BlockHeight;

        private float KeepBottom() => LevelBottom(_castle.KeepVertex);

        // Story 049: whether the dual view draws the authored keep.
        private bool Authored => _view != null && _view.DrawsAuthoredKeep;

        // Story 049: the storeys and looks of the authored keep, from the keep group of SiegeLookData.json.
        private KeepLayout Layout()
        {
            SiegeLookSettings.KeepLook look = _director.Look.Keep;
            return new KeepLayout
            {
                Storeys = _director.Health.KeepStoreys, StoreyHeight = look.storey_height, StepInset = look.authored_step_inset, Size = look.size,
                SmallestApothem = look.smallest_apothem, FootOut = look.foot_out, FootHeight = look.foot_height, FootUpperOut = look.foot_upper_out,
                FootUpperHeight = look.foot_upper_height, TurretWidth = look.turret_width, TurretOut = look.turret_out, TurretRise = look.turret_rise,
                CrenelWidth = look.crenel_width, CrenelGap = look.crenel_gap, CrenelDepth = look.crenel_depth, CrenelHeight = look.crenel_height,
                CrenelSink = look.crenel_sink, RoofHeight = look.roof_height, RoofGap = look.roof_gap, DoorWidth = look.door_width,
                DoorHeight = look.door_height, DoorFrame = look.door_frame, DoorReach = look.door_reach, WindowWidth = look.window_width,
                WindowHeight = look.window_height, WindowOut = look.window_out
            };
        }

        private void Rebuild()
        {
            if (_view != null) _view.SetKeepLayout(Layout());
            bool authored = Authored;
            if (authored)
            {
                if (!_drawnAuthored) _mesh.Clear();
                _drawnAuthored = true;
                _drawnStoreys = 0; // draw again when the authored keep goes away
                return;
            }
            _drawnAuthored = false;
            VertexAddress keep = _castle.KeepVertex;
            int storeys = _director.Health.KeepStoreys;
            bool cap = CapFree(storeys);
            float bottom = KeepBottom();
            float plane = _director.Placement.CutPlaneHeight(keep.VertexIndex);
            if (_drawnStoreys == storeys && _drawnKeep.Equals(keep) && _drawnCap == cap &&
                Mathf.Approximately(_drawnBottom, bottom) && _drawnPlane == plane)
                return;
            _drawnStoreys = storeys;
            _drawnKeep = keep;
            _drawnCap = cap;
            _drawnBottom = bottom;
            _drawnPlane = plane;

            SiegeLookSettings.KeepLook look = _director.Look.Keep;
            _vertices.Clear();
            _normals.Clear();
            _storeyTriangles.Clear();
            _capTriangles.Clear();
            _cutTriangles.Clear();
            Vector2 point = _grid.Data.Vertices[keep.VertexIndex];
            BuildFootprint(keep.VertexIndex, point);
            float block = _director.Placement.BlockHeight, storey = look.storey_height * block;
            float y = bottom + block;
            for (int i = 1; i < storeys; i++)
            {
                AddPrism(_storeyTriangles, point, Mathf.Pow(1f - look.step_inset, i), y, y + storey);
                y += storey;
            }
            if (cap)
                AddPrism(_capTriangles, point, Mathf.Pow(1f - look.step_inset, storeys - 1) * (1f + look.cap_overhang), y,
                    y + look.cap_height * block);

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetNormals(_normals);
            _mesh.subMeshCount = 3;
            _mesh.SetTriangles(_storeyTriangles, 0);
            _mesh.SetTriangles(_capTriangles, 1);
            _mesh.SetTriangles(_cutTriangles, 2);
            _mesh.RecalculateBounds();
        }

        // The keep point's own footprint: the edge midpoints and quad centres round it, in angular order (star-shaped about
        // the point). A point on the map border has no angle round itself: it joins the polygon at the widest gap.
        private void BuildFootprint(int vertex, Vector2 point)
        {
            _footprint.Clear();
            bool onBorder = false;
            foreach (int quad in _castle.Topology.GetVertexQuads(vertex))
            {
                int[] corners = _grid.Data.Quads[quad];
                int corner = System.Array.IndexOf(corners, vertex), previous = (corner + 3) % 4;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Data.Vertices[corners[i]];
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(corner)));
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitCentre));
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(previous)));
                if (_castle.Topology.GetNeighbor(quad, corner) < 0 || _castle.Topology.GetNeighbor(quad, previous) < 0)
                    onBorder = true;
            }
            _footprint.Sort((a, b) => Mathf.Atan2(a.y - point.y, a.x - point.x).CompareTo(Mathf.Atan2(b.y - point.y, b.x - point.x)));
            if (!onBorder) return;
            int widest = _footprint.Count, count = _footprint.Count;
            float gap = -1f;
            for (int i = 0; i + 1 < count; i++)
            {
                float size = Mathf.Atan2(_footprint[i + 1].y - point.y, _footprint[i + 1].x - point.x) -
                    Mathf.Atan2(_footprint[i].y - point.y, _footprint[i].x - point.x);
                if (size > gap) { gap = size; widest = i + 1; }
            }
            if (count > 1 && 2f * Mathf.PI - (Mathf.Atan2(_footprint[count - 1].y - point.y, _footprint[count - 1].x - point.x) -
                Mathf.Atan2(_footprint[0].y - point.y, _footprint[0].x - point.x)) > gap) widest = count;
            _footprint.Insert(widest, point);
        }

        // Edge midpoints are shared by two quads: keep each footprint point once.
        private void AddFootprintPoint(Vector2 candidate)
        {
            foreach (Vector2 existing in _footprint)
                if ((existing - candidate).sqrMagnitude < 1e-8f) return;
            _footprint.Add(candidate);
        }

        // A prism of the footprint scaled about the point, from y0 to y1: side faces and a top fanned from the point. It stops
        // at the cutaway's plane, where its top is a cut cap.
        private void AddPrism(List<int> triangles, Vector2 point, float scale, float y0, float y1)
        {
            if (y0 >= _drawnPlane - CutTolerance) return;
            bool cut = y1 >= _drawnPlane - CutTolerance;
            if (cut) y1 = _drawnPlane;
            List<int> top = cut ? _cutTriangles : triangles;
            for (int i = 0; i < _footprint.Count; i++)
            {
                Vector2 first = point + (_footprint[i] - point) * scale;
                Vector2 second = point + (_footprint[(i + 1) % _footprint.Count] - point) * scale;
                var a = new Vector3(first.x, y0, first.y);
                var b = new Vector3(second.x, y0, second.y);
                var c = new Vector3(second.x, y1, second.y);
                var d = new Vector3(first.x, y1, first.y);
                Vector3 outward = new Vector3((first.x + second.x) * 0.5f - point.x, 0f, (first.y + second.y) * 0.5f - point.y);
                AddTriangle(triangles, a, b, c, outward);
                AddTriangle(triangles, a, c, d, outward);
                AddTriangle(top, new Vector3(point.x, y1, point.y), d, c, Vector3.up);
            }
        }

        // One flat-shaded triangle (its own three vertices), wound to face the same way as `facing`.
        private void AddTriangle(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            normal.Normalize();
            if (Vector3.Dot(normal, facing) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            int first = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            for (int i = 0; i < 3; i++) _normals.Add(normal);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
        }
    }
}
