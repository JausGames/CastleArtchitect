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

        /// <summary>Colour of the flat caps on the cut level of the cutaway view (story 025).</summary>
        public Color CutCapColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneLit);
    }

    /// <summary>
    /// Draws a <see cref="VertexCastleState"/> in the main game (story 034, <c>design/game-brief.md</c>): one child object
    /// per non-empty dual cell, built by <see cref="DualCellMeshBuilder"/> with one sub-mesh per distinct corner shape and
    /// colour present (tower, house, wall, keep), plus a gate marker on the ground quarters of gate points. Rebuilds only the
    /// cells named by <see cref="VertexCastleState.CellsChanged"/> and the cells re-tinted through
    /// <see cref="VertexCastleState.ShapesAffected"/>. A vertex's level 0 is drawn at its terrain ground level.
    /// With <see cref="Cutaway"/> active (story 025) the cells above the cut level are hidden and those on it get flat caps.
    /// </summary>
    public sealed class DualCastleView : MonoBehaviour
    {
        [SerializeField] private DualCastleLook _look = new DualCastleLook();

        [Tooltip("Authored wall modules (story 041); null draws every wall procedurally.")]
        [SerializeField] private DualWallModuleSet _wallModules;

        private sealed class CellObject
        {
            public GameObject Object;
            public MeshRenderer Renderer;
            public MeshFilter Filter;
            public Mesh Mesh;
        }

        private const int GateKey = -1;
        private const int PortcullisKey = -2;
        private const int FlareKey = -3;
        private const int CutCapKey = -4;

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
        private readonly List<int> _batterTriangles = new List<int>();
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

        /// <summary>The cutaway view's state (story 025). View only: it never changes the castle.</summary>
        public CutawayState Cutaway { get; } = new CutawayState();

        /// <summary>The material of the cut level's flat caps; available once bound.</summary>
        public Material CutCapMaterial => MaterialFor(CutCapKey);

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
            foreach (Material material in _materials.Values)
                if (material != _keepMaterial) Destroy(material); // the keep material is the palette's shared asset
        }

        // Re-tint: the cells around each vertex whose shape may have changed, at level 0 (gate markers) and at every
        // level that holds a block there. The cells of CellsChanged follow in the same batch.
        private void OnShapesAffected(IReadOnlyList<int> vertices)
        {
            foreach (int vertex in vertices)
            {
                _pendingGatehouses.Add(vertex);
                _pendingBatters.Add(vertex); // a flare reads its point's stack and the emptiness and gates of its neighbours
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    _pending.Add(new DualCellAddress(quad, 0));
                    for (int level = 1; level < _state.LevelCap; level++)
                        if (_state.Contains(new VertexAddress(vertex, level)))
                            _pending.Add(new DualCellAddress(quad, level));
                }
            }
        }

        private void OnCellsChanged(IReadOnlyList<DualCellAddress> cells)
        {
            foreach (DualCellAddress address in cells)
            {
                _pending.Add(address);
                // A flare reads its neighbours' columns, and a column change names cells but no affected vertices (story 019).
                if (address.Level == 0)
                    foreach (int corner in _grid.Quads[address.QuadIndex]) _pendingBatters.Add(corner);
            }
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
                if (level == cut || level == _drawnCut) _pending.Add(cell.Key);
            }
            // A cell inside a solid mass has no faces and so no object until the cut gives it a cap: queue it from the castle.
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks) AddPendingCap(block.Key, cut);
            foreach (VertexAddress column in _state.Columns) AddPendingCap(column, cut);
            if (cut == 0 || _drawnCut == 0) // a gatehouse stands on level 0
                foreach (int vertex in _gatehouses.Keys) _pendingGatehouses.Add(vertex);
            _drawnCut = cut;
            RebuildPending();
        }

        private void AddPendingCap(VertexAddress solid, int cut)
        {
            if (solid.Level != cut) return;
            foreach (int quad in _state.Topology.GetVertexQuads(solid.VertexIndex))
                _pending.Add(new DualCellAddress(quad, cut));
        }

        private void RebuildPending()
        {
            foreach (DualCellAddress address in _pending) Rebuild(address);
            _pending.Clear();
            foreach (int vertex in _pendingGatehouses) RefreshGatehouse(vertex);
            _pendingGatehouses.Clear();
            foreach (int vertex in _pendingBatters) RefreshBatter(vertex);
            _pendingBatters.Clear();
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
            _batterTriangles.Clear();
            if (_state.IsBattered(vertex))
            {
                BatterSettings batter = _state.Batter;
                float groundY = _state.GroundLevel(vertex) * _grid.TerrainLevelHeight;
                float height = _look.BatterFlareHeight * _levelHeight;
                float reach = batter.Width * 0.5f; // the empty quarter is half a quad wide in unit coordinates
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    int[] corners = _grid.Quads[quad];
                    int corner = Array.IndexOf(corners, vertex), next = (corner + 1) % 4, previous = (corner + 3) % 4;
                    for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                    bool toNext = BatterRule.FlaresToward(_state, vertex, corners[next], batter);
                    bool toPrevious = BatterRule.FlaresToward(_state, vertex, corners[previous], batter);
                    Vector2 stepNext = (QuadMath.UnitCorner(next) - QuadMath.UnitCorner(corner)) * reach;
                    Vector2 stepPrevious = (QuadMath.UnitCorner(previous) - QuadMath.UnitCorner(corner)) * reach;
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
            bool forward = Vector3.Dot(Vector3.Cross(u, w), normal) > 0f;
            triangles.Add(first);
            triangles.Add(forward ? first + 1 : first + 2);
            triangles.Add(forward ? first + 2 : first + 1);
            triangles.Add(first);
            triangles.Add(forward ? first + 2 : first + 3);
            triangles.Add(forward ? first + 3 : first + 2);
        }

        private void Rebuild(DualCellAddress address)
        {
            DualCellMask mask = _state.GetMask(address);
            bool cutLevel = address.Level == Cutaway.HiddenAbove;
            if (cutLevel) mask = new DualCellMask(mask.Here, 0, mask.Below); // nothing above is drawn: every top gets a cap
            int[] quad = _grid.Quads[address.QuadIndex];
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
            // Authored modules bring their own tops, so the cut level is drawn procedurally.
            bool authored = !cutLevel && _wallModules != null && _wallModules.UseAuthoredWall;
            if (mask.Here != 0)
            {
                int wallQuarters = 0;
                for (int quarter = 0; quarter < 4 && authored; quarter++)
                {
                    var vertex = new VertexAddress(quad[quarter], address.Level);
                    if (DualCellMask.Has(mask.Here, quarter) &&
                        (_state.IsColumn(vertex) || _state.Classify(vertex) == CellShape.Wall))
                        wallQuarters |= 1 << quarter;
                }
                DualCellMeshBuilder.Build(_corners, mask, borderSides, _levelHeight, address.Level, _ground, _vertices,
                    _quarterTriangles, wallQuarters != 0 ? _wallModules : null, wallQuarters,
                    wallQuarters != 0 ? _normals : null, cutLevel ? _capTriangles : null);
            }

            // A gate is an empty level-0 point: mark its ground quarter in each cell around it.
            if (address.Level == 0)
                for (int corner = 0; corner < 4; corner++)
                {
                    if (DualCellMask.Has(mask.Here, corner)) continue;
                    CellShape gateShape = _state.Classify(new VertexAddress(quad[corner], 0));
                    if (!VertexClassifier.IsGateway(gateShape)) continue;
                    var slab = new DualCellMask((byte)(1 << corner), 0, (byte)(1 << corner));
                    DualCellMeshBuilder.Build(_corners, slab, borderSides, _look.GateMarkerHeight * _levelHeight, 0,
                        _ground, _vertices,
                        _markerTriangleLists);
                }

            _cells.TryGetValue(address, out CellObject cell);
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
                var vertex = new VertexAddress(quad[quarter], address.Level);
                _state.TryGetBlock(vertex, out BlockRecord block);
                // A column (story 040) is a stone pier: drawn as wall, from the first solid below up to the block it holds.
                CellShape shape = _state.IsColumn(vertex) ? CellShape.Wall : _state.Classify(vertex);
                // Story 017: a block over a gatehouse passage joins it as one gate block (a walkway over the passage).
                if (address.Level > 0 && shape != CellShape.Keep && _state.Classify(new VertexAddress(vertex.VertexIndex, 0)) ==
                    CellShape.Gatehouse) shape = CellShape.Gatehouse;
                int key = ((int)shape << 8) | (shape == CellShape.Keep ? 0 : block.ColorIndex);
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
            cell.Object.name = address.ToString();
            cell.Mesh.Clear();
            cell.Mesh.SetVertices(_vertices);
            cell.Mesh.subMeshCount = count;
            for (int i = 0; i < _bucketKeys.Count; i++) cell.Mesh.SetTriangles(_bucketTriangles[i], i, false);
            if (marker) cell.Mesh.SetTriangles(_markerTriangles, count - 1, false);
            cell.Mesh.RecalculateNormals();
            if (_normals.Count > 0) // gate-marker vertices come after the cell's own and keep the recalculated normals
            {
                // Authored quarters keep their own normals; the recalculated ones stay for procedural faces (zero here).
                cell.Mesh.GetNormals(_meshNormals);
                for (int i = 0; i < _normals.Count; i++)
                    if (_normals[i] != Vector3.zero) _meshNormals[i] = _normals[i];
                cell.Mesh.SetNormals(_meshNormals);
            }
            cell.Mesh.RecalculateBounds();
            cell.Renderer.sharedMaterials = materials;
            cell.Renderer.enabled = address.Level <= Cutaway.HiddenAbove;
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
