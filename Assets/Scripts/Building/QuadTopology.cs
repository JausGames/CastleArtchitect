using System;
using System.Collections.Generic;
using CastleArchitect.Grid;

namespace CastleArchitect.Building
{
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
        Keep,
        /// <summary>A derived support column (story 040): a point with no block that holds up the block above it. Never placed or saved.</summary>
        Column,
        /// <summary>A gate whose two wall sides each end in a tower within one grid point (story 017). Inferred, never placed.</summary>
        Gatehouse,
        /// <summary>A derived stair (story 020): an empty ground point from which a run of walkways is reached. Never placed or saved.</summary>
        Stair,
        /// <summary>A derived drawbridge (story 029) that is not broken, on the water point it spans. Never placed or saved.</summary>
        Drawbridge
    }

    /// <summary>Vertex-to-quad and quad-to-quad adjacency of a grid, plus which vertices lie on its border.</summary>
    public sealed class QuadTopology
    {
        private readonly GridData _grid;
        private readonly int[,] _neighbors;
        private readonly List<int>[] _vertexQuads;
        private readonly bool[] _border;
        private readonly int[][] _vertexNeighbors;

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
            _vertexNeighbors = new int[grid.Vertices.Count][];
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
        /// entries, first and last are not adjacent). The direction of travel follows the first incident quad. The array is worked
        /// out once per vertex and shared: copy it before changing it.
        /// </summary>
        public int[] GetVertexNeighbors(int vertex) =>
            _vertexNeighbors[vertex] ?? (_vertexNeighbors[vertex] = FindVertexNeighbors(vertex));

        private int[] FindVertexNeighbors(int vertex)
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
}
