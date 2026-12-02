using System;
using System.Collections.Generic;
using System.Diagnostics;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.TileSolver
{
    /// <summary>The chosen piece for one quad at one height step.</summary>
    public readonly struct ResolvedTile
    {
        /// <summary>Selected catalog variant.</summary>
        public TilePieceDefinition Piece { get; }
        /// <summary>The exact eight-corner occupancy used by the lookup.</summary>
        public byte CornerMask { get; }
        /// <summary>The shape key drawn here (tower, house, wall, gate, keep), or null for a cell with nothing to draw.</summary>
        public string BlockTypeId { get; }
        /// <summary>The context classification this piece was chosen for.</summary>
        public CellShape Shape { get; }

        /// <summary>Stable player-selected color for this block.</summary>
        public int ColorIndex { get; }

        /// <summary>Derived architecture that can change while the piece family remains the same.</summary>
        public bool IsBridge { get; }
        public bool IsTerrace { get; }

        /// <summary>Record one resolved cell.</summary>
        public ResolvedTile(TilePieceDefinition piece, byte cornerMask, string blockTypeId,
            CellShape shape, int colorIndex = 0, bool isBridge = false, bool isTerrace = false)
        {
            Piece = piece;
            CornerMask = cornerMask;
            BlockTypeId = blockTypeId;
            Shape = shape;
            ColorIndex = colorIndex;
            IsBridge = isBridge;
            IsTerrace = isTerrace;
        }
    }

    /// <summary>
    /// Incremental, deterministic tile selection with matching horizontal and vertical profiles.
    /// Story 003c: each cell's piece family follows <see cref="CellClassifier"/> (tower, house, wall, gate, keep).
    /// </summary>
    public sealed class TileSolverModel : IDisposable
    {
        private readonly struct Edge : IEquatable<Edge>
        {
            public readonly int A;
            public readonly int B;
            public Edge(int a, int b) { A = Math.Min(a, b); B = Math.Max(a, b); }
            public bool Equals(Edge other) => A == other.A && B == other.B;
            public override bool Equals(object obj) => obj is Edge other && Equals(other);
            public override int GetHashCode() => unchecked(A * 397) ^ B;
        }

        private readonly struct EdgeOwner
        {
            public readonly int Quad;
            public readonly int Side;
            public EdgeOwner(int quad, int side) { Quad = quad; Side = side; }
        }

        private readonly struct Neighbor
        {
            public readonly int Quad;
            public readonly int Side;
            public Neighbor(int quad, int side) { Quad = quad; Side = side; }
        }

        private readonly struct Expectation
        {
            public readonly byte Sides;
            public readonly int Bottom;
            public readonly int Top;
            public Expectation(byte sides, int bottom, int top) { Sides = sides; Bottom = bottom; Top = top; }
        }

        /// <summary>Catalog key for the piece family of each shape. Empty cells draw nothing and return null.</summary>
        public static string ShapeKey(CellShape shape)
        {
            switch (shape)
            {
                case CellShape.Tower: return "tower";
                case CellShape.House: return "house";
                case CellShape.Wall: return "wall";
                case CellShape.Gate: return "gate";
                case CellShape.Keep: return "keep";
                default: return null;
            }
        }

        private readonly GridData _grid;
        private readonly CastleState _state;
        private readonly TilePieceCatalog _catalog;
        private readonly TileSolverSettings _settings;
        private readonly Neighbor[,] _neighbors;
        private readonly List<int>[] _vertexToQuads;
        private readonly Dictionary<CellAddress, ResolvedTile> _resolved = new Dictionary<CellAddress, ResolvedTile>();
        private readonly Queue<CellAddress> _pending = new Queue<CellAddress>();
        private readonly HashSet<CellAddress> _queued = new HashSet<CellAddress>();

        /// <summary>Raised only when a cell's chosen piece, mask, or shape changes.</summary>
        public event Action<CellAddress, ResolvedTile> TileChanged;

        /// <summary>How many cells remain for later frames.</summary>
        public int PendingCount => _pending.Count;

        /// <summary>Most recent solver slice, for local stroke profiling.</summary>
        public double LastProcessingMilliseconds { get; private set; }

        /// <summary>Create a solver for the current castle state and queue its initial cells.</summary>
        public TileSolverModel(GridData grid, CastleState state, TilePieceCatalog catalog, TileSolverSettings settings)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _neighbors = new Neighbor[grid.Quads.Count, 4];
            _vertexToQuads = new List<int>[grid.Vertices.Count];
            for (int i = 0; i < _vertexToQuads.Length; i++) _vertexToQuads[i] = new List<int>();
            BuildAdjacency();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in _state.Blocks)
                EnqueueAffected(block.Key);
            _state.CellsChanged += OnCellsChanged;
        }

        /// <summary>Stop listening to castle edits.</summary>
        public void Dispose() => _state.CellsChanged -= OnCellsChanged;

        /// <summary>Read the last resolved piece for a cell, when its queued work is complete.</summary>
        public bool TryGetTile(CellAddress cell, out ResolvedTile tile) => _resolved.TryGetValue(cell, out tile);

        /// <summary>Read the neighbouring quad and its matching side for a canonical edge.</summary>
        public bool TryGetNeighbor(int quadIndex, int side, out int neighborQuad, out int neighborSide)
        {
            if (quadIndex < 0 || quadIndex >= _grid.Quads.Count || side < 0 || side > 3)
                throw new ArgumentOutOfRangeException(nameof(quadIndex));
            Neighbor neighbor = _neighbors[quadIndex, side];
            neighborQuad = neighbor.Quad;
            neighborSide = neighbor.Side;
            return neighbor.Quad >= 0;
        }

        /// <summary>Process at least one queued cell, stopping when this frame's time budget is spent.</summary>
        public int ProcessFrame()
        {
            if (_pending.Count == 0) { LastProcessingMilliseconds = 0; return 0; }
            var watch = Stopwatch.StartNew();
            int processed = 0;
            while (_pending.Count > 0 && (processed == 0 || watch.Elapsed.TotalMilliseconds < _settings.MillisecondsPerFrame))
            {
                CellAddress cell = _pending.Dequeue();
                _queued.Remove(cell);
                Resolve(cell);
                processed++;
            }
            LastProcessingMilliseconds = watch.Elapsed.TotalMilliseconds;
            return processed;
        }

        /// <summary>
        /// Choose the cheapest variant for a mask and shape key whose side, bottom and top profiles match the
        /// actual solid neighbours (blocks and gates). Does not change solver state.
        /// </summary>
        public TilePieceDefinition Choose(CellAddress cell, byte mask, string shapeKey)
        {
            bool occupied = shapeKey != null;
            Expectation expected = Expect(cell, occupied);
            TilePieceDefinition best = null;
            float bestCost = float.PositiveInfinity;
            IReadOnlyList<TilePieceDefinition> candidates = _catalog.Candidates(mask);
            for (int i = 0; i < candidates.Count; i++)
            {
                TilePieceDefinition candidate = candidates[i];
                if (candidate.BlockTypeId != "*" && candidate.BlockTypeId != shapeKey) continue;
                if (!occupied && candidate.BlockTypeId != "*") continue;
                if (!Matches(candidate, expected)) continue;
                float cost = candidate.Cost + CostJitter(cell, candidate.Id);
                if (cost > bestCost || (cost == bestCost &&
                    string.CompareOrdinal(candidate.Id, best.Id) >= 0)) continue;
                best = candidate;
                bestCost = cost;
            }
            return best ?? throw new InvalidOperationException("No matching tile piece for mask " + mask + " at quad " + cell.QuadIndex);
        }

        private void BuildAdjacency()
        {
            var edges = new Dictionary<Edge, EdgeOwner>();
            for (int q = 0; q < _grid.Quads.Count; q++)
            {
                int[] quad = _grid.Quads[q];
                for (int side = 0; side < 4; side++)
                {
                    _neighbors[q, side] = new Neighbor(-1, -1);
                    _vertexToQuads[quad[side]].Add(q);
                    var edge = new Edge(quad[side], quad[(side + 1) % 4]);
                    if (!edges.TryGetValue(edge, out EdgeOwner owner)) edges.Add(edge, new EdgeOwner(q, side));
                    else
                    {
                        _neighbors[q, side] = new Neighbor(owner.Quad, owner.Side);
                        _neighbors[owner.Quad, owner.Side] = new Neighbor(q, side);
                    }
                }
            }
        }

        private void OnCellsChanged(IReadOnlyList<CellAddress> cells)
        {
            foreach (CellAddress cell in cells) EnqueueAffected(cell);
        }

        /// <summary>
        /// Queue nearby cells at the edited level, including the radius-four courtyard dependency
        /// and one extra ground step for gates that depend on those wall shapes.
        /// Also queue the vertex ring above and below.
        /// </summary>
        private void EnqueueAffected(CellAddress changed)
        {
            var seen = new HashSet<int> { changed.QuadIndex };
            var frontier = new Queue<KeyValuePair<int, int>>();
            int radius = changed.HeightStep == 0 ? 5 : 4;
            frontier.Enqueue(new KeyValuePair<int, int>(changed.QuadIndex, 0));
            while (frontier.Count > 0)
            {
                KeyValuePair<int, int> entry = frontier.Dequeue();
                Enqueue(new CellAddress(entry.Key, changed.HeightStep));
                if (entry.Value == radius) continue;
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _neighbors[entry.Key, side].Quad;
                    if (neighbor >= 0 && seen.Add(neighbor))
                        frontier.Enqueue(new KeyValuePair<int, int>(neighbor, entry.Value + 1));
                }
            }

            // House or wall membership is decided over the occupied component. An
            // edit at one end of a narrow connection can change pieces farther
            // away than the ordinary courtyard and profile radius.
            var massQueue = new Queue<int>();
            var massSeen = new HashSet<int> { changed.QuadIndex };
            massQueue.Enqueue(changed.QuadIndex);
            while (massQueue.Count > 0)
            {
                int quadIndex = massQueue.Dequeue();
                bool origin = quadIndex == changed.QuadIndex;
                var atLevel = new CellAddress(quadIndex, changed.HeightStep);
                if (!origin && (!_state.TryGetBlock(atLevel, out BlockRecord occupied) ||
                    occupied.TypeId == _state.KeepTypeId)) continue;
                seen.Add(quadIndex);
                Enqueue(atLevel);
                for (int layer = changed.HeightStep + 1; layer < _state.MaximumHeightSteps; layer++)
                {
                    var above = new CellAddress(quadIndex, layer);
                    if (!_state.TryGetBlock(above, out _)) break;
                    Enqueue(above);
                }
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _neighbors[quadIndex, side].Quad;
                    if (neighbor < 0) continue;
                    Enqueue(new CellAddress(neighbor, changed.HeightStep));
                    if (massSeen.Add(neighbor)) massQueue.Enqueue(neighbor);
                }
            }

            // An upper-level edit can create or remove an isolated tower anywhere in
            // this affected footprint. Its supporting wall column must be re-solved
            // all the way to the ground, even when the edit is several levels up.
            if (changed.HeightStep > 0)
                foreach (int quadIndex in seen)
                {
                    for (int layer = 0; layer < changed.HeightStep; layer++)
                    {
                        var lower = new CellAddress(quadIndex, layer);
                        if (_state.TryGetBlock(lower, out _)) Enqueue(lower);
                    }
                    int baseLevel = _state.GroundLevel(quadIndex); // the terrain top (story 028)
                    if (!_state.TryGetBlock(new CellAddress(quadIndex, baseLevel), out _)) continue;
                    // A gate beside the base depends on whether it still reads as wall.
                    for (int side = 0; side < 4; side++)
                    {
                        int neighbor = _neighbors[quadIndex, side].Quad;
                        if (neighbor >= 0) Enqueue(new CellAddress(neighbor, baseLevel));
                    }
                }

            int[] quad = _grid.Quads[changed.QuadIndex];
            for (int layer = Math.Max(0, changed.HeightStep - 1); layer <= changed.HeightStep + 1; layer++)
                foreach (int vertex in quad)
                    foreach (int neighborQuad in _vertexToQuads[vertex])
                    {
                        Enqueue(new CellAddress(neighborQuad, layer));
                        // Gates stand on each quad's ground level (story 028: the terrain top, 0 on a flat map).
                        for (int side = 0; side < 4; side++)
                        {
                            int gateCandidate = _neighbors[neighborQuad, side].Quad;
                            if (gateCandidate >= 0 && _state.GroundLevel(gateCandidate) == layer)
                                Enqueue(new CellAddress(gateCandidate, layer));
                        }
                    }
        }

        private void Enqueue(CellAddress cell)
        {
            if (_queued.Add(cell)) _pending.Enqueue(cell);
        }

        private void Resolve(CellAddress cell)
        {
            byte mask = _state.GetCornerMask(cell);
            CellShape shape = _state.Classify(cell);
            string key = ShapeKey(shape);
            TilePieceDefinition chosen = Choose(cell, mask, key);
            int colorIndex = _state.TryGetBlock(cell, out BlockRecord block) ? block.ColorIndex : 0;
            bool bridge = key != null && _state.IsBridge(cell);
            bool terrace = shape == CellShape.House && _state.IsTerrace(cell);
            var next = new ResolvedTile(chosen, mask, key, shape, colorIndex, bridge, terrace);
            bool changed = !_resolved.TryGetValue(cell, out ResolvedTile old) ||
                old.Piece != chosen || old.CornerMask != mask || old.BlockTypeId != key ||
                old.Shape != shape || old.ColorIndex != colorIndex ||
                old.IsBridge != bridge || old.IsTerrace != terrace;
            _resolved[cell] = next;
            if (changed) TileChanged?.Invoke(cell, next);

            // Self-healing propagation: any solved neighbour whose joining profile disagrees is queued again.
            for (int side = 0; side < 4; side++)
            {
                Neighbor neighbor = _neighbors[cell.QuadIndex, side];
                if (neighbor.Quad < 0) continue;
                var neighborCell = new CellAddress(neighbor.Quad, cell.HeightStep);
                if (_resolved.TryGetValue(neighborCell, out ResolvedTile adjacent) &&
                    adjacent.Piece.Profile(neighbor.Side) != chosen.Profile(side)) Enqueue(neighborCell);
            }
            if (cell.HeightStep > 0)
            {
                var below = new CellAddress(cell.QuadIndex, cell.HeightStep - 1);
                if (_resolved.TryGetValue(below, out ResolvedTile lower) &&
                    lower.Piece.TopProfile != chosen.BottomProfile) Enqueue(below);
            }
            var above = new CellAddress(cell.QuadIndex, cell.HeightStep + 1);
            if (_resolved.TryGetValue(above, out ResolvedTile upper) &&
                upper.Piece.BottomProfile != chosen.TopProfile) Enqueue(above);
        }

        /// <summary>Profiles follow occupancy: 1 joins a solid neighbour (block or gate) when this cell is drawn.</summary>
        private Expectation Expect(CellAddress cell, bool occupied)
        {
            if (!occupied) return new Expectation(0, 0, 0);
            byte sides = 0;
            for (int side = 0; side < 4; side++)
            {
                Neighbor neighbor = _neighbors[cell.QuadIndex, side];
                if (neighbor.Quad >= 0 && _state.IsSolid(new CellAddress(neighbor.Quad, cell.HeightStep)))
                    sides |= (byte)(1 << side);
            }
            int top = _state.IsSolid(new CellAddress(cell.QuadIndex, cell.HeightStep + 1)) ? 1 : 0;
            int bottom = cell.HeightStep > 0 && _state.IsSolid(new CellAddress(cell.QuadIndex, cell.HeightStep - 1)) ? 1 : 0;
            return new Expectation(sides, bottom, top);
        }

        private static bool Matches(TilePieceDefinition candidate, Expectation expected) =>
            candidate.SideProfiles == expected.Sides && candidate.BottomProfile == expected.Bottom &&
            candidate.TopProfile == expected.Top;

        private float CostJitter(CellAddress cell, string pieceId)
        {
            int[] quad = _grid.Quads[cell.QuadIndex];
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < 4; i++) centre += _grid.Vertices[quad[i]];
            centre *= 0.25f;
            unchecked
            {
                uint hash = (uint)_settings.Seed ^ 2166136261u;
                hash = (hash ^ (uint)Mathf.RoundToInt(centre.x * 1000f)) * 16777619u;
                hash = (hash ^ (uint)Mathf.RoundToInt(centre.y * 1000f)) * 16777619u;
                hash = (hash ^ (uint)cell.HeightStep) * 16777619u;
                foreach (char character in pieceId) hash = (hash ^ character) * 16777619u;
                hash ^= hash >> 16;
                return hash / (float)uint.MaxValue * _settings.CostJitter;
            }
        }
    }
}
