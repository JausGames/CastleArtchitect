using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>
    /// The Siege economy (story 080, brief item 36), parsed from <c>Assets/Data/Siege/EconomyData.json</c> (schema and
    /// formulas in <c>EconomyData.md</c>). Immutable. Sandbox never builds one: it has no credits and no prices.
    /// </summary>
    public sealed class EconomySettings
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name.
        [Serializable] private sealed class RoleDto { public float tower; public float wall; public float house; }
        [Serializable] private sealed class ChallengesDto { public int challenge_bonus = -1; public float kill_seconds = -1f; }

        [Serializable]
        private sealed class FileDto
        {
            public float base_cost = -1f;
            public float height_factor;
            public RoleDto role_modifier;
            public int column_cost = -1;
            public int gatehouse_cost = -1;
            public int water_cost = -1;
            public int starting_credits = -1;
            public int wave_income = -1;
            public float repair_factor = -1f;
            public int keep_repair_value = -1;
            public ChallengesDto challenges;
        }

        /// <summary><c>base</c>: the price of a ground block before its role modifier.</summary>
        public float BaseCost { get; }

        /// <summary>Each level up multiplies <see cref="BaseCost"/> by this.</summary>
        public float HeightFactor { get; }

        /// <summary>Added to the price of a tower block.</summary>
        public float TowerModifier { get; }

        /// <summary>Added to the price of a wall block.</summary>
        public float WallModifier { get; }

        /// <summary>Added to the price of a house block.</summary>
        public float HouseModifier { get; }

        /// <summary>Price of each derived support column.</summary>
        public int ColumnCost { get; }

        /// <summary>Price of each completed gatehouse.</summary>
        public int GatehouseCost { get; }

        /// <summary>Price of each water point enemies can reach.</summary>
        public int WaterCost { get; }

        /// <summary>Credits at the start of a Siege run.</summary>
        public int StartingCredits { get; }

        /// <summary>Credits paid after each wave (story 082 pays them).</summary>
        public int WaveIncome { get; }

        /// <summary>
        /// Story 082: <c>repair_factor</c> in <c>repair_cost = ceil(cost × repair_factor × missing / max)</c>
        /// (<see cref="RepairRule"/>).
        /// </summary>
        public float RepairFactor { get; }

        /// <summary>Story 082: the keep's cost in the repair formula (<c>keep_repair_value</c>); the keep has no block cost.</summary>
        public int KeepRepairValue { get; }

        /// <summary>
        /// Story 083: the factor a house reward puts on a house block's price (1 without one). Not in the data file: the reward data
        /// holds it, and <see cref="WithRewards"/> sets it.
        /// </summary>
        public float HouseCostFactor { get; }

        /// <summary>Story 085: <c>challenges.challenge_bonus</c>, the credits a met boss wave challenge pays.</summary>
        public int ChallengeBonus { get; }

        /// <summary>Story 085: <c>challenges.kill_seconds</c>, the time the kill challenge allows; 0 without the block.</summary>
        public float ChallengeKillSeconds { get; }

        /// <summary>Story 085: whether boss waves carry a challenge: the data file has a <c>challenges</c> block.</summary>
        public bool HasChallenges => ChallengeKillSeconds > 0f;

        /// <summary>Make the settings directly (tests). Throws on a value the data file would refuse.</summary>
        public EconomySettings(float baseCost, float heightFactor, float towerModifier, float wallModifier,
            float houseModifier, int columnCost, int gatehouseCost, int waterCost, int startingCredits, int waveIncome,
            float repairFactor, int keepRepairValue, float houseCostFactor = 1f, int challengeBonus = 0,
            float challengeKillSeconds = 0f)
        {
            if (challengeBonus < 0) throw new FormatException("challenge_bonus must be 0 or more.");
            if (!(challengeKillSeconds >= 0f)) throw new FormatException("kill_seconds must be 0 or more.");
            ChallengeBonus = challengeBonus;
            ChallengeKillSeconds = challengeKillSeconds;
            if (!(repairFactor >= 0f)) throw new FormatException("repair_factor must be 0 or more.");
            if (!(houseCostFactor >= 0f)) throw new FormatException("The house cost factor must be 0 or more.");
            HouseCostFactor = houseCostFactor;
            if (keepRepairValue < 0) throw new FormatException("keep_repair_value must be 0 or more.");
            if (!(baseCost >= 0f)) throw new FormatException("base_cost must be 0 or more.");
            if (!(heightFactor > 0f)) throw new FormatException("height_factor must be above 0.");
            if (float.IsNaN(towerModifier) || float.IsNaN(wallModifier) || float.IsNaN(houseModifier))
                throw new FormatException("role_modifier values must be numbers.");
            if (columnCost < 0) throw new FormatException("column_cost must be 0 or more.");
            if (gatehouseCost < 0) throw new FormatException("gatehouse_cost must be 0 or more.");
            if (waterCost < 0) throw new FormatException("water_cost must be 0 or more.");
            if (startingCredits < 0) throw new FormatException("starting_credits must be 0 or more.");
            if (waveIncome < 0) throw new FormatException("wave_income must be 0 or more.");
            BaseCost = baseCost;
            HeightFactor = heightFactor;
            TowerModifier = towerModifier;
            WallModifier = wallModifier;
            HouseModifier = houseModifier;
            ColumnCost = columnCost;
            GatehouseCost = gatehouseCost;
            WaterCost = waterCost;
            StartingCredits = startingCredits;
            WaveIncome = waveIncome;
            RepairFactor = repairFactor;
            KeepRepairValue = keepRepairValue;
        }

        /// <summary>
        /// Parse the JSON text of the economy data file. A missing key or a value out of range throws. The <c>challenges</c> block
        /// (story 085) may be left out as a whole: there are then no challenges.
        /// </summary>
        public static EconomySettings Parse(string json)
        {
            FileDto file = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<FileDto>(json);
            if (file == null) throw new FormatException("EconomyData.json is empty.");
            if (file.role_modifier == null) throw new FormatException("EconomyData.json has no role_modifier.");
            // JsonUtility fills an absent block with a default object, so presence is found in the text.
            bool challenges = Regex.IsMatch(json, "\"challenges\"\\s*:\\s*\\{");
            if (challenges && !(file.challenges.kill_seconds > 0f))
                throw new FormatException("challenges.kill_seconds is missing or not above 0.");
            return new EconomySettings(file.base_cost, file.height_factor, file.role_modifier.tower,
                file.role_modifier.wall, file.role_modifier.house, file.column_cost, file.gatehouse_cost,
                file.water_cost, file.starting_credits, file.wave_income, file.repair_factor, file.keep_repair_value,
                1f, challenges ? file.challenges.challenge_bonus : 0, challenges ? file.challenges.kill_seconds : 0f);
        }

        /// <summary>
        /// Story 083: these prices as the rewards change them: house blocks cost <paramref name="houseCostFactor"/> times as much and
        /// repairs <paramref name="repairFactorMultiplier"/> times as much (1 for no change). Everything else is copied.
        /// </summary>
        public EconomySettings WithRewards(float houseCostFactor, float repairFactorMultiplier) =>
            new EconomySettings(BaseCost, HeightFactor, TowerModifier, WallModifier, HouseModifier, ColumnCost, GatehouseCost,
                WaterCost, StartingCredits, WaveIncome, RepairFactor * repairFactorMultiplier, KeepRepairValue,
                HouseCostFactor * houseCostFactor, ChallengeBonus, ChallengeKillSeconds);

        /// <summary>The role modifier for <paramref name="role"/>: tower, wall or house; 0 for any other shape.</summary>
        public float RoleModifier(CellShape role)
        {
            switch (role)
            {
                case CellShape.Tower: return TowerModifier;
                case CellShape.Wall: return WallModifier;
                case CellShape.House: return HouseModifier;
                default: return 0f;
            }
        }
    }
}
