using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>What an octagon tower carries on its top (story 045).</summary>
    public enum TowerCap
    {
        /// <summary>No cap: the block is not the top of a tower.</summary>
        None,

        /// <summary>A moulded ring with crenels: a wall-walk reaches the tower.</summary>
        Crown,

        /// <summary>A roof: no wall-walk reaches the tower.</summary>
        Cone
    }

    /// <summary>
    /// The cap rule (story 045, <c>production/epics/castle-architect/story-045-bevelled-towers.md</c>). Pure and static, so the view, the
    /// decor and the tower marks read the same answer. Read it through <see cref="VertexCastleState.TowerCapAt"/>, which keeps the caps as
    /// they were while a siege runs.
    /// </summary>
    public static class TowerCapRule
    {
        /// <summary>
        /// The cap on <paramref name="block"/>, from the blocks standing now: none unless it is a tower block with nothing on it; a crown
        /// when at least one <see cref="AccessDoor"/> of the castle's <see cref="VertexCastleState.Access"/> names its grid point; else a cone.
        /// </summary>
        public static TowerCap Compute(VertexCastleState castle, VertexAddress block)
        {
            var above = new VertexAddress(block.VertexIndex, block.Level + 1);
            if (!castle.Contains(block) || castle.Contains(above) || castle.IsColumn(above) || castle.Classify(block) != CellShape.Tower)
                return TowerCap.None;
            foreach (AccessRun run in castle.Access.Runs)
                foreach (AccessDoor door in run.Doors)
                    if (door.Tower == block.VertexIndex) return TowerCap.Crown;
            return TowerCap.Cone;
        }
    }
}
