using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Tests.Siege
{
    /// <summary>
    /// Story 085: the boss wave challenges. Each is met and missed on a staged wave (AC-1): units killed at chosen times, towers
    /// and houses destroyed through the health model. The draw is the same for a run seed and skips what cannot be failed (AC-4),
    /// the bonus is paid exactly once and before the wave income, so interest counts it (AC-3), and the result survives the run
    /// save. Runs on a regular square grid.
    /// </summary>
    public class ChallengeTests
    {
        private const string EconomyDataPath = "Assets/Data/Siege/EconomyData.json";
        private const string RewardDataPath = "Assets/Data/Siege/RewardData.json";
        private const int Size = 8;
        private const int Side = Size + 1;
        private const string KeepId = "keep";
        private const string BlockId = "wall";
        private const int Enemies = 3;
        private const float KillSeconds = 30f;
        private const int Bonus = 100;
        private const int Credits = 50;
        private const int Income = 60;
        private const int RunSeed = 424242;
        private const int BossEvery = 5;
        private static readonly DateTime SavedAt = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

        private static VertexAddress At(int x, int y, int level = 0) => new VertexAddress(y * Side + x, level);

        private static readonly VertexAddress Tower = At(6, 1);
        private static readonly VertexAddress House = At(2, 6);          // the middle of a cross of five blocks
        private static readonly VertexAddress HouseNeighbour = At(3, 6); // a wall of that cross

        // ---- Fixtures ----

        private static EconomySettings Economy(int startingCredits = Credits) =>
            new EconomySettings(baseCost: 10f, heightFactor: 1.25f, towerModifier: 8f, wallModifier: -6f,
                houseModifier: -2f, columnCost: 5, gatehouseCost: 25, waterCost: 2, startingCredits: startingCredits,
                waveIncome: Income, repairFactor: 1f, keepRepairValue: 100, challengeBonus: Bonus,
                challengeKillSeconds: KillSeconds);

        private static HealthSettings Health() =>
            new HealthSettings(gate: 25f, wall: 60f, tower: 80f, house: 40f, keep: 150f, column: 30f,
                chipBelowFraction: 0.8f, crackBelowFraction: 0.4f, gatehouse: 60f,
                keepGrowth: new KeepSettings(storeyBlocks: 1000, maxStoreys: 1, healthPerStorey: 0f),
                batter: new BatterSettings(height: 0, width: 0f, healthBonus: 0f), stair: 20f, drawbridge: 30f);

        private static GridData CreateGrid()
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++)
                    vertices[y * Side + x] = new Vector2(x, y);
            var quads = new int[Size * Size][];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int v = y * Side + x;
                    quads[y * Size + x] = new[] { v, v + 1, v + Side + 1, v + Side };
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private sealed class Board
        {
            public GridData Grid;
            public VertexCastleState Castle;
            public HealthModel Health;
            public CreditLedger Ledger;

            public GridIdentity Identity => GridIdentity.From(Grid, null, Vector2Int.zero);

            public SaveLoadRules Rules => SaveLoadRules.For(Castle, Grid.Vertices.Count, Identity, id => id == BlockId);

            public void Place(VertexAddress at) => Assert.IsTrue(Castle.TryPlace(at, BlockId), "fixture: place " + at);

            public void Destroy(VertexAddress at) =>
                Assert.IsTrue(Health.Damage(at, Health.MaxHealthOf(at)), "fixture: destroy " + at);

            public RunParts Parts(ChallengeResult? challenge) => new RunParts
            {
                Seed = RunSeed, Castle = Castle, Board = Identity, Phase = SavedRunPhase.Review, WaveIndex = BossEvery,
                Ledger = Ledger, Health = Health, Challenge = challenge
            };
        }

        // The keep alone.
        private static Board Bare()
        {
            GridData grid = CreateGrid();
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId,
                At(Size / 2, Size / 2).VertexIndex);
            return new Board
            {
                Grid = grid, Castle = castle, Health = new HealthModel(castle, Health()), Ledger = new CreditLedger(Economy())
            };
        }

        private static Board WithTower()
        {
            Board board = Bare();
            board.Place(Tower);
            return board;
        }

        private static Board WithHouse()
        {
            Board board = Bare();
            board.Place(House);
            foreach (int next in board.Castle.Topology.GetVertexNeighbors(House.VertexIndex))
                board.Place(new VertexAddress(next, 0));
            Assert.AreEqual(CellShape.House, board.Castle.Classify(House), "fixture: the middle block is a house");
            return board;
        }

        private static Board WithTowerAndHouse()
        {
            Board board = WithHouse();
            board.Place(Tower);
            Assert.AreEqual(CellShape.Tower, board.Castle.Classify(Tower), "fixture: the lone block is a tower");
            return board;
        }

        private static BossChallenge Watch(ChallengeKind kind, Board board) =>
            new BossChallenge(kind, board.Castle, Enemies, KillSeconds, Bonus);

        // A staged wave: kill one unit at each of the given times, in seconds from the start of Test.
        private static void KillAt(BossChallenge challenge, params float[] times)
        {
            float now = 0f;
            foreach (float time in times)
            {
                challenge.Tick(time - now);
                now = time;
                challenge.EnemyKilled();
            }
        }

        private static RewardSettings Rewards() =>
            RewardSettings.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(RewardDataPath).text);

        private static string EconomyJson() => AssetDatabase.LoadAssetAtPath<TextAsset>(EconomyDataPath).text;

        // ---- AC-1: kill every enemy in time ----

        [Test]
        public void KillInTime_LastKillOnTheLimit_Met()
        {
            Board board = Bare();
            BossChallenge challenge = Watch(ChallengeKind.KillInTime, board);
            KillAt(challenge, 5f, 10f, KillSeconds);

            Assert.IsTrue(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        [Test]
        public void KillInTime_TimePassesAfterTheLastKill_StillMet()
        {
            Board board = Bare();
            BossChallenge challenge = Watch(ChallengeKind.KillInTime, board);
            KillAt(challenge, 1f, 2f, 3f);
            challenge.Tick(KillSeconds * 2f);

            Assert.IsTrue(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        [Test]
        public void KillInTime_LastKillAfterTheLimit_Missed()
        {
            Board board = Bare();
            BossChallenge challenge = Watch(ChallengeKind.KillInTime, board);
            KillAt(challenge, 5f, 10f, KillSeconds + 0.5f);

            Assert.IsFalse(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        [Test]
        public void KillInTime_OneEnemyNotKilled_Missed()
        {
            Board board = Bare();
            BossChallenge challenge = Watch(ChallengeKind.KillInTime, board);
            KillAt(challenge, 5f, 10f); // the third left the field alive

            Assert.IsFalse(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        // ---- AC-1: lose no tower ----

        [Test]
        public void LoseNoTower_TowerDamagedButStanding_Met()
        {
            Board board = WithTowerAndHouse();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoTower, board);
            board.Health.Damage(Tower, 0.9f * board.Health.MaxHealthOf(Tower));
            board.Destroy(House); // losing something else does not matter

            Assert.IsTrue(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        [Test]
        public void LoseNoTower_TowerDestroyed_Missed()
        {
            Board board = WithTower();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoTower, board);
            board.Destroy(Tower);

            Assert.IsFalse(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        // ---- AC-1: lose no house ----

        [Test]
        public void LoseNoHouse_HouseDamagedButStanding_Met()
        {
            Board board = WithTowerAndHouse();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoHouse, board);
            board.Health.Damage(House, 0.9f * board.Health.MaxHealthOf(House));
            board.Destroy(Tower);

            Assert.IsTrue(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        [Test]
        public void LoseNoHouse_NeighbourFallsAndHouseBecomesWall_Met()
        {
            Board board = WithHouse();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoHouse, board);
            board.Destroy(HouseNeighbour);
            Assert.AreNotEqual(CellShape.House, board.Castle.Classify(House), "fixture: no longer a house shape");

            Assert.IsTrue(challenge.Settle(board.Castle, board.Ledger).Met, "the block still stands");
        }

        [Test]
        public void LoseNoHouse_HouseDestroyed_Missed()
        {
            Board board = WithHouse();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoHouse, board);
            board.Destroy(House);

            Assert.IsFalse(challenge.Settle(board.Castle, board.Ledger).Met);
        }

        // ---- AC-4: the draw ----

        [Test]
        public void DrawOrder_PinnedSeed_GivesThePinnedOrder()
        {
            CollectionAssert.AreEqual(
                new[] { ChallengeKind.KillInTime, ChallengeKind.LoseNoTower, ChallengeKind.LoseNoHouse },
                BossChallenge.DrawOrder(RunSeed, 5));
            CollectionAssert.AreEqual(
                new[] { ChallengeKind.LoseNoHouse, ChallengeKind.KillInTime, ChallengeKind.LoseNoTower },
                BossChallenge.DrawOrder(RunSeed, 10));
        }

        [Test]
        public void DrawOrder_EveryBossWave_HoldsEachChallengeOnceAndEachLeadsSomewhere()
        {
            var leaders = new HashSet<ChallengeKind>();
            for (int wave = BossEvery; wave <= 100; wave += BossEvery)
            {
                IReadOnlyList<ChallengeKind> order = BossChallenge.DrawOrder(RunSeed, wave);
                CollectionAssert.AreEquivalent(Enum.GetValues(typeof(ChallengeKind)), order, "wave " + wave);
                leaders.Add(order[0]);
            }

            Assert.AreEqual(3, leaders.Count);
        }

        [Test]
        public void Draw_EveryChallengeCanFail_TakesTheFirstOfTheOrder()
        {
            Board board = WithTowerAndHouse();

            for (int wave = BossEvery; wave <= 50; wave += BossEvery)
                Assert.AreEqual(BossChallenge.DrawOrder(RunSeed, wave)[0], BossChallenge.Draw(RunSeed, wave, board.Castle));
        }

        [Test]
        public void Draw_NoTowerAndNoHouse_IsTheKillTimer()
        {
            Board board = Bare();

            for (int wave = BossEvery; wave <= 50; wave += BossEvery)
                Assert.AreEqual(ChallengeKind.KillInTime, BossChallenge.Draw(RunSeed, wave, board.Castle), "wave " + wave);
        }

        [Test]
        public void Draw_NoHouse_SkipsToTheNextInTheOrder()
        {
            Board board = WithTower();

            // Wave 10 of this seed prefers the house, then the kill timer.
            Assert.AreEqual(ChallengeKind.KillInTime, BossChallenge.Draw(RunSeed, 10, board.Castle));
        }

        [Test]
        public void Draw_HouseBuiltAfterwards_ReturnsToTheOrdersFirst()
        {
            Board board = WithTower();
            ChallengeKind without = BossChallenge.Draw(RunSeed, 10, board.Castle);
            board.Place(House);
            foreach (int next in board.Castle.Topology.GetVertexNeighbors(House.VertexIndex))
                board.Place(new VertexAddress(next, 0));

            Assert.AreEqual(ChallengeKind.KillInTime, without);
            Assert.AreEqual(ChallengeKind.LoseNoHouse, BossChallenge.Draw(RunSeed, 10, board.Castle));
        }

        [Test]
        public void CanFail_KeepAlone_OnlyTheKillTimer()
        {
            Board board = Bare();

            Assert.IsTrue(BossChallenge.CanFail(ChallengeKind.KillInTime, board.Castle));
            Assert.IsFalse(BossChallenge.CanFail(ChallengeKind.LoseNoTower, board.Castle));
            Assert.IsFalse(BossChallenge.CanFail(ChallengeKind.LoseNoHouse, board.Castle));
        }

        // ---- AC-3: paid exactly once, before the wave rewards ----

        [Test]
        public void Settle_MetTwice_PaysOnce()
        {
            Board board = WithTower();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoTower, board);

            ChallengeResult first = challenge.Settle(board.Castle, board.Ledger);
            ChallengeResult second = challenge.Settle(board.Castle, board.Ledger);

            Assert.AreEqual(Bonus, first.Bonus);
            Assert.AreEqual(Bonus, second.Bonus, "the same result");
            Assert.AreEqual(Credits + Bonus, board.Ledger.Credits);
        }

        [Test]
        public void Settle_Missed_PaysAndTakesNothing()
        {
            Board board = WithTower();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoTower, board);
            board.Destroy(Tower);

            ChallengeResult result = challenge.Settle(board.Castle, board.Ledger);

            Assert.AreEqual(0, result.Bonus);
            Assert.AreEqual(Credits, board.Ledger.Credits);
        }

        [Test]
        public void WaveRewardPay_MetChallenge_InterestCountsTheBonus()
        {
            Board board = WithTower();
            var rewards = new RunRewards(Rewards());
            rewards.Set("interest", 1);
            int withBonus = rewards.WaveIncome(Income, Credits + Bonus);
            Assert.Greater(withBonus, rewards.WaveIncome(Income, Credits), "fixture: the bonus moves the interest");

            int income = WaveRewardPay.Pay(board.Health, board.Ledger, rewards, Watch(ChallengeKind.LoseNoTower, board),
                board.Castle);

            Assert.AreEqual(withBonus, income);
            Assert.AreEqual(Credits + Bonus + withBonus, board.Ledger.Credits);
        }

        [Test]
        public void WaveRewardPay_ChallengeAlreadySettled_PaysTheIncomeOnly()
        {
            Board board = WithTower();
            BossChallenge challenge = Watch(ChallengeKind.LoseNoTower, board);
            challenge.Settle(board.Castle, board.Ledger);

            WaveRewardPay.Pay(board.Health, board.Ledger, null, challenge, board.Castle);

            Assert.AreEqual(Credits + Bonus + Income, board.Ledger.Credits);
        }

        // ---- Settings ----

        [Test]
        public void Parse_EconomyDataFile_HasChallenges()
        {
            EconomySettings economy = EconomySettings.Parse(EconomyJson());

            Assert.IsTrue(economy.HasChallenges);
            Assert.Greater(economy.ChallengeBonus, 0);
            Assert.Greater(economy.ChallengeKillSeconds, 0f);
        }

        [Test]
        public void Parse_NoChallengesBlock_HasNoChallenges()
        {
            string json = Regex.Replace(EconomyJson(), ",\\s*\"challenges\"\\s*:\\s*\\{[^}]*\\}", string.Empty);
            StringAssert.DoesNotContain("challenges", json, "fixture: the block is gone");

            Assert.IsFalse(EconomySettings.Parse(json).HasChallenges);
        }

        [Test]
        public void Parse_ChallengesBlockWithoutKillSeconds_Throws()
        {
            string json = EconomyJson().Replace("\"kill_seconds\"", "\"kill_secs\"");

            Assert.Throws<FormatException>(() => EconomySettings.Parse(json));
        }

        [Test]
        public void WithRewards_ChallengeSettings_AreKept()
        {
            EconomySettings changed = Economy().WithRewards(0.5f, 0.5f);

            Assert.AreEqual(Bonus, changed.ChallengeBonus);
            Assert.AreEqual(KillSeconds, changed.ChallengeKillSeconds);
        }

        // ---- The run save ----

        [TestCase(ChallengeKind.LoseNoHouse, true, Bonus)]
        [TestCase(ChallengeKind.KillInTime, false, 0)]
        public void RunSave_ChallengeResult_ComesBackWithoutPayingAgain(ChallengeKind kind, bool met, int paid)
        {
            Board played = WithHouse();
            played.Ledger.AddCredits(paid);
            string json = RunAutosave.Write(played.Parts(new ChallengeResult(kind, met, paid)), SavedAt);
            Board resumed = Bare();

            RunLoadResult save = RunAutosave.Read(json, resumed.Rules, null);
            Assert.IsTrue(save.Success, save.Message);
            RunAutosave.Apply(save, resumed.Parts(null), null);

            Assert.IsTrue(save.Challenge.HasValue);
            Assert.AreEqual(kind, save.Challenge.Value.Kind);
            Assert.AreEqual(met, save.Challenge.Value.Met);
            Assert.AreEqual(paid, save.Challenge.Value.Bonus);
            Assert.AreEqual(Credits + paid, resumed.Ledger.Credits, "the saved credits, the bonus once");
        }

        [Test]
        public void RunSave_NoChallenge_HasNone()
        {
            Board board = Bare();

            RunLoadResult save = RunAutosave.Read(RunAutosave.Write(board.Parts(null), SavedAt), board.Rules, null);

            Assert.IsTrue(save.Success, save.Message);
            Assert.IsFalse(save.Challenge.HasValue);
        }

        [TestCase("\"challenge_kind\": \"LoseNoMoat\"")]
        [TestCase("\"challenge_kind\": \"1\"")]
        [TestCase("\"challenge_paid\": -1")]
        [TestCase("\"challenge_met\": false")] // missed, yet paid
        public void RunSave_BadChallengeField_IsRefusedWhole(string entry)
        {
            Board board = Bare();
            string json = RunAutosave.Write(board.Parts(new ChallengeResult(ChallengeKind.LoseNoTower, true, Bonus)), SavedAt);
            string key = entry.Substring(0, entry.IndexOf(':'));
            Match field = new Regex(Regex.Escape(key) + ":\\s*(\"[^\"]*\"|-?[0-9]+|true|false)").Match(json);
            Assert.IsTrue(field.Success, "fixture: the save has " + key);
            json = json.Substring(0, field.Index) + entry + json.Substring(field.Index + field.Length);

            RunLoadResult save = RunAutosave.Read(json, board.Rules, null);

            Assert.IsFalse(save.Success, entry + " should refuse");
            Assert.AreEqual(RunAutosave.DamagedMessage, save.Message);
        }
    }
}
