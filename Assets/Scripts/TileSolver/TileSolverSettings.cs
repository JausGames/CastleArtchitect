using System;
using UnityEngine;

namespace CastleArchitect.TileSolver
{
    /// <summary>Designer-tunable time budget and deterministic tie-breaking settings.</summary>
    [Serializable]
    public sealed class TileSolverSettings
    {
        [Min(0.01f)] [SerializeField] private float _millisecondsPerFrame = 1.5f;
        [Range(0f, 0.49f)] [SerializeField] private float _costJitter = 0.12f;
        [SerializeField] private int _seed = 173;

        /// <summary>Maximum solver work per frame, with at least one queued cell processed.</summary>
        public float MillisecondsPerFrame { get => _millisecondsPerFrame; set => _millisecondsPerFrame = Mathf.Max(0.01f, value); }
        /// <summary>Maximum per-position addition to base piece cost.</summary>
        public float CostJitter { get => _costJitter; set => _costJitter = Mathf.Clamp(value, 0f, 0.49f); }
        /// <summary>Stable salt for repeatable piece selection.</summary>
        public int Seed { get => _seed; set => _seed = value; }
    }
}
