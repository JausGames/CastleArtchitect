using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using UnityEngine;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// Dijkstra over the ground-level quad graph. Blocks are traversable at their break cost, so a
    /// single search finds either a walkable route or the cheapest place to break through.
    /// With terrain (story 028) each quad's ground cell sits on its terrain level: a step up one level adds
    /// <see cref="PathfindingSettings.UphillCost"/>, while a step of two or more levels (up or down) and a step onto a
    /// rock are impassable.
    /// </summary>
    public static class EnemyPathfinder
    {
        /// <summary>Most terrain levels a walker climbs or descends in one step (story 028).</summary>
        public const int MaximumClimb = 1;

        /// <summary>
        /// Cost of an impassable step (a rock, or a climb of more than <see cref="MaximumClimb"/> levels). It is
        /// <see cref="PathfindingSettings.MaximumCost"/>, like an infinite block cost, so it is taken only when no other
        /// route reaches the keep at all and a path is still always found. Generated maps never need it: rocks stand apart
        /// and neighbouring quads differ by at most one level.
        /// </summary>
        public const float ImpassableCost = PathfindingSettings.MaximumCost;

        /// <summary>
        /// Find the cheapest route from any map-edge quad to the keep's quad. Costs are paid when
        /// entering a cell, including the starting edge cell. The keep's quad is always the
        /// destination and costs nothing, whatever height the keep stands at. Serialized costs
        /// are clamped to [<see cref="PathfindingSettings.MinimumCost"/>,
        /// <see cref="PathfindingSettings.MaximumCost"/>] (NaN becomes the minimum), so an
        /// infinite cost acts as a near-impassable block and a path is always found.
        /// </summary>
        public static EnemyPath FindPath(CastleState castle, PathfindingSettings settings)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            QuadTopology topology = castle.Topology;
            int count = topology.QuadCount;
            int keepQuad = castle.KeepCell.QuadIndex;

            var kinds = new PathCellKind[count];
            var costs = new float[count];
            var ground = new int[count];
            for (int q = 0; q < count; q++)
            {
                ground[q] = castle.GroundLevel(q);
                kinds[q] = KindOf(castle, q, keepQuad, ground[q]);
                costs[q] = castle.IsRock(q) && q != keepQuad ? ImpassableCost : CostOf(kinds[q], settings);
            }
            float uphill = float.IsNaN(settings.UphillCost) ? 0f
                : Mathf.Clamp(settings.UphillCost, 0f, PathfindingSettings.MaximumCost);

            var distance = new float[count];
            var previous = new int[count];
            for (int q = 0; q < count; q++)
            {
                distance[q] = float.PositiveInfinity;
                previous[q] = -1;
            }

            // Ordered by cost, then quad index, so equal-cost routes resolve the same way every run.
            var open = new SortedSet<(float cost, int quad)>();
            for (int q = 0; q < count; q++)
            {
                if (!IsEdge(topology, q)) continue;
                distance[q] = costs[q];
                open.Add((distance[q], q));
            }

            while (open.Count > 0)
            {
                (float cost, int quad) = open.Min;
                open.Remove(open.Min);
                if (quad == keepQuad) break;
                for (int side = 0; side < 4; side++)
                {
                    int next = topology.GetNeighbor(quad, side);
                    if (next < 0) continue;
                    float candidate = cost + costs[next] + StepCost(ground[quad], ground[next], uphill);
                    if (candidate >= distance[next]) continue;
                    if (!float.IsPositiveInfinity(distance[next])) open.Remove((distance[next], next));
                    distance[next] = candidate;
                    previous[next] = quad;
                    open.Add((candidate, next));
                }
            }

            var steps = new List<PathStep>();
            for (int q = keepQuad; q >= 0; q = previous[q]) steps.Add(new PathStep(q, kinds[q]));
            steps.Reverse();
            return new EnemyPath(steps, distance[keepQuad]);
        }

        /// <summary>
        /// Extra cost of stepping from a quad at terrain level <paramref name="fromLevel"/> to one at
        /// <paramref name="toLevel"/>: nothing on the level or one level down, <paramref name="uphillCost"/> one level up,
        /// and <see cref="ImpassableCost"/> for a step of more than <see cref="MaximumClimb"/> levels either way.
        /// </summary>
        public static float StepCost(int fromLevel, int toLevel, float uphillCost)
        {
            int rise = toLevel - fromLevel;
            if (Math.Abs(rise) > MaximumClimb) return ImpassableCost;
            return rise > 0 ? uphillCost * rise : 0f;
        }

        private static bool IsEdge(QuadTopology topology, int quad)
        {
            for (int side = 0; side < 4; side++)
                if (topology.GetNeighbor(quad, side) < 0) return true;
            return false;
        }

        private static PathCellKind KindOf(CastleState castle, int quad, int keepQuad, int groundLevel)
        {
            if (quad == keepQuad) return PathCellKind.Keep;
            // A support column standing on the ground blocks enemies and breaks like a wall (story 013); the ground under
            // a span with no column stays open, so enemies walk under bridges. The ground cell is the one on the quad's
            // terrain (story 028).
            var cell = new CellAddress(quad, groundLevel);
            if (castle.IsColumn(cell)) return PathCellKind.Wall;
            switch (castle.Classify(cell))
            {
                case CellShape.Gate: return PathCellKind.Gate;
                case CellShape.Wall: return PathCellKind.Wall;
                case CellShape.Tower: return PathCellKind.Tower;
                case CellShape.House: return PathCellKind.House;
                default: return PathCellKind.Open;
            }
        }

        private static float CostOf(PathCellKind kind, PathfindingSettings settings)
        {
            switch (kind)
            {
                case PathCellKind.Gate: return Sanitize(settings.GateBreakCost);
                case PathCellKind.Wall: return Sanitize(settings.WallBreakCost);
                case PathCellKind.Tower: return Sanitize(settings.TowerBreakCost);
                case PathCellKind.House: return Sanitize(settings.HouseBreakCost);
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
