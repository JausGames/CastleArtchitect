using System;
using CastleArchitect.Building;
using NUnit.Framework;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Building
{
    /// <summary>
    /// Story 082: the repair price (<see cref="RepairRule"/>), the economy keys it reads (<see cref="EconomySettings"/>) and
    /// paying for repairs (<see cref="CreditLedger.TrySpend"/>). Prices are the balance review's starting values
    /// (<c>Assets/Data/Siege/EconomyData.json</c>): a ground tower costs 18, a ground wall 4, a level-1 tower 21.
    /// </summary>
    public class RepairCostTests
    {
        private static EconomySettings Economy(float repairFactor = 1f, int startingCredits = 250) =>
            new EconomySettings(baseCost: 10f, heightFactor: 1.25f, towerModifier: 8f, wallModifier: -6f,
                houseModifier: -2f, columnCost: 5, gatehouseCost: 25, waterCost: 2, startingCredits: startingCredits,
                waveIncome: 60, repairFactor: repairFactor, keepRepairValue: 100);

        private const string EconomyJson =
            "{ \"base_cost\": 10, \"height_factor\": 1.25, \"role_modifier\": { \"tower\": 8, \"wall\": -6, \"house\": -2 }," +
            " \"column_cost\": 5, \"gatehouse_cost\": 25, \"water_cost\": 2, \"starting_credits\": 250, \"wave_income\": 60," +
            " \"repair_factor\": 1.0, \"keep_repair_value\": 100 }";

        // ---- AC-1: the formula ----

        [TestCase(CellShape.Tower, 0, 0.7f, 6)]  // chipped: ceil(18 × 0.3) = ceil(5.4)
        [TestCase(CellShape.Tower, 0, 0.3f, 13)] // cracked: ceil(18 × 0.7) = ceil(12.6)
        [TestCase(CellShape.Wall, 0, 0.3f, 3)]   // ceil(4 × 0.7) = ceil(2.8)
        [TestCase(CellShape.Tower, 1, 0.5f, 11)] // a level-1 tower costs 21: ceil(10.5)
        [TestCase(CellShape.House, 0, 0.75f, 2)] // ceil(8 × 0.25)
        public void Cost_DamagedBlock_MatchesFormula(CellShape role, int level, float remaining, int expected)
        {
            Assert.AreEqual(expected, RepairRule.Cost(Economy(), role, level, remaining));
        }

        [Test]
        public void Cost_UndamagedBlock_IsFree()
        {
            Assert.AreEqual(0, RepairRule.Cost(Economy(), CellShape.Tower, 0, 1f));
        }

        [Test]
        public void Cost_DestroyedBlock_IsTheFullBlockCost()
        {
            Assert.AreEqual(18, RepairRule.Cost(Economy(), CellShape.Tower, 0, 0f));
        }

        [Test]
        public void Cost_FloatJustBelowHalf_DoesNotChargeAnExtraCredit()
        {
            // 0.49999997 is the float below 0.5: 18 × 0.50000003 = 9.0000005, which a bare ceil turns into 10.
            Assert.AreEqual(9, RepairRule.Cost(Economy(), CellShape.Tower, 0, 0.49999997f));
        }

        [Test]
        public void Cost_RepairFactorHalf_HalvesThePrice()
        {
            Assert.AreEqual(9, RepairRule.Cost(Economy(repairFactor: 0.5f), CellShape.Tower, 0, 0f));
        }

        [Test]
        public void Cost_RepairFactorZero_IsFree()
        {
            Assert.AreEqual(0, RepairRule.Cost(Economy(repairFactor: 0f), CellShape.Tower, 0, 0.1f));
        }

        // ---- Pieces with no block cost (balance review section 7) ----

        [TestCase(CellShape.Keep, 100)]
        [TestCase(CellShape.Gatehouse, 25)]
        [TestCase(CellShape.Column, 5)]
        [TestCase(CellShape.Gate, 0)]
        [TestCase(CellShape.Drawbridge, 0)]
        [TestCase(CellShape.Stair, 0)]
        public void PieceCost_NoBlockCost_UsesTheReportRule(CellShape role, int expected)
        {
            Assert.AreEqual(expected, RepairRule.PieceCost(Economy(), role, 0));
        }

        [Test]
        public void Cost_KeepAtFourFifths_IsAFifthOfKeepRepairValue()
        {
            Assert.AreEqual(20, RepairRule.Cost(Economy(), CellShape.Keep, 0, 0.8f));
        }

        // ---- Economy data ----

        [Test]
        public void Parse_EconomyJson_ReadsTheRepairKeys()
        {
            EconomySettings economy = EconomySettings.Parse(EconomyJson);
            Assert.AreEqual(1f, economy.RepairFactor);
            Assert.AreEqual(100, economy.KeepRepairValue);
            Assert.AreEqual(60, economy.WaveIncome);
        }

        [Test]
        public void Parse_WithoutRepairFactor_Throws()
        {
            Assert.Throws<FormatException>(() =>
                EconomySettings.Parse(EconomyJson.Replace(" \"repair_factor\": 1.0,", "")));
        }

        [Test]
        public void Parse_WithoutKeepRepairValue_Throws()
        {
            Assert.Throws<FormatException>(() =>
                EconomySettings.Parse(EconomyJson.Replace(", \"keep_repair_value\": 100", "")));
        }

        // ---- Paying for a repair ----

        [Test]
        public void TrySpend_Affordable_TakesTheCreditsAndRaisesTheEvent()
        {
            var ledger = new CreditLedger(Economy(startingCredits: 20));
            int raised = -1;
            ledger.CreditsChanged += credits => raised = credits;
            Assert.IsTrue(ledger.TrySpend(13));
            Assert.AreEqual(7, ledger.Credits);
            Assert.AreEqual(7, raised);
        }

        [Test]
        public void TrySpend_MoreThanTheCredits_IsRefusedAndTakesNothing()
        {
            var ledger = new CreditLedger(Economy(startingCredits: 5));
            Assert.IsFalse(ledger.TrySpend(6));
            Assert.AreEqual(5, ledger.Credits);
        }

        [Test]
        public void TrySpend_ExactlyTheCredits_LeavesZero()
        {
            var ledger = new CreditLedger(Economy(startingCredits: 6));
            Assert.IsTrue(ledger.TrySpend(6));
            Assert.AreEqual(0, ledger.Credits);
        }

        [Test]
        public void TrySpend_Negative_Throws()
        {
            var ledger = new CreditLedger(Economy());
            Assert.Throws<ArgumentOutOfRangeException>(() => ledger.TrySpend(-1));
        }
    }
}
