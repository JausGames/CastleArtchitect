using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Building.Editor
{
    /// <summary>
    /// Story 016 editor validation: every <see cref="PlacementRefusal"/> value has a line in
    /// <c>Assets/Data/Building/PlacementReasons.json</c> (non-empty, within <c>max_length</c>) and the file names no
    /// unknown value. (The cell-model scenarios were removed with the cell castle, story 039.) The report is written to
    /// the story's evidence folder.
    /// </summary>
    public static class PlacementReasonsValidation
    {
        private const string ReasonsPath = "Assets/Data/Building/PlacementReasons.json";
        private const string LogPath = "production/qa/evidence/story-016-placement-refusal-reasons/validation.log";

        /// <summary>Run the validation, write <c>validation.log</c>, and throw if anything failed.</summary>
        [MenuItem("Castle Architect/Building/Validate Placement Reasons")]
        public static void Validate()
        {
            var log = new StringBuilder();
            var failures = new List<string>();
            log.AppendLine("Story 016 placement refusal reasons: PlacementReasonsValidation.Validate() " +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm"));

            // 1. Every value has a short, non-empty line; the file names nothing else.
            PlacementReasons reasons = PlacementReasons.Parse(File.ReadAllText(ReasonsPath));
            log.AppendLine("Reason lines (" + ReasonsPath + ", max_length " + reasons.MaxLength + "):");
            foreach (PlacementRefusal reason in AllRefusals())
            {
                if (!reasons.TryGetLine(reason, out string line))
                    Fail(failures, log, reason + ": no line in the data table");
                else if (line.Length > reasons.MaxLength)
                    Fail(failures, log, reason + ": \"" + line + "\" is " + line.Length + " characters (max " + reasons.MaxLength + ")");
                else log.AppendLine("PASS " + reason + ": \"" + line + "\" (" + line.Length + ")");
            }
            foreach (string id in reasons.UnknownIds) Fail(failures, log, "unknown id in the data table: " + id);

            log.AppendLine(failures.Count == 0 ? "RESULT PASS: " + AllRefusals().Count + " refusals, each with a line" :
                "RESULT FAIL: " + failures.Count + " problem(s)");
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, log.ToString());
            Debug.Log(log.ToString());
            if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));
        }

        private static void Fail(List<string> failures, StringBuilder log, string text)
        {
            failures.Add(text);
            log.AppendLine("FAIL " + text);
        }

        private static List<PlacementRefusal> AllRefusals()
        {
            var all = new List<PlacementRefusal>();
            foreach (PlacementRefusal reason in Enum.GetValues(typeof(PlacementRefusal)))
                if (reason != PlacementRefusal.None) all.Add(reason);
            return all;
        }
    }
}
