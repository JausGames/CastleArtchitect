using System;
using System.Collections.Generic;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>Spawns one wave of walkers at the map edge at the wave's spawn rate and tracks the survivors.</summary>
    public sealed class WaveSpawner
    {
        private readonly WalkerStats _stats;
        private readonly Material _material;
        private readonly Transform _parent;
        private readonly GridData _grid;
        private readonly Func<EnemyPath> _currentPath;
        private readonly List<Walker> _alive = new List<Walker>();
        private WaveDefinition _wave;
        private int _spawned;
        private float _timer;

        /// <summary>Raised when any walker leaves the field, reached the keep or killed. Story 006 hooks in here.</summary>
        public event Action<Walker, WalkerRemoval> EnemyRemoved;

        /// <summary>Walkers currently on the field.</summary>
        public IReadOnlyList<Walker> Alive => _alive;

        /// <summary>Walkers still to spawn in the running wave.</summary>
        public int Unspawned => _wave == null ? 0 : _wave.EnemyCount - _spawned;

        /// <summary>True once a wave has been started, every walker spawned and none are left.</summary>
        public bool IsWaveOver => _wave != null && Unspawned <= 0 && _alive.Count == 0;

        /// <summary>Create a spawner. <paramref name="currentPath"/> is asked for the live path at each spawn.</summary>
        public WaveSpawner(WalkerStats stats, Material material, Transform parent, GridData grid,
            Func<EnemyPath> currentPath)
        {
            _stats = stats;
            _material = material;
            _parent = parent;
            _grid = grid;
            _currentPath = currentPath;
        }

        /// <summary>Begin a wave; the first walker spawns on the next <see cref="Tick"/>.</summary>
        public void StartWave(WaveDefinition wave)
        {
            _wave = wave;
            _spawned = 0;
            _timer = 0f;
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

        /// <summary>Point every walker on the field at a new path.</summary>
        public void Repath(EnemyPath path)
        {
            foreach (Walker walker in _alive) walker.SetPath(path);
        }

        /// <summary>Stop spawning and remove every walker as killed (used when the keep falls).</summary>
        public void Abort()
        {
            if (_wave != null) _spawned = _wave.EnemyCount;
            foreach (Walker walker in _alive.ToArray()) walker.Kill();
        }

        private void Spawn()
        {
            Walker walker = Walker.Create(_stats, _material, _parent, _grid, _currentPath());
            walker.Removed += OnRemoved;
            _alive.Add(walker);
            _spawned++;
        }

        private void OnRemoved(Walker walker, WalkerRemoval reason)
        {
            _alive.Remove(walker);
            EnemyRemoved?.Invoke(walker, reason);
        }
    }
}
