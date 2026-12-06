using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// Shape classification of a block on a grid point (story 033, <c>design/game-brief.md</c>: "the shape is always
    /// inferred"). Pure and static. The neighbours of a vertex are the vertices joined to it by a grid edge, read at the same
    /// level (<see cref="QuadTopology.GetVertexNeighbors"/>). Keep: the keep. Tower: no occupied neighbour, or the
    /// supporting column under a tower. House: every existing neighbour occupied, and at least
    /// <see cref="MinimumHouseNeighbors"/>. Wall: any other block. Gate: an empty level-0 vertex with exactly two Wall
    /// neighbours that are not adjacent in the cyclic order. Levels above a house are houses (story 003c).
    /// </summary>
    public static class VertexClassifier
    {
        /// <summary>A vertex with fewer neighbours than this (a border corner) is never a house.</summary>
        public const int MinimumHouseNeighbors = 3;

        /// <summary>Classify the vertex at one level. Rocks are never built on, so they classify as empty and never gates.</summary>
        public static CellShape Classify(VertexCastleState state, VertexAddress vertex)
        {
            if (!state.TryGetBlock(vertex, out BlockRecord block))
            {
                if (state.IsColumn(vertex)) return CellShape.Column; // a ground column is never a gate: it blocks the way
                return IsGate(state, vertex) ? CellShape.Gate : CellShape.Empty;
            }
            if (block.TypeId == state.KeepTypeId) return CellShape.Keep;

            CellShape shape = ClassifyBase(state, vertex);
            if (shape != CellShape.Wall) return shape;

            // A narrow wall cannot support a wider tower crown: the whole column under an isolated upper tower is tower.
            for (int level = vertex.Level + 1; IsBlock(state, new VertexAddress(vertex.VertexIndex, level)); level++)
                if (ClassifyBase(state, new VertexAddress(vertex.VertexIndex, level)) == CellShape.Tower)
                    return CellShape.Tower;
            return CellShape.Wall;
        }

        // A block that is not the keep.
        private static bool IsBlock(VertexCastleState state, VertexAddress vertex) =>
            state.TryGetBlock(vertex, out BlockRecord block) && block.TypeId != state.KeepTypeId;

        // Tower, House or Wall from the same-level neighbours (and the house below), without the supporting-column rule.
        private static CellShape ClassifyBase(VertexCastleState state, VertexAddress vertex)
        {
            if (vertex.Level > 0)
            {
                var below = new VertexAddress(vertex.VertexIndex, vertex.Level - 1);
                if (IsBlock(state, below) && ClassifyBase(state, below) == CellShape.House) return CellShape.House;
            }

            int[] neighbors = state.Topology.GetVertexNeighbors(vertex.VertexIndex);
            int occupied = 0;
            foreach (int neighbor in neighbors)
                if (state.Contains(new VertexAddress(neighbor, vertex.Level))) occupied++;
            if (occupied == 0) return CellShape.Tower;
            return occupied == neighbors.Length && neighbors.Length >= MinimumHouseNeighbors
                ? CellShape.House : CellShape.Wall;
        }

        // Empty, level 0, exactly two Wall neighbours, not adjacent in the cyclic order.
        private static bool IsGate(VertexCastleState state, VertexAddress vertex)
        {
            if (vertex.Level != 0 || state.IsRock(vertex.VertexIndex)) return false;
            int[] neighbors = state.Topology.GetVertexNeighbors(vertex.VertexIndex);
            int firstWall = -1, secondWall = -1;
            for (int i = 0; i < neighbors.Length; i++)
            {
                var address = new VertexAddress(neighbors[i], 0);
                if (!IsBlock(state, address) || ClassifyBase(state, address) != CellShape.Wall) continue;
                if (firstWall < 0) firstWall = i;
                else if (secondWall < 0) secondWall = i;
                else return false;
            }
            if (secondWall < 0) return false;
            if (secondWall - firstWall == 1) return false;
            bool closedRing = !state.Topology.IsBorderVertex(vertex.VertexIndex);
            return !(closedRing && firstWall == 0 && secondWall == neighbors.Length - 1);
        }
    }
}
