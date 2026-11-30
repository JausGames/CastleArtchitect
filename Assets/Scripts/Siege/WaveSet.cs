using System;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>Stats of the one walker enemy type, from the wave data file.</summary>
    public sealed class WalkerStats
    {
        /// <summary>Walking speed in world units per second.</summary>
        public float Speed { get; }

        /// <summary>Uniform scale of the placeholder walker body.</summary>
        public float BodyScale { get; }

        /// <summary>Create walker stats.</summary>
        public WalkerStats(float speed, float bodyScale)
        {
            Speed = speed;
            BodyScale = bodyScale;
        }
    }

    /// <summary>One wave: how many walkers and how fast they appear.</summary>
    public sealed class WaveDefinition
    {
        /// <summary>Walkers spawned over the course of the wave.</summary>
        public int EnemyCount { get; }

        /// <summary>Walkers spawned per second; zero or less spawns the whole wave at once.</summary>
        public float SpawnRate { get; }

        /// <summary>Create a wave definition.</summary>
        public WaveDefinition(int enemyCount, float spawnRate)
        {
            EnemyCount = enemyCount;
            SpawnRate = spawnRate;
        }
    }

    /// <summary>
    /// The wave preset, parsed from <c>Assets/Data/Waves/WaveData.json</c> at runtime
    /// (schema in <c>WaveData.md</c>).
    /// </summary>
    public sealed class WaveSet
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name.
        [Serializable] private sealed class WalkerDto { public float speed; public float body_scale; }
        [Serializable] private sealed class WaveDto { public int enemy_count; public float spawn_rate; }
        [Serializable] private sealed class FileDto { public WalkerDto walker; public WaveDto[] waves; }

        /// <summary>Stats shared by every walker.</summary>
        public WalkerStats Walker { get; }

        /// <summary>Waves in play order; later entries escalate.</summary>
        public WaveDefinition[] Waves { get; }

        private WaveSet(WalkerStats walker, WaveDefinition[] waves)
        {
            Walker = walker;
            Waves = waves;
        }

        /// <summary>Parse the JSON text of a wave data file.</summary>
        public static WaveSet Parse(string json)
        {
            FileDto file = JsonUtility.FromJson<FileDto>(json);
            var waves = new WaveDefinition[file.waves.Length];
            for (int i = 0; i < waves.Length; i++)
                waves[i] = new WaveDefinition(file.waves[i].enemy_count, file.waves[i].spawn_rate);
            return new WaveSet(new WalkerStats(file.walker.speed, file.walker.body_scale), waves);
        }
    }
}
