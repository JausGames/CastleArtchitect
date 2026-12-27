using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Mode;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Siege
{
    /// <summary>
    /// Story 079: Sandbox rewards and scenarios. A scenario is a castle file that also holds the attack setup and the rewards
    /// switched on: it round-trips (AC-2), a plain castle file is written and read as before (AC-3, AC-4), a bad entry is left
    /// out without failing the load, only Sandbox takes the extras (AC-3), one reward of each category Sandbox can switch
    /// changes the attack's numbers (AC-1), and the same file gives the same attack (AC-2). The staged attack played out twice
    /// is <c>--scenario-demo replay</c>, which needs the running game. Files live in an in-memory store.
    /// </summary>
    public class ScenarioTests
    {
        private const string RewardPath = "Assets/Data/Siege/RewardData.json";
        private const string WavePath = "Assets/Data/Waves/WaveData.json";
        private const string BlockId = "wall";
        private const string KeepId = "keep";
        private const string Name = "Gate test";
        private const string FileName = Name + ".json";
        private const int Size = 6, Side = Size + 1, VertexCount = Side * Side, Centre = Size / 2;
        private const int Seed = 173;
        private const int MaxCount = 50;
        private const float SpawnRate = 2f;
        private const float Tick = 0.02f;
        private const float Tolerance = 1e-4f;
        private static readonly DateTime SavedAt = new DateTime(2026, 12, 27, 10, 30, 0, DateTimeKind.Utc);

        private MemoryStore _store;
        private GridData _grid;
        private GridIdentity _board;
        private VertexCastleState _castle;
        private SaveLoadRules _rules;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryStore();
            _grid = SquareGrid();
            _board = GridIdentity.From(_grid, new GridSettings { Seed = Seed }, Vector2Int.zero);
            _castle = new VertexCastleState(_grid, new QuadTopology(_grid), new BuildSettings(), KeepId, V(Centre, Centre));
            Assert.IsTrue(_castle.TryPlace(new VertexAddress(V(1, 1), 0), BlockId));
            Assert.IsTrue(_castle.TryPlace(new VertexAddress(V(2, 1), 0), BlockId));
            Assert.IsTrue(_castle.TryPlace(new VertexAddress(V(2, 1), 1), BlockId, 2));
            _rules = SaveLoadRules.For(_castle, _grid.Vertices.Count, _board, id => id == BlockId);
        }

        // ---- AC-2: the round trip ----

        [Test]
        public void SaveScenario_Load_GivesTheSameCastleSetupAndRewards()
        {
            SandboxAttack setup = Setup();
            RunRewards rewards = Rewards("tower_damage", "wall_health", "slow_units");

            CastleLoadResult result = SaveAndLoad(SandboxScenario.Capture(setup, rewards));

            Assert.IsTrue(result.Success, result.Message);
            AssertSameCastle(result);
            SandboxAttack loaded = NewSetup();
            RunRewards switched = Rewards("fire_rate"); // switched on before the load: the scenario switches it off
            loaded.SetCount("brute", 4);                // and it has no brute
            Assert.AreEqual(0, SandboxScenario.Apply(result.Scenario, loaded, switched));
            Assert.AreEqual(Describe(setup), Describe(loaded));
            CollectionAssert.AreEquivalent(new[] { "tower_damage", "wall_health", "slow_units" }, Ids(switched));
            Assert.AreEqual(0, result.SkippedScenarioEntries);
        }

        [Test]
        public void SaveScenario_FromAnySide_LoadsAsAnySide()
        {
            SandboxAttack setup = NewSetup();
            setup.SetCount("walker", 3);

            CastleLoadResult result = SaveAndLoad(SandboxScenario.Capture(setup, Rewards()));
            SandboxAttack loaded = Setup(); // two sides chosen before the load
            SandboxScenario.Apply(result.Scenario, loaded, Rewards());

            Assert.IsTrue(loaded.AnySide);
            Assert.AreEqual(0, loaded.SideCount);
        }

        [Test]
        public void ListCastles_MarksOnlyScenarios()
        {
            CastleSaveFile.SaveCastle(_store, _castle, _board, "Plain", SavedAt, null);
            CastleSaveFile.SaveCastle(_store, _castle, _board, Name, SavedAt, null, SandboxScenario.Capture(Setup(), Rewards()));

            IReadOnlyList<SavedFileInfo> list = CastleSaveFile.ListCastles(_store);

            Assert.IsTrue(list.Single(f => f.Name == Name).IsScenario);
            Assert.IsFalse(list.Single(f => f.Name == "Plain").IsScenario);
        }

        // ---- AC-3 and AC-4: plain and older files ----

        [Test]
        public void SaveCastle_Plain_IsWrittenAsBeforeScenarios()
        {
            string plain = CastleSaveFile.WriteCastleJson(_castle, _board, Name, SavedAt);

            StringAssert.DoesNotContain("scenario", plain);
            StringAssert.IsMatch("\"format_minor\"\\s*:\\s*1\\b", plain);
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(plain, _rules);
            Assert.IsTrue(result.Success, result.Message);
            Assert.IsNull(result.Scenario);
            Assert.IsEmpty(result.Message);
            AssertSameCastle(result);
        }

        [Test]
        public void SaveScenario_WritesTheNewMinorVersion_AndTheSameCastle()
        {
            string json = CastleSaveFile.WriteCastleJson(_castle, _board, Name, SavedAt,
                SandboxScenario.Capture(Setup(), Rewards()));

            StringAssert.IsMatch("\"format_minor\"\\s*:\\s*" + CastleSaveFile.FormatMinor + "\\b", json);
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, _rules);
            Assert.IsTrue(result.Success, result.Message);
            AssertSameCastle(result); // what Siege restores is what a plain file of this castle restores
        }

        [TestCase(0)]
        [TestCase(1)]
        public void Load_OlderMinorVersion_LoadsAsBefore(int minor)
        {
            string plain = CastleSaveFile.WriteCastleJson(_castle, _board, Name, SavedAt);
            string old = System.Text.RegularExpressions.Regex.Replace(plain, "\"format_minor\"\\s*:\\s*\\d+",
                "\"format_minor\": " + minor);

            CastleLoadResult result = CastleSaveFile.ReadCastleJson(old, _rules);

            Assert.IsTrue(result.Success, result.Message);
            Assert.IsNull(result.Scenario);
            Assert.IsFalse(result.NewerVersion);
            Assert.IsEmpty(result.Message);
            AssertSameCastle(result);
        }

        // ---- The file boundary: bad entries ----

        [Test]
        public void Load_BadScenarioEntries_AreLeftOutAndCounted()
        {
            var units = new[]
            {
                new ScenarioUnit("walker", MaxCount + 100), // held to the maximum
                new ScenarioUnit("dragon", 3),              // unknown type: left out when applied
                new ScenarioUnit("runner", -1),             // negative
                new ScenarioUnit("", 2),                    // blank
                new ScenarioUnit("walker", 1),              // twice
            };
            var scenario = new CastleScenario(units, false, new[] { 2, 9, -1, 2 },
                new[] { "tower_damage", "no_such_reward", "interest", "tower_damage", "" });

            CastleLoadResult result = SaveAndLoad(scenario);
            SandboxAttack loaded = NewSetup();
            RunRewards rewards = Rewards();
            int skipped = SandboxScenario.Apply(result.Scenario, loaded, rewards);

            Assert.IsTrue(result.Success, result.Message);
            AssertSameCastle(result);
            Assert.AreEqual(8, result.SkippedScenarioEntries, "3 units, 3 sides, 2 rewards refused at the file");
            Assert.AreEqual(3, skipped, "the unknown type, the unknown reward and the Economy reward");
            Assert.AreEqual(MaxCount, loaded.CountOf("walker"));
            Assert.AreEqual(MaxCount, loaded.Total);
            Assert.AreEqual(1, loaded.SideCount);
            Assert.IsTrue(loaded.HasSide(2));
            CollectionAssert.AreEqual(new[] { "tower_damage" }, Ids(rewards));
        }

        [Test]
        public void Load_EmptyScenario_AppliesNoUnitAndNoSide()
        {
            string json = CastleSaveFile.WriteCastleJson(_castle, _board, Name, SavedAt,
                new CastleScenario(null, false, null, null));

            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, _rules);
            SandboxAttack loaded = Setup();

            Assert.AreEqual(0, SandboxScenario.Apply(result.Scenario, loaded, Rewards()));
            Assert.AreEqual(0, loaded.Total);
            Assert.AreEqual(SandboxAttack.NoUnitsReason, loaded.Refusal);
        }

        [Test]
        public void CanSwitch_EveryCategoryButEconomy()
        {
            foreach (RewardDef def in Settings().Rewards)
                Assert.AreEqual(def.Category != "Economy", SandboxScenario.CanSwitch(def), def.Id);
            Assert.IsFalse(SandboxScenario.CanSwitch(null));
            Assert.AreEqual(5, Settings().Rewards.Count(d => !SandboxScenario.CanSwitch(d)), "the five credit rewards");
        }

        // ---- AC-1 and AC-3: the director takes rewards and scenarios in Sandbox only ----

        [Test]
        public void Director_Siege_TakesNoScenarioAndNoSwitch()
        {
            using (var scene = new DirectorScene("siege", _castle, _grid))
            {
                CastleScenario scenario = SandboxScenario.Capture(Setup(), Rewards("tower_damage"));

                Assert.IsFalse(scene.Director.SwitchReward("tower_damage", true));
                Assert.IsFalse(scene.Director.TryApplyScenario(scenario, out int skipped));
                Assert.AreEqual(0, skipped);
                Assert.IsNull(scene.Director.CaptureScenario());
                Assert.IsEmpty(scene.Rewards.Active);
                Assert.AreEqual(0, scene.Setup.Total);
            }
        }

        [Test]
        public void Director_Sandbox_SwitchesOnAndOff_AndRefusesEconomy()
        {
            using (var scene = new DirectorScene("sandbox", _castle, _grid))
            {
                Assert.IsTrue(scene.Director.SwitchReward("tower_damage", true));
                Assert.IsTrue(scene.Director.SwitchReward("tower_damage", true), "still one stack");
                Assert.AreEqual(1, scene.Rewards.StacksOf("tower_damage"));
                Assert.IsFalse(scene.Director.SwitchReward("interest", true));
                Assert.IsFalse(scene.Director.SwitchReward("no_such_reward", true));
                Assert.IsTrue(scene.Director.SwitchReward("tower_damage", false));
                Assert.IsEmpty(scene.Rewards.Active);
            }
        }

        [Test]
        public void Director_Sandbox_ScenarioStartsAtFullHealth()
        {
            using (var scene = new DirectorScene("sandbox", _castle, _grid))
            {
                var wall = new VertexAddress(V(1, 1), 0);
                scene.Health.Damage(wall, 10f);

                Assert.IsTrue(scene.Director.TryApplyScenario(SandboxScenario.Capture(Setup(), Rewards()), out _));

                Assert.IsFalse(scene.Health.IsDamaged(wall));
                Assert.AreEqual(Describe(Setup()), Describe(scene.Setup));
            }
        }

        // ---- AC-1: one reward of each category Sandbox can switch changes the next attack ----

        [Test]
        public void SwitchReward_Attack_TowerShotsHitHarder()
        {
            using (var scene = new DirectorScene("sandbox", _castle, _grid))
            {
                float before = RewardCombat.ShotDamage(10f, scene.Rewards.Modifiers, "walker");

                scene.Director.SwitchReward("tower_damage", true);

                Assert.Greater(RewardCombat.ShotDamage(10f, scene.Rewards.Modifiers, "walker"), before);
            }
        }

        [Test]
        public void SwitchReward_Defence_WallsHaveMoreHealth()
        {
            using (var scene = new DirectorScene("sandbox", _castle, _grid))
            {
                var wall = new VertexAddress(V(1, 1), 0);
                float before = scene.Health.MaxHealthOf(wall);

                scene.Director.SwitchReward("wall_health", true);

                Assert.Greater(scene.Health.MaxHealthOf(wall), before);
            }
        }

        [Test]
        public void SwitchReward_ForAFewWaves_UnitsWalkSlower()
        {
            using (var scene = new DirectorScene("sandbox", _castle, _grid))
            {
                Assert.AreEqual(1f, scene.Spawner.SpeedFactor, Tolerance);

                scene.Director.SwitchReward("slow_units", true);

                Assert.Less(scene.Spawner.SpeedFactor, 1f);
                Assert.Greater(scene.Rewards.Active.Single().WavesLeft, 0, "a timed reward: Sandbox never counts its waves down");
            }
        }

        // ---- AC-2: the same file, the same attack ----

        [Test]
        public void LoadTwice_SameWaveSidesRewardsAndSpawns()
        {
            LogAssert.ignoreFailingMessages = true; // edit mode reports the unit visual's collider Destroy: not this story's subject
            CastleSaveFile.SaveCastle(_store, _castle, _board, Name, SavedAt, null,
                SandboxScenario.Capture(Setup(), Rewards("tower_damage", "slow_units")));

            string first = Attack();
            string second = Attack();

            StringAssert.Contains("walker", first);
            Assert.AreEqual(first, second);
        }

        // Load the saved scenario into a fresh setup and reward list, then spawn its whole wave at a fixed frame time.
        private string Attack()
        {
            CastleLoadResult result = CastleSaveFile.LoadCastle(_store, FileName, _rules);
            SandboxAttack setup = NewSetup();
            RunRewards rewards = Rewards();
            SandboxScenario.Apply(result.Scenario, setup, rewards);

            var parent = new GameObject("ScenarioTests");
            try
            {
                WaveSet waves = WaveSet.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(WavePath).text);
                var route = new EnemyPath(new[] { Step(0), Step(1) }, 1f);
                var look = new SiegeLookSettings.WalkerLook
                {
                    body_width_ratio = 0.6f, body_length_ratio = 1f, hit_duration = 0.2f, fall_duration = 0.4f,
                    raid_cue = new SiegeLookSettings.RaidCueLook { size = 0.09f, seconds = 1.2f, colour = "#FFB43C", Colour = Color.yellow }
                };
                var spawner = new WaveSpawner(waves.Units, look, null, parent.transform, _grid, s => route, (v, d, f) => { });
                spawner.SpeedFactor = rewards.Modifiers.UnitSpeedFactor;
                spawner.StartWave(setup.ToWave());
                for (int i = 0; i < 1000 && spawner.Unspawned > 0; i++) spawner.Tick(Tick);
                Assert.AreEqual(setup.Total, spawner.Alive.Count);

                var text = new StringBuilder(Describe(setup)).Append(" damage ").Append(rewards.Modifiers.DamageFactor);
                foreach (Walker walker in spawner.Alive)
                    text.Append('|').Append(walker.Stats.Type).Append(' ').Append(walker.Stats.Speed);
                return text.ToString();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        // ---- A Sandbox attack starts with every tower ready ----

        [TestCase("sandbox", 0f)]
        [TestCase("siege", 0.7f)]
        public void AttackStart_TowerCooldown_IsClearedInSandboxOnly(string mode, float expected)
        {
            using (var scene = new DirectorScene(mode, _castle, _grid))
            {
                var host = new GameObject("ScenarioTests towers");
                try
                {
                    var fire = host.AddComponent<TowerFireController>();
                    Set(fire, "_director", scene.Director);
                    var towers = (System.Collections.IDictionary)Get(fire, "_towers");
                    Type towerType = typeof(TowerFireController).GetNestedType("Tower", BindingFlags.NonPublic);
                    object tower = Activator.CreateInstance(towerType, true);
                    towerType.GetField("Cooldown").SetValue(tower, 0.7f);
                    towers.Add(0, tower);

                    typeof(TowerFireController).GetMethod("OnPhaseChanged", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(fire, new object[] { GamePhase.Build, GamePhase.Test });

                    Assert.AreEqual(expected, (float)towerType.GetField("Cooldown").GetValue(tower), Tolerance);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }

        // ---- Fixtures ----

        private static RewardSettings Settings() =>
            RewardSettings.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(RewardPath).text);

        private static SandboxAttack NewSetup() =>
            new SandboxAttack(UnitRoster.TypeNames, new SandboxAttackSettings(MaxCount, SpawnRate));

        // 6 walkers and 2 rams from the north and the south-east.
        private static SandboxAttack Setup()
        {
            SandboxAttack setup = NewSetup();
            setup.SetCount("walker", 6);
            setup.SetCount("ram", 2);
            setup.SetSide(1, true);
            setup.SetSide(5, true);
            return setup;
        }

        private static RunRewards Rewards(params string[] on)
        {
            var rewards = new RunRewards(Settings());
            foreach (string id in on) rewards.Set(id, 1);
            return rewards;
        }

        private static string[] Ids(RunRewards rewards) => rewards.Active.Select(r => r.Def.Id).ToArray();

        private static string Describe(SandboxAttack setup)
        {
            var sides = new List<int>();
            setup.GetSides(sides);
            return string.Join(",", setup.Types.Select(t => t + "=" + setup.CountOf(t))) + " any=" + setup.AnySide +
                " sides=" + string.Join(",", sides);
        }

        private CastleLoadResult SaveAndLoad(CastleScenario scenario)
        {
            string fileName = Name + CastleSaveFile.JsonExtension;
            CastleSaveFile.SaveCastle(_store, _castle, _board, Name, SavedAt, null, scenario);
            return CastleSaveFile.LoadCastle(_store, fileName, _rules);
        }

        private void AssertSameCastle(CastleLoadResult result)
        {
            VertexCastleSnapshot expected = _castle.Capture();
            Assert.AreEqual(expected.Blocks.Count(), result.Snapshot.Blocks.Count());
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in expected.Blocks)
            {
                Assert.IsTrue(result.Snapshot.TryGet(block.Key, out BlockRecord loaded), "block missing");
                Assert.AreEqual(block.Value, loaded);
            }
        }

        private static PathStep Step(int vertex) => new PathStep(vertex, PathCellKind.Open, 0);

        private static int V(int x, int y) => y * Side + x;

        private static GridData SquareGrid()
        {
            var vertices = new Vector2[VertexCount];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++)
                    vertices[V(x, y)] = new Vector2(x, y);

            var quads = new int[Size * Size][];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int v = V(x, y);
                    quads[y * Size + x] = new[] { v, v + 1, v + Side + 1, v + Side };
                }

            ConstructorInfo ctor = typeof(GridData).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private static object Get(object target, string field) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        // A director as it stands once the siege systems exist, without a scene: only what rewards and scenarios touch is set.
        private sealed class DirectorScene : IDisposable
        {
            private readonly GameObject _host = new GameObject("ScenarioTests director");
            private readonly GameObject _units = new GameObject("ScenarioTests units");

            public readonly SiegeDirector Director;
            public readonly RunRewards Rewards = new RunRewards(ScenarioTests.Settings());
            public readonly SandboxAttack Setup = NewSetup();
            public readonly HealthModel Health;
            public readonly WaveSpawner Spawner;

            public DirectorScene(string mode, VertexCastleState castle, GridData grid)
            {
                Director = _host.AddComponent<SiegeDirector>();
                Health = new HealthModel(castle, new HealthSettings(gate: 25f, wall: 60f, tower: 80f, house: 40f, keep: 150f,
                    column: 30f, chipBelowFraction: 0.8f, crackBelowFraction: 0.4f, gatehouse: 60f,
                    keepGrowth: new KeepSettings(storeyBlocks: 1000, maxStoreys: 1, healthPerStorey: 0f),
                    batter: new BatterSettings(height: 0, width: 0f, healthBonus: 0f), stair: 20f, drawbridge: 30f));
                WaveSet waves = WaveSet.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(WavePath).text);
                Spawner = new WaveSpawner(waves.Units, default, null, _units.transform, grid, s => null, (v, d, f) => { });
                Set(Director, "_run", RunSettings.Parse(new[] { RunSettings.ModeArgument, mode }, 0, () => Seed, null));
                Set(Director, "_ready", true);
                Set(Director, "_rewards", Rewards);
                Set(Director, "_sandbox", Setup);
                Set(Director, "_health", Health);
                Set(Director, "_spawner", Spawner);
                // As the director's own start does: a switched reward reaches health, speed and climbing.
                Rewards.Changed += (Action)Delegate.CreateDelegate(typeof(Action), Director, "OnRewardsChanged");
            }

            public void Dispose()
            {
                Health.Dispose();
                UnityEngine.Object.DestroyImmediate(_host);
                UnityEngine.Object.DestroyImmediate(_units);
            }
        }

        private sealed class MemoryStore : ISaveFileStore
        {
            private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.Ordinal);

            public IReadOnlyList<string> List(string folder, string extension)
            {
                string prefix = folder + "/";
                return _files.Keys
                    .Where(path => path.StartsWith(prefix, StringComparison.Ordinal) &&
                        path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                    .Select(path => path.Substring(prefix.Length))
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            public bool Exists(string path) => _files.ContainsKey(path);

            public long Length(string path) => _files.TryGetValue(path, out byte[] bytes) ? bytes.Length : -1;

            public string ReadText(string path) => Encoding.UTF8.GetString(ReadBytes(path));

            public void WriteText(string path, string text) => WriteBytes(path, Encoding.UTF8.GetBytes(text));

            public byte[] ReadBytes(string path)
            {
                if (!_files.TryGetValue(path, out byte[] bytes)) throw new System.IO.FileNotFoundException(path);
                return (byte[])bytes.Clone();
            }

            public void WriteBytes(string path, byte[] bytes) => _files[path] = (byte[])bytes.Clone();
        }
    }
}
