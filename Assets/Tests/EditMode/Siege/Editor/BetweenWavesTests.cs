using System.Collections.Generic;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using NUnit.Framework;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Siege
{
    /// <summary>
    /// Story 082: damage that carries between Siege waves. Repairs and rubble (<see cref="HealthModel.Repair"/>,
    /// <see cref="HealthModel.ClearRubble"/>, <see cref="BetweenWaves"/>), the endless wave index and the score with its best
    /// (<see cref="SiegeRun"/>), and the end of run lighting. Runs on a regular square grid with the balance review's prices
    /// and WaveData.json's health (tower 80, keep 150), so every number is exact.
    /// </summary>
    public class BetweenWavesTests
    {
        private const int Size = 13;
        private const int Side = Size + 1;
        private const int Centre = Size / 2 + 1;
        private const string KeepId = "keep";
        private const string BlockId = "wall";
        private const float TowerHealth = 80f;
        private const float KeepHealth = 150f;

        private static int V(int x, int y) => y * Side + x;

        private static VertexAddress At(int x, int y, int level = 0) => new VertexAddress(V(x, y), level);

        // ---- Fixtures ----

        private static EconomySettings Economy() =>
            new EconomySettings(baseCost: 10f, heightFactor: 1.25f, towerModifier: 8f, wallModifier: -6f,
                houseModifier: -2f, columnCost: 5, gatehouseCost: 25, waterCost: 2, startingCredits: 250,
                waveIncome: 60, repairFactor: 1f, keepRepairValue: 100);

        // WaveData.json's health; one keep storey and no batter bonus, so full health never moves under the tests.
        private static HealthSettings Health() =>
            new HealthSettings(gate: 25f, wall: 60f, tower: TowerHealth, house: 40f, keep: KeepHealth, column: 30f,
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

        private sealed class Run
        {
            public VertexCastleState Castle;
            public HealthModel Health;
            public CreditLedger Ledger;
            public BetweenWaves Mending;
        }

        // A castle with lone towers at the given points, bought through the ledger, and the wave started (all faced).
        private static Run NewRun(int credits, params VertexAddress[] towers)
        {
            GridData grid = CreateGrid();
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(Centre, Centre));
            var ledger = new CreditLedger(Economy());
            foreach (VertexAddress tower in towers)
                Assert.IsTrue(ledger.TryApply(castle, c => c.TryPlace(tower, BlockId), out _), "fixture tower should apply");
            ledger.MarkWaveFaced(castle);
            // Leave exactly `credits` to pay repairs with.
            Assert.IsTrue(ledger.TrySpend(ledger.Credits), "fixture: empty the ledger");
            ledger.AddCredits(credits);
            var health = new HealthModel(castle, Health());
            return new Run { Castle = castle, Health = health, Ledger = ledger, Mending = new BetweenWaves(health, ledger) };
        }

        private static readonly VertexAddress TowerA = At(2, 2);
        private static readonly VertexAddress TowerB = At(10, 2);
        private static readonly VertexAddress TowerC = At(2, 10);

        // ---- AC-1: repair price and full health ----

        [TestCase(0.3f, 6, DamageTier.Chip)]   // ceil(18 × 0.3)
        [TestCase(0.7f, 13, DamageTier.Crack)] // ceil(18 × 0.7)
        public void TryRepair_DamagedTower_PaysTheFormulaAndRestoresFullHealth(float damage, int price, DamageTier tier)
        {
            Run run = NewRun(100, TowerA);
            run.Health.Damage(TowerA, damage * TowerHealth);
            Assert.AreEqual(tier, run.Health.TierAt(TowerA), "fixture tier");

            Assert.AreEqual(price, run.Mending.RepairPrice(TowerA), "shown price");
            Assert.IsTrue(run.Mending.TryRepair(TowerA, out int paid));

            Assert.AreEqual(price, paid);
            Assert.AreEqual(100 - price, run.Ledger.Credits);
            Assert.AreEqual(1f, run.Health.FractionAt(TowerA));
            Assert.AreEqual(DamageTier.None, run.Health.TierAt(TowerA));
        }

        [Test]
        public void Repair_DamagedTower_RaisesHealthChangedSoTheMarksRedraw()
        {
            Run run = NewRun(100, TowerA);
            run.Health.Damage(TowerA, 0.5f * TowerHealth);
            var changed = new List<VertexAddress>();
            run.Health.HealthChanged += vertex => changed.Add(vertex);

            Assert.IsTrue(run.Health.Repair(TowerA));

            CollectionAssert.AreEqual(new[] { TowerA }, changed);
        }

        [Test]
        public void TryRepair_NotEnoughCredits_IsRefusedAndTheBlockStaysDamaged()
        {
            Run run = NewRun(12, TowerA);
            run.Health.Damage(TowerA, 0.7f * TowerHealth); // 13 to repair

            Assert.IsFalse(run.Mending.TryRepair(TowerA, out int price));

            Assert.AreEqual(13, price);
            Assert.AreEqual(12, run.Ledger.Credits);
            Assert.IsTrue(run.Health.IsDamaged(TowerA));
        }

        [Test]
        public void TryRepair_UndamagedTower_IsRefusedAndFree()
        {
            Run run = NewRun(100, TowerA);
            Assert.IsFalse(run.Mending.TryRepair(TowerA, out int price));
            Assert.AreEqual(0, price);
            Assert.AreEqual(100, run.Ledger.Credits);
        }

        [Test]
        public void TryRepair_DamagedKeep_PaysKeepRepairValueShare()
        {
            Run run = NewRun(100);
            VertexAddress keep = run.Castle.KeepVertex;
            run.Health.Damage(keep, 0.2f * KeepHealth);

            Assert.IsTrue(run.Mending.TryRepair(keep, out int price));

            Assert.AreEqual(20, price); // ceil(100 × 0.2)
            Assert.AreEqual(KeepHealth, run.Health.KeepHealth);
        }

        [Test]
        public void TryRepairAll_EnoughCredits_PaysTheSumAndRepairsEverything()
        {
            Run run = NewRun(100, TowerA, TowerB);
            run.Health.Damage(TowerA, 0.3f * TowerHealth);
            run.Health.Damage(TowerB, 0.7f * TowerHealth);
            Assert.AreEqual(19, run.Mending.RepairAllPrice(), "6 + 13");

            Assert.IsTrue(run.Mending.TryRepairAll(out int price));

            Assert.AreEqual(19, price);
            Assert.AreEqual(81, run.Ledger.Credits);
            Assert.AreEqual(0, run.Mending.DamagedCount);
        }

        [Test]
        public void TryRepairAll_ShortOfTheSum_RepairsNothing()
        {
            Run run = NewRun(18, TowerA, TowerB);
            run.Health.Damage(TowerA, 0.3f * TowerHealth);
            run.Health.Damage(TowerB, 0.7f * TowerHealth);

            Assert.IsFalse(run.Mending.TryRepairAll(out int price));

            Assert.AreEqual(19, price);
            Assert.AreEqual(18, run.Ledger.Credits);
            Assert.AreEqual(2, run.Mending.DamagedCount);
        }

        // ---- AC-2: rubble ----

        [Test]
        public void ClearRubble_DestroyedTower_IsFreeAndLeavesBareGround()
        {
            Run run = NewRun(50, TowerA);
            Assert.IsTrue(run.Health.Damage(TowerA, TowerHealth), "fixture: destroyed");
            Assert.AreEqual(1, run.Mending.RubbleCount);
            var changed = new List<VertexAddress>();
            run.Health.HealthChanged += vertex => changed.Add(vertex);

            Assert.IsTrue(run.Mending.ClearRubble(TowerA));

            Assert.AreEqual(50, run.Ledger.Credits);
            Assert.AreEqual(0, run.Mending.RubbleCount);
            Assert.AreEqual(DamageTier.None, run.Health.TierAt(TowerA));
            Assert.IsFalse(run.Castle.Contains(TowerA));
            CollectionAssert.AreEqual(new[] { TowerA }, changed);
        }

        [Test]
        public void ClearRubble_NoRubble_ReturnsFalse()
        {
            Run run = NewRun(50, TowerA);
            Assert.IsFalse(run.Mending.ClearRubble(TowerA));
        }

        [Test]
        public void Rebuild_OnRubble_CostsFullPriceAndRefundsUntilItFacesAWave()
        {
            Run run = NewRun(50, TowerA);
            run.Health.Damage(TowerA, TowerHealth);
            run.Ledger.MarkWaveFaced(run.Castle); // the wave ends: the destroyed tower is forgotten

            Assert.IsTrue(run.Ledger.TryApply(run.Castle, c => c.TryPlace(TowerA, BlockId), out EditQuote rebuild));

            Assert.AreEqual(18, rebuild.Price, "full price of a ground tower");
            Assert.AreEqual(32, run.Ledger.Credits);
            Assert.IsFalse(run.Health.IsRubble(TowerA), "rebuilding clears the rubble");
            Assert.AreEqual(-18, run.Ledger.Quote(run.Castle, c => c.TryRemove(TowerA)).Price, "new: fully refundable");
            run.Ledger.MarkWaveFaced(run.Castle); // the next wave
            Assert.AreEqual(0, run.Ledger.Quote(run.Castle, c => c.TryRemove(TowerA)).Price, "faced a wave: no refund");
        }

        // ---- The mend tool's target ----

        [Test]
        public void TryFindTarget_UpperBlockOfADamagedStack_FindsTheGroundPoint()
        {
            Run run = NewRun(100, TowerA);
            Assert.IsTrue(run.Castle.TryPlace(At(2, 2, 1), BlockId), "fixture: second level");
            run.Health.Damage(TowerA, 0.3f * TowerHealth);

            Assert.IsTrue(run.Mending.TryFindTarget(At(2, 2, 1), At(2, 2, 2), run.Castle.KeepVertex, out VertexAddress target));

            Assert.AreEqual(TowerA, target);
        }

        [Test]
        public void TryFindTarget_FreeGroundOverRubble_FindsTheRubble()
        {
            Run run = NewRun(100, TowerA);
            run.Health.Damage(TowerA, TowerHealth);

            Assert.IsTrue(run.Mending.TryFindTarget(null, TowerA, run.Castle.KeepVertex, out VertexAddress target));

            Assert.AreEqual(TowerA, target);
        }

        [Test]
        public void TryFindTarget_UndamagedTower_FindsNothing()
        {
            Run run = NewRun(100, TowerA, TowerC);
            run.Health.Damage(TowerC, 0.3f * TowerHealth);
            Assert.IsFalse(run.Mending.TryFindTarget(TowerA, At(2, 2, 1), run.Castle.KeepVertex, out _));
        }

        // ---- AC-3: endless waves and the run's end ----

        [TestCase(0, 0)]
        [TestCase(4, 4)]
        [TestCase(5, 4)]
        [TestCase(6, 4)]
        [TestCase(99, 4)]
        public void PresetIndex_PastThePreset_RepeatsTheLastWave(int waveIndex, int expected)
        {
            Assert.AreEqual(expected, SiegeRun.PresetIndex(waveIndex, 5));
        }

        [Test]
        public void WaveSurvived_SixTimes_ScoresSix()
        {
            var run = new SiegeRun(new MemoryBestScoreStore());
            for (int i = 0; i < 6; i++) run.WaveSurvived();
            Assert.AreEqual(6, run.WavesSurvived);
        }

        [Test]
        public void End_AboveTheBest_IsANewBestAndSavesIt()
        {
            var store = new MemoryBestScoreStore(4);
            var run = new SiegeRun(store);
            for (int i = 0; i < 6; i++) run.WaveSurvived();

            run.End();

            Assert.IsTrue(run.NewBest);
            Assert.AreEqual(6, run.Best);
            Assert.AreEqual(6, store.Load());
        }

        [Test]
        public void End_BelowTheBest_KeepsTheBest()
        {
            var store = new MemoryBestScoreStore(9);
            var run = new SiegeRun(store);
            for (int i = 0; i < 3; i++) run.WaveSurvived();

            run.End();

            Assert.IsFalse(run.NewBest);
            Assert.AreEqual(9, run.Best);
            Assert.AreEqual(9, store.Load());
        }

        [Test]
        public void End_EqualToTheBest_IsNoNewBest()
        {
            var run = new SiegeRun(new MemoryBestScoreStore(3));
            for (int i = 0; i < 3; i++) run.WaveSurvived();
            run.End();
            Assert.IsFalse(run.NewBest);
            Assert.AreEqual(3, run.Best);
        }

        [Test]
        public void End_ThenWaveSurvived_Throws()
        {
            var run = new SiegeRun(new MemoryBestScoreStore());
            run.End();
            Assert.Throws<System.InvalidOperationException>(() => run.WaveSurvived());
        }

        // ---- AC-4: the best outlives the run ----

        [Test]
        public void NextRun_SameStore_StartsWithTheSavedBest()
        {
            var store = new MemoryBestScoreStore();
            var first = new SiegeRun(store);
            for (int i = 0; i < 7; i++) first.WaveSurvived();
            first.End();

            var second = new SiegeRun(store);

            Assert.AreEqual(7, second.Best);
            Assert.AreEqual(0, second.WavesSurvived);
        }

        [Test]
        public void LightingState_RunOver_IsTheLoseLighting()
        {
            Assert.AreEqual(SiegePhaseLighting.LoseId, SiegePhaseLighting.StateId(GamePhase.Review, SiegeEndState.RunOver));
        }
    }
}
