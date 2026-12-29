using System;
using System.Collections.Generic;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Spawns one wave at the map edge at the wave's spawn rate, each unit with the stats of its type (story 071), and tracks the
    /// survivors. Story 075: the wave arrives in its <see cref="WaveDefinition.Formation"/>: each group has its own queue and timer,
    /// starts at <see cref="WaveFormation.StartTime"/> and spawns at the spawn rate divided by the number of groups, from its own side;
    /// no group waits for another. Within a group the mix spawns type after type, in mix order. A one-column wave spawns exactly as
    /// before story 075.
    /// </summary>
    public sealed class WaveSpawner
    {
        private readonly UnitRoster _units;
        private readonly Material _material;
        private readonly Transform _parent;
        private readonly GridData _grid;
        private readonly Func<UnitStats, int, EnemyPath> _currentPath;
        private readonly Action<int, float, Vector2> _strike;
        private readonly UnitSurroundings _surroundings; // story 073: climbers' block height, archers' towers and shots
        private readonly SiegeLookSettings.WalkerLook _look;
        private readonly SiegeLookSettings _looks; // per-type looks (story 072); null: every type looks like the walker
        private readonly Dictionary<string, Material> _tinted = new Dictionary<string, Material>();
        private readonly List<Walker> _alive = new List<Walker>();
        private readonly List<Walker> _fallen = new List<Walker>();
        private readonly Dictionary<Walker, int> _sides = new Dictionary<Walker, int>(); // story 075: the side each unit came from
        // Stories 083, 084: one scaled copy per type and factors, shared by its units: routes and raid groups are keyed by the object.
        private readonly Dictionary<(string Type, float Speed, float Health, float Damage), UnitStats> _scaled =
            new Dictionary<(string, float, float, float), UnitStats>();
        private WaveDefinition _wave;
        private int[] _groupCount = Array.Empty<int>();   // story 075: units of each formation group
        private int[] _groupSpawned = Array.Empty<int>(); // units each group has spawned (or skipped)
        private float[] _groupTimer = Array.Empty<float>();
        private bool _aborted;

        /// <summary>Raised when any walker leaves the field, killed or despawned.</summary>
        public event Action<Walker, WalkerRemoval> EnemyRemoved;

        /// <summary>Walkers currently on the field.</summary>
        public IReadOnlyList<Walker> Alive => _alive;

        /// <summary>
        /// Story 087: the type of the unit whose melee strike or blast is being dealt right now, null outside one. The strike
        /// handler reads it to credit a broken block to a unit type (the balance harness counts breaches per type).
        /// </summary>
        public string StrikingType { get; private set; }

        /// <summary>Walkers still to spawn in the running wave, over all its groups.</summary>
        public int Unspawned
        {
            get
            {
                if (_wave == null) return 0;
                int spawned = 0;
                foreach (int count in _groupSpawned) spawned += count;
                return _wave.EnemyCount - spawned;
            }
        }

        /// <summary>True once a wave has been started, every walker of every group spawned and none are left.</summary>
        public bool IsWaveOver => _wave != null && !_aborted && Unspawned <= 0 && _alive.Count == 0;

        /// <summary>
        /// Create a spawner whose units all take the route of their type from any side: <paramref name="currentPath"/> is asked for the
        /// live path of a unit of a given type. See the side-aware constructor for the rest.
        /// </summary>
        public WaveSpawner(UnitRoster units, SiegeLookSettings.WalkerLook look, Material material, Transform parent,
            GridData grid, Func<UnitStats, EnemyPath> currentPath, Action<int, float, Vector2> strike, SiegeLookSettings looks = null,
            UnitSurroundings surroundings = null)
            : this(units, look, material, parent, grid, (stats, side) => currentPath(stats), strike, looks, surroundings) { }

        /// <summary>
        /// Create a spawner that takes each unit's stats from <paramref name="units"/> by its type. <paramref name="currentPath"/> is asked
        /// for the live path of a unit of a given type from a given side (0 to 5, or <see cref="BoardSides.Any"/>; story 075) at each
        /// spawn (story 072: a ram has its own; story 073: so has a climber); <paramref name="strike"/> receives (grid point index,
        /// damage, direction from the point toward the walker) each time a walker hits what blocks its way. A sapper's blast is a strike
        /// of infinite damage on a block. <paramref name="looks"/> gives each type its own look and tint (<c>unit_looks</c>); without it
        /// every unit looks like the walker. <paramref name="surroundings"/> is handed to every unit (story 073).
        /// </summary>
        public WaveSpawner(UnitRoster units, SiegeLookSettings.WalkerLook look, Material material, Transform parent,
            GridData grid, Func<UnitStats, int, EnemyPath> currentPath, Action<int, float, Vector2> strike, SiegeLookSettings looks = null,
            UnitSurroundings surroundings = null)
        {
            _surroundings = surroundings;
            _strike = strike;
            _looks = looks;
            _look = look;
            _units = units;
            _material = material;
            _parent = parent;
            _grid = grid;
            _currentPath = currentPath;
        }

        /// <summary>Story 083: the factor on the speed of every unit that spawns from now on (1 for none; a reward slows the next wave).</summary>
        public float SpeedFactor { get; set; } = 1f;

        /// <summary>Begin a wave; the first walker of each group spawns on the first <see cref="Tick"/> at or after its start time.</summary>
        public void StartWave(WaveDefinition wave)
        {
            _wave = wave;
            int groups = wave.Formation.Groups.Count;
            _groupCount = new int[groups];
            _groupSpawned = new int[groups];
            _groupTimer = new float[groups];
            for (int g = 0; g < groups; g++)
            {
                _groupCount[g] = wave.CountOf(g);
                _groupTimer[g] = -wave.Formation.StartTime(g); // group 0: -0, so it spawns on the first tick as before story 075
            }
            _aborted = false;
            ClearFallen();
        }

        /// <summary>Take every walker that was killed off the board (they stay down until Review, art bible 5).</summary>
        public void ClearFallen()
        {
            foreach (Walker walker in _fallen)
                if (walker != null) walker.Dismiss();
            _fallen.Clear();
        }

        /// <summary>
        /// Advance spawning by <paramref name="deltaTime"/> seconds. Every group spawns on its own timer, at the wave's spawn rate
        /// divided by the number of groups.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (_wave == null) return;
            int groups = _groupTimer.Length;
            float interval = _wave.SpawnRate > 0f ? groups / _wave.SpawnRate : 0f;
            for (int g = 0; g < groups; g++)
            {
                _groupTimer[g] += deltaTime;
                while (_groupSpawned[g] < _groupCount[g] && _groupTimer[g] >= 0f)
                {
                    Spawn(g);
                    _groupTimer[g] -= interval;
                }
            }
        }

        /// <summary>The side the unit <paramref name="walker"/> came from (story 075), or <see cref="BoardSides.Any"/> when unknown.</summary>
        public int SideOf(Walker walker) => _sides.TryGetValue(walker, out int side) ? side : BoardSides.Any;

        /// <summary>
        /// Point every walker on the field at a new path: <paramref name="pathFor"/> gives the one for a unit of that type (stories 072,
        /// 073). A raiding walker (story 074) is skipped: the distraction field owns its route.
        /// </summary>
        public void Repath(Func<UnitStats, EnemyPath> pathFor)
        {
            foreach (Walker walker in _alive)
                if (!walker.IsRaiding) walker.SetPath(pathFor(walker.Stats));
        }

        /// <summary>
        /// Point every walker on the field at a new path: <paramref name="pathFor"/> gives the one for a unit of that type from the side
        /// it came from (story 075).
        /// </summary>
        public void Repath(Func<UnitStats, int, EnemyPath> pathFor)
        {
            foreach (Walker walker in _alive)
                if (!walker.IsRaiding) walker.SetPath(pathFor(walker.Stats, SideOf(walker))); // story 074: a raider keeps its route
        }

        /// <summary>
        /// Re-route every walker on the field from where it stands (story 029, castles with water): <paramref name="pathFrom"/> gives
        /// the route from a grid point for a unit of that type and is asked once per kind of route (strike rule, climbing) and point. A
        /// raiding walker (story 074) is skipped: the distraction field owns its route.
        /// </summary>
        public void RepathFrom(Func<UnitStats, int, EnemyPath> pathFrom)
        {
            var routes = new Dictionary<(UnitStrikes, bool, int), EnemyPath>();
            foreach (Walker walker in _alive)
            {
                if (walker.IsRaiding) continue;
                UnitStats stats = walker.Stats;
                walker.Reroute(point => routes.TryGetValue((stats.Strikes, stats.Climbs, point), out EnemyPath route)
                    ? route : routes[(stats.Strikes, stats.Climbs, point)] = pathFrom(stats, point));
            }
        }

        /// <summary>
        /// Stop spawning and despawn every walker (used when the keep falls). Despawned walkers are not kills, and an
        /// aborted wave is never <see cref="IsWaveOver"/>, so it cannot count as cleared.
        /// </summary>
        public void Abort()
        {
            _aborted = true;
            for (int g = 0; g < _groupSpawned.Length; g++) _groupSpawned[g] = _groupCount[g];
            foreach (Walker walker in _alive.ToArray()) walker.Despawn();
        }

        private void Spawn(int group)
        {
            UnitStats stats = ScaledStats(_wave.GroupTypeAt(group, _groupSpawned[group]));
            int side = _wave.Formation.Groups[group].Side;
            EnemyPath path = _currentPath(stats, side);
            _groupSpawned[group]++;
            if (path == null || path.Steps.Count == 0) return; // nowhere to walk: the enemy is skipped so the wave cannot wait on it forever
            string type = stats.Type;
            Action<int, float, Vector2> strike = (vertex, damage, from) =>
            {
                StrikingType = type;
                try { _strike(vertex, damage, from); }
                finally { StrikingType = null; }
            };
            Walker walker = Walker.Create(stats, _looks != null ? _looks.WalkerLookOf(stats.Type) : _look, MaterialOf(stats.Type), _parent, _grid, path, strike,
                _surroundings);
            walker.Removed += OnRemoved;
            _alive.Add(walker);
            _sides[walker] = side;
        }

        // The type's stats with the slowing reward's factor (story 083) and the wave's health and damage (story 084).
        private UnitStats ScaledStats(string type)
        {
            var key = (type, SpeedFactor, _wave.HealthFactor, _wave.DamageFactor);
            if (!_scaled.TryGetValue(key, out UnitStats stats))
                _scaled[key] = stats = _units[type].WithFactors(SpeedFactor, _wave.HealthFactor, _wave.DamageFactor);
            return stats;
        }

        // The walker material, or a copy of it in the type's tint (story 072); one copy per type, shared by its units.
        private Material MaterialOf(string type)
        {
            if (_material == null || _looks == null || !_looks.TryGetTint(type, out Color tint)) return _material;
            if (_tinted.TryGetValue(type, out Material material)) return material;
            material = new Material(_material) { name = _material.name + " (" + type + ")", color = tint };
            _tinted[type] = material;
            return material;
        }

        private void OnRemoved(Walker walker, WalkerRemoval reason)
        {
            _alive.Remove(walker);
            _sides.Remove(walker);
            if (reason == WalkerRemoval.Killed) _fallen.Add(walker);
            EnemyRemoved?.Invoke(walker, reason);
        }
    }
}
