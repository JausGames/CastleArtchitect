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
            ClimbRule? climb) => Search(castle, settings, start, null, canBreak, climb);

        /// <summary>
        /// As the overload with a climb rule, but seeded only from the grid points <paramref name="starts"/> (story 075: the border points of
        /// one side, <see cref="BoardSides.PointsOf"/>), each entered at its own cost. Seeded from every border point it is the route of the
        /// border overloads. At least one start is required.
        /// </summary>
        public static EnemyPath FindPath(VertexCastleState castle, PathfindingSettings settings, IReadOnlyList<int> starts,
            Predicate<PathCellKind> canBreak, ClimbRule? climb)
        {
            if (starts == null || starts.Count == 0) throw new ArgumentException("a route needs at least one start point", nameof(starts));
            return Search(castle, settings, -1, starts, canBreak, climb);
        }

        private static EnemyPath Search(VertexCastleState castle, PathfindingSettings settings, int start, IReadOnlyList<int> starts,
            Predicate<PathCellKind> canBreak, ClimbRule? climb)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            QuadTopology topology = castle.Topology;
            int count = topology.VertexCount;
            int keep = castle.KeepVertex.VertexIndex;

            var kinds = new PathCellKind[count];
            var costs = new float[count];
            var ground = new int[count];
            var neighbors = new int[count][];
            var climbs = new int[count];
            for (int v = 0; v < count; v++)
            {
                ground[v] = castle.GroundLevel(v);
                kinds[v] = KindOf(castle, v, keep);
                costs[v] = castle.IsRock(v) && v != keep ? ImpassableCost
                    : canBreak != null && IsBlock(kinds[v]) && !canBreak(kinds[v]) ? ImpassableCost : CostOf(kinds[v], settings);
                neighbors[v] = topology.GetVertexNeighbors(v);
                if (climb == null || kinds[v] != PathCellKind.Wall || castle.IsRock(v)) continue;
                int height = ClimbHeight(castle, v);
                if (height == 0 || height > climb.Value.MaxLevels) continue;
                float over = Sanitize(settings.OpenCost) + height * climb.Value.CostPerLevel;
                if (over >= costs[v]) continue;
                costs[v] = over;
                climbs[v] = height;
            }
            float uphill = float.IsNaN(settings.UphillCost) ? 0f
                : Mathf.Clamp(settings.UphillCost, 0f, PathfindingSettings.MaximumCost);

            var water = new bool[count]; // asked for every step of the search, so looked up once
            foreach (int v in castle.Water) water[v] = true;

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
                    if (start >= 0 ? v != start : !topology.IsBorderVertex(v)) continue;
                    distance[v] = costs[v];
                    open.Add((distance[v], v));
                }

            while (open.Count > 0)
            {
                (float cost, int vertex) = open.Min;
                open.Remove(open.Min);
                if (vertex == keep) break;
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
            for (int v = keep; v >= 0; v = previous[v]) steps.Add(new PathStep(v, kinds[v], ground[v], climbs[v]));
            steps.Reverse();
            return new EnemyPath(steps, distance[keep]);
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
            int keep = castle.KeepVertex.VertexIndex;
            for (int i = 1; i < path.Steps.Count; i++)
            {
                PathStep from = path.Steps[i - 1], to = path.Steps[i];
                if (!castle.WaterAllowsStep(from.VertexIndex, to.VertexIndex) ||
                    (castle.IsRock(to.VertexIndex) && to.VertexIndex != keep) ||
                    Math.Abs(to.GroundLevel - from.GroundLevel) > MaximumClimb) return true;
            }
            return false;
        }

        private static PathCellKind KindOf(VertexCastleState castle, int vertex, int keep)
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

        private static float CostOf(PathCellKind kind, PathfindingSettings settings)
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
