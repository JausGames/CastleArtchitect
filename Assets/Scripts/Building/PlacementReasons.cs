using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>
    /// The player-facing line for each <see cref="PlacementRefusal"/> (story 016), parsed from
    /// <c>Assets/Data/Building/PlacementReasons.json</c> (schema in <c>PlacementReasons.md</c>). Lines are data so later
    /// localisation is not blocked.
    /// </summary>
    public sealed class PlacementReasons
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name.
        [Serializable] private sealed class EntryDto { public string id; public string text; }
        [Serializable] private sealed class FileDto { public int max_length; public EntryDto[] reasons; }

        private readonly Dictionary<PlacementRefusal, string> _lines = new Dictionary<PlacementRefusal, string>();
        private readonly List<string> _unknownIds = new List<string>();

        /// <summary>Longest allowed line, in characters.</summary>
        public int MaxLength { get; }

        /// <summary>Ids in the file that name no <see cref="PlacementRefusal"/> value.</summary>
        public IReadOnlyList<string> UnknownIds => _unknownIds;

        private PlacementReasons(FileDto file)
        {
            MaxLength = file.max_length;
            if (file.reasons == null) return;
            foreach (EntryDto entry in file.reasons)
            {
                if (entry == null) continue;
                if (Enum.TryParse(entry.id, false, out PlacementRefusal reason) && reason != PlacementRefusal.None)
                    _lines[reason] = entry.text;
                else _unknownIds.Add(entry.id);
            }
        }

        /// <summary>Parse the JSON text of the placement reasons file.</summary>
        public static PlacementReasons Parse(string json)
        {
            FileDto file = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<FileDto>(json);
            if (file == null) throw new FormatException("PlacementReasons.json is empty.");
            return new PlacementReasons(file);
        }

        /// <summary>The line for <paramref name="reason"/>, if the file has a non-empty one.</summary>
        public bool TryGetLine(PlacementRefusal reason, out string line) =>
            _lines.TryGetValue(reason, out line) && !string.IsNullOrWhiteSpace(line);

        /// <summary>
        /// The line for <paramref name="reason"/>. A reason missing from the file falls back to its value name, which the
        /// editor validation forbids, so it only shows when the data file is out of date.
        /// </summary>
        public string Line(PlacementRefusal reason) => TryGetLine(reason, out string line) ? line : reason.ToString();
    }
}
