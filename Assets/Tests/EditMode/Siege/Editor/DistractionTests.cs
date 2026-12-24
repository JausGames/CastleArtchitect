using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// Story 074: the distraction score (<see cref="DistractionScore"/>), the field that drives it (<see cref="DistractionField"/>), the
    /// pathfinder's goal overload and the new keys of <c>WaveData.json</c>. How raids play on a castle is the run of
    /// <c>--distraction-check</c> (<c>production/qa/evidence/story-074-distraction-score/</c>).
    /// </summary>
    public class DistractionTests
    {
        private const float Tick = 0.02f; // the check stages' fixed frame time

        // The balance review's starting values, but a near radius and call radius that reach one diagonal of the unit test grid (1.41).
        private static DistractionSettings Settings(float giveUp = 40f) =>
            new DistractionSettings(1.5f, 1.0f, 1.5f, 0.3f, 0.3f, 1.0f, 0.15f, 6f, giveUp, 1.5f, 1.0f, 0.5f);

        private static UnitStats Unit(string type = "runner", float threshold = 1f, float variation = 0f, int groupSize = 3,
            UnitStrikes strikes = UnitStrikes.Any) =>
            new UnitStats(type, 1f, 0.1f, 10f, 0f, 5f, 1f, 0.35f, strikes, threshold, variation, 1f, groupSize: groupSize);

        // ---- score, fade, threshold ----

        [Test]
        public void Score_GrowsWithNearTime_ByTheKindsWeight_AndByEachHit()
        {
            DistractionSettings settings = Settings();
            var score = new DistractionScore(10f);
            Vector2[] points = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(5f, 0f) };
            int[] buildings = { 1, 2 };
            PathCellKind[] kinds = { PathCellKind.House, PathCellKind.House };

            for (int i = 0; i < 50; i++)
                DistractionField.ScoreNear(settings, score, Unit(), points[0], -1, buildings, kinds, points, Tick);

            Assert.AreEqual(1.5f, score.ScoreOf(1), 1e-4f, "one second near a house at 1.5 a second");
            Assert.AreEqual(0f, score.ScoreOf(2), "a house out of the near radius gains nothing");
            score.Add(1, settings.HitWeight);
            Assert.AreEqual(2.5f, score.ScoreOf(1), 1e-4f, "a hit adds hit_weight");
        }

        [Test]
        public void ScoreNear_SkipsTheBlockItStrikes_AndKindsItMayNotStrike()
        {
            DistractionSettings settings = Settings();
            Vector2[] points = { Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 1f) };
            int[] buildings = { 1, 2 };
            PathCellKind[] kinds = { PathCellKind.House, PathCellKind.Wall };
            var ram = new DistractionScore(1f);

            DistractionField.ScoreNear(settings, ram, Unit("ram", strikes: UnitStrikes.GatesWalls), points[0], 2, buildings, kinds, points, 1f);

            Assert.AreEqual(0f, ram.ScoreOf(1), "a ram never counts a house");
            Assert.AreEqual(0f, ram.ScoreOf(2), "nor the wall it strikes right now");
        }

        [Test]
        public void Fade_HalvesAScore_InLn2OverFadeSeconds()
        {
            const float Fade = 0.15f;
            var score = new DistractionScore(10f);
            score.Add(3, 2f);
            int ticks = Mathf.RoundToInt(Mathf.Log(2f) / Fade / Tick);
            for (int i = 0; i < ticks; i++) score.Tick(Tick, Fade);
            Assert.AreEqual(1f, score.ScoreOf(3), 0.01f);
        }

        [Test]
        public void Fade_DropsATinyScore()
        {
            var score = new DistractionScore(10f);
            score.Add(3, 0.002f);
            score.Tick(10f, 0.15f);
            Assert.AreEqual(0, score.Count);
        }

        [Test]
        public void Threshold_IsWithinTheVariation_AndTheSameForTheSameSeed()
        {
            var first = new System.Random(7);
            var second = new System.Random(7);
            for (int i = 0; i < 200; i++)
            {
                float a = DistractionScore.DrawThreshold(1.5f, 0.2f, first);
                float b = DistractionScore.DrawThreshold(1.5f, 0.2f, second);
                Assert.AreEqual(a, b, "same seed, same draw");
                Assert.GreaterOrEqual(a, 1.5f * 0.8f - 1e-5f);
                Assert.LessOrEqual(a, 1.5f * 1.2f + 1e-5f);
            }
        }

        [Test]
        public void Threshold_Zero_NeverScoresNorTips_ButTakesItsNumber()
        {
            var stream = new System.Random(3);
            var copy = new System.Random(3);
            Assert.AreEqual(0f, DistractionScore.DrawThreshold(0f, 0.2f, stream));
            copy.NextDouble();
            Assert.AreEqual(copy.NextDouble(), stream.NextDouble(), "a ram takes a number too, so spawn order fixes every draw");

            var ram = new DistractionScore(0f);
            ram.Add(1, 100f);
            Assert.AreEqual(0, ram.Count);
            Assert.AreEqual(-1, ram.Tip());
        }

        [Test]
        public void Tip_PicksTheHighestScore_TiesToTheLowestVertex()
        {
            var score = new DistractionScore(1f);
            score.Add(9, 1.2f);
            score.Add(4, 1.2f);
            score.Add(6, 0.5f);
            Assert.AreEqual(4, score.Tip(), "a tie goes to the lowest grid point");
            score.Add(9, 0.1f);
            Assert.AreEqual(9, score.Tip());
            score.Clear(9);
            score.Clear(4);
            Assert.AreEqual(-1, score.Tip(), "0.5 is below the threshold");
        }

        [Test]
        public void Cooldown_BlocksScoringAndTipping_UntilItIsOver()
        {
            var score = new DistractionScore(1f);
            score.Add(2, 5f);
            score.Reset(6f);
            Assert.AreEqual(0, score.Count, "a reset clears every score");
            score.Add(2, 5f);
            Assert.AreEqual(-1, score.Tip());
            Assert.AreEqual(0, score.Count, "nothing is added during the cooldown");
            const float step = 0.5f; // exact in binary, so twelve steps make exactly 6 s (0.02 s steps drift by a rounding error)
            int ticks = Mathf.RoundToInt(6f / step);
            for (int i = 0; i < ticks - 1; i++) score.Tick(step, 0.15f);
            Assert.IsTrue(score.InCooldown, "one tick short of 6 s");
            score.Tick(step, 0.15f);
            Assert.IsFalse(score.InCooldown);
            score.Add(2, 5f);
            Assert.AreEqual(2, score.Tip());
        }

        [Test]
        public void Raid_BlocksScoring_UntilReset()
        {
            var score = new DistractionScore(1f);
            score.BeginRaid(5, 1);
            score.Add(2, 5f);
            Assert.AreEqual(0f, score.ScoreOf(2));
            Assert.AreEqual(-1, score.Tip());
            Assert.AreEqual(1, score.ChainDepth);
        }

        // ---- call, give-up, kinds ----

        [Test]
        public void CallPoints_TheNearestGainsMost_AndEachChainStepByTheFactor()
        {
            DistractionSettings settings = Settings();
            Assert.AreEqual(1f, DistractionField.CallPoints(settings, 0f, 0), 1e-5f);
            Assert.Greater(DistractionField.CallPoints(settings, 0.3f, 0), DistractionField.CallPoints(settings, 0.9f, 0));
            Assert.AreEqual(0.5f, DistractionField.CallPoints(settings, 0.75f, 0), 1e-5f, "half way out: half the points");
            Assert.AreEqual(0f, DistractionField.CallPoints(settings, 1.5f, 0), "none at the radius");
            Assert.AreEqual(0.5f, DistractionField.CallPoints(settings, 0f, 1), 1e-5f, "a joiner calls at the chain factor");
            Assert.AreEqual(0.25f, DistractionField.CallPoints(settings, 0f, 2), 1e-5f);
        }

        [Test]
        public void ApproachCost_LeavesOutTheBlockInFrontOfTheTarget_ButCountsAWallFurtherOut()
        {
            Func<PathCellKind, float> cost = kind => kind == PathCellKind.Wall ? 50f : 1f;
            var shell = new EnemyPath(new[] { Step(0, PathCellKind.Open), Step(1, PathCellKind.Wall), Step(2, PathCellKind.House) }, 51f);
            var behindWall = new EnemyPath(new[] { Step(0, PathCellKind.Open), Step(1, PathCellKind.Wall), Step(2, PathCellKind.Open),
                Step(3, PathCellKind.Wall), Step(4, PathCellKind.House) }, 102f);

            Assert.AreEqual(1f, DistractionField.ApproachCost(shell, cost), 1e-4f);
            Assert.AreEqual(52f, DistractionField.ApproachCost(behindWall, cost), 1e-4f);
            Assert.Greater(DistractionField.ApproachCost(behindWall, cost), Settings().GiveUpPathCost, "a house behind a wall is given up");
            Assert.IsTrue(float.IsPositiveInfinity(DistractionField.ApproachCost(null, cost)));
        }

        [Test]
        public void Kinds_AColumnIsAWall_AGatehouseAndDrawbridgeAGate_TheKeepNothing()
        {
            Assert.AreEqual(DistractionKind.Wall, DistractionSettings.KindOf(PathCellKind.Column));
            Assert.AreEqual(DistractionKind.Gate, DistractionSettings.KindOf(PathCellKind.Gatehouse));
            Assert.AreEqual(DistractionKind.Gate, DistractionSettings.KindOf(PathCellKind.Drawbridge));
            Assert.AreEqual(DistractionKind.None, DistractionSettings.KindOf(PathCellKind.Keep));
            Assert.AreEqual(DistractionKind.None, DistractionSettings.KindOf(PathCellKind.Open));
            Assert.AreEqual(0.3f, Settings().NearWeightOf(PathCellKind.Drawbridge));
        }

        // ---- the field, with real units on a test grid ----

        [Test]
        public void Field_ARaidDrawsItsGroupOnly_ThenReturnsWhenTheTargetBreaks()
        {
            LogAssert.ignoreFailingMessages = true; // edit mode reports the visual's collider Destroy as an error: not this story's subject
            using (var scene = new FieldScene(Unit(groupSize: 3), 4, raidCost: 2f))
            {
                for (int i = 0; i < 100; i++) scene.Field.Tick(Tick);

                Assert.AreEqual(3, scene.Units.Count(u => u.IsRaiding), "group_size 3: the fourth runner stays on its route");
                CollectionAssert.AreEqual(new[] { 0, 1, 1 }, scene.Diverts.Select(d => d.Depth).ToArray(), "one tipped, it called two");
                Assert.IsTrue(scene.Units.All(u => !u.IsRaiding || u.RaidTarget == FieldScene.House));

                scene.Castle.Destroy();
                scene.Field.Tick(Tick);

                Assert.AreEqual(0, scene.Units.Count(u => u.IsRaiding));
                Assert.AreEqual(3, scene.Returns.Count(r => !r.GaveUp), "the target broke: they return");
                Assert.IsTrue(scene.Units.Where(u => scene.Returns.Any(r => r.Unit == u)).All(u => u.Distraction.InCooldown));
            }
        }

        [Test]
        public void Field_ATargetTooDearToReach_IsGivenUp_AndNoDivertDuringTheCooldown()
        {
            LogAssert.ignoreFailingMessages = true;
            using (var scene = new FieldScene(Unit(groupSize: 3), 2, raidCost: 100f))
            {
                for (int i = 0; i < 100; i++) scene.Field.Tick(Tick);

                Assert.AreEqual(0, scene.Diverts.Count);
                Assert.AreEqual(2, scene.Returns.Count(r => r.GaveUp), "both gave up once, then cooled down");
                Assert.IsTrue(scene.Units.All(u => u.Distraction.InCooldown && !u.IsRaiding));
            }
        }

        [Test]
        public void Field_ATowersHit_AddsHitWeightTowardThatTower()
        {
            LogAssert.ignoreFailingMessages = true;
            using (var scene = new FieldScene(Unit(threshold: 10f), 1, raidCost: 2f, building: FieldScene.FarTower, kind: PathCellKind.Tower))
            {
                scene.Field.Tick(Tick); // adopts the unit and collects the buildings; the tower is out of the near radius
                Walker unit = scene.Units[0];
                unit.TakeDamage(1f, FieldScene.FarTower);
                unit.TakeDamage(1f, FieldScene.FarTower);
                unit.TakeDamage(1f, -1);
                Assert.AreEqual(2f, unit.Distraction.ScoreOf(FieldScene.FarTower), 1e-5f);
            }
        }

        [Test]
        public void Field_SameSeed_SameThresholds()
        {
            LogAssert.ignoreFailingMessages = true;
            float[] first, second;
            using (var scene = new FieldScene(Unit(variation: 0.2f), 5, raidCost: 2f)) { scene.Field.Tick(Tick); first = scene.Units.Select(u => u.Distraction.Threshold).ToArray(); }
            using (var scene = new FieldScene(Unit(variation: 0.2f), 5, raidCost: 2f)) { scene.Field.Tick(Tick); second = scene.Units.Select(u => u.Distraction.Threshold).ToArray(); }
            CollectionAssert.AreEqual(first, second);
            Assert.Greater(first.Distinct().Count(), 1, "each unit draws its own");
        }

        // ---- the pathfinder's goal ----

        private const int Size = 9, KeepXY = 5;
        private static int Vertex(int x, int y) => y * (Size + 1) + x;

        [Test]
        public void GoalPath_EndsAtTheGoalAtNoCost_StrikesIt_AndNeverCrossesTheKeep()
        {
            VertexCastleState castle = OpenBoard();
            int tower = Vertex(KeepXY, 8);
            Assert.IsTrue(castle.TryPlace(new VertexAddress(tower, 0), "wall"));
            Assert.AreEqual(CellShape.Tower, castle.Classify(new VertexAddress(tower, 0)));
            var settings = new PathfindingSettings();

            EnemyPath path = EnemyPathfinder.FindPath(castle, settings, Vertex(KeepXY, 2), null, null, tower);

            Assert.AreEqual(tower, path.Steps.Last().VertexIndex);
            Assert.AreEqual(PathCellKind.Tower, path.Steps.Last().Kind);
            Assert.IsTrue(path.Steps.Last().MustBreak, "the walker stops at range and strikes it");
            Assert.IsFalse(path.Steps.Any(s => s.VertexIndex == castle.KeepVertex.VertexIndex), "the keep is no way through");
            Assert.AreEqual((path.Steps.Count - 1) * settings.OpenCost, path.TotalCost, 1e-3f, "open steps only: the goal costs nothing");
        }

        [Test]
        public void GoalPath_NegativeOrKeepGoal_IsTheKeepRouteUnchanged()
        {
            VertexCastleState castle = OpenBoard();
            Assert.IsTrue(castle.TryPlace(new VertexAddress(Vertex(3, 3), 0), "wall"));
            var settings = new PathfindingSettings();
            EnemyPath before = EnemyPathfinder.FindPath(castle, settings, Vertex(1, 1), null, null);
            foreach (int goal in new[] { -1, castle.KeepVertex.VertexIndex })
            {
                EnemyPath after = EnemyPathfinder.FindPath(castle, settings, Vertex(1, 1), null, null, goal);
                CollectionAssert.AreEqual(before.Steps.Select(s => s.VertexIndex).ToArray(), after.Steps.Select(s => s.VertexIndex).ToArray());
                Assert.AreEqual(before.TotalCost, after.TotalCost);
            }
        }

        [Test]
        public void FieldToward_CostsWhatFindPathCosts_FromEveryStart_ForTheKeepAndARaidGoal()
        {
            VertexCastleState castle = OpenBoard();
            foreach (int v in new[] { Vertex(3, 3), Vertex(3, 4), Vertex(4, 3), Vertex(7, 6) })
                Assert.IsTrue(castle.TryPlace(new VertexAddress(v, 0), "wall"));
            int goal = Vertex(KeepXY, 8);
            Assert.IsTrue(castle.TryPlace(new VertexAddress(goal, 0), "wall"));
            var settings = new PathfindingSettings();
            var graph = new PathGraph(castle, false);
            foreach (int target in new[] { -1, goal })
            {
                PathField field = EnemyPathfinder.FieldToward(graph, settings, null, null, target);
                for (int start = 0; start < graph.Count; start++)
                {
                    EnemyPath forward = EnemyPathfinder.FindPath(graph, settings, start, null, null, target);
                    EnemyPath shared = field.PathFrom(start);
                    Assert.AreEqual(forward.TotalCost, shared.TotalCost, 1e-2f, $"start {start}, goal {target}");
                    Assert.AreEqual(start, shared.Steps[0].VertexIndex);
                    Assert.AreEqual(forward.Steps.Last().VertexIndex, shared.Steps.Last().VertexIndex);
                    for (int i = 1; i < shared.Steps.Count; i++)
                        CollectionAssert.Contains(castle.Topology.GetVertexNeighbors(shared.Steps[i - 1].VertexIndex), shared.Steps[i].VertexIndex,
                            "each step follows a grid edge");
                }
            }
        }

        // ---- the data file ----

        [Test]
        public void WaveSet_ReadsTheDistractionBlockAndGroupSizes()
        {
            WaveSet set = WaveSet.Parse(Json());
            DistractionSettings d = set.Distraction;
            Assert.AreEqual(0.8f, d.NearRadius, 1e-5f);
            Assert.AreEqual(1.0f, d.NearWeightTower, 1e-5f);
            Assert.AreEqual(1.5f, d.NearWeightHouse, 1e-5f);
            Assert.AreEqual(0.3f, d.NearWeightWall, 1e-5f);
            Assert.AreEqual(0.4f, d.NearWeightGate, 1e-5f);
            Assert.AreEqual(1.0f, d.HitWeight, 1e-5f);
            Assert.AreEqual(0.15f, d.FadePerSecond, 1e-5f);
            Assert.AreEqual(6f, d.CooldownSeconds, 1e-5f);
            Assert.AreEqual(40f, d.GiveUpPathCost, 1e-5f);
            Assert.AreEqual(0.7f, d.RaidCallRadius, 1e-5f);
            Assert.AreEqual(1.25f, d.RaidCallPoints, 1e-5f);
            Assert.AreEqual(0.5f, d.RaidCallChainFactor, 1e-5f);
            for (int i = 0; i < UnitRoster.TypeNames.Length; i++)
                Assert.AreEqual(i + 1, set.Units[UnitRoster.TypeNames[i]].GroupSize, UnitRoster.TypeNames[i]);
        }

        [TestCase("raid_call_chain_factor", "distraction.raid_call_chain_factor is missing")]
        [TestCase("give_up_path_cost", "distraction.give_up_path_cost is missing")]
        [TestCase("gate", "distraction.near_weight.gate is missing")]
        public void WaveSet_AMissingDistractionKey_IsRefusedNamingIt(string key, string message)
        {
            var refused = Assert.Throws<FormatException>(() => WaveSet.Parse(Json(omitDistractionKey: key)));
            StringAssert.Contains(message, refused.Message);
        }

        [Test]
        public void WaveSet_NoDistractionBlock_OrNoGroupSize_IsRefused()
        {
            StringAssert.Contains("distraction is missing", Assert.Throws<FormatException>(() => WaveSet.Parse(Json(withDistraction: false))).Message);
            StringAssert.Contains("units.brute.group_size", Assert.Throws<FormatException>(() => WaveSet.Parse(Json(noGroupSizeOf: "brute"))).Message);
        }

        [Test]
        public void WaveSet_OldFormat_PlaysWithoutDistraction()
        {
            LogAssert.ignoreFailingMessages = true; // the old format logs one line
            WaveSet set = WaveSet.Parse("{ \"walker\": { \"speed\": 1.2, \"body_scale\": 0.09, \"health\": 30, \"damage\": 5, \"attack_interval\": 1.0, " +
                "\"attack_range\": 0.35 }, " + Health + ", \"waves\": [ { \"enemy_count\": 2, \"spawn_rate\": 1 } ] }");
            Assert.IsNull(set.Distraction);
        }

        // ---- helpers ----

        private const string Health =
            "\"health\": { \"gate\": 25, \"wall\": 60, \"tower\": 80, \"house\": 100, \"keep\": 150, \"column\": 70, \"chip_below_fraction\": 0.8, \"crack_below_fraction\": 0.4 }";

        // A complete file; distraction values differ from each other so a mix-up shows.
        private static string Json(bool withDistraction = true, string omitDistractionKey = null, string noGroupSizeOf = null)
        {
            var units = new List<string>();
            for (int i = 0; i < UnitRoster.TypeNames.Length; i++)
            {
                string type = UnitRoster.TypeNames[i];
                string extra = type == "ram" ? ", \"gate_multiplier\": 5, \"idle_give_up_seconds\": 15"
                    : type == "sapper" ? ", \"blast_keep_damage\": 40"
                    : type == "climber" ? ", \"climb_time_per_level\": 1.5"
                    : type == "archer" ? ", \"attack\": \"ranged\"" : "";
                string group = type == noGroupSizeOf ? "" : $", \"group_size\": {i + 1}";
                units.Add($"\"{type}\": {{ \"speed\": 1, \"body_scale\": 0.1, \"health\": 10, \"armour\": 0, \"damage\": 1, \"attack_interval\": 1, " +
                    $"\"attack_range\": 0.35, \"strikes\": \"any\", \"distraction_threshold\": 1, \"distraction_variation\": 0.2{extra}{group} }}");
            }
            var near = new List<string>();
            foreach ((string k, string v) in new[] { ("tower", "1.0"), ("house", "1.5"), ("wall", "0.3"), ("gate", "0.4") })
                if (k != omitDistractionKey) near.Add($"\"{k}\": {v}");
            var keys = new List<string> { "\"near_radius\": 0.8", "\"near_weight\": { " + string.Join(", ", near) + " }" };
            foreach ((string k, string v) in new[] { ("hit_weight", "1.0"), ("fade_per_second", "0.15"), ("cooldown_seconds", "6"),
                         ("give_up_path_cost", "40"), ("raid_call_radius", "0.7"), ("raid_call_points", "1.25"), ("raid_call_chain_factor", "0.5") })
                if (k != omitDistractionKey) keys.Add($"\"{k}\": {v}");
            string distraction = withDistraction ? "\"distraction\": { " + string.Join(", ", keys) + " }, " : "";
            return "{ \"units\": { " + string.Join(", ", units) + " }, \"armour_min_damage\": 1, " + distraction + Health +
                ", \"waves\": [ { \"mix\": [ { \"type\": \"walker\", \"count\": 1 } ], \"spawn_rate\": 1 } ] }";
        }

        private static PathStep Step(int vertex, PathCellKind kind) => new PathStep(vertex, kind, 0);

        private static GridData SquareGrid(int size)
        {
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
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private static VertexCastleState OpenBoard()
        {
            GridData grid = SquareGrid(Size);
            return new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", Vertex(KeepXY, KeepXY));
        }

        // One building the field sees, removable.
        private sealed class FakeCastle : IDistractionCastle
        {
            private readonly List<int> _vertices = new List<int>();
            private readonly List<PathCellKind> _kinds = new List<PathCellKind>();

            public event Action Changed;

            public FakeCastle(int vertex, PathCellKind kind)
            {
                _vertices.Add(vertex);
                _kinds.Add(kind);
            }

            public void CollectBuildings(List<int> vertices, List<PathCellKind> kinds)
            {
                vertices.Clear();
                kinds.Clear();
                vertices.AddRange(_vertices);
                kinds.AddRange(_kinds);
            }

            public void Destroy()
            {
                _vertices.Clear();
                _kinds.Clear();
                Changed?.Invoke();
            }
        }

        // Units of one type spawned together on one grid point of a 4 x 4 test grid, a building one diagonal away, and a field over them.
        private sealed class FieldScene : IDisposable
        {
            public const int Start = 6, House = 12, FarTower = 24; // (1,1), (2,2) and (4,4) on the 5-wide vertex rows
            private readonly GameObject _parent = new GameObject("DistractionTests");

            public readonly FakeCastle Castle;
            public readonly DistractionField Field;
            public readonly WaveSpawner Spawner;
            public readonly List<(Walker Unit, int Goal, int Depth)> Diverts = new List<(Walker, int, int)>();
            public readonly List<(Walker Unit, int Goal, bool GaveUp)> Returns = new List<(Walker, int, bool)>();
            public IReadOnlyList<Walker> Units => Spawner.Alive;

            public FieldScene(UnitStats stats, int count, float raidCost, int building = House, PathCellKind kind = PathCellKind.House)
            {
                GridData grid = SquareGrid(4);
                var route = new EnemyPath(new[] { Step(Start, PathCellKind.Open), Step(Start + 1, PathCellKind.Open) }, 1f);
                var raid = new EnemyPath(new[] { Step(Start, PathCellKind.Open), Step(Start + 1, PathCellKind.Open), Step(building, kind) }, raidCost);
                var look = new SiegeLookSettings.WalkerLook
                {
                    body_width_ratio = 0.6f, body_length_ratio = 1f, hit_duration = 0.2f, fall_duration = 0.4f,
                    raid_cue = new SiegeLookSettings.RaidCueLook { size = 0.09f, seconds = 1.2f, colour = "#FFB43C", Colour = new Color(1f, 0.71f, 0.24f) }
                };
                Spawner = new WaveSpawner(new UnitRoster(new[] { stats }), look, null, _parent.transform, grid, s => route, (v, d, f) => { });
                Spawner.StartWave(new WaveDefinition(new[] { new WaveGroup(stats.Type, count) }, 0f));
                Spawner.Tick(0f);
                Castle = new FakeCastle(building, kind);
                Field = new DistractionField(Settings(), Castle, grid.Vertices, Spawner.Alive, (u, g) => raid, u => p => route, k => 50f);
                Field.Diverted += (u, g, d) => Diverts.Add((u, g, d));
                Field.Returned += (u, g, up) => Returns.Add((u, g, up));
                Field.StartWave(1);
            }

            public void Dispose()
            {
                Field.Dispose();
                UnityEngine.Object.DestroyImmediate(_parent);
            }
        }
    }
}
