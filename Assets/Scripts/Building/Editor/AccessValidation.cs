using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Building.Editor
{
    /// <summary>
    /// Story 020 AC-6: checks the wall-walk access rule, its life in the castle, the siege side and what the view draws, and
    /// writes PASS and FAIL lines to the story's evidence folder. Expected results are worked out by hand on a square board, or by
    /// <see cref="Oracle"/>, a second reading of the story that shares no code with <see cref="AccessRule"/>.
    /// </summary>
    public static class AccessValidation
    {
        private const string LogPath = "production/qa/evidence/story-045-bevelled-towers/access-validation.log";
        private const string WaveDataPath = "Assets/Data/Waves/WaveData.json";
        private const string PalettePath = "Assets/Scripts/Building/PreviewBlockPalette.asset";
        private const string ModulesPath = "Assets/Data/DualModules/WallModules.asset";
        private const string KeepId = "keep", BlockId = "building";
        private const int Side = 11, Centre = 5, RingMin = 3, RingMax = 7; // points of the square board and of the test ring
        private const int IndicesPerCrenel = 30;                           // a procedural one: four sides and a top, two triangles each

        private static readonly StringBuilder Log = new StringBuilder();
        private static int _failures;

        /// <summary>
        /// Run every check, write <c>validation.log</c>, and throw if anything failed, which makes
        /// <c>-executeMethod CastleArchitect.Building.Editor.AccessValidation.Run</c> exit with an error code.
        /// </summary>
        [MenuItem("Castle Architect/Building/Validate Wall-walk Access")]
        public static void Run()
        {
            Log.Clear();
            _failures = 0;
            string output = OutputPath();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, "RESULT FAIL: the run stopped before its end"); // replaced below; a check that throws leaves it
            Log.AppendLine("Story 020 wall-walk access: AccessValidation.Run() " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            bool logging = UnityEngine.Debug.unityLogger.logEnabled;
            try
            {
                CheckRule();
                CheckNoRoom();
                CheckOracle();
                CheckHistory();
                CheckSave();
                CheckSiege();
                CheckView();
                CheckViewFollows();
                ReportTiming();
            }
            finally
            {
                UnityEngine.Debug.unityLogger.logEnabled = logging; // the view checks switch it off and may throw
                EditorUtility.UnloadUnusedAssetsImmediate();        // the meshes and materials of the released views
            }
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL: " + _failures + " check(s)");
            File.WriteAllText(output, Log.ToString());
            UnityEngine.Debug.Log(Log.ToString());
            if (_failures > 0) throw new InvalidOperationException("Wall-walk access validation failed, see " + output);
        }

        private static string OutputPath()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-validationPath");
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : LogPath;
        }

        private static void Check(string what, object expected, object actual)
        {
            bool pass = Equals(expected, actual);
            if (!pass) _failures++;
            Log.AppendLine((pass ? "PASS " : "FAIL ") + what + ": expected " + expected + (pass ? "" : ", got " + actual));
        }

        // ---- Boards and castles ----

        private static int V(int x, int y) => y * Side + x;

        private static VertexAddress At(int vertex, int level) => new VertexAddress(vertex, level);

        private static GridData SquareGrid(Func<int, int, int> terrain = null)
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++) vertices[V(x, y)] = new Vector2(x, y);
            var quads = new int[(Side - 1) * (Side - 1)][];
            var levels = new int[quads.Length];
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    quads[y * (Side - 1) + x] = new[] { V(x, y), V(x + 1, y), V(x + 1, y + 1), V(x, y + 1) };
                    levels[y * (Side - 1) + x] = terrain == null ? 0 : terrain(x, y);
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]), typeof(int[]), typeof(bool[]), typeof(float) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads, levels, null, GridData.DefaultTerrainLevelHeight });
        }

        private static VertexCastleState NewCastle(GridData grid, int keep) =>
            new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, keep);

        private static List<VertexEdit> Stack(int vertex, int blocks)
        {
            var edits = new List<VertexEdit>();
            for (int level = 0; level < blocks; level++) edits.Add(VertexEdit.Place(At(vertex, level), BlockId, 0));
            return edits;
        }

        private static List<int> RingPoints()
        {
            var points = new List<int>();
            for (int y = RingMin; y <= RingMax; y++)
                for (int x = RingMin; x <= RingMax; x++)
                    if (x == RingMin || x == RingMax || y == RingMin || y == RingMax) points.Add(V(x, y));
            return points;
        }

        private static VertexCastleState RingCastle(int blocks)
        {
            VertexCastleState castle = NewCastle(SquareGrid(), V(Centre, Centre));
            castle.ApplyEdits(RingPoints().SelectMany(point => Stack(point, blocks)));
            return castle;
        }

        // The ring two blocks high with everything inside it, up to the keep, one block high: no ground left for a stair.
        private static VertexCastleState NoRoomCastle()
        {
            VertexCastleState castle = RingCastle(2);
            for (int y = RingMin + 1; y < RingMax; y++)
                for (int x = RingMin + 1; x < RingMax; x++)
                    if (V(x, y) != castle.KeepVertex.VertexIndex) castle.TryPlace(At(V(x, y), 0), BlockId);
            return castle;
        }

        private static string Text(IEnumerable<AccessStair> stairs)
        {
            string text = string.Join(", ",
                stairs.OrderBy(stair => stair.Point).Select(stair => stair.Point + "->" + stair.Wall + " rise " + stair.Rise));
            return text.Length == 0 ? "none" : text;
        }

        private static string Text(AccessStair stair) => Text(new[] { stair });

        private static string Text(AccessStair? stair) => stair.HasValue ? Text(stair.Value) : "none";

        // ---- The rule (AC-1, AC-2) ----

        private static void CheckRule()
        {
            VertexCastleState ring = RingCastle(1);
            // The inside points next to the ring are all 4 steps from the edge: the lowest index is (4,4), and the lower of the
            // two wall points beside it is (4,3).
            string expected = Text(new AccessStair(V(4, 4), V(4, 3), 1));
            Check("ring wall: one run", 1, ring.Access.Runs.Count);
            Check("ring wall: one stair, inside, ties to the lowest index", expected, Text(ring.Stairs));
            Check("ring wall: the stair's point classifies as", CellShape.Stair, ring.Classify(At(V(4, 4), 0)));
            Check("three-high ring: one stair climbs the whole height", Text(new AccessStair(V(4, 4), V(4, 3), 3)),
                Text(RingCastle(3).Stairs));

            VertexCastleState line = NewCastle(SquareGrid(), V(0, 0));
            line.ApplyEdits(Enumerable.Range(2, 4).SelectMany(y => Stack(V(4, y), 1)));
            Check("a line from (4,2) to (4,5): the stair takes the point farthest from the edge, (5,5), not the lowest index",
                Text(new AccessStair(V(5, 5), V(4, 5), 1)), Text(line.Stairs));

            VertexCastleState tower = RingCastle(1);
            tower.ApplyEdits(Stack(V(3, 5), 3));
            AccessRun run = tower.Access.Runs.Single();
            Check("ring with a tower: stairs", "none", Text(tower.Stairs));
            Check("ring with a tower: doors (tower>walkway)", V(3, 5) + ">" + V(3, 4) + ", " + V(3, 5) + ">" + V(3, 6),
                string.Join(", ", run.Doors.OrderBy(door => door.Walkway).Select(door => door.Tower + ">" + door.Walkway)));

            // A 3 x 3 mass: its middle is a house, its rim a run of walkways.
            VertexCastleState house = NewCastle(SquareGrid(), V(0, 0));
            for (int y = 4; y <= 6; y++)
                for (int x = 4; x <= 6; x++) house.TryPlace(At(V(x, y), 0), BlockId);
            run = house.Access.Runs.Single();
            Check("rim of a house: reachable, over the house top, stair", "True True none",
                run.Reachable + " " + run.TouchesHouse + " " + Text(house.Stairs));
            house.TryPlace(At(V(5, 5), 1), BlockId);
            run = house.Access.Runs.Single();
            Check("the house one block higher: its top is not at the run's level: reachable, over the house top", "False False",
                run.Reachable + " " + run.TouchesHouse);

            VertexCastleState terrace = NewCastle(SquareGrid((x, y) => x <= 4 ? 1 : 0), V(0, 0)); // points up to x = 4 are one level up
            terrace.ApplyEdits(Enumerable.Range(2, 4).SelectMany(y => Stack(V(4, y), 1)));
            Check("wall on a terrace: the stair climbs from its own lower ground", Text(new AccessStair(V(5, 5), V(4, 5), 2)),
                Text(terrace.Stairs));

            VertexCastleState reversed = NewCastle(SquareGrid(), V(Centre, Centre));
            foreach (int point in RingPoints().AsEnumerable().Reverse()) reversed.TryPlace(At(point, 0), BlockId);
            Check("ring built one block at a time in the opposite order: same stair", expected, Text(reversed.Stairs));
            Check("pathfinder: the stair's point is a", PathCellKind.Wall, KindAt(ring, V(4, 4)));
        }

        private static PathCellKind KindAt(VertexCastleState castle, int point)
        {
            MethodInfo kindOf = typeof(EnemyPathfinder).GetMethod("KindOf", BindingFlags.Static | BindingFlags.NonPublic);
            return (PathCellKind)kindOf.Invoke(null, new object[] { castle, point, castle.KeepVertex.VertexIndex });
        }

        // ---- No room (AC-3) ----

        private static void CheckNoRoom()
        {
            int corner = V(RingMin, RingMin);
            VertexCastleState castle = NoRoomCastle();
            castle.Access.TryGetRun(corner, out AccessRun run);
            Check("ring with no ground inside: reachable, stair", "False none", run.Reachable + " " + Text(run.Stair));
            Check("ring with no ground inside: crenels", false, castle.Access.HasCrenels(corner));
            Check("ring with room: crenels", true, RingCastle(2).Access.HasCrenels(corner));

            // Two wall points at the centre of the board: nothing beside either is farther from the edge.
            VertexCastleState pair = NewCastle(SquareGrid(), V(0, 0));
            pair.TryPlace(At(V(5, 5), 0), BlockId);
            pair.TryPlace(At(V(2, 3), 0), BlockId);
            VertexAddress noRoom = At(V(5, 4), 0), room = At(V(2, 2), 0);
            Check("hover: a block that makes a wall with no room", true, pair.PreviewCannotBeDefended(noRoom, BlockId, 0));
            Check("hover: a block that makes a wall with room", false, pair.PreviewCannotBeDefended(room, BlockId, 0));
            Check("hover note with no room says it cannot be defended", true, HoverNote(pair, noRoom).Contains("cannot be defended"));
            Check("hover note with room says it cannot be defended", false, HoverNote(pair, room).Contains("cannot be defended"));
            Check("the placement with no room is allowed", true, pair.TryPlace(noRoom, BlockId));

            VertexCastleState last = NoRoomCastle();
            last.TryRemove(At(V(6, 6), 0));
            Check("hover: building over the last place for a stair", true, last.PreviewCannotBeDefended(At(V(6, 6), 0), BlockId, 0));
        }

        private static string HoverNote(VertexCastleState castle, VertexAddress vertex)
        {
            Type type = typeof(VertexCastleState).Assembly.GetType("CastleArchitect.Building.PlacementHoverPreview");
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var parent = new GameObject("Access validation hover");
            object hover = type.GetConstructors(flags).Single().Invoke(new object[] { parent.transform, SquareGrid(), castle, null });
            type.GetMethod("Show", flags).Invoke(hover, new object[] { vertex, BlockId, 0, new BuildSettings().BlockHeight });
            var note = (string)type.GetProperty("Description", flags).GetValue(hover);
            UnityEngine.Object.DestroyImmediate(parent);
            return note;
        }

        // ---- A second reading of the rule on many castles ----

        /// <summary>
        /// The story's rule read again straight from the grid's quads, with other algorithms (relaxation, no adjacency helper):
        /// one line per run, to compare with the castle's own answer. Counts in <paramref name="exclusions"/> why points were
        /// ruled out.
        /// </summary>
        private static List<string> Oracle(GridData grid, VertexCastleState castle, Dictionary<string, int> exclusions)
        {
            int count = grid.Vertices.Count;
            var joined = new HashSet<int>[count];
            var quadsOf = new HashSet<int>[count];
            for (int v = 0; v < count; v++)
            {
                joined[v] = new HashSet<int>();
                quadsOf[v] = new HashSet<int>();
            }
            var edgeUses = new Dictionary<(int, int), int>();
            for (int q = 0; q < grid.Quads.Count; q++)
                for (int i = 0; i < 4; i++)
                {
                    int a = grid.Quads[q][i], b = grid.Quads[q][(i + 1) % 4];
                    joined[a].Add(b);
                    joined[b].Add(a);
                    quadsOf[a].Add(q);
                    (int, int) key = (Math.Min(a, b), Math.Max(a, b));
                    edgeUses[key] = edgeUses.TryGetValue(key, out int uses) ? uses + 1 : 1;
                }
            int[] distance = Enumerable.Repeat(count, count).ToArray();
            foreach (KeyValuePair<(int, int), int> edge in edgeUses)
                if (edge.Value == 1) distance[edge.Key.Item1] = distance[edge.Key.Item2] = 0;
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int v = 0; v < count; v++)
                    foreach (int n in joined[v])
                        if (distance[n] + 1 < distance[v])
                        {
                            distance[v] = distance[n] + 1;
                            changed = true;
                        }
            }
            int Ground(int v) => quadsOf[v].Min(q => grid.TerrainLevel(q));
            bool Block(int v, int level) => castle.Contains(At(v, level));
            int Top(int v) => Enumerable.Range(0, castle.LevelCap).Where(level => Block(v, level)).DefaultIfEmpty(-1).Max();
            bool IsWalkway(int v) => Top(v) >= 0 && castle.Classify(At(v, Top(v))) == CellShape.Wall;
            bool IsGateWall(int v) => Block(v, 0) && v != castle.KeepVertex.VertexIndex && joined[v].Any(n => Block(n, 0)) &&
                !(joined[v].Count >= 3 && joined[v].All(n => Block(n, 0)));
            // Exactly two walls beside the point that share no quad with it: they stand on opposite sides.
            bool IsGate(int v)
            {
                List<int> walls = joined[v].Where(IsGateWall).ToList();
                return walls.Count == 2 && !quadsOf[v].Any(q => grid.Quads[q].Contains(walls[0]) && grid.Quads[q].Contains(walls[1]));
            }

            // Label propagation: every walkway ends with the lowest index of its run.
            int[] label = Enumerable.Range(0, count).Select(v => IsWalkway(v) ? v : -1).ToArray();
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int v = 0; v < count; v++)
                    foreach (int n in joined[v])
                        if (label[v] >= 0 && label[n] >= 0 && Top(v) == Top(n) && label[n] < label[v])
                        {
                            label[v] = label[n];
                            changed = true;
                        }
            }

            var lines = new List<string>();
            var taken = new HashSet<int>();
            for (int run = 0; run < count; run++)
            {
                if (label[run] != run) continue;
                int level = Top(run);
                List<int> walls = Enumerable.Range(0, count).Where(v => label[v] == run).ToList();
                int doors = walls.Sum(w => joined[w].Count(n => castle.Classify(At(n, level)) == CellShape.Tower));
                bool house = walls.Any(w => joined[w].Any(n => Top(n) == level && castle.Classify(At(n, level)) == CellShape.House));
                string stair = "none";
                if (doors == 0 && !house)
                {
                    var open = new List<(int Point, int Wall, int Rise)>();
                    foreach (int wall in walls)
                        foreach (int point in joined[wall])
                        {
                            if (distance[point] <= distance[wall]) continue;
                            int rise = Ground(wall) + level + 1 - Ground(point);
                            string why = Block(point, 0) ? "block"
                                : castle.IsColumn(At(point, 0)) ? "column"
                                : quadsOf[point].Any(q => grid.IsRock(q)) ? "rock"
                                : IsGate(point) ? "gate"
                                : taken.Contains(point) ? "another stair"
                                : rise < 1 ? "ground as high as the walkway"
                                : Enumerable.Range(0, rise + 1).Any(l => Block(point, l) || castle.IsColumn(At(point, l))) ? "block overhead"
                                : null;
                            if (why == null) open.Add((point, wall, rise));
                            else exclusions[why] = exclusions.TryGetValue(why, out int times) ? times + 1 : 1;
                        }
                    if (open.Count > 0)
                    {
                        (int Point, int Wall, int Rise) best =
                            open.OrderByDescending(o => distance[o.Point]).ThenBy(o => o.Point).ThenBy(o => o.Wall).First();
                        taken.Add(best.Point);
                        stair = Text(new AccessStair(best.Point, best.Wall, best.Rise));
                    }
                }
                lines.Add(level + " [" + string.Join(" ", walls) + "] doors " + doors + " house " + house + " stair " + stair);
            }
            return lines;
        }

        private static void CheckOracle()
        {
            const int castles = 60;
            var exclusions = new Dictionary<string, int>();
            int runs = 0, stairs = 0, doors = 0, houses = 0, noRoom = 0, wrong = 0;
            for (int seed = 0; seed < castles; seed++)
            {
                GridData grid = seed % 3 == 0 ? SquareGrid()
                    : GridGenerator.Generate(new GridSettings { Seed = seed, TerrainEnabled = true }, Vector2Int.zero);
                VertexCastleState castle = RandomCastle(grid, seed);
                List<string> expected = Oracle(grid, castle, exclusions);
                List<string> actual = castle.Access.Runs.Select(run => run.Level + " [" + string.Join(" ", run.Walkways) + "] doors " +
                    run.Doors.Count + " house " + run.TouchesHouse + " stair " + Text(run.Stair)).ToList();
                bool same = expected.SequenceEqual(actual) && Text(castle.Stairs) ==
                    Text(castle.Access.Runs.Where(run => run.Stair.HasValue).Select(run => run.Stair.Value));
                if (!same)
                {
                    wrong++;
                    Log.AppendLine("  castle " + seed + "\n    expected " + string.Join("\n             ", expected.Except(actual)) +
                        "\n    got      " + string.Join("\n             ", actual.Except(expected)));
                }
                foreach (AccessRun run in castle.Access.Runs)
                {
                    runs++;
                    if (run.Stair.HasValue) stairs++;
                    if (run.Doors.Count > 0) doors++;
                    if (run.TouchesHouse) houses++;
                    if (!run.Reachable) noRoom++;
                }
            }
            Check("second reading of the rule on " + castles + " castles (" + runs + " runs: " + stairs + " with a stair, " + doors +
                " with doors, " + houses + " beside a house, " + noRoom + " with no room), castles that differ", 0, wrong);
            foreach (string why in new[] { "block", "column", "rock", "gate", "another stair", "block overhead" })
                Check("those castles rule out points because of: " + why, true, exclusions.ContainsKey(why));
        }

        // Wandering walls of one to three blocks and loose blocks in the air, from a fixed seed.
        private static VertexCastleState RandomCastle(GridData grid, int seed)
        {
            const int walls = 7, wallPoints = 11, looseBlocks = 150;
            var random = new System.Random(seed);
            int count = grid.Vertices.Count;
            VertexCastleState castle = NewCastle(grid, count / 2);
            for (int wall = 0; wall < walls; wall++)
            {
                int at = random.Next(count), height = random.Next(1, 4);
                for (int step = 0; step < wallPoints; step++)
                {
                    castle.ApplyEdits(Stack(at, height));
                    int[] around = castle.Topology.GetVertexNeighbors(at);
                    at = around[random.Next(around.Length)];
                }
            }
            for (int i = 0; i < looseBlocks; i++) castle.TryPlace(At(random.Next(count), random.Next(1, 5)), BlockId);
            return castle;
        }

        // ---- Place, remove, undo, redo, load (AC-5) ----

        private static void CheckHistory()
        {
            VertexCastleState castle = RingCastle(1);
            string ring = Text(castle.Stairs);
            castle.Undo();
            Check("undo of the ring (one step): stairs", "none", Text(castle.Stairs));
            castle.Redo();
            Check("redo of the ring: stairs", ring, Text(castle.Stairs));

            int told = 0;
            castle.ShapesAffected += vertices => told += vertices.Contains(V(5, 4)) ? 1 : 0;
            Check("a block on the stair's point is allowed", true, castle.TryPlace(At(V(4, 4), 0), BlockId));
            Check("the stair moves to the next point, (5,4)", Text(new AccessStair(V(5, 4), V(5, 3), 1)), Text(castle.Stairs));
            castle.Undo();
            Check("undo: the stair is back", ring, Text(castle.Stairs));
            Check("the views were told both times", 2, told);

            string State() => Text(castle.Stairs) + ", " + castle.Access.Runs.Single().Doors.Count + " doors";
            castle.ApplyEdits(Stack(V(3, 5), 3));
            Check("a tower goes up", "none, 2 doors", State());
            castle.TryRemove(At(V(3, 5), 2));
            castle.TryRemove(At(V(3, 5), 1));
            Check("the tower comes down", ring + ", 0 doors", State());
            castle.Undo();
            Check("undo", "none, 2 doors", State());
            castle.Redo();
            Check("redo", ring + ", 0 doors", State());
        }

        private static void CheckSave()
        {
            GridData grid = SquareGrid();
            GridIdentity board = GridIdentity.From(grid, new GridSettings(), Vector2Int.zero);
            var time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            string Save(VertexCastleState state) => CastleSaveFile.WriteCastleJson(state, board, "access", time);
            VertexCastleState castle = RingCastle(1);
            string saved = Save(castle);
            Check("the save lists the player's blocks and nothing else", string.Join(" ", RingPoints().OrderBy(point => point)),
                string.Join(" ", Regex.Matches(saved, "\"vertex\": (\\d+)").Cast<Match>().Select(match => match.Groups[1].Value)));
            Check("the save's keys are those of format 2.1", "block_count blocks checksum colour format_major format_minor grid " +
                "has_settings hex_spacing irregularity keep_level keep_vertex kind level name quad_count radius region_x region_y " +
                "relaxation_iterations relaxation_strength saved_utc seed type vertex water",
                string.Join(" ", Regex.Matches(saved, "\"(\\w+)\":").Cast<Match>().Select(match => match.Groups[1].Value)
                    .Distinct().OrderBy(key => key, StringComparer.Ordinal)));

            VertexCastleState loaded = NewCastle(grid, V(Centre, Centre));
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(saved,
                SaveLoadRules.For(loaded, grid.Vertices.Count, board, id => id == BlockId));
            loaded.Restore(result.Snapshot);
            Check("loading derives the same stairs", Text(castle.Stairs), Text(loaded.Stairs));
            Check("saving the loaded castle gives the same file", true, Save(loaded) == saved);
            castle.BeginSiege();
            castle.BreakStair(V(4, 4));
            Check("a broken stair leaves the save as it was", true, Save(castle) == saved);
        }

        // ---- The siege (AC-4) ----

        private static void CheckSiege()
        {
            string json = File.ReadAllText(WaveDataPath);
            float stairHealth = float.Parse(Regex.Match(json, "\"stair_health\":\\s*([0-9.]+)").Groups[1].Value,
                CultureInfo.InvariantCulture);
            int point = V(4, 4);
            VertexCastleState castle = RingCastle(1);
            string ring = Text(castle.Stairs);
            VertexCastleSnapshot before = castle.Capture();
            var health = new HealthModel(castle, WaveSet.Parse(json).Health);
            Check("stair health comes from WaveData.json (stair_health)", stairHealth, health.MaxHealthOf(At(point, 0)));
            castle.BeginSiege();
            Check("half its health destroys it", false, health.DamageAt(point, stairHealth * 0.5f));
            castle.TryDemolish(At(V(7, 7), 0));
            Check("a wall falls elsewhere: the stair stands, still damaged", ring + ", 0.5",
                Text(castle.Stairs) + ", " + health.FractionAt(At(point, 0)).ToString(CultureInfo.InvariantCulture));
            Check("the other half destroys it", true, health.DamageAt(point, stairHealth * 0.5f));
            Check("no stair stands and the way is open", "none, " + PathCellKind.Open, Text(castle.Stairs) + ", " + KindAt(castle, point));
            castle.TryDemolish(At(V(6, 7), 0));
            Check("another wall falls: it stays broken and no new one appears", "none", Text(castle.Stairs));
            Check("the gap at its landing stays and the wall keeps its crenels", "True True",
                castle.IsStairLanding(V(4, 3), point) + " " + castle.Access.HasCrenels(V(4, 3)));
            Check("it is shown as a", DamageTier.Breach, health.TierAt(At(point, 0)));
            castle.EndSiege();
            Check("after the siege the stair is derived again, undamaged", ring + ", " + DamageTier.None,
                Text(castle.Stairs) + ", " + health.TierAt(At(point, 0)));
            castle.BeginSiege();
            health.DamageAt(point, stairHealth);
            castle.Restore(before);
            Check("restoring the castle brings the stair back", ring, Text(castle.Stairs));
            health.Dispose();

            VertexCastleState tower = RingCastle(1);
            tower.ApplyEdits(Stack(V(3, 5), 3));
            tower.BeginSiege();
            tower.TryDemolish(At(V(3, 5), 2));
            tower.TryDemolish(At(V(3, 5), 1));
            Check("the tower falls during the siege: its doors go, no stair is built", "0 doors, none",
                tower.Access.Runs.Single().Doors.Count + " doors, " + Text(tower.Stairs));
            tower.EndSiege();
            Check("the siege ends: the run gets its stair", ring, Text(tower.Stairs));

            // With (4,3) down, the stair's point is left between two opposite walls, (3,4) and (5,4).
            VertexCastleState gap = RingCastle(1);
            gap.TryPlace(At(V(5, 4), 0), BlockId);
            string standing = Text(gap.Stairs);
            gap.BeginSiege();
            gap.TryDemolish(At(V(4, 3), 0));
            Check("a wall falls and leaves a standing stair between two opposite walls: not a gate",
                Text(new AccessStair(point, V(4, 3), 1)) + ", " + CellShape.Stair, standing + ", " + gap.Classify(At(point, 0)));
            gap.BreakStair(point);
            Check("the same point once the stair is broken", CellShape.Gate, gap.Classify(At(point, 0)));
        }

        // ---- What is drawn (AC-1, AC-3) ----

        // What a fresh view of the castle draws at each point: sub-mesh 0 crenels, 1 tower doors, 2 stone (door frames or a stair).
        private static Dictionary<int, Mesh> Draw(VertexCastleState castle, GridData grid, bool authored, int cutLevel = int.MaxValue)
        {
            DualCastleView view = BindView(castle, grid, authored, cutLevel);
            Dictionary<int, Mesh> drawn = DrawnBy(view);
            Release(view);
            return drawn;
        }

        // Unity does not call OnDestroy on this view outside Play mode, so it is called here to make the view let go of the castle.
        private static void Release(DualCastleView view)
        {
            bool logging = UnityEngine.Debug.unityLogger.logEnabled;
            UnityEngine.Debug.unityLogger.logEnabled = false; // its Destroy calls complain outside Play mode
            typeof(DualCastleView).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            UnityEngine.Debug.unityLogger.logEnabled = logging;
            UnityEngine.Object.DestroyImmediate(view.transform.parent.gameObject);
        }

        private static DualCastleView BindView(VertexCastleState castle, GridData grid, bool authored, int cutLevel)
        {
            var parent = new GameObject("Access validation board");
            var view = new GameObject("Access validation view").AddComponent<DualCastleView>();
            if (authored)
            {
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_wallModules").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(ModulesPath);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            if (cutLevel != int.MaxValue) view.Cutaway.Set(cutLevel);
            view.Bind(grid, castle, AssetDatabase.LoadAssetAtPath<BlockPalette>(PalettePath), new BuildSettings().BlockHeight,
                parent.transform);
            return view;
        }

        // Read from the view's own table: an object it let go stays in the scene here, because Destroy does nothing in the editor.
        private static Dictionary<int, Mesh> DrawnBy(DualCastleView view)
        {
            var table = (System.Collections.IDictionary)typeof(DualCastleView)
                .GetField("_accessObjects", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            var drawn = new Dictionary<int, Mesh>();
            foreach (System.Collections.DictionaryEntry entry in table)
                drawn.Add((int)entry.Key, (Mesh)entry.Value.GetType().GetField("Mesh").GetValue(entry.Value));
            return drawn;
        }

        private static int PointsWith(Dictionary<int, Mesh> drawn, int part) => drawn.Values.Count(mesh => mesh.GetIndexCount(part) > 0);

        // Two crenels for each side of a ring walkway with nothing beside it at that level, none on the side the stair lands on. With
        // authored walls (story 044) they are pieces, and one corner piece stands for the two that meet at an outer corner.
        private static int WrongCrenels(Dictionary<int, Mesh> drawn, VertexCastleState castle, int level, bool authored)
        {
            int wrong = 0;
            DualWallDetailSet details = authored ? Details() : null;
            if (authored && (details == null || !details.HasCrenels)) return RingPoints().Count(); // reported by CheckView
            int perCrenel = authored ? details.GetPiece(WallDetail.Crenel).TriangleCount * 3 : IndicesPerCrenel;
            int perCorner = authored ? details.GetPiece(WallDetail.CrenelCorner).TriangleCount * 3 : 0;
            foreach (int point in RingPoints())
            {
                if (castle.Contains(At(point, level + 1))) continue; // the tower
                bool Open(int step) => !castle.Contains(At(point + step, level)) &&
                    !castle.Stairs.Any(stair => stair.Point == point + step && stair.Wall == point);
                int sides = new[] { 1, -1, Side, -Side }.Count(Open);
                int corners = authored ? new[] { 1, -1 }.Count(Open) * new[] { Side, -Side }.Count(Open) : 0;
                long indices = drawn.TryGetValue(point, out Mesh mesh) ? mesh.GetIndexCount(0) : 0;
                if (indices != (sides * 2 - corners * 2) * perCrenel + corners * perCorner) wrong++;
            }
            return wrong;
        }

        // The detail set of the authored walls (story 044), or null when the module set or its link is missing.
        private static DualWallDetailSet Details() => AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(ModulesPath)?.Details;

        private static void CheckView()
        {
            GridData grid = SquareGrid();
            float block = new BuildSettings().BlockHeight;
            DualWallDetailSet details = Details();
            Check("authored walls: the detail set is linked, with usable crenel, stair and door pieces", true,
                details != null && details.HasCrenels && details.HasStairs && details.HasDoors);
            int steps = new DualCastleLook().StairSteps;
            foreach (bool authored in new[] { false, true })
            {
                string walls = authored ? " (authored walls)" : " (procedural walls)";
                VertexCastleState ring = RingCastle(2);
                Dictionary<int, Mesh> drawn = Draw(ring, grid, authored);
                Check("ring: points whose crenels do not match their open sides" + walls, 0, WrongCrenels(drawn, ring, 1, authored));
                Check("ring: crenel corners where the stair lands" + walls, 0, CrenelCornersPast(drawn[V(4, 3)], 3.25f));
                Check("ring: crenels on that side of the next wall point" + walls, true, CrenelCornersPast(drawn[V(5, 3)], 3.25f) > 0);
                Bounds stair = drawn[V(4, 4)].bounds;
                Check("ring: the stair is drawn from the ground to the walkway" + walls, true,
                    Mathf.Abs(stair.min.y) < 0.001f && Mathf.Abs(stair.max.y - 2f * block) < 0.05f * block);
                Check("ring: points with a tower door" + walls, 0, PointsWith(drawn, 1));
                if (authored && details != null && details.HasStairs) // story 044: every step and landing is a piece
                    Check("ring: the stair's stone, in triangles, is its steps and landings as pieces" + walls,
                        ring.Stairs.Single().Rise * (steps * details.GetPiece(WallDetail.Step).TriangleCount + details.GetPiece(WallDetail.Landing).TriangleCount),
                        (int)drawn[V(4, 4)].GetIndexCount(2) / 3);

                VertexCastleState tower = RingCastle(2);
                tower.ApplyEdits(Stack(V(3, 5), 4));
                drawn = Draw(tower, grid, authored);
                // The face: the side of the octagon with authored walls (story 045), else halfway to the walkway point.
                float face = authored ? TowerShaft.At(grid, tower.Topology, V(3, 5), new DualCastleLook().TowerSize).Apothem : 0.5f;
                Check("tower: points with a tower door, each on the tower's face and standing on the walkway" + walls, "2 True True",
                    PointsWith(drawn, 1) + " " + IsDoorAt(drawn[V(3, 4)], 5f - face, 2f * block) + " " + IsDoorAt(drawn[V(3, 6)], 5f + face, 2f * block));
                Check("tower: points whose crenels do not match their open sides" + walls, 0, WrongCrenels(drawn, tower, 1, authored));
                if (authored && details != null && details.HasDoors) // story 044: one frame piece and one door piece per door
                    Check("tower: timber and stone triangles at each door point are one door and one frame piece" + walls,
                        $"{details.GetPiece(WallDetail.Door).TriangleCount} {details.GetPiece(WallDetail.DoorFrame).TriangleCount} x2",
                        string.Join(" ", new[] { V(3, 4), V(3, 6) }.Select(point => $"{drawn[point].GetIndexCount(1) / 3} {drawn[point].GetIndexCount(2) / 3}").Distinct()) + " x2");

                drawn = Draw(NoRoomCastle(), grid, authored);
                Check("no room: ring points with anything drawn on top" + walls, 0, RingPoints().Count(point => drawn.ContainsKey(point)));
            }

            VertexCastleState cutRing = RingCastle(2);
            Check("cutaway one level above the walkway: wrong crenels", 0, WrongCrenels(Draw(cutRing, grid, false, 2), cutRing, 1, false));
            Check("cutaway at the walkway: points with crenels on the flat cut", 0, PointsWith(Draw(RingCastle(2), grid, false, 1), 0));
            Dictionary<int, Mesh> cut = Draw(RingCastle(2), grid, false, 0);
            Check("cutaway below the walkway: points with crenels, stair ends at the cut", "0 True",
                PointsWith(cut, 0) + " " + (cut[V(4, 4)].bounds.max.y <= block + 0.001f));
        }

        // A fresh view knows nothing of the siege, so it draws crenels on a Wall that still carries a roof from before it (story 022).
        // The live view has to draw none there, and exactly what the fresh one does at every other point.
        private static bool MatchesFresh(DualCastleView view, VertexCastleState castle, GridData grid, ref int underRuins)
        {
            var roofs = (DualHouseRoofView)typeof(DualCastleView)
                .GetField("_houseRoofs", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            Dictionary<int, Mesh> live = DrawnBy(view), fresh = Draw(castle, grid, false);
            foreach (int point in live.Keys.Union(fresh.Keys).ToList())
            {
                if (!Enumerable.Range(0, castle.LevelCap).Any(level => roofs.IsUnderRuin(point, level))) continue;
                if (live.TryGetValue(point, out Mesh mesh) && mesh.GetIndexCount(0) > 0) return false;
                underRuins++;
                live.Remove(point);
                fresh.Remove(point);
            }
            return Describe(live) == Describe(fresh);
        }

        // One view bound before 400 edits, undos, redos and sieges has to show after each what a fresh view shows (AC-5).
        private static void CheckViewFollows()
        {
            const int actions = 400, reach = 4; // edits stay this many edge steps from the keep, so they meet each other
            GridData grid = GridGenerator.Generate(new GridSettings { Seed = 5, TerrainEnabled = true }, Vector2Int.zero);
            VertexCastleState castle = NewCastle(grid, grid.Vertices.Count / 2);
            var points = new List<int> { castle.KeepVertex.VertexIndex };
            for (int step = 0; step < reach; step++)
                points = points.Concat(points.SelectMany(point => castle.Topology.GetVertexNeighbors(point))).Distinct().ToList();
            var random = new System.Random(20);
            int wrong = 0, changes = 0, underRuins = 0;
            string before = null;
            UnityEngine.Debug.unityLogger.logEnabled = false; // the view's Destroy calls complain outside Play mode
            DualCastleView view = BindView(castle, grid, false, int.MaxValue);
            for (int i = 0; i < actions; i++)
            {
                VertexAddress at = At(points[random.Next(points.Count)], random.Next(6) / 3);
                int action = random.Next(20);
                if (action < 11) castle.ApplyEdits(Stack(at.VertexIndex, at.Level + 1));
                else if (action < 15) castle.TryRemove(at);
                else if (action < 17) castle.Undo();
                else if (action < 18) castle.Redo();
                else if (castle.Stairs.Count > 0)
                {
                    castle.BeginSiege();
                    castle.BreakStair(castle.Stairs.First().Point);
                    castle.TryDemolish(at);
                    if (!MatchesFresh(view, castle, grid, ref underRuins)) wrong++;
                    castle.EndSiege();
                }
                string now = Describe(DrawnBy(view));
                if (!MatchesFresh(view, castle, grid, ref underRuins)) wrong++;
                if (now != before) changes++;
                before = now;
            }
            Release(view);
            UnityEngine.Debug.unityLogger.logEnabled = true;
            Check("a view that followed " + actions + " edits, undos, redos and sieges (" + changes +
                " changed what it draws): times it differed from a fresh view", 0, wrong);
            Check("some of those views had a walkway under a roof the siege left standing (story 022), drawn without crenels", true,
                underRuins > 0);

            // A tower at one corner reaches the whole ring, so the opposite corner gets its crenels too, and loses them on undo.
            castle = NoRoomCastle();
            grid = SquareGrid();
            UnityEngine.Debug.unityLogger.logEnabled = false;
            view = BindView(castle, grid, false, int.MaxValue);
            castle.ApplyEdits(Stack(V(RingMin, RingMin), 4));
            bool tower = Describe(DrawnBy(view)) == Describe(Draw(castle, grid, false)) && DrawnBy(view).ContainsKey(V(RingMax, RingMax));
            castle.Undo();
            bool undone = Describe(DrawnBy(view)) == Describe(Draw(castle, grid, false)) && !DrawnBy(view).ContainsKey(V(RingMax, RingMax));
            Release(view);
            UnityEngine.Debug.unityLogger.logEnabled = true;
            Check("crenels come and go at the far end of a run when a tower reaches it, and on undo", "True True", tower + " " + undone);

            // The stair breaks, then (5,7) is left as a tower that reaches the run: no stair comes back after the siege, so the
            // gap at the old landing has to close.
            castle = RingCastle(1);
            castle.ApplyEdits(Stack(V(5, 7), 2).Concat(Stack(V(6, 7), 2)).ToList());
            UnityEngine.Debug.unityLogger.logEnabled = false;
            view = BindView(castle, grid, false, int.MaxValue);
            castle.BeginSiege();
            bool broke = castle.BreakStair(V(4, 4));
            castle.TryDemolish(At(V(6, 7), 1));
            castle.TryDemolish(At(V(6, 7), 0));
            castle.EndSiege();
            bool closed = Describe(DrawnBy(view)) == Describe(Draw(castle, grid, false));
            Release(view);
            UnityEngine.Debug.unityLogger.logEnabled = true;
            Check("a stair breaks and a tower reaches the run instead: after the siege no stair, and the view closes the gap",
                "True none True", broke + " " + Text(castle.Stairs) + " " + closed);
        }

        private static string Describe(Dictionary<int, Mesh> drawn) => string.Join("\n", drawn.OrderBy(entry => entry.Key).Select(entry =>
            entry.Key + " " + string.Join(" ", entry.Value.vertices.Select(v => v.ToString("F4"))) + " " +
            string.Join(" ", Enumerable.Range(0, 3).Select(part => entry.Value.GetIndexCount(part)))));

        private static int CrenelCornersPast(Mesh mesh, float z)
        {
            Vector3[] vertices = mesh.vertices;
            return mesh.GetIndices(0).Count(index => vertices[index].z > z);
        }

        private static bool IsDoorAt(Mesh mesh, float z, float y)
        {
            Vector3[] vertices = mesh.vertices;
            List<Vector3> door = mesh.GetIndices(1).Select(index => vertices[index]).ToList();
            return Mathf.Abs((door.Min(v => v.z) + door.Max(v => v.z)) * 0.5f - z) < 0.001f &&
                Mathf.Abs(door.Min(v => v.y) - y) < 0.001f;
        }

        // ---- Timing (advisory, no budget) ----

        private static void ReportTiming()
        {
            const int rows = 5, length = 9, height = 2, repeats = 20;
            VertexCastleState castle = NewCastle(SquareGrid(), V(0, 10));
            var line = new List<int>();
            for (int row = 0; row < rows; row++)
                for (int x = 0; x < length; x++) line.Add(V(1 + x, 1 + row * 2));
            AccessRule.Compute(castle); // compiled before it is timed
            Stopwatch place = Stopwatch.StartNew();
            foreach (int point in line)
                for (int level = 0; level < height; level++) castle.TryPlace(At(point, level), BlockId);
            place.Stop();
            Stopwatch solve = Stopwatch.StartNew();
            for (int i = 0; i < repeats; i++) AccessRule.Compute(castle);
            solve.Stop();
            Log.AppendLine("Timing (advisory, no budget): " + line.Count * height + " blocks painted one by one " +
                place.Elapsed.TotalMilliseconds.ToString("F1") + " ms; AccessRule.Compute on the result " +
                (solve.Elapsed.TotalMilliseconds / repeats).ToString("F3") + " ms");
        }
    }
}
