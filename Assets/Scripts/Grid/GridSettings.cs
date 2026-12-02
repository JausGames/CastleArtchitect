using System;
using UnityEngine;

namespace CastleArchitect.Grid
{
    /// <summary>Inspector data for a deterministic hexagonal map patch. Pass this to <see cref="GridGenerator.Generate"/>.</summary>
    [Serializable]
    public sealed class GridSettings
    {
        [Min(1)] [SerializeField] private int _radius = 5;
        [Min(0.01f)] [SerializeField] private float _hexSpacing = 1f;
        [Range(0f, 0.2f)] [SerializeField] private float _irregularity = 0.12f;
        [Range(0f, 1f)] [SerializeField] private float _relaxationStrength = 0.35f;
        [Min(0)] [SerializeField] private int _relaxationIterations = 5;
        [SerializeField] private int _seed = 173;

        /// <summary>Hex rings from the centre, including the centre ring. For example, 5 makes a 91-hex patch.</summary>
        public int Radius { get => _radius; set => _radius = Math.Max(1, value); }

        /// <summary>Distance from each hex centre to a corner, in Unity world units.</summary>
        public float HexSpacing { get => _hexSpacing; set => _hexSpacing = Mathf.Max(0.01f, value); }

        /// <summary>Corner jitter as a fraction of hex spacing.</summary>
        public float Irregularity { get => _irregularity; set => _irregularity = Mathf.Clamp(value, 0f, 0.2f); }

        /// <summary>Fraction of the square target applied on each relaxation pass.</summary>
        public float RelaxationStrength { get => _relaxationStrength; set => _relaxationStrength = Mathf.Clamp01(value); }

        /// <summary>Number of shape relaxation passes.</summary>
        public int RelaxationIterations { get => _relaxationIterations; set => _relaxationIterations = Math.Max(0, value); }

        /// <summary>Stable map seed; vertex variation also hashes global hex position.</summary>
        public int Seed { get => _seed; set => _seed = value; }
    }
}
