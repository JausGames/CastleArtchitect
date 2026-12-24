using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>One row of <c>UnitLegend.json</c>: the player-facing text of one roster unit type (story 066).</summary>
    public sealed class UnitLegendEntry
    {
        /// <summary>Make an entry.</summary>
        public UnitLegendEntry(string id, string name, string letter, string description, string attacks, string icon)
        {
            Id = id;
            Name = name;
            Letter = letter;
            Description = description;
            Attacks = attacks;
            Icon = icon;
        }

        /// <summary>The roster id (a key of <c>WaveData.json</c> <c>units</c>).</summary>
        public string Id { get; }
        /// <summary>The name shown (at most 14 characters in English).</summary>
        public string Name { get; }
        /// <summary>The letter of the stamp drawn until an authored icon exists; may be empty.</summary>
        public string Letter { get; }
        /// <summary>What the unit does (at most 110 characters, two lines).</summary>
        public string Description { get; }
        /// <summary>What it attacks, after "Attacks: " (at most 32 characters).</summary>
        public string Attacks { get; }
        /// <summary>The <c>Resources</c> path of the authored icon (story 076), or empty for a letter stamp.</summary>
        public string Icon { get; }
    }

    /// <summary>The roster facts the legend needs for one unit type: its id and the two values it shows as pips.</summary>
    public readonly struct UnitFacts
    {
        /// <summary>The roster id.</summary>
        public readonly string Id;
        /// <summary>Speed in world units per second (<c>WaveData.json</c> <c>speed</c>).</summary>
        public readonly float Speed;
        /// <summary>Health (<c>WaveData.json</c> <c>health</c>).</summary>
        public readonly float Health;

        /// <summary>Make the facts of one type.</summary>
        public UnitFacts(string id, float speed, float health)
        {
            Id = id;
            Speed = speed;
            Health = health;
        }
    }

    /// <summary>One drawn row of the unit legend: the roster type joined with its text, tint and pips.</summary>
    public sealed class UnitLegendRow
    {
        /// <summary>The roster id.</summary>
        public string Id { get; internal set; }
        /// <summary>The name shown; the id when the type has no row in <c>UnitLegend.json</c>.</summary>
        public string Name { get; internal set; }
        /// <summary>The stamp letter.</summary>
        public char Letter { get; internal set; }
        /// <summary>The description, or empty.</summary>
        public string Description { get; internal set; }
        /// <summary>The attacks text, or empty.</summary>
        public string Attacks { get; internal set; }
        /// <summary>The icon's <c>Resources</c> path, or empty.</summary>
        public string IconPath { get; internal set; }
        /// <summary>The stamp fill: the tint the unit has on the board.</summary>
        public Color Tint { get; internal set; }
        /// <summary>Speed as 1 to 3 pips (<see cref="UnitLegendData.Pips"/>).</summary>
        public int SpeedPips { get; internal set; }
        /// <summary>Health as 1 to 3 pips.</summary>
        public int HealthPips { get; internal set; }
        /// <summary>Whether <c>UnitLegend.json</c> has a row for this type.</summary>
        public bool HasEntry { get; internal set; }
    }

    /// <summary>
    /// The unit legend's data (story 066; UX spec <c>front-end-screens.md</c>, "Data Requirements"): parses
    /// <c>Assets/Data/UI/Resources/UnitLegend.json</c> and joins it with the unit roster (story 071) into the rows the
    /// legend draws. Pure: no Unity objects, so EditMode tests call it directly. Bad or missing data never throws: it
    /// logs a warning through the caller's <c>warn</c> and falls back to the id and a letter stamp (AC-4).
    /// </summary>
    public static class UnitLegendData
    {
        /// <summary>The <c>Resources.Load</c> path of the legend's text file.</summary>
        public const string ResourcePath = "UnitLegend";

        [Serializable] private sealed class EntryDto { public string id; public string name; public string letter; public string description; public string attacks; public string icon; }
        [Serializable] private sealed class FileDto { public EntryDto[] units; }

        /// <summary>
        /// Parse <c>UnitLegend.json</c> into entries, in file order. A file that does not parse, an entry with no id and
        /// a repeated id are warned about and skipped (the first of a repeated id is kept).
        /// </summary>
        public static List<UnitLegendEntry> Parse(string json, Action<string> warn)
        {
            var entries = new List<UnitLegendEntry>();
            FileDto file = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(json)) file = JsonUtility.FromJson<FileDto>(json);
            }
            catch (ArgumentException e)
            {
                warn?.Invoke("UnitLegend.json does not parse (" + e.Message + "): every unit shows its id and a letter stamp");
                return entries;
            }
            if (file?.units == null)
            {
                warn?.Invoke("UnitLegend.json is missing or has no \"units\" list: every unit shows its id and a letter stamp");
                return entries;
            }
            var seen = new HashSet<string>();
            for (int i = 0; i < file.units.Length; i++)
            {
                EntryDto dto = file.units[i];
                if (dto == null || string.IsNullOrEmpty(dto.id))
                {
                    warn?.Invoke("UnitLegend.json: entry " + i + " of \"units\" has no id; skipped");
                    continue;
                }
                if (!seen.Add(dto.id))
                {
                    warn?.Invoke("UnitLegend.json: unit \"" + dto.id + "\" appears twice; the first is kept");
                    continue;
                }
                entries.Add(new UnitLegendEntry(dto.id, dto.name ?? string.Empty, dto.letter ?? string.Empty,
                    dto.description ?? string.Empty, dto.attacks ?? string.Empty, dto.icon ?? string.Empty));
            }
            return entries;
        }

        /// <summary>
        /// The legend's rows: one per roster type, in the order of <paramref name="entries"/> (the order the types are
        /// introduced in Siege, kept in the data file), then roster types the file lacks in roster order. An entry whose
        /// id is not in the roster is not listed (the legend lists only the types the roster has). A roster type with no
        /// entry shows its id and the first letter of its id, and is warned about (AC-4). Pips are rounded against the
        /// range of the whole roster, so balancing never needs a text change.
        /// </summary>
        public static List<UnitLegendRow> BuildRows(IReadOnlyList<UnitLegendEntry> entries, IReadOnlyList<UnitFacts> roster,
            Func<string, Color> tintOf, Action<string> warn)
        {
            if (roster == null) throw new ArgumentNullException(nameof(roster));
            if (tintOf == null) throw new ArgumentNullException(nameof(tintOf));
            var byId = new Dictionary<string, UnitFacts>();
            float speedMin = float.MaxValue, speedMax = float.MinValue, healthMin = float.MaxValue, healthMax = float.MinValue;
            foreach (UnitFacts facts in roster)
            {
                byId[facts.Id] = facts;
                speedMin = Mathf.Min(speedMin, facts.Speed);
                speedMax = Mathf.Max(speedMax, facts.Speed);
                healthMin = Mathf.Min(healthMin, facts.Health);
                healthMax = Mathf.Max(healthMax, facts.Health);
            }

            var rows = new List<UnitLegendRow>();
            var listed = new HashSet<string>();
            if (entries != null)
                foreach (UnitLegendEntry entry in entries)
                {
                    if (!byId.TryGetValue(entry.Id, out UnitFacts facts) || !listed.Add(entry.Id)) continue;
                    rows.Add(Row(facts, entry, tintOf, speedMin, speedMax, healthMin, healthMax));
                }
            foreach (UnitFacts facts in roster)
            {
                if (!listed.Add(facts.Id)) continue;
                warn?.Invoke("UnitLegend.json has no row for unit \"" + facts.Id + "\": the legend shows its id and a letter stamp");
                rows.Add(Row(facts, null, tintOf, speedMin, speedMax, healthMin, healthMax));
            }
            return rows;
        }

        /// <summary>
        /// A value as 1 to 3 pips against the roster's range: the nearest of low, middle and high
        /// (<c>1 + round(2 t)</c>, <c>t</c> the value's place from <paramref name="min"/> to <paramref name="max"/>,
        /// halves rounded up). The lowest type gets 1, the highest 3, the middle of the range 2; a roster with one type
        /// (or all equal) gets 2. Owner's choice 2026-12-24 over equal thirds, so the walker reads faster than the brute.
        /// </summary>
        public static int Pips(float value, float min, float max)
        {
            if (!(max - min > 1e-6f)) return 2;
            float t = Mathf.Clamp01((value - min) / (max - min));
            return 1 + Mathf.FloorToInt(2f * t + 0.5f);
        }

        /// <summary>The index of the row of <paramref name="id"/>, or -1.</summary>
        public static int IndexOf(IReadOnlyList<UnitLegendRow> rows, string id)
        {
            if (rows == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Id == id) return i;
            return -1;
        }

        private static UnitLegendRow Row(UnitFacts facts, UnitLegendEntry entry, Func<string, Color> tintOf,
            float speedMin, float speedMax, float healthMin, float healthMax)
        {
            string name = entry != null && entry.Name.Length > 0 ? entry.Name : facts.Id;
            string letter = entry != null && entry.Letter.Length > 0 ? entry.Letter : name;
            return new UnitLegendRow
            {
                Id = facts.Id,
                Name = name,
                Letter = letter.Length > 0 ? char.ToUpperInvariant(letter[0]) : '?',
                Description = entry?.Description ?? string.Empty,
                Attacks = entry?.Attacks ?? string.Empty,
                IconPath = entry?.Icon ?? string.Empty,
                Tint = tintOf(facts.Id),
                SpeedPips = Pips(facts.Speed, speedMin, speedMax),
                HealthPips = Pips(facts.Health, healthMin, healthMax),
                HasEntry = entry != null
            };
        }
    }
}
