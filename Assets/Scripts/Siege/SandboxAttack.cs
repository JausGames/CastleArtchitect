using System;
using System.Collections.Generic;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// The tuning of the Sandbox attack (story 078), read from <c>Assets/Data/Modes/Resources/SandboxAttack.json</c> (schema in
    /// <c>SandboxAttack.md</c>): the most units of one type an attack may have, and how fast the attack's units appear.
    /// </summary>
    public sealed class SandboxAttackSettings
    {
        /// <summary>The resource the settings are read from (<see cref="Resources.Load{T}(string)"/>).</summary>
        public const string ResourcePath = "SandboxAttack";

        [Serializable] private sealed class FileDto { public int max_count = -1; public float spawn_rate = float.NaN; }

        /// <summary>The most units of one type an attack may have (<c>max_count</c>, 1 or more): each counter's maximum.</summary>
        public int MaxCount { get; }

        /// <summary>Units spawned per second over the whole attack (<c>spawn_rate</c>); 0 or less spawns them all at once.</summary>
        public float SpawnRate { get; }

        /// <summary>Settings with these values (checks).</summary>
        public SandboxAttackSettings(int maxCount, float spawnRate)
        {
            if (maxCount < 1) throw new ArgumentOutOfRangeException(nameof(maxCount), "max_count must be 1 or more.");
            MaxCount = maxCount;
            SpawnRate = spawnRate;
        }

        /// <summary>Read the settings from the file's text; a missing key throws a <see cref="FormatException"/> naming it.</summary>
        public static SandboxAttackSettings Parse(string json)
        {
            FileDto file;
            try { file = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<FileDto>(json); }
            catch (ArgumentException e) { throw new FormatException("Sandbox attack data: not valid JSON (" + e.Message + ")."); }
            if (file == null) throw new FormatException("Sandbox attack data: the file is empty.");
            if (file.max_count < 1) throw new FormatException("Sandbox attack data: max_count is missing or below 1.");
            if (float.IsNaN(file.spawn_rate)) throw new FormatException("Sandbox attack data: spawn_rate is missing.");
            return new SandboxAttackSettings(file.max_count, file.spawn_rate);
        }

        /// <summary>Read <c>Resources/SandboxAttack</c>; throws when it is missing or bad, naming why.</summary>
        public static SandboxAttackSettings Load()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null) throw new InvalidOperationException("Sandbox attack data: Resources/" + ResourcePath + " was not found.");
            return Parse(asset.text);
        }
    }

    /// <summary>
    /// The Sandbox attack setup (story 078, brief item 30): how many units of each type attack (0 to
    /// <see cref="SandboxAttackSettings.MaxCount"/>) and where from, either any side or a set of the six board sides (story 075).
    /// Plain C#, one per Sandbox run, owned by the <see cref="SiegeDirector"/>, so the last setup is kept for the next attack.
    /// Counts start at 0 and the side at Any (UX spec, "Data Requirements").
    /// </summary>
    public sealed class SandboxAttack
    {
        /// <summary>Why an attack with no units is refused (UX spec strings).</summary>
        public const string NoUnitsReason = "Choose at least one unit";

        /// <summary>Why an attack with no side chosen is refused (UX spec strings).</summary>
        public const string NoSideReason = "Choose at least one side";

        // Side k covers the angles [60k, 60k + 60) from grid +X, counter-clockwise seen from above, and +Z is north (as the stats
        // panel's compass): side 1 is north, side 4 south.
        private static readonly string[] s_sideLabels = { "NE", "N", "NW", "SW", "S", "SE" };
        private static readonly string[] s_sideNames = { "North-east", "North", "North-west", "South-west", "South", "South-east" };

        private readonly string[] _types;
        private readonly int[] _counts;
        private readonly bool[] _sides = new bool[BoardSides.Count];
        private bool _anySide = true;

        /// <summary>A setup for the unit types <paramref name="types"/> (roster order), every count 0, from any side.</summary>
        public SandboxAttack(IEnumerable<string> types, SandboxAttackSettings settings)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _types = new List<string>(types).ToArray();
            _counts = new int[_types.Length];
        }

        /// <summary>The tuning: each counter's maximum and the attack's spawn rate.</summary>
        public SandboxAttackSettings Settings { get; }

        /// <summary>The unit types that can attack, in roster order.</summary>
        public IReadOnlyList<string> Types => _types;

        /// <summary>Goes up on every change, so a reader can rebuild what it derives only when the setup changed.</summary>
        public int Version { get; private set; }

        /// <summary>Units of <paramref name="type"/> in the attack; 0 for a type that is not in the setup.</summary>
        public int CountOf(string type)
        {
            int index = Array.IndexOf(_types, type);
            return index < 0 ? 0 : _counts[index];
        }

        /// <summary>Set the units of <paramref name="type"/>, held to 0 to <see cref="SandboxAttackSettings.MaxCount"/>.</summary>
        public void SetCount(string type, int count)
        {
            int index = Array.IndexOf(_types, type);
            if (index < 0) throw new ArgumentException("No unit type " + type + " in the setup.", nameof(type));
            count = Mathf.Clamp(count, 0, Settings.MaxCount);
            if (_counts[index] == count) return;
            _counts[index] = count;
            Version++;
        }

        /// <summary>Every unit in the attack.</summary>
        public int Total
        {
            get
            {
                int total = 0;
                foreach (int count in _counts) total += count;
                return total;
            }
        }

        /// <summary>Whether units may come from any side (the Any chip). Choosing a side turns it off; turning it on clears the sides.</summary>
        public bool AnySide => _anySide;

        /// <summary>Turn the Any chip on (clears the chosen sides) or off.</summary>
        public void SetAnySide(bool on)
        {
            if (_anySide == on) return; // Any on always has no side chosen
            _anySide = on;
            if (on) Array.Clear(_sides, 0, _sides.Length);
            Version++;
        }

        /// <summary>Whether side <paramref name="side"/> (0 to 5) is chosen.</summary>
        public bool HasSide(int side) => BoardSides.IsSide(side) && _sides[side];

        /// <summary>Choose or drop side <paramref name="side"/> (0 to 5); choosing one turns Any off.</summary>
        public void SetSide(int side, bool on)
        {
            if (!BoardSides.IsSide(side)) throw new ArgumentOutOfRangeException(nameof(side), "Sides are 0 to 5.");
            if (_sides[side] == on) return; // a chosen side always has Any off
            _sides[side] = on;
            if (on) _anySide = false;
            Version++;
        }

        /// <summary>The sides chosen (not counting Any).</summary>
        public int SideCount
        {
            get
            {
                int count = 0;
                foreach (bool side in _sides) if (side) count++;
                return count;
            }
        }

        /// <summary>Fill <paramref name="sides"/> with the chosen sides in order; empty when the attack comes from any side.</summary>
        public void GetSides(List<int> sides)
        {
            sides.Clear();
            for (int side = 0; side < _sides.Length; side++)
                if (_sides[side]) sides.Add(side);
        }

        /// <summary>Why this setup cannot attack, whatever the castle (no unit, no side); null when it can.</summary>
        public string Refusal => Total == 0 ? NoUnitsReason : !_anySide && SideCount == 0 ? NoSideReason : null;

        /// <summary>
        /// The attack as a wave: each type with units, in roster order, at the settings' spawn rate, as one column. The director
        /// applies the chosen sides (<see cref="SiegeDirector.TrySetAttackSides"/>). Null when there is no unit.
        /// </summary>
        public WaveDefinition ToWave()
        {
            var mix = new List<WaveGroup>();
            for (int i = 0; i < _types.Length; i++)
                if (_counts[i] > 0) mix.Add(new WaveGroup(_types[i], _counts[i]));
            return mix.Count == 0 ? null : new WaveDefinition(mix, Settings.SpawnRate);
        }

        /// <summary>The short compass label of side <paramref name="side"/> on its chip ("N", "NE", ...).</summary>
        public static string SideLabel(int side) => s_sideLabels[side];

        /// <summary>The compass name of side <paramref name="side"/> in sentences ("North-east").</summary>
        public static string SideName(int side) => s_sideNames[side];

        /// <summary>
        /// A refusal line of <see cref="BoardSides"/> ("Side 3 is cut off by water: ...") with the side named by its compass name, as
        /// the side chips name it ("South-west is cut off by water: ...").
        /// </summary>
        public static string NameSides(string reason)
        {
            if (reason == null) return null;
            for (int side = 0; side < BoardSides.Count; side++)
                reason = reason.Replace("Side " + side + " ", s_sideNames[side] + " ");
            return reason;
        }
    }
}
