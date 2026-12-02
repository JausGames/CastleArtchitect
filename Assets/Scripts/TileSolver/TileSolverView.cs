using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.TileSolver
{
    /// <summary>
    /// How much of a wall's timber hoarding is left (story 021). It follows the wall's damage tier one step ahead of the
    /// stone, so the timber burns away first.
    /// </summary>
    public enum HoardingWear
    {
        /// <summary>Whole gallery, roof and openings.</summary>
        Intact,
        /// <summary>Roof gone, gallery burnt down to a charred, lower edge.</summary>
        Scorched,
        /// <summary>Gallery burnt away: only charred joist stubs stick out of the wall.</summary>
        Burnt,
        /// <summary>Nothing left.</summary>
        Gone
    }

    /// <summary>
    /// Draws resolved placeholder pieces while the model drains its per-frame dirty queue.
    /// Story 003c: houses merge with neighbouring houses, and the exposed top level gets a roof, cap or walkway.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class TileSolverView : MonoBehaviour
    {
        [SerializeField] private GridRenderer _gridRenderer;
        [SerializeField] private BlockPlacementController _placement;
        [SerializeField] private TilePieceCatalog _catalog;
        [SerializeField] private TileSolverSettings _settings = new TileSolverSettings();
        [SerializeField] private bool _seedPreviewCorner;

        private TileSolverModel _solver;
        private Transform _pieceRoot;
        private readonly Dictionary<CellAddress, GameObject> _views = new Dictionary<CellAddress, GameObject>();
        private readonly HashSet<CellAddress> _dirty = new HashSet<CellAddress>();
        private readonly HashSet<CellAddress> _changed = new HashSet<CellAddress>();
        private readonly Dictionary<CellAddress, HouseRoofPlan> _roofPlans = new Dictionary<CellAddress, HouseRoofPlan>();
        private readonly Dictionary<CellAddress, KeyValuePair<int, int>> _entrances =
            new Dictionary<CellAddress, KeyValuePair<int, int>>();
        // Story 022: the style of each connected house footprint, chosen by rule from its context.
        private readonly Dictionary<CellAddress, HouseStyle> _houseStyles = new Dictionary<CellAddress, HouseStyle>();
        private Transform _columnRoot;
        private int _drawnColumnsVersion = -1;
        // Story 021: steps to the nearest map edge per quad, hoarding wear per quad, and a reused face list.
        private int[] _borderDistance;
        private int[] _borderSource;
        private Vector2 _mapCentroid;
        private readonly Dictionary<int, HoardingWear> _hoardingWear = new Dictionary<int, HoardingWear>();
        private readonly List<Vector3> _outerDirections = new List<Vector3>();

        /// <summary>The live solver, including its pending work and chosen pieces.</summary>
        public TileSolverModel Solver => _solver;

        /// <summary>Most recent batched mesh redraw, for local stroke profiling.</summary>
        public double LastRedrawMilliseconds { get; private set; }

        /// <summary>
        /// Set how much of the timber hoarding on the wall in grid quad <paramref name="quadIndex"/> is left (story 021).
        /// The damage view calls this from the wall's damage tier; the wall top redraws on the next frame.
        /// </summary>
        public void SetHoardingWear(int quadIndex, HoardingWear wear)
        {
            HoardingWear current = _hoardingWear.TryGetValue(quadIndex, out HoardingWear stored) ? stored : HoardingWear.Intact;
            if (current == wear) return;
            if (wear == HoardingWear.Intact) _hoardingWear.Remove(quadIndex);
            else _hoardingWear[quadIndex] = wear;
            if (_solver == null) return;
            for (int height = 0; height < _placement.State.MaximumHeightSteps; height++)
            {
                var cell = new CellAddress(quadIndex, height);
                if (_solver.TryGetTile(cell, out ResolvedTile tile) && tile.Shape == CellShape.Wall) _dirty.Add(cell);
            }
        }

        /// <summary>Assign preview or scene references before entering play mode.</summary>
        public void Configure(GridRenderer grid, BlockPlacementController placement, TilePieceCatalog catalog,
            bool seedPreviewCorner)
        {
            _gridRenderer = grid;
            _placement = placement;
            _catalog = catalog;
            _seedPreviewCorner = seedPreviewCorner;
        }

        private void Start()
        {
            if (_gridRenderer == null || _gridRenderer.Data == null || _placement == null ||
                _placement.State == null || _catalog == null)
                throw new System.InvalidOperationException("Tile solver needs the generated grid, castle state and catalog.");

            Transform placeholders = _gridRenderer.transform.Find("Placeholder Blocks");
            if (placeholders != null) placeholders.gameObject.SetActive(false);
            _placement.SetPlaceholderRendering(false);
            _pieceRoot = new GameObject("Resolved Castle Pieces").transform;
            _pieceRoot.SetParent(_gridRenderer.transform, false);
            _solver = new TileSolverModel(_gridRenderer.Data, _placement.State, _catalog, _settings);
            _solver.TileChanged += OnTileChanged;
            // Story 013: column and support changes reshape arches whose own tile did not change.
            _placement.State.CellsChanged += OnCastleCellsChanged;
            if (_seedPreviewCorner) SeedCornerForPreview();
        }

        private void OnCastleCellsChanged(IReadOnlyList<CellAddress> cells)
        {
            foreach (CellAddress cell in cells) _changed.Add(cell);
        }

        private void Update()
        {
            if (_solver == null) return;
            _solver.ProcessFrame();
            if (_placement.State.ColumnsVersion != _drawnColumnsVersion) RedrawColumns();
            if (_changed.Count > 0) ExpandChangedRegions();
            if (_dirty.Count == 0) { LastRedrawMilliseconds = 0; return; }
            var redrawWatch = System.Diagnostics.Stopwatch.StartNew();
            foreach (CellAddress cell in _dirty) Redraw(cell);
            _dirty.Clear();
            LastRedrawMilliseconds = redrawWatch.Elapsed.TotalMilliseconds;
        }

        private void OnDestroy()
        {
            if (_solver != null)
            {
                _solver.TileChanged -= OnTileChanged;
                _solver.Dispose();
                if (_placement != null && _placement.State != null) _placement.State.CellsChanged -= OnCastleCellsChanged;
            }
            if (_columnRoot != null) DestroyView(_columnRoot.gameObject);
            foreach (GameObject view in _views.Values) DestroyView(view);
            _views.Clear();
            _roofPlans.Clear();
            _entrances.Clear();
            _houseStyles.Clear();
            _hoardingWear.Clear();
        }

        private void OnTileChanged(CellAddress cell, ResolvedTile tile) => _changed.Add(cell);

        private void ExpandChangedRegions()
        {
            _roofPlans.Clear();
            _entrances.Clear();
            _houseStyles.Clear();
            // Collect nearby façades first, then traverse each affected roof component once.
            QuadTopology topology = _placement.State.Topology;
            var roofQueue = new Queue<CellAddress>();
            var seenRoofs = new HashSet<CellAddress>();
            foreach (CellAddress cell in _changed)
            {
                _dirty.Add(cell);
                DirtySpansNear(cell);
                foreach (int vertex in topology.GetCorners(cell.QuadIndex))
                    foreach (int quad in topology.GetVertexQuads(vertex))
                    {
                        // Corner timber and roof joins can span several floors.
                        // A change at either end must redraw the whole column.
                        for (int height = 0;
                            height < _placement.State.MaximumHeightSteps; height++)
                        {
                            var columnCell = new CellAddress(quad, height);
                            if (_solver.TryGetTile(columnCell, out ResolvedTile columnTile) &&
                                columnTile.Shape == CellShape.House)
                                _dirty.Add(columnCell);
                        }
                        for (int layer = Mathf.Max(0, cell.HeightStep - 1);
                            layer <= cell.HeightStep + 1; layer++)
                        {
                            var nearby = new CellAddress(quad, layer);
                            if (_solver.TryGetTile(nearby, out ResolvedTile near) &&
                                (near.Shape == CellShape.House ||
                                 // Story 021: a same-level neighbour can cover or uncover an arrow-slit face.
                                 (layer >= cell.HeightStep &&
                                  (near.Shape == CellShape.Wall || near.Shape == CellShape.Tower))))
                                _dirty.Add(nearby);
                            if (nearby.HeightStep <= cell.HeightStep &&
                                IsRoofedHouse(_placement.State, nearby) && seenRoofs.Add(nearby))
                                roofQueue.Enqueue(nearby);
                        }
                    }
            }
            _changed.Clear();
            // The roof height field depends on every exterior edge of its connected footprint.
            while (roofQueue.Count > 0)
            {
                CellAddress roof = roofQueue.Dequeue();
                _dirty.Add(roof);
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = topology.GetNeighbor(roof.QuadIndex, side);
                    var next = new CellAddress(neighbor, roof.HeightStep);
                    if (neighbor >= 0 && IsRoofedHouse(_placement.State, next) &&
                        seenRoofs.Add(next)) roofQueue.Enqueue(next);
                }
            }
            DirtyHouseStyleFootprints();
        }

        /// <summary>
        /// Story 022: a house style belongs to a whole footprint, and a footprint's style can follow from a wall or a
        /// courtyard that touches only one of its cells. Redraw every house footprint (and the storeys above it) that a
        /// changed region reached.
        /// </summary>
        private void DirtyHouseStyleFootprints()
        {
            CastleState state = _placement.State;
            QuadTopology topology = state.Topology;
            var queue = new Queue<CellAddress>();
            var seen = new HashSet<CellAddress>();
            foreach (CellAddress cell in _dirty)
                if (state.Classify(cell) == CellShape.House && seen.Add(cell)) queue.Enqueue(cell);
            while (queue.Count > 0)
            {
                CellAddress house = queue.Dequeue();
                _dirty.Add(house);
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = topology.GetNeighbor(house.QuadIndex, side);
                    if (neighbor < 0) continue;
                    var next = new CellAddress(neighbor, house.HeightStep);
                    if (state.Classify(next) == CellShape.House && seen.Add(next)) queue.Enqueue(next);
                }
                var above = new CellAddress(house.QuadIndex, house.HeightStep + 1);
                if (above.HeightStep < state.MaximumHeightSteps &&
                    state.Classify(above) == CellShape.House && seen.Add(above)) queue.Enqueue(above);
            }
        }

        private void Redraw(CellAddress cell)
        {
            if (_views.TryGetValue(cell, out GameObject old))
            {
                DestroyView(old);
                _views.Remove(cell);
            }
            if (!_solver.TryGetTile(cell, out ResolvedTile tile) || tile.BlockTypeId == null) return;

            var root = new GameObject(tile.Piece.Id + " " + cell.QuadIndex + ":" + cell.HeightStep);
            root.transform.SetParent(_pieceRoot, false);
            _views.Add(cell, root);
            DrawPiece(root.transform, cell, tile.Piece);
        }

        private static void DestroyView(GameObject view)
        {
            if (view == null) return;
            foreach (MeshFilter filter in view.GetComponentsInChildren<MeshFilter>())
                if (filter != null && filter.sharedMesh != null && filter.sharedMesh.name == GeneratedMeshName)
                    Destroy(filter.sharedMesh);
            Destroy(view);
        }

        private const string GeneratedMeshName = "Generated House";

        private void DrawPiece(Transform root, CellAddress cell, TilePieceDefinition piece)
        {
            PieceProportions p = _catalog.Proportions;
            GridData grid = _gridRenderer.Data;
            int[] quad = grid.Quads[cell.QuadIndex];
            Vector2 centre = Vector2.zero;
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                centre += grid.Vertices[quad[i]];
                shortest = Mathf.Min(shortest, Vector2.Distance(grid.Vertices[quad[i]], grid.Vertices[quad[(i + 1) % 4]]));
            }
            centre *= 0.25f;
            float width = shortest * p.FootprintFraction;
            float levelHeight = _placement.BlockHeight;
            bool exposedTop = piece.TopProfile == 0;
            root.localPosition = new Vector3(centre.x, cell.HeightStep * levelHeight, centre.y);
            if (piece.Kind == TilePieceKind.Gate)
            {
                Vector3 wallAxis = GateWallAxis(grid, cell, quad, centre, piece);
                // Local X spans the wall and its posts; local Z is the (closed) passage through it.
                root.localRotation = Quaternion.LookRotation(Vector3.Cross(wallAxis, Vector3.up), Vector3.up);
            }

            // Story 013: a block in the air keeps its own piece and gets a closed underside: an arch along its span, a
            // corbel under a wall reaching out from one support, a floor slab under a house or tower.
            bool air = _placement.State.IsAir(cell);
            if (air) DrawUnderside(root, cell, quad, centre, width, levelHeight, p, piece.Kind);

            switch (piece.Kind)
            {
                case TilePieceKind.House:
                    DrawHouse(root, cell, quad, centre, shortest, levelHeight, exposedTop, piece.Material);
                    return; // the house body reaches every joined edge itself
                case TilePieceKind.Wall:
                case TilePieceKind.Corner:
                {
                    float core = width * p.WallThickness;
                    AddCube(root, "Wall Core", new Vector3(0f, levelHeight * 0.5f, 0f),
                        new Vector3(core, levelHeight, core), CastleVisualStyle.Stone, true);
                    if (piece.BottomProfile == 0 && !air)
                        AddCube(root, "Beveled footing", new Vector3(0f, levelHeight * 0.08f, 0f),
                            new Vector3(core * 1.15f, levelHeight * 0.16f, core * 1.15f), CastleVisualStyle.DarkStone, true);
                    if (exposedTop)
                    {
                        float walk = width * p.WalkwayWidth, slab = levelHeight * p.WalkwayHeight;
                        AddCube(root, "Walkway", new Vector3(0f, levelHeight + slab * 0.5f, 0f),
                            new Vector3(walk, slab, walk), CastleVisualStyle.LightStone, true);
                        AddWallCrenels(root, width, levelHeight + slab, p, piece);
                    }
                    AddWallMasonry(root, cell, core, levelHeight);
                    AddWallDefences(root, cell, quad, centre, width, levelHeight, p, piece, exposedTop);
                    break;
                }
                case TilePieceKind.Tower:
                {
                    CollectOuterDirections(cell, quad, centre, piece, _outerDirections);
                    bool machicolated = exposedTop && cell.HeightStep + 1 >= p.MachicolationHeight;
                    DrawTower(root, cell, width, levelHeight, p, exposedTop, piece, !air, _outerDirections, machicolated);
                    break;
                }
                case TilePieceKind.Gate:
                {
                    DrawGate(root, cell, width, levelHeight, p, exposedTop);
                    break;
                }
                case TilePieceKind.Keep:
                {
                    AddCube(root, "Keep Base", new Vector3(0f, levelHeight * 0.5f, 0f),
                        new Vector3(width * p.KeepBase, levelHeight, width * p.KeepBase), CastleVisualStyle.LightStone, true);
                    if (exposedTop)
                    {
                        float crown = levelHeight * p.KeepCrownHeight;
                        AddCube(root, "Keep Crown", new Vector3(0f, levelHeight - crown * 0.5f, 0f),
                            new Vector3(width, crown, width), CastleVisualStyle.Verdigris, true);
                    }
                    break;
                }
                default:
                    AddCube(root, "Fallback Cell", new Vector3(0f, levelHeight * 0.5f, 0f),
                        new Vector3(width * 0.75f, levelHeight, width * 0.75f), piece.Material);
                    break;
            }

            // Every logical join reaches the shared edge; a wall top carries its walkway along the join.
            for (int side = 0; side < 4; side++)
            {
                if (piece.Profile(side) == 0) continue;
                Vector2 edge = (grid.Vertices[quad[side]] + grid.Vertices[quad[(side + 1) % 4]]) * 0.5f;
                Vector3 worldDirection = new Vector3(edge.x - centre.x, 0f, edge.y - centre.y);
                Vector3 localDirection = Quaternion.Inverse(root.localRotation) * worldDirection;
                if (piece.Kind == TilePieceKind.Gate)
                    AddGateJoin(root, localDirection, width, levelHeight, p, CastleVisualStyle.Stone);
                else
                {
                    AddArm(root, localDirection, width * p.ArmThickness, levelHeight, 0f, CastleVisualStyle.Stone);
                    bool wallTop = exposedTop && (piece.Kind == TilePieceKind.Wall || piece.Kind == TilePieceKind.Corner);
                    if (wallTop)
                    {
                        float slab = levelHeight * p.WalkwayHeight;
                        AddArm(root, localDirection, width * p.WalkwayWidth, slab, levelHeight, CastleVisualStyle.LightStone);
                    }
                }
            }

            // A higher defensive level still needs a return into a shorter house roof below it.
            if (_placement.State.IsGroundLevel(cell) ||
                (piece.Kind != TilePieceKind.Wall && piece.Kind != TilePieceKind.Corner &&
                 piece.Kind != TilePieceKind.Tower)) return;
            CastleState state = _placement.State;
            BuildingCellContext context = BuildingCellContext.Build(state, cell);
            for (int side = 0; side < 4; side++)
            {
                if (piece.Profile(side) != 0 || !context.Edge(side).TouchesLowerRoof) continue;
                Vector2 edge = (grid.Vertices[quad[side]] + grid.Vertices[quad[(side + 1) % 4]]) * 0.5f;
                Vector3 direction = new Vector3(edge.x - centre.x, 0f, edge.y - centre.y);
                Vector3 localDirection = Quaternion.Inverse(root.localRotation) * direction;
                float returnHeight = levelHeight * 0.90f;
                AddArm(root, localDirection, width * p.ArmThickness, returnHeight, 0f,
                    CastleVisualStyle.Stone);
                AddArm(root, localDirection, width * p.ArmThickness * 1.12f,
                    levelHeight * 0.07f, returnHeight, CastleVisualStyle.LightStone);
            }
        }

        // Arch shape under a span (story 013). The crown leaves this depth of masonry under the deck; the spring sits at
        // this fraction of the clear height below, and the rise is at most this fraction of half the span.
        private const float ArchCrownDepth = 0.15f;
        private const float ArchSpringFraction = 0.94f;
        private const float ArchMaxRiseOfHalfSpan = 0.90f;
        private const int ArchSlicesPerSegment = 4;

        private void DrawUnderside(Transform root, CellAddress cell, int[] quad, Vector2 centre, float width,
            float levelHeight, PieceProportions p, TilePieceKind kind)
        {
            CastleState state = _placement.State;
            bool wall = kind == TilePieceKind.Wall || kind == TilePieceKind.Corner;
            var run = new List<CellAddress>();
            if (wall && state.TryGetSpan(cell, run, out int index, out _, out CellAddress pierA, out CellAddress pierB))
            {
                DrawSpanArch(root, run, index, pierA, pierB, centre, width * p.ArmThickness, levelHeight);
                return;
            }
            float core = width * p.WallThickness;
            if (wall)
            {
                // Corbelled underside: three courses stepping in under the wall core.
                AddCube(root, "Corbel course", new Vector3(0f, -levelHeight * 0.10f, 0f),
                    new Vector3(core * 1.05f, levelHeight * 0.20f, core * 1.05f), CastleVisualStyle.LightStone, true);
                AddCube(root, "Corbel course", new Vector3(0f, -levelHeight * 0.28f, 0f),
                    new Vector3(core * 0.72f, levelHeight * 0.16f, core * 0.72f), CastleVisualStyle.Stone, true);
                AddCube(root, "Corbel course", new Vector3(0f, -levelHeight * 0.42f, 0f),
                    new Vector3(core * 0.40f, levelHeight * 0.12f, core * 0.40f), CastleVisualStyle.DarkStone, true);
                return;
            }

            // A house or tower in the air stands on a closed stone floor slab across its whole cell, with a corbel under it.
            GridData grid = _gridRenderer.Data;
            float slab = levelHeight * 0.10f;
            var mesh = new HouseMeshBuilder();
            var corners = new Vector2[4];
            for (int i = 0; i < 4; i++) corners[i] = grid.Vertices[quad[i]] - centre;
            mesh.AddQuad(V(corners[0], -slab), V(corners[1], -slab), V(corners[2], -slab), V(corners[3], -slab),
                Vector3.down);
            mesh.AddQuad(V(corners[0], 0f), V(corners[1], 0f), V(corners[2], 0f), V(corners[3], 0f), Vector3.up);
            for (int side = 0; side < 4; side++)
            {
                Vector2 a = corners[side], b = corners[(side + 1) % 4];
                Vector2 mid = (a + b) * 0.5f;
                mesh.AddQuad(V(a, -slab), V(b, -slab), V(b, 0f), V(a, 0f), new Vector3(mid.x, 0f, mid.y));
            }
            AddGeneratedMesh(root, "Air floor slab", mesh, CastleVisualStyle.DarkStone);
            AddCube(root, "Floor corbel", new Vector3(0f, -slab - levelHeight * 0.09f, 0f),
                new Vector3(core * 0.9f, levelHeight * 0.18f, core * 0.9f), CastleVisualStyle.Stone, true);
        }

        // One cell's share of the arch under a span. The arch runs from the centre of one pier to the centre of the other
        // along the run's cell centres and shared edge midpoints; every cell computes the same samples, so the slices meet.
        private void DrawSpanArch(Transform root, List<CellAddress> run, int index, CellAddress pierA,
            CellAddress pierB, Vector2 centre, float thickness, float levelHeight)
        {
            CastleState state = _placement.State;
            var path = new List<Vector2> { QuadCentre(pierA.QuadIndex) };
            CellAddress previous = pierA;
            foreach (CellAddress cell in run)
            {
                path.Add(SharedEdgeMid(previous.QuadIndex, cell.QuadIndex));
                path.Add(QuadCentre(cell.QuadIndex));
                previous = cell;
            }
            path.Add(SharedEdgeMid(previous.QuadIndex, pierB.QuadIndex));
            path.Add(QuadCentre(pierB.QuadIndex));

            var along = new float[path.Count];
            for (int i = 1; i < path.Count; i++) along[i] = along[i - 1] + Vector2.Distance(path[i - 1], path[i]);
            float span = along[path.Count - 1];
            int clearance = int.MaxValue;
            foreach (CellAddress cell in run) clearance = Mathf.Min(clearance, state.ClearanceBelow(cell));
            float crown = levelHeight * ArchCrownDepth;
            float rise = Mathf.Max(0f, Mathf.Min(clearance * levelHeight * ArchSpringFraction - crown,
                ArchMaxRiseOfHalfSpan * span * 0.5f));
            float spring = crown + rise;
            float Depth(float s)
            {
                float t = s / span * 2f - 1f;
                return spring - rise * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
            }

            int first = index == 0 ? 0 : 1 + 2 * index;
            int last = index == run.Count - 1 ? path.Count - 1 : 3 + 2 * index;
            var stone = new HouseMeshBuilder();
            var light = new HouseMeshBuilder();
            float half = thickness * 0.5f;
            for (int i = first; i < last; i++)
            {
                Vector2 a = path[i], b = path[i + 1];
                Vector2 normalA = SideNormal(path, i), normalB = SideNormal(path, i + 1);
                for (int k = 0; k < ArchSlicesPerSegment; k++)
                {
                    float t0 = (float)k / ArchSlicesPerSegment, t1 = (float)(k + 1) / ArchSlicesPerSegment;
                    Vector2 p0 = Vector2.Lerp(a, b, t0) - centre, p1 = Vector2.Lerp(a, b, t1) - centre;
                    Vector2 n0 = Vector2.Lerp(normalA, normalB, t0).normalized * half;
                    Vector2 n1 = Vector2.Lerp(normalA, normalB, t1).normalized * half;
                    float s0 = Mathf.Lerp(along[i], along[i + 1], t0), s1 = Mathf.Lerp(along[i], along[i + 1], t1);
                    float y0 = -Depth(s0), y1 = -Depth(s1);
                    Vector3 l0 = V(p0 - n0, 0f), r0 = V(p0 + n0, 0f), l1 = V(p1 - n1, 0f), r1 = V(p1 + n1, 0f);
                    Vector3 down0 = Vector3.up * y0, down1 = Vector3.up * y1;
                    Vector3 sideOut = V(n0, 0f);
                    // Alternate voussoir bands by their place along the whole span, so neighbouring cells agree.
                    HouseMeshBuilder mesh = (i * ArchSlicesPerSegment + k) % 3 == 0 ? stone : light;
                    mesh.AddQuad(l0, l1, l1 + down1, l0 + down0, -sideOut);
                    mesh.AddQuad(r0, r0 + down0, r1 + down1, r1, sideOut);
                    mesh.AddQuad(l0 + down0, l1 + down1, r1 + down1, r0 + down0, Vector3.down);
                    mesh.AddQuad(l0, r0, r1, l1, Vector3.up);
                    Vector3 forward = V(p1 - p0, 0f);
                    if (i == 0 && k == 0) mesh.AddQuad(l0, r0, r0 + down0, l0 + down0, -forward);
                    if (i + 1 == path.Count - 1 && k == ArchSlicesPerSegment - 1)
                        mesh.AddQuad(l1, l1 + down1, r1 + down1, r1, forward);
                }
            }
            AddGeneratedMesh(root, "Span arch stone", stone, CastleVisualStyle.Stone);
            AddGeneratedMesh(root, "Span arch light stone", light, CastleVisualStyle.LightStone);
        }

        // The horizontal normal of the arch path at a point: the average of the segments meeting there.
        private static Vector2 SideNormal(List<Vector2> path, int i)
        {
            Vector2 direction = Vector2.zero;
            if (i > 0) direction += (path[i] - path[i - 1]).normalized;
            if (i < path.Count - 1) direction += (path[i + 1] - path[i]).normalized;
            return new Vector2(-direction.y, direction.x).normalized;
        }

        private Vector2 QuadCentre(int quadIndex)
        {
            GridData grid = _gridRenderer.Data;
            int[] quad = grid.Quads[quadIndex];
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < 4; i++) sum += grid.Vertices[quad[i]];
            return sum * 0.25f;
        }

        private Vector2 SharedEdgeMid(int quadIndex, int neighbor)
        {
            GridData grid = _gridRenderer.Data;
            int[] quad = grid.Quads[quadIndex];
            QuadTopology topology = _placement.State.Topology;
            for (int side = 0; side < 4; side++)
                if (topology.GetNeighbor(quadIndex, side) == neighbor)
                    return (grid.Vertices[quad[side]] + grid.Vertices[quad[(side + 1) % 4]]) * 0.5f;
            return (QuadCentre(quadIndex) + QuadCentre(neighbor)) * 0.5f;
        }

        // Support columns (story 013): a stone pier per column segment, as wide as a wall core, in the wall material, with
        // a footing where it stands and a capital band under what it holds up. Columns are derived state, redrawn as a set.
        private void RedrawColumns()
        {
            CastleState state = _placement.State;
            _drawnColumnsVersion = state.ColumnsVersion;
            if (_columnRoot != null) DestroyView(_columnRoot.gameObject);
            _columnRoot = new GameObject("Support Columns").transform;
            _columnRoot.SetParent(_pieceRoot, false);
            PieceProportions p = _catalog.Proportions;
            float levelHeight = _placement.BlockHeight;
            foreach (CellAddress column in state.Columns)
            {
                GridData grid = _gridRenderer.Data;
                int[] quad = grid.Quads[column.QuadIndex];
                float shortest = float.PositiveInfinity;
                for (int i = 0; i < 4; i++)
                    shortest = Mathf.Min(shortest, Vector2.Distance(grid.Vertices[quad[i]], grid.Vertices[quad[(i + 1) % 4]]));
                float core = shortest * p.FootprintFraction * p.WallThickness;
                Vector2 at = QuadCentre(column.QuadIndex);
                var root = new GameObject("Column " + column.QuadIndex + ":" + column.HeightStep).transform;
                root.SetParent(_columnRoot, false);
                root.localPosition = new Vector3(at.x, column.HeightStep * levelHeight, at.y);
                AddCube(root, "Column pier", new Vector3(0f, levelHeight * 0.5f, 0f),
                    new Vector3(core, levelHeight, core), CastleVisualStyle.Stone, true);
                if (!state.IsColumn(new CellAddress(column.QuadIndex, column.HeightStep - 1)))
                    AddCube(root, "Column footing", new Vector3(0f, levelHeight * 0.08f, 0f),
                        new Vector3(core * 1.18f, levelHeight * 0.16f, core * 1.18f), CastleVisualStyle.DarkStone, true);
                if (!state.IsColumn(new CellAddress(column.QuadIndex, column.HeightStep + 1)))
                    AddCube(root, "Column capital", new Vector3(0f, levelHeight * 0.93f, 0f),
                        new Vector3(core * 1.14f, levelHeight * 0.14f, core * 1.14f), CastleVisualStyle.LightStone, true);
                else if ((column.QuadIndex + column.HeightStep) % 2 == 0)
                    AddCube(root, "Column course", new Vector3(0f, levelHeight * 0.5f, 0f),
                        new Vector3(core * 1.04f, levelHeight * 0.05f, core * 1.04f), CastleVisualStyle.DarkStone, true);
            }
        }

        // Spans reach up to 2N cells: an edit can change the arch of air blocks well beyond its vertex ring.
        private void DirtySpansNear(CellAddress cell)
        {
            CastleState state = _placement.State;
            QuadTopology topology = state.Topology;
            int reach = state.MaxOverhang * 2 + 2;
            for (int level = Mathf.Max(1, cell.HeightStep); level <= cell.HeightStep + 1 &&
                 level < state.MaximumHeightSteps; level++)
            {
                var seen = new HashSet<int> { cell.QuadIndex };
                var frontier = new List<int> { cell.QuadIndex };
                if (state.TryGetBlock(new CellAddress(cell.QuadIndex, level), out _))
                    _dirty.Add(new CellAddress(cell.QuadIndex, level));
                for (int step = 0; step < reach && frontier.Count > 0; step++)
                {
                    var next = new List<int>();
                    foreach (int quad in frontier)
                        for (int side = 0; side < 4; side++)
                        {
                            int neighbor = topology.GetNeighbor(quad, side);
                            if (neighbor < 0 || !seen.Add(neighbor)) continue;
                            var near = new CellAddress(neighbor, level);
                            if (!state.TryGetBlock(near, out _)) continue;
                            _dirty.Add(near);
                            next.Add(neighbor);
                        }
                    frontier = next;
                }
            }
        }

        private static void DrawGate(Transform root, CellAddress cell, float width, float height,
            PieceProportions p, bool exposedTop)
        {
            float depth = width * p.WallThickness;
            float post = width * p.GatePostWidth;
            float x = (width - post) * 0.5f;
            float spring = height * 0.32f;
            float inner = width * 0.27f;
            float outer = width * 0.39f;
            for (int side = -1; side <= 1; side += 2)
            {
                AddCube(root, "Stone jamb", new Vector3(side * x, height * 0.5f, 0f),
                    new Vector3(post, height, depth), CastleVisualStyle.Stone, true);
                AddCylinder(root, "Rounded gate pier", new Vector3(side * x, height * 0.5f, depth * 0.42f),
                    new Vector3(post * 0.85f, height, post * 0.85f), CastleVisualStyle.LightStone);
                AddCube(root, "Jamb footing", new Vector3(side * x, height * 0.08f, 0f),
                    new Vector3(post * 1.13f, height * 0.16f, depth * 1.17f), CastleVisualStyle.DarkStone, true);
            }

            // Seven individually shaped voussoirs form the visible stone arch on both faces.
            for (int i = 0; i < 7; i++)
                AddArchStone(root, i, spring, inner, outer, depth * 1.12f,
                    i == 3 ? CastleVisualStyle.LightStone : i % 3 == 0 ? CastleVisualStyle.DarkStone : CastleVisualStyle.Stone);

            AddCube(root, "Arch backing", new Vector3(0f, height * 0.90f, 0f),
                new Vector3(width * 0.84f, height * 0.20f, depth), CastleVisualStyle.Stone, true);
            AddCube(root, "Recessed opening", new Vector3(0f, (spring + inner) * 0.48f, -depth * 0.05f),
                new Vector3(inner * 1.94f, spring + inner, depth * 0.65f), CastleVisualStyle.Recess);
            float doorWidth = inner * 0.94f;
            float plankWidth = doorWidth / 4f;
            for (int leaf = -1; leaf <= 1; leaf += 2)
            {
                for (int plank = 0; plank < 4; plank++)
                {
                    float px = leaf * (doorWidth * 0.5f) + (plank - 1.5f) * plankWidth;
                    AddCube(root, "Wooden door plank", new Vector3(px, (spring + inner) * 0.44f, depth * 0.38f),
                        new Vector3(plankWidth * 0.94f, (spring + inner) * 0.88f, depth * 0.11f),
                        CastleVisualStyle.Wood, true);
                }
                AddCube(root, "Iron cross strap", new Vector3(leaf * doorWidth * 0.5f,
                    height * 0.19f, depth * 0.45f), new Vector3(doorWidth * 0.91f, height * 0.025f,
                    depth * 0.035f), CastleVisualStyle.Recess);
            }
            if (exposedTop)
            {
                AddCube(root, "Gate parapet", new Vector3(0f, height * 1.02f, 0f),
                    new Vector3(width * 0.96f, height * 0.10f, depth * 1.3f), CastleVisualStyle.LightStone, true);
                for (int i = -2; i <= 2; i++)
                    AddCube(root, "Gate merlon", new Vector3(i * width * 0.21f, height * 1.14f, 0f),
                        new Vector3(width * 0.13f, height * 0.22f, depth * 1.25f), CastleVisualStyle.Stone, true);
            }
        }

        private static void AddArchStone(Transform root, int index, float spring, float inner, float outer,
            float depth, Material material)
        {
            float a = index * Mathf.PI / 7f;
            float b = (index + 1) * Mathf.PI / 7f;
            float gap = 0.008f;
            a += gap;
            b -= gap;
            var mesh = new HouseMeshBuilder();
            Vector3 Point(float radius, float angle, float z) =>
                new Vector3(Mathf.Cos(angle) * radius, spring + Mathf.Sin(angle) * radius, z);
            Vector3 i0 = Point(inner, a, -depth * 0.5f), i1 = Point(inner, b, -depth * 0.5f);
            Vector3 o0 = Point(outer, a, -depth * 0.5f), o1 = Point(outer, b, -depth * 0.5f);
            Vector3 v = Vector3.back;
            mesh.AddQuad(i0, o0, o1, i1, v);
            mesh.AddQuad(i0 + Vector3.forward * depth, i1 + Vector3.forward * depth,
                o1 + Vector3.forward * depth, o0 + Vector3.forward * depth, Vector3.forward);
            mesh.AddQuad(o0, o0 + Vector3.forward * depth, o1 + Vector3.forward * depth, o1,
                (o0 + o1) * 0.5f - new Vector3(0f, spring, 0f));
            mesh.AddQuad(i0, i1, i1 + Vector3.forward * depth, i0 + Vector3.forward * depth,
                new Vector3(0f, spring, 0f) - (i0 + i1) * 0.5f);
            mesh.AddQuad(i0, i0 + Vector3.forward * depth, o0 + Vector3.forward * depth, o0,
                new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f));
            mesh.AddQuad(i1, o1, o1 + Vector3.forward * depth, i1 + Vector3.forward * depth,
                new Vector3(-Mathf.Sin(b), Mathf.Cos(b), 0f));
            var stone = new GameObject(index == 3 ? "Oversized keystone" : "Arch voussoir");
            stone.transform.SetParent(root, false);
            stone.AddComponent<MeshFilter>().sharedMesh = mesh.Build(GeneratedMeshName);
            stone.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (index == 3) stone.transform.localScale = new Vector3(1.07f, 1.04f, 1.04f);
        }

        private static void DrawTower(Transform root, CellAddress cell, float width, float height,
            PieceProportions p, bool exposedTop, TilePieceDefinition piece, bool footing,
            List<Vector3> outerDirections, bool machicolated)
        {
            float diameter = width * Mathf.Max(0.61f, p.TowerDiameter);
            AddCylinder(root, "Faceted stone tower", new Vector3(0f, height * 0.5f, 0f),
                new Vector3(diameter, height, diameter), CastleVisualStyle.Stone);
            if (piece.BottomProfile == 0 && footing)
                AddCylinder(root, "Wider beveled base", new Vector3(0f, height * 0.08f, 0f),
                    new Vector3(diameter * 1.17f, height * 0.16f, diameter * 1.17f), CastleVisualStyle.DarkStone);
            AddCylinder(root, "Stone band", new Vector3(0f, height * 0.76f, 0f),
                new Vector3(diameter * 1.055f, height * 0.055f, diameter * 1.055f), CastleVisualStyle.LightStone);
            // Story 021: slits only on the faces that look toward the nearest spawn edge, slits_per_level on each.
            int slits = p.SlitsPerLevel;
            foreach (Vector3 direction in outerDirections)
            {
                float facing = Mathf.Atan2(direction.x, direction.z);
                for (int k = 0; k < slits; k++)
                {
                    float angle = facing + (k - (slits - 1) * 0.5f) * TowerSlitSpacingRadians;
                    Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    var slit = AddCube(root, "Recessed arrow slit", outward * diameter * 0.48f +
                        Vector3.up * height * 0.53f,
                        new Vector3(diameter * 0.075f, height * 0.26f, diameter * 0.018f), CastleVisualStyle.Recess, true);
                    slit.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                }
            }
            if (!exposedTop) return;
            if (machicolated) AddMachicolations(root, diameter, height, p);
            AddCylinder(root, "Defensive platform", new Vector3(0f, height * 1.03f, 0f),
                new Vector3(diameter * 1.24f, height * 0.11f, diameter * 1.24f), CastleVisualStyle.LightStone);
            AddCylinder(root, "Visible stone floor", new Vector3(0f, height * 1.10f, 0f),
                new Vector3(diameter * 0.97f, height * 0.018f, diameter * 0.97f), CastleVisualStyle.DarkStone);
            int crownVariant = CastleVisualStyle.EdgeVariant(cell.QuadIndex,
                cell.QuadIndex + 1, cell.HeightStep, 3);
            if (crownVariant == 1)
                AddCylinder(root, "Raised tower crown", new Vector3(0f, height * 1.15f, 0f),
                    new Vector3(diameter * 0.78f, height * 0.10f, diameter * 0.78f),
                    CastleVisualStyle.Roof);
            else if (crownVariant == 2)
                AddCylinder(root, "Open tower lantern", new Vector3(0f, height * 1.19f, 0f),
                    new Vector3(diameter * 0.35f, height * 0.18f, diameter * 0.35f),
                    CastleVisualStyle.Roof);
            for (int i = 0; i < 8; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 0.25f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var crenel = AddCube(root, "Chunky tower merlon", radial * diameter * 0.52f +
                    Vector3.up * height * 1.20f,
                    new Vector3(diameter * 0.23f, height * 0.22f, diameter * 0.16f),
                    i % 3 == 0 ? CastleVisualStyle.LightStone : CastleVisualStyle.Stone, true);
                crenel.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            }
        }

        private static void AddWallCrenels(Transform root, float width, float height,
            PieceProportions p, TilePieceDefinition piece)
        {
            float core = width * p.WallThickness;
            for (int side = 0; side < 4; side++)
            {
                // Keep the middle of connected edges clear so neighboring modules make one walkway.
                if (piece.Profile(side) != 0) continue;
                float sign = side < 2 ? 1f : -1f;
                for (int end = -1; end <= 1; end += 2)
                {
                    Vector3 point = side % 2 == 0
                        ? new Vector3(end * core * 0.36f, height + width * 0.08f, sign * core * 0.46f)
                        : new Vector3(sign * core * 0.46f, height + width * 0.08f, end * core * 0.36f);
                    AddCube(root, "Wall merlon", point,
                        new Vector3(core * 0.30f, width * 0.16f, core * 0.30f), CastleVisualStyle.Stone, true);
                }
            }
        }

        private static void AddWallMasonry(Transform root, CellAddress cell, float core, float height)
        {
            if ((cell.QuadIndex * 17 + cell.HeightStep * 11) % 3 != 0) return;
            AddCube(root, "Sparse lavender masonry", new Vector3(core * 0.22f,
                height * 0.34f, -core * 0.49f),
                new Vector3(core * 0.24f, height * 0.13f, core * 0.045f), CastleVisualStyle.DarkStone, true);
        }

        // ---- Story 021: wall-top defences (art bible 6). Chosen by rule from shape and height, never by the player. ----

        // Angle between neighbouring slits on one tower face, and the roof tilt of a hoarding gallery.
        private const float TowerSlitSpacingRadians = 0.36f;
        private const float HoardingRoofTiltDegrees = 18f;

        /// <summary>
        /// Steps from each quad to the nearest map-edge quad, where walkers spawn. Built once: the grid never changes.
        /// </summary>
        private int BorderDistance(int quadIndex)
        {
            EnsureBorderField();
            return _borderDistance[quadIndex];
        }

        private void EnsureBorderField()
        {
            if (_borderDistance != null) return;
            QuadTopology topology = _placement.State.Topology;
            _borderDistance = BuildBorderDistance(topology, out _borderSource);
            GridData grid = _gridRenderer.Data;
            Vector2 sum = Vector2.zero;
            for (int v = 0; v < grid.Vertices.Count; v++) sum += grid.Vertices[v];
            _mapCentroid = grid.Vertices.Count > 0 ? sum / grid.Vertices.Count : Vector2.zero;
        }

        private static int[] BuildBorderDistance(QuadTopology topology, out int[] source)
        {
            var distance = new int[topology.QuadCount];
            source = new int[topology.QuadCount];
            var queue = new Queue<int>();
            for (int q = 0; q < distance.Length; q++)
            {
                distance[q] = int.MaxValue;
                source[q] = -1;
                for (int side = 0; side < 4; side++)
                {
                    if (topology.GetNeighbor(q, side) >= 0) continue;
                    distance[q] = 0;
                    source[q] = q;
                    queue.Enqueue(q);
                    break;
                }
            }
            while (queue.Count > 0)
            {
                int q = queue.Dequeue();
                for (int side = 0; side < 4; side++)
                {
                    int next = topology.GetNeighbor(q, side);
                    if (next < 0 || distance[next] != int.MaxValue) continue;
                    distance[next] = distance[q] + 1;
                    source[next] = source[q];
                    queue.Enqueue(next);
                }
            }
            return distance;
        }

        /// <summary>
        /// Unit grid-plane direction from a quad toward its nearest map edge, where walkers spawn: toward the nearest
        /// border quad, or straight out from the map centre for a quad on the border itself.
        /// </summary>
        private Vector2 TowardSpawnEdge(int quadIndex)
        {
            EnsureBorderField();
            Vector2 here = QuadCentre(quadIndex);
            int source = _borderSource[quadIndex];
            Vector2 toward = source >= 0 && source != quadIndex ? QuadCentre(source) - here : here - _mapCentroid;
            return toward.sqrMagnitude > 1e-8f ? toward.normalized : Vector2.up;
        }

        // A face counts as outer up to this far past side-on (cosine): a wall running toward the edge is exposed on
        // both long faces, a wall running along the edge only on the face toward it.
        private const float OuterFaceMinCosine = -0.25f;

        /// <summary>
        /// Whether an exposed face looks toward the nearest spawn edge: it is on the map border, or its outward direction
        /// points toward the nearest edge (or side-on to it), and nothing stands against it at this level. Faces toward
        /// the courtyard are inner faces.
        /// </summary>
        private bool FacesSpawnEdge(CellAddress cell, int side)
        {
            int neighbor = _placement.State.Topology.GetNeighbor(cell.QuadIndex, side);
            if (neighbor < 0) return true;
            if (_placement.State.IsSolid(new CellAddress(neighbor, cell.HeightStep))) return false;
            Vector2 outward = QuadCentre(neighbor) - QuadCentre(cell.QuadIndex);
            if (outward.sqrMagnitude < 1e-8f) return false;
            return Vector2.Dot(outward.normalized, TowardSpawnEdge(cell.QuadIndex)) >= OuterFaceMinCosine;
        }

        private Vector3 SideDirection(int[] quad, Vector2 centre, int side)
        {
            GridData grid = _gridRenderer.Data;
            Vector2 edge = (grid.Vertices[quad[side]] + grid.Vertices[quad[(side + 1) % 4]]) * 0.5f;
            return new Vector3(edge.x - centre.x, 0f, edge.y - centre.y);
        }

        /// <summary>Local directions (cell centre to edge midpoint) of the exposed sides that face the nearest spawn edge.</summary>
        private void CollectOuterDirections(CellAddress cell, int[] quad, Vector2 centre, TilePieceDefinition piece,
            List<Vector3> directions)
        {
            directions.Clear();
            for (int side = 0; side < 4; side++)
                if (piece.Profile(side) == 0 && FacesSpawnEdge(cell, side))
                    directions.Add(SideDirection(quad, centre, side));
        }

        // The wall core is an axis-aligned box: faces 0..3 are +x, +z, -x, -z. A side snaps to the core face it looks at.
        private static int AxisFace(Vector3 direction)
        {
            if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.z)) return direction.x >= 0f ? 0 : 2;
            return direction.z >= 0f ? 1 : 3;
        }

        private static Vector3 FaceNormal(int face) =>
            face == 0 ? Vector3.right : face == 1 ? Vector3.forward : face == 2 ? Vector3.left : Vector3.back;

        // A box size given along a face normal, its tangent and up; normal and tangent are world axes here.
        private static Vector3 FaceBox(Vector3 normal, Vector3 tangent, float alongNormal, float alongTangent, float up) =>
            new Vector3(Mathf.Abs(normal.x), 0f, Mathf.Abs(normal.z)) * alongNormal + tangent * alongTangent +
            Vector3.up * up;

        /// <summary>
        /// Arrow slits on every outer face of this wall level, and a timber hoarding along the outer faces of a wall top at
        /// <see cref="PieceProportions.HoardingHeight"/> levels or more. Inner faces stay plain.
        /// </summary>
        private void AddWallDefences(Transform root, CellAddress cell, int[] quad, Vector2 centre, float width,
            float levelHeight, PieceProportions p, TilePieceDefinition piece, bool exposedTop)
        {
            float core = width * p.WallThickness;
            int outerFaces = 0, joinedFaces = 0;
            for (int side = 0; side < 4; side++)
            {
                int face = AxisFace(SideDirection(quad, centre, side));
                if (piece.Profile(side) != 0) joinedFaces |= 1 << face;
                else if (FacesSpawnEdge(cell, side)) outerFaces |= 1 << face;
            }
            outerFaces &= ~joinedFaces; // an arm already covers that face

            for (int face = 0; face < 4; face++)
            {
                if ((outerFaces & (1 << face)) == 0) continue;
                Vector3 normal = FaceNormal(face);
                Vector3 tangent = new Vector3(Mathf.Abs(normal.z), 0f, Mathf.Abs(normal.x));
                AddWallSlits(root, normal, tangent, core, levelHeight, p.SlitsPerLevel);
            }

            bool hoarded = exposedTop && cell.HeightStep + 1 >= p.HoardingHeight;
            HoardingWear wear = _hoardingWear.TryGetValue(cell.QuadIndex, out HoardingWear stored) ? stored : HoardingWear.Intact;
            if (hoarded && wear != HoardingWear.Gone)
                AddWallHoardings(root, cell, quad, centre, width, levelHeight, p, piece, wear);
        }

        /// <summary>
        /// Timber hoardings that follow the wall itself: one gallery along each wall arm (centre to joined edge), on the
        /// arm side that looks toward the nearest spawn edge (or both sides when the arm runs toward it). Neighbouring cells
        /// meet at the shared edge; each run also reaches back past the centre so a bend closes. A free wall end gets a
        /// short gallery across its end when that end faces the edge.
        /// </summary>
        private void AddWallHoardings(Transform root, CellAddress cell, int[] quad, Vector2 centre, float width,
            float levelHeight, PieceProportions p, TilePieceDefinition piece, HoardingWear wear)
        {
            Vector2 toward = TowardSpawnEdge(cell.QuadIndex);
            float armWidth = width * p.ArmThickness;
            float depth = width * p.HoardingDepth;
            int arms = 0, lastArm = -1;
            for (int side = 0; side < 4; side++)
            {
                if (piece.Profile(side) == 0) continue;
                arms++;
                lastArm = side;
                Vector3 toEdge = SideDirection(quad, centre, side);
                float length = new Vector2(toEdge.x, toEdge.z).magnitude;
                if (length < 1e-5f) continue;
                Vector2 along = new Vector2(toEdge.x, toEdge.z) / length;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector2 outward = new Vector2(-along.y, along.x) * sign;
                    if (Vector2.Dot(outward, toward) < OuterFaceMinCosine) continue;
                    AddHoardingRun(root, along, outward, armWidth * 0.5f + depth, length, armWidth, width,
                        levelHeight, p, wear);
                }
            }
            if (arms != 1) return;
            // A free end: the gallery wraps across it when the end looks toward the spawn edge.
            Vector3 armDirection = SideDirection(quad, centre, lastArm);
            Vector2 endOutward = -new Vector2(armDirection.x, armDirection.z).normalized;
            if (Vector2.Dot(endOutward, toward) < OuterFaceMinCosine) return;
            Vector2 endAlong = new Vector2(endOutward.y, -endOutward.x);
            float half = armWidth * 0.5f + depth;
            AddHoardingRun(root, endAlong, endOutward, half, half, armWidth, width, levelHeight, p, wear);
        }

        // One straight gallery in a child frame whose +z runs along the wall and whose +x is the outward side.
        private static void AddHoardingRun(Transform root, Vector2 along, Vector2 outward, float back, float forward,
            float wallWidth, float width, float levelHeight, PieceProportions p, HoardingWear wear)
        {
            var run = new GameObject("Hoarding run").transform;
            run.SetParent(root, false);
            Vector3 forwardAxis = new Vector3(along.x, 0f, along.y);
            run.localRotation = Quaternion.LookRotation(forwardAxis, Vector3.up);
            // LookRotation's local +x is (along.y, -along.x); flip so +x is the outward side.
            Vector3 right = new Vector3(along.y, 0f, -along.x);
            Vector3 normal = Vector3.Dot(right, new Vector3(outward.x, 0f, outward.y)) >= 0f ? Vector3.right : Vector3.left;
            AddHoarding(run, normal, Vector3.forward, back, forward, wallWidth, width, levelHeight, p, wear);
        }

        private static void AddWallSlits(Transform root, Vector3 normal, Vector3 tangent, float core, float levelHeight,
            int count)
        {
            float spacing = count > 0 ? core * 0.8f / count : 0f;
            for (int k = 0; k < count; k++)
            {
                float offset = (k - (count - 1) * 0.5f) * spacing;
                AddCube(root, "Arrow slit", normal * (core * 0.5f) + tangent * offset + Vector3.up * (levelHeight * 0.5f),
                    FaceBox(normal, tangent, core * 0.12f, Mathf.Max(CastleVisualStyle.MinFeature, core * 0.16f),
                        levelHeight * 0.42f),
                    CastleVisualStyle.Recess, true);
            }
        }

        /// <summary>
        /// A covered timber gallery overhanging one outer wall face, carried on joists through the wall. Wear follows the
        /// wall's damage tier: scorched loses its roof and part of its height, burnt leaves only charred joist stubs.
        /// </summary>
        private static void AddHoarding(Transform root, Vector3 normal, Vector3 tangent, float minus, float plus,
            float core, float width, float levelHeight, PieceProportions p, HoardingWear wear)
        {
            float depth = width * p.HoardingDepth;
            float rise = levelHeight * p.HoardingRise;
            float face = core * 0.5f;
            float length = minus + plus;
            float middle = (plus - minus) * 0.5f;
            float floorY = levelHeight - rise * 0.2f;
            bool burnt = wear == HoardingWear.Burnt;

            // Joists: chunky beams through the wall face carrying the gallery floor.
            float joistHeight = rise * 0.16f;
            float joistInner = face - core * 0.15f;
            float joistOuter = face + (burnt ? depth * 0.45f : depth);
            for (int j = 0; j < 3; j++)
            {
                float t = -minus + length * (j + 0.5f) / 3f;
                AddCube(root, burnt ? "Charred hoarding joist" : "Hoarding joist",
                    normal * ((joistInner + joistOuter) * 0.5f) + tangent * t + Vector3.up * (floorY - joistHeight * 0.5f),
                    FaceBox(normal, tangent, joistOuter - joistInner, width * 0.07f, joistHeight),
                    burnt ? CastleVisualStyle.Recess : CastleVisualStyle.Wood, true);
            }
            if (burnt) return;

            bool scorched = wear == HoardingWear.Scorched;
            float galleryHeight = scorched ? rise * 0.6f : rise;
            Vector3 galleryCentre = normal * (face + depth * 0.5f) + tangent * middle;
            AddCube(root, "Hoarding gallery", galleryCentre + Vector3.up * (floorY + galleryHeight * 0.5f),
                FaceBox(normal, tangent, depth, length, galleryHeight), CastleVisualStyle.Wood, true);
            if (scorched)
            {
                // A charred, broken top edge: the outline changes, not only the colour (art bible 3.2).
                float band = rise * 0.14f;
                AddCube(root, "Charred hoarding edge", galleryCentre + Vector3.up * (floorY + galleryHeight - band * 0.3f),
                    FaceBox(normal, tangent, depth * 1.04f, length * 0.7f, band), CastleVisualStyle.Recess, true);
                return;
            }

            // Shooting openings in the gallery front, then a pent roof sloping down and out.
            for (int k = -1; k <= 1; k += 2)
                AddCube(root, "Hoarding opening",
                    normal * (face + depth) + tangent * (middle + k * length * 0.22f) + Vector3.up * (floorY + rise * 0.5f),
                    FaceBox(normal, tangent, depth * 0.1f, Mathf.Max(CastleVisualStyle.MinFeature, width * 0.09f), rise * 0.3f),
                    CastleVisualStyle.Recess, true);
            float roofThickness = rise * 0.14f;
            GameObject roof = AddCube(root, "Hoarding roof",
                normal * (face + depth * 0.5f) + tangent * middle + Vector3.up * (floorY + rise + roofThickness * 0.5f),
                FaceBox(normal, tangent, depth * 1.3f, length * 1.04f, roofThickness), CastleVisualStyle.RoofEdge, true);
            roof.transform.localRotation = Quaternion.AngleAxis(HoardingRoofTiltDegrees, Vector3.Cross(Vector3.up, normal));
        }

        /// <summary>
        /// Stone machicolations under a tall tower's cap: a wider parapet ring carried on stepped Kiln Stone corbels, with
        /// dark drop openings between them.
        /// </summary>
        private static void AddMachicolations(Transform root, float diameter, float height, PieceProportions p)
        {
            float radius = diameter * 0.5f;
            float rim = radius * p.MachicolationSpread;
            float top = height * 0.975f; // underside of the defensive platform
            float corbel = height * 0.2f;
            int count = p.MachicolationCorbels;
            AddCylinder(root, "Machicolation parapet", new Vector3(0f, height * 1.03f, 0f),
                new Vector3(rim * 2f, height * 0.11f, rim * 2f), CastleVisualStyle.LightStone);
            float inner = radius * 0.95f;
            float lowerOuter = radius + (rim - radius) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                // Corbels sit under the merlons (centred at (i + 0.5) steps), openings between them.
                float angle = (i + 0.5f) * Mathf.PI * 2f / count;
                Quaternion turn = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                GameObject upper = AddCube(root, "Machicolation corbel",
                    radial * ((inner + rim) * 0.5f) + Vector3.up * (top - corbel * 0.25f),
                    new Vector3(rim - inner, corbel * 0.5f, diameter * 0.13f), CastleVisualStyle.Stone, true);
                upper.transform.localRotation = turn;
                GameObject lower = AddCube(root, "Machicolation corbel step",
                    radial * ((inner + lowerOuter) * 0.5f) + Vector3.up * (top - corbel * 0.75f),
                    new Vector3(lowerOuter - inner, corbel * 0.5f, diameter * 0.11f), CastleVisualStyle.Stone, true);
                lower.transform.localRotation = turn;

                float gap = i * Mathf.PI * 2f / count;
                Vector3 gapRadial = new Vector3(Mathf.Cos(gap), 0f, Mathf.Sin(gap));
                GameObject opening = AddCube(root, "Machicolation opening",
                    gapRadial * radius + Vector3.up * (top - corbel * 0.45f),
                    new Vector3(diameter * 0.04f, corbel * 0.8f, diameter * 0.14f), CastleVisualStyle.Recess, true);
                opening.transform.localRotation = Quaternion.Euler(0f, -gap * Mathf.Rad2Deg, 0f);
            }
        }

        /// <summary>
        /// One house cell as a prism. Neighboring cells share the exact grid vertices so irregular
        /// quads cannot leave cracks at exterior corners. Internal house walls are omitted.
        /// </summary>
        private void DrawHouse(Transform root, CellAddress cell, int[] quad, Vector2 centre, float shortest,
            float levelHeight, bool exposedTop, Material material)
        {
            GridData grid = _gridRenderer.Data;
            CastleState state = _placement.State;
            BuildingCellContext context = BuildingCellContext.Build(state, cell);
            int colorIndex = state.TryGetBlock(cell, out BlockRecord record) ? record.ColorIndex : 0;
            bool terrace = exposedTop && state.IsTerrace(cell);

            var local = new Vector2[4];
            var normals = new Vector2[4];
            for (int i = 0; i < 4; i++) local[i] = grid.Vertices[quad[i]] - centre;
            for (int side = 0; side < 4; side++)
            {
                Vector2 direction = local[(side + 1) % 4] - local[side];
                normals[side] = new Vector2(-direction.y, direction.x).normalized; // inward for counter-clockwise quads
            }

            // The roof also uses these grid vertices. Exact endpoints matter more than an inset on
            // an irregular grid: two separately inset facade edges do not meet at their shared vertex.
            Vector2[] corners = local;

            // Story 022: the construction style follows the footprint's context, never the player.
            // The player's façade colour stays on every plaster surface whatever the style.
            PieceProportions proportions = _catalog.Proportions;
            HouseStyle style = ResolveHouseStyle(state, cell);
            bool groundStorey = state.IsGroundLevel(cell) || state.Classify(
                new CellAddress(cell.QuadIndex, cell.HeightStep - 1)) != CellShape.House;
            bool storeyAbove = state.Classify(
                new CellAddress(cell.QuadIndex, cell.HeightStep + 1)) == CellShape.House;
            float stoneTop = style == HouseStyle.StoneGround && groundStorey ?
                (storeyAbove ? levelHeight : levelHeight * proportions.StoneSocleHeight) : 0f;
            bool timberFramed = style == HouseStyle.TimberFramed;

            var mesh = new HouseMeshBuilder();
            var stoneBase = new HouseMeshBuilder();
            for (int side = 0; side < 4; side++)
            {
                if (context.Edge(side).JoinsHouse) continue;
                Vector2 c0 = corners[side], c1 = corners[(side + 1) % 4];
                Vector3 outward = new Vector3(-normals[side].x, 0f, -normals[side].y);
                if (stoneTop > 0f)
                    stoneBase.AddQuad(V(c0, 0f), V(c1, 0f), V(c1, stoneTop), V(c0, stoneTop), outward);
                if (stoneTop < levelHeight)
                    mesh.AddQuad(V(c0, stoneTop), V(c1, stoneTop),
                        V(c1, levelHeight), V(c0, levelHeight), outward);
            }
            AddGeneratedMesh(root, "Stone ground floor", stoneBase, CastleVisualStyle.Stone);

            if (!exposedTop)
            {
                // Lower levels get no finish, only a lid so gaps around the piece above stay closed.
                mesh.AddQuad(V(corners[0], levelHeight), V(corners[1], levelHeight),
                    V(corners[2], levelHeight), V(corners[3], levelHeight), Vector3.up);
            }
            else if (terrace)
            {
                var paving = new HouseMeshBuilder();
                paving.AddQuad(V(corners[0], levelHeight * 1.05f),
                    V(corners[1], levelHeight * 1.05f),
                    V(corners[2], levelHeight * 1.05f),
                    V(corners[3], levelHeight * 1.05f), Vector3.up);
                AddGeneratedMesh(root, "Courtyard terrace paving", paving,
                    CastleVisualStyle.LightStone);
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = context.Edge(side).NeighborQuad;
                    if (neighbor >= 0 && state.IsTerrace(new CellAddress(neighbor, cell.HeightStep)))
                        continue;
                    Vector2 mid = (corners[side] + corners[(side + 1) % 4]) * 0.5f;
                    float length = Vector2.Distance(corners[side], corners[(side + 1) % 4]);
                    Vector3 outward = new Vector3(-normals[side].x, 0f, -normals[side].y);
                    if (context.Edge(side).NeighborAboveShape == CellShape.House)
                    {
                        AddTerraceStairs(root, mid, outward, shortest, levelHeight);
                        continue;
                    }
                    var parapet = AddCube(root, "Terrace parapet",
                        new Vector3(mid.x, levelHeight * 1.16f, mid.y) -
                        outward * shortest * 0.035f,
                        new Vector3(length, levelHeight * 0.24f, shortest * 0.07f),
                        CastleVisualStyle.Stone, true);
                    parapet.transform.localRotation = Quaternion.LookRotation(outward);
                }
            }
            else
            {
                HouseRoofPlan roofPlan = BuildRoofPlan(grid, state, cell, levelHeight);
                var roof = new HouseMeshBuilder();
                var roofRidges = new HouseMeshBuilder();
                var roofFascia = new HouseMeshBuilder();
                var gables = new HouseMeshBuilder();
                AddFootprintRoof(roof, roofRidges, gables, grid, cell, quad, centre,
                    context, roofPlan, shortest);
                for (int side = 0; side < 4; side++)
                {
                    if (context.Edge(side).SharesRoof) continue;
                    Vector2 c0 = corners[side], c1 = corners[(side + 1) % 4];
                    Vector3 outward = new Vector3(-normals[side].x, 0f, -normals[side].y);
                    roofFascia.AddQuad(V(c0, levelHeight * 0.91f),
                        V(c1, levelHeight * 0.91f), V(c1, levelHeight),
                        V(c0, levelHeight), outward);
                    if (roofPlan.TryGableWindow(quad[side], quad[(side + 1) % 4],
                        out Vector2 gableWindow))
                    {
                        float rise = roofPlan.HeightAt(gableWindow) - roofPlan.EaveHeight;
                        if (rise > levelHeight * 0.22f)
                        {
                            Vector2 localWindow = gableWindow - centre;
                            float size = Mathf.Min(shortest * 0.18f, rise * 0.28f);
                            Vector3 windowCentre = new Vector3(localWindow.x,
                                roofPlan.EaveHeight + rise * 0.42f, localWindow.y) +
                                outward * shortest * 0.018f;
                            Quaternion facing = Quaternion.LookRotation(outward);
                            var recess = AddCube(root, "Gable window recess", windowCentre,
                                new Vector3(size * 1.23f, size * 1.23f, shortest * 0.035f),
                                CastleVisualStyle.Recess, true);
                            recess.transform.localRotation = facing;
                            var window = AddCube(root, "Gable window", windowCentre +
                                outward * shortest * 0.021f,
                                new Vector3(size, size, shortest * 0.025f),
                                CastleVisualStyle.Wood, true);
                            window.transform.localRotation = facing;
                        }
                    }
                    CellShape above = context.Edge(side).NeighborAboveShape;
                    if (above == CellShape.House || above == CellShape.Wall ||
                        above == CellShape.Tower)
                        AddRoofWallFlashing(root, c0, c1, centre, normals[side], outward,
                            roofPlan, shortest, levelHeight);
                }
                AddGeneratedRoof(root, "Tiled roof", roof, CastleVisualStyle.TiledRoofFor(colorIndex),
                    roofPlan.RidgeAxis, centre, shortest, levelHeight);
                AddGeneratedMesh(root, "Continuous roof ridges", roofRidges,
                    CastleVisualStyle.RoofEdge);
                AddGeneratedMesh(root, "Continuous roof fascia", roofFascia, CastleVisualStyle.RoofEdge);
                AddGeneratedMesh(root, "Plaster gables", gables, CastleVisualStyle.PlasterFor(colorIndex));
                if (cell.QuadIndex == roofPlan.FirstQuad)
                    AddJoinedRoofTrim(root, roofPlan, centre, levelHeight);
                // Story 022: chimneys stand on the ridge, one per ChimneyCells roof cells.
                if (roofPlan.Chimneys.TryGetValue(cell.QuadIndex, out Vector3 chimney))
                {
                    var chimneyBase = new Vector3(chimney.x - centre.x, chimney.y, chimney.z - centre.y);
                    Quaternion alongRidge = Quaternion.LookRotation(
                        new Vector3(roofPlan.RidgeAxis.x, 0f, roofPlan.RidgeAxis.y));
                    int chimneyVariant = CastleVisualStyle.EdgeVariant(quad[0], quad[2],
                        cell.HeightStep, 3);
                    var shaft = AddCube(root, "Small chimney", chimneyBase + Vector3.up * (levelHeight * 0.12f),
                        new Vector3(shortest * (chimneyVariant == 1 ? 0.13f : 0.09f),
                            levelHeight * (chimneyVariant == 2 ? 0.53f : 0.38f),
                            shortest * 0.09f),
                        CastleVisualStyle.LightStone, true);
                    shaft.transform.localRotation = alongRidge;
                    if (chimneyVariant == 2)
                    {
                        var crown = AddCube(root, "Chimney crown",
                            chimneyBase + Vector3.up * (levelHeight * 0.40f),
                            new Vector3(shortest * 0.14f, levelHeight * 0.07f,
                                shortest * 0.14f), CastleVisualStyle.Stone, true);
                        crown.transform.localRotation = alongRidge;
                    }
                }
            }
            AddGeneratedMesh(root, "Warm plaster house", mesh, CastleVisualStyle.PlasterFor(colorIndex));
            for (int side = 0; side < 4; side++)
            {
                BuildingEdgeContext edgeContext = context.Edge(side);
                if (edgeContext.JoinsHouse) continue;
                Vector2 mid = (corners[side] + corners[(side + 1) % 4]) * 0.5f;
                Vector3 outward = new Vector3(-normals[side].x, 0f, -normals[side].y);
                float length = Vector2.Distance(corners[side], corners[(side + 1) % 4]);
                Vector2 edge = (corners[(side + 1) % 4] - corners[side]).normalized;
                Vector3 tangent = new Vector3(edge.x, 0f, edge.y);
                if (edgeContext.TouchesFortification)
                {
                    AddHouseFortificationJoin(root, mid, tangent, outward, length, shortest,
                        levelHeight, _catalog.Proportions.ArmThickness * _catalog.Proportions.FootprintFraction);
                    continue;
                }
                KeyValuePair<int, int> entrance = state.IsGroundLevel(cell) ?
                    FindEntrance(grid, state, cell) : new KeyValuePair<int, int>(-1, -1);
                bool door = state.IsGroundLevel(cell) && entrance.Key == cell.QuadIndex &&
                    entrance.Value == side;
                int variant = CastleVisualStyle.EdgeVariant(quad[side],
                    quad[(side + 1) % 4], cell.HeightStep, 3);
                float featureHeight = door ? levelHeight * 0.58f :
                    levelHeight * (variant == 2 ? 0.43f : 0.32f);
                float featureWidth = length * (door ? 0.21f : variant == 1 ? 0.16f : 0.19f);
                Vector3 centre3 = new Vector3(mid.x, door ? featureHeight * 0.5f : levelHeight * 0.56f, mid.y);
                Quaternion facing = Quaternion.LookRotation(outward);
                if (!exposedTop || terrace)
                {
                    var beam = AddCube(root, "Timber floor band", new Vector3(mid.x,
                        levelHeight * 0.96f, mid.y) + outward * shortest * 0.03f,
                        new Vector3(length, levelHeight * 0.055f, shortest * 0.043f),
                        CastleVisualStyle.Wood, true);
                    beam.transform.localRotation = facing;
                }
                if (state.IsGroundLevel(cell))
                {
                    var footing = AddCube(root, "Stone house foundation", new Vector3(mid.x,
                        levelHeight * 0.085f, mid.y) + outward * shortest * 0.018f,
                        new Vector3(length, levelHeight * 0.17f, shortest * 0.055f),
                        CastleVisualStyle.LightStone, true);
                    footing.transform.localRotation = facing;
                }
                // Story 022: a stone base that stops below the eaves is capped by a lit stone course.
                // A doorway breaks it, so the doorway side has none.
                if (stoneTop > 0f && stoneTop < levelHeight && !door)
                {
                    var course = AddCube(root, "Stone course cap", new Vector3(mid.x,
                        stoneTop, mid.y) + outward * shortest * 0.02f,
                        new Vector3(length, levelHeight * 0.05f, shortest * 0.04f),
                        CastleVisualStyle.LightStone, true);
                    course.transform.localRotation = facing;
                }
                // The shorter neighbour's roof meets this facade; an opening here would be buried.
                if (edgeContext.TouchesLowerRoof) continue;
                if (timberFramed)
                    AddTimberFraming(root, mid, outward, facing, length, shortest, levelHeight,
                        proportions);
                var recess = AddCube(root, door ? "Recessed doorway" : "Recessed window", centre3 +
                    outward * shortest * 0.004f,
                    new Vector3(featureWidth * 1.17f, featureHeight * 1.13f, shortest * 0.025f),
                    CastleVisualStyle.Recess);
                recess.transform.localRotation = facing;
                var insert = AddCube(root, door ? "Wooden entrance" : "Window inset", centre3 +
                    outward * shortest * 0.014f,
                    new Vector3(featureWidth, featureHeight, shortest * 0.026f),
                    CastleVisualStyle.Wood, true);
                insert.transform.localRotation = facing;
                if (!door)
                {
                    var mullion = AddCube(root, "Window mullion", centre3 +
                        outward * shortest * 0.044f,
                        new Vector3(featureWidth * 0.085f, featureHeight * 0.96f,
                            shortest * 0.018f), CastleVisualStyle.Wood, true);
                    mullion.transform.localRotation = facing;
                    var sill = AddCube(root, "Stone window sill", centre3 +
                        Vector3.down * featureHeight * 0.57f + outward * shortest * 0.035f,
                        new Vector3(featureWidth * 1.32f, levelHeight * 0.045f, shortest * 0.07f),
                        CastleVisualStyle.LightStone, true);
                    sill.transform.localRotation = facing;
                    if (variant == 1)
                        for (int shutter = -1; shutter <= 1; shutter += 2)
                        {
                            var panel = AddCube(root, "Window shutter", centre3 +
                                tangent * (shutter * featureWidth * 0.64f) +
                                outward * shortest * 0.036f,
                                new Vector3(featureWidth * 0.21f, featureHeight * 1.06f,
                                    shortest * 0.035f), CastleVisualStyle.Wood, true);
                            panel.transform.localRotation = facing;
                        }
                    else if (variant == 2)
                    {
                        var lintel = AddCube(root, "Tall window lintel", centre3 +
                            Vector3.up * featureHeight * 0.58f + outward * shortest * 0.028f,
                            new Vector3(featureWidth * 1.29f, levelHeight * 0.045f,
                                shortest * 0.06f), CastleVisualStyle.LightStone, true);
                        lintel.transform.localRotation = facing;
                    }
                }
                else
                {
                    var step = AddCube(root, "Stone doorstep",
                        new Vector3(mid.x, levelHeight * 0.04f, mid.y) +
                        outward * shortest * 0.13f,
                        new Vector3(featureWidth * 1.48f, levelHeight * 0.08f,
                            shortest * 0.28f), CastleVisualStyle.LightStone, true);
                    step.transform.localRotation = facing;
                    var handle = AddCube(root, "Iron door handle", centre3 +
                        tangent * featureWidth * 0.25f + outward * shortest * 0.054f,
                        new Vector3(featureWidth * 0.055f, featureHeight * 0.045f,
                            shortest * 0.025f), CastleVisualStyle.Recess, true);
                    handle.transform.localRotation = facing;
                    if (variant == 1)
                    {
                        var canopy = AddCube(root, "Door canopy", centre3 +
                            Vector3.up * featureHeight * 0.61f + outward * shortest * 0.10f,
                            new Vector3(featureWidth * 1.4f, levelHeight * 0.07f,
                                shortest * 0.24f), CastleVisualStyle.Wood, true);
                        canopy.transform.localRotation = facing;
                    }
                }
            }

            // The same vertex often belongs to two or three house cells. Its post is emitted
            // once, at the exact shared grid vertex, so corners do not separate at odd angles.
            for (int corner = 0; corner < 4; corner++)
            {
                if (!context.OwnsExteriorCorner(corner)) continue;
                Vector2 outward = Vector2.zero;
                int nextSide = corner, previousSide = (corner + 3) % 4;
                if (!context.Edge(nextSide).JoinsHouse && !context.Edge(nextSide).TouchesFortification)
                    outward -= normals[nextSide];
                if (!context.Edge(previousSide).JoinsHouse &&
                    !context.Edge(previousSide).TouchesFortification)
                    outward -= normals[previousSide];
                bool steppedRoofCorner = TryGetCornerRoofLevels(state, quad[corner],
                    out int lowerRoof, out int upperRoof);
                if (steppedRoofCorner && cell.HeightStep > lowerRoof)
                {
                    if (cell.HeightStep == upperRoof && IsRoofedHouse(state, cell) &&
                        !state.IsTerrace(cell))
                    {
                        bool supportedColumn = true;
                        for (int height = lowerRoof + 1; height <= upperRoof; height++)
                            supportedColumn &= state.Classify(new CellAddress(
                                cell.QuadIndex, height)) == CellShape.House;
                        if (supportedColumn)
                        {
                            Vector2 join = corners[corner] +
                                outward.normalized * (shortest * 0.002f);
                            float bottom = (lowerRoof + 1 - cell.HeightStep) *
                                levelHeight - levelHeight * 0.01f;
                            float top = levelHeight * 1.01f;
                            AddTaperedCornerTimber(root, join, join,
                                Mathf.Max(shortest * 0.04f, CastleVisualStyle.MinFeature), shortest * 0.018f,
                                bottom, top, levelHeight, true, true,
                                "Stepped roof timber join", CastleVisualStyle.RoofEdge);
                        }
                    }
                    continue;
                }
                if (!state.IsGroundLevel(cell) &&
                    state.Classify(new CellAddress(cell.QuadIndex,
                        cell.HeightStep - 1)) == CellShape.House &&
                    SameCornerOutline(context, BuildingCellContext.Build(state,
                        new CellAddress(cell.QuadIndex, cell.HeightStep - 1)), corner))
                    continue;
                Vector2 point = corners[corner] + outward.normalized * (shortest * 0.003f);
                int topStep = cell.HeightStep;
                while ((!steppedRoofCorner || topStep < lowerRoof) &&
                    state.Classify(new CellAddress(cell.QuadIndex,
                    topStep + 1)) == CellShape.House)
                {
                    BuildingCellContext next = BuildingCellContext.Build(state,
                        new CellAddress(cell.QuadIndex, topStep + 1));
                    if (!SameCornerOutline(context, next, corner)) break;
                    topStep++;
                }
                var topCell = new CellAddress(cell.QuadIndex, topStep);
                bool endsAtRoof = IsRoofedHouse(state, topCell) &&
                    !state.IsTerrace(topCell);
                bool entersFromRoof = !state.IsGroundLevel(cell) &&
                    (context.Edge(nextSide).TouchesLowerRoof ||
                     context.Edge(previousSide).TouchesLowerRoof);
                // The lower roof already has a wall flashing here. An exposed
                // corner post would emerge from that roof as an isolated stub.
                if (entersFromRoof) continue;
                float postTop = (topStep - cell.HeightStep + 1) * levelHeight -
                    (endsAtRoof ? levelHeight * 0.035f : 0f);
                float postBottom = entersFromRoof ? -levelHeight * 0.07f : 0f;
                if (endsAtRoof || entersFromRoof)
                    AddTaperedCornerTimber(root, point,
                        corners[corner] - outward.normalized * (shortest * 0.018f),
                        Mathf.Max(shortest * 0.046f, CastleVisualStyle.MinFeature), shortest * 0.026f,
                        postBottom, postTop, levelHeight, entersFromRoof, endsAtRoof);
                else
                    AddCube(root, "Shared corner timber",
                        new Vector3(point.x, postTop * 0.5f, point.y),
                        new Vector3(shortest * 0.046f, postTop,
                            shortest * 0.046f), CastleVisualStyle.Wood, true);
            }
        }

        /// <summary>
        /// Story 022: how a house is built (art bible 6). Chosen by rule from context, never by the player; a style
        /// changes construction only, and the player's four façade colours apply to every style.
        /// </summary>
        private enum HouseStyle
        {
            /// <summary>Plain lime plaster: the default.</summary>
            Plaster,
            /// <summary>Kiln Stone ground floor, for a house against a wall or tower.</summary>
            StoneGround,
            /// <summary>Timber framing on plaster, for a house standing on a courtyard terrace.</summary>
            TimberFramed
        }

        /// <summary>
        /// Story 022: the style of the connected house footprint at <paramref name="start"/>'s level. A footprint that
        /// touches a wall or tower is stone-based; otherwise one that stands on a courtyard terrace is timber-framed;
        /// otherwise it is plain plaster. Cached per footprint until the next change.
        /// </summary>
        private HouseStyle ResolveHouseStyle(CastleState state, CellAddress start)
        {
            if (_houseStyles.TryGetValue(start, out HouseStyle cached)) return cached;
            var footprint = new List<CellAddress> { start };
            var seen = new HashSet<int> { start.QuadIndex };
            bool againstWall = false, onTerrace = false;
            for (int i = 0; i < footprint.Count; i++)
            {
                CellAddress cell = footprint[i];
                BuildingCellContext context = BuildingCellContext.Build(state, cell);
                for (int side = 0; side < 4; side++)
                {
                    BuildingEdgeContext edge = context.Edge(side);
                    againstWall |= edge.TouchesFortification;
                    if (edge.JoinsHouse && seen.Add(edge.NeighborQuad))
                        footprint.Add(new CellAddress(edge.NeighborQuad, cell.HeightStep));
                }
                if (!againstWall && !onTerrace) onTerrace = StandsOnTerrace(state, cell);
            }
            HouseStyle style = againstWall ? HouseStyle.StoneGround :
                onTerrace ? HouseStyle.TimberFramed : HouseStyle.Plaster;
            foreach (CellAddress cell in footprint) _houseStyles[cell] = style;
            return style;
        }

        /// <summary>
        /// Whether a house cell stands on a courtyard ring: it is not part of the ring at its own level, but a house
        /// cell somewhere beneath it, through an unbroken column of houses, belongs to a ring around a courtyard.
        /// </summary>
        private static bool StandsOnTerrace(CastleState state, CellAddress cell)
        {
            if (state.IsGroundLevel(cell)) return false;
            System.Func<CellAddress, CellOccupant> occupant = address =>
                !state.TryGetBlock(address, out _) ? CellOccupant.Empty :
                state.Classify(address) == CellShape.Keep ? CellOccupant.Keep : CellOccupant.Block;
            if (CellClassifier.TouchesCourtyard(state.Topology, occupant, cell)) return false;
            for (int step = cell.HeightStep - 1; step >= state.GroundLevel(cell.QuadIndex); step--)
            {
                var below = new CellAddress(cell.QuadIndex, step);
                if (state.Classify(below) != CellShape.House) return false;
                if (CellClassifier.TouchesCourtyard(state.Topology, occupant, below)) return true;
            }
            return false;
        }

        /// <summary>
        /// Story 022: timber framing on one plaster façade: a sill and a head beam, two upright studs clear of the
        /// window, and a diagonal brace in each outer bay. All Timber, standing just proud of the plaster.
        /// </summary>
        private static void AddTimberFraming(Transform root, Vector2 mid, Vector3 outward,
            Quaternion facing, float length, float shortest, float levelHeight, PieceProportions proportions)
        {
            float beam = levelHeight * proportions.TimberBeam;
            float depth = shortest * 0.03f;
            Vector3 face = new Vector3(mid.x, 0f, mid.y) + outward * (shortest * 0.02f);
            Vector3 along = facing * Vector3.right;
            float sill = beam * 0.5f + levelHeight * 0.02f;
            float head = levelHeight * 0.86f;
            foreach (float y in new[] { sill, head })
            {
                var plate = AddCube(root, "Timber frame beam", face + Vector3.up * y,
                    new Vector3(length, beam, depth), CastleVisualStyle.Wood, true);
                plate.transform.localRotation = facing;
            }
            float studX = length * proportions.TimberStudOffset;
            float edgeX = length * 0.5f - beam;
            float studHeight = head - sill;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var stud = AddCube(root, "Timber frame stud",
                    face + along * (sign * studX) + Vector3.up * ((sill + head) * 0.5f),
                    new Vector3(beam, studHeight, depth), CastleVisualStyle.Wood, true);
                stud.transform.localRotation = facing;
                // Brace from the low outer corner up to the stud head, in the façade plane.
                Vector3 low = along * (sign * edgeX) + Vector3.up * sill;
                Vector3 high = along * (sign * studX) + Vector3.up * head;
                Vector3 span = high - low;
                Vector3 localSpan = Quaternion.Inverse(facing) * span;
                float angle = Mathf.Atan2(localSpan.y, localSpan.x) * Mathf.Rad2Deg;
                var brace = AddCube(root, "Timber frame brace", face + (low + high) * 0.5f,
                    new Vector3(span.magnitude, beam, depth * 0.9f), CastleVisualStyle.Wood, true);
                brace.transform.localRotation = facing * Quaternion.Euler(0f, 0f, angle);
            }
        }

        private static void AddTaperedCornerTimber(Transform root, Vector2 body,
            Vector2 inset, float width, float tipWidth, float bottom, float top,
            float levelHeight, bool taperBottom, bool taperTop,
            string name = "Shared corner timber", Material material = null)
        {
            // The exposed beam stays straight. At a roof junction its end narrows
            // into the plaster/roof, so no square cap appears on the roof slope.
            var mesh = new HouseMeshBuilder();
            Vector3[] lower = PostRing(taperBottom ? inset : body, bottom,
                taperBottom ? tipWidth : width);
            Vector3[] upper = PostRing(taperTop ? inset : body, top,
                taperTop ? tipWidth : width);
            Vector3[] lowerShoulder = PostRing(body,
                bottom + (taperBottom ? levelHeight * 0.18f : 0f), width);
            Vector3[] upperShoulder = PostRing(body,
                top - (taperTop ? levelHeight * 0.18f : 0f), width);
            if (taperBottom) AddPostSection(mesh, lower, lowerShoulder);
            AddPostSection(mesh, lowerShoulder, upperShoulder);
            if (taperTop) AddPostSection(mesh, upperShoulder, upper);
            mesh.AddQuad(lower[3], lower[2], lower[1], lower[0], Vector3.down);
            mesh.AddQuad(upper[0], upper[1], upper[2], upper[3], Vector3.up);
            AddGeneratedMesh(root, name, mesh, material ?? CastleVisualStyle.Wood);
        }

        private static Vector3[] PostRing(Vector2 centre, float height, float width)
        {
            float half = width * 0.5f;
            return new[]
            {
                V(centre + new Vector2(-half, -half), height),
                V(centre + new Vector2(half, -half), height),
                V(centre + new Vector2(half, half), height),
                V(centre + new Vector2(-half, half), height)
            };
        }

        private static void AddPostSection(HouseMeshBuilder mesh,
            Vector3[] lower, Vector3[] upper)
        {
            Vector3 centre = (lower[0] + lower[2]) * 0.5f;
            for (int side = 0; side < 4; side++)
            {
                int next = (side + 1) % 4;
                Vector3 outward = (lower[side] + lower[next]) * 0.5f - centre;
                outward.y = 0f;
                mesh.AddQuad(lower[side], lower[next], upper[next], upper[side], outward);
            }
        }

        private static bool SameCornerOutline(BuildingCellContext a,
            BuildingCellContext b, int corner)
        {
            if (!b.OwnsExteriorCorner(corner)) return false;
            int previous = (corner + 3) % 4;
            if (a.Edge(corner).TouchesLowerRoof ||
                a.Edge(previous).TouchesLowerRoof ||
                b.Edge(corner).TouchesLowerRoof ||
                b.Edge(previous).TouchesLowerRoof) return false;
            return a.Edge(corner).JoinsHouse == b.Edge(corner).JoinsHouse &&
                a.Edge(previous).JoinsHouse == b.Edge(previous).JoinsHouse &&
                a.Edge(corner).TouchesFortification == b.Edge(corner).TouchesFortification &&
                a.Edge(previous).TouchesFortification == b.Edge(previous).TouchesFortification;
        }

        private static bool TryGetCornerRoofLevels(CastleState state, int vertex,
            out int lower, out int upper)
        {
            lower = int.MaxValue;
            upper = -1;
            foreach (int quad in state.Topology.GetVertexQuads(vertex))
                for (int height = 0; height < state.MaximumHeightSteps; height++)
                {
                    var cell = new CellAddress(quad, height);
                    if (!IsRoofedHouse(state, cell) || state.IsTerrace(cell)) continue;
                    lower = Mathf.Min(lower, height);
                    upper = Mathf.Max(upper, height);
                }
            return upper > lower;
        }

        private static void AddTerraceStairs(Transform root, Vector2 edgeMid, Vector3 outward,
            float shortest, float height)
        {
            Vector3 edge = new Vector3(edgeMid.x, 0f, edgeMid.y);
            for (int step = 0; step < 5; step++)
            {
                float progress = (step + 0.5f) / 5f;
                float rise = height * (1.07f + progress * 0.47f);
                var tread = AddCube(root, "Terrace stair tread",
                    edge - outward * shortest * (0.48f - progress * 0.44f) +
                    Vector3.up * rise,
                    new Vector3(shortest * 0.43f, height * 0.11f, shortest * 0.14f),
                    CastleVisualStyle.LightStone, true);
                tread.transform.localRotation = Quaternion.LookRotation(outward);
            }
        }

        /// <summary>Flare a narrow defensive arm into the broad house facade across their shared edge.</summary>
        private static void AddHouseFortificationJoin(Transform root, Vector2 edgeMid, Vector3 tangent,
            Vector3 outward, float edgeLength, float shortest, float height, float armFraction)
        {
            Vector3 middle = new Vector3(edgeMid.x, 0f, edgeMid.y);
            Vector3 near = middle - outward * (shortest * 0.035f);
            Vector3 far = middle + outward * (shortest * 0.18f);
            float nearHalf = Mathf.Min(edgeLength * 0.34f, shortest * 0.39f);
            float farHalf = Mathf.Min(nearHalf * 0.7f, shortest * armFraction * 0.72f);

            var body = new HouseMeshBuilder();
            AddTaperedPrism(body, near, far, tangent, outward, nearHalf, farHalf, 0f, height);
            AddGeneratedMesh(root, "House to fortification join", body, CastleVisualStyle.Stone);

            var cap = new HouseMeshBuilder();
            AddTaperedPrism(cap, near, far, tangent, outward, nearHalf * 1.07f,
                farHalf * 1.12f, height * 0.94f, height * 1.04f);
            AddGeneratedMesh(root, "Join coping", cap, CastleVisualStyle.LightStone);
        }

        private static void AddTaperedPrism(HouseMeshBuilder mesh, Vector3 near, Vector3 far,
            Vector3 tangent, Vector3 outward, float nearHalf, float farHalf, float bottom, float top)
        {
            Vector3 nl = near - tangent * nearHalf, nr = near + tangent * nearHalf;
            Vector3 fl = far - tangent * farHalf, fr = far + tangent * farHalf;
            Vector3 upBottom = Vector3.up * bottom, upTop = Vector3.up * top;
            mesh.AddQuad(nl + upBottom, fl + upBottom, fl + upTop, nl + upTop, -tangent);
            mesh.AddQuad(fr + upBottom, nr + upBottom, nr + upTop, fr + upTop, tangent);
            mesh.AddQuad(fl + upBottom, fr + upBottom, fr + upTop, fl + upTop, outward);
            mesh.AddQuad(nr + upBottom, nl + upBottom, nl + upTop, nr + upTop, -outward);
            mesh.AddQuad(nl + upTop, fl + upTop, fr + upTop, nr + upTop, Vector3.up);
        }

        private static void AddGeneratedMesh(Transform root, string name, HouseMeshBuilder builder,
            Material material)
        {
            if (!builder.HasGeometry) return;
            var obj = new GameObject(name);
            obj.transform.SetParent(root, false);
            obj.AddComponent<MeshFilter>().sharedMesh = builder.Build(GeneratedMeshName);
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void AddGeneratedRoof(Transform root, string name, HouseMeshBuilder builder,
            Material material, Vector2 ridgeAxis, Vector2 centre, float tileWidth, float levelHeight)
        {
            if (!builder.HasGeometry) return;
            var obj = new GameObject(name);
            obj.transform.SetParent(root, false);
            obj.AddComponent<MeshFilter>().sharedMesh = builder.Build(GeneratedMeshName,
                ridgeAxis, centre, 1f / Mathf.Max(0.01f, tileWidth),
                2.2f / Mathf.Max(0.01f, levelHeight), levelHeight);
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private readonly struct RoofBoundaryEdge
        {
            public readonly int StartVertex;
            public readonly int EndVertex;
            public readonly Vector2 A;
            public readonly Vector2 B;
            public readonly bool MeetsHigherWall;

            public RoofBoundaryEdge(int startVertex, int endVertex, Vector2 a, Vector2 b,
                bool meetsHigherWall)
            {
                StartVertex = startVertex;
                EndVertex = endVertex;
                A = a;
                B = b;
                MeetsHigherWall = meetsHigherWall;
            }
        }

        private sealed class RoofRun
        {
            public readonly Vector2 A;
            public readonly Vector2 B;
            public readonly List<RoofBoundaryEdge> Edges;
            public readonly bool MeetsHigherWall;
            public bool IsGable;

            public RoofRun(List<RoofBoundaryEdge> edges)
            {
                Edges = edges;
                A = edges[0].A;
                B = edges[edges.Count - 1].B;
                foreach (RoofBoundaryEdge edge in edges) MeetsHigherWall |= edge.MeetsHigherWall;
            }
        }

        /// <summary>
        /// Story 022: the roof form chosen from a house footprint (art bible 6). A one-cell-wide chain is gabled, a compact
        /// block is hipped, and an L or T footprint gets valleys where its ridges meet.
        /// </summary>
        private enum HouseRoofForm { Gabled, Hipped, Valleyed }

        /// <summary>Corner angle sum (degrees) above which a footprint boundary vertex is an inside corner with a valley.</summary>
        private const float ValleyCornerAngle = 225f;

        /// <summary>Shared roof outline and gable ends over one connected house footprint.</summary>
        private sealed class HouseRoofPlan
        {
            private readonly RoofRun[] _runs;
            private readonly HashSet<int> _valleyVertices;
            private readonly Dictionary<int, float> _spineRises;
            private readonly Dictionary<ulong, float> _spineEdgeRises;
            private readonly HashSet<int> _boundaryVertices;
            private readonly HashSet<int> _gableVertices;
            private readonly HashSet<ulong> _gableEdges;
            private readonly Dictionary<ulong, Vector2> _gableWindows;
            private readonly float _pitch;
            private readonly float _maximumRise;
            private readonly float _eave;
            private readonly float _runExtension;
            private readonly bool _fourFace;
            private readonly Vector2 _acrossAxis;
            private readonly float _minAlong, _maxAlong, _minAcross, _maxAcross;
            public readonly int FirstQuad;
            public readonly int CellCount;
            public readonly Vector2 RidgeAxis;
            public readonly RoofBoundaryEdge[] TrimEdges;
            public readonly float TrimScale;
            /// <summary>The roof form chosen for this footprint (story 022).</summary>
            public readonly HouseRoofForm Form;
            /// <summary>Chimneys by the quad that draws them: x and z on the board plane, y the roof height there (story 022).</summary>
            public readonly Dictionary<int, Vector3> Chimneys = new Dictionary<int, Vector3>();
            public float EaveHeight => _eave;

            public HouseRoofPlan(RoofRun[] runs, float pitch, float maximumRise,
                float eave, int firstQuad, int cellCount, Vector2 ridgeAxis,
                float runExtension, Dictionary<int, float> spineRises,
                Dictionary<ulong, float> spineEdgeRises, bool fourFace,
                float minAlong, float maxAlong, float minAcross, float maxAcross,
                RoofBoundaryEdge[] trimEdges, float trimScale,
                HashSet<int> valleyVertices, HouseRoofForm form)
            {
                _runs = runs;
                _valleyVertices = valleyVertices;
                Form = form;
                _spineRises = spineRises;
                _spineEdgeRises = spineEdgeRises;
                _boundaryVertices = new HashSet<int>();
                _gableVertices = new HashSet<int>();
                _gableEdges = new HashSet<ulong>();
                _gableWindows = new Dictionary<ulong, Vector2>();
                foreach (RoofRun run in runs)
                {
                    foreach (RoofBoundaryEdge edge in run.Edges)
                    {
                        _boundaryVertices.Add(edge.StartVertex);
                        _boundaryVertices.Add(edge.EndVertex);
                    }
                    if (run.IsGable)
                    {
                        foreach (RoofBoundaryEdge edge in run.Edges)
                        {
                            _gableEdges.Add(EdgeKey(edge.StartVertex, edge.EndVertex));
                            _gableVertices.Add(edge.StartVertex);
                            _gableVertices.Add(edge.EndVertex);
                        }
                        RoofBoundaryEdge owner = run.Edges[run.Edges.Count / 2];
                        _gableWindows[EdgeKey(owner.StartVertex, owner.EndVertex)] =
                            (run.A + run.B) * 0.5f;
                    }
                }
                _pitch = pitch;
                _maximumRise = maximumRise;
                _eave = eave;
                _runExtension = runExtension;
                _fourFace = fourFace;
                _acrossAxis = new Vector2(-ridgeAxis.y, ridgeAxis.x);
                _minAlong = minAlong;
                _maxAlong = maxAlong;
                _minAcross = minAcross;
                _maxAcross = maxAcross;
                FirstQuad = firstQuad;
                CellCount = cellCount;
                RidgeAxis = ridgeAxis;
                TrimEdges = trimEdges;
                TrimScale = trimScale;
            }

            public bool IsGableEdge(int a, int b) => _gableEdges.Contains(EdgeKey(a, b));
            /// <summary>Whether this grid vertex is an inside corner of the footprint, where two roof planes meet in a valley.</summary>
            public bool IsValleyVertex(int vertex) => _valleyVertices.Contains(vertex);
            public bool TryGableWindow(int a, int b, out Vector2 position) =>
                _gableWindows.TryGetValue(EdgeKey(a, b), out position);
            public float HeightAtVertex(int vertex, Vector2 point) =>
                _boundaryVertices.Contains(vertex) && !_gableVertices.Contains(vertex) ?
                    _eave : HeightAt(point);

            public float HeightAtCentre(int quad, Vector2 point) =>
                _spineRises.TryGetValue(quad, out float rise) ? _eave + rise : HeightAt(point);

            public float HeightAtEdge(int a, int b, Vector2 point) =>
                _spineEdgeRises.TryGetValue(EdgeKey(a, b), out float rise) ?
                    _eave + rise : HeightAt(point);

            public bool HasSpine(int quad) => _spineRises.ContainsKey(quad);

            public bool HasSpineEdge(int a, int b) =>
                _spineEdgeRises.ContainsKey(EdgeKey(a, b));

            public bool IsFourFace => _fourFace;

            public float HeightAt(Vector2 point)
            {
                if (_fourFace)
                {
                    float along = Vector2.Dot(point, RidgeAxis);
                    float across = Vector2.Dot(point, _acrossAxis);
                    float inset = Mathf.Min(along - _minAlong, _maxAlong - along,
                        across - _minAcross, _maxAcross - across);
                    return _eave + Mathf.Min(_maximumRise, Mathf.Max(0f, inset) * _pitch);
                }
                float nearestSquared = float.PositiveInfinity;
                foreach (RoofRun run in _runs)
                {
                    if (run.IsGable) continue;
                    Vector2 span = run.B - run.A;
                    float length = Mathf.Max(0.0001f, span.magnitude);
                    float t = Mathf.Clamp(Vector2.Dot(point - run.A, span) /
                        (length * length), -_runExtension / length,
                        1f + _runExtension / length);
                    nearestSquared = Mathf.Min(nearestSquared,
                        (point - (run.A + span * t)).sqrMagnitude);
                }
                if (float.IsPositiveInfinity(nearestSquared)) return _eave;
                return _eave + Mathf.Min(_maximumRise, Mathf.Sqrt(nearestSquared) * _pitch);
            }
        }

        private static ulong EdgeKey(int a, int b) =>
            ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);

        /// <summary>One door per connected ground house; edge IDs make the choice redraw-stable.</summary>
        private KeyValuePair<int, int> FindEntrance(GridData grid, CastleState state,
            CellAddress start)
        {
            if (_entrances.TryGetValue(start, out KeyValuePair<int, int> cached)) return cached;
            var visited = new HashSet<int> { start.QuadIndex };
            var queue = new Queue<int>();
            queue.Enqueue(start.QuadIndex);
            int bestScore = int.MaxValue;
            var chosen = new KeyValuePair<int, int>(-1, -1);
            while (queue.Count > 0)
            {
                int quad = queue.Dequeue();
                int[] corners = grid.Quads[quad];
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = state.Topology.GetNeighbor(quad, side);
                    CellShape next = neighbor < 0 ? CellShape.Empty :
                        state.Classify(new CellAddress(neighbor, start.HeightStep));
                    if (next == CellShape.House)
                    {
                        if (visited.Add(neighbor)) queue.Enqueue(neighbor);
                        continue;
                    }
                    if (next == CellShape.Wall || next == CellShape.Tower ||
                        (neighbor >= 0 && state.IsCourtyardHole(
                            new CellAddress(neighbor, start.HeightStep)))) continue;
                    int score = CastleVisualStyle.EdgeVariant(corners[side],
                        corners[(side + 1) % 4], start.HeightStep, int.MaxValue);
                    if (score >= bestScore) continue;
                    bestScore = score;
                    chosen = new KeyValuePair<int, int>(quad, side);
                }
            }
            foreach (int quad in visited)
                _entrances[new CellAddress(quad, start.HeightStep)] = chosen;
            return chosen;
        }

        private HouseRoofPlan BuildRoofPlan(GridData grid, CastleState state,
            CellAddress start, float levelHeight)
        {
            if (_roofPlans.TryGetValue(start, out HouseRoofPlan cached)) return cached;
            var visited = new HashSet<int> { start.QuadIndex };
            var queue = new Queue<int>();
            var boundary = new List<RoofBoundaryEdge>();
            queue.Enqueue(start.QuadIndex);
            float edgeLengthSum = 0f;
            int edgeCount = 0, first = start.QuadIndex;
            bool meetsHigherNeighbor = false;
            while (queue.Count > 0)
            {
                int quad = queue.Dequeue();
                first = Mathf.Min(first, quad);
                BuildingCellContext context = BuildingCellContext.Build(state,
                    new CellAddress(quad, start.HeightStep));
                int[] corners = grid.Quads[quad];
                for (int side = 0; side < 4; side++)
                {
                    Vector2 a = grid.Vertices[corners[side]];
                    Vector2 b = grid.Vertices[corners[(side + 1) % 4]];
                    edgeLengthSum += Vector2.Distance(a, b);
                    edgeCount++;
                    int neighbor = state.Topology.GetNeighbor(quad, side);
                    if (context.Edge(side).SharesRoof)
                    {
                        if (visited.Add(neighbor)) queue.Enqueue(neighbor);
                        continue;
                    }
                    bool higher = context.Edge(side).NeighborAboveShape != CellShape.Empty;
                    boundary.Add(new RoofBoundaryEdge(corners[side], corners[(side + 1) % 4],
                        a, b, higher));
                    meetsHigherNeighbor |= higher;
                }
            }
            float averageEdge = edgeLengthSum / Mathf.Max(1, edgeCount);
            PieceProportions proportions = _catalog.Proportions;
            // Story 022: a footprint with no interior grid vertex is one cell wide. Boundary vertices
            // whose footprint corners add up past a straight angle are inside corners: valleys.
            var boundaryVertices = new HashSet<int>();
            foreach (RoofBoundaryEdge edge in boundary)
            {
                boundaryVertices.Add(edge.StartVertex);
                boundaryVertices.Add(edge.EndVertex);
            }
            var cornerAngles = new Dictionary<int, float>();
            foreach (int quad in visited)
            {
                int[] corners = grid.Quads[quad];
                for (int i = 0; i < 4; i++)
                {
                    Vector2 at = grid.Vertices[corners[i]];
                    float angle = Vector2.Angle(grid.Vertices[corners[(i + 3) % 4]] - at,
                        grid.Vertices[corners[(i + 1) % 4]] - at);
                    cornerAngles[corners[i]] = (cornerAngles.TryGetValue(corners[i], out float sum) ?
                        sum : 0f) + angle;
                }
            }
            bool hasInterior = false;
            var valleyVertices = new HashSet<int>();
            foreach (KeyValuePair<int, float> entry in cornerAngles)
            {
                if (!boundaryVertices.Contains(entry.Key)) hasInterior = true;
                else if (entry.Value > ValleyCornerAngle) valleyVertices.Add(entry.Key);
            }
            float pitch = levelHeight * proportions.RoofRise * 2f /
                Mathf.Max(0.01f, averageEdge);
            pitch *= 0.70f * (0.91f + CastleVisualStyle.EdgeVariant(first, first + 1,
                start.HeightStep, 4) * 0.06f);
            float maximumRise = levelHeight * (meetsHigherNeighbor ? 0.68f : 1.05f);
            RoofRun[] runs = BuildRoofRuns(boundary);
            BuildRoofSpines(grid, state, visited, pitch,
                maximumRise, !hasInterior, out Dictionary<int, float> spineRises,
                out Dictionary<ulong, float> spineEdgeRises,
                out HashSet<ulong> spineEnds, out HashSet<ulong> chainGables);
            Vector2 axis = ChooseRoofAxis(grid, visited, out float elongation,
                out Vector2 footprintCentre, out float minAlong, out float maxAlong);
            Vector2 acrossAxis = new Vector2(-axis.y, axis.x);
            float minAcross = float.PositiveInfinity, maxAcross = float.NegativeInfinity;
            float roofArea = 0f;
            foreach (int quad in visited)
            {
                int[] corners = grid.Quads[quad];
                float twiceArea = 0f;
                for (int side = 0; side < 4; side++)
                {
                    Vector2 a = grid.Vertices[corners[side]];
                    Vector2 b = grid.Vertices[corners[(side + 1) % 4]];
                    twiceArea += a.x * b.y - b.x * a.y;
                    float across = Vector2.Dot(a - footprintCentre, acrossAxis);
                    minAcross = Mathf.Min(minAcross, across);
                    maxAcross = Mathf.Max(maxAcross, across);
                }
                roofArea += Mathf.Abs(twiceArea) * 0.5f;
            }
            float boxArea = (maxAlong - minAlong) * (maxAcross - minAcross);
            // Story 022: only a footprint at least two cells wide can be a compact, hipped block.
            bool compact = hasInterior && visited.Count >= proportions.HipMinCells &&
                boxArea > 0.0001f && roofArea / boxArea >= proportions.HipCompactFill;
            HouseRoofForm form = !hasInterior ?
                (valleyVertices.Count > 0 ? HouseRoofForm.Valleyed : HouseRoofForm.Gabled) :
                (compact || valleyVertices.Count == 0 ? HouseRoofForm.Hipped : HouseRoofForm.Valleyed);
            bool fourFace = compact && elongation >= 1.25f && !meetsHigherNeighbor;
            if (fourFace)
            {
                spineRises.Clear();
                spineEdgeRises.Clear();
            }
            // A one-cell-wide chain ends in gables: its ridge runs out to the end edge.
            if (!hasInterior)
                foreach (RoofRun run in runs)
                    if (run.Edges.TrueForAll(edge => chainGables.Contains(
                        EdgeKey(edge.StartVertex, edge.EndVertex)))) run.IsGable = true;
            // A wide L or T keeps hipped arm ends; a compact block is hipped all round.
            if (hasInterior && !compact && visited.Count >= 4 && elongation >= 1.35f)
                foreach (RoofRun run in runs)
                {
                    if (run.MeetsHigherWall) continue;
                    // A narrow run ends in a hip, so its end does not become a gable.
                    if (run.Edges.Exists(edge => spineEnds.Contains(
                        EdgeKey(edge.StartVertex, edge.EndVertex)))) continue;
                    Vector2 span = run.B - run.A;
                    if (span.sqrMagnitude < 0.000001f) continue;
                    Vector2 outward = new Vector2(span.y, -span.x).normalized;
                    float direction = Vector2.Dot(outward, axis);
                    float along = Vector2.Dot((run.A + run.B) * 0.5f - footprintCentre, axis);
                    run.IsGable = (direction > 0.72f &&
                        along > maxAlong - averageEdge * 0.55f) ||
                        (direction < -0.72f && along < minAlong + averageEdge * 0.55f);
                }
            var plan = new HouseRoofPlan(runs, pitch, maximumRise, levelHeight,
                first, visited.Count, axis, averageEdge * 0.28f,
                spineRises, spineEdgeRises, fourFace,
                minAlong + Vector2.Dot(footprintCentre, axis),
                maxAlong + Vector2.Dot(footprintCentre, axis),
                minAcross + Vector2.Dot(footprintCentre, acrossAxis),
                maxAcross + Vector2.Dot(footprintCentre, acrossAxis),
                boundary.ToArray(), averageEdge, valleyVertices, form);
            AssignChimneys(grid, plan, visited, start.HeightStep, averageEdge);
            foreach (int quad in visited)
                _roofPlans[new CellAddress(quad, start.HeightStep)] = plan;
            return plan;
        }

        /// <summary>
        /// Story 022: one chimney per <see cref="PieceProportions.ChimneyCells"/> roof cells (at least one on a roof of two
        /// or more cells), each on the ridge. Cells are tried in an order hashed from their quad index, so the choice is
        /// stable across redraws, and chimneys keep at least one and a half cells apart.
        /// </summary>
        private void AssignChimneys(GridData grid, HouseRoofPlan plan, HashSet<int> footprint,
            int heightStep, float averageEdge)
        {
            PieceProportions proportions = _catalog.Proportions;
            int wanted = footprint.Count / Mathf.Max(1, proportions.ChimneyCells);
            if (footprint.Count >= 2) wanted = Mathf.Max(1, wanted);
            if (wanted == 0) return;
            var candidates = new List<KeyValuePair<int, Vector3>>();
            float highest = plan.EaveHeight;
            foreach (int quad in footprint)
            {
                int[] corners = grid.Quads[quad];
                Vector2 centre = Vector2.zero;
                for (int i = 0; i < 4; i++) centre += grid.Vertices[corners[i]] * 0.25f;
                // The highest point of the cell is where the ridge crosses it: its centre on a
                // one-cell-wide ridge, or a shared interior vertex under a wider roof.
                Vector2 best = centre;
                float bestHeight = plan.HeightAtCentre(quad, centre);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 point = grid.Vertices[corners[i]];
                    float height = plan.HeightAtVertex(corners[i], point);
                    if (height <= bestHeight + 0.0001f) continue;
                    best = point;
                    bestHeight = height;
                }
                candidates.Add(new KeyValuePair<int, Vector3>(quad, new Vector3(best.x, bestHeight, best.y)));
                highest = Mathf.Max(highest, bestHeight);
            }
            candidates.Sort((x, y) =>
            {
                int order = CastleVisualStyle.EdgeVariant(x.Key, x.Key, heightStep, int.MaxValue)
                    .CompareTo(CastleVisualStyle.EdgeVariant(y.Key, y.Key, heightStep, int.MaxValue));
                return order != 0 ? order : x.Key.CompareTo(y.Key);
            });
            float ridge = plan.EaveHeight + (highest - plan.EaveHeight) * proportions.ChimneyRidgeFraction;
            var chosen = new List<Vector2>();
            foreach (KeyValuePair<int, Vector3> candidate in candidates)
            {
                if (candidate.Value.y < ridge || candidate.Value.y <= plan.EaveHeight + 0.0001f) continue;
                var at = new Vector2(candidate.Value.x, candidate.Value.z);
                bool crowded = false;
                foreach (Vector2 other in chosen)
                    crowded |= Vector2.Distance(other, at) < averageEdge * 1.5f;
                if (crowded) continue;
                chosen.Add(at);
                plan.Chimneys[candidate.Key] = candidate.Value;
                if (chosen.Count >= wanted) break;
            }
        }

        /// <summary>
        /// A one-cell-wide chain has a single ridge through its cell centres.
        /// Use the side eaves to set its rise, then smooth that rise along the
        /// chain. Shared edge midpoints carry the same ridge into the next cell.
        /// Without <paramref name="gableEnds"/> the ends stay at eave height, making two slopes and
        /// two end hips. With it (story 022, a one-cell-wide chain) the ridge runs out to the end
        /// edge of each end cell, listed in <paramref name="gableEdges"/>, which becomes a gable.
        /// </summary>
        private static void BuildRoofSpines(GridData grid, CastleState state,
            HashSet<int> footprint, float pitch, float maximumRise, bool gableEnds,
            out Dictionary<int, float> rises,
            out Dictionary<ulong, float> edgeRises,
            out HashSet<ulong> boundaryEdges,
            out HashSet<ulong> gableEdges)
        {
            rises = new Dictionary<int, float>();
            edgeRises = new Dictionary<ulong, float>();
            boundaryEdges = new HashSet<ulong>();
            gableEdges = new HashSet<ulong>();
            var gableOwners = new List<KeyValuePair<int, ulong>>();
            var centres = new Dictionary<int, Vector2>();
            var chainNeighbors = new Dictionary<int, List<int>>();
            var ordered = new List<int>(footprint);
            ordered.Sort();
            foreach (int quad in ordered)
            {
                Vector2 centre = Vector2.zero;
                foreach (int vertex in grid.Quads[quad])
                    centre += grid.Vertices[vertex] * 0.25f;
                centres.Add(quad, centre);
            }

            foreach (int quad in ordered)
            {
                var neighbors = new List<int>();
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = state.Topology.GetNeighbor(quad, side);
                    if (footprint.Contains(neighbor)) neighbors.Add(neighbor);
                }
                if (neighbors.Count == 0 || neighbors.Count > 2) continue;

                Vector2 axis = neighbors.Count == 2 ?
                    centres[neighbors[1]] - centres[neighbors[0]] :
                    centres[neighbors[0]] - centres[quad];
                if (axis.sqrMagnitude < 0.000001f) continue;
                axis.Normalize();
                int[] corners = grid.Quads[quad];
                float sideDistance = float.PositiveInfinity;
                float fallbackDistance = float.PositiveInfinity;
                // Story 022: a chain end cell's gable is the free edge facing away from its one neighbour.
                Vector2 away = neighbors.Count == 1 ?
                    (centres[quad] - centres[neighbors[0]]).normalized : Vector2.zero;
                float bestAway = 0.5f;
                ulong endEdge = 0;
                bool hasEndEdge = false;
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = state.Topology.GetNeighbor(quad, side);
                    if (footprint.Contains(neighbor)) continue;
                    int a = corners[side], b = corners[(side + 1) % 4];
                    boundaryEdges.Add(EdgeKey(a, b));
                    Vector2 start = grid.Vertices[a];
                    Vector2 span = grid.Vertices[b] - start;
                    float lengthSquared = span.sqrMagnitude;
                    if (lengthSquared < 0.000001f) continue;
                    float facing = Vector2.Dot((start + span * 0.5f - centres[quad]).normalized, away);
                    if (gableEnds && facing > bestAway)
                    {
                        bestAway = facing;
                        endEdge = EdgeKey(a, b);
                        hasEndEdge = true;
                    }
                    float t = Mathf.Clamp01(Vector2.Dot(centres[quad] - start, span) /
                        lengthSquared);
                    float distance = Vector2.Distance(centres[quad], start + span * t);
                    fallbackDistance = Mathf.Min(fallbackDistance, distance);
                    if (Mathf.Abs(Vector2.Dot(span.normalized, axis)) > 0.55f)
                        sideDistance = Mathf.Min(sideDistance, distance);
                }
                if (float.IsPositiveInfinity(sideDistance)) sideDistance = fallbackDistance;
                if (float.IsPositiveInfinity(sideDistance)) continue;
                rises.Add(quad, Mathf.Min(maximumRise, sideDistance * pitch));
                chainNeighbors.Add(quad, neighbors);
                if (hasEndEdge) gableOwners.Add(new KeyValuePair<int, ulong>(quad, endEdge));
            }

            // A side wing can give a run three neighbors at one cell. Continue
            // the most nearly straight pair through that junction instead of
            // ending the main roof and starting another little hip there.
            for (int pass = 0; pass < 3; pass++)
            {
                bool extended = false;
                foreach (int quad in ordered)
                {
                    if (rises.ContainsKey(quad)) continue;
                    var neighbors = new List<int>();
                    for (int side = 0; side < 4; side++)
                    {
                        int neighbor = state.Topology.GetNeighbor(quad, side);
                        if (rises.ContainsKey(neighbor)) neighbors.Add(neighbor);
                    }
                    float bestOpposition = 0.45f;
                    int first = -1, second = -1;
                    for (int i = 0; i < neighbors.Count; i++)
                        for (int j = i + 1; j < neighbors.Count; j++)
                        {
                            Vector2 a = (centres[neighbors[i]] - centres[quad]).normalized;
                            Vector2 b = (centres[neighbors[j]] - centres[quad]).normalized;
                            float opposition = -Vector2.Dot(a, b);
                            if (opposition <= bestOpposition) continue;
                            bestOpposition = opposition;
                            first = neighbors[i];
                            second = neighbors[j];
                        }
                    if (first < 0) continue;
                    rises.Add(quad, (rises[first] + rises[second]) * 0.5f);
                    chainNeighbors.Add(quad, new List<int> { first, second });
                    int[] corners = grid.Quads[quad];
                    for (int side = 0; side < 4; side++)
                        if (!footprint.Contains(state.Topology.GetNeighbor(quad, side)))
                            boundaryEdges.Add(EdgeKey(corners[side],
                                corners[(side + 1) % 4]));
                    extended = true;
                }
                if (!extended) break;
            }

            // The stable five-cell moving profile avoids a separate peak on
            // every irregular grid cell while retaining gentle changes in width.
            for (int pass = 0; pass < 4; pass++)
            {
                var smoothed = new Dictionary<int, float>(rises);
                foreach (KeyValuePair<int, float> entry in rises)
                {
                    float sum = 0f;
                    int count = 0;
                    foreach (int neighbor in chainNeighbors[entry.Key])
                        if (rises.TryGetValue(neighbor, out float next))
                        {
                            sum += next;
                            count++;
                        }
                    if (count > 0)
                        smoothed[entry.Key] = entry.Value * 0.4f +
                            sum / count * 0.6f;
                }
                rises = smoothed;
            }

            foreach (KeyValuePair<int, float> entry in rises)
            {
                int quad = entry.Key;
                int[] corners = grid.Quads[quad];
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = state.Topology.GetNeighbor(quad, side);
                    if (neighbor <= quad || !rises.TryGetValue(neighbor, out float next))
                        continue;
                    edgeRises[EdgeKey(corners[side], corners[(side + 1) % 4])] =
                        (entry.Value + next) * 0.5f;
                }
            }

            // The gable apex carries the end cell's own (smoothed) ridge height.
            foreach (KeyValuePair<int, ulong> owner in gableOwners)
            {
                if (!rises.TryGetValue(owner.Key, out float rise)) continue;
                edgeRises[owner.Value] = rise;
                gableEdges.Add(owner.Value);
            }
        }

        private static Vector2 ChooseRoofAxis(GridData grid, HashSet<int> quads,
            out float elongation, out Vector2 mean, out float minAlong, out float maxAlong)
        {
            mean = Vector2.zero;
            foreach (int quad in quads)
            {
                int[] corners = grid.Quads[quad];
                for (int i = 0; i < 4; i++) mean += grid.Vertices[corners[i]] * 0.25f;
            }
            mean /= quads.Count;
            float xx = 0f, yy = 0f, xy = 0f;
            foreach (int quad in quads)
            {
                int[] corners = grid.Quads[quad];
                Vector2 centre = Vector2.zero;
                for (int i = 0; i < 4; i++) centre += grid.Vertices[corners[i]] * 0.25f;
                Vector2 delta = centre - mean;
                xx += delta.x * delta.x;
                yy += delta.y * delta.y;
                xy += delta.x * delta.y;
            }
            float angle = 0.5f * Mathf.Atan2(2f * xy, xx - yy);
            var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float major = 0.5f * (xx + yy + Mathf.Sqrt((xx - yy) * (xx - yy) + 4f * xy * xy));
            float minor = Mathf.Max(0.0001f, xx + yy - major);
            elongation = Mathf.Sqrt(major / minor);
            minAlong = float.PositiveInfinity;
            maxAlong = float.NegativeInfinity;
            foreach (int quad in quads)
                foreach (int vertex in grid.Quads[quad])
                {
                    float along = Vector2.Dot(grid.Vertices[vertex] - mean, axis);
                    minAlong = Mathf.Min(minAlong, along);
                    maxAlong = Mathf.Max(maxAlong, along);
                }
            return axis;
        }

        private static RoofRun[] BuildRoofRuns(List<RoofBoundaryEdge> boundary)
        {
            var outgoing = new Dictionary<int, List<int>>();
            for (int i = 0; i < boundary.Count; i++)
            {
                if (!outgoing.TryGetValue(boundary[i].StartVertex, out List<int> next))
                    outgoing.Add(boundary[i].StartVertex, next = new List<int>());
                next.Add(i);
            }
            var used = new bool[boundary.Count];
            var runs = new List<RoofRun>();
            for (int first = 0; first < boundary.Count; first++)
            {
                if (used[first]) continue;
                var loop = new List<RoofBoundaryEdge>();
                int current = first;
                while (current >= 0 && !used[current])
                {
                    RoofBoundaryEdge edge = boundary[current];
                    used[current] = true;
                    loop.Add(edge);
                    current = -1;
                    if (!outgoing.TryGetValue(edge.EndVertex, out List<int> candidates)) break;
                    foreach (int candidate in candidates)
                        if (!used[candidate]) { current = candidate; break; }
                }
                if (loop.Count == 0) continue;
                // Start at a real turn so a nearly straight run is never split by loop order.
                if (loop[loop.Count - 1].EndVertex == loop[0].StartVertex)
                    for (int i = 0; i < loop.Count; i++)
                    {
                        Vector2 previous = (loop[(i + loop.Count - 1) % loop.Count].B -
                            loop[(i + loop.Count - 1) % loop.Count].A).normalized;
                        Vector2 next = (loop[i].B - loop[i].A).normalized;
                        if (Vector2.Dot(previous, next) > 0.9f) continue;
                        if (i > 0)
                        {
                            var rotated = new List<RoofBoundaryEdge>();
                            for (int j = 0; j < loop.Count; j++) rotated.Add(loop[(i + j) % loop.Count]);
                            loop = rotated;
                        }
                        break;
                    }
                var runEdges = new List<RoofBoundaryEdge>();
                foreach (RoofBoundaryEdge edge in loop)
                {
                    if (runEdges.Count > 0)
                    {
                        Vector2 start = runEdges[0].A;
                        Vector2 runDirection = (runEdges[runEdges.Count - 1].B - start).normalized;
                        Vector2 edgeDirection = (edge.B - edge.A).normalized;
                        if (Vector2.Dot(runDirection, edgeDirection) < 0.9f)
                        {
                            runs.Add(new RoofRun(runEdges));
                            runEdges = new List<RoofBoundaryEdge>();
                        }
                    }
                    runEdges.Add(edge);
                }
                if (runEdges.Count > 0) runs.Add(new RoofRun(runEdges));
            }
            return runs.ToArray();
        }

        private static void AddFootprintRoof(HouseMeshBuilder roof, HouseMeshBuilder ridges,
            HouseMeshBuilder gables,
            GridData grid, CellAddress cell, int[] quad, Vector2 centre,
            BuildingCellContext context, HouseRoofPlan plan, float shortest)
        {
            // The roof is planned over the whole connected footprint. Its high shared
            // vertices become a ridge graph; low boundary vertices become eaves. Wide
            // cells need only two broad planes, with a diagonal through their high corner.
            var points = new Vector2[4];
            var heights = new float[4];
            float highest = plan.EaveHeight;
            for (int side = 0; side < 4; side++)
            {
                points[side] = grid.Vertices[quad[side]];
                heights[side] = plan.HeightAtVertex(quad[side], points[side]);
                highest = Mathf.Max(highest, heights[side]);
            }

            const float tolerance = 0.0001f;
            // Story 022: an inside corner of the footprint whose two sides both continue the roof
            // is where two ridges meet; the roof folds down to it in a valley.
            var valley = new bool[4];
            int crease = -1;
            for (int corner = 0; corner < 4; corner++)
            {
                valley[corner] = plan.IsValleyVertex(quad[corner]) &&
                    context.Edge(corner).SharesRoof && context.Edge((corner + 3) % 4).SharesRoof;
                if (valley[corner] && crease < 0) crease = corner;
            }
            var raisedMiddle = new bool[4];
            var middleHeights = new float[4];
            bool needsMiddle = false;
            for (int side = 0; side < 4; side++)
            {
                int next = (side + 1) % 4;
                Vector2 middle = (points[side] + points[next]) * 0.5f;
                float linear = (heights[side] + heights[next]) * 0.5f;
                bool gableEdge = plan.IsGableEdge(quad[side], quad[next]);
                // A one-cell-wide wing has no interior grid vertices. Raise its
                // shared edge midpoint so its centre-to-centre ridge stays continuous.
                raisedMiddle[side] = (context.Edge(side).SharesRoof &&
                    heights[side] <= plan.EaveHeight + tolerance &&
                    heights[next] <= plan.EaveHeight + tolerance) || gableEdge ||
                    plan.HasSpineEdge(quad[side], quad[next]) ||
                    (plan.IsFourFace && context.Edge(side).SharesRoof);
                middleHeights[side] = raisedMiddle[side] ?
                    Mathf.Max(linear, plan.HeightAtEdge(quad[side], quad[next], middle)) :
                    linear;
                needsMiddle |= raisedMiddle[side] &&
                    middleHeights[side] > linear + tolerance;

                if (!context.Edge(side).SharesRoof &&
                    (gableEdge || heights[side] > plan.EaveHeight + tolerance ||
                     heights[next] > plan.EaveHeight + tolerance))
                {
                    Vector2 span = points[next] - points[side];
                    Vector3 outward = new Vector3(span.y, 0f, -span.x).normalized;
                    Vector3 baseA = V(points[side] - centre, plan.EaveHeight);
                    Vector3 baseB = V(points[next] - centre, plan.EaveHeight);
                    Vector3 topA = V(points[side] - centre, heights[side]);
                    Vector3 topB = V(points[next] - centre, heights[next]);
                    Vector3 topMiddle = V(middle - centre, middleHeights[side]);
                    if (gableEdge)
                    {
                        gables.AddTriangle(baseA, baseB, topB, outward);
                        gables.AddTriangle(baseA, topB, topMiddle, outward);
                        gables.AddTriangle(baseA, topMiddle, topA, outward);
                        if (middleHeights[side] > heights[side] + tolerance)
                            AddRoofRidge(ridges, points[side] - centre, heights[side],
                                middle - centre, middleHeights[side], shortest);
                        if (middleHeights[side] > heights[next] + tolerance)
                            AddRoofRidge(ridges, middle - centre, middleHeights[side],
                                points[next] - centre, heights[next], shortest);
                    }
                    else gables.AddQuad(baseA, baseB, topB, topA, outward);
                }

                if (!plan.IsFourFace && context.Edge(side).SharesRoof &&
                    context.Edge(side).NeighborQuad > cell.QuadIndex &&
                    heights[side] > plan.EaveHeight + tolerance &&
                    heights[next] > plan.EaveHeight + tolerance)
                {
                    int[] neighbor = grid.Quads[context.Edge(side).NeighborQuad];
                    Vector2 otherCentre = Vector2.zero;
                    for (int i = 0; i < 4; i++) otherCentre += grid.Vertices[neighbor[i]] * 0.25f;
                    float edgeHeight = plan.HeightAt(middle);
                    float firstCentreHeight = plan.HeightAt(centre);
                    float otherCentreHeight = plan.HeightAt(otherCentre);
                    if (edgeHeight > firstCentreHeight + shortest * 0.025f &&
                        edgeHeight > otherCentreHeight + shortest * 0.025f)
                        AddRoofRidge(ridges, points[side] - centre, heights[side],
                            points[next] - centre, heights[next], shortest);
                }
            }

            if (needsMiddle || plan.IsFourFace || highest <= plan.EaveHeight + tolerance ||
                plan.HasSpine(cell.QuadIndex))
            {
                // Small rooms and narrow wings need a centre peak. The midpoint
                // values are shared with adjacent cells, preventing dips at joins.
                Vector3 peak = V(Vector2.zero,
                    plan.HeightAtCentre(cell.QuadIndex, centre));
                int count = needsMiddle || plan.IsFourFace ||
                    plan.HasSpine(cell.QuadIndex) ? 8 : 4;
                var ring = new Vector3[count];
                for (int side = 0; side < 4; side++)
                {
                    int next = (side + 1) % 4;
                    int index = count == 8 ? side * 2 : side;
                    ring[index] = V(points[side] - centre, heights[side]);
                    if (count == 8)
                        ring[index + 1] = V((points[side] + points[next]) * 0.5f - centre,
                            middleHeights[side]);
                }
                for (int i = 0; i < count; i++)
                    roof.AddTriangle(peak, ring[i], ring[(i + 1) % count], Vector3.up);
                if (count == 8 && !plan.IsFourFace)
                    for (int side = 0; side < 4; side++)
                        if (raisedMiddle[side] && middleHeights[side] > plan.EaveHeight + tolerance)
                            AddRoofRidge(ridges, Vector2.zero, peak.y,
                                (points[side] + points[(side + 1) % 4]) * 0.5f - centre,
                                middleHeights[side], shortest);
                for (int corner = 0; corner < 4; corner++)
                    if (valley[corner] && peak.y > heights[corner] + tolerance)
                        AddRoofValley(ridges, points[corner] - centre, heights[corner],
                            Vector2.zero, peak.y, shortest);
                return;
            }

            // The diagonal passes through the highest corner, so both triangles
            // belong to the same broad hip or gable slope instead of a flat wedge.
            int highCorner = 0;
            for (int i = 1; i < 4; i++)
                if (heights[i] > heights[highCorner]) highCorner = i;
            var vertices = new Vector3[4];
            for (int i = 0; i < 4; i++)
                vertices[i] = V(points[i] - centre, heights[i]);
            // Story 022: a valley corner takes the diagonal instead, so the fold is a mesh edge.
            if (crease >= 0)
            {
                highCorner = crease;
                int opposite = (crease + 2) % 4;
                if (heights[opposite] > heights[crease] + tolerance)
                    AddRoofValley(ridges, points[crease] - centre, heights[crease],
                        points[opposite] - centre, heights[opposite], shortest);
            }
            if ((highCorner & 1) == 0)
            {
                roof.AddTriangle(vertices[0], vertices[1], vertices[2], Vector3.up);
                roof.AddTriangle(vertices[0], vertices[2], vertices[3], Vector3.up);
            }
            else
            {
                roof.AddTriangle(vertices[1], vertices[2], vertices[3], Vector3.up);
                roof.AddTriangle(vertices[1], vertices[3], vertices[0], Vector3.up);
            }
        }

        private static void AddRoofRidge(HouseMeshBuilder ridges, Vector2 a, float aHeight,
            Vector2 b, float bHeight, float shortest)
        {
            Vector2 span = b - a;
            if (span.sqrMagnitude < 0.000001f) return;
            Vector2 offset = new Vector2(-span.y, span.x).normalized *
                Mathf.Max(shortest * 0.018f, CastleVisualStyle.MinFeature * 0.5f);
            float lift = shortest * 0.009f;
            ridges.AddQuad(V(a - offset, aHeight + lift), V(b - offset, bHeight + lift),
                V(b + offset, bHeight + lift), V(a + offset, aHeight + lift), Vector3.up);
        }

        /// <summary>
        /// Story 022: a timber strip along a roof valley, from the inside eave corner up to where the ridges meet. The
        /// slopes rise away from the fold on both sides, so the strip is lifted by its own half-width to stay visible.
        /// </summary>
        private static void AddRoofValley(HouseMeshBuilder ridges, Vector2 a, float aHeight,
            Vector2 b, float bHeight, float shortest)
        {
            Vector2 span = b - a;
            if (span.sqrMagnitude < 0.000001f) return;
            float halfWidth = Mathf.Max(shortest * 0.018f, CastleVisualStyle.MinFeature * 0.5f);
            Vector2 offset = new Vector2(-span.y, span.x).normalized * halfWidth;
            float lift = shortest * 0.009f + halfWidth;
            ridges.AddQuad(V(a - offset, aHeight + lift), V(b - offset, bHeight + lift),
                V(b + offset, bHeight + lift), V(a + offset, aHeight + lift), Vector3.up);
        }

        /// <summary>One wood band around the exposed roof outline, with shared miter points.</summary>
        private static void AddJoinedRoofTrim(Transform root, HouseRoofPlan plan,
            Vector2 centre, float levelHeight)
        {
            var edges = new List<RoofBoundaryEdge>();
            var wallEnds = new HashSet<int>();
            foreach (RoofBoundaryEdge edge in plan.TrimEdges)
            {
                if (edge.MeetsHigherWall)
                {
                    wallEnds.Add(edge.StartVertex);
                    wallEnds.Add(edge.EndVertex);
                }
                else edges.Add(edge);
            }
            if (edges.Count == 0) return;

            var incoming = new Dictionary<int, List<int>>();
            var outgoing = new Dictionary<int, List<int>>();
            for (int i = 0; i < edges.Count; i++)
            {
                RoofBoundaryEdge edge = edges[i];
                if (!incoming.TryGetValue(edge.EndVertex, out List<int> ends))
                    incoming.Add(edge.EndVertex, ends = new List<int>());
                ends.Add(i);
                if (!outgoing.TryGetValue(edge.StartVertex, out List<int> starts))
                    outgoing.Add(edge.StartVertex, starts = new List<int>());
                starts.Add(i);
            }

            float inner = -plan.TrimScale * 0.015f;
            float outer = plan.TrimScale * 0.105f;
            float bottom = levelHeight * 0.925f;
            float top = levelHeight * 1.035f;
            int count = edges.Count;
            var before = new int[count];
            var after = new int[count];
            var innerStart = new Vector2[count];
            var innerEnd = new Vector2[count];
            var outerStart = new Vector2[count];
            var outerEnd = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                RoofBoundaryEdge edge = edges[i];
                Vector2 span = (edge.B - edge.A).normalized;
                Vector2 outward = new Vector2(span.y, -span.x);
                before[i] = BestTrimNeighbor(edges, incoming, edge.StartVertex, i);
                after[i] = BestTrimNeighbor(edges, outgoing, edge.EndVertex, i);
                innerStart[i] = edge.A + outward * inner - centre;
                innerEnd[i] = edge.B + outward * inner - centre;
                outerStart[i] = edge.A + outward * outer - centre;
                outerEnd[i] = edge.B + outward * outer - centre;
            }

            // Only reciprocal pairs are joined. A vertex shared by several roof
            // outlines must not pull a beam into an unrelated diagonal branch.
            var joins = new List<TrimBevel>();
            for (int i = 0; i < count; i++)
            {
                int nextIndex = after[i];
                if (nextIndex < 0 || before[nextIndex] != i)
                {
                    after[i] = -1;
                    continue;
                }
                RoofBoundaryEdge current = edges[i];
                RoofBoundaryEdge next = edges[nextIndex];
                Vector2 previousSpan = (current.B - current.A).normalized;
                Vector2 nextSpan = (next.B - next.A).normalized;
                Vector2 previousOut = new Vector2(previousSpan.y, -previousSpan.x);
                Vector2 nextOut = new Vector2(nextSpan.y, -nextSpan.x);
                float turn = previousSpan.x * nextSpan.y - previousSpan.y * nextSpan.x;
                Vector2 vertex = current.B - centre;
                if (turn > 0.02f)
                {
                    Vector2 shared = TrimCorner(current.B, current, next, inner) - centre;
                    innerEnd[i] = innerStart[nextIndex] = shared;
                    Vector2 bisector = (previousOut + nextOut).normalized;
                    if (TryLimitedOuterMiter(vertex, previousSpan, nextSpan, bisector, outer,
                        out Vector2 tip, out Vector2 clipEnd, out Vector2 clipStart))
                    {
                        // Full miter: the outer faces meet in one clean point.
                        outerEnd[i] = outerStart[nextIndex] = tip;
                    }
                    else
                    {
                        // Sharp turn: extend to the miter limit, then a short chamfer.
                        outerEnd[i] = clipEnd;
                        outerStart[nextIndex] = clipStart;
                        joins.Add(new TrimBevel(clipEnd, clipStart, shared, bisector));
                    }
                }
                else if (turn < -0.02f)
                {
                    Vector2 shared = TrimCorner(current.B, current, next, outer) - centre;
                    outerEnd[i] = outerStart[nextIndex] = shared;
                    joins.Add(new TrimBevel(innerEnd[i], innerStart[nextIndex],
                        shared, -(previousOut + nextOut).normalized));
                }
                else
                {
                    Vector2 outward = (previousOut + nextOut).normalized;
                    innerEnd[i] = innerStart[nextIndex] = vertex + outward * inner;
                    outerEnd[i] = outerStart[nextIndex] = vertex + outward * outer;
                }
            }

            for (int i = 0; i < count; i++)
            {
                RoofBoundaryEdge edge = edges[i];
                if (before[i] < 0 || after[before[i]] != i)
                {
                    before[i] = -1;
                    if (wallEnds.Contains(edge.StartVertex))
                        innerStart[i] = outerStart[i] = edge.A - centre;
                }
                if (after[i] < 0 && wallEnds.Contains(edge.EndVertex))
                    innerEnd[i] = outerEnd[i] = edge.B - centre;
            }

            var band = new HouseMeshBuilder();
            for (int i = 0; i < count; i++)
            {
                RoofBoundaryEdge edge = edges[i];
                Vector2 span = (edge.B - edge.A).normalized;
                Vector3 outward = new Vector3(span.y, 0f, -span.x);
                band.AddQuad(V(outerStart[i], top), V(outerEnd[i], top),
                    V(innerEnd[i], top), V(innerStart[i], top), Vector3.up);
                band.AddQuad(V(outerStart[i], bottom), V(outerEnd[i], bottom),
                    V(outerEnd[i], top), V(outerStart[i], top), outward);
                band.AddQuad(V(innerEnd[i], bottom), V(innerStart[i], bottom),
                    V(innerStart[i], top), V(innerEnd[i], top), -outward);
                band.AddQuad(V(innerEnd[i], bottom), V(outerEnd[i], bottom),
                    V(outerStart[i], bottom), V(innerStart[i], bottom), Vector3.down);
                if (before[i] < 0 && !wallEnds.Contains(edge.StartVertex))
                    band.AddQuad(V(innerStart[i], bottom), V(outerStart[i], bottom),
                        V(outerStart[i], top), V(innerStart[i], top),
                        -new Vector3(span.x, 0f, span.y));
                if (after[i] < 0 && !wallEnds.Contains(edge.EndVertex))
                    band.AddQuad(V(outerEnd[i], bottom), V(innerEnd[i], bottom),
                        V(innerEnd[i], top), V(outerEnd[i], top),
                        new Vector3(span.x, 0f, span.y));
            }
            foreach (TrimBevel join in joins)
            {
                band.AddTriangle(V(join.A, top), V(join.B, top),
                    V(join.C, top), Vector3.up);
                band.AddTriangle(V(join.A, bottom), V(join.C, bottom),
                    V(join.B, bottom), Vector3.down);
                band.AddQuad(V(join.A, bottom), V(join.B, bottom),
                    V(join.B, top), V(join.A, top), join.SideNormal);
            }
            AddGeneratedMesh(root, "Joined roof wood", band, CastleVisualStyle.RoofEdge);
        }

        private readonly struct TrimBevel
        {
            public readonly Vector2 A, B, C;
            public readonly Vector3 SideNormal;

            public TrimBevel(Vector2 a, Vector2 b, Vector2 c, Vector2 sideNormal)
            {
                A = a;
                B = b;
                C = c;
                SideNormal = new Vector3(sideNormal.x, 0f, sideNormal.y);
            }
        }

        private static int BestTrimNeighbor(List<RoofBoundaryEdge> edges,
            Dictionary<int, List<int>> candidates, int vertex, int current)
        {
            if (!candidates.TryGetValue(vertex, out List<int> choices)) return -1;
            Vector2 direction = (edges[current].B - edges[current].A).normalized;
            int chosen = -1;
            // With several outlines touching at a vertex, refuse sharp turns so a beam
            // cannot follow an unrelated diagonal branch. A lone continuation is the
            // same outline turning an acute roof end, so join it at any angle short of
            // a reversal; leaving it unjoined made two overlapping square end caps.
            int others = choices.Count - (choices.Contains(current) ? 1 : 0);
            float best = others == 1 ? -0.95f : -0.2f;
            foreach (int candidate in choices)
            {
                if (candidate == current) continue;
                float alignment = Vector2.Dot(direction,
                    (edges[candidate].B - edges[candidate].A).normalized);
                if (alignment <= best) continue;
                best = alignment;
                chosen = candidate;
            }
            return chosen;
        }

        /// <summary>How far a convex roof-rim corner may reach along its bisector, in rim widths.</summary>
        private const float RoofTrimMiterLimit = 1.5f;

        /// <summary>
        /// Outer point(s) of a convex rim turn. Returns true with one miter
        /// <paramref name="tip"/> when the true miter is within
        /// <see cref="RoofTrimMiterLimit"/>; otherwise returns false with the two
        /// points where each outer face is clipped at that limit, so an acute
        /// roof end keeps a full-width, nearly pointed rim instead of a long chamfer.
        /// </summary>
        private static bool TryLimitedOuterMiter(Vector2 vertex, Vector2 previousSpan,
            Vector2 nextSpan, Vector2 bisector, float outer,
            out Vector2 tip, out Vector2 clipEnd, out Vector2 clipStart)
        {
            Vector2 previousOut = new Vector2(previousSpan.y, -previousSpan.x);
            Vector2 nextOut = new Vector2(nextSpan.y, -nextSpan.x);
            float cosHalf = Vector2.Dot(bisector, nextOut);
            float limit = outer * RoofTrimMiterLimit;
            tip = clipEnd = clipStart = vertex + bisector * outer;
            if (cosHalf > 0.0001f && outer / cosHalf <= limit)
            {
                tip = vertex + bisector * (outer / cosHalf);
                return true;
            }
            // Slide along each outer face until its projection on the bisector reaches the limit.
            float previousAlong = Vector2.Dot(previousSpan, bisector);
            float nextAlong = -Vector2.Dot(nextSpan, bisector);
            float reach = Mathf.Max(0f, limit - cosHalf * outer);
            clipEnd = vertex + previousOut * outer +
                previousSpan * (previousAlong > 0.0001f ? reach / previousAlong : 0f);
            clipStart = vertex + nextOut * outer -
                nextSpan * (nextAlong > 0.0001f ? reach / nextAlong : 0f);
            return false;
        }

        private static Vector2 TrimCorner(Vector2 vertex, RoofBoundaryEdge previous,
            RoofBoundaryEdge next, float offset)
        {
            Vector2 previousSpan = (previous.B - previous.A).normalized;
            Vector2 nextSpan = (next.B - next.A).normalized;
            Vector2 previousOut = new Vector2(previousSpan.y, -previousSpan.x);
            Vector2 nextOut = new Vector2(nextSpan.y, -nextSpan.x);
            Vector2 bisector = previousOut + nextOut;
            if (bisector.sqrMagnitude < 0.0001f) return vertex + nextOut * offset;
            bisector.Normalize();
            float denominator = Vector2.Dot(bisector, nextOut);
            if (denominator < 0.2f) return vertex + nextOut * offset;
            float miter = 1f;
            return vertex + bisector * (offset * miter);
        }

        private static void AddRoofWallFlashing(Transform root, Vector2 a, Vector2 b,
            Vector2 centre, Vector2 inward, Vector3 outward, HouseRoofPlan plan,
            float shortest, float levelHeight)
        {
            var flashing = new HouseMeshBuilder();
            AddRoofWallFlashingSegment(flashing, a, b, centre, inward,
                outward, plan, shortest, levelHeight);
            AddGeneratedMesh(root, "Shared roof wall flashing", flashing, CastleVisualStyle.LightStone);
        }

        private static void AddRoofWallFlashingSegment(HouseMeshBuilder mesh, Vector2 a, Vector2 b,
            Vector2 centre, Vector2 inward, Vector3 outward, HouseRoofPlan plan,
            float shortest, float levelHeight)
        {
            Vector2 innerA = a + inward * (shortest * 0.065f);
            Vector2 innerB = b + inward * (shortest * 0.065f);
            Vector2 lipA = a + inward * (shortest * 0.006f);
            Vector2 lipB = b + inward * (shortest * 0.006f);
            float lift = levelHeight * 0.012f;
            float aHeight = plan.EaveHeight + lift;
            float bHeight = plan.EaveHeight + lift;
            mesh.AddQuad(V(a, aHeight), V(b, bHeight),
                V(innerB, plan.HeightAt(innerB + centre) + lift),
                V(innerA, plan.HeightAt(innerA + centre) + lift), Vector3.up);
            mesh.AddQuad(V(lipA, aHeight), V(lipB, bHeight),
                V(lipB, bHeight + levelHeight * 0.055f),
                V(lipA, aHeight + levelHeight * 0.055f), -outward);
        }

        private static Vector3 V(Vector2 point, float height) => new Vector3(point.x, height, point.y);

        private static bool IsRoofedHouse(CastleState state, CellAddress cell) =>
            state.Classify(cell) == CellShape.House &&
            !state.IsSolid(new CellAddress(cell.QuadIndex, cell.HeightStep + 1));

        private static bool IsRoofInterior(CastleState state, QuadTopology topology, int vertex, int level)
        {
            if (topology.IsBorderVertex(vertex)) return false;
            foreach (int quad in topology.GetVertexQuads(vertex))
                if (!IsRoofedHouse(state, new CellAddress(quad, level))) return false;
            return true;
        }

        private Vector3 GateWallAxis(GridData grid, CellAddress cell, int[] quad, Vector2 centre, TilePieceDefinition piece)
        {
            // Prefer the pair of opposite sides whose neighbours are the flanking walls.
            CastleState state = _placement.State;
            for (int side = 0; side < 2; side++)
            {
                int first = state.Topology.GetNeighbor(cell.QuadIndex, side);
                int second = state.Topology.GetNeighbor(cell.QuadIndex, side + 2);
                if (first >= 0 && second >= 0 &&
                    state.Classify(new CellAddress(first, 0)) == CellShape.Wall &&
                    state.Classify(new CellAddress(second, 0)) == CellShape.Wall)
                    return OppositeAxis(grid, quad, side);
            }
            for (int side = 0; side < 2; side++)
                if (piece.Profile(side) == 1 && piece.Profile(side + 2) == 1) return OppositeAxis(grid, quad, side);
            Vector2 edgeDirection = (grid.Vertices[quad[1]] - grid.Vertices[quad[0]]).normalized;
            return new Vector3(edgeDirection.x, 0f, edgeDirection.y);
        }

        private static Vector3 OppositeAxis(GridData grid, int[] quad, int side)
        {
            Vector2 a = (grid.Vertices[quad[side]] + grid.Vertices[quad[(side + 1) % 4]]) * 0.5f;
            int opposite = side + 2;
            Vector2 b = (grid.Vertices[quad[opposite]] + grid.Vertices[quad[(opposite + 1) % 4]]) * 0.5f;
            Vector2 axis = (b - a).normalized;
            return new Vector3(axis.x, 0f, axis.y);
        }

        private static void AddArm(Transform root, Vector3 direction, float thickness, float height, float baseY,
            Material material)
        {
            GameObject arm = AddCube(root, "Side Join", direction * 0.5f + Vector3.up * (baseY + height * 0.5f),
                new Vector3(thickness, height, direction.magnitude + thickness * 0.5f), material);
            arm.transform.localRotation = Quaternion.LookRotation(direction);
        }

        private static void AddGateJoin(Transform root, Vector3 edge, float width, float height, PieceProportions p,
            Material material)
        {
            float post = width * p.GatePostWidth;
            float postX = (width - post) * 0.5f * (edge.x >= 0f ? 1f : -1f);
            Vector3 start = new Vector3(postX, 0f, 0f);
            float thickness = width * p.ArmThickness;
            Vector3 end = edge + (edge - start).normalized * (thickness * 0.25f);
            Vector3 span = end - start;
            if (span.sqrMagnitude < 1e-6f) return;
            GameObject join = AddCube(root, "Gate Wall Join", (start + end) * 0.5f +
                Vector3.up * (height * 0.5f), new Vector3(thickness, height, span.magnitude), material);
            join.transform.localRotation = Quaternion.LookRotation(span);
        }

        private static GameObject AddCube(Transform root, string name, Vector3 position, Vector3 scale,
            Material material, bool beveled = false) =>
            CastleVisualStyle.Box(root, name, position, scale, material, beveled);

        private static void AddCylinder(Transform root, string name, Vector3 position, Vector3 scale, Material material)
        {
            CastleVisualStyle.Column(root, name, position, scale, material);
        }

        private static void AddCone(Transform root, string name, float baseY, float radius, float rise, int segments,
            Material material)
        {
            var mesh = new HouseMeshBuilder();
            Vector3 apex = new Vector3(0f, baseY + rise, 0f);
            Vector3 middle = new Vector3(0f, baseY, 0f);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 r0 = new Vector3(Mathf.Cos(a0) * radius, baseY, Mathf.Sin(a0) * radius);
                Vector3 r1 = new Vector3(Mathf.Cos(a1) * radius, baseY, Mathf.Sin(a1) * radius);
                Vector3 outward = (r0 + r1) * 0.5f - middle;
                mesh.AddTriangle(apex, r0, r1, outward + Vector3.up * radius);
                mesh.AddTriangle(middle, r1, r0, Vector3.down);
            }
            var cap = new GameObject(name);
            cap.transform.SetParent(root, false);
            cap.AddComponent<MeshFilter>().sharedMesh = mesh.Build(GeneratedMeshName);
            cap.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Flat-shaded triangle soup that orients each face toward a hint direction.</summary>
        private sealed class HouseMeshBuilder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<int> _triangles = new List<int>();

            public bool HasGeometry => _triangles.Count > 0;

            public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 0.000000000001f) return;
                if (Vector3.Dot(normal, outward) < 0f) (b, c) = (c, b);
                int start = _vertices.Count;
                _vertices.Add(a);
                _vertices.Add(b);
                _vertices.Add(c);
                _triangles.Add(start);
                _triangles.Add(start + 1);
                _triangles.Add(start + 2);
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                AddTriangle(a, b, c, outward);
                AddTriangle(a, c, d, outward);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            public Mesh Build(string name, Vector2 ridgeAxis, Vector2 centre,
                float alongScale, float riseScale, float eave)
            {
                Mesh mesh = Build(name);
                var uv = new List<Vector2>(_vertices.Count);
                foreach (Vector3 vertex in _vertices)
                {
                    var ground = new Vector2(vertex.x + centre.x, vertex.z + centre.y);
                    uv.Add(new Vector2(Vector2.Dot(ground, ridgeAxis) * alongScale,
                        (vertex.y - eave) * riseScale));
                }
                mesh.SetUVs(0, uv);
                return mesh;
            }
        }

        private void SeedCornerForPreview()
        {
            GridData grid = _gridRenderer.Data;
            CastleState state = _placement.State;
            string building = null;
            foreach (BlockDefinition definition in _placement.Palette.Definitions)
                if (!definition.IsKeep) { building = definition.Id; break; }
            if (building == null) return;

            int start = -1;
            float bestDistance = float.PositiveInfinity;
            for (int q = 0; q < grid.Quads.Count; q++)
            {
                if (state.TryGetBlock(new CellAddress(q, 0), out _)) continue;
                int neighbors = 0;
                for (int side = 0; side < 4; side++)
                    if (_solver.TryGetNeighbor(q, side, out _, out _)) neighbors++;
                if (neighbors < 3) continue;
                float distance = (QuadCentre(grid, q) - new Vector2(-3.2f, 2.4f)).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                start = q;
            }
            if (start < 0) return;

            var path = new List<int> { start };
            var visited = new HashSet<int> { start };
            int current = start;
            Vector2[] directions = { Vector2.right, Vector2.down, Vector2.left };
            int[] steps = { 9, 6, 9 };
            for (int segment = 0; segment < directions.Length; segment++)
                for (int step = 0; step < steps[segment]; step++)
                {
                    Vector2 origin = QuadCentre(grid, current);
                    int next = -1;
                    float bestScore = float.NegativeInfinity;
                    for (int side = 0; side < 4; side++)
                    {
                        if (!_solver.TryGetNeighbor(current, side, out int neighbor, out _) ||
                            visited.Contains(neighbor) || state.TryGetBlock(new CellAddress(neighbor, 0), out _)) continue;
                        Vector2 move = QuadCentre(grid, neighbor) - origin;
                        float score = Vector2.Dot(move.normalized, directions[segment]);
                        if (score <= bestScore) continue;
                        bestScore = score;
                        next = neighbor;
                    }
                    if (next < 0 || bestScore < 0.25f) break;
                    path.Add(next);
                    visited.Add(next);
                    current = next;
                }

            // Leave a one-cell gap where the path runs straight: the gap becomes a gate by context.
            int gateIndex = -1;
            int gateDistance = int.MaxValue;
            for (int i = 1; i < path.Count - 1; i++)
            {
                int incomingSide = -1, outgoingSide = -1;
                for (int side = 0; side < 4; side++)
                {
                    if (!_solver.TryGetNeighbor(path[i], side, out int adjacent, out _)) continue;
                    if (adjacent == path[i - 1]) incomingSide = side;
                    if (adjacent == path[i + 1]) outgoingSide = side;
                }
                if (incomingSide < 0 || outgoingSide != (incomingSide + 2) % 4) continue;
                int distance = Mathf.Abs(i - 5);
                if (distance >= gateDistance) continue;
                gateDistance = distance;
                gateIndex = i;
            }
            if (gateIndex < 0) Debug.LogWarning("Preview path has no straight cell for a gate gap.");

            for (int i = 0; i < path.Count; i++)
                if (i != gateIndex) state.TryPlace(new CellAddress(path[i], 0), building);
            // Adjacent cells demonstrate a flat wall, one step, and two steps.
            if (path.Count >= 3)
            {
                state.TryPlace(new CellAddress(path[1], 1), building);
                state.TryPlace(new CellAddress(path[2], 1), building);
                state.TryPlace(new CellAddress(path[2], 2), building);
            }
            // A block alone on its level over the wall end reads as a tower.
            if (path.Count > 3) state.TryPlace(new CellAddress(path[path.Count - 1], 1), building);

            // Two adjacent four-way vertices make a six-cell footprint and a two-level roof step.
            List<int> footprint = null;
            IReadOnlyList<int> upperFloor = null;
            float bestHouseScore = float.PositiveInfinity;
            for (int q = 0; q < grid.Quads.Count; q++)
            {
                int[] corners = grid.Quads[q];
                for (int side = 0; side < 4; side++)
                {
                    int a = corners[side], b = corners[(side + 1) % 4];
                    if (state.Topology.IsBorderVertex(a) || state.Topology.IsBorderVertex(b)) continue;
                    IReadOnlyList<int> aroundA = state.Topology.GetVertexQuads(a);
                    IReadOnlyList<int> aroundB = state.Topology.GetVertexQuads(b);
                    if (aroundA.Count != 4 || aroundB.Count != 4) continue;
                    var union = new List<int>(aroundA);
                    foreach (int near in aroundB) if (!union.Contains(near)) union.Add(near);
                    if (union.Count != 6) continue;
                    bool available = true;
                    foreach (int near in union)
                        if (state.TryGetBlock(new CellAddress(near, 0), out _)) available = false;
                    if (!available) continue;
                    float score = ((grid.Vertices[a] + grid.Vertices[b]) * 0.5f -
                        new Vector2(2.1f, 1.6f)).sqrMagnitude;
                    if (score >= bestHouseScore) continue;
                    bestHouseScore = score;
                    footprint = union;
                    upperFloor = aroundA;
                }
            }
            if (footprint != null)
            {
                foreach (int q in footprint) state.TryPlace(new CellAddress(q, 0), building);
                foreach (int q in upperFloor) state.TryPlace(new CellAddress(q, 1), building);
            }
        }

        private static Vector2 QuadCentre(GridData grid, int quadIndex)
        {
            int[] quad = grid.Quads[quadIndex];
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < 4; i++) centre += grid.Vertices[quad[i]];
            return centre * 0.25f;
        }
    }
}
