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
    }

    /// <summary>
    /// Draws a <see cref="VertexCastleState"/> in the main game (story 034, <c>design/game-brief.md</c>): one child object
    /// per non-empty dual cell, built by <see cref="DualCellMeshBuilder"/> with one sub-mesh per distinct corner shape and
    /// colour present (tower, house, wall, keep), plus a gate marker on the ground quarters of gate points. Rebuilds only the
    /// cells named by <see cref="VertexCastleState.CellsChanged"/> and the cells re-tinted through
    /// <see cref="VertexCastleState.ShapesAffected"/>. A vertex's level 0 is drawn at its terrain ground level.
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
        private readonly List<int> _bucketKeys = new List<int>();
        private readonly List<List<int>> _bucketTriangles = new List<List<int>>();
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly float[] _ground = new float[4];
        private GridData _grid;
        private VertexCastleState _state;
        private Material _blockTemplate;
        private Material _keepMaterial;
        private float _levelHeight;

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

            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks)
                foreach (int quad in _state.Topology.GetVertexQuads(block.Key.VertexIndex))
                    _pending.Add(new DualCellAddress(quad, block.Key.Level));
            foreach (VertexAddress column in _state.Columns)
                foreach (int quad in _state.Topology.GetVertexQuads(column.VertexIndex))
                    for (int level = column.Level - 1; level <= column.Level + 1; level++)
                        if (level >= 0) _pending.Add(new DualCellAddress(quad, level));
            RebuildPending();
        }

        private void OnDestroy()
        {
            if (_state != null)
            {
                _state.ShapesAffected -= OnShapesAffected;
                _state.CellsChanged -= OnCellsChanged;
            }
            foreach (CellObject cell in _cells.Values) Destroy(cell.Mesh);
            foreach (Material material in _materials.Values)
                if (material != _keepMaterial) Destroy(material); // the keep material is the palette's shared asset
        }

        // Re-tint: the cells around each vertex whose shape may have changed, at level 0 (gate markers) and at every
        // level that holds a block there. The cells of CellsChanged follow in the same batch.
        private void OnShapesAffected(IReadOnlyList<int> vertices)
        {
            foreach (int vertex in vertices)
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    _pending.Add(new DualCellAddress(quad, 0));
                    for (int level = 1; level < _state.LevelCap; level++)
                        if (_state.Contains(new VertexAddress(vertex, level)))
                            _pending.Add(new DualCellAddress(quad, level));
                }
        }

        private void OnCellsChanged(IReadOnlyList<DualCellAddress> cells)
        {
            foreach (DualCellAddress address in cells) _pending.Add(address);
            RebuildPending();
        }

        private void RebuildPending()
        {
            foreach (DualCellAddress address in _pending) Rebuild(address);
            _pending.Clear();
        }

        private void Rebuild(DualCellAddress address)
        {
            DualCellMask mask = _state.GetMask(address);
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
            foreach (List<int> triangles in _quarterTriangles) triangles.Clear();

            _normals.Clear();
            bool authored = _wallModules != null && _wallModules.UseAuthoredWall;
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
                    wallQuarters != 0 ? _normals : null);
            }

            // A gate is an empty level-0 point: mark its ground quarter in each cell around it.
            if (address.Level == 0)
                for (int corner = 0; corner < 4; corner++)
                {
                    if (DualCellMask.Has(mask.Here, corner) ||
                        _state.Classify(new VertexAddress(quad[corner], 0)) != CellShape.Gate) continue;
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
        }

        // The material of a (shape, colour index) key, made once from the palette's building material.
        private Material MaterialFor(int key)
        {
            if (_materials.TryGetValue(key, out Material material)) return material;
            if (key == GateKey)
                material = Tinted("Gate marker", _look.GateMarkerColor);
            else
            {
                var shape = (CellShape)(key >> 8);
                int colorIndex = key & 0xFF;
                if (shape == CellShape.Keep) return _materials[key] = _keepMaterial;
                DualShapeLook look = shape == CellShape.House ? _look.House :
                    shape == CellShape.Tower ? _look.Tower : _look.Wall;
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
