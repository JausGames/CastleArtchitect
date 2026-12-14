using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>A derived drawbridge (story 029): it lies over one water point, between a gate and the far bank.</summary>
    public readonly struct Drawbridge : IEquatable<Drawbridge>
    {
        /// <summary>The gate or gatehouse point the bridge belongs to.</summary>
        public int Gate { get; }

        /// <summary>The one water point the bridge spans. The castle and the siege know the bridge by this point.</summary>
        public int Water { get; }

        /// <summary>The dry point on the far bank.</summary>
        public int FarBank { get; }

        /// <summary>Create a drawbridge.</summary>
        public Drawbridge(int gate, int water, int farBank)
        {
            Gate = gate;
            Water = water;
            FarBank = farBank;
        }

        /// <summary>Whether both bridges join the same points.</summary>
        public bool Equals(Drawbridge other) => Gate == other.Gate && Water == other.Water && FarBank == other.FarBank;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is Drawbridge other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(Gate, Water, FarBank);
    }

    /// <summary>
    /// Where water can go and which gates get a drawbridge (story 029, <c>design/game-brief.md</c>). Pure and static, next to
    /// <see cref="AccessRule"/> and <see cref="SupportRule"/>. The outer side of a gate is the side nearer the map border
    /// (<see cref="VertexCastleState.BorderDistances"/>), as for the gatehouse banner.
    /// </summary>
    public static class MoatRule
    {
        /// <summary>
        /// Why the ground itself refuses water at <paramref name="point"/> (AC-2): off the grid, rock, the map border, or cells at
        /// different terrain levels around it. <see cref="PlacementRefusal.None"/> when it can hold water.
        /// </summary>
        public static PlacementRefusal CheckGround(QuadTopology topology, int point)
        {
            if (point < 0 || point >= topology.VertexCount) return PlacementRefusal.OutsideGrid;
            if (topology.IsBorderVertex(point)) return PlacementRefusal.MapBorder;
            IReadOnlyList<int> quads = topology.GetVertexQuads(point);
            foreach (int quad in quads)
                if (topology.IsRock(quad)) return PlacementRefusal.RockCannotBeDug;
            foreach (int quad in quads)
                if (topology.GroundLevel(quad) != topology.GroundLevel(quads[0])) return PlacementRefusal.UnevenGround;
            return PlacementRefusal.None;
        }

        /// <summary>
        /// The drawbridges of the castle, one at most per gate or gatehouse (AC-4). Reads the blocks, columns, stairs and water,
        /// never the bridges that stand now. Gates choose in index order and a water point carries one bridge, so the same
        /// castle always gives the same bridges.
        /// </summary>
        public static List<Drawbridge> Compute(VertexCastleState castle)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            var bridges = new List<Drawbridge>();
            var gates = new SortedSet<int>();
            foreach (int water in castle.Water)
                foreach (int next in castle.Topology.GetVertexNeighbors(water))
                    if (VertexClassifier.IsGateway(castle.Classify(new VertexAddress(next, 0)))) gates.Add(next);
            var taken = new HashSet<int>();
            foreach (int gate in gates)
                if (TryFindBridge(castle, gate, taken, out Drawbridge bridge))
                {
                    taken.Add(bridge.Water);
                    bridges.Add(bridge);
                }
            return bridges;
        }

        // The free water point on the gate's outer side that has a far bank, nearest the map edge, then lowest index.
        private static bool TryFindBridge(VertexCastleState castle, int gate, HashSet<int> taken, out Drawbridge bridge)
        {
            bridge = default;
            if (!VertexClassifier.TryGetGateWalls(castle, gate, out int wallA, out int wallB)) return false;
            var best = (Distance: int.MaxValue, Water: int.MaxValue);
            foreach (int water in OuterSide(castle, gate, wallA, wallB))
            {
                var entry = (castle.BorderDistances[water], water);
                if (!castle.IsWater(water) || taken.Contains(water) || entry.CompareTo(best) >= 0) continue;
                int farBank = FindFarBank(castle, gate, water);
                if (farBank < 0) continue;
                best = entry;
                bridge = new Drawbridge(gate, water, farBank);
            }
            return best.Water != int.MaxValue;
        }

        // The two walls part the gate's neighbours, in their order round it, into two sides. The outer one holds the neighbour
        // nearest the map edge (ties: lowest index).
        private static List<int> OuterSide(VertexCastleState castle, int gate, int wallA, int wallB)
        {
            int[] around = castle.Topology.GetVertexNeighbors(gate);
            int first = Array.IndexOf(around, wallA), second = Array.IndexOf(around, wallB);
            List<int> outer = null;
            var nearest = (int.MaxValue, int.MaxValue);
            foreach ((int from, int to) in new[] { (first, second), (second, first + around.Length) })
            {
                var side = new List<int>();
                var near = (int.MaxValue, int.MaxValue);
                for (int i = from + 1; i < to; i++)
                {
                    int next = around[i % around.Length];
                    side.Add(next);
                    var entry = (castle.BorderDistances[next], next);
                    if (entry.CompareTo(near) < 0) near = entry;
                }
                if (outer != null && near.CompareTo(nearest) >= 0) continue;
                outer = side;
                nearest = near;
            }
            return outer;
        }

        // The open dry point across the water from the gate: of the water point's neighbours, the one most steps round it from
        // the gate, then nearest the map edge, then lowest index. One beside the gate (one step round) is across only where the
        // water point has three neighbours and so nothing farther round. -1 when there is none.
        private static int FindFarBank(VertexCastleState castle, int gate, int water)
        {
            int[] around = castle.Topology.GetVertexNeighbors(water);
            int at = Array.IndexOf(around, gate), least = Math.Min(2, around.Length / 2);
            var best = (int.MaxValue, int.MaxValue, -1);
            for (int i = 0; i < around.Length; i++)
            {
                int apart = Math.Abs(i - at);
                apart = Math.Min(apart, around.Length - apart);
                if (apart < least || !IsOpenDryGround(castle, around[i])) continue;
                var entry = (-apart, castle.BorderDistances[around[i]], around[i]);
                if (entry.CompareTo(best) < 0) best = entry;
            }
            return best.Item3;
        }

        private static bool IsOpenDryGround(VertexCastleState castle, int point) =>
            !castle.IsWater(point) && !castle.IsRock(point) && castle.Classify(new VertexAddress(point, 0)) == CellShape.Empty;
    }
}
