using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using UnityEngine;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// Dijkstra over the grid-point graph of the dual-grid castle (story 036): nodes are grid vertices, edges are grid
    /// edges (<see cref="QuadTopology.GetVertexNeighbors"/>). Blocks are traversable at their break cost, so a single
    /// search finds either a walkable route or the cheapest place to break through. A vertex's kind is the shape of its
    /// ground-level block (<see cref="VertexClassifier"/>). With terrain (story 028) a step up one level adds
    /// <see cref="PathfindingSettings.UphillCost"/>, while a step of two or more levels (up or down) and a step onto a
    /// rock are impassable. So is water (story 029), which is entered only where a drawbridge spans it, from one of the
    /// bridge's two ends to the other. Ties resolve by (cost, vertex index), so the same castle always gives the same path.
    /// </summary>
    public static class EnemyPathfinder
    {
        /// <summary>Most terrain levels a walker climbs or descends in one step (story 028).</summary>
        public const int MaximumClimb = 1;

        /// <summary>
        /// Cost of an impassable step (a rock, water, or a climb of more than <see cref="MaximumClimb"/> levels). It is
        /// <see cref="PathfindingSettings.MaximumCost"/>, like an infinite block cost, so it is taken only when no other
        /// route reaches the keep at all and a path is still always found.
        /// </summary>
        public const float ImpassableCost = PathfindingSettings.MaximumCost;

        /// <summary>
        /// Find the cheapest route from any border vertex to the keep's vertex. Costs are paid when entering a vertex,
        /// including the starting border vertex. The keep's vertex is always the destination and costs nothing, whatever
        /// height it stands at. Serialized costs are clamped to [<see cref="PathfindingSettings.MinimumCost"/>,
        /// <see cref="PathfindingSettings.MaximumCost"/>] (NaN becomes the minimum), so an infinite cost acts as a
        /// near-impassable block and a path is always found.
        /// </summary>
        public static EnemyPath FindPath(VertexCastleState castle, PathfindingSettings settings) => FindPath(castle, settings, -1, null);

        /// <summary>
        /// As the border overload, but for a walker standing on grid point <paramref name="start"/> (story 029: walkers on the field
        /// re-route from where they are, so none cuts across water). A negative start means any border vertex.
        /// </summary>
        public static EnemyPath FindPath(VertexCastleState castle, PathfindingSettings settings, int start) =>
            FindPath(castle, settings, start, null);

        /// <summary>
        /// As the overload with a start point, for a unit that may break only some blocks (story 072): a block of a kind
        /// <paramref name="canBreak"/> refuses costs <see cref="ImpassableCost"/>, so the route goes round it, and takes it only when no
        /// other route reaches the keep (the unit then stands in front of it). Null means every block may be broken.
        /// </summary>
        public static EnemyPath FindPath(VertexCastleState castle, PathfindingSettings settings, int start, Predicate<PathCellKind> canBreak) =>
            FindPath(castle, settings, start, canBreak, null);

        /// <summary>
        /// As the overload with a break rule, for a climber (story 073) when <paramref name="climb"/> is given: a wall point whose whole
        /// column is wall masonry (<see cref="ClimbHeight"/>), of up to <see cref="ClimbRule.MaxLevels"/> levels, costs the open-ground cost
        /// plus <see cref="ClimbRule.CostPerLevel"/> a level when that is cheaper than breaking it, and its step carries
        /// <see cref="PathStep.ClimbLevels"/>. Null climbs nothing, so the route is the one of the overload without it.
        /// </summary>
        public static EnemyPath FindPath(VertexCastleState castle, PathfindingSettings settings, int start, Predicate<PathCellKind> canBreak,
            ClimbRule? climb) => FindPath(castle, settings, start, canBreak, climb, -1);

        /// <summary>
        /// As the overload with a climb rule, toward grid point <paramref name="goal"/> instead of the keep (story 074: a unit raiding a
        /// building). A negative goal, or the keep's own point, is the keep: the route of the overload without it, unchanged. Otherwise the
        /// goal is the destination and, like the keep, costs nothing on entry, so <see cref="EnemyPath.TotalCost"/> is the cost of
        /// approaching it; its step keeps the kind of its block (and is never climbed), so the walker stops at attack range and strikes it;
        /// and the keep's point costs <see cref="ImpassableCost"/>, so no route passes through the keep.
        /// </summary>
        public static EnemyPath FindPath(VertexCastleState castle, PathfindingSettings settings, int start, Predicate<PathCellKind> canBreak,
            ClimbRule? climb, int goal)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            return FindPath(new PathGraph(castle, climb != null), settings, start, canBreak, climb, goal);
        }

        /// <summary>
        /// As the overload with a castle, on a <see cref="PathGraph"/> read from it beforehand (story 074): many searches on one unchanged
        /// castle (raids, returns) read its blocks once. The graph must have been built after the castle's last change, and with climb
        /// heights when <paramref name="climb"/> is given. Same routes as the overload with a castle.
        /// </summary>
        public static EnemyPath FindPath(PathGraph graph, PathfindingSettings settings, int start, Predicate<PathCellKind> canBreak,
            ClimbRule? climb, int goal) => Search(graph, settings, start, null, canBreak, climb, goal);

        /// <summary>
        /// As the overload with a climb rule, but seeded only from the grid points <paramref name="starts"/> (story 075: the border points of
        /// one side, <see cref="BoardSides.PointsOf"/>), each entered at its own cost. Seeded from every border point it is the route of the
        /// border overloads. At least one start is required.
        /// </summary>
        public static EnemyPath FindPath(VertexCastleState castle, PathfindingSettings settings, IReadOnlyList<int> starts,
            Predicate<PathCellKind> canBreak, ClimbRule? climb)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            if (starts == null || starts.Count == 0) throw new ArgumentException("a route needs at least one start point", nameof(starts));
            return Search(new PathGraph(castle, climb != null), settings, -1, starts, canBreak, climb, -1);
        }

        // The search behind every FindPath: from `starts` when given (story 075), else from `start`, else from every border point.
        private static EnemyPath Search(PathGraph graph, PathfindingSettings settings, int start, IReadOnlyList<int> starts,
            Predicate<PathCellKind> canBreak, ClimbRule? climb, int goal)
        {
            int destination = EntryCosts(graph, settings, canBreak, climb, goal, out float[] costs, out int[] climbs, out float uphill);
            VertexCastleState castle = graph.Castle;
            int count = graph.Count;
            PathCellKind[] kinds = graph.Kinds;
            int[] ground = graph.Ground;
            int[][] neighbors = graph.Neighbors;
            bool[] water = graph.Water;

            var distance = new float[count];
            var previous = new int[count];
            for (int v = 0; v < count; v++)
            {
                distance[v] = float.PositiveInfinity;
                previous[v] = -1;
            }

            // Ordered by cost, then vertex index, so equal-cost routes resolve the same way every run.
            var open = new SortedSet<(float cost, int vertex)>();
            if (starts != null)
                foreach (int v in starts)
                {
                    distance[v] = costs[v];
                    open.Add((distance[v], v));
                }
            else
                for (int v = 0; v < count; v++)
                {
                    if (start >= 0 ? v != start : !graph.Border[v]) continue;
                    distance[v] = costs[v];
                    open.Add((distance[v], v));
                }

            while (open.Count > 0)
            {
                (float cost, int vertex) = open.Min;
                open.Remove(open.Min);
                if (vertex == destination) break;
                foreach (int next in neighbors[vertex])
                {
                    float candidate = cost + costs[next] + StepCost(ground[vertex], ground[next], uphill) +
                        ((water[vertex] || water[next]) && !castle.WaterAllowsStep(vertex, next) ? ImpassableCost : 0f);
                    if (candidate >= distance[next]) continue;
                    if (!float.IsPositiveInfinity(distance[next])) open.Remove((distance[next], next));
                    distance[next] = candidate;
                    previous[next] = vertex;
                    open.Add((candidate, next));
                }
            }

            var steps = new List<PathStep>();
            for (int v = destination; v >= 0; v = previous[v]) steps.Add(new PathStep(v, kinds[v], ground[v], climbs[v]));
            steps.Reverse();
            return new EnemyPath(steps, distance[destination]);
        }

        /// <summary>
        /// Every grid point's cheapest route to one goal at once (story 074), by a search outward from the goal over the same costs as
        /// <see cref="FindPath(PathGraph, PathfindingSettings, int, Predicate{PathCellKind}, ClimbRule?, int)"/>: a negative goal (or the
        /// keep's point) is the keep; another goal costs nothing on entry and makes the keep impassable. One search serves every unit
        /// heading for that goal with the same rules (a group called to one raid, raiders going back to the keep together), where
        /// <c>FindPath</c> searches once per start. <see cref="PathField.PathFrom"/> costs what <c>FindPath</c> from the same start costs;
        /// between routes of equal cost it may pick another, always the same one for the same castle.
        /// </summary>
        public static PathField FieldToward(PathGraph graph, PathfindingSettings settings, Predicate<PathCellKind> canBreak, ClimbRule? climb,
            int goal)
        {
            int destination = EntryCosts(graph, settings, canBreak, climb, goal, out float[] costs, out int[] climbs, out float uphill);
            VertexCastleState castle = graph.Castle;
            int count = graph.Count;
            int[] ground = graph.Ground;
            bool[] water = graph.Water;

            // remaining[v]: cost from v to the goal, without v's own entry cost; next[v]: the step after v.
            var remaining = new float[count];
            var next = new int[count];
            for (int v = 0; v < count; v++)
            {
                remaining[v] = float.PositiveInfinity;
                next[v] = -1;
            }
            remaining[destination] = 0f;
            // A binary heap ordered by (cost, vertex), stale entries skipped when popped: the points settle in the same order as a sorted
            // set's, so ties resolve the same way every run, at a fraction of its cost (it searches the whole board).
            var open = new List<(float Cost, int Vertex)> { (0f, destination) };
            var settled = new bool[count];
            while (open.Count > 0)
            {
                (float cost, int vertex) = PopMin(open);
                if (settled[vertex] || cost > remaining[vertex]) continue;
                settled[vertex] = true;
                foreach (int from in graph.Neighbors[vertex])
                {
                    if (settled[from]) continue;
                    // Stepping from `from` onto `vertex`, as FindPath prices it.
                    float candidate = cost + costs[vertex] + StepCost(ground[from], ground[vertex], uphill) +
                        ((water[from] || water[vertex]) && !castle.WaterAllowsStep(from, vertex) ? ImpassableCost : 0f);
                    if (candidate >= remaining[from]) continue;
                    remaining[from] = candidate;
                    next[from] = vertex;
                    Push(open, (candidate, from));
                }
            }
            return new PathField(graph, destination, costs, climbs, remaining, next);
        }

        // (cost, vertex) order, the sorted set's.
        private static bool Before((float Cost, int Vertex) a, (float Cost, int Vertex) b) =>
            a.Cost < b.Cost || (a.Cost == b.Cost && a.Vertex < b.Vertex);

        private static void Push(List<(float Cost, int Vertex)> heap, (float Cost, int Vertex) item)
        {
            heap.Add(item);
            for (int i = heap.Count - 1; i > 0;)
            {
                int parent = (i - 1) / 2;
                if (!Before(heap[i], heap[parent])) break;
                (heap[i], heap[parent]) = (heap[parent], heap[i]);
                i = parent;
            }
        }

        private static (float Cost, int Vertex) PopMin(List<(float Cost, int Vertex)> heap)
        {
            (float Cost, int Vertex) top = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int left = 2 * i + 1, right = left + 1, least = i;
                if (left < heap.Count && Before(heap[left], heap[least])) least = left;
                if (right < heap.Count && Before(heap[right], heap[least])) least = right;
                if (least == i) break;
                (heap[i], heap[least]) = (heap[least], heap[i]);
                i = least;
            }
            return top;
        }

        // The entry cost of every grid point for one search (FindPath and FieldToward share it), the climb levels of climbed points, the
        // uphill cost; returns the destination: the goal, or the keep for a negative goal or the keep's own point.
        private static int EntryCosts(PathGraph graph, PathfindingSettings settings, Predicate<PathCellKind> canBreak, ClimbRule? climb,
            int goal, out float[] costs, out int[] climbs, out float uphill)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (climb != null && !graph.HasClimbHeights) throw new ArgumentException("The graph was built without climb heights.", nameof(climb));
            int count = graph.Count;
            int keep = graph.Keep;
            PathCellKind[] kinds = graph.Kinds;
            costs = new float[count];
            climbs = new int[count];
            for (int v = 0; v < count; v++)
            {
                costs[v] = graph.Rock[v] && v != keep ? ImpassableCost
                    : canBreak != null && IsBlock(kinds[v]) && !canBreak(kinds[v]) ? ImpassableCost : CostOf(kinds[v], settings);
                if (climb == null || kinds[v] != PathCellKind.Wall || graph.Rock[v]) continue;
                int height = graph.ClimbHeights[v];
                if (height == 0 || height > climb.Value.MaxLevels) continue;
                float over = Sanitize(settings.OpenCost) + height * climb.Value.CostPerLevel;
                if (over >= costs[v]) continue;
                costs[v] = over;
                climbs[v] = height;
            }
            // Story 074: a raid ends at its goal, which costs nothing and is struck, not climbed; the keep is then no way through.
            int destination = goal >= 0 && goal < count && goal != keep ? goal : keep;
            if (destination != keep)
            {
                costs[destination] = 0f;
                climbs[destination] = 0;
                costs[keep] = ImpassableCost;
            }
            uphill = float.IsNaN(settings.UphillCost) ? 0f : Mathf.Clamp(settings.UphillCost, 0f, PathfindingSettings.MaximumCost);
            return destination;
        }

        /// <summary>
        /// The kinds a ram may break (story 072): gates, gatehouses, drawbridges (part of a gate), walls and the columns that are
        /// stone like them. Houses and towers are not.
        /// </summary>
        public static bool IsGateOrWall(PathCellKind kind) =>
            kind == PathCellKind.Gate || kind == PathCellKind.Gatehouse || kind == PathCellKind.Drawbridge ||
            kind == PathCellKind.Wall || kind == PathCellKind.Column;

        /// <summary>
        /// The block levels a climber goes over at grid point <paramref name="vertex"/> (story 073): one more than its highest block, when
        /// every block of its column is wall masonry (a derived stair included); 0 when it has none, or when any block of the column is a
        /// tower, house or the keep, so a climber never climbs a tower or the keep.
        /// </summary>
        public static int ClimbHeight(VertexCastleState castle, int vertex)
        {
            int top = 0;
            for (int level = 0; level < castle.LevelCap; level++)
            {
                var address = new VertexAddress(vertex, level);
                if (level > 0 && !castle.Contains(address)) continue; // above ground only blocks count: a gap is no gate
                CellShape shape = castle.Classify(address);
                if (shape == CellShape.Empty) continue;
                if (shape != CellShape.Wall && shape != CellShape.Stair) return 0;
                top = level + 1;
            }
            return top;
        }

        // A cell that has to be broken to enter: everything but open ground and the keep (see PathStep.MustBreak).
        private static bool IsBlock(PathCellKind kind) => kind != PathCellKind.Open && kind != PathCellKind.Keep;

        /// <summary>
        /// Extra cost of stepping from a vertex at terrain level <paramref name="fromLevel"/> to one at
        /// <paramref name="toLevel"/>: nothing on the level or one level down, <paramref name="uphillCost"/> one level up,
        /// and <see cref="ImpassableCost"/> for a step of more than <see cref="MaximumClimb"/> levels either way.
        /// </summary>
        public static float StepCost(int fromLevel, int toLevel, float uphillCost)
        {
            int rise = toLevel - fromLevel;
            if (Math.Abs(rise) > MaximumClimb) return ImpassableCost;
            return rise > 0 ? uphillCost * rise : 0f;
        }

        /// <summary>
        /// Whether water leaves no way in (story 029 AC-7): the castle has water, and even the cheapest route to the keep takes an
        /// impassable step. A route that breaks through walls is a way in. Always false for a castle without water.
        /// </summary>
        public static bool IsCutOffByWater(VertexCastleState castle, EnemyPath path)
        {
            if (castle.Water.Count == 0) return false;
            for (int i = 1; i < path.Steps.Count; i++)
                if (IsImpassableStep(castle, path.Steps[i - 1].VertexIndex, path.Steps[i].VertexIndex)) return true;
            return false;
        }

        /// <summary>
        /// Whether a walker can never take the step from grid point <paramref name="from"/> to its neighbour <paramref name="to"/>,
        /// whatever is built or broken: onto open water or onto a drawbridge other than at its ends (story 029), onto rock other
        /// than the keep's point, or a climb of more than <see cref="MaximumClimb"/> levels (story 028). The water check
        /// (<see cref="IsCutOffByWater"/>) and the gate rule (story 081, <see cref="GateRule"/>) share this one definition.
        /// </summary>
        public static bool IsImpassableStep(VertexCastleState castle, int from, int to) =>
            Impassable(castle, from, to, castle.GroundLevel(from), castle.GroundLevel(to), castle.IsRock(to));

        /// <summary>
        /// As the other overload, for a caller that steps across the whole board: <paramref name="ground"/> holds every point's
        /// <see cref="VertexCastleState.GroundLevel"/> and <paramref name="rock"/> its <see cref="VertexCastleState.IsRock"/>,
        /// looked up once.
        /// </summary>
        public static bool IsImpassableStep(VertexCastleState castle, int from, int to, int[] ground, bool[] rock) =>
            Impassable(castle, from, to, ground[from], ground[to], rock[to]);

        private static bool Impassable(VertexCastleState castle, int from, int to, int fromGround, int toGround, bool toRock) =>
            !castle.WaterAllowsStep(from, to) || (toRock && to != castle.KeepVertex.VertexIndex) ||
            Math.Abs(toGround - fromGround) > MaximumClimb;

        /// <summary>
        /// What an enemy meets at ground point <paramref name="vertex"/>: the keep at <paramref name="keep"/>, otherwise the kind of the
        /// point's ground-level block (a derived stair is a wall), or open ground. The kind every path step carries.
        /// </summary>
        public static PathCellKind KindOf(VertexCastleState castle, int vertex, int keep)
        {
            if (vertex == keep) return PathCellKind.Keep;
            switch (castle.Classify(new VertexAddress(vertex, 0)))
            {
                case CellShape.Gate: return PathCellKind.Gate;
                case CellShape.Gatehouse: return PathCellKind.Gatehouse;
                case CellShape.Drawbridge: return PathCellKind.Drawbridge;
                case CellShape.Wall: return PathCellKind.Wall;
                case CellShape.Stair: return PathCellKind.Wall; // story 020: a derived stair blocks like a wall
                case CellShape.Tower: return PathCellKind.Tower;
                case CellShape.House: return PathCellKind.House;
                case CellShape.Column: return PathCellKind.Column;
                default: return PathCellKind.Open;
            }
        }

        /// <summary>
        /// The cost of entering a cell of kind <paramref name="kind"/>: its break cost from <paramref name="settings"/> (a drawbridge,
        /// gatehouse and gate the gate cost, a column the wall cost), the open cost for open ground, nothing for the keep. Story 074 takes
        /// it off a raid's approach for the block right before the target.
        /// </summary>
        public static float CostOf(PathCellKind kind, PathfindingSettings settings)
        {
            switch (kind)
            {
                case PathCellKind.Drawbridge: // story 029: part of the gate, so costed as one
                case PathCellKind.Gate:
                case PathCellKind.Gatehouse: return Sanitize(settings.GateBreakCost); // story 017: the gate cost, no data says otherwise
                case PathCellKind.Wall: return Sanitize(settings.WallBreakCost);
                case PathCellKind.Tower: return Sanitize(settings.TowerBreakCost);
                case PathCellKind.House: return Sanitize(settings.HouseBreakCost);
                case PathCellKind.Column: return Sanitize(settings.WallBreakCost); // a pier is stone like a wall
                case PathCellKind.Keep: return 0f;
                default: return Sanitize(settings.OpenCost);
            }
        }

        // Unity writes serialized fields directly, bypassing the setter clamps.
        private static float Sanitize(float cost) =>
            float.IsNaN(cost) ? PathfindingSettings.MinimumCost
                : Mathf.Clamp(cost, PathfindingSettings.MinimumCost, PathfindingSettings.MaximumCost);
    }
}
