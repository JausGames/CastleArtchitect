using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// Shape classification of a block on a grid point (story 033, <c>design/game-brief.md</c>: "the shape is always
    /// inferred"). Pure and static. The neighbours of a vertex are the vertices joined to it by a grid edge, read at the same
    /// level (<see cref="QuadTopology.GetVertexNeighbors"/>). Keep: the keep. Tower: no occupied neighbour, or the
    /// supporting column under a tower. House: every existing neighbour occupied, and at least
    /// <see cref="MinimumHouseNeighbors"/>. Wall: any other block. Gate: an empty level-0 vertex with exactly two Wall
    /// neighbours that are not adjacent in the cyclic order. Levels above a house are houses (story 003c). Column and Stair:
    /// an empty vertex that holds a derived support column (story 040) or stair (story 020). Drawbridge: a water point under a
    /// derived drawbridge that is not broken (story 029); any other water point is Empty.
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
                if (state.IsStair(vertex)) return CellShape.Stair; // nor is a stair that still stands when the siege opens a gap
                if (state.IsDrawbridge(vertex)) return CellShape.Drawbridge; // story 029: over water, which is never a gate
                if (!TryFindGateWalls(state, vertex, out int wallA, out int wallB)) return CellShape.Empty;
                return HasTowerOnBothSides(state, vertex.VertexIndex, wallA, wallB, out _, out _)
                    ? CellShape.Gatehouse : CellShape.Gate;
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

        /// <summary>Whether <paramref name="shape"/> is a gate or a gatehouse: an empty point the enemy breaks through.</summary>
        public static bool IsGateway(CellShape shape) => shape == CellShape.Gate || shape == CellShape.Gatehouse;

        /// <summary>
        /// The two wall points that frame the gatehouse at <paramref name="vertex"/> and the tower that ends each wall side
        /// (story 017): the wall point itself when it is tower masonry, otherwise its neighbour along the wall that is. False
        /// when the vertex is not a gatehouse. Used by the siege for the frame that falls and the towers that fire.
        /// </summary>
        public static bool TryGetGatehouse(VertexCastleState state, VertexAddress vertex, out int wallA, out int wallB,
            out int towerA, out int towerB)
        {
            wallA = wallB = towerA = towerB = -1;
            return !state.Contains(vertex) && !state.IsColumn(vertex) && !state.IsStair(vertex) &&
                TryFindGateWalls(state, vertex, out wallA, out wallB) &&
                HasTowerOnBothSides(state, vertex.VertexIndex, wallA, wallB, out towerA, out towerB);
        }

        /// <summary>
        /// Whether the ground point <paramref name="vertex"/> has exactly two opposite wall neighbours, so that it is a gate or
        /// gatehouse while it is empty. Ignores what stands on the point itself.
        /// </summary>
        public static bool IsBetweenGateWalls(VertexCastleState state, int vertex) =>
            TryFindGateWalls(state, new VertexAddress(vertex, 0), out _, out _);

        /// <summary>
        /// The two wall points that frame the gate or gatehouse at ground point <paramref name="vertex"/> (story 030 decor): the
        /// same pair <see cref="Classify"/> uses. False when the empty ground point is not between two gate walls. Changes no rule.
        /// </summary>
        public static bool TryGetGateWalls(VertexCastleState state, int vertex, out int wallA, out int wallB) =>
            TryFindGateWalls(state, new VertexAddress(vertex, 0), out wallA, out wallB);

        // A wall side ends in a tower: the wall point is tower masonry, or so is a ground block next to it (not the gate).
        private static bool HasTowerOnBothSides(VertexCastleState state, int gate, int wallA, int wallB, out int towerA,
            out int towerB) =>
            (towerA = FindTower(state, gate, wallA)) >= 0 & (towerB = FindTower(state, gate, wallB)) >= 0;

        private static int FindTower(VertexCastleState state, int gate, int wall)
        {
            if (Classify(state, new VertexAddress(wall, 0)) == CellShape.Tower) return wall;
            foreach (int next in state.Topology.GetVertexNeighbors(wall))
            {
                var address = new VertexAddress(next, 0);
                if (next != gate && IsBlock(state, address) && Classify(state, address) == CellShape.Tower) return next;
            }
            return -1;
        }

        // Empty and dry, level 0, exactly two Wall neighbours, not adjacent in the cyclic order.
        private static bool TryFindGateWalls(VertexCastleState state, VertexAddress vertex, out int wallA, out int wallB)
        {
            wallA = wallB = -1;
            if (vertex.Level != 0 || state.IsRock(vertex.VertexIndex) || state.IsWater(vertex.VertexIndex)) return false;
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
            if (closedRing && firstWall == 0 && secondWall == neighbors.Length - 1) return false;
            wallA = neighbors[firstWall];
            wallB = neighbors[secondWall];
            return true;
        }
    }
}
