using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Siege
{
    /// <summary>
    /// Story 075: wave formations and attack sides (<see cref="WaveFormation"/>, <see cref="WaveSet"/>, <see cref="WaveSpawner"/>,
    /// <see cref="BoardSides"/>, <see cref="EnemyPathfinder"/>, <see cref="EnemyPathTracker"/>).
    /// </summary>
    public class WaveFormationTests
    {
        // ---- fixtures: a complete wave data file built in the test, no file read ----

        private const string UnitKeys =
            "\"speed\": 1, \"body_scale\": 0.1, \"health\": 10, \"armour\": 0, \"damage\": 1, \"attack_interval\": 1, " +
            "\"attack_range\": 0.3, \"strikes\": \"any\", \"distraction_threshold\": 1, \"distraction_variation\": 0, \"group_size\": 1"; // group_size: story 074

        private static string Units() =>
            "\"units\": { " + string.Join(", ", UnitRoster.TypeNames.Select(type => $"\"{type}\": {{ {UnitKeys}" + (type switch
            {
                "ram" => ", \"gate_multiplier\": 1, \"idle_give_up_seconds\": 0",
                "sapper" => ", \"blast_keep_damage\": 1",
                "climber" => ", \"climb_time_per_level\": 1",
                "archer" => ", \"attack\": \"ranged\"",
                _ => ""
            }) + " }")) + " }";

        // A file with the given waves and, when not null, the top-level formation_window text.
        private static string File(string waves, string window = "1.5") =>
            "{ " + Units() + ", \"armour_min_damage\": 1, " + UnitRosterTests.Distraction + ", " + (window != null ? $"\"formation_window\": {window}, " : "") +
            "\"waves\": [ " + waves + " ] }";

        private static string Wave(string formation) =>
            "{ \"mix\": [ { \"type\": \"walker\", \"count\": 7 } ], \"spawn_rate\": 1" + (formation != null ? ", \"formation\": " + formation : "") + " }";

        private static void AssertRefused(string json, string keyPart)
        {
            var refused = Assert.Throws<FormatException>(() => WaveSet.Parse(json));
            StringAssert.Contains(keyPart, refused.Message);
        }

        // ---- AC-1, AC-5: data ----

        [Test]
        public void AbsentFormation_IsOneColumnFromAnySide()
        {
            WaveDefinition wave = WaveSet.Parse(File(Wave(null), window: null)).Waves.Single();

            Assert.AreSame(WaveFormation.Column, wave.Formation);
            Assert.IsTrue(wave.Formation.IsColumn);
            Assert.AreEqual(BoardSides.Any, wave.Formation.Groups.Single().Side);
        }

        [Test]
        public void OldConstructor_IsOneColumn()
        {
            var wave = new WaveDefinition(new[] { new WaveGroup("walker", 3) }, 1f);

            Assert.AreSame(WaveFormation.Column, wave.Formation);
        }

        [Test]
        public void ThreeGroups_SidesAndWindowAreRead()
        {
            WaveSet set = WaveSet.Parse(File(Wave("[ { \"side\": 0 }, { \"side\": \"any\" }, { \"side\": 5 } ]"), "2.5"));
            WaveFormation formation = set.Waves.Single().Formation;

            CollectionAssert.AreEqual(new[] { 0, BoardSides.Any, 5 }, formation.Groups.Select(g => g.Side).ToArray());
            Assert.AreEqual(2.5f, formation.Window);
            Assert.AreEqual(2.5f, set.FormationWindow);
        }

        [Test]
        public void OneGroupWithoutWindow_IsAccepted()
        {
            WaveFormation formation = WaveSet.Parse(File(Wave("[ { \"side\": 3 } ]"), window: null)).Waves.Single().Formation;

            Assert.AreEqual(3, formation.Groups.Single().Side);
            Assert.AreEqual(0f, formation.Window);
        }

        [Test]
        public void SideOutOfRange_IsRefusedNamingTheKey()
        {
            AssertRefused(File(Wave("[ { \"side\": 1 }, { \"side\": 6 } ]")), "waves[0].formation[1].side \"6\" is not a side");
            AssertRefused(File(Wave("[ { \"side\": -1 } ]")), "waves[0].formation[0].side");
        }

        [Test]
        public void SideNeitherNumberNorAny_IsRefusedNamingTheKey()
        {
            AssertRefused(File(Wave("[ { \"side\": \"left\" } ]")), "waves[0].formation[0].side \"left\"");
        }

        [Test]
        public void MissingSide_IsRefusedNamingTheKey()
        {
            AssertRefused(File(Wave("[ { \"side\": 1 }, { } ]")), "waves[0].formation[1].side is missing");
        }

        [Test]
        public void EmptyFormation_IsRefusedNamingTheKey()
        {
            AssertRefused(File(Wave(null) + ", " + Wave("[ ]")), "formation");
        }

        [Test]
        public void SeveralGroupsWithoutWindow_IsRefusedNamingIt()
        {
            AssertRefused(File(Wave("[ { \"side\": 1 }, { \"side\": 2 } ]"), window: null), "formation_window is missing");
        }

        [Test]
        public void NegativeWindow_IsRefusedNamingIt()
        {
            AssertRefused(File(Wave(null), "-1"), "formation_window is below 0");
        }

        // ---- the split ----

        [Test]
        public void Split_SevenInThreeGroups_RemainderToTheFirst()
        {
            WaveFormation formation = WaveFormation.FromSides(new[] { 0, 2, 4 }, 1.5f);

            CollectionAssert.AreEqual(new[] { 3, 2, 2 }, Enumerable.Range(0, 3).Select(g => formation.ShareOf(7, g)).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 0, 0 }, Enumerable.Range(0, 3).Select(g => formation.ShareOf(1, g)).ToArray());
        }

        [Test]
        public void Split_MixedWave_EachGroupSpawnsItsSharesInMixOrder()
        {
            var wave = new WaveDefinition(new[] { new WaveGroup("runner", 4), new WaveGroup("brute", 2) }, 1f,
                WaveFormation.FromSides(new[] { 0, 2, 4 }, 1.5f));

            CollectionAssert.AreEqual(new[] { "runner", "runner", "brute" }, Enumerable.Range(0, wave.CountOf(0)).Select(i => wave.GroupTypeAt(0, i)).ToArray());
            CollectionAssert.AreEqual(new[] { "runner", "brute" }, Enumerable.Range(0, wave.CountOf(1)).Select(i => wave.GroupTypeAt(1, i)).ToArray());
            CollectionAssert.AreEqual(new[] { "runner" }, Enumerable.Range(0, wave.CountOf(2)).Select(i => wave.GroupTypeAt(2, i)).ToArray());
        }

        [Test]
        public void StartTimes_SpreadOverTheWindow()
        {
            WaveFormation formation = WaveFormation.FromSides(new[] { 0, 2, 4 }, 1.5f);

            CollectionAssert.AreEqual(new[] { 0f, 0.5f, 1f }, Enumerable.Range(0, 3).Select(formation.StartTime).ToArray());
        }

        // ---- AC-2: a three-group wave spawns its groups at once, each from its side ----

        [Test]
        public void ThreeGroupWave_GroupsStartWithinTheWindowAndSpawnIndependently()
        {
            LogAssert.ignoreFailingMessages = true; // WalkerVisual's Destroy in edit mode: not this story's subject
            var parent = new GameObject("WaveFormationTests");
            try
            {
                var paths = new Dictionary<int, EnemyPath>();
                WaveSpawner spawner = Spawner(parent, side => paths.TryGetValue(side, out EnemyPath p) ? p : paths[side] = TwoStepPath());
                // 9 walkers, 1.5 a second over three groups: each group spawns every 2 s; starts at 0, 0.5 and 1 s.
                spawner.StartWave(new WaveDefinition(new[] { new WaveGroup("walker", 9) }, 1.5f, WaveFormation.FromSides(new[] { 0, 2, 4 }, 1.5f)));

                spawner.Tick(0f);
                AssertSpawned(spawner, 1, 0, 0, "at 0 s");
                spawner.Tick(0.25f);
                AssertSpawned(spawner, 1, 0, 0, "at 0.25 s");
                spawner.Tick(0.25f);
                AssertSpawned(spawner, 1, 1, 0, "at 0.5 s: group 1 starts while group 0 has 2 still to spawn");
                spawner.Tick(0.5f);
                AssertSpawned(spawner, 1, 1, 1, "at 1 s: every group started within the 1.5 s window");
                spawner.Tick(1f);
                AssertSpawned(spawner, 2, 1, 1, "at 2 s");
                spawner.Tick(2.75f);
                AssertSpawned(spawner, 3, 3, 2, "at 4.75 s");
                Assert.AreEqual(1, spawner.Unspawned);
                spawner.Tick(0.25f);
                AssertSpawned(spawner, 3, 3, 3, "at 5 s");
                Assert.AreEqual(0, spawner.Unspawned, "the whole wave is out by 5 s; one column at 1.5 a second takes 5.33 s");
                Assert.IsFalse(spawner.IsWaveOver, "walkers are still on the field");
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }

        [Test]
        public void ThreeGroupWave_EachWalkerTakesTheRouteOfItsSide()
        {
            LogAssert.ignoreFailingMessages = true;
            var parent = new GameObject("WaveFormationTests");
            try
            {
                var asked = new List<int>();
                WaveSpawner spawner = Spawner(parent, side => { asked.Add(side); return TwoStepPath(); });
                spawner.StartWave(new WaveDefinition(new[] { new WaveGroup("walker", 3) }, 0f, WaveFormation.FromSides(new[] { 1, 3, 5 }, 0f)));

                spawner.Tick(0f);

                CollectionAssert.AreEqual(new[] { 1, 3, 5 }, asked);
                CollectionAssert.AreEqual(new[] { 1, 3, 5 }, spawner.Alive.Select(spawner.SideOf).ToArray());
                var repathed = new List<int>();
                spawner.Repath((stats, side) => { repathed.Add(side); return TwoStepPath(); });
                CollectionAssert.AreEqual(new[] { 1, 3, 5 }, repathed);
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }

        // ---- AC-1, AC-5: a column spawns as before story 075 ----

        [Test]
        public void ColumnWave_SpawnsInTheSameOrderAndFramesAsBefore()
        {
            LogAssert.ignoreFailingMessages = true;
            var parent = new GameObject("WaveFormationTests");
            try
            {
                var wave = new WaveDefinition(new[] { new WaveGroup("runner", 3), new WaveGroup("walker", 4), new WaveGroup("brute", 2) }, 1.3f);
                WaveSpawner spawner = Spawner(parent, side => TwoStepPath());
                spawner.StartWave(wave);
                // The spawner before story 075: one timer from 0, a unit whenever it is at or above 0, then one interval back.
                float timer = 0f, interval = 1f / wave.SpawnRate;
                int expected = 0;
                for (int frame = 0; frame < 500; frame++)
                {
                    timer += 0.02f;
                    while (expected < wave.EnemyCount && timer >= 0f) { expected++; timer -= interval; }
                    spawner.Tick(0.02f);
                    Assert.AreEqual(expected, spawner.Alive.Count, $"frame {frame}");
                }
                CollectionAssert.AreEqual(Enumerable.Range(0, wave.EnemyCount).Select(wave.TypeAt).ToArray(),
                    spawner.Alive.Select(w => w.Stats.Type).ToArray());
                Assert.IsTrue(spawner.Alive.All(w => spawner.SideOf(w) == BoardSides.Any));
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }

        // ---- the sides of the board ----

        [Test]
        public void BoardSides_SixSidesPartitionTheBorder()
        {
            (GridData grid, QuadTopology topology) = Board();
            var sides = new BoardSides(grid, topology);

            var all = new HashSet<int>();
            for (int side = 0; side < BoardSides.Count; side++)
            {
                Assert.IsNotEmpty(sides.PointsOf(side), $"side {side}");
                foreach (int point in sides.PointsOf(side))
                {
                    Assert.IsTrue(all.Add(point), $"point {point} is on two sides");
                    Assert.AreEqual(side, sides.SideOf(point));
                }
            }
            for (int v = 0; v < topology.VertexCount; v++)
                Assert.AreEqual(topology.IsBorderVertex(v), all.Contains(v), $"point {v}");
            Assert.AreEqual(BoardSides.Any, sides.SideOf(InteriorPoint(topology)));
        }

        [Test]
        public void BoardSides_EachSideIsOneContiguousRunOfTheBorder()
        {
            (GridData grid, QuadTopology topology) = Board();
            var sides = new BoardSides(grid, topology);

            for (int side = 0; side < BoardSides.Count; side++)
            {
                var points = new HashSet<int>(sides.PointsOf(side));
                var reached = new HashSet<int> { points.First() };
                var frontier = new Queue<int>(reached);
                while (frontier.Count > 0)
                    foreach (int next in topology.GetVertexNeighbors(frontier.Dequeue()))
                        if (points.Contains(next) && reached.Add(next)) frontier.Enqueue(next);
                Assert.AreEqual(points.Count, reached.Count, $"side {side} is in more than one piece");
            }
        }

        [Test]
        public void BoardSides_EachSideIsOneStraightEdgeOfTheOutline()
        {
            (GridData grid, QuadTopology topology) = Board();
            var sides = new BoardSides(grid, topology);

            // Each side's points lie along one line facing 30 + 60k degrees; the sectors turned by 30 degrees would each hold a corner.
            float worstAligned = 0f, bestTurned = float.MaxValue;
            for (int side = 0; side < BoardSides.Count; side++)
            {
                worstAligned = Mathf.Max(worstAligned, Spread(sides.PointsOf(side), grid, sides.Centre, 30f + 60f * side));
                var turned = new List<int>();
                for (int v = 0; v < topology.VertexCount; v++)
                {
                    if (!topology.IsBorderVertex(v)) continue;
                    Vector2 offset = grid.Vertices[v] - sides.Centre;
                    float degrees = (Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg + 30f + 360f) % 360f;
                    if (Mathf.FloorToInt(degrees / 60f) == side) turned.Add(v);
                }
                bestTurned = Mathf.Min(bestTurned, Spread(turned, grid, sides.Centre, 60f * side));
            }
            Assert.Less(worstAligned, 1f, "each side's points are within one hex spacing of a straight edge");
            Assert.Less(worstAligned, bestTurned, "the sector boundaries sit on the outline's corners");
        }

        // ---- routes from one side ----

        [Test]
        public void FindPath_FromASide_StartsOnThatSide()
        {
            VertexCastleState castle = Castle(out BoardSides sides);

            for (int side = 0; side < BoardSides.Count; side++)
            {
                EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings(), sides.PointsOf(side), null, null);
                Assert.AreEqual(side, sides.SideOf(path.Steps[0].VertexIndex), $"side {side}");
                Assert.AreEqual(castle.KeepVertex.VertexIndex, path.Steps[path.Steps.Count - 1].VertexIndex);
            }
        }

        [Test]
        public void FindPath_FromEveryBorderPoint_IsTheAnySideRoute()
        {
            VertexCastleState castle = Castle(out BoardSides sides);
            var settings = new PathfindingSettings();
            var border = Enumerable.Range(0, castle.Topology.VertexCount).Where(castle.Topology.IsBorderVertex).ToArray();

            EnemyPath any = EnemyPathfinder.FindPath(castle, settings);
            EnemyPath seeded = EnemyPathfinder.FindPath(castle, settings, border, null, null);

            Assert.IsTrue(SiegeDirector.SameRoute(any, seeded));
            Assert.AreEqual(any.TotalCost, seeded.TotalCost);
        }

        [Test]
        public void Tracker_SideRoutes_CachedUntilTheCastleChanges()
        {
            VertexCastleState castle = Castle(out BoardSides sides);
            using var tracker = new EnemyPathTracker(castle, new PathfindingSettings(), sides);

            Assert.AreSame(tracker.Current, tracker.CurrentFrom(BoardSides.Any));
            EnemyPath fromTwo = tracker.CurrentFrom(2);
            Assert.AreSame(fromTwo, tracker.CurrentFrom(2));
            Assert.AreEqual(2, sides.SideOf(fromTwo.Steps[0].VertexIndex));
            Assert.AreEqual(2, sides.SideOf(tracker.GatesAndWallsFrom(2).Steps[0].VertexIndex));
            Assert.AreEqual(2, sides.SideOf(tracker.ClimbingFrom(2, new ClimbRule(3, 1f)).Steps[0].VertexIndex));

            Assert.IsTrue(castle.TryPlace(new VertexAddress(fromTwo.Steps[fromTwo.Steps.Count / 2].VertexIndex, 0), "wall"));

            Assert.AreNotSame(fromTwo, tracker.CurrentFrom(2));
        }

        // ---- AC-3: sides from outside ----

        [Test]
        public void AttackSides_OutOfRange_RefusedNamingTheSide()
        {
            VertexCastleState castle = Castle(out BoardSides sides);
            Func<int, EnemyPath> route = side => EnemyPathfinder.FindPath(castle, new PathfindingSettings(), sides.PointsOf(side), null, null);

            Assert.IsFalse(sides.TryValidate(new[] { 1, 6 }, castle, route, out string reason));
            StringAssert.Contains("Side 6", reason);
            Assert.IsFalse(sides.TryValidate(new[] { -1 }, castle, route, out reason));
            StringAssert.Contains("Side -1", reason);
        }

        [Test]
        public void AttackSides_Duplicate_RefusedNamingTheSide()
        {
            VertexCastleState castle = Castle(out BoardSides sides);
            Func<int, EnemyPath> route = side => EnemyPathfinder.FindPath(castle, new PathfindingSettings(), sides.PointsOf(side), null, null);

            Assert.IsFalse(sides.TryValidate(new[] { 2, 4, 2 }, castle, route, out string reason));
            StringAssert.Contains("Side 2 is chosen twice", reason);
        }

        [Test]
        public void AttackSides_ThreeOpenSides_Accepted()
        {
            VertexCastleState castle = Castle(out BoardSides sides);
            Func<int, EnemyPath> route = side => EnemyPathfinder.FindPath(castle, new PathfindingSettings(), sides.PointsOf(side), null, null);

            Assert.IsTrue(sides.TryValidate(new[] { 0, 2, 4 }, castle, route, out string reason));
            Assert.IsNull(reason);
        }

        [Test]
        public void AttackSides_SideCutOffByWater_RefusedWithTheReason()
        {
            VertexCastleState castle = Castle(out BoardSides sides);
            Func<int, EnemyPath> route = side => EnemyPathfinder.FindPath(castle, new PathfindingSettings(), sides.PointsOf(side), null, null);
            // A moat all round the keep, two grid steps out.
            castle.ApplyWater(PointsAtDistance(castle, 2), true);
            Assume.That(EnemyPathfinder.IsCutOffByWater(castle, EnemyPathfinder.FindPath(castle, new PathfindingSettings())), "the moat closes the keep off");

            Assert.IsFalse(sides.IsReachable(castle, 3, route, out string reason));
            StringAssert.Contains("Side 3 is cut off by water", reason);
        }

        // ---- helpers ----

        private static WaveSpawner Spawner(GameObject parent, Func<int, EnemyPath> pathFrom)
        {
            var roster = new UnitRoster(new[] { Stats("walker"), Stats("runner"), Stats("brute") });
            SiegeLookSettings.WalkerLook look = JsonUtility.FromJson<SiegeLookSettings.WalkerLook>(
                "{ \"lean_degrees\": 12, \"spike_height_fraction\": 0.4, \"body_width_ratio\": 0.6, \"body_length_ratio\": 0.6, " +
                "\"spike_base_ratio\": 0.5, \"waddle_roll_degrees\": 6, \"waddle_steps_per_second\": 3, \"hit_duration\": 0.15, " +
                "\"hit_squash\": 0.2, \"hit_recoil\": 0.05, \"fall_duration\": 0.4, \"fallen_clear_delay\": 0.5 }");
            return new WaveSpawner(roster, look, null, parent.transform, SquareGrid(), (stats, side) => pathFrom(side), (v, d, f) => { });
        }

        private static UnitStats Stats(string type) =>
            new UnitStats(type, 1f, 0.1f, 10f, 0f, 5f, 1f, 0.35f, UnitStrikes.Any, 1f, 0.2f, 1f);

        private static EnemyPath TwoStepPath() =>
            new EnemyPath(new[] { new PathStep(0, PathCellKind.Open, 0), new PathStep(1, PathCellKind.Open, 0) }, 1f);

        private static void AssertSpawned(WaveSpawner spawner, int side0, int side2, int side4, string when)
        {
            int[] counts = new[] { 0, 2, 4 }.Select(side => spawner.Alive.Count(w => spawner.SideOf(w) == side)).ToArray();
            CollectionAssert.AreEqual(new[] { side0, side2, side4 }, counts, when + " (units from sides 0, 2, 4)");
        }

        // The game's board: the default hex patch at the origin, flat.
        private static (GridData, QuadTopology) Board()
        {
            GridData grid = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            return (grid, new QuadTopology(grid));
        }

        private static VertexCastleState Castle(out BoardSides sides)
        {
            (GridData grid, QuadTopology topology) = Board();
            sides = new BoardSides(grid, topology);
            int keep = Enumerable.Range(0, grid.Vertices.Count).OrderBy(v => grid.Vertices[v].sqrMagnitude).First();
            return new VertexCastleState(grid, topology, new BuildSettings(), "keep", keep);
        }

        private static int InteriorPoint(QuadTopology topology) =>
            Enumerable.Range(0, topology.VertexCount).First(v => !topology.IsBorderVertex(v) &&
                topology.GetVertexNeighbors(v).All(n => !topology.IsBorderVertex(n)) && v != 0);

        private static IEnumerable<int> PointsAtDistance(VertexCastleState castle, int steps)
        {
            int keep = castle.KeepVertex.VertexIndex;
            var distance = new Dictionary<int, int> { { keep, 0 } };
            var frontier = new Queue<int>();
            frontier.Enqueue(keep);
            while (frontier.Count > 0)
            {
                int vertex = frontier.Dequeue();
                foreach (int next in castle.Topology.GetVertexNeighbors(vertex))
                {
                    if (distance.ContainsKey(next)) continue;
                    distance[next] = distance[vertex] + 1;
                    frontier.Enqueue(next);
                }
            }
            return distance.Where(pair => pair.Value == steps).Select(pair => pair.Key).ToArray();
        }

        // How far apart, along the direction `degrees`, the points lie.
        private static float Spread(IReadOnlyList<int> points, GridData grid, Vector2 centre, float degrees)
        {
            var normal = new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
            float[] along = points.Select(p => Vector2.Dot(grid.Vertices[p] - centre, normal)).ToArray();
            return along.Max() - along.Min();
        }

        private static GridData SquareGrid()
        {
            const int size = 3;
            var vertices = new Vector2[(size + 1) * (size + 1)];
            for (int y = 0; y <= size; y++)
                for (int x = 0; x <= size; x++)
                    vertices[y * (size + 1) + x] = new Vector2(x, y);
            var quads = new int[size * size][];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int v = y * (size + 1) + x;
                    quads[y * size + x] = new[] { v, v + 1, v + size + 2, v + size + 1 };
                }
            return (GridData)typeof(GridData).GetConstructor(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, new[] { typeof(Vector2[]), typeof(int[][]) }, null).Invoke(new object[] { vertices, quads });
        }
    }
}
