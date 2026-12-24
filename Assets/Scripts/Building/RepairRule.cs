using System;

namespace CastleArchitect.Building
{
    /// <summary>
    /// What a repair costs in Siege (story 082, brief item 38). Pure and static, next to <see cref="CostRule"/>. Frozen
    /// formula (values in <see cref="EconomySettings"/>, schema in <c>Assets/Data/Siege/EconomyData.md</c>):
    /// <code>
    /// repair_cost = ceil(cost × repair_factor × missing_health / max_health)
    /// </code>
    /// <c>cost</c> is the piece's <see cref="CostRule.BlockCost"/> at its level and current role for a wall, tower or house
    /// block. Pieces with no block cost follow the balance review's rule (<c>production/qa/balance-2026-12-23.md</c>,
    /// section 7): a gatehouse costs <c>gatehouse_cost</c>, a support column <c>column_cost</c>, the keep
    /// <c>keep_repair_value</c>; gates, drawbridges and stairs are free, so they repair for free.
    /// </summary>
    public static class RepairRule
    {
        // Health is stored as a float fraction: half health can read 0.50000006, and ceil would charge one credit too many.
        private const double Tolerance = 1e-4;

        /// <summary>The <c>cost</c> term of the formula for a piece of <paramref name="role"/> at <paramref name="level"/> (0 on its ground).</summary>
        public static int PieceCost(EconomySettings economy, CellShape role, int level)
        {
            if (economy == null) throw new ArgumentNullException(nameof(economy));
            switch (role)
            {
                case CellShape.Wall:
                case CellShape.Tower:
                case CellShape.House: return CostRule.BlockCost(economy, level, role);
                case CellShape.Gatehouse: return economy.GatehouseCost;
                case CellShape.Column: return economy.ColumnCost;
                case CellShape.Keep: return economy.KeepRepairValue;
                default: return 0; // gates, drawbridges, stairs: free to build, free to repair
            }
        }

        /// <summary>
        /// Credits to bring a piece of <paramref name="role"/> at <paramref name="level"/> back to full health from
        /// <paramref name="remainingFraction"/> of it (1 is undamaged and costs 0).
        /// </summary>
        public static int Cost(EconomySettings economy, CellShape role, int level, float remainingFraction)
        {
            double missing = Math.Min(1.0, Math.Max(0.0, 1.0 - remainingFraction));
            double raw = PieceCost(economy, role, level) * (double)economy.RepairFactor * missing;
            return Math.Max(0, (int)Math.Ceiling(raw - Tolerance));
        }
    }
}
