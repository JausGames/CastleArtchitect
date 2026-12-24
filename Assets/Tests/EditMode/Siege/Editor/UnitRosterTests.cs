using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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
    /// <summary>Story 071: the unit roster and wave mixes in <c>WaveData.json</c> (<see cref="WaveSet"/>, <see cref="WaveSpawner"/>).</summary>
    public class UnitRosterTests
    {
        private static readonly string[] Types = UnitRoster.TypeNames;
        private static readonly string[] NumberKeys =
            { "speed", "body_scale", "health", "armour", "damage", "attack_interval", "attack_range", "distraction_threshold", "distraction_variation" };

        // ---- fixtures: a complete file, each type with distinct values so a mix-up shows ----

        // The value of a numeric key for the type at `typeIndex`: different for every type and every key.
        private static float Value(int typeIndex, int keyIndex) => (typeIndex + 1) * 10 + keyIndex + 0.5f;

        private static string UnitJson(int typeIndex, string omitKey = null, string strikes = "any")
        {
            var parts = new List<string>();
            for (int k = 0; k < NumberKeys.Length; k++)
                if (NumberKeys[k] != omitKey) parts.Add($"\"{NumberKeys[k]}\": {Value(typeIndex, k).ToString(CultureInfo.InvariantCulture)}");
            if (omitKey != "strikes") parts.Add($"\"strikes\": \"{strikes}\"");
            // The keys that name one behaviour (story 072), each required on its type.
            if (Types[typeIndex] == "ram")
            {
                if (omitKey != "gate_multiplier") parts.Add("\"gate_multiplier\": 7.5");
                if (omitKey != "idle_give_up_seconds") parts.Add("\"idle_give_up_seconds\": 9.5");
            }
            if (Types[typeIndex] == "sapper" && omitKey != "blast_keep_damage") parts.Add("\"blast_keep_damage\": 33.5");
            // Story 073's keys.
            if (Types[typeIndex] == "climber" && omitKey != "climb_time_per_level") parts.Add("\"climb_time_per_level\": 2.5");
            if (Types[typeIndex] == "archer" && omitKey != "attack") parts.Add("\"attack\": \"ranged\"");
            // Story 074: required on every type.
            if (omitKey != "group_size") parts.Add($"\"group_size\": {typeIndex + 1}");
            return "{ " + string.Join(", ", parts) + " }";
        }

        private const string Rest =
            "\"health\": { \"gate\": 25, \"wall\": 60, \"tower\": 80, \"house\": 100, \"keep\": 150, \"column\": 70, \"chip_below_fraction\": 0.8, \"crack_below_fraction\": 0.4 }";

        // A full new-format file. `omitType` drops one type from the table, `omitTypeKey` one key of `keyType`.
        private static string File(string waves, string omitType = null, string keyType = null, string omitTypeKey = null,
            string strikesOf = null, string strikes = null, bool withMinDamage = true, string extraUnits = null)
        {
            var units = new List<string>();
            for (int i = 0; i < Types.Length; i++)
            {
                if (Types[i] == omitType) continue;
                units.Add($"\"{Types[i]}\": " + UnitJson(i, Types[i] == keyType ? omitTypeKey : null, Types[i] == strikesOf ? strikes : "any"));
            }
            if (extraUnits != null) units.Add(extraUnits);
            return "{ \"units\": { " + string.Join(", ", units) + " }, " + (withMinDamage ? "\"armour_min_damage\": 1, " : "") + Distraction + ", " +
                Rest + ", \"waves\": [ " + waves + " ] }";
        }

        // Story 074: the distraction block, required whenever the units table is there.
        internal const string Distraction =
            "\"distraction\": { \"near_radius\": 0.8, \"near_weight\": { \"tower\": 1.0, \"house\": 1.5, \"wall\": 0.3, \"gate\": 0.3 }, " +
            "\"hit_weight\": 1.0, \"fade_per_second\": 0.15, \"cooldown_seconds\": 6, \"give_up_path_cost\": 40, " +
            "\"raid_call_radius\": 0.8, \"raid_call_points\": 1.0, \"raid_call_chain_factor\": 0.5 }";

        private const string OneWalkerWave = "{ \"mix\": [ { \"type\": \"walker\", \"count\": 1 } ], \"spawn_rate\": 1 }";

        private static string OldFile(string waves) =>
            "{ \"walker\": { \"speed\": 1.2, \"body_scale\": 0.09, \"health\": 30, \"damage\": 5, \"attack_interval\": 1.0, \"attack_range\": 0.35 }, " +
            Rest + ", \"waves\": [ " + waves + " ] }";

        private static void AssertRefused(string json, string reasonPart)
        {
            var refused = Assert.Throws<FormatException>(() => WaveSet.Parse(json));
            StringAssert.Contains(reasonPart, refused.Message);
        }

        // ---- AC-4: every key ----

        [Test]
        public void FullFile_EveryKeyOfEveryType_IsRead()
        {
            WaveSet set = WaveSet.Parse(File(OneWalkerWave, strikesOf: "ram", strikes: "gates_walls"));
            for (int i = 0; i < Types.Length; i++)
            {
                UnitStats stats = set.Units[Types[i]];
                Assert.AreEqual(Types[i], stats.Type);
                Assert.AreEqual(Value(i, 0), stats.Speed, 1e-5f, Types[i] + " speed");
                Assert.AreEqual(Value(i, 1), stats.BodyScale, 1e-5f, Types[i] + " body_scale");
                Assert.AreEqual(Value(i, 2), stats.Health, 1e-5f, Types[i] + " health");
                Assert.AreEqual(Value(i, 3), stats.Armour, 1e-5f, Types[i] + " armour");
                Assert.AreEqual(Value(i, 4), stats.Damage, 1e-5f, Types[i] + " damage");
                Assert.AreEqual(Value(i, 5), stats.AttackInterval, 1e-5f, Types[i] + " attack_interval");
                Assert.AreEqual(Value(i, 6), stats.AttackRange, 1e-5f, Types[i] + " attack_range");
                Assert.AreEqual(Value(i, 7), stats.DistractionThreshold, 1e-5f, Types[i] + " distraction_threshold");
                Assert.AreEqual(Value(i, 8), stats.DistractionVariation, 1e-5f, Types[i] + " distraction_variation");
                Assert.AreEqual(Types[i] == "ram" ? UnitStrikes.GatesWalls : UnitStrikes.Any, stats.Strikes, Types[i] + " strikes");
                Assert.AreEqual(1f, stats.MinDamageAfterArmour, Types[i] + " armour_min_damage");
                Assert.AreEqual(Types[i] == "ram" ? 7.5f : 1f, stats.GateMultiplier, Types[i] + " gate_multiplier");
                Assert.AreEqual(Types[i] == "ram" ? 9.5f : 0f, stats.IdleGiveUpSeconds, Types[i] + " idle_give_up_seconds");
                Assert.AreEqual(Types[i] == "sapper" ? 33.5f : 0f, stats.BlastKeepDamage, Types[i] + " blast_keep_damage");
                Assert.AreEqual(Types[i] == "climber" ? 2.5f : 0f, stats.ClimbTimePerLevel, Types[i] + " climb_time_per_level");
                Assert.AreEqual(Types[i] == "archer", stats.Ranged, Types[i] + " attack");
            }
            Assert.IsFalse(set.LoadedOldFormat);
        }

        [Test]
        public void MixedWave_GroupsAndCountsAndRate_AreRead()
        {
            WaveSet set = WaveSet.Parse(File(
                "{ \"mix\": [ { \"type\": \"runner\", \"count\": 3 }, { \"type\": \"brute\", \"count\": 2 }, { \"type\": \"walker\", \"count\": 0 } ], \"spawn_rate\": 1.5 }"));
            WaveDefinition wave = set.Waves.Single();
            CollectionAssert.AreEqual(new[] { "runner", "brute", "walker" }, wave.Mix.Select(g => g.Type).ToArray());
            CollectionAssert.AreEqual(new[] { 3, 2, 0 }, wave.Mix.Select(g => g.Count).ToArray());
            Assert.AreEqual(5, wave.EnemyCount);
            Assert.AreEqual(1.5f, wave.SpawnRate);
        }

        // ---- AC-4: missing keys ----

        [Test]
        public void MissingNumberKey_OfAnyType_IsRefusedNamingIt()
        {
            foreach (string type in Types)
                foreach (string key in NumberKeys)
                    AssertRefused(File(OneWalkerWave, keyType: type, omitTypeKey: key), $"units.{type}.{key} is missing");
        }

        [Test]
        public void MissingStrikes_IsRefusedNamingIt()
        {
            AssertRefused(File(OneWalkerWave, keyType: "archer", omitTypeKey: "strikes"), "units.archer.strikes is missing");
        }

        [Test]
        public void MissingType_IsRefusedNamingIt()
        {
            AssertRefused(File(OneWalkerWave, omitType: "climber"), "units.climber is missing");
        }

        [Test]
        public void MissingArmourMinDamage_IsRefused()
        {
            AssertRefused(File(OneWalkerWave, withMinDamage: false), "armour_min_damage is missing");
        }

        [Test]
        public void MissingWaveKeys_AreRefusedNamingThem()
        {
            AssertRefused(File("{ \"mix\": [ { \"type\": \"walker\", \"count\": 1 } ] }"), "waves[0].spawn_rate is missing");
            AssertRefused(File("{ \"mix\": [ { \"count\": 1 } ], \"spawn_rate\": 1 }"), "waves[0].mix[0].type is missing");
            AssertRefused(File("{ \"mix\": [ { \"type\": \"walker\" } ], \"spawn_rate\": 1 }"), "waves[0].mix[0].count is missing");
            AssertRefused(File(OneWalkerWave + ", { \"spawn_rate\": 1 }"), "waves[1] has neither a mix nor an enemy_count");
            AssertRefused(File(""), "waves is missing or empty");
        }

        [Test]
        public void NoUnitsAndNoWalkerBlock_IsRefused()
        {
            AssertRefused("{ " + Rest + ", \"waves\": [ " + OneWalkerWave + " ] }", "units is missing");
        }

        // ---- AC-4: an unknown type name ----

        [Test]
        public void UnknownTypeInMix_IsRefusedWithTheKnownNames()
        {
            var refused = Assert.Throws<FormatException>(() => WaveSet.Parse(File(
                OneWalkerWave + ", { \"mix\": [ { \"type\": \"walker\", \"count\": 1 }, { \"type\": \"goblin\", \"count\": 2 } ], \"spawn_rate\": 1 }")));
            StringAssert.Contains("waves[1].mix[1].type \"goblin\" is not a unit type", refused.Message);
            StringAssert.Contains(string.Join(", ", Types), refused.Message);
        }

        [Test]
        public void UnknownStrikesValue_IsRefused()
        {
            AssertRefused(File(OneWalkerWave, strikesOf: "brute", strikes: "houses"), "units.brute.strikes \"houses\" is not");
        }

        // ---- AC-2: the old format ----

        [Test]
        public void OldFormat_LoadsAsWalkersWithALogLine()
        {
            LogAssert.Expect(LogType.Log, new Regex(@"^\[WaveData\] old format .*loaded as walkers"));
            WaveSet set = WaveSet.Parse(OldFile("{ \"enemy_count\": 4, \"spawn_rate\": 0.8 }, { \"enemy_count\": 7, \"spawn_rate\": 1.0 }"));
            Assert.IsTrue(set.LoadedOldFormat);
            CollectionAssert.AreEqual(new[] { "walker" }, set.Units.Types.ToArray());
            UnitStats walker = set.Units["walker"];
            Assert.AreEqual(1.2f, walker.Speed);
            Assert.AreEqual(0.09f, walker.BodyScale);
            Assert.AreEqual(30f, walker.Health);
            Assert.AreEqual(5f, walker.Damage);
            Assert.AreEqual(1.0f, walker.AttackInterval);
            Assert.AreEqual(0.35f, walker.AttackRange);
            Assert.AreEqual(0f, walker.Armour);
            Assert.AreEqual(2, set.Waves.Length);
            Assert.AreEqual(4, set.Waves[0].EnemyCount);
            Assert.AreEqual(0.8f, set.Waves[0].SpawnRate);
            Assert.AreEqual("walker", set.Waves[1].Mix.Single().Type);
            Assert.AreEqual(7, set.Waves[1].Mix.Single().Count);
        }

        [Test]
        public void OldFormat_WaveNamingAnotherType_IsRefused()
        {
            AssertRefused(OldFile("{ \"mix\": [ { \"type\": \"brute\", \"count\": 1 } ], \"spawn_rate\": 1 }"), "an old-format file defines walkers only");
        }

        [Test]
        public void OldWaveForm_InNewFile_LoadsAsWalkersWithALogLine()
        {
            LogAssert.Expect(LogType.Log, new Regex(@"^\[WaveData\] old format \(waves of enemy_count\)"));
            WaveSet set = WaveSet.Parse(File("{ \"enemy_count\": 3, \"spawn_rate\": 1 }"));
            Assert.AreEqual("walker", set.Waves.Single().Mix.Single().Type);
            Assert.AreEqual(3, set.Waves.Single().EnemyCount);
        }

        // ---- AC-1 and AC-5: the shipped file ----

        [Test]
        public void ShippedFile_FivePresetWaves_MatchTheWalkerWavesBefore071()
        {
            // The values of the file before story 071 (commit bdb1e10): the presets must play the same.
            WaveSet set = WaveSet.Parse(System.IO.File.ReadAllText("Assets/Data/Waves/WaveData.json"));
            Assert.IsFalse(set.LoadedOldFormat);
            int[] counts = { 4, 7, 11, 16, 22 };
            float[] rates = { 0.8f, 1.0f, 1.3f, 1.6f, 2.0f };
            Assert.AreEqual(5, set.Waves.Length);
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual("walker", set.Waves[i].Mix.Single().Type, $"wave {i + 1}");
                Assert.AreEqual(counts[i], set.Waves[i].EnemyCount, $"wave {i + 1}");
                Assert.AreEqual(rates[i], set.Waves[i].SpawnRate, $"wave {i + 1}");
            }
            UnitStats walker = set.Units["walker"];
            Assert.AreEqual(1.2f, walker.Speed);
            Assert.AreEqual(0.09f, walker.BodyScale);
            Assert.AreEqual(30f, walker.Health);
            Assert.AreEqual(5f, walker.Damage);
            Assert.AreEqual(1.0f, walker.AttackInterval);
            Assert.AreEqual(0.35f, walker.AttackRange);
            Assert.AreEqual(0f, walker.Armour);
            foreach (string type in Types) Assert.IsTrue(set.Units.Has(type), type);
        }

        // ---- AC-3: armour ----

        [Test]
        public void Armour_ReducesEachHitByItsValue()
        {
            UnitStats brute = Stats("brute", armour: 2f);
            Assert.AreEqual(6f, brute.DamageAfterArmour(8f));
            Assert.AreEqual(1f, brute.DamageAfterArmour(3f));
        }

        [Test]
        public void Armour_NeverBelowMinimumDamage()
        {
            UnitStats brute = Stats("brute", armour: 2f);
            Assert.AreEqual(1f, brute.DamageAfterArmour(2f));
            Assert.AreEqual(1f, brute.DamageAfterArmour(1.5f));
            Assert.AreEqual(1f, Stats("ram", armour: 50f).DamageAfterArmour(12f));
        }

        [Test]
        public void Armour_NeverRaisesAHit()
        {
            Assert.AreEqual(0.5f, Stats("brute", armour: 2f).DamageAfterArmour(0.5f));
            foreach (float hit in new[] { 0.25f, 0.5f, 1f, 8f, 12f, 8f * 1.5f * 1.5f })
                Assert.AreEqual(hit, Stats("walker", armour: 0f).DamageAfterArmour(hit), "no armour leaves the hit whole");
        }

        // ---- AC-3: a mixed wave spawns each type with its own stats ----

        [Test]
        public void MixedWave_SpawnsEachTypeInMixOrder()
        {
            var wave = new WaveDefinition(new[] { new WaveGroup("runner", 2), new WaveGroup("brute", 1), new WaveGroup("walker", 0), new WaveGroup("archer", 2) }, 1f);
            CollectionAssert.AreEqual(new[] { "runner", "runner", "brute", "archer", "archer" },
                Enumerable.Range(0, wave.EnemyCount).Select(wave.TypeAt).ToArray());
        }

        [Test]
        public void MixedWave_EachUnitHasItsTypesSpeedHealthAndScale()
        {
            // WalkerVisual removes the primitive's collider with Destroy, which edit mode reports as an error: not this story's subject.
            LogAssert.ignoreFailingMessages = true;
            var roster = new UnitRoster(new[]
            {
                Stats("walker", speed: 1.2f, health: 30f, bodyScale: 0.09f),
                Stats("runner", speed: 2.4f, health: 14f, bodyScale: 0.075f),
                Stats("brute", speed: 0.7f, health: 80f, bodyScale: 0.12f, armour: 2f)
            });
            GridData grid = SquareGrid(3);
            var path = new EnemyPath(new[] { new PathStep(0, PathCellKind.Open, 0), new PathStep(1, PathCellKind.Open, 0) }, 1f);
            var parent = new GameObject("UnitRosterTests");
            try
            {
                var spawner = new WaveSpawner(roster, LookOf(), null, parent.transform, grid, strikes => path, (v, d, f) => { });
                spawner.StartWave(new WaveDefinition(new[] { new WaveGroup("runner", 1), new WaveGroup("brute", 1), new WaveGroup("walker", 1) }, 0f));
                spawner.Tick(0f); // rate 0: the whole wave at once
                Assert.AreEqual(3, spawner.Alive.Count);
                CollectionAssert.AreEqual(new[] { "runner", "brute", "walker" }, spawner.Alive.Select(w => w.Stats.Type).ToArray());
                foreach (Walker unit in spawner.Alive)
                {
                    UnitStats expected = roster[unit.Stats.Type];
                    Assert.AreSame(expected, unit.Stats);
                    // Standing on flat ground the body centre is one body scale up (two body scales tall).
                    Assert.AreEqual(expected.BodyScale, unit.transform.localPosition.y, 1e-5f, unit.Stats.Type + " scale");
                }

                // Health per type: one point short of it leaves each standing, the last point kills it.
                Walker runner = spawner.Alive[0], brute = spawner.Alive[1], walker = spawner.Alive[2];
                runner.TakeDamage(13f);
                walker.TakeDamage(29f);
                brute.TakeDamage(81f); // 79 after armour 2
                Assert.IsTrue(runner.IsAlive && walker.IsAlive && brute.IsAlive);
                runner.TakeDamage(1f);
                walker.TakeDamage(1f);
                brute.TakeDamage(2f); // armour would leave 0: the floor of 1 kills it
                Assert.IsFalse(runner.IsAlive, "runner, 14 health");
                Assert.IsFalse(walker.IsAlive, "walker, 30 health");
                Assert.IsFalse(brute.IsAlive, "brute, 80 health and armour 2");
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }

        // ---- helpers ----

        private static UnitStats Stats(string type, float speed = 1f, float health = 10f, float bodyScale = 0.1f, float armour = 0f) =>
            new UnitStats(type, speed, bodyScale, health, armour, 5f, 1f, 0.35f, UnitStrikes.Any, 1f, 0.2f, 1f);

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
