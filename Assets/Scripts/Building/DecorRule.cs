using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>A pennant on the cap of a tall tower (story 030 AC-2).</summary>
    public readonly struct DecorPennant
    {
        /// <summary>Grid point of the tower.</summary>
        public int Vertex { get; }
        /// <summary>Level of the tower's top block.</summary>
        public int Level { get; }
        /// <summary>Façade colour index of the top block; the pennant takes the roof colour paired with it.</summary>
        public int ColorIndex { get; }

        /// <summary>Create a pennant.</summary>
        public DecorPennant(int vertex, int level, int colorIndex) { Vertex = vertex; Level = level; ColorIndex = colorIndex; }
    }

    /// <summary>A banner above a gatehouse passage (story 030 AC-3).</summary>
    public readonly struct DecorBanner
    {
        /// <summary>The gatehouse's ground point.</summary>
        public int Gate { get; }
        /// <summary>First framing wall point.</summary>
        public int WallA { get; }
        /// <summary>Second framing wall point.</summary>
        public int WallB { get; }
        /// <summary>Façade colour index of the lower-index wall point's ground block.</summary>
        public int ColorIndex { get; }
        /// <summary>Unit vector in grid XZ, across the passage, toward the side nearer the map edge.</summary>
        public Vector2 Outward { get; }

        /// <summary>Create a banner.</summary>
        public DecorBanner(int gate, int wallA, int wallB, int colorIndex, Vector2 outward)
        {
            Gate = gate; WallA = wallA; WallB = wallB; ColorIndex = colorIndex; Outward = outward;
        }
    }

    /// <summary>A torch (story 030 AC-5): on a wall point of a gate, or on the top of a walkway point.</summary>
    public readonly struct DecorTorch
    {
        /// <summary>The grid point that carries the torch.</summary>
        public int Vertex { get; }
        /// <summary>Level of the carrying block.</summary>
        public int Level { get; }
        /// <summary>The gate or gatehouse point this torch flanks, or -1 for a walkway torch.</summary>
        public int Gate { get; }
        /// <summary>Unit vector in grid XZ: the outer side of a gate torch. Zero for a walkway torch.</summary>
        public Vector2 Outward { get; }

        /// <summary>Create a torch.</summary>
        public DecorTorch(int vertex, int level, int gate, Vector2 outward) { Vertex = vertex; Level = level; Gate = gate; Outward = outward; }
    }

    /// <summary>One toy tree standing inside a grid cell (story 030 AC-6). Sizes are grid-local world units.</summary>
    public readonly struct DecorTree
    {
        /// <summary>The cell (quad) the tree stands in.</summary>
        public int Cell { get; }
        /// <summary>Position in grid XZ.</summary>
        public Vector2 Position { get; }
        /// <summary>Crown width.</summary>
        public float Width { get; }
        /// <summary>Total height, trunk and crown.</summary>
        public float Height { get; }
        /// <summary>Turn about the vertical, in degrees.</summary>
        public float Yaw { get; }
        /// <summary>Grid-local height of the cell's terrain.</summary>
        public float GroundHeight { get; }

        /// <summary>Create a tree.</summary>
        public DecorTree(int cell, Vector2 position, float width, float height, float yaw, float groundHeight)
        {
            Cell = cell; Position = position; Width = width; Height = height; Yaw = yaw; GroundHeight = groundHeight;
        }
    }

    /// <summary>All decor of a castle, from <see cref="DecorRule.Compute"/>. Lists are ordered by grid point or cell index.</summary>
    public sealed class DecorSet
    {
        /// <summary>Tower pennants.</summary>
        public List<DecorPennant> Pennants { get; } = new List<DecorPennant>();
        /// <summary>Gatehouse banners.</summary>
        public List<DecorBanner> Banners { get; } = new List<DecorBanner>();
        /// <summary>Gate and walkway torches.</summary>
        public List<DecorTorch> Torches { get; } = new List<DecorTorch>();
        /// <summary>Toy trees.</summary>
        public List<DecorTree> Trees { get; } = new List<DecorTree>();
    }

    /// <summary>
    /// Automatic decor (story 030, <c>design/game-brief.md</c> building-tool item 28): pennants, gatehouse banners, torches and toy
    /// trees, derived from the castle and the grid only. Pure and static like <see cref="AccessRule"/>; it never saves, never
    /// enters undo, and uses a hash of the point or cell index, never a runtime random, so one castle always gets one decor.
    /// </summary>
    public static class DecorRule
    {
        // Own calls: tree proportions (not in the data table).
        private const float CrownOfEdge = 0.3f, HeightOverWidth = 1.6f, SecondTreeScale = 0.7f, NeighbourTreeChance = 0.55f;

        /// <summary>A stable value in [0, 1) from two integers.</summary>
        public static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 73856093u ^ (uint)b * 19349663u;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>The decor of the castle on this grid with the tuning <paramref name="look"/>.</summary>
        public static DecorSet Compute(VertexCastleState castle, GridData grid, SiegeLookSettings.DecorLook look)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            var set = new DecorSet();
            var tops = new Dictionary<int, int>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (!tops.TryGetValue(block.Key.VertexIndex, out int top) || block.Key.Level > top)
                    tops[block.Key.VertexIndex] = block.Key.Level;

            // AC-2: the exposed top block is a Tower at least banner_min_height blocks tall; the keep has its own pennant.
            foreach (KeyValuePair<int, int> top in tops)
            {
                var address = new VertexAddress(top.Key, top.Value);
                if (top.Key == castle.KeepVertex.VertexIndex || top.Value + 1 < look.banner_min_height) continue;
                if (castle.Classify(address) != CellShape.Tower) continue;
                castle.TryGetBlock(address, out BlockRecord record);
                set.Pennants.Add(new DecorPennant(top.Key, top.Value, record.ColorIndex));
            }
            set.Pennants.Sort((a, b) => a.Vertex.CompareTo(b.Vertex));

            List<int> gates = FindGates(castle, tops.Keys);
            foreach (int gate in gates) AddGate(castle, grid, set, gate);
            AddWalkwayTorches(castle, set, look.torch_every_points);
            AddTrees(castle, grid, set, look, gates);
            return set;
        }

        /// <summary>The exact torch subset of Compute, omitting scenery planning for facade clearance queries.</summary>
        public static DecorSet ComputeTorches(VertexCastleState castle,GridData grid,SiegeLookSettings.DecorLook look,Func<VertexAddress,CellShape> classify=null)
        {
            var set=new DecorSet();var points=new HashSet<int>();foreach(var block in castle.Blocks)points.Add(block.Key.VertexIndex);
            foreach(int gate in FindGates(castle,points,classify))AddGate(castle,grid,set,gate);
            AddWalkwayTorches(castle,set,look.torch_every_points);return set;
        }

        // Empty ground points beside a ground block that are a gate or gatehouse, lowest index first.
        private static List<int> FindGates(VertexCastleState castle, IEnumerable<int> blockPoints,Func<VertexAddress,CellShape> classify=null)
        {
            var candidates = new SortedSet<int>();
            foreach (int point in blockPoints)
                if (castle.Contains(new VertexAddress(point, 0)))
                    foreach (int next in castle.Topology.GetVertexNeighbors(point))
                        if (!castle.Contains(new VertexAddress(next, 0))) candidates.Add(next);
            var gates = new List<int>();
            foreach (int point in candidates)
                if (VertexClassifier.IsGateway(classify!=null?classify(new VertexAddress(point,0)):castle.Classify(new VertexAddress(point, 0)))) gates.Add(point);
            return gates;
        }

        // AC-3, AC-4, AC-5: a banner for a gatehouse, a torch on each wall point of any gate, all on the side nearer the map edge.
        private static void AddGate(VertexCastleState castle, GridData grid, DecorSet set, int gate)
        {
            var address = new VertexAddress(gate, 0);
            bool gatehouse = VertexClassifier.TryGetGatehouse(castle, address, out int wallA, out int wallB, out _, out _);
            if (!gatehouse && !VertexClassifier.TryGetGateWalls(castle, gate, out wallA, out wallB)) return;
            Vector2 outward = OuterSide(castle, grid, gate, wallA, wallB);
            if (gatehouse)
            {
                castle.TryGetBlock(new VertexAddress(Math.Min(wallA, wallB), 0), out BlockRecord record);
                set.Banners.Add(new DecorBanner(gate, wallA, wallB, record.ColorIndex, outward));
            }
            set.Torches.Add(new DecorTorch(wallA, 0, gate, outward));
            set.Torches.Add(new DecorTorch(wallB, 0, gate, outward));
        }

        // The perpendicular to the passage that points to the side whose neighbour is nearest the map edge (ties: lowest index).
        private static Vector2 OuterSide(VertexCastleState castle, GridData grid, int gate, int wallA, int wallB)
        {
            Vector2 along = (grid.Vertices[wallB] - grid.Vertices[wallA]).normalized;
            Vector2 across = new Vector2(-along.y, along.x);
            (int Distance, int Index) positive = (int.MaxValue, int.MaxValue), negative = positive;
            foreach (int next in castle.Topology.GetVertexNeighbors(gate))
            {
                if (next == wallA || next == wallB) continue;
                var entry = (castle.BorderDistances[next], next);
                if (Vector2.Dot(grid.Vertices[next] - grid.Vertices[gate], across) >= 0f)
                { if (entry.CompareTo(positive) < 0) positive = entry; }
                else if (entry.CompareTo(negative) < 0) negative = entry;
            }
            return negative.CompareTo(positive) < 0 ? -across : across;
        }

        // AC-5: on each reachable run, torches at least `every` grid steps apart along the run (lowest index first), clear of
        // door and stair-landing points; at least one even when every point is a door or landing.
        private static void AddWalkwayTorches(VertexCastleState castle, DecorSet set, int every)
        {
            foreach (AccessRun run in castle.Access.Runs)
            {
                if (!run.Reachable) continue;
                var onRun = new HashSet<int>(run.Walkways);
                var clear = new HashSet<int>(run.Walkways);
                foreach (AccessDoor door in run.Doors) clear.Remove(door.Walkway);
                if (run.Stair.HasValue) clear.Remove(run.Stair.Value.Wall);
                var candidates = new List<int>(clear);
                if (candidates.Count == 0) candidates.Add(run.Walkways[0]);
                candidates.Sort();
                var tooClose = new HashSet<int>();
                foreach (int point in candidates)
                {
                    if (tooClose.Contains(point)) continue;
                    set.Torches.Add(new DecorTorch(point, run.Level, -1, Vector2.zero));
                    var frontier = new List<int> { point };
                    var seen = new HashSet<int> { point };
                    for (int step = 1; step < every; step++)
                    {
                        var next = new List<int>();
                        foreach (int at in frontier)
                            foreach (int around in castle.Topology.GetVertexNeighbors(at))
                                if (onRun.Contains(around) && seen.Add(around)) next.Add(around);
                        tooClose.UnionWith(next);
                        frontier = next;
                    }
                }
            }
        }

        // AC-6: trees inside qualifying cells, in clumps.
        private static void AddTrees(VertexCastleState castle, GridData grid, DecorSet set, SiegeLookSettings.DecorLook look,
            List<int> gates)
        {
            QuadTopology topology = castle.Topology;
            int count = topology.VertexCount;
            var distance = new int[count];
            var blocked = new bool[count];
            var queue = new Queue<int>();
            for (int i = 0; i < count; i++) distance[i] = int.MaxValue;
            void Source(int vertex)
            {
                if (distance[vertex] == 0) return;
                distance[vertex] = 0;
                queue.Enqueue(vertex);
            }
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
            {
                Source(block.Key.VertexIndex);
                if (block.Key.Level == 0) blocked[block.Key.VertexIndex] = true;
            }
            foreach (VertexAddress column in castle.Columns)
            {
                Source(column.VertexIndex);
                if (column.Level == 0) blocked[column.VertexIndex] = true;
            }
            foreach (AccessStair stair in castle.Stairs) Source(stair.Point);
            foreach (int gate in gates) { Source(gate); blocked[gate] = true; } // a closed gate shuts the courtyard
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (int next in topology.GetVertexNeighbors(at))
                    if (distance[next] == int.MaxValue) { distance[next] = distance[at] + 1; queue.Enqueue(next); }
            }

            // Ground reached from the map edge without crossing the castle; free ground it cannot reach is a courtyard.
            var reached = new bool[count];
            for (int i = 0; i < count; i++)
                if (topology.IsBorderVertex(i) && !blocked[i]) { reached[i] = true; queue.Enqueue(i); }
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (int next in topology.GetVertexNeighbors(at))
                    if (!blocked[next] && !reached[next]) { reached[next] = true; queue.Enqueue(next); }
            }

            int quads = topology.QuadCount;
            var qualifies = new bool[quads];
            for (int quad = 0; quad < quads; quad++)
            {
                if (grid.IsRock(quad)) continue;
                int[] corners = topology.GetCorners(quad);
                int needed = reached[corners[0]] ? look.tree_clearance : look.tree_courtyard_clearance;
                bool fits = true;
                foreach (int corner in corners) fits &= distance[corner] >= needed && !castle.IsWater(corner); // story 029: never beside water
                qualifies[quad] = fits;
            }
            bool Starts(int quad) => qualifies[quad] && Hash(quad, 1) < look.tree_clump_chance;
            float levelHeight = grid.TerrainLevelHeight;
            for (int quad = 0; quad < quads; quad++)
            {
                if (!qualifies[quad]) continue;
                bool starts = Starts(quad), joins = false;
                if (!starts)
                    for (int side = 0; side < 4 && !joins; side++)
                    {
                        int near = topology.GetNeighbor(quad, side);
                        joins = near >= 0 && Starts(near) && Hash(quad, 2) < NeighbourTreeChance;
                    }
                if (!starts && !joins) continue;
                int[] corners = topology.GetCorners(quad);
                Vector2 centre = Vector2.zero;
                float edge = float.PositiveInfinity;
                for (int i = 0; i < 4; i++)
                {
                    centre += grid.Vertices[corners[i]] * 0.25f;
                    edge = Mathf.Min(edge, Vector2.Distance(grid.Vertices[corners[i]], grid.Vertices[corners[(i + 1) % 4]]));
                }
                float width = CrownOfEdge * edge * (0.85f + 0.3f * Hash(quad, 3));
                float height = Mathf.Min(look.tree_max_height * levelHeight * (0.7f + 0.3f * Hash(quad, 4)), width * HeightOverWidth);
                float ground = grid.TerrainHeight(quad);
                Vector2 jitter = new Vector2(Hash(quad, 5) - 0.5f, Hash(quad, 6) - 0.5f) * (0.24f * edge);
                set.Trees.Add(new DecorTree(quad, centre + jitter, width, height, Hash(quad, 8) * 360f, ground));
                if (!starts) continue;
                float turn = Hash(quad, 7) * Mathf.PI * 2f;
                Vector2 apart = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (0.26f * edge);
                set.Trees.Add(new DecorTree(quad, centre - jitter * 0.5f + apart, width * SecondTreeScale,
                    height * SecondTreeScale, Hash(quad, 9) * 360f, ground));
            }
        }
    }
}
