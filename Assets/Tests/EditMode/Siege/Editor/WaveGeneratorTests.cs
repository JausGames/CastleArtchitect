using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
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
    /// Story 084: the endless waves (<see cref="WaveGenerator"/>, <see cref="EndlessSettings"/>, <see cref="GeneratedWave"/>) on the
    /// shipped <c>WaveData.json</c>, and how the spawner plays one.
    /// </summary>
    public class WaveGeneratorTests
    {
        private const int Seed = 1234;
        private const int Waves = 30;
        private const float Tolerance = 1e-4f;

        // ---- fixtures ----

        private static string ShippedText() => System.IO.File.ReadAllText("Assets/Data/Waves/WaveData.json");

        // The shipped file with one piece of text replaced, which must be there.
        private static string Changed(string from, string to)
        {
            string json = ShippedText();
            StringAssert.Contains(from, json, "the shipped file changed: fix this fixture");
            return json.Replace(from, to);
        }

        private static WaveGenerator Generator(string json = null, int seed = Seed)
        {
            WaveSet set = WaveSet.Parse(json ?? ShippedText());
            return new WaveGenerator(set.Endless, set.Waves, seed);
        }

        private static string MixText(IEnumerable<WaveGroup> mix) => string.Join(" ", mix.Select(g => $"{g.Type}:{g.Count}"));

        private static int CountOf(GeneratedWave wave, string type) => wave.Mix.Where(g => g.Type == type).Sum(g => g.Count);

        private static string Describe(GeneratedWave wave) => string.Format(CultureInfo.InvariantCulture,
            "wave {0}: {1}, rate {2:0.000}, health x{3:0.000}, damage x{4:0.000}, boss {5}, groups {6}, sides {7}",
            wave.Number, MixText(wave.Mix), wave.SpawnRate, wave.HealthFactor, wave.DamageFactor, wave.Boss, wave.GroupCount,
            string.Join(",", wave.SideOrder));

        private static string Log(WaveGenerator generator)
        {
            var log = new StringBuilder();
            for (int n = 1; n <= Waves; n++) log.Append(Describe(generator.Generate(n))).Append('\n');
            return log.ToString();
        }

        // ---- AC-1: the formulas, and the same waves every run ----

        [Test]
        public void Waves1To30_SameSeedTwice_AreIdentical()
        {
            string first = Log(Generator());
            TestContext.WriteLine(first);

            Assert.AreEqual(first, Log(Generator()));
        }

        [Test]
        public void AnotherSeed_SameUnitsOtherSides()
        {
            WaveGenerator one = Generator(seed: Seed), other = Generator(seed: Seed + 1);
            bool sidesDiffer = false;
            for (int n = 1; n <= Waves; n++)
            {
                GeneratedWave a = one.Generate(n), b = other.Generate(n);
                Assert.AreEqual(MixText(a.Mix), MixText(b.Mix), $"wave {n}");
                sidesDiffer |= !a.SideOrder.SequenceEqual(b.SideOrder);
            }
            Assert.IsTrue(sidesDiffer);
        }

        [Test]
        public void SideOrder_EveryWave_HoldsTheSixSidesOnce()
        {
            WaveGenerator generator = Generator();
            for (int n = 1; n <= Waves; n++)
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5 }, generator.Generate(n).SideOrder, $"wave {n}");
        }

        // The rows of the balance review's table (§4) that are under max_units.
        [TestCase(1, "walker:4", 0.8f, 1.00f)]
        [TestCase(2, "walker:6 runner:1", 1.0f, 1.00f)]
        [TestCase(4, "walker:12 runner:6", 1.6f, 1.00f)]
        [TestCase(5, "walker:12 runner:10 brute:2 ram:2", 2.0f, 1.00f)]
        [TestCase(7, "walker:16 runner:10 brute:1 ram:1 archer:1", 2.4f, 1.16f)]
        [TestCase(9, "walker:17 runner:13 brute:1 ram:1 archer:4 climber:2", 2.8f, 1.32f)]
        [TestCase(10, "walker:11 runner:20 brute:5 ram:3 archer:6 climber:5", 3.0f, 1.40f)]
        [TestCase(12, "walker:20 runner:20 brute:2 ram:2 archer:6 climber:7 sapper:1", 3.4f, 1.56f)]
        [TestCase(15, "walker:11 runner:38 brute:10 ram:7 archer:11 climber:14 sapper:5", 3.5f, 1.80f)]
        public void ShippedData_Wave_MatchesTheBalanceTable(int number, string mix, float rate, float health)
        {
            GeneratedWave wave = Generator().Generate(number);

            Assert.AreEqual(mix, MixText(wave.Mix));
            Assert.AreEqual(rate, wave.SpawnRate, Tolerance);
            Assert.AreEqual(health, wave.HealthFactor, Tolerance);
            Assert.AreEqual(1f, wave.DamageFactor, Tolerance);
        }

        [Test]
        public void Wave20_WithoutTheUnitLimit_MatchesTheBalanceTable()
        {
            GeneratedWave wave = Generator(Changed("\"max_units\": 120", "\"max_units\": 1000")).Generate(20);

            Assert.AreEqual("walker:23 runner:78 brute:19 ram:14 archer:23 climber:28 sapper:10", MixText(wave.Mix));
            Assert.AreEqual(3.5f, wave.SpawnRate, Tolerance);
            Assert.AreEqual(2.2f, wave.HealthFactor, Tolerance);
        }

        [Test]
        public void Wave20_OverTheUnitLimit_HasMaxUnitsAndTheExcessAsHealth()
        {
            GeneratedWave wave = Generator().Generate(20);

            Assert.AreEqual(195d, wave.UncappedCount);
            Assert.AreEqual(120, wave.Mix.Sum(g => g.Count));
            Assert.AreEqual("walker:14 runner:48 brute:12 ram:9 archer:14 climber:17 sapper:6", MixText(wave.Mix));
            Assert.AreEqual(2.2f * 195f / 120f, wave.HealthFactor, Tolerance);
        }

        [TestCase(6, 2.2f, 1.08f)]  // k = 1
        [TestCase(12, 3.4f, 1.56f)] // k = 7
        [TestCase(13, 3.5f, 1.64f)] // k = 8: 2.0 + 0.2 x 8 = 3.6, held at rate_cap
        public void PastThePreset_RateAndHealth_FollowTheFormulas(int number, float rate, float health)
        {
            GeneratedWave wave = Generator().Generate(number);

            Assert.AreEqual(rate, wave.SpawnRate, Tolerance);
            Assert.AreEqual(health, wave.HealthFactor, Tolerance);
        }

        [Test]
        public void DamageStep_PastThePreset_RaisesDamagePerWave()
        {
            WaveGenerator generator = Generator(Changed("\"damage_step\": 0.0", "\"damage_step\": 0.1"));

            Assert.AreEqual(1f, generator.Generate(5).DamageFactor, Tolerance);
            Assert.AreEqual(1.2f, generator.Generate(7).DamageFactor, Tolerance);
        }

        // ---- AC-2: each type from its first wave ----

        [TestCase("runner", 2)]
        [TestCase("brute", 4)]
        [TestCase("ram", 5)]
        [TestCase("archer", 7)]
        [TestCase("climber", 9)]
        [TestCase("sapper", 12)]
        public void NewType_BeforeItsFirstWave_IsNeverInTheMix(string type, int firstWave)
        {
            WaveGenerator generator = Generator();

            for (int n = 1; n < firstWave; n++) Assert.AreEqual(0, CountOf(generator.Generate(n), type), $"wave {n}");
            Assert.IsFalse(generator.Introduced(type, firstWave - 1));
            Assert.IsTrue(generator.Introduced(type, firstWave));
        }

        [TestCase("walker", 1)]
        [TestCase("runner", 2)]
        [TestCase("ram", 5)]
        [TestCase("archer", 7)]
        [TestCase("climber", 9)]
        [TestCase("sapper", 12)]
        public void NewType_OnItsFirstWave_IsInTheMix(string type, int firstWave)
        {
            Assert.Greater(CountOf(Generator().Generate(firstWave), type), 0);
        }

        // The brutes' share of wave 4 (4% of 16, at 3 a brute) rounds to none, as in the balance table's row 4.
        [Test]
        public void Brutes_IntroducedAtWave4_FirstComeAtWave5()
        {
            WaveGenerator generator = Generator();

            Assert.AreEqual(0, CountOf(generator.Generate(4), "brute"));
            Assert.AreEqual(2, CountOf(generator.Generate(5), "brute"));
        }

        // ---- AC-3: boss waves ----

        [Test]
        public void EveryFifthWave_IsABossWaveInThreeGroups()
        {
            WaveGenerator generator = Generator();
            for (int n = 1; n <= Waves; n++)
            {
                GeneratedWave wave = generator.Generate(n);
                Assert.AreEqual(n % 5 == 0, wave.Boss, $"wave {n}");
                Assert.AreEqual(wave.Boss, wave.Arriving(side => true, 1.5f).IsBoss, $"wave {n}: the preview reads this mark");
                if (wave.Boss) Assert.AreEqual(3, wave.GroupCount, $"wave {n}");
            }
        }

        [TestCase(1, 1)]
        [TestCase(4, 1)]
        [TestCase(6, 2)]
        [TestCase(9, 2)]
        [TestCase(11, 3)]
        [TestCase(29, 3)]
        public void OrdinaryWave_Groups_FollowGroupsByWave(int number, int groups)
        {
            Assert.AreEqual(groups, Generator().Generate(number).GroupCount);
        }

        // ---- AC-4: one wave for preview and spawn ----

        [Test]
        public void Arriving_SeveralGroups_TakeTheFirstSidesOfTheOrder()
        {
            GeneratedWave wave = Generator().Generate(10);

            WaveFormation formation = wave.Arriving(side => true, 1.5f).Formation;

            CollectionAssert.AreEqual(wave.SideOrder.Take(3).ToArray(), formation.Groups.Select(g => g.Side).ToArray());
            Assert.AreEqual(1.5f, formation.Window);
        }

        [Test]
        public void Arriving_UnreachableSide_IsSkipped()
        {
            GeneratedWave wave = Generator().Generate(10);
            int closed = wave.SideOrder[0];

            WaveFormation formation = wave.Arriving(side => side != closed, 1.5f).Formation;

            CollectionAssert.AreEqual(wave.SideOrder.Skip(1).Take(3).ToArray(), formation.Groups.Select(g => g.Side).ToArray());
        }

        [Test]
        public void Arriving_FewerReachableSidesThanGroups_MakesFewerGroups()
        {
            GeneratedWave wave = Generator().Generate(10);

            WaveDefinition arriving = wave.Arriving(side => side == 2, 1.5f);

            CollectionAssert.AreEqual(new[] { 2 }, arriving.Formation.Groups.Select(g => g.Side).ToArray());
            Assert.AreEqual(wave.Mix.Sum(g => g.Count), arriving.CountOf(0), "no unit is lost");
        }

        [Test]
        public void Arriving_NoReachableSide_IsOneColumnFromAnySide()
        {
            Assert.AreSame(WaveFormation.Column, Generator().Generate(10).Arriving(side => false, 1.5f).Formation);
        }

        [Test]
        public void Arriving_OneGroup_IsOneColumnFromAnySide()
        {
            Assert.AreSame(WaveFormation.Column, Generator().Generate(4).Arriving(side => true, 1.5f).Formation);
        }

        [Test]
        public void AttackSides_ReplacingTheFormation_KeepTheRestOfTheWave()
        {
            WaveDefinition wave = Generator(Changed("\"damage_step\": 0.0", "\"damage_step\": 0.1")).Generate(10).Arriving(side => true, 1.5f);

            WaveDefinition changed = wave.WithFormation(WaveFormation.FromSides(new[] { 4 }, 1.5f));

            Assert.AreSame(wave.Mix, changed.Mix);
            Assert.AreEqual(wave.SpawnRate, changed.SpawnRate);
            Assert.AreEqual(wave.HealthFactor, changed.HealthFactor);
            Assert.AreEqual(wave.DamageFactor, changed.DamageFactor);
            Assert.IsTrue(changed.IsBoss);
            Assert.AreEqual(4, changed.Formation.Groups.Single().Side);
        }

        [Test]
        public void GeneratedWave_Spawned_IsTheDefinitionWithScaledStats()
        {
            // WalkerVisual removes the primitive's collider with Destroy, which edit mode reports as an error: not this story's subject.
            LogAssert.ignoreFailingMessages = true;
            WaveSet set = WaveSet.Parse(ShippedText());
            WaveDefinition wave = new WaveGenerator(set.Endless, set.Waves, Seed).Generate(10).Arriving(side => true, set.FormationWindow);
            var path = new EnemyPath(new[] { new PathStep(0, PathCellKind.Open, 0), new PathStep(1, PathCellKind.Open, 0) }, 1f);
            var parent = new GameObject("WaveGeneratorTests");
            try
            {
                var spawner = new WaveSpawner(set.Units, LookOf(), null, parent.transform, SquareGrid(3), (stats, side) => path,
                    (v, d, f) => { });
                spawner.StartWave(wave);
                spawner.Tick(1000f); // long enough for every unit of every group

                Assert.AreEqual(wave.EnemyCount, spawner.Alive.Count);
                foreach (WaveGroup group in wave.Mix)
                {
                    List<Walker> units = spawner.Alive.Where(w => w.Stats.Type == group.Type).ToList();
                    Assert.AreEqual(group.Count, units.Count, group.Type);
                    Assert.AreEqual(1, units.Select(w => w.Stats).Distinct().Count(), group.Type + ": its units share one stats object");
                    Assert.AreEqual(set.Units[group.Type].Health * 1.4f, units[0].Stats.Health, 1e-3f, group.Type + " health");
                }
                CollectionAssert.AreEquivalent(wave.Formation.Groups.Select(g => g.Side).ToArray(),
                    spawner.Alive.Select(spawner.SideOf).Distinct().ToArray());
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }

        // ---- AC-5: the settings ----

        [Test]
        public void ShippedFile_Endless_HoldsTheBalanceValues()
        {
            EndlessSettings endless = WaveSet.Parse(ShippedText()).Endless;

            const double Exact = 1e-9; // the JSON reader's last bits are not this test's subject
            Assert.AreEqual(1.15d, endless.CountGrowth, Exact);
            Assert.AreEqual(0.2d, endless.RateStep, Exact);
            Assert.AreEqual(3.5d, endless.RateCap, Exact);
            Assert.AreEqual(0.08d, endless.HealthStep, Exact);
            Assert.AreEqual(0d, endless.DamageStep, Exact);
            Assert.AreEqual(3, endless.ShareRampWaves);
            Assert.AreEqual(5, endless.BossEvery);
            Assert.AreEqual(1.3d, endless.BossBudgetMultiplier, Exact);
            Assert.AreEqual(0.25d, endless.BossShareOf("brute"), Exact);
            Assert.AreEqual(0.15d, endless.BossShareOf("ram"), Exact);
            Assert.AreEqual(3, endless.BossGroups);
            Assert.AreEqual(120, endless.MaxUnits);
            Assert.AreEqual(1d, endless.FillerThreat, Exact);
            Assert.AreEqual("runner:2:0.2:0.6 brute:4:0.12:3 ram:5:0.08:2.5 archer:7:0.12:1.2 climber:9:0.12:1 sapper:12:0.06:1.5",
                string.Join(" ", endless.Newcomers.Select(u =>
                    string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}:{3}", u.Type, u.FirstWave, u.ShareCap, u.Threat))));
        }

        [Test]
        public void NoEndlessBlock_LeavesThePresetToRepeat()
        {
            string json = ShippedText();
            int at = json.IndexOf("\"endless\"", StringComparison.Ordinal);
            string without = json.Substring(0, json.LastIndexOf(',', at)) + "\n}";

            WaveSet set = WaveSet.Parse(without);

            Assert.IsNull(set.Endless);
            Assert.AreEqual(4, SiegeRun.PresetIndex(9, set.Waves.Length), "wave 10 plays the last preset wave (story 082)");
        }

        [TestCase("\"count_growth\"", "endless.count_growth is missing")]
        [TestCase("\"rate_step\"", "endless.rate_step is missing")]
        [TestCase("\"rate_cap\"", "endless.rate_cap is missing")]
        [TestCase("\"health_step\"", "endless.health_step is missing")]
        [TestCase("\"damage_step\"", "endless.damage_step is missing")]
        [TestCase("\"share_ramp_waves\"", "endless.share_ramp_waves is missing")]
        [TestCase("\"boss_every\"", "endless.boss_every is missing")]
        [TestCase("\"boss_budget_multiplier\"", "endless.boss_budget_multiplier is missing")]
        [TestCase("\"boss_shares\"", "endless.boss_shares.brute is missing")]
        [TestCase("\"boss_groups\"", "endless.boss_groups is missing")]
        [TestCase("\"groups_by_wave\"", "endless.groups_by_wave is missing")]
        [TestCase("\"max_units\"", "endless.max_units is missing")]
        public void MissingEndlessKey_IsRefusedNamingIt(string key, string message)
        {
            var refused = Assert.Throws<FormatException>(() => WaveSet.Parse(Changed(key, "\"unread\"")));

            StringAssert.Contains(message, refused.Message);
        }

        [TestCase("\"first_wave\": 2,", "", "endless.units.runner.first_wave is missing")]
        [TestCase("\"share_cap\": 0.20,", "", "endless.units.runner.share_cap is missing")]
        [TestCase("\"share_cap\": 0.20,", "\"share_cap\": 0.90,", "add up to more than 1")]
        [TestCase("\"boss_groups\": 3", "\"boss_groups\": 7", "endless.boss_groups is above the 6 sides")]
        [TestCase("\"from_wave\": 1,", "\"from_wave\": 2,", "endless.groups_by_wave[0].from_wave")]
        [TestCase("\"formation_window\"", "\"unread\"", "formation_window is missing")]
        public void BadEndlessValue_IsRefused(string from, string to, string message)
        {
            var refused = Assert.Throws<FormatException>(() => WaveSet.Parse(Changed(from, to)));

            StringAssert.Contains(message, refused.Message);
        }

        [Test]
        public void ChangedSettings_ChangeTheWaves()
        {
            WaveGenerator shipped = Generator();

            Assert.IsTrue(Generator(Changed("\"boss_every\": 5", "\"boss_every\": 3")).Generate(3).Boss);
            Assert.Greater(Generator(Changed("\"count_growth\": 1.15", "\"count_growth\": 1.5")).Generate(8).UncappedCount,
                shipped.Generate(8).UncappedCount);
        }

        // ---- the scaled stats ----

        private static UnitStats Sapper() => new UnitStats("sapper", 1.4f, 0.085f, 20f, 0f, 3f, 1f, 0.35f, UnitStrikes.Any, 1f, 0.2f,
            1f, blastKeepDamage: 40f, groupSize: 3);

        [Test]
        public void WithFactors_HealthAndDamage_ScaleAndKeepTheRest()
        {
            UnitStats scaled = Sapper().WithFactors(1f, 1.5f, 2f);

            Assert.AreEqual(30f, scaled.Health, Tolerance);
            Assert.AreEqual(6f, scaled.Damage, Tolerance);
            Assert.AreEqual(80f, scaled.BlastKeepDamage, Tolerance);
            Assert.AreEqual(1.4f, scaled.Speed, Tolerance);
            Assert.AreEqual(3, scaled.GroupSize);
        }

        [Test]
        public void WithSpeedFactor_Slowed_KeepsTheGroupSize()
        {
            Assert.AreEqual(3, Sapper().WithSpeedFactor(0.8f).GroupSize);
        }

        [Test]
        public void WithFactors_AllOne_IsTheSameObject()
        {
            UnitStats stats = Sapper();

            Assert.AreSame(stats, stats.WithFactors(1f, 1f, 1f));
        }

        // ---- helpers ----

        private static SiegeLookSettings.WalkerLook LookOf() =>
            SiegeLookSettings.Parse(System.IO.File.ReadAllText("Assets/Data/Siege/SiegeLookData.json")).Walker;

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
    }
}
