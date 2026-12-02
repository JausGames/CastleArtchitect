using System;
using System.Collections.Generic;

namespace CastleArchitect.Building
{
    /// <summary>
    /// The single pure support rule of story 013 (brief MVP features 2 and 3, "build sideways into the air").
    /// A block is supported when something solid is directly under it, or when it is at most <c>maxOverhang</c> cells from a
    /// supported cell, counted through same-level blocks. Where a block would lie farther than that, a column drops from
    /// under it. The result depends on occupancy alone, so the same layout always gives the same columns. Terrain is solid
    /// ground (story 028): a block on its quad's ground level is held, and a column drops only to the terrain top.
    /// </summary>
    public static class SupportSolver
    {
        /// <summary>
        /// Solve one castle. In generating mode (<paramref name="fixedColumns"/> null) the columns needed are written to
        /// <paramref name="columnsOut"/>, and nothing is unsupported. In fixed mode no column is generated: only
        /// <paramref name="fixedColumns"/> hold blocks up, and every block that fails the reach rule is added to
        /// <paramref name="unsupportedOut"/>.
        /// </summary>
        /// <param name="topology">Quad adjacency.</param>
        /// <param name="blocks">Every block cell, the keep included.</param>
        /// <param name="hasBlock">Whether a cell holds a block.</param>
        /// <param name="isGate">Whether a cell is a solid implied gate.</param>
        /// <param name="maxOverhang">N, the reach in cells (<see cref="BuildSettings.MaxOverhang"/>).</param>
        /// <param name="maxLevels">Number of buildable levels.</param>
        /// <param name="fixedColumns">The columns that stand in fixed mode, or null to generate them.</param>
        /// <param name="columnsOut">Receives the generated columns (generating mode).</param>
        /// <param name="unsupportedOut">Receives the blocks that fall (fixed mode).</param>
        public static void Solve(QuadTopology topology, IEnumerable<CellAddress> blocks,
            Func<CellAddress, bool> hasBlock, Func<CellAddress, bool> isGate, int maxOverhang, int maxLevels,
            HashSet<CellAddress> fixedColumns, HashSet<CellAddress> columnsOut, List<CellAddress> unsupportedOut)
        {
            List<int>[] byLevel = null;
            // Blocks on level 0 are all held and need no solve. A block on a raised quad's ground is held by the terrain,
            // but it is solved with its level so that it can reach out to air blocks beside it.
            foreach (CellAddress block in blocks)
            {
                if (block.HeightStep <= 0 || block.HeightStep >= maxLevels) continue;
                if (byLevel == null) byLevel = new List<int>[maxLevels];
                (byLevel[block.HeightStep] ?? (byLevel[block.HeightStep] = new List<int>())).Add(block.QuadIndex);
            }
            if (byLevel == null) return;

            // Distance per quad on the level being solved: -1 = not a block here, int.MaxValue = not yet reached.
            var distance = new int[topology.QuadCount];
            var queue = new Queue<int>();
            var candidates = new SortedSet<int>();
            for (int level = 1; level < maxLevels; level++)
            {
                List<int> quads = byLevel[level];
                if (quads == null) continue;
                Array.Fill(distance, -1);
                foreach (int quad in quads) distance[quad] = int.MaxValue;
                int reached = 0;
                foreach (int quad in quads)
                {
                    var below = new CellAddress(quad, level - 1);
                    int ground = topology.GroundLevel(quad);
                    if (level > ground && !hasBlock(below) && (fixedColumns == null || !fixedColumns.Contains(below)) &&
                        (level - 1 != ground || !isGate(below))) continue;
                    distance[quad] = 0;
                    queue.Enqueue(quad);
                    reached++;
                }
                if (reached == quads.Count) continue;

                candidates.Clear();
                while (true)
                {
                    reached += Relax(topology, distance, queue, maxOverhang, candidates);
                    if (fixedColumns != null || reached == quads.Count) break;

                    // A column goes at the first cell that would reach N + 1: the lowest quad index among them. A group
                    // of blocks with nothing supported near it starts from its lowest quad index.
                    int pick = -1;
                    while (candidates.Count > 0 && pick < 0)
                    {
                        int candidate = candidates.Min;
                        candidates.Remove(candidate);
                        if (distance[candidate] == int.MaxValue) pick = candidate;
                    }
                    if (pick < 0)
                        foreach (int quad in quads)
                            if (distance[quad] == int.MaxValue && (pick < 0 || quad < pick)) pick = quad;
                    int pickGround = topology.GroundLevel(pick);
                    for (int k = level - 1; k >= pickGround; k--)
                    {
                        var below = new CellAddress(pick, k);
                        if (hasBlock(below) || (k == pickGround && isGate(below))) break;
                        columnsOut.Add(below);
                    }
                    distance[pick] = 0;
                    queue.Enqueue(pick);
                    reached++;
                }

                if (fixedColumns == null) continue;
                foreach (int quad in quads)
                    if (distance[quad] == int.MaxValue) unsupportedOut.Add(new CellAddress(quad, level));
            }
        }

        // Breadth-first reach through same-level blocks, up to N. Unreached blocks beside a cell at N become column
        // candidates. Returns how many blocks were newly reached.
        private static int Relax(QuadTopology topology, int[] distance, Queue<int> queue, int maxOverhang,
            SortedSet<int> candidates)
        {
            int reached = 0;
            while (queue.Count > 0)
            {
                int quad = queue.Dequeue();
                int next = distance[quad] + 1;
                for (int side = 0; side < 4; side++)
                {
                    int near = topology.GetNeighbor(quad, side);
                    if (near < 0 || distance[near] < 0 || distance[near] <= next) continue;
                    if (next > maxOverhang)
                    {
                        if (distance[near] == int.MaxValue) candidates.Add(near);
                        continue;
                    }
                    if (distance[near] == int.MaxValue) reached++;
                    distance[near] = next;
                    queue.Enqueue(near);
                }
            }
            return reached;
        }

        /// <summary>
        /// Find the straight run of blocks that a block belongs to between two held blocks (blocks with something solid
        /// under them), along one of its two axes. The run holds only blocks with nothing under them; it is what an arch
        /// spans. The one-cell bridge is a run of length one.
        /// </summary>
        /// <param name="run">Receives the unheld blocks in order from the first pier to the second.</param>
        /// <param name="index">Receives the position of <paramref name="cell"/> in <paramref name="run"/>.</param>
        /// <param name="axisSide">Receives the side of <paramref name="cell"/> that faces the second pier.</param>
        public static bool TryFindSpan(QuadTopology topology, Func<CellAddress, bool> hasBlock,
            Func<CellAddress, bool> isHeld, int maxOverhang, CellAddress cell, List<CellAddress> run, out int index,
            out int axisSide, out CellAddress pierA, out CellAddress pierB)
        {
            index = -1;
            axisSide = -1;
            pierA = pierB = default;
            if (cell.HeightStep <= 0 || !hasBlock(cell) || isHeld(cell)) return false;
            int maxSteps = maxOverhang * 2;
            for (int axis = 0; axis < 2; axis++)
            {
                var before = new List<CellAddress>();
                var after = new List<CellAddress>();
                if (!Walk(topology, hasBlock, isHeld, cell, axis + 2, maxSteps, before, out pierA) ||
                    !Walk(topology, hasBlock, isHeld, cell, axis, maxSteps, after, out pierB) ||
                    before.Count + 1 + after.Count > maxSteps) continue;
                run.Clear();
                for (int i = before.Count - 1; i >= 0; i--) run.Add(before[i]);
                index = run.Count;
                run.Add(cell);
                run.AddRange(after);
                axisSide = axis;
                return true;
            }
            return false;
        }

        // Walk straight out of a cell through opposite sides; succeed on a held block, fail on an empty cell or the border.
        private static bool Walk(QuadTopology topology, Func<CellAddress, bool> hasBlock, Func<CellAddress, bool> isHeld,
            CellAddress start, int side, int maxSteps, List<CellAddress> unheld, out CellAddress pier)
        {
            pier = default;
            int quad = start.QuadIndex, exit = side;
            for (int step = 0; step <= maxSteps; step++)
            {
                int next = topology.GetNeighbor(quad, exit);
                if (next < 0) return false;
                var cell = new CellAddress(next, start.HeightStep);
                if (!hasBlock(cell)) return false;
                if (isHeld(cell)) { pier = cell; return true; }
                unheld.Add(cell);
                int entry = 0;
                while (topology.GetNeighbor(next, entry) != quad) entry++;
                quad = next;
                exit = (entry + 2) % 4;
            }
            return false;
        }
    }
}
