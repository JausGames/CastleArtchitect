using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Siege.Editor
{
    /// <summary>
    /// Validation for story 029 (moat and drawbridge), AC-1 to AC-10 where code can tell. Run in batch mode with
    /// <c>-executeMethod CastleArchitect.Siege.Editor.MoatValidation.Run</c>. Writes
    /// <c>production/qa/evidence/story-029-moat-drawbridge/validation.log</c>. The checks that need the running game (input, a whole
    /// wave, the AC-11 times) are <c>--moat-demo tool</c>, <c>wave</c> and <c>perf</c> in the player; their lines are added to the log.
    /// </summary>
    public static class MoatValidation
    {
        private const int Side = 25;
        private const string Block = "building";
        private const string LogPath = "production/qa/evidence/story-029-moat-drawbridge/validation.log";
        // Written by Routes() on a checkout of the commit before this story (3e7b8b4).
        private const string RoutesPath = "production/qa/evidence/story-029-moat-drawbridge/routes-before-story-3e7b8b4.txt";

        private static readonly StringBuilder Log = new StringBuilder();
        private static bool _passed;

        /// <summary>Run every check, write the log, and throw if anything failed, which makes batch mode exit with an error.</summary>
        [MenuItem("Castle Architect/Siege/Validate Moat")]
        public static void Run()
        {
            Log.Clear();
            _passed = true;
            Log.AppendLine("Story 029 moat validation, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, "RESULT: FAIL, the run stopped before its end"); // replaced below; a check that throws leaves it
            Digging();
            Refusals();
            NothingOnWater();
            Bridges();
            Siege();
            PathsAndWayIn();
            FireBonus();
            Saving();
            Look();
            Log.AppendLine(_passed ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllText(LogPath, Log.ToString());
            Debug.Log(Log.ToString());
            if (!_passed) throw new InvalidOperationException("Moat validation failed, see " + LogPath);
        }

        private static void Check(string rule, bool passed)
        {
            _passed &= passed;
            Log.AppendLine((passed ? "PASS: " : "FAIL: ") + rule);
        }

        private static int V(int x, int y) => y * Side + x;
        private static VertexAddress At(int vertex, int level = 0) => new VertexAddress(vertex, level);
        private static readonly int Keep = V(Side / 2, Side / 2);

        private static VertexCastleState Castle(GridData grid) =>
            new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", Keep);

        private static string Water(VertexCastleState castle) => string.Join(" ", castle.Water.OrderBy(point => point));
        private static string Blocks(VertexCastleState castle) => string.Join(" ", castle.Blocks
            .Select(b => b.Key.VertexIndex + ":" + b.Key.Level + ":" + b.Value.TypeId).OrderBy(text => text, StringComparer.Ordinal));

        private static WaveSet Waves() => WaveSet.Parse(File.ReadAllText("Assets/Data/Waves/WaveData.json"));

        // Every route and its cost on castles without water, as text: four boards, six castles each. Uses nothing this story added,
        // so the same code ran on the commit before it (3e7b8b4) to write RoutesPath.
        private static string[] Routes(PathfindingSettings settings)
        {
            var lines = new List<string>();
            foreach (string board in new[] { "square", "terraced square", "board", "board with terrain" })
            {
                GridData grid = board == "square" ? Grid() : board == "terraced square" ? Grid(true)
                    : GridGenerator.Generate(new GridSettings { TerrainEnabled = board == "board with terrain" }, Vector2Int.zero);
                var topology = new QuadTopology(grid);
                int keep = Enumerable.Range(0, topology.VertexCount).Where(v => topology.GetVertexQuads(v).All(q => !topology.IsRock(q)))
                    .OrderBy(v => board.Contains("square") ? Mathf.Abs(v - Keep) : grid.Vertices[v].sqrMagnitude).First();
                foreach (string name in new[] { "open", "walled", "gate", "gatehouse", "houses", "overhang" })
                {
                    var castle = new VertexCastleState(grid, topology, new BuildSettings(), "keep", keep);
                    List<int> ring = WallWalkDemoStage.RingAround(topology, keep, 4);
                    if (name != "open")
                        castle.ApplyEdits(ring.SelectMany(p => new[] { VertexEdit.Place(At(p), Block, 0), VertexEdit.Place(At(p, 1), Block, 0) }));
                    if (name == "gate" || name == "gatehouse")
                        foreach (int gate in ring)
                        {
                            VertexCastleSnapshot whole = castle.Capture();
                            castle.ApplyEdits(new[] { VertexEdit.Remove(At(gate, 1)), VertexEdit.Remove(At(gate)) });
                            if (name == "gatehouse")
                                castle.ApplyEdits(topology.GetVertexNeighbors(gate).Where(ring.Contains).SelectMany(p => new[]
                                    { VertexEdit.Place(At(p, 2), Block, 0) }));
                            if (castle.Classify(At(gate)) == (name == "gate" ? CellShape.Gate : CellShape.Gatehouse)) break;
                            castle.Restore(whole);
                        }
                    if (name == "houses")
                        castle.ApplyEdits(Enumerable.Range(0, topology.VertexCount).Where(v => v % 7 < 4).Select(v => VertexEdit.Place(At(v), Block, 0)));
                    if (name == "overhang")
                        foreach (int p in ring)
                            foreach (int next in topology.GetVertexNeighbors(p))
                                foreach (int far in topology.GetVertexNeighbors(next))
                                {
                                    castle.TryPlace(At(next, 1), Block);
                                    castle.TryPlace(At(far, 1), Block);
                                }
                    EnemyPath path = EnemyPathfinder.FindPath(castle, settings);
                    lines.Add(board + ", " + name + " | " + path.TotalCost.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " | " +
                        string.Join(" ", path.Steps.Select(s => s.VertexIndex + ":" + s.Kind + ":" + s.GroundLevel)) + " | columns " + castle.Columns.Count);
                }
            }
            return lines.ToArray();
        }

        // A warped square grid; with terrain, the columns from x = 17 are one level up and one quad is rock.
        private static GridData Grid(bool terrain = false)
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    vertices[V(x, y)] = new Vector2(x + 0.2f * Mathf.Sin(x * 1.7f + y * 2.3f), y + 0.2f * Mathf.Sin(x * 2.9f - y * 1.3f)) * 0.5f;
            var quads = new int[(Side - 1) * (Side - 1)][];
            var levels = new int[quads.Length];
            var rocks = new bool[quads.Length];
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    int quad = y * (Side - 1) + x;
                    quads[quad] = new[] { V(x, y), V(x + 1, y), V(x + 1, y + 1), V(x, y + 1) };
                    levels[quad] = terrain && x >= 17 ? 1 : 0;
                    rocks[quad] = terrain && x == 4 && y == 4;
                }
            return terrain ? new GridData(vertices, quads, levels, rocks, 0.36f) : new GridData(vertices, quads);
        }

        // ---- AC-1 ----

        private static void Digging()
        {
            GridData grid = Grid();
            VertexCastleState castle = Castle(grid);
            var tools = new VertexBuildTools(grid, castle, new BuildToolSettings());
            int told = 0;
            castle.StateChanged += () => told++;

            castle.BeginStroke();
            foreach (int x in new[] { 3, 4, 5, 4 }) castle.ApplyWater(new[] { V(x, 3) }, true);
            castle.EndStroke();
            Check("AC-1 a brush stroke digs its points (3)", castle.Water.Count == 3);
            castle.Undo();
            Check("AC-1 one undo takes the whole stroke back", castle.Water.Count == 0);
            castle.Redo();
            Check("AC-1 one redo brings it back", castle.Water.Count == 3);

            List<int> line = tools.Line(V(3, 6), V(9, 6));
            told = 0;
            int dug = castle.ApplyWater(tools.WithMirror(line, MirrorAxis.Off), true);
            Check("AC-1 a line digs every point on it in one change (" + dug + " of " + line.Count + ", told " + told + " time)",
                dug == line.Count && line.Count >= 7 && told == 1);
            castle.Undo();
            Check("AC-1 one undo takes the line back", castle.Water.Count == 3);
            List<int> box = tools.Box(VertexBuildTools.AlignedCorners(tools.Position(V(3, 15)), tools.Position(V(7, 19))), true);
            dug = castle.ApplyWater(box, true);
            Check("AC-1 a filled box digs its points (" + dug + ")", dug == box.Count && dug > 9);
            int filled = castle.ApplyWater(box, false);
            Check("AC-1 the other button fills the box in", filled == dug && castle.Water.Count == 3);
            castle.Undo();
            Check("AC-1 undo brings the water back", castle.Water.Count == 3 + dug);
            castle.Undo();
            int other = tools.MirrorVertex(V(5, 12), MirrorAxis.LeftRight);
            castle.ApplyWater(tools.WithMirror(new[] { V(5, 12) }, MirrorAxis.LeftRight), true);
            Check("AC-1 mirror digs both sides of the keep (" + V(5, 12) + " and " + other + ")",
                other >= 0 && other != V(5, 12) && castle.IsWater(V(5, 12)) && castle.IsWater(other));
        }

        // ---- AC-2 ----

        private static void Refusals()
        {
            GridData grid = Grid(true);
            VertexCastleState castle = Castle(grid);
            castle.ApplyEdits(new[]
            {
                VertexEdit.Place(At(V(8, 8)), Block, 0), VertexEdit.Place(At(V(8, 8), 1), Block, 0), VertexEdit.Place(At(V(9, 8), 1), Block, 0)
            });
            // Far enough out along the level above the ground that the rule stands a column under it.
            for (int x = 10; castle.Columns.Count == 0 && x < 15; x++) castle.TryPlace(At(V(x, 8), 1), Block);
            PlacementReasons reasons = PlacementReasons.Parse(File.ReadAllText("Assets/Data/Building/PlacementReasons.json"));
            var hover = new PlacementHoverPreview(null, grid, castle, reasons);
            void Refused(string what, int point, PlacementRefusal expected)
            {
                bool can = castle.CanDig(point, out PlacementRefusal refusal);
                int changed = castle.ApplyWater(new[] { point }, true);
                hover.ShowDig(point);
                Check("AC-2 " + what + " refuses (" + refusal + ") and the hover says \"" + hover.Description + "\"", !can && changed == 0 &&
                    refusal == expected && reasons.TryGetLine(expected, out string line) && hover.Description == line && hover.DescribesInvalid);
            }
            Refused("a block on the ground", V(8, 8), PlacementRefusal.BlockInTheWay);
            int overhang = Enumerable.Range(9, 6).Select(x => V(x, 8)).First(p => castle.Contains(At(p, 1)) && !castle.IsColumn(At(p)));
            Refused("a block one level up, over bare ground", overhang, PlacementRefusal.BlockInTheWay);
            Check("AC-2 the overhang has a support column", castle.Columns.Count > 0);
            foreach (VertexAddress column in castle.Columns.Where(c => c.Level == 0).Take(1).ToArray())
                Refused("a support column", column.VertexIndex, PlacementRefusal.ColumnInTheWay);
            Refused("the keep", Keep, PlacementRefusal.KeepInTheWay);
            Refused("rock", V(4, 4), PlacementRefusal.RockCannotBeDug);
            Refused("the map border", V(0, 9), PlacementRefusal.MapBorder);
            Refused("a point on a terrace edge", V(17, 9), PlacementRefusal.UnevenGround);
            hover.ShowDig(V(19, 9));
            Check("AC-2 a point on the terrace itself can be dug (\"" + hover.Description + "\")", hover.HoveredValid &&
                castle.ApplyWater(new[] { V(19, 9) }, true) == 1 && castle.GroundLevel(V(19, 9)) == 1);
            hover.ShowDig(V(19, 9));
            Check("AC-2 hovering water says \"" + hover.Description + "\"", hover.HoveredRefusal == PlacementRefusal.AlreadyWater);
            foreach (PlacementRefusal refusal in Enum.GetValues(typeof(PlacementRefusal)))
                if (refusal != PlacementRefusal.None && (!reasons.TryGetLine(refusal, out string line) || line.Length == 0 || line.Length > 40))
                    Check("AC-2 " + refusal + " has a line of 40 characters at most", false);
            // Its own Dispose uses Destroy, which does nothing outside play mode.
            foreach (string field in new[] { "_object", "_mesh", "_validMaterial", "_invalidMaterial" })
                UnityEngine.Object.DestroyImmediate((UnityEngine.Object)typeof(PlacementHoverPreview)
                    .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hover));
        }

        // ---- AC-3 ----

        private static void NothingOnWater()
        {
            VertexCastleState castle = Castle(Grid());
            int point = V(6, 6);
            castle.ApplyWater(new[] { point }, true);
            castle.ApplyEdits(new[] { VertexEdit.Place(At(V(5, 6)), Block, 0), VertexEdit.Place(At(V(5, 6), 1), Block, 0) });
            bool refused = true;
            for (int level = 0; level < castle.LevelCap; level++)
                refused &= !castle.CanPlace(At(point, level), Block, 0, out PlacementRefusal why) && why == PlacementRefusal.Water;
            Check("AC-3 a block is refused as water at every level", refused);
            Check("AC-3 the keep is refused as water", !castle.CanPlace(At(point), "keep", 0, out PlacementRefusal keep) && keep == PlacementRefusal.Water);
            castle.TryRemove(At(V(5, 6), 1));
            Check("AC-3 a neighbouring block takes water for empty ground (" + castle.Classify(At(V(5, 6))) + ")",
                castle.Classify(At(V(5, 6))) == CellShape.Tower);

            VertexCastleState walls = Castle(Grid());
            walls.ApplyEdits(new[] { 3, 4, 6, 7 }.Select(x => VertexEdit.Place(At(V(x, 6)), Block, 0)));
            CellShape dry = walls.Classify(At(V(5, 6)));
            walls.ApplyWater(new[] { V(5, 6) }, true);
            Check("AC-3 a gate that is dug (" + dry + ") is no gate any more", dry == CellShape.Gate && walls.Classify(At(V(5, 6))) == CellShape.Empty);

            VertexCastleState ring = Castle(Grid());
            List<int> outline = WallWalkDemoStage.RingAround(ring.Topology, Keep, 4);
            ring.ApplyEdits(outline.Select(p => VertexEdit.Place(At(p), Block, 0)));
            int stair = ring.Stairs.Count == 1 ? ring.Stairs.First().Point : -1;
            if (stair >= 0) ring.ApplyWater(new[] { stair }, true);
            Check("AC-3 the stair leaves a point that is dug (from " + stair + " to " + string.Join(",", ring.Stairs.Select(s => s.Point)) + ")",
                stair >= 0 && ring.IsWater(stair) && ring.Stairs.Count == 1 && ring.Stairs.First().Point != stair);

            // A demolished block leaves no undo entry: its point can be dug, and redoing both must not put water under a block.
            VertexCastleState redo = Castle(Grid());
            redo.TryPlace(At(point), Block);
            redo.BeginSiege();
            redo.TryDemolish(At(point));
            redo.EndSiege();
            redo.ReleaseDrawbridges();
            int dug = redo.ApplyWater(new[] { point }, true);
            redo.Undo(); redo.Undo(); redo.Redo(); redo.Redo();
            Check("AC-3 redo after a siege never leaves water under a block", dug == 1 && redo.Contains(At(point)) && !redo.IsWater(point));
        }

        // ---- AC-4 ----

        // A straight wall on row 6 with a gate at x = 12, the keep far above it: the map border is below.
        private static VertexCastleState Wall(GridData grid, int towers = 0)
        {
            VertexCastleState castle = Castle(grid);
            castle.ApplyEdits(Enumerable.Range(8, 9).Where(x => x != 12).Select(x => VertexEdit.Place(At(V(x, 6)), Block, 0)));
            if (towers > 0)
                castle.ApplyEdits(new[] { 11, 13 }.SelectMany(x => Enumerable.Range(1, towers).Select(l => VertexEdit.Place(At(V(x, 6), l), Block, 0))));
            return castle;
        }

        private static string Text(VertexCastleState castle) => castle.Drawbridges.Count == 0 ? "none"
            : string.Join(" ", castle.Drawbridges.OrderBy(b => b.Gate).Select(b => b.Gate + ">" + b.Water + ">" + b.FarBank));

        private static void Bridges()
        {
            GridData grid = Grid();
            VertexCastleState castle = Wall(grid);
            int gate = V(12, 6), outer = V(12, 5), far = V(12, 4), inner = V(12, 7);
            Check("AC-4 a gate without water has no bridge", castle.Classify(At(gate)) == CellShape.Gate && castle.Drawbridges.Count == 0);
            castle.ApplyWater(new[] { inner }, true);
            Check("AC-4 water on the inner side gives none (" + Text(castle) + ")", castle.Drawbridges.Count == 0);
            castle.ApplyWater(new[] { outer }, true);
            string expected = gate + ">" + outer + ">" + far;
            Check("AC-4 water on the outer side with dry ground beyond gives one (" + Text(castle) + ")", Text(castle) == expected);
            Check("AC-4 the bridge is over the water, and the water under it is no gate (" + castle.Classify(At(outer)) + ")",
                castle.Classify(At(outer)) == CellShape.Drawbridge);
            castle.ApplyWater(new[] { far }, true);
            Check("AC-4 it never spans two water points (" + Text(castle) + ")", castle.Drawbridges.Count == 0);
            castle.Undo();
            Check("AC-4 undo derives it again", Text(castle) == expected);
            castle.TryPlace(At(far), Block);
            Check("AC-4 a block on the far bank takes it away (" + Text(castle) + ")", castle.Drawbridges.Count == 0);
            castle.Undo();
            castle.TryPlace(At(gate), Block);
            Check("AC-4 walling up the gate takes it away", castle.Drawbridges.Count == 0);
            castle.Undo();
            castle.ApplyWater(new[] { outer }, false);
            Check("AC-4 filling the water in takes it away", castle.Drawbridges.Count == 0);

            VertexCastleState house = Wall(grid, 2);
            house.ApplyWater(Enumerable.Range(8, 9).Select(x => V(x, 5)), true);
            Check("AC-4 a gatehouse in a long moat has exactly one (" + house.Classify(At(gate)) + ", " + Text(house) + ")",
                house.Classify(At(gate)) == CellShape.Gatehouse && Text(house) == expected);

            Several(false);
            Several(true);
        }

        // A gate with three water points on its outer side: a fan of six quads round the gate, with walls on two opposite spokes.
        // With `bitten`, part of the outer ring is missing, so the map edge is nearer to the point with the higher index.
        private static void Several(bool bitten)
        {
            // Rings of 6 and 12 points round point 0 hold the quads; two more rings keep everything off the border.
            var vertices = new List<Vector2> { Vector2.zero };
            const int Rings = 5, Around = 12;
            for (int r = 1; r <= Rings; r++)
                for (int i = 0; i < Around; i++)
                {
                    float angle = Mathf.PI * 2f * i / Around;
                    vertices.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r * 0.5f);
                }
            int P(int ring, int i) => 1 + (ring - 1) * Around + (i + Around) % Around;
            var quads = new List<int[]>();
            for (int i = 0; i < Around; i += 2) quads.Add(new[] { 0, P(1, i), P(1, i + 1), P(1, i + 2) }); // spokes at the even points
            for (int r = 1; r < Rings; r++)
                for (int i = 0; i < Around; i++)
                    if (!bitten || r < Rings - 1 || i < 4 || i > 5) quads.Add(new[] { P(r, i), P(r + 1, i), P(r + 1, i + 1), P(r, i + 1) });
            var grid = new GridData(vertices.ToArray(), quads.ToArray());
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", P(3, 9));
            // Walls on the spokes at 0 and 180 degrees, two points long so both are walls.
            castle.ApplyEdits(new[] { P(1, 0), P(2, 0), P(1, 6), P(2, 6) }.Select(p => VertexEdit.Place(At(p), Block, 0)));
            int[] water = { P(1, 4), P(1, 2) };
            castle.ApplyWater(water, true);
            if (bitten)
            {
                Check("AC-4 of two water points the one nearest the map edge wins over the lower index (" + castle.BorderDistances[P(1, 4)] + " against " +
                    castle.BorderDistances[P(1, 2)] + " steps, " + Text(castle) + ")", castle.BorderDistances[P(1, 4)] < castle.BorderDistances[P(1, 2)] &&
                    castle.Drawbridges.Count == 1 && castle.Drawbridges.First().Water == P(1, 4));
                return;
            }
            bool both = water.All(w => castle.BorderDistances[w] == castle.BorderDistances[water[0]]);
            Check("AC-4 of two water points equally near the map edge the lowest index wins (" + castle.Classify(At(0)) + ", " + Text(castle) + ")",
                both && castle.Drawbridges.Count == 1 && castle.Drawbridges.First().Water == P(1, 2));
            castle.ApplyWater(new[] { P(1, 2) }, false);
            Check("AC-4 without it the other one carries the bridge (" + Text(castle) + ")",
                castle.Drawbridges.Count == 1 && castle.Drawbridges.First().Water == P(1, 4));
        }

        // ---- AC-5 (state and health; the running wave is --moat-demo wave) ----

        private static void Siege()
        {
            GridData grid = Grid();
            VertexCastleState castle = Wall(grid);
            int gate = V(12, 6), water = V(12, 5), far = V(12, 4);
            castle.ApplyWater(Enumerable.Range(8, 9).Select(x => V(x, 5)), true);
            VertexCastleSnapshot before = castle.Capture();
            var health = new HealthModel(castle, Waves().Health);
            Check("AC-5 the bridge is down in Build", castle.Drawbridges.Count == 1 && !castle.DrawbridgesRaised);
            Check("AC-5 a bridge cannot be broken outside a wave", !castle.BreakDrawbridge(water));
            castle.BeginSiege();
            Check("AC-5 it is raised when the wave starts", castle.IsDrawbridge(At(water)) && castle.DrawbridgesRaised);
            Check("AC-5 its health is drawbridge_health = 30 (" + health.MaxHealthOf(At(water)) + ")", health.MaxHealthOf(At(water)) == 30f);
            bool fell = health.DamageAt(water, 25f);
            Check("AC-5 damage short of that leaves it standing (" + health.HealthOf(At(water)) + " left)",
                !fell && castle.IsDrawbridge(At(water)) && health.HealthOf(At(water)) < 6f);
            Check("AC-5 at zero it falls", health.DamageAt(water, 5.1f) && !castle.IsDrawbridge(At(water)) && castle.BrokenDrawbridges.Count() == 1);
            Check("AC-5 a fallen bridge can be crossed from the far bank to the gate, not from the side", castle.WaterAllowsStep(far, water) &&
                castle.WaterAllowsStep(water, gate) && !castle.WaterAllowsStep(V(11, 5), water) && !castle.WaterAllowsStep(water, V(13, 5)));
            Check("AC-5 a fallen bridge is no breach", health.Breaches.Count == 0);
            health.DamageAt(gate, 1000f);
            Check("AC-5 it stays down when its gate falls (" + castle.Classify(At(gate)) + ")", castle.Classify(At(gate)) == CellShape.Empty &&
                castle.Drawbridges.Count == 0 && castle.BrokenDrawbridges.Count() == 1 && castle.WaterAllowsStep(water, gate));
            castle.EndSiege();
            Check("AC-5 it still lies there in Review", castle.BrokenDrawbridges.Count() == 1 && castle.Drawbridges.Count == 0);
            castle.ReleaseDrawbridges();
            Check("AC-5 Build returns: without its gate there is no bridge (" + Text(castle) + ")", castle.Drawbridges.Count == 0 &&
                !castle.BrokenDrawbridges.Any() && castle.IsOpenWater(water));
            castle.Restore(before);
            health.ResetAll();
            Check("AC-5 restore castle brings gate, water and bridge back, whole", castle.Drawbridges.Count == 1 && castle.Water.Count == 9 &&
                health.FractionAt(At(water)) == 1f);

            castle.BeginSiege();
            castle.BreakDrawbridge(water);
            castle.EndSiege();
            castle.ApplyWater(new[] { water }, false);
            Check("AC-5 filling in the water in Review takes the fallen bridge away", !castle.BrokenDrawbridges.Any());
            castle.Undo();
            Check("AC-5 undoing that fill in Review brings the bridge back as it was: broken", castle.BrokenDrawbridges.Count() == 1 && castle.Drawbridges.Count == 0);
            castle.ReleaseDrawbridges();
            Check("AC-5 Build returns: the bridge is derived whole and lowered", castle.Drawbridges.Count == 1 && !castle.DrawbridgesRaised);
            castle.BeginSiege();
            health.DamageAt(V(11, 6), 1000f);
            Check("AC-5 a bridge that stands stays when its gate's wall falls (" + castle.Classify(At(gate)) + ")",
                castle.Classify(At(gate)) == CellShape.Empty && castle.IsDrawbridge(At(water)));
            health.Dispose();
        }

        // ---- AC-6, AC-7 ----

        private static void PathsAndWayIn()
        {
            var settings = new PathfindingSettings();
            GridData grid = Grid();
            VertexCastleState castle = Castle(grid);
            Check("AC-6 the staged castle fits the grid", MoatDemoStage.BuildCastle(castle, Block, true, out Drawbridge bridge));
            EnemyPath path = EnemyPathfinder.FindPath(castle, settings);
            int[] steps = path.Steps.Select(s => s.VertexIndex).ToArray();
            int at = Array.IndexOf(steps, bridge.Water);
            Check("AC-6 the route goes far bank, bridge, gatehouse, and the bridge is the first thing to break (" + string.Join(" ", steps) + ")",
                at > 0 && steps[at - 1] == bridge.FarBank && steps[at + 1] == bridge.Gate && path.TryGetFirstBreakStep(out PathStep first) &&
                first.Kind == PathCellKind.Drawbridge && first.VertexIndex == bridge.Water);
            Check("AC-6 it touches no other water", path.Steps.Count(s => castle.IsWater(s.VertexIndex)) == 1);
            Check("AC-7 a castle with a bridge has a way in", !EnemyPathfinder.IsCutOffByWater(castle, path));
            castle.BeginSiege();
            castle.BreakDrawbridge(bridge.Water);
            path = EnemyPathfinder.FindPath(castle, settings);
            Check("AC-6 once it is broken the route walks over it and breaks the gatehouse", path.Steps.Any(s => s.VertexIndex == bridge.Water &&
                s.Kind == PathCellKind.Open) && path.TryGetFirstBreakStep(out PathStep next) && next.VertexIndex == bridge.Gate);
            // Every point a walker could be sent on from, with the bridge down: no route steps onto open water or onto the bridge's side.
            bool dry = true;
            for (int start = 0; start < castle.Topology.VertexCount; start++)
            {
                if (castle.IsOpenWater(start)) continue;
                IReadOnlyList<PathStep> route = EnemyPathfinder.FindPath(castle, settings, start).Steps;
                for (int i = 1; i < route.Count; i++) dry &= castle.WaterAllowsStep(route[i - 1].VertexIndex, route[i].VertexIndex);
                dry &= route[0].VertexIndex == start;
            }
            Check("AC-6 re-routed from any dry point, no walker steps into water", dry);
            castle.EndSiege();
            castle.ReleaseDrawbridges();

            castle.TryPlace(At(bridge.Gate), Block);
            path = EnemyPathfinder.FindPath(castle, settings);
            Check("AC-7 with the gate walled up the moat leaves no way in", EnemyPathfinder.IsCutOffByWater(castle, path));
            int gap = castle.Water.First(p => castle.Topology.GetVertexNeighbors(p).Any(n => castle.Contains(At(n))) &&
                castle.Topology.GetVertexNeighbors(p).Any(n => !castle.IsWater(n) && !castle.Contains(At(n))));
            castle.ApplyWater(new[] { gap }, false);
            path = EnemyPathfinder.FindPath(castle, settings);
            Check("AC-7 one filled point opens a way in through the wall, and that counts", !EnemyPathfinder.IsCutOffByWater(castle, path) &&
                path.TryGetFirstBreakStep(out PathStep wall) && wall.Kind != PathCellKind.Drawbridge);
            castle.ApplyWater(castle.Water.ToArray(), false);
            string[] before = File.ReadAllLines(RoutesPath), now = Routes(settings);
            string[] kinds = { ":Gate:", ":Gatehouse:", ":Wall:", ":Open:1" };
            int Differ(string[] a, string[] b) => a.Length != b.Length ? Math.Max(a.Length, b.Length) : a.Zip(b, (x, y) => x == y ? 0 : 1).Sum();
            Check("AC-7 without water every route and cost is the one from before this story (commit 3e7b8b4): " + Differ(before, now) + " of " + now.Length +
                " castles differ; their routes cross " + string.Join(" ", kinds.Where(k => now.Any(line => line.Contains(k)))), now.Length == 24 && Differ(before, now) == 0 &&
                kinds.All(k => now.Any(line => line.Contains(k))));
            Check("AC-7 that comparison notices a gate cost that is 1 higher (" +
                Differ(before, Routes(new PathfindingSettings { GateBreakCost = settings.GateBreakCost + 1f })) + " castles differ)",
                Differ(before, Routes(new PathfindingSettings { GateBreakCost = settings.GateBreakCost + 1f })) > 0);
        }

        // ---- AC-8 ----

        private static void FireBonus()
        {
            GridData grid = Grid();
            VertexCastleState castle = Wall(grid, 2);
            int water = V(12, 5);
            castle.ApplyWater(Enumerable.Range(8, 9).Select(x => V(x, 5)), true);
            castle.BeginSiege();
            var root = new GameObject("Moat fire check");
            var fire = root.AddComponent<TowerFireController>();
            var walker = root.AddComponent<Walker>();
            typeof(TowerFireController).GetField("_castle", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(fire, castle);
            MethodInfo flanks = typeof(TowerFireController).GetMethod("FlanksGatehouseUnderAttack", BindingFlags.Instance | BindingFlags.NonPublic);
            bool Bonus(int tower, int attacked)
            {
                typeof(Walker).GetProperty(nameof(Walker.AttackedVertex)).GetSetMethod(true).Invoke(walker, new object[] { attacked });
                return (bool)flanks.Invoke(fire, new object[] { tower, walker });
            }
            Check("AC-8 both gatehouse towers get the bonus against an enemy at its drawbridge", Bonus(V(11, 6), water) && Bonus(V(13, 6), water));
            Check("AC-8 as they do at the gatehouse itself", Bonus(V(11, 6), V(12, 6)));
            Check("AC-8 no other tower does, and none against an enemy elsewhere", !Bonus(V(8, 6), water) && !Bonus(V(11, 6), V(8, 6)) && !Bonus(V(11, 6), -1));
            UnityEngine.Object.DestroyImmediate(root);
        }

        // ---- AC-9 ----

        private static void Saving()
        {
            GridData grid = Grid(true);
            GridIdentity board = GridIdentity.From(grid, new GridSettings(), Vector2Int.zero);
            var time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            VertexCastleState castle = Wall(grid);
            castle.ApplyWater(new[] { V(13, 5), V(12, 5), V(19, 9) }, true);
            string json = CastleSaveFile.WriteCastleJson(castle, board, "moat", time);
            Check("AC-9 the save is format 2.1 and lists the water, not the bridge", json.Contains("\"format_minor\": 1") && json.Contains("\"water\"") &&
                castle.Drawbridges.Count == 1 && !json.ToLowerInvariant().Contains("bridge"));
            CastleLoadResult Load(string text, VertexCastleState onto) =>
                CastleSaveFile.ReadCastleJson(text, SaveLoadRules.For(onto, grid.Vertices.Count, board, id => id == Block));
            VertexCastleState loaded = Castle(grid);
            CastleLoadResult result = Load(json, loaded);
            loaded.Restore(result.Snapshot);
            Check("AC-9 it loads with the same blocks, water and bridge", result.Success && result.SkippedWater == 0 && result.Message == "" &&
                Water(loaded) == Water(castle) && Blocks(loaded) == Blocks(castle) && Text(loaded) == Text(castle) && loaded.Water.Count == 3);
            loaded.Undo();
            Check("AC-9 loading is one undo step, water too", loaded.Water.Count == 0);
            loaded.Redo();
            Check("AC-9 and redo brings it back", Water(loaded) == Water(castle));

            int from = json.IndexOf(",", json.LastIndexOf("]", json.IndexOf("\"water\"", StringComparison.Ordinal), StringComparison.Ordinal), StringComparison.Ordinal);
            string old = json.Substring(0, from) + "\n}";
            old = old.Replace("\"format_minor\": 1", "\"format_minor\": 0");
            result = Load(old, loaded);
            Check("AC-9 a save from before this story loads with no water and no note", !old.Contains("water") && result.Success && result.Snapshot.Water.Count == 0 &&
                result.Snapshot.Count == castle.Blocks.Count() && result.Message == "");

            int open = json.IndexOf("[", json.IndexOf("\"water\"", StringComparison.Ordinal), StringComparison.Ordinal);
            // Valid, twice, off the board twice, under a block, under the keep, rock, border, terrace edge.
            int[] listed = { V(12, 5), V(12, 5), -1, 99999, V(11, 6), Keep, V(4, 4), V(0, 9), V(17, 9) };
            result = Load(json.Substring(0, open) + "[" + string.Join(",", listed) + "]\n}", loaded);
            Check("AC-9 invalid water points are skipped and counted (" + result.SkippedWater + ", \"" + result.Message + "\")", result.Success &&
                result.SkippedWater == 8 && result.SkippedBlocks == 0 && result.Snapshot.Water.SetEquals(new[] { V(12, 5) }) &&
                result.Message == "8 water points could not be loaded.");

            // Water where a support column stands now: the column goes in the same step, so it must not refuse the water.
            GridData flat = Grid();
            VertexCastleState columned = Castle(flat);
            columned.ApplyEdits(new[] { VertexEdit.Place(At(V(8, 8)), Block, 0), VertexEdit.Place(At(V(8, 8), 1), Block, 0) });
            for (int x = 9; columned.Columns.Count == 0 && x < 15; x++) columned.TryPlace(At(V(x, 8), 1), Block);
            int under = columned.Columns.First(c => c.Level == 0).VertexIndex;
            VertexCastleState wet = Castle(flat);
            wet.ApplyWater(new[] { under }, true);
            VertexCastleSnapshot withColumn = columned.Capture(), withWater = wet.Capture();
            columned.Restore(withWater);
            Check("AC-9 restoring water to a point where a column stands keeps the water (point " + under + ")",
                columned.IsWater(under) && columned.Columns.Count == 0);
            columned.Undo();
            Check("AC-9 undoing that brings the column back, without water", columned.IsColumn(At(under)) && !columned.IsWater(under));
            columned.Redo();
            Check("AC-9 redoing it brings the water back", columned.IsWater(under));
            wet.Restore(withColumn);
            bool stood = wet.IsColumn(At(under)) && !wet.IsWater(under);
            wet.Undo();
            Check("AC-9 the other way round: undoing a load that put a column over the water brings the water back", stood && wet.IsWater(under) && wet.Columns.Count == 0);
        }

        // ---- AC-10 (geometry and trees; the look is judged on the captures) ----

        private static void Look()
        {
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText("Assets/Data/Siege/SiegeLookData.json"));
            // The file's own number: Parse clamps it, so the parsed one is always in range.
            System.Text.RegularExpressions.Match raw = System.Text.RegularExpressions.Regex.Match(
                File.ReadAllText("Assets/Data/Siege/SiegeLookData.json"), "\"water_depth\"\\s*:\\s*([-0-9.eE+]+)");
            bool read = float.TryParse(raw.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float depth);
            Check("AC-10 water_depth in SiegeLookData.json, " + raw.Groups[1].Value + ", is below the grooves (0.05), above the plinth's base (0.3) and used as it is",
                read && depth > 0.05f && depth < 0.3f && Mathf.Approximately(depth, look.Moat.water_depth));

            GridData grid = Grid();
            VertexCastleState castle = Castle(grid);
            bool Beside(DecorTree tree) => grid.Quads[tree.Cell].Any(castle.IsWater);
            int cell = DecorRule.Compute(castle, grid, look.Decor).Trees.Select(t => t.Cell)
                .First(c => grid.Quads[c].All(p => castle.CanDig(p, out _)));
            castle.ApplyWater(new[] { grid.Quads[cell][0] }, true);
            List<DecorTree> trees = DecorRule.Compute(castle, grid, look.Decor).Trees.ToList();
            Check("AC-10 digging beside a tree removes it, and no cell that touches water has a tree (" + trees.Count + " left)",
                trees.Count > 0 && !trees.Any(Beside));

            Gaps(look.Moat);
            WallOnBank(look.Moat);
        }

        // A walled castle with its moat on the real board, walls drawn: level rays from the water at the mouth of every groove that runs
        // under a wall must meet the bank, or above it the wall, where the water ends. One that gets past has found a notch.
        private static void WallOnBank(SiegeLookSettings.MoatLook look)
        {
            var root = new GameObject("Wall on bank check");
            var renderer = root.AddComponent<GridRenderer>();
            renderer.Rebuild();
            GridData grid = renderer.Data;
            var topology = new QuadTopology(grid);
            int keep = Enumerable.Range(0, topology.VertexCount).OrderBy(v => grid.Vertices[v].sqrMagnitude).First();
            var castle = new VertexCastleState(grid, topology, new BuildSettings(), "keep", keep);
            var view = new GameObject("Walls").AddComponent<DualCastleView>();
            view.Bind(grid, castle, AssetDatabase.LoadAssetAtPath<BlockPalette>("Assets/Scripts/Building/PreviewBlockPalette.asset"),
                new BuildSettings().BlockHeight, root.transform);
            bool built = MoatDemoStage.BuildCastle(castle, Block, false, out _);
            renderer.SetWater(castle.Water, look.water_depth, look.WaterColour);
            foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>())
                if (part.sharedMesh != null && part.sharedMesh.vertexCount > 0) part.gameObject.AddComponent<MeshCollider>().sharedMesh = part.sharedMesh;
            Physics.SyncTransforms();
            const float Back = 0.15f;
            int mouths = 0, bankRays = 0, bankMissed = 0, wallRays = 0, wallMissed = 0;
            foreach (int water in castle.Water)
                foreach (int dry in topology.GetVertexNeighbors(water))
                {
                    if (!castle.Contains(At(dry))) continue;
                    mouths++;
                    Vector2 from = grid.Vertices[water], middle = (from + grid.Vertices[dry]) * 0.5f, along = (grid.Vertices[dry] - from).normalized;
                    foreach (float aside in new[] { -0.018f, 0f, 0.018f })
                        foreach (float height in new[] { -0.1f, -0.045f, -0.03f, -0.015f, -0.004f, 0.03f })
                        {
                            Vector2 start = middle - along * Back + new Vector2(-along.y, along.x) * aside;
                            bool met = Physics.Raycast(new Vector3(start.x, height, start.y), new Vector3(along.x, 0f, along.y), out RaycastHit hit, 2f) &&
                                hit.distance < Back + (height < 0f ? 0.03f : 0.08f);
                            if (height < 0f) { bankRays++; if (!met) bankMissed++; }
                            else { wallRays++; if (!met) wallMissed++; }
                        }
                }
            Check("AC-10 no notch in the bank under a wall: at " + mouths + " grooves " + bankMissed + " of " + bankRays + " rays got past the bank",
                built && mouths > 10 && bankMissed == 0);
            Check("AC-10 the walls stand on that bank's edge: " + wallMissed + " of " + wallRays + " rays just above it got past the wall", built && wallMissed == 0);
            bool logging = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false; // the view's own clean-up uses Destroy, which complains outside play mode
            typeof(DualCastleView).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            Debug.unityLogger.logEnabled = logging;
            renderer.enabled = false;
            UnityEngine.Object.DestroyImmediate(root);
        }

        // Rays up the slope at each end of every terrace edge, where a groove runs out over it: each must land on the terrace.
        private static void Seams(Mesh ground, GridData grid, QuadTopology topology)
        {
            var board = new GameObject("Seam board");
            board.AddComponent<MeshCollider>().sharedMesh = ground;
            Physics.SyncTransforms();
            int rays = 0, missed = 0;
            for (int point = 0; point < topology.VertexCount; point++)
            {
                int[] levels = topology.GetVertexQuads(point).Select(topology.GroundLevel).ToArray();
                int top = levels.Max();
                // A groove runs out only between two raised cells; a single one is a bare corner the turned rays can pass beside.
                if (topology.IsBorderVertex(point) || levels.Min() == top || levels.Count(level => level == top) < 2) continue;
                foreach (int quad in topology.GetVertexQuads(point))
                {
                    if (topology.GroundLevel(quad) != top) continue;
                    Vector2 centre = grid.Quads[quad].Aggregate(Vector2.zero, (sum, v) => sum + grid.Vertices[v]) * 0.25f;
                    Vector2 inward = (centre - grid.Vertices[point]).normalized;
                    for (int turn = -2; turn <= 2; turn++)
                        for (int down = 0; down < 5; down++)
                        {
                            Vector2 along = Quaternion.Euler(0f, 0f, turn * 15f) * inward;
                            var direction = new Vector3(along.x, -0.5f, along.y).normalized;
                            Vector2 at = grid.Vertices[point] + inward * 0.004f; // just inside, not on the edge the faces share
                            var target = new Vector3(at.x, top * grid.TerrainLevelHeight - 0.054f - 0.004f * down, at.y);
                            rays++;
                            if (!Physics.Raycast(target - direction * 0.4f, direction, 0.75f)) missed++;
                        }
                }
            }
            Check("AC-10 no hole where grooves run out over terrace edges: " + missed + " of " + rays + " rays fell through", rays > 0 && missed == 0);
            UnityEngine.Object.DestroyImmediate(board);
        }

        // Rays from every side through the banks of a moat on a real board with terrain: each must land on a face that looks back at it.
        private static void Gaps(SiegeLookSettings.MoatLook look)
        {
            var root = new GameObject("Moat gap check");
            var renderer = root.AddComponent<GridRenderer>();
            var serialized = new SerializedObject(renderer);
            serialized.FindProperty("_settings._terrainEnabled").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            renderer.Rebuild();
            GridData grid = renderer.Data;
            var topology = new QuadTopology(grid);
            // A mix of wet and dry corners in every pattern: three points of five, flat and raised alike.
            List<int> water = Enumerable.Range(0, topology.VertexCount)
                .Where(v => v % 5 < 3 && MoatRule.CheckGround(topology, v) == PlacementRefusal.None).ToList();
            int raised = water.Count(v => topology.GroundLevel(topology.GetVertexQuads(v)[0]) > 0);
            Mesh ground = root.GetComponent<MeshFilter>().sharedMesh;
            int[][] before = Enumerable.Range(0, ground.subMeshCount).Select(i => ground.GetTriangles(i)).ToArray();
            renderer.SetWater(water, look.water_depth, look.WaterColour);
            Transform moat = root.transform.Find("Moat");

            int Misses(bool withMoat, out int rays)
            {
                var board = new GameObject("Ray board");
                board.AddComponent<MeshCollider>().sharedMesh = ground;
                if (withMoat)
                    foreach (MeshFilter cell in moat.GetComponentsInChildren<MeshFilter>()) board.AddComponent<MeshCollider>().sharedMesh = cell.sharedMesh;
                Physics.SyncTransforms();
                int missed = 0;
                rays = 0;
                foreach (int point in water)
                    for (int turn = 0; turn < 12; turn++)
                        for (int reach = 0; reach < 8; reach++)
                        {
                            float angle = turn * Mathf.PI / 6f + 0.13f, level = topology.GroundLevel(topology.GetVertexQuads(point)[0]) * grid.TerrainLevelHeight;
                            Vector2 at = grid.Vertices[point] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.04f * reach + 0.011f);
                            Vector3 direction = new Vector3(Mathf.Cos(angle + turn), -0.35f - 0.2f * (reach % 4), Mathf.Sin(angle + turn)).normalized;
                            var target = new Vector3(at.x, level - look.water_depth * 0.5f, at.y);
                            rays++;
                            if (!Physics.Raycast(target - direction * 3f, direction, out RaycastHit hit, 6f) || hit.point.y < level - look.water_depth - 0.01f) missed++;
                        }
                UnityEngine.Object.DestroyImmediate(board);
                return missed;
            }
            int gaps = Misses(true, out int cast);
            Check("AC-10 no gap at the banks of " + water.Count + " water points, " + raised + " of them on terraces: " + gaps + " of " + cast + " rays fell through",
                gaps == 0 && raised > 0);
            int without = Misses(false, out _);
            Check("AC-10 the same rays do find a hole when the moat's own mesh is left out (" + without + ")", without > cast / 4);
            renderer.SetWater(new int[0], look.water_depth, look.WaterColour);
            Check("AC-10 filling everything in gives back exactly the ground before", moat.childCount == 0 &&
                Enumerable.Range(0, ground.subMeshCount).All(i => before[i].SequenceEqual(ground.GetTriangles(i))));
            Seams(ground, grid, topology);
            renderer.enabled = false;
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
