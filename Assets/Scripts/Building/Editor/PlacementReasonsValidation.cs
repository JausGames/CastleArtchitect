using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Building.Editor
{
    /// <summary>
    /// Story 016 editor validation: every <see cref="PlacementRefusal"/> value has a line in
    /// <c>Assets/Data/Building/PlacementReasons.json</c> (non-empty, within <c>max_length</c>), the file names no unknown
    /// value, and a scenario on a real <see cref="CastleState"/> produces each value through
    /// <see cref="CastleState.CanPlace(CellAddress, string, int, out PlacementRefusal)"/> or
    /// <see cref="CastleState.CheckRepaint"/>. A refusal added later without its line or its scenario fails here.
    /// The report is written to the story's evidence folder.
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

            // 2. A scenario on a real castle produces each value.
            log.AppendLine("Scenarios (CastleState.CanPlace / CheckRepaint):");
            var produced = new HashSet<PlacementRefusal>();
            foreach (Scenario scenario in Scenarios())
            {
                PlacementRefusal actual = scenario.Run();
                produced.Add(actual);
                string text = scenario.Name + ": expected " + scenario.Expected + ", got " + actual;
                if (actual == scenario.Expected) log.AppendLine("PASS " + text);
                else Fail(failures, log, text);
            }
            foreach (PlacementRefusal reason in AllRefusals())
                if (!produced.Contains(reason)) Fail(failures, log, reason + ": no scenario produces this refusal");

            log.AppendLine(failures.Count == 0 ? "RESULT PASS: " + AllRefusals().Count + " refusals, each with a line and a scenario" :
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

        private readonly struct Scenario
        {
            public readonly string Name;
            public readonly PlacementRefusal Expected;
            public readonly Func<PlacementRefusal> Run;

            public Scenario(string name, PlacementRefusal expected, Func<PlacementRefusal> run)
            {
                Name = name;
                Expected = expected;
                Run = run;
            }
        }

        // An interior quad that shares no corner with any quad in `used` (nor its neighbours), then added to `used`.
        private static int Clear(GridData grid, QuadTopology topology, List<int> used)
        {
            foreach (int quad in CastleLayouts.InteriorQuads(grid, topology))
            {
                bool clear = true;
                foreach (int taken in used)
                    for (int side = -1; side < 4 && clear; side++)
                    {
                        int near = side < 0 ? taken : topology.GetNeighbor(taken, side);
                        if (near >= 0 && CastleLayouts.SharesVertex(topology, quad, near)) clear = false;
                    }
                if (!clear) continue;
                used.Add(quad);
                return quad;
            }
            throw new InvalidOperationException("No interior quad clear of the scenario layout.");
        }

        private static List<Scenario> Scenarios()
        {
            const string building = CastleLayouts.Building;
            const string keep = CastleLayouts.Keep;
            GridData grid = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            var topology = new QuadTopology(grid);
            const int keepQuad = 0; // the layout helpers keep two rings clear of quad 0
            var state = new CastleState(grid, keep, keepQuad);
            int top = state.MaximumHeightSteps;

            // A long overhang that needs a column, then a free cell and a two-high block, each well clear of the rest.
            List<int> line = CastleLayouts.FindLine(grid, topology, state.MaxOverhang + 3, 0);
            var used = new List<int>(line);
            int free = Clear(grid, topology, used), other = Clear(grid, topology, used);
            state.TryPlace(new CellAddress(other, 0), building, 1);
            state.TryPlace(new CellAddress(other, 1), building, 1);
            state.TryPlace(new CellAddress(line[0], 0), building);
            for (int i = 0; i < line.Count; i++) state.TryPlace(new CellAddress(line[i], 1), building);
            CellAddress column = default;
            bool hasColumn = false;
            foreach (CellAddress c in state.Columns)
                if (c.HeightStep == 0) { column = c; hasColumn = true; break; }
            if (!hasColumn) throw new InvalidOperationException("The overhang scenario made no ground column: " + CastleLayouts.Join(line));

            PlacementRefusal Place(CellAddress cell, string type, int color = 0)
            {
                state.CanPlace(cell, type, color, out PlacementRefusal reason);
                return reason;
            }

            // Story 028: a map with terrain on, for the rock refusal and for blocks on raised ground.
            var terrainSettings = new GridSettings { TerrainEnabled = true, HillCount = 1, MaxTerrainLevels = 2, RockCount = 3 };
            GridData hills = GridGenerator.Generate(terrainSettings, Vector2Int.zero);
            int rock = -1, raised = -1, flatKeep = -1;
            for (int q = 0; q < hills.Quads.Count; q++)
            {
                if (hills.IsRock(q)) { if (rock < 0) rock = q; }
                else if (hills.TerrainLevel(q) > 0) { if (raised < 0) raised = q; }
                else if (flatKeep < 0) flatKeep = q;
            }
            if (rock < 0 || raised < 0 || flatKeep < 0)
                throw new InvalidOperationException("The terrain scenario map has no rock, no raised quad or no flat quad.");
            var hillState = new CastleState(hills, keep, flatKeep);
            int raisedGround = hillState.GroundLevel(raised);

            PlacementRefusal PlaceOnHills(CellAddress cell, string type)
            {
                hillState.CanPlace(cell, type, 0, out PlacementRefusal reason);
                return reason;
            }

            return new List<Scenario>
            {
                new Scenario("a block on free ground", PlacementRefusal.None, () => Place(new CellAddress(free, 0), building)),
                new Scenario("a block on top of a block", PlacementRefusal.None, () => Place(new CellAddress(other, 2), building)),
                new Scenario("a quad index off the board", PlacementRefusal.OutsideGrid, () => Place(new CellAddress(-1, 0), building)),
                new Scenario("a level below the ground", PlacementRefusal.OutsideGrid, () => Place(new CellAddress(free, -1), building)),
                new Scenario("a block on the level cap", PlacementRefusal.AboveHeightLimit, () => Place(new CellAddress(free, top), building)),
                new Scenario("an empty block type", PlacementRefusal.NoBlockType, () => Place(new CellAddress(free, 0), "")),
                new Scenario("a block on level 2 over bare ground", PlacementRefusal.NothingToHoldIt, () => Place(new CellAddress(free, 2), building)),
                new Scenario("the keep beside a block on level 1", PlacementRefusal.KeepNeedsSolidGround,
                    () => Place(new CellAddress(topology.GetNeighbor(other, 0), 1), keep)),
                new Scenario("the keep on top of itself", PlacementRefusal.KeepNeedsSolidGround, () => Place(new CellAddress(keepQuad, 1), keep)),
                new Scenario("the keep where it stands", PlacementRefusal.KeepAlreadyHere, () => Place(state.KeepCell, keep)),
                new Scenario("a block over the keep", PlacementRefusal.KeepCannotBeRemoved, () => Place(state.KeepCell, building)),
                new Scenario("the keep into a support column", PlacementRefusal.CellIsColumn, () => Place(column, keep)),
                new Scenario("a block into a support column (replaces it, story 013)", PlacementRefusal.None, () => Place(column, building)),
                new Scenario("the same block and colour again", PlacementRefusal.AlreadyBuilt, () => Place(new CellAddress(other, 0), building, 1)),
                new Scenario("a repaint of empty ground", PlacementRefusal.NothingToRepaint, () => state.CheckRepaint(new CellAddress(free, 0), 2)),
                new Scenario("a repaint of a support column", PlacementRefusal.CellIsColumn, () => state.CheckRepaint(column, 2)),
                new Scenario("a repaint of the keep", PlacementRefusal.KeepCannotBeRepainted, () => state.CheckRepaint(state.KeepCell, 2)),
                new Scenario("a repaint to the same colour", PlacementRefusal.AlreadyThisColour, () => state.CheckRepaint(new CellAddress(other, 0), 1)),
                new Scenario("a repaint to a new colour", PlacementRefusal.None, () => state.CheckRepaint(new CellAddress(other, 0), 2)),
                new Scenario("a block on a rock outcrop (story 028)", PlacementRefusal.Rock,
                    () => PlaceOnHills(new CellAddress(rock, hillState.GroundLevel(rock)), building)),
                new Scenario("a block on a raised quad's ground (story 028)", PlacementRefusal.None,
                    () => PlaceOnHills(new CellAddress(raised, raisedGround), building)),
                new Scenario("a block inside a raised quad's terrain (story 028)", PlacementRefusal.OutsideGrid,
                    () => PlaceOnHills(new CellAddress(raised, raisedGround - 1), building)),
            };
        }
    }
}
