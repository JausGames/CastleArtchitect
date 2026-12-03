using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Draws a <see cref="DualGridState"/> (story 031): one child object per non-empty dual cell, rebuilt only when
    /// <see cref="DualGridState.CellsChanged"/> names it and destroyed when its mesh would be empty. The case from
    /// <see cref="DualCaseTable"/> is shown in each child's name; authored per-case meshes can replace the procedural
    /// ones here later.
    /// </summary>
    public sealed class DualGridView : MonoBehaviour
    {
        [SerializeField] private Material _material;

        private sealed class CellObject
        {
            public GameObject Object;
            public MeshFilter Filter;
            public Mesh Mesh;
        }

        private readonly Dictionary<DualCellAddress, CellObject> _cells = new Dictionary<DualCellAddress, CellObject>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int> _triangles = new List<int>();
        private readonly Vector2[] _corners = new Vector2[4];
        private GridData _grid;
        private QuadTopology _topology;
        private DualGridState _state;
        private float _levelHeight;

        /// <summary>
        /// Start following <paramref name="state"/>. The view becomes a child of <paramref name="gridTransform"/> with an
        /// identity transform, so cell meshes are in grid-local space like the ground.
        /// </summary>
        public void Bind(GridData grid, QuadTopology topology, DualGridState state, float levelHeight,
            Transform gridTransform)
        {
            _grid = grid;
            _topology = topology;
            _levelHeight = levelHeight;
            transform.SetParent(gridTransform, false);
            if (_state != null) _state.CellsChanged -= OnCellsChanged;
            _state = state;
            _state.CellsChanged += OnCellsChanged;
        }

        private void OnDestroy()
        {
            if (_state != null) _state.CellsChanged -= OnCellsChanged;
            foreach (CellObject cell in _cells.Values) Destroy(cell.Mesh);
        }

        private void OnCellsChanged(IReadOnlyList<DualCellAddress> cells)
        {
            foreach (DualCellAddress address in cells) Rebuild(address);
        }

        private void Rebuild(DualCellAddress address)
        {
            DualCellMask mask = _state.GetMask(address);
            (DualCase dualCase, int rotation) = DualCaseTable.Classify(mask.Here);
            _cells.TryGetValue(address, out CellObject cell);
            _vertices.Clear();
            _triangles.Clear();

            if (dualCase != DualCase.Empty)
            {
                int[] quad = _grid.Quads[address.QuadIndex];
                int borderSides = 0;
                for (int side = 0; side < 4; side++)
                {
                    _corners[side] = _grid.Vertices[quad[side]];
                    if (_topology.GetNeighbor(address.QuadIndex, side) < 0) borderSides |= 1 << side;
                }
                DualCellMeshBuilder.Build(_corners, mask, borderSides, _levelHeight, address.Level, _vertices, _triangles);
            }

            // Empty case, or a fully enclosed cell whose faces all cancel: no object.
            if (_vertices.Count == 0)
            {
                if (cell == null) return;
                Destroy(cell.Object);
                Destroy(cell.Mesh);
                _cells.Remove(address);
                return;
            }

            if (cell == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                var mesh = new Mesh { name = "Dual Cell" };
                child.AddComponent<MeshRenderer>().sharedMaterial = _material;
                cell = new CellObject { Object = child, Filter = child.AddComponent<MeshFilter>(), Mesh = mesh };
                cell.Filter.sharedMesh = mesh;
                _cells.Add(address, cell);
            }
            cell.Object.name = address + " " + dualCase + " r" + rotation;
            cell.Mesh.Clear();
            cell.Mesh.SetVertices(_vertices);
            cell.Mesh.SetTriangles(_triangles, 0);
            cell.Mesh.RecalculateNormals();
            cell.Mesh.RecalculateBounds();
        }
    }
}
