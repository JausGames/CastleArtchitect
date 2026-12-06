using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// The reach rule of overhangs on grid points (story 040, <c>design/game-brief.md</c> MVP features 2 and 3). Pure and
    /// static, so the castle, the hover preview, the siege and the view all read the same answer.
    /// A block on level 0 stands on the ground. A block above it is supported when something solid is directly under its
    /// point (a block or a column), or when it is at most N grid steps (N = <c>BuildSettings.MaxOverhang</c>) from such a
    /// supported point, counted through blocks on its own level. A span of up to 2N points between two supports needs no column.
    /// <see cref="ComputeColumns"/> adds a column under every point the rule would otherwise leave hanging; columns are derived
    /// from the occupied points and are never stored or saved.
    /// </summary>
    public static class SupportRule
    {
        /// <summary>
        /// The columns a set of blocks needs. Levels are solved from the bottom up. On one level, while a block is out of reach
        /// of every support, a column drops under the unsupported point nearest to a support (a point with no support in its
        /// part of the level counts as infinitely far); ties go to the lower vertex index, so the same blocks always give the
        /// same columns. A column fills the points from the point's level minus one down to just above the first block below
        /// it, or down to level 0 when there is none.
        /// </summary>
        public static HashSet<VertexAddress> ComputeColumns(QuadTopology topology, IEnumerable<VertexAddress> blocks,
            int maxOverhang)
        {
            if (topology == null) throw new ArgumentNullException(nameof(topology));
            if (blocks == null) throw new ArgumentNullException(nameof(blocks));
            var blockSet = new HashSet<VertexAddress>(blocks);
            SortedDictionary<int, HashSet<int>> byLevel = GroupByLevel(blockSet);
            var columns = new HashSet<VertexAddress>();
            var anchors = new List<int>();
            var distance = new Dictionary<int, int>();
            foreach (KeyValuePair<int, HashSet<int>> entry in byLevel)
            {
                int level = entry.Key;
                if (level <= 0) continue;
                HashSet<int> onLevel = entry.Value;
                anchors.Clear();
                foreach (int vertex in onLevel)
                {
                    var under = new VertexAddress(vertex, level - 1);
                    if (blockSet.Contains(under) || columns.Contains(under)) anchors.Add(vertex);
                }
                while (true)
                {
                    Reach(topology, onLevel, anchors, distance);
                    int pick = -1, pickDistance = int.MaxValue;
                    foreach (int vertex in onLevel)
                    {
                        int d = distance.TryGetValue(vertex, out int found) ? found : int.MaxValue - 1;
                        if (d <= maxOverhang) continue;
                        if (d < pickDistance || (d == pickDistance && vertex < pick)) { pick = vertex; pickDistance = d; }
                    }
                    if (pick < 0) break;
                    for (int k = level - 1; k >= 0 && !blockSet.Contains(new VertexAddress(pick, k)); k--)
                        columns.Add(new VertexAddress(pick, k));
                    anchors.Add(pick);
                }
            }
            return columns;
        }

        /// <summary>
        /// The blocks that no longer meet the reach rule given a fixed set of columns (the siege: no new columns). A column
        /// counts only while the ground, a supported block or a supported column is directly under it. Sorted by level, then
        /// vertex index. Level 0 blocks are always supported.
        /// </summary>
        public static List<VertexAddress> FindUnsupported(QuadTopology topology, IEnumerable<VertexAddress> blocks,
            IEnumerable<VertexAddress> columns, int maxOverhang)
        {
            if (topology == null) throw new ArgumentNullException(nameof(topology));
            var blockSet = new HashSet<VertexAddress>(blocks);
            SortedDictionary<int, HashSet<int>> blockLevels = GroupByLevel(blockSet);
            SortedDictionary<int, HashSet<int>> columnLevels = GroupByLevel(new HashSet<VertexAddress>(columns));
            int top = 0;
            foreach (int level in blockLevels.Keys) top = Math.Max(top, level);
            foreach (int level in columnLevels.Keys) top = Math.Max(top, level);

            var supportedBlocks = new HashSet<VertexAddress>();
            var supportedColumns = new HashSet<VertexAddress>();
            var unsupported = new List<VertexAddress>();
            var anchors = new List<int>();
            var distance = new Dictionary<int, int>();
            for (int level = 0; level <= top; level++)
            {
                if (columnLevels.TryGetValue(level, out HashSet<int> columnPoints))
                    foreach (int vertex in columnPoints)
                    {
                        var under = new VertexAddress(vertex, level - 1);
                        if (level == 0 || supportedBlocks.Contains(under) || supportedColumns.Contains(under))
                            supportedColumns.Add(new VertexAddress(vertex, level));
                    }
                if (!blockLevels.TryGetValue(level, out HashSet<int> onLevel)) continue;
                if (level == 0)
                {
                    foreach (int vertex in onLevel) supportedBlocks.Add(new VertexAddress(vertex, 0));
                    continue;
                }
                anchors.Clear();
                foreach (int vertex in onLevel)
                {
                    var under = new VertexAddress(vertex, level - 1);
                    if (supportedBlocks.Contains(under) || supportedColumns.Contains(under)) anchors.Add(vertex);
                }
                Reach(topology, onLevel, anchors, distance);
                var ordered = new List<int>(onLevel);
                ordered.Sort();
                foreach (int vertex in ordered)
                {
                    if (distance.TryGetValue(vertex, out int d) && d <= maxOverhang)
                        supportedBlocks.Add(new VertexAddress(vertex, level));
                    else unsupported.Add(new VertexAddress(vertex, level));
                }
            }
            return unsupported;
        }

        private static SortedDictionary<int, HashSet<int>> GroupByLevel(HashSet<VertexAddress> points)
        {
            var byLevel = new SortedDictionary<int, HashSet<int>>();
            foreach (VertexAddress point in points)
            {
                if (!byLevel.TryGetValue(point.Level, out HashSet<int> set)) byLevel.Add(point.Level, set = new HashSet<int>());
                set.Add(point.VertexIndex);
            }
            return byLevel;
        }

        // Grid steps from the nearest anchor, through the points of one level only.
        private static void Reach(QuadTopology topology, HashSet<int> onLevel, List<int> anchors, Dictionary<int, int> distance)
        {
            distance.Clear();
            var queue = new Queue<int>();
            foreach (int anchor in anchors)
                if (distance.TryAdd(anchor, 0)) queue.Enqueue(anchor);
            while (queue.Count > 0)
            {
                int vertex = queue.Dequeue();
                foreach (int next in topology.GetVertexNeighbors(vertex))
                    if (onLevel.Contains(next) && distance.TryAdd(next, distance[vertex] + 1)) queue.Enqueue(next);
            }
        }
    }
}
