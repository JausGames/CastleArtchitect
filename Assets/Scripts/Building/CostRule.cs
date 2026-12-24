using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// What one castle is worth in Siege credits (story 080, brief item 36). Pure and static, next to
    /// <see cref="SupportRule"/> and <see cref="MoatRule"/>. Frozen formulas (values in <see cref="EconomySettings"/>):
    /// <code>
    /// block_cost   = max(0, round(base × height_factor^level + role_modifier[role]))     (halves round up)
    /// castle_value = Σ block_cost + column_cost × columns + gatehouse_cost × gatehouses
    ///              + water_cost × water points enemies can reach from the board edge
    /// edit_price   = castle_value after the edit − castle_value before it
    /// </code>
    /// <c>level</c> is 0 on the block's own ground and <c>role</c> its inferred shape (<see cref="VertexClassifier"/>); the
    /// keep is free, and so are stairs and gates (derived, never counted). Whatever has faced a wave counts 0
    /// (<see cref="IWaveFacedMarks"/>). Because the value depends only on the castle as it stands, any sequence of edits,
    /// undos and redos that ends where it started moves no credits, and a castle that starts at value 0 can never be sold
    /// for more than was paid.
    /// </summary>
    public static class CostRule
    {
        /// <summary>
        /// Price of one block at <paramref name="level"/> (0 on its ground) with role <paramref name="role"/>:
        /// <c>max(0, round(base × height_factor^level + role_modifier[role]))</c>, halves rounded away from zero. The keep
        /// costs 0.
        /// </summary>
        public static int BlockCost(EconomySettings economy, int level, CellShape role)
        {
            if (economy == null) throw new ArgumentNullException(nameof(economy));
            if (role == CellShape.Keep) return 0;
            double raw = economy.BaseCost * Math.Pow(economy.HeightFactor, Math.Max(0, level)) + economy.RoleModifier(role);
            if (role == CellShape.House) raw *= economy.HouseCostFactor; // story 083: a house reward
            return Math.Max(0, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
        }

        /// <summary>The castle's value: the sum of <see cref="Breakdown"/>'s four terms.</summary>
        public static int Value(VertexCastleState castle, EconomySettings economy, IWaveFacedMarks faced = null) =>
            Breakdown(castle, economy, faced).Total;

        /// <summary>
        /// The castle's value term by term. Blocks, columns, gatehouses and water marked in <paramref name="faced"/> (may be
        /// null: nothing has faced a wave) count 0.
        /// </summary>
        public static CastleValue Breakdown(VertexCastleState castle, EconomySettings economy, IWaveFacedMarks faced = null)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            if (economy == null) throw new ArgumentNullException(nameof(economy));

            int blocks = 0;
            var groundBlocks = new List<int>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
            {
                if (block.Key.Level == 0) groundBlocks.Add(block.Key.VertexIndex);
                if (faced != null && faced.IsBlockFaced(block.Key)) continue;
                blocks += BlockCost(economy, block.Key.Level, castle.Classify(block.Key));
            }

            int columns = 0;
            foreach (VertexAddress column in castle.Columns)
                if (faced == null || !faced.IsColumnFaced(column)) columns++;

            int gatehouses = 0;
            foreach (int gatehouse in Gatehouses(castle, groundBlocks))
                if (faced == null || !faced.IsGatehouseFaced(gatehouse)) gatehouses++;

            int water = 0;
            if (castle.Water.Count > 0)
            {
                HashSet<int> reached = ReachableGround(castle);
                foreach (int point in castle.Water)
                    if ((faced == null || !faced.IsWaterFaced(point)) && IsWaterReachable(castle, reached, point)) water++;
            }

            return new CastleValue(blocks, columns * economy.ColumnCost, gatehouses * economy.GatehouseCost,
                water * economy.WaterCost);
        }

        /// <summary>The ground points that are gatehouses now (story 017). Only points next to a ground block can be one.</summary>
        public static List<int> Gatehouses(VertexCastleState castle) => Gatehouses(castle, GroundBlockPoints(castle));

        private static List<int> Gatehouses(VertexCastleState castle, List<int> groundBlocks)
        {
            var seen = new HashSet<int>();
            var found = new List<int>();
            foreach (int block in groundBlocks)
                foreach (int point in castle.Topology.GetVertexNeighbors(block))
                    if (seen.Add(point) && castle.Classify(new VertexAddress(point, 0)) == CellShape.Gatehouse) found.Add(point);
            return found;
        }

        private static List<int> GroundBlockPoints(VertexCastleState castle)
        {
            var points = new List<int>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (block.Key.Level == 0) points.Add(block.Key.VertexIndex);
            return points;
        }

        /// <summary>
        /// The dry ground points enemies can walk to from the board edge without breaking anything: empty ground
        /// (<see cref="CellShape.Empty"/> at level 0, not rock, not water), joined by grid edges, with no step of more
        /// than one terrain level. Blocks, support columns, stairs, gates, gatehouses, drawbridges and the keep stop them.
        /// </summary>
        public static HashSet<int> ReachableGround(VertexCastleState castle)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            QuadTopology topology = castle.Topology;
            var reached = new HashSet<int>();
            var open = new Queue<int>();
            for (int v = 0; v < topology.VertexCount; v++)
                if (topology.IsBorderVertex(v) && IsWalkable(castle, v) && reached.Add(v)) open.Enqueue(v);
            while (open.Count > 0)
            {
                int point = open.Dequeue();
                foreach (int next in topology.GetVertexNeighbors(point))
                    if (!reached.Contains(next) && IsStep(castle, point, next) && IsWalkable(castle, next))
                    {
                        reached.Add(next);
                        open.Enqueue(next);
                    }
            }
            return reached;
        }

        /// <summary>Whether water point <paramref name="point"/> borders reached ground (<see cref="ReachableGround"/>).</summary>
        public static bool IsWaterReachable(VertexCastleState castle, HashSet<int> reached, int point)
        {
            foreach (int next in castle.Topology.GetVertexNeighbors(point))
                if (reached.Contains(next) && IsStep(castle, next, point)) return true;
            return false;
        }

        private static bool IsWalkable(VertexCastleState castle, int point) =>
            !castle.IsRock(point) && !castle.IsWater(point) &&
            castle.Classify(new VertexAddress(point, 0)) == CellShape.Empty;

        private static bool IsStep(VertexCastleState castle, int from, int to) =>
            Math.Abs(castle.GroundLevel(to) - castle.GroundLevel(from)) <= 1;
    }

    /// <summary>A castle's value in credits, term by term (<see cref="CostRule.Breakdown"/>).</summary>
    public readonly struct CastleValue
    {
        /// <summary>Σ block_cost of the blocks that have not faced a wave.</summary>
        public int Blocks { get; }

        /// <summary>column_cost × the support columns that have not faced a wave.</summary>
        public int Columns { get; }

        /// <summary>gatehouse_cost × the gatehouses that have not faced a wave.</summary>
        public int Gatehouses { get; }

        /// <summary>water_cost × the reachable water points that have not faced a wave.</summary>
        public int Water { get; }

        /// <summary>The whole value.</summary>
        public int Total => Blocks + Columns + Gatehouses + Water;

        /// <summary>Make a value from its four terms.</summary>
        public CastleValue(int blocks, int columns, int gatehouses, int water)
        {
            Blocks = blocks;
            Columns = columns;
            Gatehouses = gatehouses;
            Water = water;
        }
    }

    /// <summary>What has faced a wave and so counts 0 in <see cref="CostRule"/> (kept by <see cref="CreditLedger"/>).</summary>
    public interface IWaveFacedMarks
    {
        /// <summary>Whether the block at <paramref name="block"/> has faced a wave.</summary>
        bool IsBlockFaced(VertexAddress block);

        /// <summary>Whether the support column at <paramref name="column"/> has faced a wave.</summary>
        bool IsColumnFaced(VertexAddress column);

        /// <summary>Whether the gatehouse on ground point <paramref name="point"/> has faced a wave.</summary>
        bool IsGatehouseFaced(int point);

        /// <summary>Whether the water on <paramref name="point"/> has faced a wave.</summary>
        bool IsWaterFaced(int point);
    }
}
