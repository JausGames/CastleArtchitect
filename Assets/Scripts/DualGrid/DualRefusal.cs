namespace CastleArchitect.DualGrid
{
    /// <summary>Why a dual-grid placement or removal changed nothing (story 031).</summary>
    public enum DualRefusal
    {
        /// <summary>Nothing refused.</summary>
        None,
        /// <summary>The vertex does not exist, or the level is negative.</summary>
        OffBoard,
        /// <summary>The level is at or above <c>BuildSettings.HeightStepCount</c>.</summary>
        AboveCap,
        /// <summary>The level is above ground and the vertex has no block one level down.</summary>
        Unsupported,
        /// <summary>The vertex already holds a block at this level.</summary>
        AlreadyOccupied,
        /// <summary>A removal found no block to remove.</summary>
        Empty
    }
}
