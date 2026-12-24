using System;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using NUnit.Framework;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Siege
{
    /// <summary>
    /// Story 072: what the runner, brute, ram and sapper may strike and how hard, their data in the shipped <c>WaveData.json</c>,
    /// the ram's own route, and their placeholder looks. How they play on a castle is the run of <c>--unit-check</c>
    /// (<c>production/qa/evidence/story-072-units-runner-brute-ram-sapper/</c>).
    /// </summary>
    public class UnitBehaviourTests
    {
        private static readonly PathCellKind[] Kinds = (PathCellKind[])Enum.GetValues(typeof(PathCellKind));
        private static WaveSet Shipped() => WaveSet.Parse(System.IO.File.ReadAllText("Assets/Data/Waves/WaveData.json"));

        // ---- what each type may strike ----

        [Test]
        public void StrikesAny_MayStrikeEveryKindOfBlockAndTheKeep()
        {
            UnitStats walker = Shipped().Units["walker"];
            foreach (PathCellKind kind in Kinds.Where(k => k != PathCellKind.Open))
                Assert.IsTrue(walker.CanStrike(kind), "walker, " + kind);
        }

        [Test]
        public void Ram_StrikesGatesAndWallsOnly_NeverAHouseATowerOrTheKeep()
        {
            UnitStats ram = Shipped().Units["ram"];
            foreach (PathCellKind kind in new[] { PathCellKind.Gate, PathCellKind.Gatehouse, PathCellKind.Drawbridge, PathCellKind.Wall, PathCellKind.Column })
                Assert.IsTrue(ram.CanStrike(kind), "ram, " + kind);
            foreach (PathCellKind kind in new[] { PathCellKind.House, PathCellKind.Tower, PathCellKind.Keep })
                Assert.IsFalse(ram.CanStrike(kind), "ram, " + kind);
        }

        [Test]
        public void Ram_HitsAGateGatehouseOrDrawbridgeFiveTimesAsHard_AndAWallAtItsPlainDamage()
        {
            UnitStats ram = Shipped().Units["ram"];
            Assert.AreEqual(5f, ram.GateMultiplier);
            foreach (PathCellKind kind in new[] { PathCellKind.Gate, PathCellKind.Gatehouse, PathCellKind.Drawbridge })
                Assert.AreEqual(ram.Damage * 5f, ram.StrikeDamageAt(kind), 1e-4f, kind.ToString());
            Assert.AreEqual(ram.Damage, ram.StrikeDamageAt(PathCellKind.Wall), 1e-4f);
            Assert.AreEqual(ram.Damage, ram.StrikeDamageAt(PathCellKind.Column), 1e-4f);
        }

        [Test]
        public void OtherTypes_HitEveryKindAtTheirPlainDamage()
        {
            foreach (string type in new[] { "walker", "runner", "brute", "sapper" })
            {
                UnitStats stats = Shipped().Units[type];
                Assert.AreEqual(1f, stats.GateMultiplier, type);
                Assert.AreEqual(stats.Damage, stats.StrikeDamageAt(PathCellKind.Gate), 1e-4f, type);
            }
        }

        // ---- the brute, the runner ----

        [Test]
        public void Brute_SurvivesSeveralTimesTheShotsAWalkerDoes()
        {
            WaveSet set = Shipped();
            const float TowerShot = 8f; // the balance review's tower hit
            int walkerShots = ShotsToKill(set.Units["walker"], TowerShot);
            int bruteShots = ShotsToKill(set.Units["brute"], TowerShot);
            Assert.AreEqual(4, walkerShots);
            Assert.AreEqual(14, bruteShots);
            Assert.GreaterOrEqual(bruteShots, 3 * walkerShots);
        }

        [Test]
        public void Runner_WalksMuchFasterThanAWalker_AndHasLessHealth()
        {
            WaveSet set = Shipped();
            Assert.GreaterOrEqual(set.Units["runner"].Speed, 1.5f * set.Units["walker"].Speed);
            Assert.Less(set.Units["runner"].Health, set.Units["walker"].Health);
        }

        private static int ShotsToKill(UnitStats stats, float hit)
        {
            float health = stats.Health;
            int shots = 0;
            while (health > 0f) { health -= stats.DamageAfterArmour(hit); shots++; }
            return shots;
        }

        // ---- the sapper, the ram's patience ----

        [Test]
        public void OnlyTheSapperBlasts_AndItHurtsTheKeepByItsDataValue()
        {
            WaveSet set = Shipped();
            foreach (string type in UnitRoster.TypeNames)
                Assert.AreEqual(type == "sapper", set.Units[type].Blasts, type);
            Assert.AreEqual(40f, set.Units["sapper"].BlastKeepDamage);
        }

        [Test]
        public void Ram_GivesUpAfterItsIdleSeconds_AndOthersNeverDo()
        {
            WaveSet set = Shipped();
            UnitStats ram = set.Units["ram"];
            Assert.AreEqual(15f, ram.IdleGiveUpSeconds);
            Assert.IsFalse(ram.GivesUpAfter(14.99f));
            Assert.IsTrue(ram.GivesUpAfter(15f));
            Assert.IsFalse(set.Units["walker"].GivesUpAfter(1e6f));
        }

        // ---- the data files ----

        [TestCase("ram", "gate_multiplier")]
        [TestCase("ram", "idle_give_up_seconds")]
        [TestCase("sapper", "blast_keep_damage")]
        public void MissingBehaviourKey_IsRefusedWithItsName(string type, string key)
        {
            string json = System.IO.File.ReadAllText("Assets/Data/Waves/WaveData.json");
            int unit = json.IndexOf("\"" + type + "\"", json.IndexOf("\"units\"", StringComparison.Ordinal), StringComparison.Ordinal);
            int at = json.IndexOf("\"" + key + "\"", unit, StringComparison.Ordinal);
            Assert.Greater(at, unit, key + " is in the shipped file");
            // Take the key out with the comma before it, so the unit stays valid JSON whether or not the key was its last.
            int start = json.LastIndexOf(',', at);
            int comma = json.IndexOf(',', at), brace = json.IndexOf('}', at);
            int end = comma >= 0 && comma < brace ? comma : brace;
            string without = json.Remove(start, end - start);
            var refused = Assert.Throws<FormatException>(() => WaveSet.Parse(without));
            StringAssert.Contains(type, refused.Message);
            StringAssert.Contains(key, refused.Message);
        }

        // ---- the ram's route ----

        private const int Size = 9, KeepXY = 5, RingMin = 3, RingMax = 7;
        private static int Vertex(int x, int y) => y * (Size + 1) + x;

        private static VertexCastleState RingWithATower(bool withRing = true)
        {
            var vertices = new Vector2[(Size + 1) * (Size + 1)];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++)
                    vertices[Vertex(x, y)] = new Vector2(x, y);
            var quads = new int[Size * Size][];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int v = Vertex(x, y);
                    quads[y * Size + x] = new[] { v, v + 1, v + Size + 2, v + Size + 1 };
                }
            var grid = (GridData)typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null).Invoke(new object[] { vertices, quads });
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", Vertex(KeepXY, KeepXY));
            if (!withRing) return castle;
            for (int y = RingMin; y <= RingMax; y++)
                for (int x = RingMin; x <= RingMax; x++)
                    if (x == RingMin || x == RingMax || y == RingMin || y == RingMax)
                        Assert.IsTrue(castle.TryPlace(new VertexAddress(Vertex(x, y), 0), "wall"));
            // One ring point is raised above its neighbours: a tower.
            Assert.IsTrue(castle.TryPlace(new VertexAddress(Vertex(KeepXY, RingMin), 1), "wall"));
            Assert.IsTrue(castle.TryPlace(new VertexAddress(Vertex(KeepXY, RingMin), 2), "wall"));
            Assert.AreEqual(CellShape.Tower, castle.Classify(new VertexAddress(Vertex(KeepXY, RingMin), 0)), "the raised ring point is a tower");
            return castle;
        }

        [Test]
        public void RamRoute_GoesThroughAWallEvenWhenATowerIsCheaper()
        {
            VertexCastleState castle = RingWithATower();
            var settings = new PathfindingSettings { WallBreakCost = 500f, TowerBreakCost = 60f };

            EnemyPath walkers = EnemyPathfinder.FindPath(castle, settings);
            EnemyPath ram = EnemyPathfinder.FindPath(castle, settings, -1, EnemyPathfinder.IsGateOrWall);

            Assert.AreEqual(PathCellKind.Tower, walkers.Steps.Single(s => s.MustBreak).Kind, "the walkers take the cheaper tower");
            PathStep strike = ram.Steps.Single(s => s.MustBreak);
            Assert.IsTrue(EnemyPathfinder.IsGateOrWall(strike.Kind), "the ram breaks " + strike.Kind);
            Assert.IsFalse(ram.Steps.Any(s => s.Kind == PathCellKind.Tower || s.Kind == PathCellKind.House));
        }

        [Test]
        public void RamRoute_OnAnOpenBoard_IsTheWalkersRoute()
        {
            VertexCastleState castle = RingWithATower(withRing: false);
            var settings = new PathfindingSettings();
            Assert.AreEqual(EnemyPathfinder.FindPath(castle, settings).Steps.Select(s => s.VertexIndex).ToArray(),
                EnemyPathfinder.FindPath(castle, settings, -1, EnemyPathfinder.IsGateOrWall).Steps.Select(s => s.VertexIndex).ToArray());
        }

        [Test]
        public void Tracker_KeepsTheRamsRouteBesideTheWalkers_AndRecomputesBoth()
        {
            VertexCastleState castle = RingWithATower();
            var settings = new PathfindingSettings { WallBreakCost = 500f, TowerBreakCost = 60f };
            using var tracker = new EnemyPathTracker(castle, settings);
            Assert.AreEqual(PathCellKind.Tower, tracker.Current.Steps.Single(s => s.MustBreak).Kind);
            Assert.IsTrue(EnemyPathfinder.IsGateOrWall(tracker.GatesAndWalls.Steps.Single(s => s.MustBreak).Kind));
        }

        // ---- the placeholder looks ----

        [Test]
        public void UnitLooks_EveryNewTypeHasAShapeAndATint_TheRamIsLongAndTheSapperHasNoSpike()
        {
            SiegeLookSettings look = SiegeLookSettings.Parse(System.IO.File.ReadAllText("Assets/Data/Siege/SiegeLookData.json"));
            foreach (string type in new[] { "runner", "brute", "ram", "sapper" })
                Assert.IsTrue(look.TryGetTint(type, out _), type + " has a tint");
            Assert.IsFalse(look.TryGetTint("walker", out _), "the walker keeps the walker material");
            Assert.AreSame(look.Walker, look.WalkerLookOf("walker"));
            Assert.Greater(look.WalkerLookOf("ram").body_length_ratio, 2f, "a ram carries a long horizontal log");
            Assert.AreEqual(0f, look.WalkerLookOf("sapper").spike_height_fraction);
            Assert.Greater(look.WalkerLookOf("brute").body_width_ratio, look.Walker.body_width_ratio, "wide body");
            Assert.Less(look.WalkerLookOf("runner").body_width_ratio, look.Walker.body_width_ratio, "narrow body");
            Assert.Greater(look.WalkerLookOf("runner").lean_degrees, look.Walker.lean_degrees, "deeper lean");
            Assert.AreEqual(1f, look.Walker.body_length_ratio);
        }

        [Test]
        public void UnitLooks_ATintThatIsNotAColour_IsRefusedWithTheType()
        {
            string json = System.IO.File.ReadAllText("Assets/Data/Siege/SiegeLookData.json").Replace("#5266D9", "blurple?");
            var refused = Assert.Throws<FormatException>(() => SiegeLookSettings.Parse(json));
            StringAssert.Contains("runner", refused.Message);
        }
    }
}
