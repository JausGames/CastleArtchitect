using System;
using CastleArchitect.Building;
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

        /// <summary>Health points of one walker.</summary>
        public float Health { get; }

        /// <summary>Damage dealt to the attacked block or keep per strike.</summary>
        public float Damage { get; }

        /// <summary>Seconds between strikes.</summary>
        public float AttackInterval { get; }

        /// <summary>Distance, in world units from the target cell centre, at which the walker stops and strikes.</summary>
        public float AttackRange { get; }

        /// <summary>Create walker stats.</summary>
        public WalkerStats(float speed, float bodyScale, float health, float damage, float attackInterval, float attackRange)
        {
            Speed = speed;
            BodyScale = bodyScale;
            Health = health;
            Damage = damage;
            AttackInterval = attackInterval;
            AttackRange = attackRange;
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
        [Serializable] private sealed class WalkerDto { public float speed; public float body_scale; public float health; public float damage; public float attack_interval; public float attack_range; }
        [Serializable] private sealed class WaveDto { public int enemy_count; public float spawn_rate; }
        [Serializable] private sealed class HealthDto
        {
            public float gate; public float wall; public float tower; public float house; public float keep; public float column;
            public float chip_below_fraction; public float crack_below_fraction;
        }
        [Serializable] private sealed class FileDto
        {
            public WalkerDto walker; public HealthDto health; public WaveDto[] waves;
            public float gatehouse_health; public float gatehouse_fire_bonus;
            public int keep_storey_blocks; public int keep_max_storeys; public float keep_health_per_storey;
            public int batter_height; public float batter_width; public float batter_health_bonus;
            public float stair_health;
            public float drawbridge_health;
        }

        /// <summary>
        /// Damage multiplier of a shot from one of the two towers flanking a gatehouse, at a walker attacking it (story 017).
        /// 1 means no bonus; values below 1 are raised to 1.
        /// </summary>
        public float GatehouseFireBonus { get; }

        /// <summary>Stats shared by every walker.</summary>
        public WalkerStats Walker { get; }

        /// <summary>Health of every block kind and the keep, and the damage-look thresholds.</summary>
        public HealthSettings Health { get; }

        /// <summary>Waves in play order; later entries escalate.</summary>
        public WaveDefinition[] Waves { get; }

        private WaveSet(WalkerStats walker, HealthSettings health, WaveDefinition[] waves, float gatehouseFireBonus)
        {
            GatehouseFireBonus = Mathf.Max(1f, gatehouseFireBonus);
            Walker = walker;
            Health = health;
            Waves = waves;
        }

        /// <summary>Parse the JSON text of a wave data file.</summary>
        public static WaveSet Parse(string json)
        {
            FileDto file = JsonUtility.FromJson<FileDto>(json);
            var waves = new WaveDefinition[file.waves.Length];
            for (int i = 0; i < waves.Length; i++)
                waves[i] = new WaveDefinition(file.waves[i].enemy_count, file.waves[i].spawn_rate);
            HealthDto health = file.health;
            return new WaveSet(new WalkerStats(file.walker.speed, file.walker.body_scale, file.walker.health, file.walker.damage,
                file.walker.attack_interval, file.walker.attack_range),
                new HealthSettings(health.gate, health.wall, health.tower, health.house, health.keep, health.column,
                    health.chip_below_fraction, health.crack_below_fraction, file.gatehouse_health,
                    new KeepSettings(file.keep_storey_blocks, file.keep_max_storeys, file.keep_health_per_storey),
                    new BatterSettings(file.batter_height, file.batter_width, file.batter_health_bonus),
                    file.stair_health, file.drawbridge_health), waves,
                file.gatehouse_fire_bonus);
        }
    }
}
