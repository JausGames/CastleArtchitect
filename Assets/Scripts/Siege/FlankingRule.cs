using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Flanking towers (story 018, brief building-tool item 16): a tower that projects from the wall line covers the wall.
    /// A pure rule over the map and the castle's occupancy, with no scene state, kept beside <see cref="CellClassifier"/>
    /// in spirit.
    /// <para>
    /// The <b>outer face</b> of a ground wall cell is every side of it that looks toward the nearest spawn edge: a side on
    /// the map border, or a side whose neighbour is fewer quad steps from the border than the wall cell itself (walkers
    /// spawn on every border quad, see <c>EnemyPathfinder</c>). A tower <b>flanks</b> a wall cell when the tower touches
    /// the wall (shares an edge or a corner with one of its ground wall cells; the cell is then reached through
    /// edge-connected wall cells) and its centre stands at least <c>minProjection</c> cell depths beyond one of that
    /// cell's outer sides, measured along the side's outward normal. A tower merely in line with the wall stands zero
    /// depths beyond it; a tower on the inner face stands behind it. Only wall cells within the tower's ground reach count.
    /// </para>
    /// </summary>
    public static class FlankingRule
    {
        /// <summary>
        /// Quad steps from every quad to the nearest map-border quad (a quad missing a neighbour). Border quads are 0.
        /// Depends on the map only, so it is computed once per grid.
        /// </summary>
        public static int[] BorderDistances(QuadTopology topology)
        {
            if (topology == null) throw new ArgumentNullException(nameof(topology));
            int count = topology.QuadCount;
            var distance = new int[count];
            var frontier = new Queue<int>();
            for (int quad = 0; quad < count; quad++)
            {
                distance[quad] = int.MaxValue;
                for (int side = 0; side < 4; side++)
                {
                    if (topology.GetNeighbor(quad, side) >= 0) continue;
                    distance[quad] = 0;
                    frontier.Enqueue(quad);
                    break;
                }
            }
            while (frontier.Count > 0)
            {
                int quad = frontier.Dequeue();
                for (int side = 0; side < 4; side++)
                {
                    int next = topology.GetNeighbor(quad, side);
                    if (next < 0 || distance[next] <= distance[quad] + 1) continue;
                    distance[next] = distance[quad] + 1;
                    frontier.Enqueue(next);
                }
            }
            return distance;
        }

        /// <summary>The quads whose ground cell the castle classifies as wall.</summary>
        public static void CollectGroundWalls(CastleState castle, ICollection<int> walls)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            walls.Clear();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in castle.Blocks)
                if (castle.IsGroundLevel(block.Key) && castle.Classify(block.Key) == CellShape.Wall)
                    walls.Add(block.Key.QuadIndex);
        }

        /// <summary>
        /// Fill <paramref name="flanked"/> with the ground wall cells the tower on <paramref name="towerQuad"/> flanks.
        /// <paramref name="isWall"/> says whether a quad's ground cell is a wall (the current castle, or a previewed
        /// placement); <paramref name="borderDistance"/> comes from <see cref="BorderDistances"/>; only wall cells whose
        /// centre lies within <paramref name="reach"/> world units of the tower's centre count; <paramref name="minProjection"/>
        /// is in cell depths (<c>flank_min_projection</c> in <c>TowerData.json</c>). The caller decides that the quad holds
        /// a tower.
        /// </summary>
        public static void FindFlankedWalls(GridData grid, QuadTopology topology, int[] borderDistance,
            Func<int, bool> isWall, int towerQuad, float reach, float minProjection, ICollection<int> flanked)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (topology == null) throw new ArgumentNullException(nameof(topology));
            if (borderDistance == null) throw new ArgumentNullException(nameof(borderDistance));
            if (isWall == null) throw new ArgumentNullException(nameof(isWall));
            flanked.Clear();
            if (!(reach > 0f)) return;
            Vector2 tower = Centre(grid, towerQuad);
            float reachSquared = reach * reach;

            // The wall cells the tower touches: they share at least one corner with it.
            var seen = new HashSet<int> { towerQuad };
            var frontier = new Queue<int>();
            foreach (int vertex in topology.GetCorners(towerQuad))
                foreach (int quad in topology.GetVertexQuads(vertex))
                    if (!seen.Contains(quad) && isWall(quad) &&
                        (Centre(grid, quad) - tower).sqrMagnitude <= reachSquared)
                    {
                        seen.Add(quad);
                        frontier.Enqueue(quad);
                    }

            // The rest of the wall within reach, through edge-connected wall cells; each cell is judged on its own face.
            while (frontier.Count > 0)
            {
                int wall = frontier.Dequeue();
                if (ProjectsBeyond(grid, topology, borderDistance, tower, wall, minProjection)) flanked.Add(wall);
                for (int side = 0; side < 4; side++)
                {
                    int next = topology.GetNeighbor(wall, side);
                    if (next < 0 || seen.Contains(next) || !isWall(next) ||
                        (Centre(grid, next) - tower).sqrMagnitude > reachSquared) continue;
                    seen.Add(next);
                    frontier.Enqueue(next);
                }
            }
        }

        /// <summary>
        /// <see cref="FindFlankedWalls(GridData, QuadTopology, int[], Func{int, bool}, int, float, float, ICollection{int})"/>
        /// against the castle as it stands.
        /// </summary>
        public static void FindFlankedWalls(CastleState castle, GridData grid, int[] borderDistance, int towerQuad,
            float reach, float minProjection, ICollection<int> flanked)
        {
            var walls = new HashSet<int>();
            CollectGroundWalls(castle, walls);
            FindFlankedWalls(grid, castle.Topology, borderDistance, walls.Contains, towerQuad, reach, minProjection, flanked);
        }

        /// <summary>
        /// Whether a tower centred at <paramref name="tower"/> (grid XZ) stands at least <paramref name="minProjection"/>
        /// cell depths beyond one of the outer sides of the wall cell <paramref name="wallQuad"/>.
        /// </summary>
        public static bool ProjectsBeyond(GridData grid, QuadTopology topology, int[] borderDistance, Vector2 tower,
            int wallQuad, float minProjection)
        {
            Vector2 centre = Centre(grid, wallQuad);
            int[] corners = topology.GetCorners(wallQuad);
            for (int side = 0; side < 4; side++)
            {
                int neighbour = topology.GetNeighbor(wallQuad, side);
                bool outer = neighbour < 0 || borderDistance[neighbour] < borderDistance[wallQuad];
                if (!outer) continue;
                // Side `side` runs from corner `side` to corner `side + 1` (QuadTopology's canonical order).
                Vector2 a = grid.Vertices[corners[side]], b = grid.Vertices[corners[(side + 1) % 4]];
                Vector2 edge = b - a;
                if (edge.sqrMagnitude <= 0f) continue;
                Vector2 normal = new Vector2(edge.y, -edge.x).normalized;
                float half = Vector2.Dot((a + b) * 0.5f - centre, normal);
                if (half < 0f)
                {
                    normal = -normal;
                    half = -half;
                }
                if (half <= 1e-6f) continue;
                // One cell depth across this side is twice the distance from the centre to the side.
                if (Vector2.Dot(tower - centre, normal) >= minProjection * 2f * half) return true;
            }
            return false;
        }

        /// <summary>
        /// The quads next to the flanked wall: every edge neighbour of a flanked cell that is not itself flanked. A walker
        /// standing in one of them is hit with the flanking bonus.
        /// </summary>
        public static void CollectApproach(QuadTopology topology, ICollection<int> flanked, ICollection<int> approach)
        {
            approach.Clear();
            foreach (int wall in flanked)
                for (int side = 0; side < 4; side++)
                {
                    int next = topology.GetNeighbor(wall, side);
                    if (next >= 0 && !flanked.Contains(next) && !approach.Contains(next)) approach.Add(next);
                }
        }

        /// <summary>Whether grid-space point <paramref name="point"/> (XZ) lies inside any quad of <paramref name="quads"/>.</summary>
        public static bool IsInAny(GridData grid, IEnumerable<int> quads, Vector2 point)
        {
            foreach (int quad in quads)
                if (Contains(grid, quad, point)) return true;
            return false;
        }

        /// <summary>Whether grid-space point <paramref name="point"/> (XZ) lies inside quad <paramref name="quadIndex"/>.</summary>
        public static bool Contains(GridData grid, int quadIndex, Vector2 point)
        {
            int[] quad = grid.Quads[quadIndex];
            bool inside = false;
            // Crossing-number test: works for any simple quad, convex or not.
            for (int i = 0, j = 3; i < 4; j = i++)
            {
                Vector2 a = grid.Vertices[quad[i]], b = grid.Vertices[quad[j]];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Centre of a quad in grid XZ: the mean of its four corners.</summary>
        public static Vector2 Centre(GridData grid, int quadIndex)
        {
            int[] quad = grid.Quads[quadIndex];
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < 4; i++) sum += grid.Vertices[quad[i]];
            return sum * 0.25f;
        }
    }
}
