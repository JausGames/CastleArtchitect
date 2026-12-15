using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>Look of one corner shape: its base colour and how strongly the block's colour index tints it.</summary>
    [Serializable]
    public struct DualShapeLook
    {
        /// <summary>Base colour of the shape.</summary>
        public Color Color;

        /// <summary>0 keeps <see cref="Color"/>; 1 replaces it with the plaster variant of the block's colour index.</summary>
        [Range(0f, 1f)] public float ColorTint;

        /// <summary>Create a look from a palette hex value (no '#') and a tint strength.</summary>
        public DualShapeLook(string hex, float tint)
        {
            Color = CastleVisualStyle.Palette.Color(hex);
            ColorTint = tint;
        }
    }

    /// <summary>
    /// Designer-tunable look of <see cref="DualCastleView"/> (story 034): colours default to the art-bible palette in
    /// <c>CastleVisualStyle.Palette</c>.
    /// </summary>
    [Serializable]
    public sealed class DualCastleLook
    {
        /// <summary>Isolated blocks: terracotta, the tower-cap colour, so towers read apart from stone walls.</summary>
        public DualShapeLook Tower = new DualShapeLook(CastleVisualStyle.Palette.Terracotta, 0.3f);

        /// <summary>Surrounded blocks; the colour index picks the plaster variant outright.</summary>
        public DualShapeLook House = new DualShapeLook(CastleVisualStyle.Palette.Plaster[0], 1f);

        /// <summary>Lines, corners and junctions: deep kiln stone, darker than house plaster under top light.</summary>
        public DualShapeLook Wall = new DualShapeLook(CastleVisualStyle.Palette.KilnStoneDeep, 0.15f);

        /// <summary>Colour of the gate marker on the ground quarters of a gate point.</summary>
        public Color GateMarkerColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Timber);

        /// <summary>Height of the gate marker slab as a fraction of one level.</summary>
        [Range(0.02f, 0.5f)] public float GateMarkerHeight = 0.12f;

        /// <summary>Blocks over a gatehouse passage (story 017) draw as this one gate block: deep kiln stone, like a wall.</summary>
        public DualShapeLook Gatehouse = new DualShapeLook(CastleVisualStyle.Palette.KilnStoneDeep, 0.15f);

        /// <summary>How far the gatehouse block reaches past the wall faces front and back, as a fraction of the wall's half depth.</summary>
        [Range(0f, 1f)] public float GatehouseDepthOvershoot = 0.3f;

        /// <summary>How far the flat top stands above one level, as a fraction of a level, so it does not z-fight the wall tops it overlaps.</summary>
        [Range(0f, 0.1f)] public float GatehouseTopLift = 0.02f;

        /// <summary>Width of each side pier as a fraction of the opening between the wall stacks.</summary>
        [Range(0.05f, 0.4f)] public float PierWidth = 0.2f;

        /// <summary>Height where the arch starts, as a fraction of one level.</summary>
        [Range(0.1f, 0.8f)] public float ArchSpringHeight = 0.4f;

        /// <summary>Height of the arch crown, as a fraction of one level; below the flat top at one level.</summary>
        [Range(0.3f, 0.95f)] public float ArchCrownHeight = 0.8f;

        /// <summary>Segments of the arch curve.</summary>
        [Range(4, 24)] public int ArchSegments = 10;

        /// <summary>Where the timber door stands in the passage, from -1 (back face) to 1 (front face) as a fraction of the block's half depth.</summary>
        [Range(-1f, 1f)] public float DoorPosition = -0.3f;

        /// <summary>Where the portcullis stands, in the same terms: near the front face, with a gap before the door.</summary>
        [Range(-1f, 1f)] public float PortcullisPosition = 0.7f;

        /// <summary>Iron of the portcullis (art bible 4.3 gate hardware, <c>#4A4744</c>).</summary>
        public Color PortcullisColor = CastleVisualStyle.Palette.Color("4A4744");

        /// <summary>Vertical iron bars across the portcullis.</summary>
        [Range(2, 12)] public int PortcullisUprights = 5;

        /// <summary>Horizontal iron bars across the portcullis.</summary>
        [Range(1, 8)] public int PortcullisCrossbars = 3;

        /// <summary>Thickness of every portcullis bar as a fraction of one level.</summary>
        [Range(0.01f, 0.2f)] public float PortcullisBarThickness = 0.05f;

        /// <summary>Stone of the plinths round the gatehouse towers' bases.</summary>
        public Color TowerFlareColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneShade);

        /// <summary>How far a tower's plinth stands out from the tower's own footprint, as a scale about the tower's point (1 is flush).</summary>
        [Range(1f, 1.6f)] public float TowerFlareScale = 1.18f;

        /// <summary>Height of the plinth as a fraction of one level.</summary>
        [Range(0.05f, 1f)] public float TowerFlareHeight = 0.25f;

        /// <summary>Height of a battered base's flare (story 019) as a fraction of one level; its foot reach is the <c>batter_width</c> datum.</summary>
        [Range(0.1f, 1f)] public float BatterFlareHeight = 0.5f;

        /// <summary>Story 044: how far below the flare height an authored flare's ledge ends, so the wall's middle groove above stays open (world units).</summary>
        [Range(0f, 0.1f)] public float BatterLedgeDrop = 0.03f;

        /// <summary>Crenels (story 020) on each exposed half side of a walkway point, so a full side shows twice as many.</summary>
        [Range(1, 4)] public int CrenelsPerHalfSide = 1;

        /// <summary>Length of a crenel along the wall, as a fraction of its share of the side; the rest is the gap.</summary>
        [Range(0.2f, 0.9f)] public float CrenelWidth = 0.5f;

        /// <summary>Thickness of a crenel from the outer to the inner face, as a fraction of the wall's half depth.</summary>
        [Range(0.1f, 0.6f)] public float CrenelDepth = 0.3f;

        /// <summary>Height of a crenel above the walkway, as a fraction of one level.</summary>
        [Range(0.05f, 0.6f)] public float CrenelHeight = 0.28f;

        /// <summary>How far a crenel stands back from the wall face, as a fraction of the wall's half depth.</summary>
        [Range(0f, 0.3f)] public float CrenelInset = 0.04f;

        /// <summary>How far a crenel reaches down into the wall, as a fraction of one level, so it has no gap under it on an authored top with a recess.</summary>
        [Range(0f, 0.3f)] public float CrenelSink = 0.1f;

        /// <summary>Stone of the derived stairs and of the frames round the tower doors (story 020).</summary>
        public Color AccessStoneColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneLit);

        /// <summary>Timber of the tower doors that open onto a walkway (story 020).</summary>
        public Color TowerDoorColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Timber);

        /// <summary>Width of a tower door, as a fraction of the tower face it stands in.</summary>
        [Range(0.1f, 0.8f)] public float TowerDoorWidth = 0.35f;

        /// <summary>Height of a tower door above the walkway, as a fraction of one level.</summary>
        [Range(0.2f, 0.9f)] public float TowerDoorHeight = 0.65f;

        /// <summary>Thickness of the stone round a tower door, as a fraction of one level.</summary>
        [Range(0.02f, 0.3f)] public float TowerDoorFrame = 0.14f;

        /// <summary>How far the frame stands out from the tower face, as a fraction of one level; the door itself stands out half as far.</summary>
        [Range(0.02f, 0.3f)] public float TowerDoorReach = 0.12f;

        /// <summary>Width of a stair, as a fraction of the shortest grid edge at its point. A stair of two or more flights puts them side by side in it.</summary>
        [Range(0.3f, 1f)] public float StairWidth = 0.8f;

        /// <summary>Steps of one flight; a flight climbs one level.</summary>
        [Range(2, 10)] public int StairSteps = 4;

        /// <summary>Length of the landing at each end of a flight, as a fraction of the stair's length.</summary>
        [Range(0.05f, 0.4f)] public float StairLanding = 0.2f;

        /// <summary>Depth of the masonry under a step or landing, as a fraction of one level, where the ground is not nearer.</summary>
        [Range(0.2f, 1f)] public float StairThickness = 1f;

        /// <summary>How far the top landing reaches into the wall, as a fraction of the stair's half length, so no gap shows on a skewed face.</summary>
        [Range(0f, 0.5f)] public float StairOverlap = 0.15f;

        /// <summary>How far the top landing stands above the walkway, as a fraction of one level, so it does not z-fight the wall top it overlaps.</summary>
        [Range(0f, 0.1f)] public float StairTopLift = 0.02f;

        /// <summary>Colour of the flat caps on the cut level of the cutaway view (story 025).</summary>
        public Color CutCapColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneLit);
    }

    /// <summary>
    /// Draws a <see cref="VertexCastleState"/> in the main game (story 034, <c>design/game-brief.md</c>): one child object
    /// per non-empty dual cell, built by <see cref="DualCellMeshBuilder"/> with one sub-mesh per distinct corner shape and
    /// colour present (tower, house, wall, keep), plus a gate marker on the ground quarters of gate points. Rebuilds only the
    /// cells named by <see cref="VertexCastleState.CellsChanged"/> and the cells re-tinted through
    /// <see cref="VertexCastleState.ShapesAffected"/>. A vertex's level 0 is drawn at its terrain ground level.
    /// Reachable walkways get crenels, and the towers and stairs that reach them their doors and steps (story 020).
    /// With <see cref="Cutaway"/> active (story 025) the cells above the cut level are hidden and those on it get flat caps.
    /// </summary>
    public sealed class DualCastleView : MonoBehaviour
    {
        [SerializeField] private DualCastleLook _look = new DualCastleLook();

        [SerializeField] private DualHouseRoofTuning _roofTuning = new DualHouseRoofTuning();

        [Tooltip("Authored wall modules (story 041); null draws every wall procedurally.")]
        [SerializeField] private DualWallModuleSet _wallModules;

        private sealed class CellObject
        {
            public GameObject Object;
            public MeshRenderer Renderer;
            public MeshFilter Filter;
            public Mesh Mesh;
            public CellInputs Inputs;
        }

        // Story 044: everything that decides a cell's mesh and materials and can change after Bind. A cell whose inputs are what they
        // were when it was drawn is not drawn again. Corners, border sides, ground heights and the look are fixed once bound.
        private struct CellInputs : IEquatable<CellInputs>
        {
            public DualCellMask Mask;
            public bool CutLevel;
            public int WallQuarters, AboveWalls, BelowWalls; // bit q: drawn with wall pieces, here and one level up and down
            public int GateQuarters;                         // bit q: empty ground quarter of a gate, which gets the marker slab
            public int Key0, Key1, Key2, Key3;               // material key (shape and colour) of each occupied quarter

            public int Key(int quarter) => quarter == 0 ? Key0 : quarter == 1 ? Key1 : quarter == 2 ? Key2 : Key3;

            public bool Equals(CellInputs other) =>
                Mask.Here == other.Mask.Here && Mask.Above == other.Mask.Above && Mask.Below == other.Mask.Below && CutLevel == other.CutLevel &&
                WallQuarters == other.WallQuarters && AboveWalls == other.AboveWalls && BelowWalls == other.BelowWalls &&
                GateQuarters == other.GateQuarters && Key0 == other.Key0 && Key1 == other.Key1 && Key2 == other.Key2 && Key3 == other.Key3;
        }

        private const int GateKey = -1;
        private const int PortcullisKey = -2;
        private const int FlareKey = -3;
        private const int CutCapKey = -4;
        private const int AccessStoneKey = -5;
        private const int TowerDoorKey = -6;

        // Story 017: the iron portcullis and flared tower bases of one gatehouse, drawn as a separate mesh around its point.
        private sealed class GatehouseObject
        {
            public GameObject Object;
            public Mesh Mesh;
        }

        private readonly Dictionary<int, GatehouseObject> _gatehouses = new Dictionary<int, GatehouseObject>();
        private readonly HashSet<int> _pendingGatehouses = new HashSet<int>();
        // Story 019: the sloped flare round the foot of each battered point, one small mesh per point in the point's own material.
        private readonly Dictionary<int, GatehouseObject> _batters = new Dictionary<int, GatehouseObject>();
        private readonly HashSet<int> _pendingBatters = new HashSet<int>();
        private readonly List<int> _batterNeighbours = new List<int>(); // story 044: scratch for the points round pending flares
        private readonly List<int> _batterTriangles = new List<int>();
        // Story 020: what the access rule adds at a point, one small mesh each: the crenels of a walkway and the tower doors that
        // open onto it, or the stair on a ground point.
        private readonly Dictionary<int, GatehouseObject> _accessObjects = new Dictionary<int, GatehouseObject>();
        private readonly HashSet<int> _pendingAccess = new HashSet<int>();
        private readonly List<int> _crenelTriangles = new List<int>();
        private readonly List<int> _towerDoorTriangles = new List<int>();
        private readonly List<int> _accessStoneTriangles = new List<int>();
        private readonly Vector3[] _prism = new Vector3[4];
        // Story 044: one normal per vertex of _decoVertices (zero for a procedural one, whose normal is recalculated), the cage the
        // next piece is fitted to, its height planes, and the plane positions it is built from (scratch, so an edit allocates nothing).
        private readonly List<Vector3> _decoNormals = new List<Vector3>();
        private readonly Vector2[] _cage = new Vector2[9];
        private readonly float[] _cageHeights = new float[3];
        private readonly float[] _spanX = new float[4], _spanZ = new float[3];
        private readonly bool[] _crenelled = new bool[4];
        private AccessMap _drawnAccess;
        private readonly List<Vector3> _decoVertices = new List<Vector3>();
        private readonly List<int> _ironTriangles = new List<int>();
        private readonly List<int> _flareTriangles = new List<int>();
        private readonly List<int> _blockTriangles = new List<int>();
        private readonly List<int> _doorTriangles = new List<int>();
        private readonly List<int> _gatehouseTopTriangles = new List<int>();
        private readonly List<Vector2> _footprint = new List<Vector2>();

        private readonly Dictionary<DualCellAddress, CellObject> _cells = new Dictionary<DualCellAddress, CellObject>();
        private readonly Dictionary<int, Material> _materials = new Dictionary<int, Material>();
        private readonly HashSet<DualCellAddress> _pending = new HashSet<DualCellAddress>();
        private readonly HashSet<int> _roofDirtyPoints = new HashSet<int>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int>[] _quarterTriangles =
            { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        private readonly List<int>[] _markerTriangleLists = new List<int>[4];
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector3> _meshNormals = new List<Vector3>();
        private readonly List<int> _markerTriangles = new List<int>();
        private readonly List<int> _markerLists = new List<int>();
        private readonly List<int> _capTriangles = new List<int>();
        private readonly List<int> _bucketKeys = new List<int>();
        private readonly List<List<int>> _bucketTriangles = new List<List<int>>();
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly float[] _ground = new float[4];
        private GridData _grid;
        private VertexCastleState _state;
        private Material _blockTemplate;
        private Material _keepMaterial;
        private float _levelHeight;
        private int _drawnCut = int.MaxValue;
        private DualHouseRoofView _houseRoofs;

        /// <summary>The cutaway view's state (story 025). View only: it never changes the castle.</summary>
        public CutawayState Cutaway { get; } = new CutawayState();

        /// <summary>The material of the cut level's flat caps; available once bound.</summary>
        public Material CutCapMaterial => MaterialFor(CutCapKey);

        /// <summary>The height of the roof surface above the top of a block that carries a roof (story 022); false when it carries none.</summary>
        public bool TryGetRoofRise(VertexAddress block, out float rise)
        {
            rise = 0f;
            return _houseRoofs != null && _houseRoofs.TryGetRise(block, out rise);
        }

        /// <summary>Elapsed time of the last pending-cell and roof redraw, for same-scene stroke comparisons.</summary>
        public double LastRedrawMilliseconds { get; private set; }

        /// <summary>
        /// Start following <paramref name="state"/> and draw what it already holds. The view becomes a child of
        /// <paramref name="gridTransform"/> with an identity transform, so meshes are in grid-local space like the ground.
        /// </summary>
        /// <param name="palette">Source of the keep material and the building material copied for tinted shapes.</param>
        public void Bind(GridData grid, VertexCastleState state, BlockPalette palette, float levelHeight,
            Transform gridTransform)
        {
            for (int i = 0; i < _markerTriangleLists.Length; i++) _markerTriangleLists[i] = _markerTriangles;
            _grid = grid;
            _state = state;
            _levelHeight = levelHeight;
            _keepMaterial = palette.Keep.Material;
            foreach (BlockDefinition definition in palette.Definitions)
                if (!definition.IsKeep) { _blockTemplate = definition.Material; break; }
            transform.SetParent(gridTransform, false);
            _houseRoofs = new DualHouseRoofView(grid, state, transform, _blockTemplate, _roofTuning, levelHeight);
            _state.ShapesAffected += OnShapesAffected;
            _state.CellsChanged += OnCellsChanged;
            Cutaway.Changed += OnCutawayChanged;
            _drawnCut = Cutaway.HiddenAbove;

            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks)
                foreach (int quad in _state.Topology.GetVertexQuads(block.Key.VertexIndex))
                    _pending.Add(new DualCellAddress(quad, block.Key.Level));
            foreach (VertexAddress column in _state.Columns)
                foreach (int quad in _state.Topology.GetVertexQuads(column.VertexIndex))
                    for (int level = column.Level - 1; level <= column.Level + 1; level++)
                        if (level >= 0) _pending.Add(new DualCellAddress(quad, level));
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks)
            {
                if (block.Key.Level == 0) _pendingBatters.Add(block.Key.VertexIndex);
                foreach (int neighbor in _state.Topology.GetVertexNeighbors(block.Key.VertexIndex))
                    _pendingGatehouses.Add(neighbor); // a gatehouse point is next to a wall point
            }
            AddPendingAccess();
            RebuildPending();
        }

        private void OnDestroy()
        {
            Cutaway.Changed -= OnCutawayChanged;
            if (_state != null)
            {
                _state.ShapesAffected -= OnShapesAffected;
                _state.CellsChanged -= OnCellsChanged;
            }
            foreach (CellObject cell in _cells.Values) Destroy(cell.Mesh);
            foreach (GatehouseObject gatehouse in _gatehouses.Values) Destroy(gatehouse.Mesh);
            foreach (GatehouseObject flare in _batters.Values) Destroy(flare.Mesh);
            foreach (GatehouseObject access in _accessObjects.Values) Destroy(access.Mesh);
            _houseRoofs?.Dispose();
            foreach (Material material in _materials.Values)
                if (material != _keepMaterial) Destroy(material); // the keep material is the palette's shared asset
        }

        // Re-tint: the cells around each vertex whose shape may have changed, at level 0 (gate markers) and at every
        // level that holds a block there. The cells of CellsChanged follow in the same batch.
        private void OnShapesAffected(IReadOnlyList<int> vertices)
        {
            foreach (int vertex in vertices)
            {
                _roofDirtyPoints.Add(vertex);
                _pendingGatehouses.Add(vertex);
                _pendingAccess.Add(vertex); // crenels and doors read their point's top and the neighbours at its level
                _pendingBatters.Add(vertex); // a flare reads its point's stack and the emptiness and gates of its neighbours
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    _pending.Add(new DualCellAddress(quad, 0));
                    for (int level = 1; level < _state.LevelCap; level++)
                    {
                        var solid = new VertexAddress(vertex, level);
                        if (_state.Contains(solid) || _state.IsColumn(solid)) // a pier's top piece reads the shape of the block above it
                            _pending.Add(new DualCellAddress(quad, level));
                    }
                }
            }
        }

        private void OnCellsChanged(IReadOnlyList<DualCellAddress> cells)
        {
            foreach (DualCellAddress address in cells)
            {
                _pending.Add(address);
                // A flare reads its neighbours' columns, and a column change names cells but no affected vertices (story 019).
                foreach (int corner in _grid.Quads[address.QuadIndex])
                {
                    _roofDirtyPoints.Add(corner);
                    if (address.Level == 0) _pendingBatters.Add(corner);
                    _pendingAccess.Add(corner); // crenels read their neighbours' columns
                }
            }
            // An edit at one end of a run can make all of it reachable or not: its crenels come or go together (story 020).
            if (_drawnAccess != _state.Access)
                foreach (AccessRun run in _state.Access.Runs)
                    foreach (int walkway in run.Walkways)
                        if (_drawnAccess.HasCrenels(walkway) != run.Reachable) _pendingAccess.Add(walkway);
            RebuildPending();
        }

        // Only the cells on the old and the new cut level change shape (they gain or lose their caps); the rest show or hide.
        private void OnCutawayChanged()
        {
            int cut = Cutaway.HiddenAbove;
            if (cut == _drawnCut) return;
            foreach (KeyValuePair<DualCellAddress, CellObject> cell in _cells)
            {
                int level = cell.Key.Level;
                cell.Value.Renderer.enabled = level <= cut;
                // The level under a cut level sees its wall-piece neighbour above change (story 043).
                if (level == cut || level == _drawnCut || level == cut - 1 || level == _drawnCut - 1) _pending.Add(cell.Key);
            }
            // A cell inside a solid mass has no faces and so no object until the cut gives it a cap: queue it from the castle.
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks) AddPendingCap(block.Key, cut);
            foreach (VertexAddress column in _state.Columns) AddPendingCap(column, cut);
            if (cut == 0 || _drawnCut == 0) // a gatehouse stands on level 0
                foreach (int vertex in _gatehouses.Keys) _pendingGatehouses.Add(vertex);
            AddPendingAccess();
            _drawnCut = cut;
            RebuildPending();
        }

        private void AddPendingCap(VertexAddress solid, int cut)
        {
            if (solid.Level != cut) return;
            foreach (int quad in _state.Topology.GetVertexQuads(solid.VertexIndex))
                _pending.Add(new DualCellAddress(quad, cut));
        }

        // Every point that crenels, a door or a stair can stand on.
        private void AddPendingAccess()
        {
            foreach (AccessRun run in _state.Access.Runs) _pendingAccess.UnionWith(run.Walkways);
            foreach (AccessStair stair in _state.Stairs) _pendingAccess.Add(stair.Point);
        }

        private void RebuildPending()
        {
            var redrawClock = System.Diagnostics.Stopwatch.StartNew();
            foreach (DualCellAddress address in _pending) Rebuild(address);
            _pending.Clear();
            // A point under a broken roof can turn into a Wall, but shows the roof and no crenels: both change together (story 022).
            int roofPoints = _roofDirtyPoints.Count;
            _houseRoofs?.UpdateRuins(_roofDirtyPoints);
            if (_roofDirtyPoints.Count != roofPoints) _pendingAccess.UnionWith(_roofDirtyPoints);
            foreach (int vertex in _pendingGatehouses) RefreshGatehouse(vertex);
            _pendingGatehouses.Clear();
            // Story 044: a flare piece also reads whether the points across its quads flare (a side runs on or ends), so they redraw too.
            DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
            if (details != null && details.HasFlares)
            {
                _batterNeighbours.Clear();
                foreach (int vertex in _pendingBatters)
                    foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                        _batterNeighbours.AddRange(_grid.Quads[quad]);
                _pendingBatters.UnionWith(_batterNeighbours);
            }
            foreach (int vertex in _pendingBatters) RefreshBatter(vertex);
            _pendingBatters.Clear();
            foreach (int vertex in _pendingAccess) RefreshAccess(vertex);
            _pendingAccess.Clear();
            _houseRoofs?.Rebuild(Cutaway.HiddenAbove, _roofDirtyPoints);
            _roofDirtyPoints.Clear();
            _drawnAccess = _state.Access;
            redrawClock.Stop();
            LastRedrawMilliseconds = redrawClock.Elapsed.TotalMilliseconds;
        }

        // Draws, updates or removes what the access rule adds at a point (story 020). The cutaway hides crenels from their own
        // level down, as it does everything above the caps of the cut level; a door goes with the tower block it stands in, and
        // a stair ends at the cut.
        private void RefreshAccess(int vertex)
        {
            _decoVertices.Clear();
            _decoNormals.Clear();
            _crenelTriangles.Clear();
            _towerDoorTriangles.Clear();
            _accessStoneTriangles.Clear();
            int crenelKey = 0;
            if (_state.TryGetStair(vertex, out AccessStair stair)) AddStair(stair);
            else if (_state.Access.TryGetRun(vertex, out AccessRun run))
            {
                var top = new VertexAddress(vertex, run.Level);
                _state.TryGetBlock(top, out BlockRecord record);
                crenelKey = ((int)DrawnShape(top) << 8) | record.ColorIndex;
                if (run.Reachable && run.Level < Cutaway.HiddenAbove &&
                    (_houseRoofs == null || !_houseRoofs.IsUnderRuin(vertex, run.Level))) AddCrenels(top);
                foreach (AccessDoor door in run.Doors)
                    if (door.Walkway == vertex) AddTowerDoor(door, run.Level);
            }

            _accessObjects.TryGetValue(vertex, out GatehouseObject access);
            if (_decoVertices.Count == 0)
            {
                if (access == null) return;
                Destroy(access.Object);
                Destroy(access.Mesh);
                _accessObjects.Remove(vertex);
                return;
            }
            if (access == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                access = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Wall-walk access" } };
                child.AddComponent<MeshFilter>().sharedMesh = access.Mesh;
                child.AddComponent<MeshRenderer>();
                _accessObjects.Add(vertex, access);
            }
            access.Object.name = "Wall-walk access " + vertex;
            access.Mesh.Clear();
            access.Mesh.SetVertices(_decoVertices);
            access.Mesh.subMeshCount = 3;
            access.Mesh.SetTriangles(_crenelTriangles, 0, false);
            access.Mesh.SetTriangles(_towerDoorTriangles, 1, false);
            access.Mesh.SetTriangles(_accessStoneTriangles, 2, false);
            SetNormals(access.Mesh, _decoVertices.Count, _decoNormals);
            access.Mesh.RecalculateBounds();
            access.Object.GetComponent<MeshRenderer>().sharedMaterials =
                new[] { MaterialFor(crenelKey), MaterialFor(TowerDoorKey), MaterialFor(AccessStoneKey) };
        }

        // Crenels along each exposed edge of a walkway: the half-midlines toward a neighbour with nothing solid at that level,
        // and the grid border. Built per quad in unit coordinates, so they follow the wall faces on skewed quads.
        // The four sides of the point's quarter, in order round it: the border side from the point to the next edge midpoint, the side
        // toward the next neighbour from there to the quad centre, the one toward the previous neighbour, and the other border side.
        private void AddCrenels(VertexAddress top)
        {
            float y = _state.GroundLevel(top.VertexIndex) * _grid.TerrainLevelHeight + (top.Level + 1) * _levelHeight;
            foreach (int quad in _state.Topology.GetVertexQuads(top.VertexIndex))
            {
                int[] corners = _grid.Quads[quad];
                int corner = Array.IndexOf(corners, top.VertexIndex), next = (corner + 1) % 4, previous = (corner + 3) % 4;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                Vector2 point = QuadMath.UnitCorner(corner);
                Vector2 midNext = QuadMath.UnitEdgeMidpoint(corner), midPrevious = QuadMath.UnitEdgeMidpoint(previous);
                _crenelled[0] = _state.Topology.GetNeighbor(quad, corner) < 0;
                _crenelled[1] = IsCrenelled(top, corners[next]);
                _crenelled[2] = IsCrenelled(top, corners[previous]);
                _crenelled[3] = _state.Topology.GetNeighbor(quad, previous) < 0;
                DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
                if (details != null && details.HasCrenels)
                {
                    AddCrenelPieces(details, point, midNext - point, midPrevious - point, y);
                    continue;
                }
                if (_crenelled[1]) AddCrenelLine(midNext, QuadMath.UnitCentre, point - midNext, y);
                if (_crenelled[2]) AddCrenelLine(midPrevious, QuadMath.UnitCentre, point - midPrevious, y);
                if (_crenelled[0]) AddCrenelLine(point, midNext, midPrevious - point, y);
                if (_crenelled[3]) AddCrenelLine(point, midPrevious, midNext - point, y);
            }
        }

        // Story 044: the crenels of one quarter from authored pieces, where AddCrenelLine would put its boxes. Where two sides with
        // crenels meet, one corner piece takes the place of the two boxes that would overlap there, and reaches as far along both sides
        // as they did. `toNext` and `toPrevious` are the quarter's edges from its point, in unit coordinates of the quad in _corners.
        private void AddCrenelPieces(DualWallDetailSet details, Vector2 point, Vector2 toNext, Vector2 toPrevious, float y)
        {
            int count = _look.CrenelsPerHalfSide;
            float outer = _look.CrenelInset, inner = _look.CrenelInset + _look.CrenelDepth;
            _cageHeights[0] = y - _look.CrenelSink * _levelHeight;
            _cageHeights[1] = y + _look.CrenelHeight * _levelHeight;
            for (int side = 0; side < 4; side++)
            {
                if (!_crenelled[side]) continue;
                bool cornerBefore = _crenelled[(side + 3) % 4], cornerAfter = _crenelled[(side + 1) % 4];
                // Corner `side` is where this side starts. Both directions lead away from it along its two sides.
                Vector2 corner = QuarterCorner(side), along = QuarterCorner(side + 1) - corner, across = QuarterCorner(side + 3) - corner;

                // A piece on `planes` x planes (_spanX) and as many z planes (_spanZ).
                void Piece(WallDetail detail, int planes)
                {
                    for (int row = 0; row < planes; row++)
                        for (int column = 0; column < planes; column++)
                        {
                            Vector2 local = corner + along * _spanX[column] + across * _spanZ[row];
                            _cage[column + row * planes] = QuadMath.Bilinear(_corners, point + toNext * local.x + toPrevious * local.y);
                        }
                    details.GetPiece(detail).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _crenelTriangles);
                }

                float From(int i) => (i + 0.5f - _look.CrenelWidth * 0.5f) / count;
                float To(int i) => (i + 0.5f + _look.CrenelWidth * 0.5f) / count;
                _spanZ[0] = outer;
                _spanZ[1] = inner;
                for (int i = cornerBefore ? 1 : 0; i < (cornerAfter ? count - 1 : count); i++)
                {
                    _spanX[0] = From(i);
                    _spanX[1] = To(i);
                    Piece(WallDetail.Crenel, 2);
                }
                if (!cornerBefore) continue;

                // A side with a corner at both ends and a single crenel (a wall that ends on the grid border) has no room for two legs:
                // its corners get none along it, so each is the other side's crenel carried on to the corner.
                bool legAlong = count > 1 || !cornerAfter, legAcross = count > 1 || !_crenelled[(side + 2) % 4];
                float end = To(0);
                _spanX[0] = outer;
                if (legAlong && legAcross)
                {
                    _spanX[1] = _spanZ[1] = inner;
                    _spanX[2] = _spanZ[2] = end;
                    Piece(WallDetail.CrenelCorner, 3);
                }
                else
                {
                    _spanX[1] = legAlong ? end : inner;
                    _spanZ[1] = legAcross ? end : inner;
                    Piece(WallDetail.Crenel, 2);
                }
            }
        }

        // The corners of a quarter in order round it, with the point at the origin, the next edge midpoint at x = 1 and the previous one at y = 1.
        private static Vector2 QuarterCorner(int index) => QuadMath.UnitCorner(index % 4);

        // Nothing solid stands beside the walkway there, and no stair lands on that side. A gatehouse is not a block, but its
        // flat top carries the walkway on over the passage.
        private bool IsCrenelled(VertexAddress top, int neighbor)
        {
            var beside = new VertexAddress(neighbor, top.Level);
            return !_state.Contains(beside) && !_state.IsColumn(beside) &&
                !_state.IsStairLanding(top.VertexIndex, neighbor) && _state.Classify(beside) != CellShape.Gatehouse;
        }

        // Evenly spaced crenels on the line from `start` to `end`; `inward` reaches from the line across the wall's half depth
        // (all in unit coordinates of the quad held in _corners). `y` is the height of the walkway.
        private void AddCrenelLine(Vector2 start, Vector2 end, Vector2 inward, float y)
        {
            int count = _look.CrenelsPerHalfSide;
            Vector2 outer = inward * _look.CrenelInset, inner = inward * (_look.CrenelInset + _look.CrenelDepth);
            float bottom = y - _look.CrenelSink * _levelHeight, height = (_look.CrenelSink + _look.CrenelHeight) * _levelHeight;
            for (int i = 0; i < count; i++)
            {
                Vector2 from = Vector2.Lerp(start, end, (i + 0.5f - _look.CrenelWidth * 0.5f) / count);
                Vector2 to = Vector2.Lerp(start, end, (i + 0.5f + _look.CrenelWidth * 0.5f) / count);
                _prism[0] = BatterPoint(from + outer, bottom);
                _prism[1] = BatterPoint(to + outer, bottom);
                _prism[2] = BatterPoint(to + inner, bottom);
                _prism[3] = BatterPoint(from + inner, bottom);
                Vector3 centre = (_prism[0] + _prism[1] + _prism[2] + _prism[3]) * 0.25f, up = Vector3.up * height;
                for (int side = 0; side < 4; side++)
                {
                    Vector3 a = _prism[side], b = _prism[(side + 1) % 4];
                    AddQuad(_crenelTriangles, a, b, b + up, a + up, (a + b) * 0.5f - centre);
                }
                AddQuad(_crenelTriangles, _prism[0] + up, _prism[1] + up, _prism[2] + up, _prism[3] + up, Vector3.up);
            }
        }

        // A timber door in a stone frame on the tower face toward the walkway, standing on the walkway. On a terrace step the
        // tower can end level with the walkway: then there is no face to stand in and nothing is drawn.
        private void AddTowerDoor(AccessDoor door, int level)
        {
            int floor = _state.GroundLevel(door.Walkway) + level + 1;
            var block = new VertexAddress(door.Tower, floor - _state.GroundLevel(door.Tower));
            if (!_state.Contains(block) || block.Level > Cutaway.HiddenAbove) return;

            // The face runs through the middle of the edge to the centre of the quad on each side of it (one on the grid border).
            Vector2 tower = _grid.Vertices[door.Tower], walkway = _grid.Vertices[door.Walkway], middle = (tower + walkway) * 0.5f;
            Vector2 firstEnd = middle, lastEnd = middle;
            int sides = 0;
            foreach (int quad in _state.Topology.GetVertexQuads(door.Tower))
            {
                int[] corners = _grid.Quads[quad];
                if (Array.IndexOf(corners, door.Walkway) < 0) continue;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                if (sides++ == 0) firstEnd = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
                else lastEnd = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
            }
            if (sides == 1) middle = (firstEnd + lastEnd) * 0.5f;
            Vector2 face = lastEnd - firstEnd, along = face.normalized;
            Vector3 u = new Vector3(along.x, 0f, along.y), n = new Vector3(-along.y, 0f, along.x);
            float half = face.magnitude * _look.TowerDoorWidth * 0.5f, height = _look.TowerDoorHeight * _levelHeight;
            float frame = _look.TowerDoorFrame * _levelHeight, reach = _look.TowerDoorReach * _levelHeight;
            var sill = new Vector3(middle.x, _state.GroundLevel(door.Walkway) * _grid.TerrainLevelHeight + (level + 1) * _levelHeight, middle.y);
            DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
            if (details != null && details.HasDoors)
            {
                // Story 044: the frame and the door stand straight along the chord, as the boxes do. The face bends at the edge midpoint,
                // so both reach as far behind and in front of the chord through `middle` as the face strays from it under the frame.
                Vector2 normal = new Vector2(-along.y, along.x);
                if (Vector2.Dot(normal, walkway - tower) < 0f) normal = -normal;
                float FaceOffset(float at) => Vector2.Dot((at < 0f ? middle - firstEnd : lastEnd - middle).normalized * at, normal);
                float behind = Mathf.Min(0f, Mathf.Min(FaceOffset(-half - frame), FaceOffset(half + frame)));
                float ahead = Mathf.Max(0f, Mathf.Max(FaceOffset(-half - frame), FaceOffset(half + frame)));
                _spanX[0] = -half - frame;
                _spanX[1] = -half;
                _spanX[2] = half;
                _spanX[3] = half + frame;
                StraightCage(middle, along, normal, behind - reach, ahead + reach);
                _cageHeights[0] = sill.y;
                _cageHeights[1] = sill.y + height;
                _cageHeights[2] = sill.y + height + frame;
                details.GetPiece(WallDetail.DoorFrame).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _accessStoneTriangles);
                for (int plane = 0; plane < 4; plane++) _spanX[plane] = half * (2f * plane / 3f - 1f); // the door's planks, equally wide
                StraightCage(middle, along, normal, behind - reach * 0.5f, ahead + reach * 0.5f);
                details.GetPiece(WallDetail.Door).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _towerDoorTriangles);
                return;
            }
            Vector3 up = Vector3.up * (height * 0.5f);
            AddBox(_towerDoorTriangles, sill + up, u * half, up, n * (reach * 0.5f));
            for (int side = -1; side <= 1; side += 2)
                AddBox(_accessStoneTriangles, sill + up + u * (side * (half + frame * 0.5f)), u * (frame * 0.5f), up, n * reach);
            AddBox(_accessStoneTriangles, sill + Vector3.up * (height + frame * 0.5f), u * (half + frame),
                Vector3.up * (frame * 0.5f), n * reach);
        }

        // Story 044: a straight door piece's cage. x plane i stands _spanX[i] along `along` from `middle`; z plane 0 lies `back` along
        // `normal` (toward the walkway; negative: into the tower) and z plane 1 at `front`.
        private void StraightCage(Vector2 middle, Vector2 along, Vector2 normal, float back, float front)
        {
            for (int x = 0; x < 4; x++)
            {
                Vector2 at = middle + along * _spanX[x];
                _cage[x] = at + normal * back;
                _cage[x + 4] = at + normal * front;
            }
        }

        // A stair on its ground point, against the face of the wall point it climbs to: one flight per level between a landing
        // at the wall and one at the far side. Flights turn back on each other in two lanes, so any height fits on one point; a
        // single flight takes the full width. The last flight always climbs toward the wall.
        private void AddStair(AccessStair stair)
        {
            Vector2 point = _grid.Vertices[stair.Point], toWall = (_grid.Vertices[stair.Wall] - point) * 0.5f;
            float half = toWall.magnitude, shortest = float.PositiveInfinity;
            foreach (int next in _state.Topology.GetVertexNeighbors(stair.Point))
                shortest = Mathf.Min(shortest, Vector2.Distance(point, _grid.Vertices[next]));
            float width = shortest * 0.5f * _look.StairWidth, flightEnd = half * (1f - 2f * _look.StairLanding);
            Vector3 u = new Vector3(toWall.x, 0f, toWall.y) / half, n = new Vector3(-u.z, 0f, u.x);
            var foot = new Vector3(point.x, _state.GroundLevel(stair.Point) * _grid.TerrainLevelHeight, point.y);
            float cut = Cutaway.HiddenAbove == int.MaxValue ? float.PositiveInfinity : (Cutaway.HiddenAbove + 1) * _levelHeight;
            DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
            bool pieces = details != null && details.HasStairs;

            // A block of masonry from `from` to `to` along the stair and `left` to `right` across it, its top at height `top`: a step
            // or landing piece (story 044) whose front is at `from`, or a box where the cutaway slices it.
            void Block(WallDetail kind, float from, float to, float left, float right, float top)
            {
                float bottom = Mathf.Max(0f, top - _look.StairThickness * _levelHeight);
                if (bottom >= cut) return;
                if (pieces && top <= cut)
                {
                    for (int x = 0; x < 2; x++)
                        for (int z = 0; z < 2; z++)
                        {
                            Vector3 at = foot + u * (x == 0 ? from : to) + n * (z == 0 ? left : right);
                            _cage[x + z * 2] = new Vector2(at.x, at.z);
                        }
                    _cageHeights[0] = foot.y + bottom;
                    _cageHeights[1] = foot.y + top;
                    details.GetPiece(kind).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _accessStoneTriangles);
                    return;
                }
                top = Mathf.Min(top, cut);
                AddBox(_accessStoneTriangles, foot + u * ((from + to) * 0.5f) + n * ((left + right) * 0.5f) +
                    Vector3.up * ((bottom + top) * 0.5f), u * (Mathf.Abs(to - from) * 0.5f), Vector3.up * ((top - bottom) * 0.5f),
                    n * ((right - left) * 0.5f));
            }

            for (int flight = 0; flight < stair.Rise; flight++)
            {
                bool last = flight == stair.Rise - 1;
                float direction = (stair.Rise - 1 - flight) % 2 == 0 ? 1f : -1f;
                float left = stair.Rise > 1 && flight % 2 == 1 ? 0f : -width, right = stair.Rise > 1 && flight % 2 == 0 ? 0f : width;
                for (int step = 0; step < _look.StairSteps; step++)
                    Block(WallDetail.Step, direction * Mathf.Lerp(-flightEnd, flightEnd, (float)step / _look.StairSteps),
                        direction * Mathf.Lerp(-flightEnd, flightEnd, (step + 1f) / _look.StairSteps), left, right,
                        (flight + (step + 1f) / (_look.StairSteps + 1f)) * _levelHeight);
                Block(WallDetail.Landing, direction * flightEnd, direction * half * (last ? 1f + _look.StairOverlap : 1f), -width, width,
                    (flight + 1f + (last ? _look.StairTopLift : 0f)) * _levelHeight);
            }
        }

        // Story 044: the flare sides of `vertex` in the quad with `corners`: whether it flares toward its next and previous corner, and
        // whether each of those sides runs on at the quad centre (into its outer corner, or into the flare of the point beside it).
        private void FlareSides(int vertex, int[] corners, BatterSettings batter, out bool toNext, out bool toPrevious, out bool nextRunsOn,
            out bool previousRunsOn)
        {
            int corner = Array.IndexOf(corners, vertex);
            int next = corners[(corner + 1) % 4], previous = corners[(corner + 3) % 4], opposite = corners[(corner + 2) % 4];
            toNext = BatterRule.FlaresToward(_state, vertex, next, batter);
            toPrevious = BatterRule.FlaresToward(_state, vertex, previous, batter);
            nextRunsOn = toNext && (toPrevious || BatterRule.FlaresToward(_state, previous, opposite, batter) ||
                BatterRule.FlaresToward(_state, opposite, next, batter));
            previousRunsOn = toPrevious && (toNext || BatterRule.FlaresToward(_state, next, opposite, batter) ||
                BatterRule.FlaresToward(_state, opposite, previous, batter));
        }

        // Draws, updates or removes the flare of the ground point (story 019). Each exposed level-0 side of a battered point
        // slopes from the wall face at the top of the flare down to a foot reaching `batter_width` into the empty quarter.
        // Built per quad in unit coordinates: the sides are the half-midlines from an edge midpoint to the quad centre, and a
        // side's foot is that line moved along the shared grid edge toward the empty neighbour. Two quads sharing an edge give
        // the same foot on it, so flares join along a run; where a side ends against something else it is closed by a small
        // end face (hidden inside any flare or wall that continues), an outer corner by a corner cone.
        private void RefreshBatter(int vertex)
        {
            _batters.TryGetValue(vertex, out GatehouseObject flare);
            _decoVertices.Clear();
            _decoNormals.Clear();
            _batterTriangles.Clear();
            if (_state.IsBattered(vertex))
            {
                BatterSettings batter = _state.Batter;
                float groundY = _state.GroundLevel(vertex) * _grid.TerrainLevelHeight;
                float height = _look.BatterFlareHeight * _levelHeight;
                float reach = batter.Width * 0.5f; // the empty quarter is half a quad wide in unit coordinates
                // Story 044: a wall's flare from pieces; a tower keeps the procedural flare until towers are modelled.
                DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
                bool pieces = details != null && details.HasFlares && _state.Classify(new VertexAddress(vertex, 0)) != CellShape.Tower;
                _cageHeights[0] = groundY;
                _cageHeights[1] = groundY + height - _look.BatterLedgeDrop;
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    int[] corners = _grid.Quads[quad];
                    int corner = Array.IndexOf(corners, vertex), next = (corner + 1) % 4, previous = (corner + 3) % 4;
                    for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                    FlareSides(vertex, corners, batter, out bool toNext, out bool toPrevious, out bool nextRunsOn, out bool previousRunsOn);
                    Vector2 stepNext = (QuadMath.UnitCorner(next) - QuadMath.UnitCorner(corner)) * reach;
                    Vector2 stepPrevious = (QuadMath.UnitCorner(previous) - QuadMath.UnitCorner(corner)) * reach;
                    if (pieces)
                    {
                        // A side runs on at the quad centre into the outer corner, or straight on into the other point's flare; at an inner
                        // corner it ends inside the flare across it.
                        if (toNext)
                            AddFlareSide(details, QuadMath.UnitEdgeMidpoint(corner), stepNext, _state.Topology.GetNeighbor(quad, corner) < 0, nextRunsOn);
                        if (toPrevious)
                            AddFlareSide(details, QuadMath.UnitEdgeMidpoint(previous), stepPrevious, _state.Topology.GetNeighbor(quad, previous) < 0, previousRunsOn);
                        if (!toNext || !toPrevious) continue;
                        _cage[0] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
                        _cage[1] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre + stepNext);
                        _cage[2] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre + stepPrevious);
                        _cage[3] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre + stepNext + stepPrevious);
                        details.GetPiece(WallDetail.FlareCorner).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _batterTriangles);
                        continue;
                    }
                    if (toNext)
                        AddBatterSide(QuadMath.UnitEdgeMidpoint(corner), stepNext, groundY, height,
                            _state.Topology.GetNeighbor(quad, corner) < 0);
                    if (toPrevious)
                        AddBatterSide(QuadMath.UnitEdgeMidpoint(previous), stepPrevious, groundY, height,
                            _state.Topology.GetNeighbor(quad, previous) < 0);
                    if (!toNext || !toPrevious) continue;
                    // An outer corner: both sides slope away from the point's corner, so a cone closes the gap between them.
                    Vector3 apex = BatterPoint(QuadMath.UnitCentre, groundY + height);
                    Vector3 footNext = BatterPoint(QuadMath.UnitCentre + stepNext, groundY);
                    Vector3 footPrevious = BatterPoint(QuadMath.UnitCentre + stepPrevious, groundY);
                    Vector3 tip = BatterPoint(QuadMath.UnitCentre + stepNext + stepPrevious, groundY);
                    Vector3 outward = tip - BatterPoint(QuadMath.UnitCentre, groundY) + Vector3.up;
                    AddQuad(_batterTriangles, apex, footNext, tip, tip, outward);
                    AddQuad(_batterTriangles, apex, tip, footPrevious, footPrevious, outward);
                }
            }

            if (_decoVertices.Count == 0)
            {
                if (flare == null) return;
                Destroy(flare.Object);
                Destroy(flare.Mesh);
                _batters.Remove(vertex);
                return;
            }
            if (flare == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                flare = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Battered base" } };
                child.AddComponent<MeshFilter>().sharedMesh = flare.Mesh;
                child.AddComponent<MeshRenderer>();
                _batters.Add(vertex, flare);
            }
            flare.Object.name = "Battered base " + vertex;
            flare.Mesh.Clear();
            flare.Mesh.SetVertices(_decoVertices);
            flare.Mesh.subMeshCount = 1;
            flare.Mesh.SetTriangles(_batterTriangles, 0, false);
            flare.Mesh.RecalculateNormals();
            flare.Mesh.RecalculateBounds();
            var ground = new VertexAddress(vertex, 0);
            _state.TryGetBlock(ground, out BlockRecord record);
            flare.Object.GetComponent<MeshRenderer>().sharedMaterial =
                MaterialFor(((int)_state.Classify(ground) << 8) | record.ColorIndex);
        }

        // One flared side: the half-midline from edge midpoint `mid` to the quad centre (the wall face, at the top of the
        // flare), and the slope down to the same line moved by `step` (in unit coordinates) at ground height `groundY`.
        // The end at the centre is always closed; the end on the edge midpoint only on the grid border (elsewhere the
        // quad across the edge draws the same side, so the flare runs on).
        private void AddBatterSide(Vector2 mid, Vector2 step, float groundY, float height, bool closeMidEnd)
        {
            float top = groundY + height;
            Vector3 midTop = BatterPoint(mid, top), centreTop = BatterPoint(QuadMath.UnitCentre, top);
            Vector3 midBase = BatterPoint(mid, groundY), centreBase = BatterPoint(QuadMath.UnitCentre, groundY);
            Vector3 midFoot = BatterPoint(mid + step, groundY), centreFoot = BatterPoint(QuadMath.UnitCentre + step, groundY);
            AddQuad(_batterTriangles, midTop, centreTop, centreFoot, midFoot, midFoot - midBase + Vector3.up);
            // The end faces are triangles (a quad with its last point repeated), facing along the wall away from the slope.
            AddQuad(_batterTriangles, centreBase, centreTop, centreFoot, centreFoot, centreBase - midBase);
            if (closeMidEnd) AddQuad(_batterTriangles, midBase, midTop, midFoot, midFoot, midBase - centreBase);
        }

        // Story 044: one flared side from pieces, on the half-midline from `mid` to the quad centre, its foot moved by `step` (unit
        // coordinates of the quad in _corners), heights in _cageHeights. Where it does not run on at the centre, the end piece finishes
        // it there; where it runs on there but meets the grid border, the end piece is turned round to finish it at the border instead.
        private void AddFlareSide(DualWallDetailSet details, Vector2 mid, Vector2 step, bool border, bool runsOn)
        {
            bool finishAtBorder = runsOn && border;
            Vector2 from = finishAtBorder ? QuadMath.UnitCentre : mid, to = finishAtBorder ? mid : QuadMath.UnitCentre;
            _cage[0] = QuadMath.Bilinear(_corners, from);
            _cage[1] = QuadMath.Bilinear(_corners, to);
            _cage[2] = QuadMath.Bilinear(_corners, from + step);
            _cage[3] = QuadMath.Bilinear(_corners, to + step);
            details.GetPiece(runsOn && !border ? WallDetail.FlareSide : WallDetail.FlareEnd)
                .Append(_cage, _cageHeights, _decoVertices, _decoNormals, _batterTriangles);
        }

        // A unit-square position of the quad held in _corners, at height y.
        private Vector3 BatterPoint(Vector2 unit, float y)
        {
            Vector2 flat = QuadMath.Bilinear(_corners, unit);
            return new Vector3(flat.x, y, flat.y);
        }

        // Draws or removes the iron portcullis and the flared tower bases of the gatehouse at a point (story 017).
        private void RefreshGatehouse(int vertex)
        {
            bool isGatehouse = VertexClassifier.TryGetGatehouse(_state, new VertexAddress(vertex, 0), out int wallA,
                out int wallB, out int towerA, out int towerB);
            _gatehouses.TryGetValue(vertex, out GatehouseObject deco);
            if (!isGatehouse)
            {
                if (deco == null) return;
                Destroy(deco.Object);
                Destroy(deco.Mesh);
                _gatehouses.Remove(vertex);
                return;
            }

            _decoVertices.Clear();
            _decoNormals.Clear();
            _ironTriangles.Clear();
            _flareTriangles.Clear();
            _blockTriangles.Clear();
            _doorTriangles.Clear();
            _gatehouseTopTriangles.Clear();
            Vector2 gate = _grid.Vertices[vertex];
            float groundY = _state.GroundLevel(vertex) * _grid.TerrainLevelHeight;
            // The opening: from the middle of the gate-to-wall edge on one side to the same on the other.
            Vector2 start = (gate + _grid.Vertices[wallA]) * 0.5f, end = (gate + _grid.Vertices[wallB]) * 0.5f;
            Vector2 along = (end - start).normalized;
            Vector2 outward = new Vector2(-along.y, along.x);
            if (Vector2.Dot(outward, gate - _grid.Vertices[_state.KeepVertex.VertexIndex]) < 0f) outward = -outward;
            Vector3 u3 = new Vector3(along.x, 0f, along.y), n3 = new Vector3(outward.x, 0f, outward.y);
            Vector2 centre = (start + end) * 0.5f;

            // The walls' real depth is about one grid edge at the gate (their faces sit half an edge either side of the point).
            float edge = 0f;
            int[] around = _state.Topology.GetVertexNeighbors(vertex);
            foreach (int next in around) edge += Vector2.Distance(gate, _grid.Vertices[next]);
            edge /= around.Length;
            float depth = edge * 0.5f * (1f + _look.GatehouseDepthOvershoot);
            float width = (end - start).magnitude, pier = width * _look.PierWidth;
            float reach = width * 0.5f + pier * 0.5f;          // half span of the block, reaching into the wall stacks
            float r = width * 0.5f - pier;                     // half width of the arch opening
            float top = _levelHeight * (1f + _look.GatehouseTopLift), spring = _look.ArchSpringHeight * _levelHeight;
            float rise = _look.ArchCrownHeight * _levelHeight - spring, bar = _look.PortcullisBarThickness * _levelHeight;
            int segments = _look.ArchSegments;

            Vector3 P(float s, float d, float y) =>
                new Vector3(centre.x + along.x * s + outward.x * d, groundY + y, centre.y + along.y * s + outward.y * d);

            // The two piers: front face, back face and the jamb facing the passage.
            for (int side = -1; side <= 1; side += 2)
            {
                float inner = side * r, outer = side * reach;
                AddQuad(_blockTriangles, P(inner, depth, 0f), P(outer, depth, 0f), P(outer, depth, top), P(inner, depth, top), n3);
                AddQuad(_blockTriangles, P(inner, -depth, 0f), P(outer, -depth, 0f), P(outer, -depth, top), P(inner, -depth, top), -n3);
                AddQuad(_blockTriangles, P(inner, -depth, 0f), P(inner, depth, 0f), P(inner, depth, spring), P(inner, -depth, spring), -side * u3);
                AddQuad(_blockTriangles, P(outer, -depth, 0f), P(outer, depth, 0f), P(outer, depth, top), P(outer, -depth, top), side * u3);
            }
            // The segmented arch: front and back face up to the flat top, the underside, and the door filling the opening.
            float doorDepth = depth * _look.DoorPosition;
            AddQuad(_doorTriangles, P(-r, doorDepth, 0f), P(r, doorDepth, 0f), P(r, doorDepth, spring), P(-r, doorDepth, spring), n3);
            AddQuad(_doorTriangles, P(-r, doorDepth, 0f), P(r, doorDepth, 0f), P(r, doorDepth, spring), P(-r, doorDepth, spring), -n3);
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments;
                float x0 = -r * Mathf.Cos(a0), y0 = spring + rise * Mathf.Sin(a0);
                float x1 = -r * Mathf.Cos(a1), y1 = spring + rise * Mathf.Sin(a1);
                AddQuad(_blockTriangles, P(x0, depth, y0), P(x1, depth, y1), P(x1, depth, top), P(x0, depth, top), n3);
                AddQuad(_blockTriangles, P(x0, -depth, y0), P(x1, -depth, y1), P(x1, -depth, top), P(x0, -depth, top), -n3);
                AddQuad(_blockTriangles, P(x0, -depth, y0), P(x1, -depth, y1), P(x1, depth, y1), P(x0, depth, y0),
                    u3 * (-(x0 + x1) * 0.5f) + Vector3.up * (spring - (y0 + y1) * 0.5f));
                AddQuad(_doorTriangles, P(x0, doorDepth, spring), P(x1, doorDepth, spring), P(x1, doorDepth, y1), P(x0, doorDepth, y0), n3);
                AddQuad(_doorTriangles, P(x0, doorDepth, spring), P(x1, doorDepth, spring), P(x1, doorDepth, y1), P(x0, doorDepth, y0), -n3);
            }
            AddQuad(_gatehouseTopTriangles, P(-reach, -depth, top), P(reach, -depth, top), P(reach, depth, top), P(-reach, depth, top), Vector3.up);

            // The portcullis stands in the outer mouth, clear of the arch and of the door behind it: its bars stop at the arch.
            float portcullis = depth * _look.PortcullisPosition;
            for (int i = 0; i < _look.PortcullisUprights; i++)
            {
                float x = ((i + 0.5f) / _look.PortcullisUprights - 0.5f) * 2f * r;
                float barTop = spring + rise * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (r * r))) - bar * 0.5f;
                AddBox(_ironTriangles, P(x, portcullis, barTop * 0.5f), u3 * (bar * 0.5f), Vector3.up * (barTop * 0.5f), n3 * (bar * 0.5f));
            }
            for (int j = 1; j <= _look.PortcullisCrossbars; j++)
            {
                float y = (spring + rise * 0.6f) * j / _look.PortcullisCrossbars;
                float fraction = y <= spring ? 0f : (y - spring) / rise;
                float half = r * Mathf.Sqrt(Mathf.Max(0f, 1f - fraction * fraction));
                AddBox(_ironTriangles, P(0f, portcullis, y), u3 * half, Vector3.up * (bar * 0.5f), n3 * (bar * 0.5f));
            }

            // Story 019: a battered tower shows its own flare (RefreshBatter) instead of the plinth.
            if (!_state.IsBattered(towerA)) AddPlinth(towerA, _state.GroundLevel(towerA) * _grid.TerrainLevelHeight);
            if (!_state.IsBattered(towerB)) AddPlinth(towerB, _state.GroundLevel(towerB) * _grid.TerrainLevelHeight);

            if (deco == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                deco = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Gatehouse" } };
                child.AddComponent<MeshFilter>().sharedMesh = deco.Mesh;
                child.AddComponent<MeshRenderer>();
                _gatehouses.Add(vertex, deco);
            }
            deco.Object.name = "Gatehouse " + vertex;
            deco.Mesh.Clear();
            deco.Mesh.SetVertices(_decoVertices);
            deco.Mesh.subMeshCount = 5;
            deco.Mesh.SetTriangles(_ironTriangles, 0, false);
            deco.Mesh.SetTriangles(_flareTriangles, 1, false);
            deco.Mesh.SetTriangles(_blockTriangles, 2, false);
            deco.Mesh.SetTriangles(_doorTriangles, 3, false);
            deco.Mesh.SetTriangles(_gatehouseTopTriangles, 4, false);
            deco.Mesh.RecalculateNormals();
            deco.Mesh.RecalculateBounds();
            deco.Object.GetComponent<MeshRenderer>().sharedMaterials = new[]
            {
                MaterialFor(PortcullisKey), MaterialFor(FlareKey), MaterialFor((int)CellShape.Gatehouse << 8), MaterialFor(GateKey),
                Cutaway.HiddenAbove == 0 ? CutCapMaterial : MaterialFor((int)CellShape.Gatehouse << 8)
            };
        }

        // A plinth round the base of a gatehouse tower: the tower's own footprint (the dual polygon round its point, the edge
        // midpoints and quad centres DualCellMeshBuilder uses) scaled out about the point, so it shows as an even ledge.
        private void AddPlinth(int tower, float groundY)
        {
            Vector2 point = _grid.Vertices[tower];
            _footprint.Clear();
            bool onBorder = false;
            foreach (int quad in _state.Topology.GetVertexQuads(tower))
            {
                int[] corners = _grid.Quads[quad];
                int corner = System.Array.IndexOf(corners, tower), previous = (corner + 3) % 4;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(corner)));
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitCentre));
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(previous)));
                if (_state.Topology.GetNeighbor(quad, corner) < 0 || _state.Topology.GetNeighbor(quad, previous) < 0)
                    onBorder = true; // the tower's own point closes the polygon, placed after the sort
            }
            _footprint.Sort((a, b) => Mathf.Atan2(a.y - point.y, a.x - point.x).CompareTo(Mathf.Atan2(b.y - point.y, b.x - point.x)));
            if (onBorder) InsertAtWidestGap(point);
            float height = _look.TowerFlareHeight * _levelHeight;
            Vector3 low = new Vector3(point.x, groundY, point.y), centre = low + Vector3.up * height;
            for (int i = 0; i < _footprint.Count; i++)
            {
                Vector2 first = point + (_footprint[i] - point) * _look.TowerFlareScale;
                Vector2 second = point + (_footprint[(i + 1) % _footprint.Count] - point) * _look.TowerFlareScale;
                Vector3 offset0 = new Vector3(first.x - point.x, 0f, first.y - point.y);
                Vector3 offset1 = new Vector3(second.x - point.x, 0f, second.y - point.y);
                AddQuad(_flareTriangles, low + offset0, low + offset1, centre + offset1, centre + offset0, offset0 + offset1);
                AddQuad(_flareTriangles, centre, centre + offset0, centre + offset1, centre, Vector3.up);
            }
        }

        // The tower's own point has no angle round itself: it goes between the two footprint points furthest apart in angle.
        private void InsertAtWidestGap(Vector2 point)
        {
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

        // One flat quad (a, b, c, d around its edge), wound so that it faces the same way as `facing`.
        private void AddQuad(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            int first = _decoVertices.Count;
            _decoVertices.Add(a);
            _decoVertices.Add(b);
            _decoVertices.Add(c);
            _decoVertices.Add(d);
            for (int i = 0; i < 4; i++) _decoNormals.Add(Vector3.zero);
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) normal = Vector3.Cross(c - a, d - b); // the first triangle is degenerate: use the diagonals
            bool forward = Vector3.Dot(normal, facing) >= 0f;
            triangles.Add(first);
            triangles.Add(forward ? first + 1 : first + 2);
            triangles.Add(forward ? first + 2 : first + 1);
            triangles.Add(first);
            triangles.Add(forward ? first + 2 : first + 3);
            triangles.Add(forward ? first + 3 : first + 2);
        }

        // A box with flat faces from three half-extent vectors: x, y and z each point from the centre to a face.
        private void AddBox(List<int> triangles, Vector3 centre, Vector3 halfX, Vector3 halfY, Vector3 halfZ)
        {
            AddFace(triangles, centre, halfX, halfY, halfZ);
            AddFace(triangles, centre, -halfX, halfZ, halfY);
            AddFace(triangles, centre, halfY, halfZ, halfX);
            AddFace(triangles, centre, -halfY, halfX, halfZ);
            AddFace(triangles, centre, halfZ, halfX, halfY);
            AddFace(triangles, centre, -halfZ, halfY, halfX);
        }

        // One quad on the face at centre + normal, spanning plus and minus u and w, wound so it faces along normal.
        private void AddFace(List<int> triangles, Vector3 centre, Vector3 normal, Vector3 u, Vector3 w)
        {
            int first = _decoVertices.Count;
            Vector3 face = centre + normal;
            _decoVertices.Add(face - u - w);
            _decoVertices.Add(face + u - w);
            _decoVertices.Add(face + u + w);
            _decoVertices.Add(face - u + w);
            for (int i = 0; i < 4; i++) _decoNormals.Add(Vector3.zero);
            bool forward = Vector3.Dot(Vector3.Cross(u, w), normal) > 0f;
            triangles.Add(first);
            triangles.Add(forward ? first + 1 : first + 2);
            triangles.Add(forward ? first + 2 : first + 1);
            triangles.Add(first);
            triangles.Add(forward ? first + 2 : first + 3);
            triangles.Add(forward ? first + 3 : first + 2);
        }

        // Whether the quarter at a point is drawn with authored wall pieces (story 043): a wall or pier (over air too, story 043 slice 2). The caller leaves out the procedurally drawn cut level of the cutaway view when it looks upward; looking down it
        // does not, since the cell above the cut is hidden and must be right when the cut moves.
        private bool DrawnWithWallPieces(VertexAddress vertex)
        {
            if (_wallModules == null || !_wallModules.UseAuthoredWall) return false;
            if (!_state.Contains(vertex) && !_state.IsColumn(vertex)) return false;
            return _state.IsColumn(vertex) || _state.Classify(vertex) == CellShape.Wall;
        }

        // Story 043: the quarters of a cell that are walls or piers, and which quarters above and below are drawn with wall pieces
        // (that decides the level joint). Nothing when authored walls are off.
        private int WallInputs(DualCellAddress address, DualCellMask mask, int[] quad, bool authored, out int aboveWalls, out int belowWalls)
        {
            int wallQuarters = 0;
            aboveWalls = belowWalls = 0;
            for (int quarter = 0; quarter < 4 && authored; quarter++)
            {
                var vertex = new VertexAddress(quad[quarter], address.Level);
                if (DualCellMask.Has(mask.Here, quarter) &&
                    (_state.IsColumn(vertex) || _state.Classify(vertex) == CellShape.Wall))
                    wallQuarters |= 1 << quarter;
            }
            for (int quarter = 0; quarter < 4 && wallQuarters != 0; quarter++)
            {
                if (address.Level + 1 != Cutaway.HiddenAbove && DrawnWithWallPieces(new VertexAddress(quad[quarter], address.Level + 1))) aboveWalls |= 1 << quarter;
                if (address.Level > 0 && DrawnWithWallPieces(new VertexAddress(quad[quarter], address.Level - 1))) belowWalls |= 1 << quarter;
            }
            return wallQuarters;
        }

        /// <summary>
        /// Count the wall and pier quarters of the drawn cells, how many of them stand on air, and how many the piece selection leaves procedural (story 043 AC-1),
        /// with the same inputs <see cref="Rebuild"/> gives <see cref="DualCellMeshBuilder"/>. All of them count as procedural when the set is unusable.
        /// The cut level of the cutaway view is drawn procedurally by design and is counted in both numbers.
        /// </summary>
        public (int WallQuarters, int Procedural, int OnAir) CountWallQuarters()
        {
            int walls = 0, procedural = 0, onAir = 0;
            var top = new int[4];
            var bottom = new int[4];
            bool usable = _wallModules != null && _wallModules.IsUsable;
            foreach (DualCellAddress address in _cells.Keys)
            {
                DualCellMask mask = _state.GetMask(address);
                int[] quad = _grid.Quads[address.QuadIndex];
                int wallQuarters = WallInputs(address, mask, quad, true, out int aboveWalls, out int belowWalls);
                if (wallQuarters == 0) continue;
                bool cutLevel = address.Level == Cutaway.HiddenAbove;
                WallPieceSelector.Select(mask, wallQuarters, aboveWalls, belowWalls, address.Level, 0, null, top, bottom);
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    if ((wallQuarters >> quarter & 1) == 0) continue;
                    walls++;
                    if (address.Level > 0 && !DualCellMask.Has(mask.Below, quarter)) onAir++;
                    if (!usable || cutLevel || top[quarter] < 0) procedural++;
                }
            }
            return (walls, procedural, onAir);
        }

        private CellInputs InputsOf(DualCellAddress address, int[] quad)
        {
            var inputs = new CellInputs { Mask = _state.GetMask(address), CutLevel = address.Level == Cutaway.HiddenAbove };
            if (inputs.CutLevel) inputs.Mask = new DualCellMask(inputs.Mask.Here, 0, inputs.Mask.Below); // nothing above is drawn: every top gets a cap
            if (inputs.Mask.Here != 0)
            {
                // Authored modules bring their own tops, so the cut level is drawn procedurally.
                bool authored = !inputs.CutLevel && _wallModules != null && _wallModules.UseAuthoredWall;
                inputs.WallQuarters = WallInputs(address, inputs.Mask, quad, authored, out inputs.AboveWalls, out inputs.BelowWalls);
                inputs.Key0 = QuarterKey(address, inputs.Mask, quad, 0);
                inputs.Key1 = QuarterKey(address, inputs.Mask, quad, 1);
                inputs.Key2 = QuarterKey(address, inputs.Mask, quad, 2);
                inputs.Key3 = QuarterKey(address, inputs.Mask, quad, 3);
            }
            // A gate is an empty level-0 point: its ground quarter is marked in each cell around it.
            if (address.Level == 0)
                for (int corner = 0; corner < 4; corner++)
                    if (!DualCellMask.Has(inputs.Mask.Here, corner) && VertexClassifier.IsGateway(_state.Classify(new VertexAddress(quad[corner], 0))))
                        inputs.GateQuarters |= 1 << corner;
            return inputs;
        }

        // The material key of one quarter; 0 where it is empty.
        private int QuarterKey(DualCellAddress address, DualCellMask mask, int[] quad, int quarter)
        {
            if (!DualCellMask.Has(mask.Here, quarter)) return 0;
            var vertex = new VertexAddress(quad[quarter], address.Level);
            _state.TryGetBlock(vertex, out BlockRecord block);
            CellShape shape = DrawnShape(vertex);
            return ((int)shape << 8) | (shape == CellShape.Keep ? 0 : block.ColorIndex);
        }

        private void Rebuild(DualCellAddress address)
        {
            int[] quad = _grid.Quads[address.QuadIndex];
            CellInputs inputs = InputsOf(address, quad);
            if (_cells.TryGetValue(address, out CellObject cell) && cell.Inputs.Equals(inputs)) return;
            DualCellMask mask = inputs.Mask;
            int borderSides = 0;
            for (int side = 0; side < 4; side++)
            {
                _corners[side] = _grid.Vertices[quad[side]];
                _ground[side] = _state.GroundLevel(quad[side]) * _grid.TerrainLevelHeight;
                if (_state.Topology.GetNeighbor(address.QuadIndex, side) < 0) borderSides |= 1 << side;
            }
            _vertices.Clear();
            _markerTriangles.Clear();
            _bucketKeys.Clear();
            _capTriangles.Clear();
            foreach (List<int> triangles in _quarterTriangles) triangles.Clear();

            _normals.Clear();
            if (mask.Here != 0)
                DualCellMeshBuilder.Build(_corners, mask, borderSides, _levelHeight, address.Level, _ground, _vertices,
                    _quarterTriangles, inputs.WallQuarters != 0 ? _wallModules : null, inputs.WallQuarters,
                    inputs.WallQuarters != 0 ? _normals : null, inputs.CutLevel ? _capTriangles : null, inputs.AboveWalls, inputs.BelowWalls);
            for (int corner = 0; corner < 4 && inputs.GateQuarters != 0; corner++)
            {
                if ((inputs.GateQuarters >> corner & 1) == 0) continue;
                var slab = new DualCellMask((byte)(1 << corner), 0, (byte)(1 << corner));
                DualCellMeshBuilder.Build(_corners, slab, borderSides, _look.GateMarkerHeight * _levelHeight, 0,
                    _ground, _vertices,
                    _markerTriangleLists);
            }

            if (_vertices.Count == 0)
            {
                if (cell == null) return;
                Destroy(cell.Object);
                Destroy(cell.Mesh);
                _cells.Remove(address);
                return;
            }

            // Group the quarters' triangles by (shape, colour): one sub-mesh each.
            for (int quarter = 0; quarter < 4; quarter++)
            {
                if (_quarterTriangles[quarter].Count == 0) continue;
                int key = inputs.Key(quarter);
                int bucket = _bucketKeys.IndexOf(key);
                if (bucket < 0)
                {
                    bucket = _bucketKeys.Count;
                    _bucketKeys.Add(key);
                    if (_bucketTriangles.Count < _bucketKeys.Count) _bucketTriangles.Add(new List<int>());
                    _bucketTriangles[bucket].Clear();
                }
                _bucketTriangles[bucket].AddRange(_quarterTriangles[quarter]);
            }
            if (_capTriangles.Count > 0)
            {
                _bucketKeys.Add(CutCapKey);
                if (_bucketTriangles.Count < _bucketKeys.Count) _bucketTriangles.Add(new List<int>());
                _bucketTriangles[_bucketKeys.Count - 1].Clear();
                _bucketTriangles[_bucketKeys.Count - 1].AddRange(_capTriangles);
            }
            bool marker = _markerTriangles.Count > 0;
            int count = _bucketKeys.Count + (marker ? 1 : 0);
            var materials = new Material[count];
            for (int i = 0; i < _bucketKeys.Count; i++) materials[i] = MaterialFor(_bucketKeys[i]);
            if (marker) materials[count - 1] = MaterialFor(GateKey);

            if (cell == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                var mesh = new Mesh { name = "Dual Castle Cell" };
                cell = new CellObject
                {
                    Object = child, Mesh = mesh,
                    Renderer = child.AddComponent<MeshRenderer>(), Filter = child.AddComponent<MeshFilter>()
                };
                cell.Filter.sharedMesh = mesh;
                _cells.Add(address, cell);
            }
            cell.Inputs = inputs;
            cell.Object.name = address.ToString();
            cell.Mesh.Clear();
            cell.Mesh.SetVertices(_vertices);
            cell.Mesh.subMeshCount = count;
            for (int i = 0; i < _bucketKeys.Count; i++) cell.Mesh.SetTriangles(_bucketTriangles[i], i, false);
            if (marker) cell.Mesh.SetTriangles(_markerTriangles, count - 1, false);
            SetNormals(cell.Mesh, _vertices.Count, _normals);
            cell.Mesh.RecalculateBounds();
            cell.Renderer.sharedMaterials = materials;
            cell.Renderer.enabled = address.Level <= Cutaway.HiddenAbove;
        }

        // Authored vertices keep the normals of their pieces; procedural ones (zero in `normals`, or after its end) get recalculated
        // ones. A mesh with authored faces only needs no recalculation (story 044).
        private void SetNormals(Mesh mesh, int vertexCount, List<Vector3> normals)
        {
            bool authoredOnly = normals.Count == vertexCount;
            for (int i = 0; i < normals.Count && authoredOnly; i++) authoredOnly = normals[i] != Vector3.zero;
            if (authoredOnly)
            {
                mesh.SetNormals(normals);
                return;
            }
            mesh.RecalculateNormals();
            if (normals.Count == 0) return;
            mesh.GetNormals(_meshNormals);
            for (int i = 0; i < normals.Count; i++)
                if (normals[i] != Vector3.zero) _meshNormals[i] = normals[i];
            mesh.SetNormals(_meshNormals);
        }

        // The shape whose look a block or column takes.
        private CellShape DrawnShape(VertexAddress vertex)
        {
            // A column (story 040) is a stone pier: drawn as wall, from the first solid below up to the block it holds.
            CellShape shape = _state.IsColumn(vertex) ? CellShape.Wall : _state.Classify(vertex);
            // Story 017: a block over a gatehouse passage joins it as one gate block (a walkway over the passage).
            return vertex.Level > 0 && shape != CellShape.Keep &&
                _state.Classify(new VertexAddress(vertex.VertexIndex, 0)) == CellShape.Gatehouse ? CellShape.Gatehouse : shape;
        }

        // The material of a (shape, colour index) key, made once from the palette's building material.
        private Material MaterialFor(int key)
        {
            if (_materials.TryGetValue(key, out Material material)) return material;
            if (key == GateKey)
                material = Tinted("Gate marker", _look.GateMarkerColor);
            else if (key == PortcullisKey)
                material = Tinted("Portcullis", _look.PortcullisColor);
            else if (key == FlareKey)
                material = Tinted("Tower flare", _look.TowerFlareColor);
            else if (key == CutCapKey)
                material = Tinted("Cut cap", _look.CutCapColor);
            else if (key == AccessStoneKey)
                material = Tinted("Access stone", _look.AccessStoneColor);
            else if (key == TowerDoorKey)
                material = Tinted("Tower door", _look.TowerDoorColor);
            else
            {
                var shape = (CellShape)(key >> 8);
                int colorIndex = key & 0xFF;
                if (shape == CellShape.Keep) return _materials[key] = _keepMaterial;
                DualShapeLook look = shape == CellShape.House ? _look.House :
                    shape == CellShape.Tower ? _look.Tower : shape == CellShape.Gatehouse ? _look.Gatehouse : _look.Wall;
                Color plaster = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Plaster[
                    colorIndex % CastleVisualStyle.Palette.Plaster.Length]);
                material = Tinted(shape + " " + colorIndex, Color.Lerp(look.Color, plaster, look.ColorTint));
            }
            _materials.Add(key, material);
            return material;
        }

        private Material Tinted(string name, Color color) =>
            new Material(_blockTemplate) { name = "Dual " + name, color = color };
    }
}
