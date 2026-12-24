using System;
using System.Collections.Generic;
using CastleArchitect.Mode;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The Controls overlay's key rows (story 063; UX spec <c>front-end-screens.md</c>, Controls wireframe and
    /// "Interaction Map"), read from <c>Assets/Data/UI/Resources/Controls.json</c> (schema: <c>Assets/Data/UI/Controls.md</c>).
    /// Plain C#: parsing, the per-mode group order and the two-column layout are pure, so EditMode tests reach them.
    /// </summary>
    public sealed class ControlsTable
    {
        /// <summary>The resource name of the table (<c>Resources/Controls.json</c>).</summary>
        public const string ResourceName = "Controls";

        /// <summary>One group of rows (Siege, Sandbox, Build, View, Files, Game).</summary>
        [Serializable]
        public sealed class Group
        {
            /// <summary>The id rows name in <see cref="Row.group"/>.</summary>
            public string id;
            /// <summary>The heading shown over the rows.</summary>
            public string title;
            /// <summary>"siege" or "sandbox" for a mode group (shown first, only in that mode); empty for every mode.</summary>
            public string mode;
        }

        /// <summary>One key row: keycaps and what they do.</summary>
        [Serializable]
        public sealed class Row
        {
            /// <summary>The group id.</summary>
            public string group;
            /// <summary>The keycaps, left to right ("Ctrl+Z", "Left drag").</summary>
            public string[] keys;
            /// <summary>What the keys do.</summary>
            public string text;
            /// <summary>
            /// The input reads this row describes, as <c>File:token</c> (tokens in <c>Assets/Data/UI/Controls.md</c>); the
            /// EditMode completeness check compares them with the code.
            /// </summary>
            public string[] reads;
            /// <summary>The story whose feature this row needs ("083"); while set, the row is hidden and names no reads.</summary>
            public string pending;

            /// <summary>Whether the row waits for a story that has not landed.</summary>
            public bool IsPending => !string.IsNullOrEmpty(pending);
        }

        /// <summary>Input reads that are not player bindings, with why (a development scene, for instance).</summary>
        [Serializable]
        public sealed class NotBinding
        {
            /// <summary>The reads, as <c>File:token</c>.</summary>
            public string[] reads;
            /// <summary>Why they get no row.</summary>
            public string reason;
        }

        /// <summary>One group as shown: its heading and its visible rows.</summary>
        public readonly struct ShownGroup
        {
            /// <summary>The group.</summary>
            public readonly Group Group;
            /// <summary>Its rows that show (pending rows left out).</summary>
            public readonly List<Row> Rows;

            /// <summary>A shown group.</summary>
            public ShownGroup(Group group, List<Row> rows)
            {
                Group = group;
                Rows = rows;
            }
        }

        [Serializable]
        private sealed class File
        {
            public Group[] groups = Array.Empty<Group>();
            public Row[] rows = Array.Empty<Row>();
            public NotBinding[] not_bindings = Array.Empty<NotBinding>(); // the wire name (snake_case)
        }

        private readonly File _file;

        private ControlsTable(File file) => _file = file;

        /// <summary>Every group, in the table's order.</summary>
        public IReadOnlyList<Group> Groups => _file.groups;

        /// <summary>Every row, in the table's order.</summary>
        public IReadOnlyList<Row> Rows => _file.rows;

        /// <summary>Every read that is not a binding.</summary>
        public IReadOnlyList<NotBinding> NotBindings => _file.not_bindings;

        /// <summary>Parse the table's JSON. Throws on a row whose group does not exist.</summary>
        public static ControlsTable Parse(string json)
        {
            File file = JsonUtility.FromJson<File>(json) ?? new File();
            file.groups = file.groups ?? Array.Empty<Group>();
            file.rows = file.rows ?? Array.Empty<Row>();
            file.not_bindings = file.not_bindings ?? Array.Empty<NotBinding>();
            var ids = new HashSet<string>();
            foreach (Group group in file.groups) ids.Add(group.id);
            foreach (Row row in file.rows)
            {
                if (!ids.Contains(row.group))
                    throw new FormatException("Controls row '" + row.text + "' names group '" + row.group + "', which does not exist.");
                row.keys = row.keys ?? Array.Empty<string>();
                row.reads = row.reads ?? Array.Empty<string>();
            }
            return new ControlsTable(file);
        }

        /// <summary>Load the table from Resources; an empty table and a warning when it is missing.</summary>
        public static ControlsTable Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset != null) return Parse(asset.text);
            Debug.LogWarning("Controls table Resources/" + ResourceName + ".json is missing: the Controls overlay is empty.");
            return new ControlsTable(new File());
        }

        /// <summary>Whether <paramref name="group"/> shows in <paramref name="mode"/> (every-mode groups, and its own mode's).</summary>
        public static bool ShowsIn(Group group, GameMode mode) =>
            string.IsNullOrEmpty(group.mode) || string.Equals(group.mode, ModeId(mode), StringComparison.OrdinalIgnoreCase);

        /// <summary>The id of <paramref name="mode"/> in the table ("siege", "sandbox").</summary>
        public static string ModeId(GameMode mode) => mode == GameMode.Sandbox ? "sandbox" : "siege";

        /// <summary>
        /// The groups that show in <paramref name="mode"/>, its mode group first, then the rest in the table's order. Pending
        /// rows are left out, and a group left with no rows is dropped.
        /// </summary>
        public List<ShownGroup> Shown(GameMode mode)
        {
            var modeGroups = new List<ShownGroup>();
            var others = new List<ShownGroup>();
            foreach (Group group in _file.groups)
            {
                if (!ShowsIn(group, mode)) continue;
                var rows = new List<Row>();
                foreach (Row row in _file.rows)
                    if (row.group == group.id && !row.IsPending) rows.Add(row);
                if (rows.Count == 0) continue;
                (string.IsNullOrEmpty(group.mode) ? others : modeGroups).Add(new ShownGroup(group, rows));
            }
            modeGroups.AddRange(others);
            return modeGroups;
        }

        /// <summary>
        /// Lay groups out in two columns, keeping their order (left column top to bottom, then the right): the split that
        /// makes the taller column shortest. Heights are in any one unit; returns each group's column (0 or 1) and top.
        /// </summary>
        /// <param name="groupHeights">Each group's height, heading included.</param>
        /// <param name="groupGap">The space between two groups in a column.</param>
        /// <param name="columns">Each group's column.</param>
        /// <param name="tops">Each group's top in its column.</param>
        /// <returns>The content height: the taller column.</returns>
        public static float LayOut(IReadOnlyList<float> groupHeights, float groupGap, out int[] columns, out float[] tops)
        {
            int count = groupHeights.Count;
            columns = new int[count];
            tops = new float[count];
            if (count == 0) return 0f;
            int bestSplit = count;
            float best = float.MaxValue;
            for (int split = 1; split <= count; split++)
            {
                float tallest = Mathf.Max(Stack(groupHeights, 0, split, groupGap), Stack(groupHeights, split, count, groupGap));
                if (tallest < best - 0.001f)
                {
                    best = tallest;
                    bestSplit = split;
                }
            }
            float y0 = 0f, y1 = 0f;
            for (int i = 0; i < count; i++)
            {
                columns[i] = i < bestSplit ? 0 : 1;
                ref float y = ref columns[i] == 0 ? ref y0 : ref y1;
                if (y > 0f) y += groupGap;
                tops[i] = y;
                y += groupHeights[i];
            }
            return best;
        }

        /// <summary>The scroll range: how far content of <paramref name="content"/> height scrolls in a <paramref name="viewport"/>.</summary>
        public static float ScrollRange(float content, float viewport) => Mathf.Max(0f, content - viewport);

        private static float Stack(IReadOnlyList<float> heights, int from, int to, float gap)
        {
            float total = 0f;
            for (int i = from; i < to; i++) total += heights[i] + (i > from ? gap : 0f);
            return total;
        }
    }
}
