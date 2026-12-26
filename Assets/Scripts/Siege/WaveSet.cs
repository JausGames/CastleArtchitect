using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using CastleArchitect.Building;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>What a unit type may strike (story 071): <c>strikes</c> in the wave data file.</summary>
    public enum UnitStrikes
    {
        /// <summary>Any block, gate or the keep (<c>"any"</c>).</summary>
        Any,
        /// <summary>Gates and walls only (<c>"gates_walls"</c>).</summary>
        GatesWalls
    }

    /// <summary>Stats of one enemy type (story 071), read from the <c>units</c> table of the wave data file.</summary>
    public sealed class UnitStats
    {
        /// <summary>The type's name, a key of the <c>units</c> table (one of <see cref="UnitRoster.TypeNames"/>).</summary>
        public string Type { get; }

        /// <summary>Walking speed in world units per second.</summary>
        public float Speed { get; }

        /// <summary>Half the unit's total height, in world units.</summary>
        public float BodyScale { get; }

        /// <summary>Health points of one unit.</summary>
        public float Health { get; }

        /// <summary>Flat reduction of each hit the unit takes; see <see cref="DamageAfterArmour"/>.</summary>
        public float Armour { get; }

        /// <summary>Damage dealt to the attacked block or keep per strike.</summary>
        public float Damage { get; }

        /// <summary>Seconds between strikes.</summary>
        public float AttackInterval { get; }

        /// <summary>Distance, in world units from the target point, at which the unit stops and strikes.</summary>
        public float AttackRange { get; }

        /// <summary>What the unit may strike (story 072): see <see cref="CanStrike"/>.</summary>
        public UnitStrikes Strikes { get; }

        /// <summary>Distraction score past which the unit turns aside (story 074, <see cref="DistractionScore"/>); 0 means it never does, and never scores.</summary>
        public float DistractionThreshold { get; }

        /// <summary>Per-unit variation of <see cref="DistractionThreshold"/>, as a fraction of it, either way (story 074, <see cref="DistractionScore.DrawThreshold"/>).</summary>
        public float DistractionVariation { get; }

        /// <summary>
        /// Most units of this type on one raid, one building (story 074, <c>group_size</c>): a unit whose type already has this many on
        /// the building does not divert to it. 1 or more.
        /// </summary>
        public int GroupSize { get; }

        /// <summary>The least damage a hit does once armour has reduced it (<c>armour_min_damage</c>).</summary>
        public float MinDamageAfterArmour { get; }

        /// <summary>Multiplier on <see cref="Damage"/> against a gate, gatehouse or drawbridge (<c>gate_multiplier</c>); 1 for every other type.</summary>
        public float GateMultiplier { get; }

        /// <summary>
        /// Damage to the keep from this unit's blast (<c>blast_keep_damage</c>). Above 0 makes the unit a sapper: it blows up
        /// the first block on its route, whatever its health, or the keep with this damage, and is gone (story 072).
        /// </summary>
        public float BlastKeepDamage { get; }

        /// <summary>
        /// Seconds the unit may stand in front of something it may not strike before it gives up and leaves the field
        /// (<c>idle_give_up_seconds</c>); 0 means it waits for ever (story 072, the ram).
        /// </summary>
        public float IdleGiveUpSeconds { get; }

        /// <summary>Whether a unit that has stood <paramref name="idleSeconds"/> in front of something it may not strike gives up (<see cref="IdleGiveUpSeconds"/>).</summary>
        public bool GivesUpAfter(float idleSeconds) => IdleGiveUpSeconds > 0f && idleSeconds >= IdleGiveUpSeconds;

        /// <summary>Whether this unit blows itself up on its first strike instead of striking again and again.</summary>
        public bool Blasts => BlastKeepDamage > 0f;

        /// <summary>
        /// Seconds a climb takes per block level (<c>climb_time_per_level</c>, story 073). Above 0 makes the unit a climber: its route goes
        /// over walls where climbing is cheaper than breaking them; 0 for every other type.
        /// </summary>
        public float ClimbTimePerLevel { get; }

        /// <summary>Whether this unit climbs walls (story 073): see <see cref="ClimbTimePerLevel"/>.</summary>
        public bool Climbs => ClimbTimePerLevel > 0f;

        /// <summary>
        /// Whether this unit shoots instead of striking by hand (<c>attack</c> <c>"ranged"</c>, story 073, the archer): it stops for the
        /// nearest tower within <see cref="AttackRange"/>, even off its route, and its strikes are shots that land when they arrive.
        /// </summary>
        public bool Ranged { get; }

        /// <summary>Create unit stats.</summary>
        public UnitStats(string type, float speed, float bodyScale, float health, float armour, float damage, float attackInterval,
            float attackRange, UnitStrikes strikes, float distractionThreshold, float distractionVariation, float minDamageAfterArmour,
            float gateMultiplier = 1f, float blastKeepDamage = 0f, float idleGiveUpSeconds = 0f, float climbTimePerLevel = 0f,
            bool ranged = false, int groupSize = 1)
        {
            GroupSize = groupSize;
            ClimbTimePerLevel = climbTimePerLevel;
            Ranged = ranged;
            GateMultiplier = gateMultiplier;
            BlastKeepDamage = blastKeepDamage;
            IdleGiveUpSeconds = idleGiveUpSeconds;
            Type = type;
            Speed = speed;
            BodyScale = bodyScale;
            Health = health;
            Armour = armour;
            Damage = damage;
            AttackInterval = attackInterval;
            AttackRange = attackRange;
            Strikes = strikes;
            DistractionThreshold = distractionThreshold;
            DistractionVariation = distractionVariation;
            MinDamageAfterArmour = minDamageAfterArmour;
        }

        /// <summary>
        /// The damage a hit of <paramref name="hit"/> does to this unit: reduced by <see cref="Armour"/>, never below
        /// <see cref="MinDamageAfterArmour"/>, and never more than the hit itself, so a unit without armour takes every hit whole.
        /// </summary>
        public float DamageAfterArmour(float hit) => Mathf.Max(hit - Armour, Mathf.Min(hit, MinDamageAfterArmour));

        /// <summary>
        /// Story 083 (a slowing reward): these stats with the unit walking <paramref name="factor"/> times as fast, and climbing
        /// <c>1 / factor</c> times as long a level. Everything else is copied. 1 returns this object.
        /// </summary>
        public UnitStats WithSpeedFactor(float factor) => WithFactors(factor, 1f, 1f);

        /// <summary>
        /// These stats as a wave spawns them: the unit walking <paramref name="speed"/> times as fast and climbing <c>1 / speed</c> times
        /// as long a level (story 083; 0 or less counts as 1), with <paramref name="health"/> times the health and
        /// <paramref name="damage"/> times the damage, a sapper's blast included (story 084). Everything else is copied. All three 1
        /// returns this object.
        /// </summary>
        public UnitStats WithFactors(float speed, float health, float damage)
        {
            if (speed <= 0f) speed = 1f;
            if (Mathf.Approximately(speed, 1f) && Mathf.Approximately(health, 1f) && Mathf.Approximately(damage, 1f)) return this;
            return new UnitStats(Type, Speed * speed, BodyScale, Health * health, Armour, Damage * damage, AttackInterval, AttackRange,
                Strikes, DistractionThreshold, DistractionVariation, MinDamageAfterArmour, GateMultiplier, BlastKeepDamage * damage,
                IdleGiveUpSeconds, ClimbTimePerLevel / speed, Ranged, GroupSize);
        }

        /// <summary>
        /// Whether this unit may strike a cell of kind <paramref name="kind"/> on its route (a block, or the keep).
        /// <see cref="UnitStrikes.Any"/> strikes every block and the keep; <see cref="UnitStrikes.GatesWalls"/> only
        /// <see cref="EnemyPathfinder.IsGateOrWall"/> cells, never a house, a tower or the keep.
        /// </summary>
        public bool CanStrike(PathCellKind kind) => Strikes == UnitStrikes.Any
            ? kind != PathCellKind.Open
            : EnemyPathfinder.IsGateOrWall(kind);

        /// <summary>
        /// The damage of one strike at a cell of kind <paramref name="kind"/>: <see cref="Damage"/>, times
        /// <see cref="GateMultiplier"/> at a gate, gatehouse or drawbridge.
        /// </summary>
        public float StrikeDamageAt(PathCellKind kind) =>
            kind == PathCellKind.Gate || kind == PathCellKind.Gatehouse || kind == PathCellKind.Drawbridge ? Damage * GateMultiplier : Damage;
    }

    /// <summary>Every enemy type the wave data file defines, by name (story 071).</summary>
    public sealed class UnitRoster
    {
        /// <summary>The seven type names, in the order of the <c>units</c> table.</summary>
        public static readonly string[] TypeNames = { "walker", "runner", "brute", "ram", "climber", "sapper", "archer" };

        private readonly Dictionary<string, UnitStats> _types = new Dictionary<string, UnitStats>();

        /// <summary>Create a roster from the given types.</summary>
        public UnitRoster(IEnumerable<UnitStats> types)
        {
            foreach (UnitStats stats in types) _types[stats.Type] = stats;
        }

        /// <summary>Whether the roster has stats for <paramref name="type"/>.</summary>
        public bool Has(string type) => type != null && _types.ContainsKey(type);

        /// <summary>The stats of <paramref name="type"/>; throws when the roster has none.</summary>
        public UnitStats this[string type] => _types[type];

        /// <summary>Type names the roster holds.</summary>
        public IEnumerable<string> Types => _types.Keys;
    }

    /// <summary>One entry of a wave's mix: so many units of one type.</summary>
    public sealed class WaveGroup
    {
        /// <summary>The unit type, a name in the roster.</summary>
        public string Type { get; }

        /// <summary>Units of that type in the wave.</summary>
        public int Count { get; }

        /// <summary>Create a wave group.</summary>
        public WaveGroup(string type, int count)
        {
            Type = type;
            Count = count;
        }
    }

    /// <summary>One wave: a mix of unit types and how fast they appear.</summary>
    public sealed class WaveDefinition
    {
        /// <summary>The wave's units by type, spawned in this order.</summary>
        public IReadOnlyList<WaveGroup> Mix { get; }

        /// <summary>Units spawned over the course of the wave: the sum of the mix.</summary>
        public int EnemyCount { get; }

        /// <summary>Units spawned per second; zero or less spawns the whole wave at once.</summary>
        public float SpawnRate { get; }

        /// <summary>
        /// Story 075: how the wave arrives. <see cref="WaveFormation.Column"/> (one column from any side) unless the data or the
        /// creator says otherwise.
        /// </summary>
        public WaveFormation Formation { get; }

        /// <summary>Story 084: multiplier on the health of every unit of the wave; 1 for a preset wave.</summary>
        public float HealthFactor { get; }

        /// <summary>Story 084: multiplier on the damage of every unit of the wave; 1 for a preset wave.</summary>
        public float DamageFactor { get; }

        /// <summary>Story 084: whether this is a boss wave (the next-wave panel marks it).</summary>
        public bool IsBoss { get; }

        /// <summary>Create a wave definition that comes as one column from any side (<see cref="WaveFormation.Column"/>).</summary>
        public WaveDefinition(IReadOnlyList<WaveGroup> mix, float spawnRate) : this(mix, spawnRate, null) { }

        /// <summary>
        /// Create a wave definition that arrives in <paramref name="formation"/> (story 075; null is <see cref="WaveFormation.Column"/>).
        /// Each type of <paramref name="mix"/> is split evenly over the formation's groups (<see cref="WaveFormation.ShareOf"/>); the
        /// whole wave spawns at <paramref name="spawnRate"/> units a second (0 or less: each group all at its start). Story 084's wave
        /// generator builds its waves with this, with the health and damage multipliers and the boss mark.
        /// </summary>
        public WaveDefinition(IReadOnlyList<WaveGroup> mix, float spawnRate, WaveFormation formation, float healthFactor = 1f,
            float damageFactor = 1f, bool boss = false)
        {
            HealthFactor = healthFactor;
            DamageFactor = damageFactor;
            IsBoss = boss;
            Mix = mix;
            SpawnRate = spawnRate;
            Formation = formation ?? WaveFormation.Column;
            foreach (WaveGroup group in mix) EnemyCount += group.Count;
        }

        /// <summary>This wave arriving in <paramref name="formation"/> instead (story 075: the attack sides), otherwise unchanged.</summary>
        public WaveDefinition WithFormation(WaveFormation formation) =>
            new WaveDefinition(Mix, SpawnRate, formation, HealthFactor, DamageFactor, IsBoss);

        /// <summary>Units of formation group <paramref name="group"/>: its share of each type of the mix.</summary>
        public int CountOf(int group)
        {
            int count = 0;
            foreach (WaveGroup entry in Mix) count += Formation.ShareOf(entry.Count, group);
            return count;
        }

        /// <summary>
        /// The type of the unit formation group <paramref name="group"/> spawns <paramref name="index"/>-th (from 0): its shares of the
        /// mix's types, one type after another in mix order.
        /// </summary>
        public string GroupTypeAt(int group, int index)
        {
            foreach (WaveGroup entry in Mix)
            {
                int share = Formation.ShareOf(entry.Count, group);
                if (index < share) return entry.Type;
                index -= share;
            }
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        /// <summary>The type of the unit spawned <paramref name="index"/>-th (from 0): the mix's groups, one after another.</summary>
        public string TypeAt(int index)
        {
            foreach (WaveGroup group in Mix)
            {
                if (index < group.Count) return group.Type;
                index -= group.Count;
            }
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    /// <summary>
    /// The wave preset, parsed from <c>Assets/Data/Waves/WaveData.json</c> at runtime (schema in <c>WaveData.md</c>). A file is
    /// refused with a <see cref="FormatException"/> that names the key: a missing key, an unknown unit type or <c>strikes</c>
    /// value. A file in the format before story 071 (a <c>walker</c> block, waves of <c>enemy_count</c>) still loads, as walkers,
    /// with a log line.
    /// </summary>
    public sealed class WaveSet
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name. A key absent from the file keeps its
        // initial value: NaN, -1 or null mark it missing.
        [Serializable] private sealed class UnitDto
        {
            public float speed = float.NaN; public float body_scale = float.NaN; public float health = float.NaN;
            public float armour = float.NaN; public float damage = float.NaN; public float attack_interval = float.NaN;
            public float attack_range = float.NaN; public string strikes;
            public float distraction_threshold = float.NaN; public float distraction_variation = float.NaN;
            public float gate_multiplier = float.NaN; public float blast_keep_damage = float.NaN; public float idle_give_up_seconds = float.NaN;
            public float climb_time_per_level = float.NaN; public string attack; public int group_size = -1;
        }
        [Serializable] private sealed class UnitsDto
        {
            public UnitDto walker; public UnitDto runner; public UnitDto brute; public UnitDto ram; public UnitDto climber;
            public UnitDto sapper; public UnitDto archer;
        }
        [Serializable] private sealed class WalkerDto // the format before story 071
        {
            public float speed = float.NaN; public float body_scale = float.NaN; public float health = float.NaN;
            public float damage = float.NaN; public float attack_interval = float.NaN; public float attack_range = float.NaN;
        }
        [Serializable] private sealed class GroupDto { public string type; public int count = -1; }
        [Serializable] private sealed class FormationGroupDto { public string side; } // a number 0 to 5, or "any"
        [Serializable] private sealed class WaveDto
        {
            public GroupDto[] mix; public int enemy_count = -1; public float spawn_rate = float.NaN; public FormationGroupDto[] formation;
        }
        [Serializable] private sealed class HealthDto
        {
            public float gate; public float wall; public float tower; public float house; public float keep; public float column;
            public float chip_below_fraction; public float crack_below_fraction;
        }
        [Serializable] private sealed class FileDto
        {
            public UnitsDto units; public float armour_min_damage = float.NaN; public DistractionDto distraction;
            public WalkerDto walker; public HealthDto health; public WaveDto[] waves;
            public float gatehouse_health; public float gatehouse_fire_bonus;
            public int keep_storey_blocks; public int keep_max_storeys; public float keep_health_per_storey;
            public int batter_height; public float batter_width; public float batter_health_bonus;
            public float stair_health;
            public float drawbridge_health;
            public float formation_window = float.NaN;
        }

        [Serializable] private sealed class NearWeightDto // story 074
        {
            public float tower = float.NaN; public float house = float.NaN; public float wall = float.NaN; public float gate = float.NaN;
        }
        [Serializable] private sealed class DistractionDto // story 074
        {
            public float near_radius = float.NaN; public NearWeightDto near_weight; public float hit_weight = float.NaN;
            public float fade_per_second = float.NaN; public float cooldown_seconds = float.NaN; public float give_up_path_cost = float.NaN;
            public float raid_call_radius = float.NaN; public float raid_call_points = float.NaN; public float raid_call_chain_factor = float.NaN;
        }

        private const string WalkerType = "walker";

        /// <summary>
        /// Damage multiplier of a shot from one of the two towers flanking a gatehouse, at a walker attacking it (story 017).
        /// 1 means no bonus; values below 1 are raised to 1.
        /// </summary>
        public float GatehouseFireBonus { get; }

        /// <summary>Stats of every unit type, by name.</summary>
        public UnitRoster Units { get; }

        /// <summary>Health of every block kind and the keep, and the damage-look thresholds.</summary>
        public HealthSettings Health { get; }

        /// <summary>Waves in play order; later entries escalate.</summary>
        public WaveDefinition[] Waves { get; }

        /// <summary>
        /// The distraction settings (story 074, the <c>distraction</c> block); null for a file in the format before story 071, which
        /// plays without distraction.
        /// </summary>
        public DistractionSettings Distraction { get; }

        /// <summary>True when the file was in the format before story 071, in whole or in part, and was read as walkers.</summary>
        public bool LoadedOldFormat { get; }

        /// <summary>
        /// Story 075: seconds within which every group of a wave starts (<c>formation_window</c>); also the window of the attack sides
        /// set from outside and of generated waves. 0 when the file has none (allowed only while no wave has more than one group).
        /// </summary>
        public float FormationWindow { get; }

        /// <summary>
        /// Story 084: the settings of the endless waves (the <c>endless</c> block); null when the file has none, and Siege then repeats the
        /// last preset wave (story 082).
        /// </summary>
        public EndlessSettings Endless { get; }

        private WaveSet(UnitRoster units, HealthSettings health, WaveDefinition[] waves, float gatehouseFireBonus, bool oldFormat,
            DistractionSettings distraction, float formationWindow, EndlessSettings endless)
        {
            Endless = endless;
            FormationWindow = formationWindow;
            GatehouseFireBonus = Mathf.Max(1f, gatehouseFireBonus);
            Units = units;
            Health = health;
            Waves = waves;
            LoadedOldFormat = oldFormat;
            Distraction = distraction;
        }

        /// <summary>Parse the JSON text of a wave data file; throws <see cref="FormatException"/> with the reason when it is refused.</summary>
        public static WaveSet Parse(string json)
        {
            FileDto file = JsonUtility.FromJson<FileDto>(json);
            if (file == null) throw new FormatException("WaveData: the text is not a JSON object");
            bool oldUnits = IsMissing(file.units);
            UnitRoster units = oldUnits ? ReadOldWalker(file.walker) : ReadUnits(file.units, file.armour_min_damage);
            DistractionSettings distraction = oldUnits ? null : ReadDistraction(file.distraction);

            if (file.waves == null || file.waves.Length == 0) throw new FormatException("WaveData: waves is missing or empty");
            // Story 075: the reader may give an absent list and an empty one alike, so an empty formation is found in the text.
            Match empty = Regex.Match(json, "\"formation\"\\s*:\\s*\\[\\s*\\]");
            if (empty.Success)
                throw new FormatException($"WaveData: the formation at line {LineOf(json, empty.Index)} is an empty list: give it at least " +
                    "one group, or leave formation out for one column");
            if (file.formation_window < 0f) throw new FormatException("WaveData: formation_window is below 0");
            float window = float.IsNaN(file.formation_window) ? 0f : file.formation_window;
            bool oldWaves = false;
            var waves = new WaveDefinition[file.waves.Length];
            for (int i = 0; i < waves.Length; i++)
            {
                WaveDto wave = file.waves[i];
                string at = $"waves[{i}]";
                if (float.IsNaN(wave.spawn_rate)) throw new FormatException($"WaveData: {at}.spawn_rate is missing");
                var mix = new List<WaveGroup>();
                if (wave.mix != null && wave.mix.Length > 0)
                {
                    for (int g = 0; g < wave.mix.Length; g++)
                    {
                        GroupDto group = wave.mix[g];
                        string where = $"{at}.mix[{g}]";
                        if (string.IsNullOrEmpty(group.type)) throw new FormatException($"WaveData: {where}.type is missing");
                        if (group.count < 0) throw new FormatException($"WaveData: {where}.count is missing or below 0");
                        if (Array.IndexOf(UnitRoster.TypeNames, group.type) < 0)
                            throw new FormatException($"WaveData: {where}.type \"{group.type}\" is not a unit type " +
                                $"(known: {string.Join(", ", UnitRoster.TypeNames)})");
                        if (!units.Has(group.type))
                            throw new FormatException($"WaveData: {where}.type \"{group.type}\" has no stats: an old-format file defines walkers only");
                        mix.Add(new WaveGroup(group.type, group.count));
                    }
                }
                else if (wave.enemy_count >= 0)
                {
                    oldWaves = true;
                    mix.Add(new WaveGroup(WalkerType, wave.enemy_count));
                }
                else throw new FormatException($"WaveData: {at} has neither a mix nor an enemy_count");
                waves[i] = new WaveDefinition(mix, wave.spawn_rate, ReadFormation(wave.formation, at, file.formation_window, window));
            }
            if (oldUnits || oldWaves)
                Debug.Log("[WaveData] old format (" + (oldUnits ? "a walker block" : "") + (oldUnits && oldWaves ? ", " : "") +
                    (oldWaves ? "waves of enemy_count" : "") + "): loaded as walkers. Story 071 replaced it with the units table and wave mixes.");

            EndlessSettings endless = EndlessSettings.Read(json);
            if (endless != null && oldUnits) throw new FormatException("WaveData: endless needs the units table");
            if (endless != null && endless.MostGroups > 1 && float.IsNaN(file.formation_window))
                throw new FormatException("WaveData: formation_window is missing, and endless has waves of several groups");

            HealthDto health = file.health;
            return new WaveSet(units,
                new HealthSettings(health.gate, health.wall, health.tower, health.house, health.keep, health.column,
                    health.chip_below_fraction, health.crack_below_fraction, file.gatehouse_health,
                    new KeepSettings(file.keep_storey_blocks, file.keep_max_storeys, file.keep_health_per_storey),
                    new BatterSettings(file.batter_height, file.batter_width, file.batter_health_bonus),
                    file.stair_health, file.drawbridge_health), waves,
                file.gatehouse_fire_bonus, oldUnits || oldWaves, distraction, window, endless);
        }

        // Story 075: a wave's formation, or the one column when it has none. More than one group needs formation_window.
        private static WaveFormation ReadFormation(FormationGroupDto[] formation, string at, float fileWindow, float window)
        {
            if (formation == null || formation.Length == 0) return WaveFormation.Column;
            var groups = new FormationGroup[formation.Length];
            for (int g = 0; g < groups.Length; g++)
            {
                string side = formation[g]?.side, where = $"{at}.formation[{g}].side";
                if (string.IsNullOrEmpty(side)) throw new FormatException($"WaveData: {where} is missing");
                if (side == "any") groups[g] = new FormationGroup(BoardSides.Any);
                else if (int.TryParse(side, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && BoardSides.IsSide(number))
                    groups[g] = new FormationGroup(number);
                else throw new FormatException($"WaveData: {where} \"{side}\" is not a side 0 to {BoardSides.Count - 1} or \"any\"");
            }
            if (groups.Length > 1 && float.IsNaN(fileWindow))
                throw new FormatException($"WaveData: formation_window is missing, and {at}.formation has {groups.Length} groups");
            return new WaveFormation(groups, window);
        }

        private static int LineOf(string text, int index)
        {
            int line = 1;
            for (int i = 0; i < index; i++) if (text[i] == '\n') line++;
            return line;
        }

        // A units table the file does not have: absent, or present with not one key of any type.
        private static bool IsMissing(UnitsDto units)
        {
            if (units == null) return true;
            foreach (UnitDto unit in Each(units))
                if (unit != null && (unit.strikes != null || !float.IsNaN(unit.speed) || !float.IsNaN(unit.body_scale) ||
                    !float.IsNaN(unit.health) || !float.IsNaN(unit.armour) || !float.IsNaN(unit.damage) ||
                    !float.IsNaN(unit.attack_interval) || !float.IsNaN(unit.attack_range) ||
                    !float.IsNaN(unit.distraction_threshold) || !float.IsNaN(unit.distraction_variation))) return false;
            return true;
        }

        private static UnitDto[] Each(UnitsDto units) =>
            new[] { units.walker, units.runner, units.brute, units.ram, units.climber, units.sapper, units.archer };

        private static UnitRoster ReadUnits(UnitsDto table, float minDamage)
        {
            Need(minDamage, "armour_min_damage");
            UnitDto[] dtos = Each(table);
            var types = new List<UnitStats>();
            for (int i = 0; i < dtos.Length; i++)
            {
                string name = UnitRoster.TypeNames[i], at = "units." + name;
                UnitDto unit = dtos[i];
                if (unit == null || IsMissingUnit(unit)) throw new FormatException($"WaveData: {at} is missing");
                Need(unit.speed, at + ".speed");
                Need(unit.body_scale, at + ".body_scale");
                Need(unit.health, at + ".health");
                Need(unit.armour, at + ".armour");
                Need(unit.damage, at + ".damage");
                Need(unit.attack_interval, at + ".attack_interval");
                Need(unit.attack_range, at + ".attack_range");
                Need(unit.distraction_threshold, at + ".distraction_threshold");
                Need(unit.distraction_variation, at + ".distraction_variation");
                if (unit.group_size < 1) throw new FormatException($"WaveData: {at}.group_size is missing or below 1");
                UnitStrikes strikes;
                if (unit.strikes == null) throw new FormatException($"WaveData: {at}.strikes is missing");
                else if (unit.strikes == "any") strikes = UnitStrikes.Any;
                else if (unit.strikes == "gates_walls") strikes = UnitStrikes.GatesWalls;
                else throw new FormatException($"WaveData: {at}.strikes \"{unit.strikes}\" is not \"any\" or \"gates_walls\"");
                // Keys of one behaviour: required on the type that has it, optional (and then still obeyed) on the others.
                if (name == "ram") { Need(unit.gate_multiplier, at + ".gate_multiplier"); Need(unit.idle_give_up_seconds, at + ".idle_give_up_seconds"); }
                if (name == "sapper") Need(unit.blast_keep_damage, at + ".blast_keep_damage");
                if (name == "climber") Need(unit.climb_time_per_level, at + ".climb_time_per_level");
                if (name == "archer" && unit.attack == null) throw new FormatException($"WaveData: {at}.attack is missing");
                bool ranged;
                if (unit.attack == null || unit.attack == "melee") ranged = false;
                else if (unit.attack == "ranged") ranged = true;
                else throw new FormatException($"WaveData: {at}.attack \"{unit.attack}\" is not \"melee\" or \"ranged\"");
                types.Add(new UnitStats(name, unit.speed, unit.body_scale, unit.health, unit.armour, unit.damage, unit.attack_interval,
                    unit.attack_range, strikes, unit.distraction_threshold, unit.distraction_variation, minDamage,
                    OrDefault(unit.gate_multiplier, 1f), OrDefault(unit.blast_keep_damage, 0f), OrDefault(unit.idle_give_up_seconds, 0f),
                    Mathf.Max(0f, OrDefault(unit.climb_time_per_level, 0f)), ranged, unit.group_size));
            }
            return new UnitRoster(types);
        }

        private static bool IsMissingUnit(UnitDto unit) => unit.strikes == null && float.IsNaN(unit.speed) &&
            float.IsNaN(unit.body_scale) && float.IsNaN(unit.health) && float.IsNaN(unit.armour) && float.IsNaN(unit.damage) &&
            float.IsNaN(unit.attack_interval) && float.IsNaN(unit.attack_range) && float.IsNaN(unit.distraction_threshold) &&
            float.IsNaN(unit.distraction_variation);

        // The format before story 071: one walker block, no armour (so no floor either), never distracted, strikes anything.
        private static UnitRoster ReadOldWalker(WalkerDto walker)
        {
            if (walker == null || (float.IsNaN(walker.speed) && float.IsNaN(walker.body_scale) && float.IsNaN(walker.health) &&
                float.IsNaN(walker.damage) && float.IsNaN(walker.attack_interval) && float.IsNaN(walker.attack_range)))
                throw new FormatException("WaveData: units is missing, and there is no old-format walker block");
            Need(walker.speed, "walker.speed");
            Need(walker.body_scale, "walker.body_scale");
            Need(walker.health, "walker.health");
            Need(walker.damage, "walker.damage");
            Need(walker.attack_interval, "walker.attack_interval");
            Need(walker.attack_range, "walker.attack_range");
            return new UnitRoster(new[] { new UnitStats(WalkerType, walker.speed, walker.body_scale, walker.health, 0f, walker.damage,
                walker.attack_interval, walker.attack_range, UnitStrikes.Any, 0f, 0f, 0f) });
        }

        // Story 074: the distraction block, every key required.
        private static DistractionSettings ReadDistraction(DistractionDto block)
        {
            // JsonUtility fills an absent block with a default object, so "missing" is: absent, or not one key of it given.
            if (block == null || IsMissingNear(block.near_weight) && float.IsNaN(block.near_radius) && float.IsNaN(block.hit_weight) &&
                float.IsNaN(block.fade_per_second) && float.IsNaN(block.cooldown_seconds) && float.IsNaN(block.give_up_path_cost) &&
                float.IsNaN(block.raid_call_radius) && float.IsNaN(block.raid_call_points) && float.IsNaN(block.raid_call_chain_factor))
                throw new FormatException("WaveData: distraction is missing");
            Need(block.near_radius, "distraction.near_radius");
            NearWeightDto near = block.near_weight;
            if (IsMissingNear(near)) throw new FormatException("WaveData: distraction.near_weight is missing");
            Need(near.tower, "distraction.near_weight.tower");
            Need(near.house, "distraction.near_weight.house");
            Need(near.wall, "distraction.near_weight.wall");
            Need(near.gate, "distraction.near_weight.gate");
            Need(block.hit_weight, "distraction.hit_weight");
            Need(block.fade_per_second, "distraction.fade_per_second");
            Need(block.cooldown_seconds, "distraction.cooldown_seconds");
            Need(block.give_up_path_cost, "distraction.give_up_path_cost");
            Need(block.raid_call_radius, "distraction.raid_call_radius");
            Need(block.raid_call_points, "distraction.raid_call_points");
            Need(block.raid_call_chain_factor, "distraction.raid_call_chain_factor");
            return new DistractionSettings(block.near_radius, near.tower, near.house, near.wall, near.gate, block.hit_weight,
                block.fade_per_second, block.cooldown_seconds, block.give_up_path_cost, block.raid_call_radius, block.raid_call_points,
                block.raid_call_chain_factor);
        }

        private static bool IsMissingNear(NearWeightDto near) => near == null ||
            float.IsNaN(near.tower) && float.IsNaN(near.house) && float.IsNaN(near.wall) && float.IsNaN(near.gate);

        private static float OrDefault(float value, float fallback) => float.IsNaN(value) ? fallback : value;

        private static void Need(float value, string key)
        {
            if (float.IsNaN(value)) throw new FormatException($"WaveData: {key} is missing");
        }
    }
}
