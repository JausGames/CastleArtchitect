using System;
using System.Collections.Generic;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Spawns one wave at the map edge at the wave's spawn rate, each unit with the stats of its type (story 071), and tracks the
    /// survivors. A mixed wave spawns its groups one after another, in the order of its mix.
    /// </summary>
    public sealed class WaveSpawner
    {
        private readonly UnitRoster _units;
        private readonly Material _material;
        private readonly Transform _parent;
        private readonly GridData _grid;
        private readonly Func<UnitStats, EnemyPath> _currentPath;
        private readonly Action<int, float, Vector2> _strike;
        private readonly UnitSurroundings _surroundings; // story 073: climbers' block height, archers' towers and shots
        private readonly SiegeLookSettings.WalkerLook _look;
        private readonly SiegeLookSettings _looks; // per-type looks (story 072); null: every type looks like the walker
        private readonly Dictionary<string, Material> _tinted = new Dictionary<string, Material>();
        private readonly List<Walker> _alive = new List<Walker>();
        private readonly List<Walker> _fallen = new List<Walker>();
        private WaveDefinition _wave;
        private int _spawned;
        private float _timer;
        private bool _aborted;

        /// <summary>Raised when any walker leaves the field, killed or despawned.</summary>
        public event Action<Walker, WalkerRemoval> EnemyRemoved;

        /// <summary>Walkers currently on the field.</summary>
        public IReadOnlyList<Walker> Alive => _alive;

        /// <summary>Walkers still to spawn in the running wave.</summary>
        public int Unspawned => _wave == null ? 0 : _wave.EnemyCount - _spawned;

        /// <summary>True once a wave has been started, every walker spawned and none are left.</summary>
        public bool IsWaveOver => _wave != null && !_aborted && Unspawned <= 0 && _alive.Count == 0;

        /// <summary>
        /// Create a spawner that takes each unit's stats from <paramref name="units"/> by its type. <paramref name="currentPath"/> is asked
        /// for the live path of a unit of a given type at each spawn (story 072: a ram has its own; story 073: so has a climber);
        /// <paramref name="strike"/> receives (grid point index, damage, direction from the point toward the walker) each time a
        /// walker hits what blocks its way. A sapper's blast is a strike of infinite damage on a block. <paramref name="looks"/> gives each
        /// type its own look and tint (<c>unit_looks</c>); without it every unit looks like the walker. <paramref name="surroundings"/>
        /// is handed to every unit (story 073).
        /// </summary>
        public WaveSpawner(UnitRoster units, SiegeLookSettings.WalkerLook look, Material material, Transform parent,
            GridData grid, Func<UnitStats, EnemyPath> currentPath, Action<int, float, Vector2> strike, SiegeLookSettings looks = null,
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

        /// <summary>Begin a wave; the first walker spawns on the next <see cref="Tick"/>.</summary>
        public void StartWave(WaveDefinition wave)
        {
            _wave = wave;
            _spawned = 0;
            _timer = 0f;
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

        /// <summary>Advance spawning by <paramref name="deltaTime"/> seconds.</summary>
        public void Tick(float deltaTime)
        {
            if (_wave == null) return;
            _timer += deltaTime;
            float interval = _wave.SpawnRate > 0f ? 1f / _wave.SpawnRate : 0f;
            while (_spawned < _wave.EnemyCount && _timer >= 0f)
            {
                Spawn();
                _timer -= interval;
            }
        }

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
            if (_wave != null) _spawned = _wave.EnemyCount;
            foreach (Walker walker in _alive.ToArray()) walker.Despawn();
        }

        private void Spawn()
        {
            UnitStats stats = _units[_wave.TypeAt(_spawned)].WithSpeedFactor(SpeedFactor); // story 083: a slowing reward
            EnemyPath path = _currentPath(stats);
            if (path == null || path.Steps.Count == 0)
            {
                _spawned++; // nowhere to walk: the enemy is skipped so the wave cannot wait on it forever
                return;
            }
            Walker walker = Walker.Create(stats, _looks != null ? _looks.WalkerLookOf(stats.Type) : _look, MaterialOf(stats.Type), _parent, _grid, path, _strike,
                _surroundings);
            walker.Removed += OnRemoved;
            _alive.Add(walker);
            _spawned++;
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
            if (reason == WalkerRemoval.Killed) _fallen.Add(walker);
            EnemyRemoved?.Invoke(walker, reason);
        }
    }
}
