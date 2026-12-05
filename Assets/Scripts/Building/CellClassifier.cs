using System;
using System.Collections.Generic;
using CastleArchitect.Grid;

namespace CastleArchitect.Building
{
    /// <summary>What a cell holds, as far as shape classification is concerned.</summary>
    public enum CellOccupant { Empty, Block, Keep }

    /// <summary>The shape a cell takes from its context at its own level (brief MVP item 3).</summary>
    public enum CellShape
    {
        /// <summary>Nothing is built or implied here.</summary>
        Empty,
        /// <summary>An isolated block, or the solid supporting column beneath one.</summary>
        Tower,
        /// <summary>A surrounded block or an upper level supported by a house.</summary>
        House,
        /// <summary>A block that is neither tower nor house: a thin line, corner or junction.</summary>
        Wall,
        /// <summary>An empty ground-level cell with wall cells on two opposite sides: a closed door.</summary>
        Gate,
        /// <summary>The singular keep. It keeps its own piece and is never classified further.</summary>
        Keep
    }

    /// <summary>Vertex-to-quad and quad-to-quad adjacency of a grid, plus which vertices lie on its border.</summary>
    public sealed class QuadTopology
    {
        private readonly GridData _grid;
        private readonly int[,] _neighbors;
        private readonly List<int>[] _vertexQuads;
        private readonly bool[] _border;

        /// <summary>Number of quads in the source grid.</summary>
        public int QuadCount => _grid.Quads.Count;

        /// <summary>Number of vertices (grid points) in the source grid.</summary>
        public int VertexCount => _border.Length;

        /// <summary>Build adjacency for a grid. An edge used by one quad is a border edge.</summary>
        public QuadTopology(GridData grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _neighbors = new int[grid.Quads.Count, 4];
            _vertexQuads = new List<int>[grid.Vertices.Count];
            _border = new bool[grid.Vertices.Count];
            for (int i = 0; i < _vertexQuads.Length; i++) _vertexQuads[i] = new List<int>();

            var edgeOwners = new Dictionary<long, KeyValuePair<int, int>>();
            for (int q = 0; q < grid.Quads.Count; q++)
            {
                int[] quad = grid.Quads[q];
                for (int side = 0; side < 4; side++)
                {
                    _neighbors[q, side] = -1;
                    _vertexQuads[quad[side]].Add(q);
                    int a = quad[side], b = quad[(side + 1) % 4];
                    long key = ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
                    if (!edgeOwners.TryGetValue(key, out KeyValuePair<int, int> owner))
                        edgeOwners.Add(key, new KeyValuePair<int, int>(q, side));
                    else
                    {
                        _neighbors[q, side] = owner.Key;
                        _neighbors[owner.Key, owner.Value] = q;
                        edgeOwners.Remove(key);
                    }
                }
            }
            // Whatever is left in the map is an edge used by exactly one quad.
            foreach (KeyValuePair<long, KeyValuePair<int, int>> open in edgeOwners)
            {
                int[] quad = grid.Quads[open.Value.Key];
                _border[quad[open.Value.Value]] = true;
                _border[quad[(open.Value.Value + 1) % 4]] = true;
            }
        }

        /// <summary>Quad across canonical side 0-3, or -1 on the grid border.</summary>
        public int GetNeighbor(int quad, int side) => _neighbors[quad, side];

        /// <summary>Every quad that has this vertex as a corner.</summary>
        public IReadOnlyList<int> GetVertexQuads(int vertex) => _vertexQuads[vertex];

        /// <summary>
        /// The vertices joined to <paramref name="vertex"/> by a grid edge, in cyclic order around it (story 033). Found by
        /// walking the incident quads across their shared edges, so it is exact on skewed quads. An interior vertex gives a
        /// closed ring (valence-many entries, last is adjacent to first); a border vertex gives an open chain (valence + 1
        /// entries, first and last are not adjacent). The direction of travel follows the first incident quad.
        /// </summary>
        public int[] GetVertexNeighbors(int vertex)
        {
            IReadOnlyList<int> quads = _vertexQuads[vertex];
            int count = quads.Count;
            if (count == 0) return new int[0];

            // Per incident quad, the two corners next to the vertex (its two grid edges at this vertex).
            var first = new int[count];
            var second = new int[count];
            for (int i = 0; i < count; i++)
            {
                int[] corners = _grid.Quads[quads[i]];
                int at = Array.IndexOf(corners, vertex);
                first[i] = corners[(at + 3) % 4];
                second[i] = corners[(at + 1) % 4];
            }

            // An open chain starts at the edge used by only one incident quad.
            int startQuad = 0, startVertex = first[0];
            if (_border[vertex])
            {
                for (int i = 0; i < count; i++)
                {
                    if (UsedOnce(first, second, first[i])) { startQuad = i; startVertex = first[i]; break; }
                    if (UsedOnce(first, second, second[i])) { startQuad = i; startVertex = second[i]; break; }
                }
            }

            var result = new List<int>(count + 1);
            int quad = startQuad, current = startVertex;
            while (true)
            {
                result.Add(current);
                int next = first[quad] == current ? second[quad] : first[quad];
                int other = -1;
                for (int j = 0; j < count; j++)
                    if (j != quad && (first[j] == next || second[j] == next)) { other = j; break; }
                if (other < 0) { result.Add(next); break; }
                if (other == startQuad) break;
                quad = other;
                current = next;
            }
            return result.ToArray();
        }

        private static bool UsedOnce(int[] first, int[] second, int vertex)
        {
            int uses = 0;
            for (int i = 0; i < first.Length; i++)
            {
                if (first[i] == vertex) uses++;
                if (second[i] == vertex) uses++;
            }
            return uses == 1;
        }

        /// <summary>Whether the vertex lies on the grid border. Border vertices never count as surrounded.</summary>
        public bool IsBorderVertex(int vertex) => _border[vertex];

        /// <summary>The four vertex indices of a quad in canonical order.</summary>
        public int[] GetCorners(int quad) => _grid.Quads[quad];

        /// <summary>
        /// The quad's ground level (story 028): the <c>HeightStep</c> of a block standing on its terrain. 0 on a flat map.
        /// </summary>
        public int GroundLevel(int quad) => _grid.TerrainLevel(quad);

        /// <summary>Whether the quad is a rock outcrop (story 028): unbuildable and impassable.</summary>
        public bool IsRock(int quad) => _grid.IsRock(quad);
    }

    /// <summary>
    /// The single pure classification function shared by the tile solver and <see cref="CastleState"/>.
    /// Implements brief MVP item 3 and story 003c: same-level neighbours determine the base
    /// form, while isolated upper towers widen their wall support down to the ground.
    /// </summary>
    public static class CellClassifier
    {
        /// <summary>Three irregular quads can enclose as much floor area as four regular ones.</summary>
        public const int MinimumHouseVertexValence = 3;

        /// <summary>Classify one cell from its neighbors and vertical support; gates occur only at height zero.</summary>
        public static CellShape Classify(QuadTopology topology, Func<CellAddress, CellOccupant> occupant, CellAddress cell)
        {
            switch (occupant(cell))
            {
                case CellOccupant.Keep: return CellShape.Keep;
                case CellOccupant.Block: return ClassifyBlock(topology, occupant, cell);
                default: return IsGate(topology, occupant, cell) ? CellShape.Gate : CellShape.Empty;
            }
        }

        /// <summary>
        /// An open, empty ground cell with wall cells across canonical sides i and i + 2. The ground cell is the one on the
        /// quad's terrain (<see cref="QuadTopology.GroundLevel"/>, story 028); its neighbours are read on the same level.
        /// A rock is never a gate.
        /// </summary>
        public static bool IsGate(QuadTopology topology, Func<CellAddress, CellOccupant> occupant, CellAddress cell)
        {
            if (cell.HeightStep != topology.GroundLevel(cell.QuadIndex) || topology.IsRock(cell.QuadIndex) ||
                occupant(cell) != CellOccupant.Empty) return false;
            int level = cell.HeightStep;
            for (int side = 0; side < 2; side++)
            {
                int first = topology.GetNeighbor(cell.QuadIndex, side);
                int second = topology.GetNeighbor(cell.QuadIndex, side + 2);
                if (first < 0 || second < 0) continue;
                int openA = topology.GetNeighbor(cell.QuadIndex, (side + 1) % 4);
                int openB = topology.GetNeighbor(cell.QuadIndex, (side + 3) % 4);
                if ((openA >= 0 && occupant(new CellAddress(openA, level)) != CellOccupant.Empty) ||
                    (openB >= 0 && occupant(new CellAddress(openB, level)) != CellOccupant.Empty)) continue;
                if (IsWall(topology, occupant, new CellAddress(first, level)) &&
                    IsWall(topology, occupant, new CellAddress(second, level))) return true;
            }
            return false;
        }

        private static bool IsWall(QuadTopology topology, Func<CellAddress, CellOccupant> occupant, CellAddress cell) =>
            occupant(cell) == CellOccupant.Block && ClassifyBaseBlock(topology, occupant, cell) == CellShape.Wall;

        private static CellShape ClassifyBlock(QuadTopology topology, Func<CellAddress, CellOccupant> occupant, CellAddress cell)
        {
            CellShape shape = ClassifyBaseBlock(topology, occupant, cell);
            if (shape != CellShape.Wall) return shape;

            // A narrow wall cannot support a wider tower crown. When any occupied level
            // above this wall is an isolated tower, render the whole supporting column
            // as tower masonry, including wall junctions and the ground-level base.
            for (int level = cell.HeightStep + 1;
                 occupant(new CellAddress(cell.QuadIndex, level)) == CellOccupant.Block; level++)
                if (ClassifyBaseBlock(topology, occupant,
                    new CellAddress(cell.QuadIndex, level)) == CellShape.Tower)
                    return CellShape.Tower;
            return CellShape.Wall;
        }

        private static CellShape ClassifyBaseBlock(QuadTopology topology,
            Func<CellAddress, CellOccupant> occupant, CellAddress cell)
        {
            // Upper blocks inherit the house family from their support. A lone roof room or
            // narrow upper wing should finish with a roof, not a battlement or tower crown.
            if (cell.HeightStep > 0)
            {
                var below = new CellAddress(cell.QuadIndex, cell.HeightStep - 1);
                if (occupant(below) == CellOccupant.Block &&
                    ClassifyBaseBlock(topology, occupant, below) == CellShape.House)
                    return CellShape.House;
            }

            int neighborCount = 0;
            for (int side = 0; side < 4; side++)
            {
                int neighbor = topology.GetNeighbor(cell.QuadIndex, side);
                if (neighbor >= 0 &&
                    occupant(new CellAddress(neighbor, cell.HeightStep)) != CellOccupant.Empty)
                    neighborCount++;
            }
            if (neighborCount == 0) return CellShape.Tower;

            return BelongsToHouseRegion(topology, occupant, cell) ? CellShape.House : CellShape.Wall;
        }

        private static bool BelongsToHouseRegion(QuadTopology topology,
            Func<CellAddress, CellOccupant> occupant, CellAddress target)
        {
            // Build the occupied component once. Keep dense floor cores, then peel off
            // unsupported ends. This leaves narrow links between house cores intact
            // while a wall branch with a free end stays defensive masonry.
            var component = new HashSet<int> { target.QuadIndex };
            var frontier = new Queue<int>();
            frontier.Enqueue(target.QuadIndex);
            while (frontier.Count > 0)
            {
                int quad = frontier.Dequeue();
                for (int side = 0; side < 4; side++)
                {
                    int next = topology.GetNeighbor(quad, side);
                    if (next >= 0 && !component.Contains(next) &&
                        occupant(new CellAddress(next, target.HeightStep)) == CellOccupant.Block &&
                        component.Add(next)) frontier.Enqueue(next);
                }
            }

            var cores = new HashSet<int>();
            foreach (int quad in component)
                if (IsHouseCore(topology, occupant, new CellAddress(quad, target.HeightStep)))
                    cores.Add(quad);
            if (cores.Count == 0) return false;

            var degree = new Dictionary<int, int>();
            var ends = new Queue<int>();
            foreach (int quad in component)
            {
                int neighbors = 0;
                for (int side = 0; side < 4; side++)
                    if (component.Contains(topology.GetNeighbor(quad, side))) neighbors++;
                degree.Add(quad, neighbors);
                if (neighbors <= 1 && !cores.Contains(quad)) ends.Enqueue(quad);
            }
            while (ends.Count > 0)
            {
                int quad = ends.Dequeue();
                if (!component.Remove(quad)) continue;
                for (int side = 0; side < 4; side++)
                {
                    int next = topology.GetNeighbor(quad, side);
                    if (!component.Contains(next)) continue;
                    int remaining = --degree[next];
                    if (remaining <= 1 && !cores.Contains(next)) ends.Enqueue(next);
                }
            }
            return component.Contains(target.QuadIndex);
        }

        private static bool IsHouseCore(QuadTopology topology,
            Func<CellAddress, CellOccupant> occupant, CellAddress cell)
        {
            if (TouchesCourtyard(topology, occupant, cell)) return true;
            foreach (int vertex in topology.GetCorners(cell.QuadIndex))
            {
                if (topology.IsBorderVertex(vertex) ||
                    topology.GetVertexQuads(vertex).Count < MinimumHouseVertexValence) continue;
                bool surrounded = true;
                foreach (int quad in topology.GetVertexQuads(vertex))
                    if (occupant(new CellAddress(quad, cell.HeightStep)) == CellOccupant.Empty)
                    { surrounded = false; break; }
                if (surrounded) return true;
            }
            return false;
        }

        /// <summary>
        /// A fully enclosed one-cell void with a two-cell-thick occupied ring is a courtyard,
        /// rather than a gate cut into four walls. The ring's cells become one house footprint.
        /// </summary>
        public static bool IsCourtyardHole(QuadTopology topology,
            Func<CellAddress, CellOccupant> occupant, CellAddress hole)
        {
            if (occupant(hole) != CellOccupant.Empty) return false;
            for (int side = 0; side < 4; side++)
            {
                int first = topology.GetNeighbor(hole.QuadIndex, side);
                if (first < 0 || occupant(new CellAddress(first, hole.HeightStep)) != CellOccupant.Block)
                    return false;
                for (int outerSide = 0; outerSide < 4; outerSide++)
                {
                    int second = topology.GetNeighbor(first, outerSide);
                    if (second < 0 || (second != hole.QuadIndex &&
                        occupant(new CellAddress(second, hole.HeightStep)) != CellOccupant.Block))
                        return false;
                }
            }
            return true;
        }

        public static bool TouchesCourtyard(QuadTopology topology,
            Func<CellAddress, CellOccupant> occupant, CellAddress cell)
        {
            for (int side = 0; side < 4; side++)
            {
                int first = topology.GetNeighbor(cell.QuadIndex, side);
                if (first < 0) continue;
                if (IsCourtyardHole(topology, occupant, new CellAddress(first, cell.HeightStep)))
                    return true;
                for (int outerSide = 0; outerSide < 4; outerSide++)
                {
                    int second = topology.GetNeighbor(first, outerSide);
                    if (second >= 0 && IsCourtyardHole(topology, occupant,
                        new CellAddress(second, cell.HeightStep))) return true;
                }
            }
            return false;
        }
    }

}
