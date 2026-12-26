using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 084: the settings of the endless waves, the <c>endless</c> block of <c>WaveData.json</c> (schema in <c>WaveData.md</c>;
    /// values from <c>production/qa/balance-2026-12-23.md</c> §4 and §5). Numbers are kept as doubles, so the unit counts round the
    /// same way everywhere.
    /// </summary>
    public sealed class EndlessSettings
    {
        /// <summary>The type that takes what the other types' shares leave of a wave.</summary>
        public const string FillerType = "walker";

        /// <summary>A unit type that joins the waves at <see cref="FirstWave"/>.</summary>
        public sealed class Newcomer
        {
            /// <summary>The unit type, a name in the roster.</summary>
            public string Type { get; }

            /// <summary>The first wave (from 1) the type has a share of.</summary>
            public int FirstWave { get; }

            /// <summary>Most of a wave's budget the type takes, 0 to 1 (a boss wave may give it more).</summary>
            public double ShareCap { get; }

            /// <summary>Cost of one unit of the type, in walker-equivalents.</summary>
            public double Threat { get; }

            internal Newcomer(string type, int firstWave, double shareCap, double threat)
            {
                Type = type;
                FirstWave = firstWave;
                ShareCap = shareCap;
                Threat = threat;
            }
        }

        [Serializable] private sealed class UnitDto { public int first_wave = -1; public double share_cap = double.NaN; public double threat = double.NaN; }
        [Serializable] private sealed class UnitsDto
        {
            public UnitDto walker; public UnitDto runner; public UnitDto brute; public UnitDto ram; public UnitDto climber;
            public UnitDto sapper; public UnitDto archer;
        }
        [Serializable] private sealed class BossSharesDto { public double brute = double.NaN; public double ram = double.NaN; }
        [Serializable] private sealed class GroupsDto { public int from_wave = -1; public int groups = -1; }
        [Serializable] private sealed class EndlessDto
        {
            public double count_growth = double.NaN; public double rate_step = double.NaN; public double rate_cap = double.NaN;
            public double health_step = double.NaN; public double damage_step = double.NaN; public int share_ramp_waves = -1;
            public int boss_every = -1; public double boss_budget_multiplier = double.NaN; public BossSharesDto boss_shares;
            public int boss_groups = -1; public GroupsDto[] groups_by_wave; public int max_units = -1; public UnitsDto units;
        }
        [Serializable] private sealed class FileDto { public EndlessDto endless; }

        /// <summary>Each wave past the preset multiplies the last preset wave's budget by this once more.</summary>
        public double CountGrowth { get; private set; }

        /// <summary>Spawn rate added per wave past the preset, in units per second.</summary>
        public double RateStep { get; private set; }

        /// <summary>The fastest spawn rate of a wave past the preset, in units per second.</summary>
        public double RateCap { get; private set; }

        /// <summary>Health added per wave past the preset, as a fraction of a unit's health.</summary>
        public double HealthStep { get; private set; }

        /// <summary>Damage added per wave past the preset, as a fraction of a unit's damage.</summary>
        public double DamageStep { get; private set; }

        /// <summary>Waves it takes a new type's share to reach its cap.</summary>
        public int ShareRampWaves { get; private set; }

        /// <summary>Every this many waves is a boss wave.</summary>
        public int BossEvery { get; private set; }

        /// <summary>Multiplier on a boss wave's budget.</summary>
        public double BossBudgetMultiplier { get; private set; }

        /// <summary>Formation groups of a boss wave.</summary>
        public int BossGroups { get; private set; }

        /// <summary>Most units in one wave; past it the units get the health of the ones left out.</summary>
        public int MaxUnits { get; private set; }

        /// <summary>Threat of one walker (<see cref="FillerType"/>).</summary>
        public double FillerThreat { get; private set; }

        /// <summary>Every other type, ordered by first wave, then as in <see cref="UnitRoster.TypeNames"/>.</summary>
        public IReadOnlyList<Newcomer> Newcomers => _newcomers;

        private readonly List<Newcomer> _newcomers = new List<Newcomer>();
        private double _bossBrute, _bossRam;
        private int[] _groupsFrom, _groups;

        /// <summary>The most formation groups any wave can have.</summary>
        public int MostGroups
        {
            get
            {
                int most = BossGroups;
                foreach (int groups in _groups) most = Math.Max(most, groups);
                return most;
            }
        }

        /// <summary>The least share of a boss wave's budget <paramref name="type"/> takes once introduced (<c>boss_shares</c>); 0 for none.</summary>
        public double BossShareOf(string type) => type == "brute" ? _bossBrute : type == "ram" ? _bossRam : 0d;

        /// <summary>Formation groups of an ordinary wave number <paramref name="wave"/> (<c>groups_by_wave</c>).</summary>
        public int GroupsAt(int wave)
        {
            int groups = _groups[0];
            for (int i = 1; i < _groups.Length && wave >= _groupsFrom[i]; i++) groups = _groups[i];
            return groups;
        }

        private EndlessSettings() { }

        /// <summary>
        /// The <c>endless</c> block of the wave data text <paramref name="json"/>, or null when it has none. A block with a key missing
        /// or out of range is refused with a <see cref="FormatException"/> that names it.
        /// </summary>
        public static EndlessSettings Read(string json)
        {
            // JsonUtility fills an absent block with a default object, so presence is found in the text.
            if (!Regex.IsMatch(json, "\"endless\"\\s*:\\s*\\{")) return null;
            EndlessDto dto = JsonUtility.FromJson<FileDto>(json).endless;
            var settings = new EndlessSettings
            {
                CountGrowth = Above0(dto.count_growth, "count_growth"),
                RateStep = AtLeast0(dto.rate_step, "rate_step"),
                RateCap = Above0(dto.rate_cap, "rate_cap"),
                HealthStep = AtLeast0(dto.health_step, "health_step"),
                DamageStep = AtLeast0(dto.damage_step, "damage_step"),
                ShareRampWaves = AtLeast1(dto.share_ramp_waves, "share_ramp_waves"),
                BossEvery = AtLeast1(dto.boss_every, "boss_every"),
                BossBudgetMultiplier = Above0(dto.boss_budget_multiplier, "boss_budget_multiplier"),
                BossGroups = Groups(dto.boss_groups, "boss_groups"),
                MaxUnits = AtLeast1(dto.max_units, "max_units"),
                _bossBrute = Share(dto.boss_shares?.brute ?? double.NaN, "boss_shares.brute"),
                _bossRam = Share(dto.boss_shares?.ram ?? double.NaN, "boss_shares.ram"),
                FillerThreat = Above0(dto.units?.walker?.threat ?? double.NaN, "units.walker.threat")
            };

            GroupsDto[] steps = dto.groups_by_wave;
            if (steps == null || steps.Length == 0) throw new FormatException("WaveData: endless.groups_by_wave is missing or empty");
            settings._groupsFrom = new int[steps.Length];
            settings._groups = new int[steps.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                string at = $"groups_by_wave[{i}]";
                int from = AtLeast1(steps[i].from_wave, at + ".from_wave");
                if (i == 0 ? from != 1 : from <= settings._groupsFrom[i - 1])
                    throw new FormatException($"WaveData: endless.{at}.from_wave: the first is 1 and each next one is higher");
                settings._groupsFrom[i] = from;
                settings._groups[i] = Groups(steps[i].groups, at + ".groups");
            }

            UnitsDto units = dto.units;
            UnitDto[] dtos = { units.walker, units.runner, units.brute, units.ram, units.climber, units.sapper, units.archer };
            double most = 0d;
            for (int i = 0; i < dtos.Length; i++)
            {
                string type = UnitRoster.TypeNames[i], at = "units." + type;
                if (type == FillerType) continue;
                var newcomer = new Newcomer(type, AtLeast1(dtos[i]?.first_wave ?? -1, at + ".first_wave"),
                    Share(dtos[i]?.share_cap ?? double.NaN, at + ".share_cap"), Above0(dtos[i]?.threat ?? double.NaN, at + ".threat"));
                most += Math.Max(newcomer.ShareCap, settings.BossShareOf(type));
                int place = settings._newcomers.Count;
                while (place > 0 && settings._newcomers[place - 1].FirstWave > newcomer.FirstWave) place--;
                settings._newcomers.Insert(place, newcomer);
            }
            if (most > 1d + 1e-9)
                throw new FormatException("WaveData: endless.units share_cap and boss_shares add up to more than 1");
            return settings;
        }

        private static double Given(double value, string key)
        {
            if (double.IsNaN(value)) throw new FormatException($"WaveData: endless.{key} is missing");
            return value;
        }

        private static double Above0(double value, string key) =>
            Given(value, key) > 0d ? value : throw new FormatException($"WaveData: endless.{key} is not above 0");

        private static double AtLeast0(double value, string key) =>
            Given(value, key) >= 0d ? value : throw new FormatException($"WaveData: endless.{key} is below 0");

        private static double Share(double value, string key) =>
            AtLeast0(value, key) <= 1d ? value : throw new FormatException($"WaveData: endless.{key} is above 1");

        private static int AtLeast1(int value, string key) =>
            value >= 1 ? value : throw new FormatException($"WaveData: endless.{key} is missing or below 1");

        private static int Groups(int value, string key) => AtLeast1(value, key) <= BoardSides.Count ? value
            : throw new FormatException($"WaveData: endless.{key} is above the {BoardSides.Count} sides of the board");
    }

    /// <summary>One generated wave (story 084) before its groups have sides: <see cref="Arriving"/> gives the wave that spawns.</summary>
    public sealed class GeneratedWave
    {
        /// <summary>The wave number, from 1.</summary>
        public int Number { get; }

        /// <summary>The wave's units by type, spawned in this order: walkers first, then each type by its first wave.</summary>
        public IReadOnlyList<WaveGroup> Mix { get; }

        /// <summary>Units spawned per second.</summary>
        public float SpawnRate { get; }

        /// <summary>Multiplier on every unit's health, the excess over <c>max_units</c> included.</summary>
        public float HealthFactor { get; }

        /// <summary>Multiplier on every unit's damage.</summary>
        public float DamageFactor { get; }

        /// <summary>Whether this is a boss wave.</summary>
        public bool Boss { get; }

        /// <summary>Formation groups the wave should come in.</summary>
        public int GroupCount { get; }

        /// <summary>The six sides in the order this run and wave prefer them: the groups take the first reachable ones.</summary>
        public IReadOnlyList<int> SideOrder { get; }

        /// <summary>Units the budget buys before <c>max_units</c> is applied.</summary>
        public double UncappedCount { get; }

        internal GeneratedWave(int number, IReadOnlyList<WaveGroup> mix, float spawnRate, float healthFactor, float damageFactor,
            bool boss, int groupCount, IReadOnlyList<int> sideOrder, double uncappedCount)
        {
            Number = number;
            Mix = mix;
            SpawnRate = spawnRate;
            HealthFactor = healthFactor;
            DamageFactor = damageFactor;
            Boss = boss;
            GroupCount = groupCount;
            SideOrder = sideOrder;
            UncappedCount = uncappedCount;
        }

        /// <summary>
        /// The wave as it spawns on a castle where <paramref name="isReachable"/> says which sides units can come from. One group comes
        /// from any side. Several come from the first <see cref="GroupCount"/> reachable sides of <see cref="SideOrder"/>, all within
        /// <paramref name="window"/> seconds; with fewer reachable sides there are that many groups, and with none one column from any side.
        /// </summary>
        public WaveDefinition Arriving(Func<int, bool> isReachable, float window)
        {
            WaveFormation formation = null;
            if (GroupCount > 1)
            {
                var sides = new List<int>(GroupCount);
                for (int i = 0; i < SideOrder.Count && sides.Count < GroupCount; i++)
                    if (isReachable(SideOrder[i])) sides.Add(SideOrder[i]);
                if (sides.Count > 0) formation = WaveFormation.FromSides(sides, window);
            }
            return new WaveDefinition(Mix, SpawnRate, formation, HealthFactor, DamageFactor, Boss);
        }
    }

    /// <summary>
    /// Story 084: the endless waves. The same data, run seed and wave number always give the same <see cref="GeneratedWave"/>.
    /// <para>For wave <c>N</c> (from 1), with <c>L</c> preset waves and <c>k = max(0, N - L)</c>:</para>
    /// <list type="bullet">
    /// <item><c>boss = N % boss_every == 0</c></item>
    /// <item><c>budget = count of preset wave min(N, L) x count_growth^k</c>, <c>x boss_budget_multiplier</c> on a boss wave. The
    /// budget is in walker-equivalents.</item>
    /// <item><c>spawn_rate</c>: the preset wave's up to <c>L</c>; past it <c>min(rate of preset wave L + rate_step x k, rate_cap)</c>.</item>
    /// <item><c>share(type, N) = min(share_cap, share_cap x (N - first_wave + 1) / share_ramp_waves)</c> from the type's first wave,
    /// 0 before; on a boss wave at least its <c>boss_shares</c>. Walkers take <c>max(0, 1 - the others)</c>.</item>
    /// <item><c>count(type) = floor(share x budget / threat)</c>; then, the largest remainder first, one unit more for each type whose
    /// threat still fits: <c>spent + threat &lt;= budget + 0.5</c>. Equal remainders go by first wave, walkers last.</item>
    /// <item>Over <c>max_units</c>, each count is scaled by <c>max_units / total</c> (largest remainder, so the sum is
    /// <c>max_units</c>) and health is multiplied by <c>total / max_units</c>.</item>
    /// <item><c>unit_health = base_health x (1 + health_step x k)</c>, <c>unit_damage = base_damage x (1 + damage_step x k)</c>.</item>
    /// <item><c>groups = boss_groups</c> on a boss wave, else <c>groups_by_wave</c>; the sides in an order shuffled from the run seed
    /// and the wave number.</item>
    /// </list>
    /// </summary>
    public sealed class WaveGenerator
    {
        // Part of the rounding rule, a story 084 call kept by the owner (2026-12-27); the balance review states no rounding rule,
        // this one reproduces its §4 table: a count may overshoot the budget by up to half a walker.
        private const double Overshoot = 0.5;
        private const double SameRemainder = 1e-9; // remainders closer than this are equal, whatever the float noise

        private readonly EndlessSettings _settings;
        private readonly IReadOnlyList<WaveDefinition> _preset;
        private readonly int _runSeed;

        /// <summary>
        /// Generate the waves of the run with seed <paramref name="runSeed"/>. <paramref name="preset"/> holds the preset waves
        /// (at least one): their unit counts are the first budgets and their spawn rates the first rates.
        /// </summary>
        public WaveGenerator(EndlessSettings settings, IReadOnlyList<WaveDefinition> preset, int runSeed)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (preset == null || preset.Count == 0) throw new ArgumentException("the preset has no waves", nameof(preset));
            _preset = preset;
            _runSeed = runSeed;
        }

        /// <summary>Whether units of <paramref name="type"/> are introduced by wave number <paramref name="wave"/>.</summary>
        public bool Introduced(string type, int wave)
        {
            if (type == EndlessSettings.FillerType) return true;
            foreach (EndlessSettings.Newcomer newcomer in _settings.Newcomers)
                if (newcomer.Type == type) return newcomer.FirstWave <= wave;
            return false;
        }

        /// <summary>The seed of the random stream of wave number <paramref name="wave"/> in a run with seed <paramref name="runSeed"/>.</summary>
        public static int StreamSeed(int runSeed, int wave) => unchecked((int)((uint)runSeed * 2654435761u + (uint)wave * 40503u));

        /// <summary>Wave number <paramref name="wave"/> (from 1) of this run; the rules are on <see cref="WaveGenerator"/>.</summary>
        public GeneratedWave Generate(int wave)
        {
            if (wave < 1) throw new ArgumentOutOfRangeException(nameof(wave), wave, "waves count from 1");
            int preset = _preset.Count;
            WaveDefinition basis = _preset[Math.Min(wave, preset) - 1];
            int past = Math.Max(0, wave - preset);
            bool boss = wave % _settings.BossEvery == 0;
            double budget = basis.EnemyCount * Math.Pow(_settings.CountGrowth, past);
            if (boss) budget *= _settings.BossBudgetMultiplier;
            double rate = past == 0 ? basis.SpawnRate : Math.Min(basis.SpawnRate + _settings.RateStep * past, _settings.RateCap);

            // The newcomers in first-wave order, then the walkers: the order equal remainders are taken in.
            int last = _settings.Newcomers.Count;
            var share = new double[last + 1];
            var threat = new double[last + 1];
            double others = 0d;
            for (int i = 0; i < last; i++)
            {
                EndlessSettings.Newcomer newcomer = _settings.Newcomers[i];
                threat[i] = newcomer.Threat;
                if (wave < newcomer.FirstWave) continue;
                share[i] = Math.Min(newcomer.ShareCap, newcomer.ShareCap * (wave - newcomer.FirstWave + 1) / _settings.ShareRampWaves);
                if (boss) share[i] = Math.Max(share[i], _settings.BossShareOf(newcomer.Type));
                others += share[i];
            }
            share[last] = Math.Max(0d, 1d - others);
            threat[last] = _settings.FillerThreat;

            var exact = new double[last + 1];
            var counts = new double[last + 1];
            double spent = 0d;
            for (int i = 0; i <= last; i++)
            {
                exact[i] = share[i] * budget / threat[i];
                counts[i] = Math.Floor(exact[i]);
                spent += counts[i] * threat[i];
            }
            foreach (int i in ByRemainder(exact, counts))
            {
                if (share[i] <= 0d || spent + threat[i] > budget + Overshoot) continue;
                counts[i]++;
                spent += threat[i];
            }

            double total = 0d;
            foreach (double count in counts) total += count;
            double health = 1d + _settings.HealthStep * past;
            if (total > _settings.MaxUnits)
            {
                health *= total / _settings.MaxUnits;
                double left = _settings.MaxUnits;
                for (int i = 0; i <= last; i++)
                {
                    exact[i] = counts[i] * _settings.MaxUnits / total;
                    counts[i] = Math.Floor(exact[i]);
                    left -= counts[i];
                }
                List<int> order = ByRemainder(exact, counts);
                for (int i = 0; i < left; i++) counts[order[i]]++;
            }

            var mix = new List<WaveGroup>();
            if (counts[last] > 0d) mix.Add(new WaveGroup(EndlessSettings.FillerType, (int)counts[last]));
            for (int i = 0; i < last; i++)
                if (counts[i] > 0d) mix.Add(new WaveGroup(_settings.Newcomers[i].Type, (int)counts[i]));

            return new GeneratedWave(wave, mix, (float)rate, (float)health, (float)(1d + _settings.DamageStep * past), boss,
                boss ? _settings.BossGroups : _settings.GroupsAt(wave), SideOrder(wave), total);
        }

        // The indices, the largest remainder first; equal remainders keep their order (a stable insertion sort).
        private static List<int> ByRemainder(double[] exact, double[] counts)
        {
            var order = new List<int>(exact.Length);
            for (int i = 0; i < exact.Length; i++)
            {
                int place = order.Count;
                while (place > 0 && exact[i] - counts[i] > exact[order[place - 1]] - counts[order[place - 1]] + SameRemainder) place--;
                order.Insert(place, i);
            }
            return order;
        }

        // The six sides shuffled by a small fixed generator, so the order is the same on every platform and Unity version.
        private int[] SideOrder(int wave)
        {
            var sides = new int[BoardSides.Count];
            for (int i = 0; i < sides.Length; i++) sides[i] = i;
            uint state = (uint)StreamSeed(_runSeed, wave);
            for (int i = sides.Length - 1; i > 0; i--)
            {
                state = unchecked(state + 0x9E3779B9u);
                uint z = state;
                z = unchecked((z ^ (z >> 16)) * 0x85EBCA6Bu);
                z = unchecked((z ^ (z >> 13)) * 0xC2B2AE35u);
                z ^= z >> 16;
                int pick = (int)(z % (uint)(i + 1));
                (sides[i], sides[pick]) = (sides[pick], sides[i]);
            }
            return sides;
        }
    }
}
