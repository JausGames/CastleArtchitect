using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Flanking towers (story 018, on the grid-point graph by story 037): a tower that projects from the wall line covers the
    /// wall. A pure rule over the map and the castle's occupancy, with no scene state.
    /// <para>
    /// A <b>ground wall</b> is a vertex whose level-0 block classifies as wall. Its <b>outer faces</b> are the grid edges to a
    /// neighbour fewer edge steps from the map border than the wall point itself (walkers spawn on every border point, see
    /// <c>EnemyPathfinder</c>). A tower <b>flanks</b> a wall point when the tower touches the wall (shares a grid quad with
    /// one of its ground wall points; the rest of the wall is reached through edge-connected wall points) and its point
    /// stands at least <c>minProjection</c> edge lengths beyond the wall point along an outer edge's direction. A tower merely
    /// in line with the wall stands zero beyond it; a tower on the inner face stands behind it. Only wall points within the
    /// tower's ground reach count.
    /// </para>
    /// </summary>
    public static class FlankingRule
    {
        /// <summary>
        /// Edge steps from every grid point to the nearest map-border point. Border points are 0. Depends on the map only, so
        /// it is computed once per grid.
        /// </summary>
        public static int[] BorderDistances(QuadTopology topology)
        {
            if (topology == null) throw new ArgumentNullException(nameof(topology));
            int count = topology.VertexCount;
            var distance = new int[count];
            var frontier = new Queue<int>();
            for (int vertex = 0; vertex < count; vertex++)
            {
                distance[vertex] = int.MaxValue;
                if (!topology.IsBorderVertex(vertex)) continue;
                distance[vertex] = 0;
                frontier.Enqueue(vertex);
            }
            while (frontier.Count > 0)
            {
                int vertex = frontier.Dequeue();
                foreach (int next in topology.GetVertexNeighbors(vertex))
                {
                    if (distance[next] <= distance[vertex] + 1) continue;
                    distance[next] = distance[vertex] + 1;
                    frontier.Enqueue(next);
                }
            }
            return distance;
        }

        /// <summary>The grid points whose ground-level block the castle classifies as wall.</summary>
        public static void CollectGroundWalls(VertexCastleState castle, ICollection<int> walls)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            walls.Clear();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (block.Key.Level == 0 && castle.Classify(block.Key) == CellShape.Wall)
                    walls.Add(block.Key.VertexIndex);
        }

        /// <summary>
        /// Fill <paramref name="flanked"/> with the ground wall points the tower on <paramref name="towerVertex"/> flanks.
        /// <paramref name="isWall"/> says whether a point's ground block is a wall (the current castle, or a previewed
        /// placement); <paramref name="borderDistance"/> comes from <see cref="BorderDistances"/>; only wall points within
        /// <paramref name="reach"/> world units of the tower count; <paramref name="minProjection"/> is in edge lengths
        /// (<c>flank_min_projection</c> in <c>TowerData.json</c>). The caller decides that the point holds a tower.
        /// </summary>
        public static void FindFlankedWalls(GridData grid, QuadTopology topology, int[] borderDistance,
            Func<int, bool> isWall, int towerVertex, float reach, float minProjection, ICollection<int> flanked)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (topology == null) throw new ArgumentNullException(nameof(topology));
            if (borderDistance == null) throw new ArgumentNullException(nameof(borderDistance));
            if (isWall == null) throw new ArgumentNullException(nameof(isWall));
            flanked.Clear();
            if (!(reach > 0f)) return;
            Vector2 tower = grid.Vertices[towerVertex];
            float reachSquared = reach * reach;

            // The wall points the tower touches: they share a quad with it.
            var seen = new HashSet<int> { towerVertex };
            var frontier = new Queue<int>();
            foreach (int quad in topology.GetVertexQuads(towerVertex))
                foreach (int vertex in topology.GetCorners(quad))
                    if (!seen.Contains(vertex) && isWall(vertex) &&
                        (grid.Vertices[vertex] - tower).sqrMagnitude <= reachSquared)
                    {
                        seen.Add(vertex);
                        frontier.Enqueue(vertex);
                    }

            // The rest of the wall within reach, through edge-connected wall points; each point is judged on its own faces.
            while (frontier.Count > 0)
            {
                int wall = frontier.Dequeue();
                if (ProjectsBeyond(grid, topology, borderDistance, tower, wall, minProjection)) flanked.Add(wall);
                foreach (int next in topology.GetVertexNeighbors(wall))
                {
                    if (seen.Contains(next) || !isWall(next) ||
                        (grid.Vertices[next] - tower).sqrMagnitude > reachSquared) continue;
                    seen.Add(next);
                    frontier.Enqueue(next);
                }
            }
        }

        /// <summary>
        /// <see cref="FindFlankedWalls(GridData, QuadTopology, int[], Func{int, bool}, int, float, float, ICollection{int})"/>
        /// against the castle as it stands.
        /// </summary>
        public static void FindFlankedWalls(VertexCastleState castle, GridData grid, int[] borderDistance, int towerVertex,
            float reach, float minProjection, ICollection<int> flanked)
        {
            var walls = new HashSet<int>();
            CollectGroundWalls(castle, walls);
            FindFlankedWalls(grid, castle.Topology, borderDistance, walls.Contains, towerVertex, reach, minProjection, flanked);
        }

        /// <summary>
        /// Whether a tower at <paramref name="tower"/> (grid XZ) stands at least <paramref name="minProjection"/> edge
        /// lengths beyond the wall point <paramref name="wallVertex"/>, measured along one of its outer grid edges.
        /// </summary>
        public static bool ProjectsBeyond(GridData grid, QuadTopology topology, int[] borderDistance, Vector2 tower,
            int wallVertex, float minProjection)
        {
            Vector2 centre = grid.Vertices[wallVertex];
            foreach (int neighbor in topology.GetVertexNeighbors(wallVertex))
            {
                if (borderDistance[neighbor] >= borderDistance[wallVertex]) continue;
                Vector2 edge = grid.Vertices[neighbor] - centre;
                float length = edge.magnitude;
                if (length <= 1e-6f) continue;
                if (Vector2.Dot(tower - centre, edge / length) >= minProjection * length) return true;
            }
            return false;
        }

        /// <summary>
        /// The points next to the flanked wall: every edge neighbour of a flanked point that is not itself flanked. A walker
        /// standing in the region of one of them is hit with the flanking bonus.
        /// </summary>
        public static void CollectApproach(QuadTopology topology, ICollection<int> flanked, ICollection<int> approach)
        {
            approach.Clear();
            foreach (int wall in flanked)
                foreach (int next in topology.GetVertexNeighbors(wall))
                    if (!flanked.Contains(next) && !approach.Contains(next)) approach.Add(next);
        }

        /// <summary>Whether grid-space point <paramref name="point"/> (XZ) lies in the region of any point of <paramref name="vertices"/>.</summary>
        public static bool IsInAny(GridData grid, QuadTopology topology, IEnumerable<int> vertices, Vector2 point)
        {
            foreach (int vertex in vertices)
                if (InRegion(grid, topology, vertex, point)) return true;
            return false;
        }

        /// <summary>
        /// Whether grid-space point <paramref name="point"/> (XZ) lies in the region of <paramref name="vertex"/>: the union of
        /// its quarters, each the part of an incident quad nearer to that corner than to the others (the story 031 hover region).
        /// </summary>
        public static bool InRegion(GridData grid, QuadTopology topology, int vertex, Vector2 point)
        {
            var corners = new Vector2[4];
            foreach (int quad in topology.GetVertexQuads(vertex))
            {
                if (!QuadMath.ContainsPoint(grid, quad, point)) continue;
                int[] indices = grid.Quads[quad];
                for (int i = 0; i < 4; i++) corners[i] = grid.Vertices[indices[i]];
                Vector2 unit = QuadMath.InverseBilinear(corners, point);
                if (indices[QuadMath.NearestCorner(unit.x, unit.y)] == vertex) return true;
            }
            return false;
        }
    }
}
