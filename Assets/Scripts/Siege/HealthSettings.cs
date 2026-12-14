using CastleArchitect.Building;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>How badly a block or the keep is hurt, for the damage look (art bible 4.3: chip, crack, breach).</summary>
    public enum DamageTier
    {
        /// <summary>Undamaged.</summary>
        None,
        /// <summary>Lightly hurt.</summary>
        Chip,
        /// <summary>Badly hurt.</summary>
        Crack,
        /// <summary>Destroyed: the cell is a breach.</summary>
        Breach
    }

    /// <summary>
    /// Health of every block kind and the keep, plus the remaining-health fractions where the damage look changes
    /// (Brief MVP feature 6). Every value comes from the <c>health</c> block of the wave data file
    /// (<see cref="WaveSet"/>, schema in <c>WaveData.md</c>); nothing is defaulted in code.
    /// </summary>
    public sealed class HealthSettings
    {
        /// <summary>Smallest health a kind can have, so a block always takes at least one hit.</summary>
        public const float MinimumHealth = 1f;

        private readonly float _gate;
        private readonly float _gatehouse;
        private readonly float _wall;
        private readonly float _tower;
        private readonly float _house;
        private readonly float _keep;
        private readonly float _column;
        private readonly float _stair;
        private readonly float _drawbridge;
        private readonly float _chipBelow;
        private readonly float _crackBelow;

        /// <summary>How the keep grows with the castle and what its storeys add to its health (story 023).</summary>
        public KeepSettings Keep { get; }

        /// <summary>The battered-base rule's tuning and health bonus (story 019).</summary>
        public BatterSettings Batter { get; }

        /// <summary>Remaining-health fraction below which a block shows chips.</summary>
        public float ChipBelowFraction => _chipBelow;

        /// <summary>Remaining-health fraction below which a block shows cracks. Below the chip fraction.</summary>
        public float CrackBelowFraction => _crackBelow;

        /// <summary>Create settings. Health is raised to at least <see cref="MinimumHealth"/>; fractions are clamped to [0, 1].</summary>
        public HealthSettings(float gate, float wall, float tower, float house, float keep, float column,
            float chipBelowFraction, float crackBelowFraction, float gatehouse, KeepSettings keepGrowth, BatterSettings batter,
            float stair, float drawbridge)
        {
            Keep = keepGrowth;
            Batter = batter;
            _gatehouse = Mathf.Max(MinimumHealth, gatehouse);
            _column = Mathf.Max(MinimumHealth, column);
            _stair = Mathf.Max(MinimumHealth, stair);
            _drawbridge = Mathf.Max(MinimumHealth, drawbridge);
            _gate = Mathf.Max(MinimumHealth, gate);
            _wall = Mathf.Max(MinimumHealth, wall);
            _tower = Mathf.Max(MinimumHealth, tower);
            _house = Mathf.Max(MinimumHealth, house);
            _keep = Mathf.Max(MinimumHealth, keep);
            _chipBelow = Mathf.Clamp01(chipBelowFraction);
            _crackBelow = Mathf.Clamp01(crackBelowFraction);
        }

        /// <summary>Full health of whatever a cell of <paramref name="shape"/> holds; zero for an empty cell.</summary>
        public float HealthFor(CellShape shape)
        {
            switch (shape)
            {
                case CellShape.Gate: return _gate;
                case CellShape.Gatehouse: return _gatehouse;
                case CellShape.Wall: return _wall;
                case CellShape.Tower: return _tower;
                case CellShape.House: return _house;
                case CellShape.Keep: return _keep;
                case CellShape.Column: return _column;
                case CellShape.Stair: return _stair;
                case CellShape.Drawbridge: return _drawbridge;
                default: return 0f;
            }
        }

        /// <summary>Full health of a support column (story 013), attacked where it stands on the ground.</summary>
        public float ColumnHealth => _column;

        /// <summary>The damage look for a remaining-health fraction in [0, 1]. Zero or less is a breach.</summary>
        public DamageTier TierOf(float fraction)
        {
            if (fraction <= 0f) return DamageTier.Breach;
            if (fraction < _crackBelow) return DamageTier.Crack;
            if (fraction < _chipBelow) return DamageTier.Chip;
            return DamageTier.None;
        }
    }
}
