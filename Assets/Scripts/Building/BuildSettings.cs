using System;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>Designer-tunable maximum stack height and placeholder block dimensions.</summary>
    [Serializable]
    public sealed class BuildSettings
    {
        [Min(1)] [SerializeField] private int _heightStepCount = 6;
        [Min(0.1f)] [SerializeField] private float _blockHeight = 0.36f;
        [Range(0.2f, 0.95f)] [SerializeField] private float _footprintFraction = 0.72f;
        [Min(1)] [SerializeField] private int _maxOverhang = 2;

        /// <summary>
        /// N of the reach rule (story 013): a block in the air is supported up to this many cells, through blocks on its own
        /// level, from a cell with something solid under it. Beyond that a column is added. A span of up to 2N gets none.
        /// </summary>
        public int MaxOverhang { get => Math.Max(1, _maxOverhang); set => _maxOverhang = Math.Max(1, value); }

        /// <summary>Maximum number of buildable height layers.</summary>
        public int HeightStepCount { get => _heightStepCount; set => _heightStepCount = Math.Max(1, value); }

        /// <summary>World-space height of one block layer.</summary>
        public float BlockHeight { get => _blockHeight; set => _blockHeight = Mathf.Max(0.1f, value); }

        /// <summary>Fraction of a cell's width used by the placeholder cube.</summary>
        public float FootprintFraction { get => _footprintFraction; set => _footprintFraction = Mathf.Clamp(value, 0.2f, 0.95f); }

    }
}
