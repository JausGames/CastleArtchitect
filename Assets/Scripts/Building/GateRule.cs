using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;
using CastleArchitect.Pathfinding;

namespace CastleArchitect.Building
{
    /// <summary>What <see cref="GateRule.Compute"/> found: whether a closed wall shuts the keep in, and the blocks of that wall.</summary>
    public sealed class ClosedWall
    {
        /// <summary>The answer for a castle whose keep the enemy can walk to.</summary>
        public static readonly ClosedWall Open = new ClosedWall(false, Array.Empty<int>());

        /// <summary>
        /// Whether a ring of castle blocks with no gate in it leaves no way from the board edge to the keep (story 081). False
        /// when only water or terrain cuts the keep off: that is <c>SiegeDirector.CutOffByWater</c>, not a missing gate.
        /// </summary>
        public bool NeedsGate { get; }

        /// <summary>
        /// The grid points of the blocks that close the keep in, lowest index first: the blocks joined, through blocks, water or
        /// rock, both to the keep's side and to the outside. Empty when <see cref="NeedsGate"/> is false.
        /// </summary>
        public IReadOnlyList<int> Ring { get; }

        /// <summary>Create a result.</summary>
        public ClosedWall(bool needsGate, IReadOnlyList<int> ring)
        {
            NeedsGate = needsGate;
            Ring = ring ?? throw new ArgumentNullException(nameof(ring));
        }
    }

    /// <summary>
    /// A closed wall needs a gate (story 081, <c>design/game-brief.md</c> item 37). Pure and static, next to <see cref="MoatRule"/>
    /// and <see cref="AccessRule"/>. A walker crosses open ground, gates, gatehouses and drawbridges without breaking anything,
    /// and takes the steps the enemy pathfinder allows (<see cref="EnemyPathfinder.IsImpassableStep"/>: no open water, rock or
    /// climb of more than one level). When no such way leads from the board edge to the keep, the blocks in the way form a
    /// closed wall, and Test is refused until a gate opens it. Placement is never refused for this: the player may close the
    /// ring and open a gate next. Any gap in the ring is a way in, so nested rings each need one (AC-2).
    /// </summary>
    public static class GateRule
    {
        /// <summary>
        /// Whether the castle's keep is closed in by blocks with no gate, and which blocks. Reads the blocks, columns, stairs,
        /// water, bridges and terrain as they stand now; three floods over the grid points, so it runs on every castle change.
        /// </summary>
        public static ClosedWall Compute(VertexCastleState castle)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            QuadTopology topology = castle.Topology;
            int count = topology.VertexCount;
            int keep = castle.KeepVertex.VertexIndex;

            // Walkable: crossed without breaking anything. Barrier: never walked, whatever is built (a block, water or rock).
            // A block is what the pathfinder makes a walker break (EnemyPathfinder's kinds Wall, Tower, House, Column and the
            // stair it counts as a wall): a placed block other than the keep, a support column or a derived stair at ground
            // level. Every other ground point (empty, gate, gatehouse, drawbridge, keep) is walkable unless it is rock or open
            // water. Read straight from the castle, not through the shape classifier, which would cost the gate search per point.
            var walkable = new bool[count];
            var block = new bool[count];
            var ground = new int[count];
            var rock = new bool[count];
            var stair = new bool[count];
            for (int v = 0; v < count; v++)
            {
                var address = new VertexAddress(v, 0);
                rock[v] = castle.IsRock(v);
                stair[v] = castle.IsStair(address);
                bool stone = v != keep && rock[v];
                block[v] = !stone && v != keep && (castle.Contains(address) || castle.IsColumn(address) || stair[v]);
                walkable[v] = !stone && !block[v] && !castle.IsOpenWater(v);
                ground[v] = castle.GroundLevel(v);
            }

            var queue = new Queue<int>();
            var outside = new bool[count];
            for (int v = 0; v < count; v++)
                if (topology.IsBorderVertex(v) && walkable[v]) Mark(outside, queue, v);
            Flood(castle, walkable, ground, rock, outside, queue);
            if (outside[keep]) return ClosedWall.Open;

            var inside = new bool[count];
            Mark(inside, queue, keep);
            Flood(castle, walkable, ground, rock, inside, queue);

            // The wall that shuts the keep in: barriers joined, through barriers, to the keep's side, and joined to the outside (or
            // the border) through barriers and through ground that neither side reaches (the yard between two closed rings). A
            // gated inner ring touches only the keep's side and is left out, as is a ring with nothing to do with it. Of nested
            // rings with no gate the one nearest the keep is marked; once it has a gate, the next one out is.
            // A stair is derived, never built: it neither joins two walls nor is marked. Water and rock join a wall but are not marked.
            var conducts = new bool[count];
            var outward = new bool[count];
            for (int v = 0; v < count; v++)
            {
                conducts[v] = !walkable[v] && !stair[v];
                outward[v] = conducts[v] || (walkable[v] && !outside[v] && !inside[v]);
            }
            var fromOutside = new bool[count];
            for (int v = 0; v < count; v++)
                if (conducts[v] && (topology.IsBorderVertex(v) || Touches(topology, v, outside))) Mark(fromOutside, queue, v);
            Spread(topology, outward, fromOutside, queue);
            var fromInside = new bool[count];
            for (int v = 0; v < count; v++)
                if (conducts[v] && Touches(topology, v, inside)) Mark(fromInside, queue, v);
            Spread(topology, conducts, fromInside, queue);

            var ring = new List<int>();
            for (int v = 0; v < count; v++)
                if (block[v] && fromOutside[v] && fromInside[v]) ring.Add(v);
            return ring.Count == 0 ? ClosedWall.Open : new ClosedWall(true, ring);
        }

        // Spreads `reached` over walkable points joined by steps a walker may take both ways (a step off open water never happens).
        private static void Flood(VertexCastleState castle, bool[] walkable, int[] ground, bool[] rock, bool[] reached,
            Queue<int> queue)
        {
            while (queue.Count > 0)
            {
                int vertex = queue.Dequeue();
                foreach (int next in castle.Topology.GetVertexNeighbors(vertex))
                    if (walkable[next] && !reached[next] &&
                        !EnemyPathfinder.IsImpassableStep(castle, vertex, next, ground, rock) &&
                        !EnemyPathfinder.IsImpassableStep(castle, next, vertex, ground, rock))
                        Mark(reached, queue, next);
            }
        }

        // Spreads `reached` along grid edges over the points `through` lets it cross.
        private static void Spread(QuadTopology topology, bool[] through, bool[] reached, Queue<int> queue)
        {
            while (queue.Count > 0)
                foreach (int next in topology.GetVertexNeighbors(queue.Dequeue()))
                    if (through[next] && !reached[next]) Mark(reached, queue, next);
        }

        private static void Mark(bool[] set, Queue<int> queue, int vertex)
        {
            set[vertex] = true;
            queue.Enqueue(vertex);
        }

        private static bool Touches(QuadTopology topology, int vertex, bool[] set)
        {
            foreach (int next in topology.GetVertexNeighbors(vertex))
                if (set[next]) return true;
            return false;
        }
    }
}
