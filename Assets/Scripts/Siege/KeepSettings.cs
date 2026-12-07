using System;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// The growing keep's rule (story 023, <c>design/game-brief.md</c> expansion item 21), from the flat <c>keep_*</c> keys of
    /// <c>WaveData.json</c> (<c>WaveData.md</c>). A keep's storeys are derived state, never blocks: they follow the castle, so
    /// undo, redo and loading need no history of their own.
    /// </summary>
    public sealed class KeepSettings
    {
        /// <summary>Blocks in the castle (the keep excluded) that add one storey. At least 1.</summary>
        public int StoreyBlocks { get; }

        /// <summary>Most storeys the keep can have. At least 1.</summary>
        public int MaxStoreys { get; }

        /// <summary>Health the keep gains for each storey above the first, on top of <c>health.keep</c>.</summary>
        public float HealthPerStorey { get; }

        /// <summary>Create the settings; counts are raised to 1 and health to 0.</summary>
        public KeepSettings(int storeyBlocks, int maxStoreys, float healthPerStorey)
        {
            StoreyBlocks = Math.Max(1, storeyBlocks);
            MaxStoreys = Math.Max(1, maxStoreys);
            HealthPerStorey = Mathf.Max(0f, healthPerStorey);
        }

        /// <summary>
        /// The storeys the keep has now: <c>clamp(1 + floor(blocks / StoreyBlocks), 1, MaxStoreys)</c>, where blocks counts every
        /// player block in the castle (a stack counts each block; the keep does not). A keep of N storeys occupies levels
        /// <c>k</c> to <c>k + N - 1</c> of its own point (k is the keep's level, 0 by default), so it stops at the first level
        /// above its own that holds a block or a derived support column, and at the level cap. It never removes a block.
        /// </summary>
        public int StoreysOf(VertexCastleState castle)
        {
            VertexAddress keep = castle.KeepVertex;
            int blocks = 0;
            foreach (var block in castle.Blocks) blocks++;
            blocks--; // the keep itself
            int storeys = Math.Min(Math.Max(1, Math.Min(MaxStoreys, 1 + blocks / StoreyBlocks)), Math.Max(1, castle.LevelCap - keep.Level));
            for (int i = 1; i < storeys; i++)
            {
                var above = new VertexAddress(keep.VertexIndex, keep.Level + i);
                if (castle.Contains(above) || castle.IsColumn(above)) return i; // a derived support column is solid too
            }
            return storeys;
        }

        /// <summary>Full keep health for <paramref name="storeys"/>: <paramref name="baseHealth"/> plus <see cref="HealthPerStorey"/> per storey above the first.</summary>
        public float MaxHealthFor(float baseHealth, int storeys) => baseHealth + (storeys - 1) * HealthPerStorey;
    }
}
