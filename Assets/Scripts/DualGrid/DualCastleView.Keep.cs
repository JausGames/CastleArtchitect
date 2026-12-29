using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// How the square keep of story 049 looks: how many storeys it has (story 023) and the sizes of its parts. Lengths are world units,
    /// <see cref="StoreyHeight"/> is in levels. The siege sets it from <c>SiegeLookData.json</c> (<c>keep</c> group); without a siege the
    /// keep has one storey and <see cref="Default"/> sizes.
    /// </summary>
    [Serializable]
    public struct KeepLayout
    {
        /// <summary>Storeys, 1 to 4: the keep's own block and the storeys stacked on it.</summary>
        public int Storeys;

        /// <summary>Height of each storey above the first, in levels.</summary>
        public float StoreyHeight;

        /// <summary>How much narrower each storey is than the one below: its apothem is the one below times (1 - this).</summary>
        public float StepInset;

        /// <summary>Ground area of the body, as a multiple of the area of the keep point's dual polygon (1: as much as a tower).</summary>
        public float Size;

        /// <summary>The body's apothem on the smallest cells: it never gets narrower than this.</summary>
        public float SmallestApothem;

        /// <summary>How far the lower (outer) ledge of the foot stands out from the body, and its height.</summary>
        public float FootOut, FootHeight;

        /// <summary>How far the upper (inner) ledge of the foot stands out from the body, and its height.</summary>
        public float FootUpperOut, FootUpperHeight;

        /// <summary>Width of a corner turret, how far it stands out past the body's faces, and how far it rises above the crenels.</summary>
        public float TurretWidth, TurretOut, TurretRise;

        /// <summary>Crenels round the top storey: width along the side, gap between two, depth into the keep, height over the top, sink into the top.</summary>
        public float CrenelWidth, CrenelGap, CrenelDepth, CrenelHeight, CrenelSink;

        /// <summary>Height of the roof from its foot on the top storey to its tip, in levels.</summary>
        public float RoofHeight;

        /// <summary>Gap between the crenels' inner faces and the roof's rim.</summary>
        public float RoofGap;

        /// <summary>The door: width and height of its opening, width of the stone frame round it, and how far the frame stands out.</summary>
        public float DoorWidth, DoorHeight, DoorFrame, DoorReach;

        /// <summary>The window slot on each side of an upper storey: width, height, and how far it stands out of the face.</summary>
        public float WindowWidth, WindowHeight, WindowOut;

        /// <summary>The keep's starting look (story 049 "Starting look"), one storey.</summary>
        public static KeepLayout Default => new KeepLayout
        {
            Storeys = 1, StoreyHeight = 1f, StepInset = 0.08f, Size = 1f, SmallestApothem = 0.15f,
            FootOut = 0.07f, FootHeight = 0.07f, FootUpperOut = 0.04f, FootUpperHeight = 0.14f,
            TurretWidth = 0.1f, TurretOut = 0.03f, TurretRise = 0.04f,
            CrenelWidth = 0.07f, CrenelGap = 0.05f, CrenelDepth = 0.055f, CrenelHeight = 0.08f, CrenelSink = 0.06f,
            RoofHeight = 0.8f, RoofGap = 0f, DoorWidth = 0.12f, DoorHeight = 0.15f, DoorFrame = 0.05f, DoorReach = 0.03f,
            WindowWidth = 0.05f, WindowHeight = 0.14f, WindowOut = 0.006f
        };

        /// <summary>The number of grid levels the keep's storeys reach into, from its own block's level up.</summary>
        public int Levels => 1 + Mathf.Max(0, Mathf.CeilToInt((Mathf.Clamp(Storeys, 1, 4) - 1) * StoreyHeight - 1e-3f));
    }

    public sealed partial class DualCastleView
    {
        private const int KeepStoneKey = -7;
        private const int KeepRoofKey = -8;
        private const float KeepDoorSector = 50f; // degrees: a block this close to a side's normal stands in front of it
        private const float KeepCutTolerance = 1e-4f; // rounding slack when a storey ends exactly on the cut plane

        private DualKeepPieceSet _keepPieces; // null while the keep is drawn by its cells; read at the start of every redraw
        private KeepLayout _keepLayout = KeepLayout.Default;
        private GatehouseObject _keepObject;
        private readonly Vector2[] _keepQuadCorners = new Vector2[4];
        private bool _keepDirty = true;
        private int _keepCellsVertex = -1; // the keep point whose cells were last drawn with the keep's column
        private int _keepCellsLevels;      // and how many levels that column had
        private readonly float[] _keepHeights = new float[2];
        private readonly Vector2[] _keepCage = new Vector2[4];
        private readonly List<int> _keepCutTriangles = new List<int>();
        private readonly Vector2[] _keepRoofCage = new Vector2[9];
        private readonly List<int> _keepSubmeshKeys = new List<int>(); // the material key of each sub-mesh of the drawn keep
        private readonly bool[] _keepSideBlocked = new bool[4];
        private int _keepDoorGate = -1;     // the gateway the drawn door faces, -1 for none
        private int _keepBorderFor = -1;    // the keep point whose nearest border point is cached
        private int _keepBorderPoint = -1;

        /// <summary>Whether the keep is drawn from its authored pieces (story 049): authored walls on and a usable keep piece set.</summary>
        public bool DrawsAuthoredKeep => _wallModules != null && _wallModules.Keep != null;

        /// <summary>The keep's storeys and looks (story 049). Redraws the keep, and the cells round it, when they change.</summary>
        public void SetKeepLayout(KeepLayout layout)
        {
            layout.Storeys = Mathf.Clamp(layout.Storeys, 1, 4);
            if (layout.Equals(_keepLayout)) return;
            _keepLayout = layout;
            _keepDirty = true;
            if (_state == null) return;
            RebuildPending();
        }

        /// <summary>The square of the keep as drawn now (story 049): false when the keep is drawn by its cells.</summary>
        public bool TryGetKeepPlan(out KeepPlan plan)
        {
            plan = default;
            if (!DrawsAuthoredKeep || _state == null) return false;
            plan = KeepPlan.At(_grid, _state.Topology, _state.KeepVertex.VertexIndex, _keepLayout.Size, _keepLayout.SmallestApothem);
            return true;
        }

        /// <summary>
        /// Height of the highest point of the authored keep in grid-local units, the cutaway ignored: the tip of its roof (where the flagpole
        /// stands) or of its corner turrets, whichever is higher, or the top of its top storey when a block stands on it. Only meaningful while
        /// <see cref="DrawsAuthoredKeep"/>.
        /// </summary>
        public float KeepTopHeight()
        {
            VertexAddress keep = _state.KeepVertex;
            float top = KeepStoreyBottom(keep, _keepLayout.Storeys);
            if (!KeepCapFree()) return top;
            return top + Mathf.Max(_keepLayout.CrenelHeight + _keepLayout.TurretRise, _keepLayout.RoofHeight * _levelHeight);
        }

        /// <summary>The side of the keep's ground storey the door is on (story 049), 0 to 3 as <see cref="KeepPlan.Normal"/>, or -1 with no
        /// free side. False when the keep is drawn by its cells.</summary>
        public bool TryGetKeepDoorSide(out int side)
        {
            side = -1;
            if (!TryGetKeepPlan(out KeepPlan plan)) return false;
            side = KeepDoorSide(plan, _state.KeepVertex);
            return true;
        }

        /// <summary>
        /// Story 049: the triangles of the authored keep as drawn now, as corner triples in this view's space, for the damage marks' face search
        /// (story 050). <paramref name="openings"/>: the door and the window slots, which no patch covers, as the house window panes; otherwise
        /// everything else (stone, roof, cut caps). False, appending nothing, when <paramref name="block"/> is not the keep's own block or the keep
        /// is drawn by its cells.
        /// </summary>
        internal bool CollectKeepTriangles(VertexAddress block, List<Vector3> triangles, bool openings)
        {
            if (_keepPieces == null || _keepObject == null || _state == null || !block.Equals(_state.KeepVertex)) return false;
            Mesh mesh = _keepObject.Mesh;
            mesh.GetVertices(_collectVertices);
            for (int sub = 0; sub < _keepSubmeshKeys.Count && sub < mesh.subMeshCount; sub++)
            {
                int key = _keepSubmeshKeys[sub];
                if ((key == TowerDoorKey || key == PortcullisKey) != openings) continue;
                mesh.GetTriangles(_collectIndices, sub);
                foreach (int index in _collectIndices) triangles.Add(_collectVertices[index]);
            }
            return true;
        }

        /// <summary>The keep's storeys and looks as last set (story 049).</summary>
        public KeepLayout CurrentKeepLayout => _keepLayout;

        /// <summary>
        /// Story 049 AC-1: how many quarters of the cells round the keep's point, on the levels of the keep's own block and storeys, draw
        /// triangles where no neck from a block beside the keep reaches into them (procedural leftovers). 0 when the authored keep draws the
        /// whole column; with the keep drawn by its cells (no keep pieces) every drawn quarter of its block counts.
        /// </summary>
        public int KeepCellLeftovers()
        {
            if (_state == null) return 0;
            VertexAddress keep = _state.KeepVertex;
            int levels = _keepPieces != null ? _keepLayout.Levels : 1, leftovers = 0;
            foreach (int quad in _state.Topology.GetVertexQuads(keep.VertexIndex))
            {
                int[] corners = _grid.Quads[quad];
                int quarter = Array.IndexOf(corners, keep.VertexIndex);
                for (int level = keep.Level; level < keep.Level + levels && level < _state.LevelCap; level++)
                {
                    if (!_cells.TryGetValue(new DualCellAddress(quad, level), out CellObject cell) || cell.QuarterTriangles[quarter] == 0) continue;
                    if (HasNeck(keep.VertexIndex, corners[(quarter + 1) % 4], level, out _) || HasNeck(keep.VertexIndex, corners[(quarter + 3) % 4], level, out _)) continue;
                    leftovers++;
                }
            }
            return leftovers;
        }

        // Whether a point and level belong to the keep's column: its own block and the levels its storeys reach into.
        private bool IsKeepColumn(VertexAddress vertex)
        {
            if (_keepPieces == null) return false;
            VertexAddress keep = _state.KeepVertex;
            return vertex.VertexIndex == keep.VertexIndex && vertex.Level >= keep.Level && vertex.Level < keep.Level + _keepLayout.Levels;
        }

        // Nothing stands right on the keep's top storey.
        private bool KeepCapFree()
        {
            VertexAddress keep = _state.KeepVertex;
            var above = new VertexAddress(keep.VertexIndex, keep.Level + _keepLayout.Levels);
            return above.Level >= _state.LevelCap || (!_state.Contains(above) && !_state.IsColumn(above));
        }

        // Height of the foot of storey `storey` (0 is the keep's own block); with storey = Storeys, the top of the keep's body.
        private float KeepStoreyBottom(VertexAddress keep, int storey) =>
            GroundLevel(keep.VertexIndex) * _grid.TerrainLevelHeight + keep.Level * _levelHeight +
            (storey <= 0 ? 0f : _levelHeight + (storey - 1) * _keepLayout.StoreyHeight * _levelHeight);

        // Called at the start of every redraw: when the keep's point, column or pieces change, the cells round the old and the new point
        // are drawn again on every level, so walls and houses beside it gain or lose their necks into it.
        private void QueueKeepCells()
        {
            _keepPieces = _wallModules != null ? _wallModules.Keep : null;
            int vertex = _state.KeepVertex.VertexIndex, levels = _keepPieces != null ? _keepLayout.Levels : 0;
            if (vertex == _keepCellsVertex && levels == _keepCellsLevels) return;
            foreach (int point in new[] { _keepCellsVertex, vertex })
            {
                if (point < 0) continue;
                Array.Clear(_shapeStamps, point * _state.LevelCap, _state.LevelCap);
                foreach (int quad in _state.Topology.GetVertexQuads(point))
                    for (int level = 0; level < _state.LevelCap; level++) _pending.Add(new DualCellAddress(quad, level));
            }
            _keepCellsVertex = vertex;
            _keepCellsLevels = levels;
            _keepDirty = true;
        }

        // Whether a changed cell can change the keep: one of its corners is the keep's point (a neighbour's edit changes the cells they share).
        private void NoteKeepCell(DualCellAddress address)
        {
            if (Array.IndexOf(_grid.Quads[address.QuadIndex], _state.KeepVertex.VertexIndex) >= 0) _keepDirty = true;
        }

        // A gateway built or lost anywhere can turn the door: redraw the keep when the nearest one is no longer the one its door faces.
        private void NoteKeepDoorGate()
        {
            if (_keepPieces != null && NearestKeepGate(_grid.Vertices[_state.KeepVertex.VertexIndex]) != _keepDoorGate) _keepDirty = true;
        }

        // The gateway nearest to a point, or -1 with none.
        private int NearestKeepGate(Vector2 centre)
        {
            int nearest = -1;
            float best = float.PositiveInfinity;
            foreach (int gate in _gatehouses.Keys)
            {
                float distance = (_grid.Vertices[gate] - centre).sqrMagnitude;
                if (distance < best || (distance == best && gate < nearest)) { best = distance; nearest = gate; }
            }
            return nearest;
        }

        // The border point nearest to the keep's point, where the enemy comes from when there is no gateway to face; cached per point.
        private int NearestKeepBorder(int point)
        {
            if (_keepBorderFor == point) return _keepBorderPoint;
            _keepBorderFor = point;
            _keepBorderPoint = -1;
            float best = float.PositiveInfinity;
            for (int other = 0; other < _grid.Vertices.Count; other++)
            {
                if (!_state.Topology.IsBorderVertex(other)) continue;
                float distance = (_grid.Vertices[other] - _grid.Vertices[point]).sqrMagnitude;
                if (distance < best) { best = distance; _keepBorderPoint = other; }
            }
            return _keepBorderPoint;
        }

        // The door's side (story 049 AC-8): of the sides with nothing in front of them on the ground storey (no block, column or stair beside the
        // keep within KeepDoorSector of the side's normal, and no higher ground), the one facing the nearest gateway, or with none the nearest
        // border point. -1 when every side is blocked.
        // How far the door's and its frame's feet sink into the foot's upper ledge: deeper than the ledge's top bevel (keep_pieces.py --step-bevel 0.02)
        // where the frame stands out over it, so no gap shows under the frame.
        private const float KeepDoorSink = 0.015f;

        private static readonly float[] KeepDoorReaches = { 0.02f, 0.08f, 0.16f, 0.24f, 0.33f };
        private static readonly float[] KeepDoorLaterals = { -1f, -0.5f, 0f, 0.5f, 1f };

        // Whether point p in front of the keep lies in a quarter drawn by a standing point: the quarter of that point, or the half of the keep's own
        // quarter on the side of a standing point beside it (its neck). Quads round the keep and round its neighbours are searched.
        private bool KeepFrontBlocked(int keep, int[] around, Vector2 p, Func<int, bool> stands)
        {
            for (int ring = -1; ring < around.Length; ring++)
                foreach (int quad in _state.Topology.GetVertexQuads(ring < 0 ? keep : around[ring]))
                {
                    if (!QuadMath.ContainsPoint(_grid, quad, p)) continue;
                    int[] corners = _grid.Quads[quad];
                    _keepQuadCorners[0] = _grid.Vertices[corners[0]]; _keepQuadCorners[1] = _grid.Vertices[corners[1]];
                    _keepQuadCorners[2] = _grid.Vertices[corners[2]]; _keepQuadCorners[3] = _grid.Vertices[corners[3]];
                    Vector2 uv = QuadMath.InverseBilinear(_keepQuadCorners, p);
                    int corner = QuadMath.NearestCorner(uv.x, uv.y);
                    if (corners[corner] != keep) return stands(corners[corner]);
                    // The keep's quarter: split along its diagonal, each half the neck of the point beside it on that edge.
                    bool next = (uv - QuadMath.UnitEdgeMidpoint(corner)).sqrMagnitude <= (uv - QuadMath.UnitEdgeMidpoint((corner + 3) % 4)).sqrMagnitude;
                    return stands(corners[(corner + (next ? 1 : 3)) % 4]);
                }
            return false; // off the board
        }

        private int KeepDoorSide(KeepPlan plan, VertexAddress keep)
        {
            Array.Clear(_keepSideBlocked, 0, 4);
            float bottom = KeepStoreyBottom(keep, 0), top = bottom + _levelHeight, ground = GroundLevel(keep.VertexIndex) * _grid.TerrainLevelHeight;
            float sector = Mathf.Cos(KeepDoorSector * Mathf.Deg2Rad);
            // Whether a point holds something beside the ground storey: higher ground, or a block, column or stair overlapping its height.
            bool Stands(int point)
            {
                float floor = GroundLevel(point) * _grid.TerrainLevelHeight;
                if (floor > ground + KeepCutTolerance) return true;
                for (int level = 0; level < _state.LevelCap; level++)
                {
                    float from = floor + level * _levelHeight;
                    if (from >= top - KeepCutTolerance) break;
                    if (from + _levelHeight <= bottom + KeepCutTolerance) continue;
                    var address = new VertexAddress(point, level);
                    if (_state.Contains(address) || _state.IsColumn(address) || _state.IsStair(address)) return true;
                }
                return false;
            }
            int[] around = _state.Topology.GetVertexNeighbors(keep.VertexIndex);
            foreach (int neighbour in around)
            {
                if (!Stands(neighbour)) continue;
                Vector2 toward = (_grid.Vertices[neighbour] - plan.Centre).normalized;
                for (int side = 0; side < 4; side++)
                    if (Vector2.Dot(toward, plan.Normal(side)) > sector) _keepSideBlocked[side] = true;
            }
            // And whatever is drawn in front of the door: a point there in the quarter of a standing point, or in the half of the keep's own quarter a
            // neck from a standing point reaches into (on warped boards and at 3 or 5 neighbours the angle alone misses some).
            float half = _keepLayout.DoorWidth * 0.5f + _keepLayout.DoorFrame;
            for (int side = 0; side < 4; side++)
            {
                if (_keepSideBlocked[side]) continue;
                Vector2 normal = plan.Normal(side), along = new Vector2(-normal.y, normal.x);
                foreach (float reach in KeepDoorReaches)
                {
                    foreach (float lateral in KeepDoorLaterals)
                    {
                        Vector2 p = plan.Centre + normal * (plan.Apothem + reach) + along * (lateral * half + 0.003f);
                        if (KeepFrontBlocked(keep.VertexIndex, around, p, Stands)) { _keepSideBlocked[side] = true; break; }
                    }
                    if (_keepSideBlocked[side]) break;
                }
            }
            int gate = NearestKeepGate(plan.Centre), target = gate >= 0 ? gate : NearestKeepBorder(keep.VertexIndex);
            Vector2 facing = target >= 0 ? _grid.Vertices[target] - plan.Centre : Vector2.zero;
            int best = -1;
            float bestDot = float.NegativeInfinity;
            for (int side = 0; side < 4; side++)
            {
                if (_keepSideBlocked[side]) continue;
                float dot = Vector2.Dot(plan.Normal(side), facing);
                if (dot > bestDot + 1e-6f) { bestDot = dot; best = side; }
            }
            return best;
        }

        // Draws, updates or removes the square keep (story 049): the foot's two ledges, each storey's two halves and its corner turrets, and the
        // crenels round the top storey unless a block stands on it. The storey on the cut level of the cutaway is drawn as plain boxes with cut
        // caps, as the cells on that level are; the storeys above it are not drawn.
        private void RefreshKeep()
        {
            _keepDirty = false;
            if (_keepPieces == null)
            {
                if (_keepObject == null) return;
                Destroy(_keepObject.Object);
                Destroy(_keepObject.Mesh);
                _keepObject = null;
                return;
            }

            _decoVertices.Clear();
            _decoNormals.Clear();
            _bucketKeys.Clear();
            _keepCutTriangles.Clear();
            KeepLayout look = _keepLayout;
            VertexAddress keep = _state.KeepVertex;
            KeepPlan plan = KeepPlan.At(_grid, _state.Topology, keep.VertexIndex, look.Size, look.SmallestApothem);
            int cut = Cutaway.HiddenAbove;
            float ground = GroundLevel(keep.VertexIndex) * _grid.TerrainLevelHeight;
            float plane = cut == int.MaxValue ? float.PositiveInfinity : ground + (cut + 1) * _levelHeight;
            bool capFree = KeepCapFree();
            List<int> stone = Bucket(KeepStoneKey);
            _keepDoorGate = NearestKeepGate(plan.Centre);
            WallDetailPiece course = _keepPieces.GetPiece(KeepPiece.Course), ledge = _keepPieces.GetPiece(KeepPiece.Ledge);
            WallDetailPiece step = _keepPieces.GetPiece(KeepPiece.Step), turret = _keepPieces.GetPiece(KeepPiece.Turret);
            WallDetailPiece roof = _keepPieces.GetPiece(KeepPiece.Roof);
            DualWallDetailSet details = _wallModules.Details;
            WallDetailPiece crenel = details != null ? details.GetPiece(WallDetail.Crenel) : null;

            float bottom0 = KeepStoreyBottom(keep, 0);
            if (bottom0 < plane - KeepCutTolerance)
            {
                AppendKeepBox(step, plan, -(plan.Apothem + look.FootOut), plan.Apothem + look.FootOut, -(plan.Apothem + look.FootOut),
                    plan.Apothem + look.FootOut, bottom0, bottom0 + look.FootHeight, stone);
                AppendKeepBox(step, plan, -(plan.Apothem + look.FootUpperOut), plan.Apothem + look.FootUpperOut, -(plan.Apothem + look.FootUpperOut),
                    plan.Apothem + look.FootUpperOut, bottom0, bottom0 + look.FootUpperHeight, stone);
            }
            for (int storey = 0; storey < look.Storeys; storey++)
            {
                float bottom = KeepStoreyBottom(keep, storey), top = KeepStoreyBottom(keep, storey + 1);
                if (bottom >= plane - KeepCutTolerance) break; // above the cut: hidden
                float a = plan.Apothem * Mathf.Pow(1f - look.StepInset, storey);
                float inner = a - (look.TurretWidth - look.TurretOut), outer = a + look.TurretOut;
                bool last = storey == look.Storeys - 1;
                if (top > plane - KeepCutTolerance)
                {
                    // The storey on the cut level: plain boxes up to the plane, their tops cut caps.
                    AddKeepCutBox(plan, -a, a, -a, a, bottom, plane, stone);
                    for (int corner = 0; corner < 4; corner++)
                    {
                        float su = corner == 0 || corner == 3 ? 1f : -1f, sw = corner < 2 ? 1f : -1f;
                        AddKeepCutBox(plan, Mathf.Min(su * inner, su * outer), Mathf.Max(su * inner, su * outer),
                            Mathf.Min(sw * inner, sw * outer), Mathf.Max(sw * inner, sw * outer), bottom, plane, stone);
                    }
                    break;
                }
                float middle = (bottom + top) * 0.5f;
                AppendKeepBox(course, plan, -a, a, -a, a, bottom, middle, stone);
                AppendKeepBox(ledge, plan, -a, a, -a, a, middle, top, stone);
                bool crenels = last && capFree && crenel != null;
                float turretTop = crenels ? top + look.CrenelHeight + look.TurretRise : top;
                for (int corner = 0; corner < 4; corner++)
                {
                    float su = corner == 0 || corner == 3 ? 1f : -1f, sw = corner < 2 ? 1f : -1f;
                    AppendKeepBox(turret, plan, Mathf.Min(su * inner, su * outer), Mathf.Max(su * inner, su * outer),
                        Mathf.Min(sw * inner, sw * outer), Mathf.Max(sw * inner, sw * outer), bottom, turretTop, stone);
                }
                if (crenels) AddKeepCrenels(crenel, plan, a, inner, top, stone);
                if (storey == 0 && details != null && details.HasDoors)
                {
                    int side = KeepDoorSide(plan, keep);
                    if (side >= 0) AddKeepDoor(details, plan, side, a, bottom + look.FootUpperHeight, stone);
                }
                if (storey > 0)
                    for (int side = 0; side < 4; side++) AddKeepWindow(step, plan, side, a, middle);
                // The roof, inside the crenels: none when a block stands on the keep.
                if (last && capFree) AddKeepRoof(roof, plan, a - look.CrenelDepth - look.RoofGap, top);
            }

            if (_keepObject == null)
            {
                var child = new GameObject("Keep");
                child.transform.SetParent(transform, false);
                _keepObject = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Keep" } };
                child.AddComponent<MeshFilter>().sharedMesh = _keepObject.Mesh;
                child.AddComponent<MeshRenderer>();
            }
            if (_keepCutTriangles.Count > 0) Bucket(CutCapKey).AddRange(_keepCutTriangles);
            _keepObject.Mesh.Clear();
            _keepObject.Mesh.SetVertices(_decoVertices);
            _keepObject.Mesh.subMeshCount = _bucketKeys.Count;
            var materials = new Material[_bucketKeys.Count];
            for (int i = 0; i < materials.Length; i++)
            {
                _keepObject.Mesh.SetTriangles(_bucketTriangles[i], i, false);
                materials[i] = MaterialFor(_bucketKeys[i]);
            }
            SetNormals(_keepObject.Mesh, _decoVertices.Count, _decoNormals);
            _keepObject.Mesh.RecalculateBounds();
            _keepSubmeshKeys.Clear();
            _keepSubmeshKeys.AddRange(_bucketKeys);
            _keepObject.Object.GetComponent<MeshRenderer>().sharedMaterials = materials;
        }

        // The crenels along each side of the top storey (apothem `a`), between the corner turrets (whose inner faces lie at `inner`), centred. A side
        // too short for one gets none (story 049 "Crowded top": crenels go first).
        private void AddKeepCrenels(WallDetailPiece crenel, KeepPlan plan, float a, float inner, float top, List<int> triangles)
        {
            KeepLayout look = _keepLayout;
            float span = 2f * inner - 2f * look.CrenelGap;
            int count = Mathf.FloorToInt((span + look.CrenelGap) / (look.CrenelWidth + look.CrenelGap));
            if (count <= 0) return;
            float start = -(count * look.CrenelWidth + (count - 1) * look.CrenelGap) * 0.5f + look.CrenelWidth * 0.5f;
            _keepHeights[0] = top - look.CrenelSink;
            _keepHeights[1] = top + look.CrenelHeight;
            for (int side = 0; side < 4; side++)
            {
                Vector2 outward = plan.Normal(side), along = new Vector2(-outward.y, outward.x);
                Vector2 outerFace = plan.Centre + outward * a, innerFace = plan.Centre + outward * (a - look.CrenelDepth);
                for (int i = 0; i < count; i++)
                {
                    float centre = start + i * (look.CrenelWidth + look.CrenelGap), half = look.CrenelWidth * 0.5f;
                    _keepCage[0] = outerFace + along * (centre - half);
                    _keepCage[1] = outerFace + along * (centre + half);
                    _keepCage[2] = innerFace + along * (centre - half);
                    _keepCage[3] = innerFace + along * (centre + half);
                    crenel.Append(_keepCage, _keepHeights, _decoVertices, _decoNormals, triangles);
                }
            }
        }

        // The roof on the top storey (foot at `foot`), its rim's half-width `reach`: the tip on the middle cage plane, the normals of its four
        // flat slopes set again for the roof's real slope (the piece's own lean 45 degrees).
        private void AddKeepRoof(WallDetailPiece roof, KeepPlan plan, float reach, float foot)
        {
            if (reach <= 0f) return;
            for (int z = 0; z < 3; z++)
                for (int x = 0; x < 3; x++) _keepRoofCage[x + z * 3] = plan.At((x - 1) * reach, (z - 1) * reach);
            _keepHeights[0] = foot;
            _keepHeights[1] = foot + _keepLayout.RoofHeight * _levelHeight;
            List<int> triangles = Bucket(KeepRoofKey);
            int firstVertex = _decoVertices.Count, firstTriangle = triangles.Count;
            roof.Append(_keepRoofCage, _keepHeights, _decoVertices, _decoNormals, triangles);
            for (int i = firstTriangle; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (a < firstVertex) continue;
                Vector3 n = _decoNormals[a];
                // A slope: one flat face (its three normals equal), neither level nor upright. Bevels have differing normals.
                if (n.y < 0.05f || n.y > 0.95f || n != _decoNormals[b] || n != _decoNormals[c]) continue;
                Vector3 face = Vector3.Cross(_decoVertices[b] - _decoVertices[a], _decoVertices[c] - _decoVertices[a]).normalized;
                if (face.y < 0f) face = -face;
                _decoNormals[a] = _decoNormals[b] = _decoNormals[c] = face;
            }
        }

        // The door on side `side` of the ground storey (apothem `a`), its sill at `sill`: the tower door's stone frame and timber door
        // (story 044), standing straight on the side's middle.
        private void AddKeepDoor(DualWallDetailSet details, KeepPlan plan, int side, float a, float sill, List<int> stone)
        {
            KeepLayout look = _keepLayout;
            float inner = a - (look.TurretWidth - look.TurretOut);
            float half = Mathf.Min(look.DoorWidth * 0.5f, inner - look.DoorFrame), frame = look.DoorFrame;
            if (half <= 0f) return;
            Vector2 normal = plan.Normal(side), along = new Vector2(-normal.y, normal.x), middle = plan.Centre + normal * a;
            float height = Mathf.Min(look.DoorHeight, KeepStoreyBottom(_state.KeepVertex, 1) - sill - frame);
            if (height <= 0f) return;
            _spanX[0] = -half - frame;
            _spanX[1] = -half;
            _spanX[2] = half;
            _spanX[3] = half + frame;
            StraightCage(middle, along, normal, -look.DoorReach, look.DoorReach);
            _cageHeights[0] = sill - KeepDoorSink; // the frame stands out over the foot's bevelled edge: its foot sinks below that bevel
            _cageHeights[1] = sill + height;
            _cageHeights[2] = sill + height + frame;
            details.GetPiece(WallDetail.DoorFrame).Append(_cage, _cageHeights, _decoVertices, _decoNormals, stone);
            for (int plane = 0; plane < 4; plane++) _spanX[plane] = half * (2f * plane / 3f - 1f); // the door's planks, equally wide
            StraightCage(middle, along, normal, -look.DoorReach * 0.5f, look.DoorReach * 0.5f);
            details.GetPiece(WallDetail.Door).Append(_cage, _cageHeights, _decoVertices, _decoNormals, Bucket(TowerDoorKey));
        }

        // A narrow dark window slot in the middle of side `side` of a storey (apothem `a`), centred on the height `middle`.
        private void AddKeepWindow(WallDetailPiece step, KeepPlan plan, int side, float a, float middle)
        {
            KeepLayout look = _keepLayout;
            float half = look.WindowWidth * 0.5f, depth = look.WindowOut + 0.01f;
            Vector2 normal = plan.Normal(side), along = new Vector2(-normal.y, normal.x), face = plan.Centre + normal * (a + look.WindowOut);
            _keepCage[0] = face - along * half;
            _keepCage[1] = face + along * half;
            _keepCage[2] = face - along * half - normal * depth;
            _keepCage[3] = face + along * half - normal * depth;
            _keepHeights[0] = middle - look.WindowHeight * 0.5f;
            _keepHeights[1] = middle + look.WindowHeight * 0.5f;
            step.Append(_keepCage, _keepHeights, _decoVertices, _decoNormals, Bucket(PortcullisKey));
        }

        // A box piece fitted to the rectangle u0..u1, w0..w1 of the keep's own frame, between two heights.
        private void AppendKeepBox(WallDetailPiece piece, KeepPlan plan, float u0, float u1, float w0, float w1, float bottom, float top, List<int> triangles)
        {
            _keepCage[0] = plan.At(u0, w0);
            _keepCage[1] = plan.At(u1, w0);
            _keepCage[2] = plan.At(u0, w1);
            _keepCage[3] = plan.At(u1, w1);
            _keepHeights[0] = bottom;
            _keepHeights[1] = top;
            piece.Append(_keepCage, _keepHeights, _decoVertices, _decoNormals, triangles);
        }

        // A plain box on the rectangle u0..u1, w0..w1 between two heights: four sides into `sides` and its top, a cut cap, into _keepCutTriangles.
        private void AddKeepCutBox(KeepPlan plan, float u0, float u1, float w0, float w1, float bottom, float top, List<int> sides)
        {
            Vector2 c00 = plan.At(u0, w0), c10 = plan.At(u1, w0), c11 = plan.At(u1, w1), c01 = plan.At(u0, w1);
            Vector3 P(Vector2 p, float y) => new Vector3(p.x, y, p.y);
            Vector2 middle = (c00 + c11) * 0.5f;
            void Side(Vector2 a, Vector2 b)
            {
                Vector2 out2 = (a + b) * 0.5f - middle;
                AddQuad(sides, P(a, bottom), P(b, bottom), P(b, top), P(a, top), new Vector3(out2.x, 0f, out2.y));
            }
            Side(c00, c10);
            Side(c10, c11);
            Side(c11, c01);
            Side(c01, c00);
            AddQuad(_keepCutTriangles, P(c00, top), P(c10, top), P(c11, top), P(c01, top), Vector3.up);
        }
    }
}
