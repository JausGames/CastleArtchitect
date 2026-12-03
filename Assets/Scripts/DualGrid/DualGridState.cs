using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Vertex occupancy for the dual-grid sandbox (story 031, <c>design/game-brief.md</c> sandbox note). A block sits on
    /// a grid vertex at a level; each quad derives its geometry only from which of its corners are occupied. Pure C#:
    /// separate from <c>CastleState</c>, which stays keyed by cell.
    /// </summary>
    public sealed class DualGridState
    {
        private readonly struct Edit
        {
            public readonly VertexAddress Vertex;
            public readonly bool Placed;

            public Edit(VertexAddress vertex, bool placed)
            {
                Vertex = vertex;
                Placed = placed;
            }
        }

        private readonly GridData _grid;
        private readonly QuadTopology _topology;
        private readonly BuildSettings _settings;
        private readonly HashSet<VertexAddress> _occupied = new HashSet<VertexAddress>();
        private readonly List<Edit> _undo = new List<Edit>();
        private readonly List<Edit> _redo = new List<Edit>();

        /// <summary>Build an empty state over a grid. Level cap and height come from <paramref name="settings"/>.</summary>
        public DualGridState(GridData grid, QuadTopology topology, BuildSettings settings)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _topology = topology ?? throw new ArgumentNullException(nameof(topology));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>
        /// Raised after every placement, removal, undo and redo with exactly the cells whose mask changed. The list is
        /// the handler's to keep.
        /// </summary>
        public event Action<IReadOnlyList<DualCellAddress>> CellsChanged;

        /// <summary>Number of levels: levels 0 to <c>LevelCap - 1</c> can hold blocks.</summary>
        public int LevelCap => _settings.HeightStepCount;

        /// <summary>Every occupied vertex, in no particular order.</summary>
        public IEnumerable<VertexAddress> Occupied => _occupied;

        /// <summary>Whether a block stands at the address.</summary>
        public bool Contains(VertexAddress vertex) => _occupied.Contains(vertex);

        /// <summary>The corner (0-3, canonical order) of quad <paramref name="quad"/> that is vertex <paramref name="vertex"/>.</summary>
        public int CornerIndex(int quad, int vertex) => Array.IndexOf(_grid.Quads[quad], vertex);

        /// <summary>Whether a block can be placed, and if not, why. Changes nothing.</summary>
        public bool CanPlace(VertexAddress vertex, out DualRefusal refusal)
        {
            if (vertex.VertexIndex < 0 || vertex.VertexIndex >= _grid.Vertices.Count || vertex.Level < 0)
                refusal = DualRefusal.OffBoard;
            else if (vertex.Level >= LevelCap) refusal = DualRefusal.AboveCap;
            else if (_occupied.Contains(vertex)) refusal = DualRefusal.AlreadyOccupied;
            else if (vertex.Level > 0 && !_occupied.Contains(new VertexAddress(vertex.VertexIndex, vertex.Level - 1)))
                refusal = DualRefusal.Unsupported;
            else refusal = DualRefusal.None;
            return refusal == DualRefusal.None;
        }

        /// <summary>Place a block. Returns false with the reason in <paramref name="refusal"/>, changing nothing, when refused.</summary>
        public bool TryPlace(VertexAddress vertex, out DualRefusal refusal)
        {
            if (!CanPlace(vertex, out refusal)) return false;
            Commit(new Edit(vertex, true));
            _redo.Clear();
            return true;
        }

        /// <summary>
        /// Remove a block. Blocks above it stay (no collapse, as in story 003b) and draw an underside. Returns false
        /// with <see cref="DualRefusal.Empty"/> when there is nothing there.
        /// </summary>
        public bool TryRemove(VertexAddress vertex, out DualRefusal refusal)
        {
            refusal = _occupied.Contains(vertex) ? DualRefusal.None : DualRefusal.Empty;
            if (refusal != DualRefusal.None) return false;
            Commit(new Edit(vertex, false));
            _redo.Clear();
            return true;
        }

        /// <summary>Reverse the last edit exactly. Support is a placement rule only, so this never refuses.</summary>
        public bool Undo()
        {
            if (_undo.Count == 0) return false;
            Edit edit = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            Apply(edit.Vertex, !edit.Placed);
            _redo.Add(edit);
            return true;
        }

        /// <summary>Re-apply the last undone edit.</summary>
        public bool Redo()
        {
            if (_redo.Count == 0) return false;
            Edit edit = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            Apply(edit.Vertex, edit.Placed);
            _undo.Add(edit);
            return true;
        }

        /// <summary>The corner nibbles of one cell: its own level, the level above and the level below.</summary>
        public DualCellMask GetMask(DualCellAddress cell)
        {
            int[] corners = _grid.Quads[cell.QuadIndex];
            int here = 0, above = 0, below = 0;
            for (int corner = 0; corner < 4; corner++)
            {
                int vertex = corners[corner];
                if (_occupied.Contains(new VertexAddress(vertex, cell.Level))) here |= 1 << corner;
                if (_occupied.Contains(new VertexAddress(vertex, cell.Level + 1))) above |= 1 << corner;
                if (_occupied.Contains(new VertexAddress(vertex, cell.Level - 1))) below |= 1 << corner;
            }
            return new DualCellMask((byte)here, (byte)above, (byte)below);
        }

        private void Commit(Edit edit)
        {
            Apply(edit.Vertex, edit.Placed);
            _undo.Add(edit);
        }

        private void Apply(VertexAddress vertex, bool placed)
        {
            if (placed) _occupied.Add(vertex);
            else _occupied.Remove(vertex);

            // Level h of this vertex is Here of (q, h), Above of (q, h - 1) and Below of (q, h + 1).
            var affected = new List<DualCellAddress>();
            foreach (int quad in _topology.GetVertexQuads(vertex.VertexIndex))
                for (int level = vertex.Level - 1; level <= vertex.Level + 1; level++)
                    if (level >= 0 && level < LevelCap) affected.Add(new DualCellAddress(quad, level));
            CellsChanged?.Invoke(affected);
        }
    }
}
