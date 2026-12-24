using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>What a reward does (story 083). One value per key in <c>RewardData.json</c>'s <c>effect</c>.</summary>
    public enum RewardEffect
    {
        /// <summary>Tower damage, plus <c>value</c> (a fraction) per stack.</summary>
        TowerDamage,
        /// <summary>Tower range, plus <c>value</c> per stack.</summary>
        TowerRange,
        /// <summary>Tower fire rate, plus <c>value</c> per stack.</summary>
        FireRate,
        /// <summary>Hit units burn: <c>value</c> damage a second per stack for <c>value2</c> seconds, ignoring armour.</summary>
        FireArrows,
        /// <summary>A hit deals <c>value</c> (a fraction, per stack) of its damage to units within <c>value2</c> world units of the target.</summary>
        Splash,
        /// <summary>Plus <c>value</c> per stack to the damage dealt to the unit types the reward names (<see cref="RewardDef.UnitTypes"/>).</summary>
        Piercing,
        /// <summary>Towers of <c>value</c> levels or more shoot two arrows.</summary>
        DoubleShot,
        /// <summary>The flanking bonus grows by <c>value</c> per stack.</summary>
        FlankBonus,
        /// <summary>Wall health, plus <c>value</c> (a fraction) per stack.</summary>
        WallHealth,
        /// <summary>Gate and drawbridge health, plus <c>value</c> per stack.</summary>
        GateHealth,
        /// <summary>Gatehouse health plus <c>value</c> points and the gatehouse fire bonus plus <c>value2</c>, per stack.</summary>
        Gatehouse,
        /// <summary>The battered-base health bonus grows by <c>value</c> per stack.</summary>
        BatterBonus,
        /// <summary>The keep has <c>value</c> more health per storey, per stack.</summary>
        KeepHealth,
        /// <summary>Climbers cannot pass walls of <c>value2</c> levels or more: the climb limit is <c>value</c> levels.</summary>
        ClimbLimit,
        /// <summary><c>value</c> more credits after each wave, per stack.</summary>
        WaveIncome,
        /// <summary><c>value</c> (a fraction) of the unspent credits is added after each wave, up to <see cref="RewardSettings.InterestCap"/>.</summary>
        Interest,
        /// <summary>Repairs cost <c>value</c> (a fraction) less.</summary>
        RepairDiscount,
        /// <summary>Houses cost <c>value</c> (a fraction) less.</summary>
        HouseDiscount,
        /// <summary>The first <c>value</c> rerolls of each offer are free (per stack); the rest cost <c>value2</c> (a fraction) less.</summary>
        RerollDiscount,
        /// <summary>Units walk (and climb) <c>value</c> (a fraction) slower while it lasts.</summary>
        SlowUnits,
        /// <summary>Tower damage is multiplied by 1 plus <c>value</c> while it lasts.</summary>
        DoubleDamage,
        /// <summary>When the wave is cleared, everything damaged is repaired for free.</summary>
        FreeRepair
    }

    /// <summary>One reward of the list: what it does, how it reads on a card, how often it stacks and how long it lasts.</summary>
    public sealed class RewardDef
    {
        /// <summary>The stable key (saves, Sandbox toggles, tests).</summary>
        public string Id { get; }

        /// <summary>What it does.</summary>
        public RewardEffect Effect { get; }

        /// <summary>Attack, Defence, Economy or For a few waves (the card's tag when it lasts the whole run).</summary>
        public string Category { get; }

        /// <summary>The card's title.</summary>
        public string Name { get; }

        /// <summary>The card's text, with <c>{pct}</c> and <c>{pct2}</c> (the values as percentages), <c>{n}</c> and <c>{n2}</c> (the values).</summary>
        public string Body { get; }

        /// <summary>The first number of the effect.</summary>
        public float Value { get; }

        /// <summary>The second number of the effect, where it has one.</summary>
        public float Value2 { get; }

        /// <summary>How many times it can be taken; 1 means it does not stack.</summary>
        public int MaxStacks { get; }

        /// <summary>Waves it lasts after it is taken; 0 means the whole run.</summary>
        public int Waves { get; }

        /// <summary>The unit types an effect keyed by type (piercing) applies to.</summary>
        public IReadOnlyList<string> UnitTypes { get; }

        /// <summary>It is offered only once one of these unit types has appeared in the waves; empty means always.</summary>
        public IReadOnlyList<string> NeedsUnits { get; }

        /// <summary>Whether it lasts a number of waves instead of the run.</summary>
        public bool Timed => Waves > 0;

        /// <summary>Make a reward (tests, and <see cref="RewardSettings.Parse"/>).</summary>
        public RewardDef(string id, RewardEffect effect, string category, string name, string body, float value, float value2,
            int maxStacks, int waves, IReadOnlyList<string> unitTypes = null, IReadOnlyList<string> needsUnits = null)
        {
            if (string.IsNullOrEmpty(id)) throw new FormatException("A reward has no id.");
            if (maxStacks < 1) throw new FormatException("Reward " + id + ": max_stacks must be 1 or more.");
            if (waves < 0) throw new FormatException("Reward " + id + ": waves must be 0 or more.");
            Id = id;
            Effect = effect;
            Category = category ?? "";
            Name = name ?? id;
            Body = body ?? "";
            Value = value;
            Value2 = value2;
            MaxStacks = maxStacks;
            Waves = waves;
            UnitTypes = unitTypes ?? Array.Empty<string>();
            NeedsUnits = needsUnits ?? Array.Empty<string>();
        }

        /// <summary>The card text with its numbers filled in.</summary>
        public string Describe() => Body
            .Replace("{pct}", Number(Value * 100f)).Replace("{pct2}", Number(Value2 * 100f)).Replace("{n}", Number(Value)).Replace("{n2}", Number(Value2));

        /// <summary>The card's footer: its category, or how long it lasts ("1 WAVE", "3 WAVES").</summary>
        public string Tag => Timed ? Waves + (Waves == 1 ? " WAVE" : " WAVES") : Category.ToUpperInvariant();

        private static string Number(float value) =>
            Mathf.Approximately(value, Mathf.Round(value)) ? ((int)Mathf.Round(value)).ToString(CultureInfo.InvariantCulture)
                : value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The rewards and how they are offered (story 083, brief item 39), parsed from <c>Assets/Data/Siege/RewardData.json</c>
    /// (schema in <c>RewardData.md</c>). Immutable. Every number of every reward lives in that file.
    /// </summary>
    public sealed class RewardSettings
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name.
        [Serializable]
        private sealed class RewardDto
        {
            public string id; public string effect; public string category; public string name; public string body;
            public float value; public float value2; public int max_stacks = 1; public int waves;
            public string[] unit_types; public string[] needs_units;
        }

        [Serializable]
        private sealed class FileDto
        {
            public int offer_size = -1; public int reroll_cost = -1; public int reroll_step = -1; public int interest_cap = -1;
            public float burn_tick_seconds = -1f; public RewardDto[] rewards;
        }

        private static readonly Dictionary<string, RewardEffect> s_effects = BuildEffectKeys();

        private readonly List<RewardDef> _rewards;

        /// <summary>How many rewards an offer shows.</summary>
        public int OfferSize { get; }

        /// <summary>What the first reroll of an offer costs.</summary>
        public int RerollCost { get; }

        /// <summary>What each later reroll of the same offer adds.</summary>
        public int RerollStep { get; }

        /// <summary>The most credits interest adds after a wave.</summary>
        public int InterestCap { get; }

        /// <summary>Seconds between the damage ticks of fire arrows.</summary>
        public float BurnTickSeconds { get; }

        /// <summary>Every reward, in the order of the file.</summary>
        public IReadOnlyList<RewardDef> Rewards => _rewards;

        /// <summary>Make the settings directly (tests). Throws on a value the data file would refuse.</summary>
        public RewardSettings(int offerSize, int rerollCost, int rerollStep, int interestCap, float burnTickSeconds,
            IEnumerable<RewardDef> rewards)
        {
            if (offerSize < 1) throw new FormatException("offer_size must be 1 or more.");
            if (rerollCost < 0) throw new FormatException("reroll_cost must be 0 or more.");
            if (rerollStep < 0) throw new FormatException("reroll_step must be 0 or more.");
            if (interestCap < 0) throw new FormatException("interest_cap must be 0 or more.");
            if (!(burnTickSeconds > 0f)) throw new FormatException("burn_tick_seconds must be above 0.");
            OfferSize = offerSize;
            RerollCost = rerollCost;
            RerollStep = rerollStep;
            InterestCap = interestCap;
            BurnTickSeconds = burnTickSeconds;
            _rewards = new List<RewardDef>(rewards ?? throw new ArgumentNullException(nameof(rewards)));
            var seen = new HashSet<string>();
            foreach (RewardDef reward in _rewards)
                if (!seen.Add(reward.Id)) throw new FormatException("Two rewards share the id " + reward.Id + ".");
        }

        /// <summary>The reward with <paramref name="id"/>, or null.</summary>
        public RewardDef Find(string id)
        {
            foreach (RewardDef reward in _rewards)
                if (reward.Id == id) return reward;
            return null;
        }

        /// <summary>Parse the JSON text of the reward data file. A missing key or a value out of range throws.</summary>
        public static RewardSettings Parse(string json)
        {
            FileDto file = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<FileDto>(json);
            if (file == null || file.rewards == null) throw new FormatException("RewardData.json has no rewards.");
            var rewards = new List<RewardDef>();
            foreach (RewardDto dto in file.rewards)
            {
                if (dto.effect == null || !s_effects.TryGetValue(dto.effect, out RewardEffect effect))
                    throw new FormatException("Reward " + dto.id + ": unknown effect '" + dto.effect + "'.");
                rewards.Add(new RewardDef(dto.id, effect, dto.category, dto.name, dto.body, dto.value, dto.value2,
                    dto.max_stacks, dto.waves, dto.unit_types, dto.needs_units));
            }
            return new RewardSettings(file.offer_size, file.reroll_cost, file.reroll_step, file.interest_cap,
                file.burn_tick_seconds, rewards);
        }

        private static Dictionary<string, RewardEffect> BuildEffectKeys()
        {
            var keys = new Dictionary<string, RewardEffect>();
            foreach (RewardEffect effect in Enum.GetValues(typeof(RewardEffect)))
            {
                var key = new System.Text.StringBuilder();
                foreach (char c in effect.ToString())
                {
                    if (char.IsUpper(c) && key.Length > 0) key.Append('_');
                    key.Append(char.ToLowerInvariant(c));
                }
                keys[key.ToString()] = effect;
            }
            return keys;
        }
    }
}
