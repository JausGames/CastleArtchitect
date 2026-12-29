using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using CastleArchitect.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Siege
{
    /// <summary>
    /// Story 083: rewards, pick 1 of 3. Every reward of <c>RewardData.json</c> applies, stacks as listed and ends after its duration
    /// (AC-1); offers never repeat a reward or show one that cannot apply (AC-2); rerolls cost what the picker shows (AC-3); offers are
    /// the same for a run seed (AC-4); rewards switch from outside (AC-5); the picker fits the width it is given (AC-6, the layout
    /// number; the screenshots are in the evidence folder). The data comes from the real file, so a changed value shows up here.
    /// </summary>
    public class RewardTests
    {
        private const string DataPath = "Assets/Data/Siege/RewardData.json";
        private const string TowerDataPath = "Assets/Data/Towers/TowerData.json";
        private const float Tolerance = 1e-4f;

        private static RewardSettings Settings() =>
            RewardSettings.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath).text);

        private static IEnumerable<string> RewardIds()
        {
            foreach (RewardDef def in Settings().Rewards) yield return def.Id;
        }

        // ---- The data file ----

        [Test]
        public void Parse_RealFile_ReadsTheWholeList()
        {
            RewardSettings settings = Settings();
            Assert.AreEqual(22, settings.Rewards.Count, "the owner's list (2026-12-23): 8 attack, 6 defence, 5 economy, 3 timed");
            Assert.AreEqual(3, settings.OfferSize);
            Assert.AreEqual(10, settings.RerollCost);
            Assert.AreEqual(10, settings.RerollStep);
            Assert.AreEqual(30, settings.InterestCap);
            foreach (RewardDef def in settings.Rewards)
            {
                StringAssert.DoesNotContain("{", def.Describe(), def.Id + " has an unfilled number in its text");
                Assert.IsNotEmpty(def.Name, def.Id);
                Assert.IsNotEmpty(def.Category, def.Id);
            }
        }

        [Test]
        public void Parse_UnknownEffectOrDuplicateId_Throws()
        {
            const string unknown = "{\"offer_size\":3,\"reroll_cost\":1,\"reroll_step\":1,\"interest_cap\":1,\"burn_tick_seconds\":0.5," +
                "\"rewards\":[{\"id\":\"a\",\"effect\":\"nope\",\"max_stacks\":1}]}";
            Assert.Throws<FormatException>(() => RewardSettings.Parse(unknown));
            const string twice = "{\"offer_size\":3,\"reroll_cost\":1,\"reroll_step\":1,\"interest_cap\":1,\"burn_tick_seconds\":0.5," +
                "\"rewards\":[{\"id\":\"a\",\"effect\":\"splash\",\"max_stacks\":1},{\"id\":\"a\",\"effect\":\"splash\",\"max_stacks\":1}]}";
            Assert.Throws<FormatException>(() => RewardSettings.Parse(twice));
        }

        // ---- AC-1: each reward applies, stacks as listed, ends after its duration ----

        // What a reward moves in the modifiers, read as one number.
        private static double Observe(RewardEffect effect, RewardModifiers m)
        {
            switch (effect)
            {
                case RewardEffect.TowerDamage:
                case RewardEffect.DoubleDamage: return m.DamageFactor;
                case RewardEffect.TowerRange: return m.RangeFactor;
                case RewardEffect.FireRate: return m.FireRateFactor;
                case RewardEffect.FireArrows: return m.BurnPerSecond;
                case RewardEffect.Splash: return m.SplashFraction;
                case RewardEffect.Piercing: return m.PierceBonus;
                case RewardEffect.DoubleShot: return m.DoubleShotFromLevel;
                case RewardEffect.FlankBonus: return m.FlankBonusAdd;
                case RewardEffect.WallHealth: return m.WallHealthFactor;
                case RewardEffect.GateHealth: return m.GateHealthFactor;
                case RewardEffect.Gatehouse: return m.GatehouseHealthAdd;
                case RewardEffect.BatterBonus: return m.BatterBonusAdd;
                case RewardEffect.KeepHealth: return m.KeepHealthPerStoreyAdd;
                case RewardEffect.ClimbLimit: return m.ClimbLimit;
                case RewardEffect.WaveIncome: return m.WaveIncomeAdd;
                case RewardEffect.Interest: return m.InterestFraction;
                case RewardEffect.RepairDiscount: return m.RepairFactor;
                case RewardEffect.HouseDiscount: return m.HouseCostFactor;
                case RewardEffect.RerollDiscount: return m.FreeRerolls;
                case RewardEffect.SlowUnits: return m.UnitSpeedFactor;
                case RewardEffect.FreeRepair: return m.FreeRepair ? 1 : 0;
                default: throw new ArgumentOutOfRangeException(nameof(effect));
            }
        }

        // What Observe reads with `stacks` of the reward, worked out from the data file's numbers independently of RunRewards.
        private static double Expected(RewardDef def, int stacks)
        {
            double v = def.Value, n = stacks;
            switch (def.Effect)
            {
                case RewardEffect.TowerDamage:
                case RewardEffect.DoubleDamage:
                case RewardEffect.TowerRange:
                case RewardEffect.FireRate:
                case RewardEffect.WallHealth:
                case RewardEffect.GateHealth: return 1 + v * n;
                case RewardEffect.FireArrows:
                case RewardEffect.Splash:
                case RewardEffect.Piercing:
                case RewardEffect.FlankBonus:
                case RewardEffect.Gatehouse:
                case RewardEffect.BatterBonus:
                case RewardEffect.KeepHealth:
                case RewardEffect.Interest: return v * n;
                case RewardEffect.WaveIncome:
                case RewardEffect.RerollDiscount: return Math.Round(v * n);
                case RewardEffect.DoubleShot: return stacks > 0 ? v : 0;
                case RewardEffect.ClimbLimit: return stacks > 0 ? v : int.MaxValue;
                case RewardEffect.RepairDiscount:
                case RewardEffect.HouseDiscount:
                case RewardEffect.SlowUnits: return stacks > 0 ? 1 - v : 1;
                case RewardEffect.FreeRepair: return stacks > 0 ? 1 : 0;
                default: throw new ArgumentOutOfRangeException();
            }
        }

        [TestCaseSource(nameof(RewardIds))]
        public void Take_EachReward_AppliesAndStacksAsListed(string id)
        {
            RunRewards rewards = new RunRewards(Settings());
            RewardDef def = rewards.Settings.Find(id);
            Assert.AreEqual(Expected(def, 0), Observe(def.Effect, rewards.Modifiers), Tolerance, id + " reads as no reward at the start");

            for (int stack = 1; stack <= def.MaxStacks; stack++)
            {
                Assert.IsTrue(rewards.Take(id), id + " take " + stack);
                Assert.AreEqual(stack, rewards.StacksOf(id));
                Assert.AreEqual(Expected(def, stack), Observe(def.Effect, rewards.Modifiers), Tolerance, id + " with " + stack + " stack(s)");
            }
            Assert.IsFalse(rewards.Take(id), id + " does not stack past its maximum of " + def.MaxStacks);
            Assert.IsFalse(rewards.CanTake(id));
            Assert.AreEqual(def.MaxStacks, rewards.StacksOf(id));
            Assert.AreNotEqual(Expected(def, 0), Observe(def.Effect, rewards.Modifiers), "the reward changes what it is meant to change");
        }

        [TestCaseSource(nameof(RewardIds))]
        public void WaveCleared_EachReward_LastsItsDurationAndThenEnds(string id)
        {
            RunRewards rewards = new RunRewards(Settings());
            RewardDef def = rewards.Settings.Find(id);
            Assert.IsTrue(rewards.Take(id));
            Assert.AreEqual(def.Waves, rewards.Active[0].WavesLeft, "waves shown on the reward");

            int waves = def.Timed ? def.Waves : 25;
            for (int wave = 1; wave <= waves; wave++)
            {
                if (def.Timed && wave == waves)
                {
                    Assert.AreEqual(1, rewards.Active[0].WavesLeft, id + " has its last wave to go");
                    CollectionAssert.AreEqual(new[] { id }, rewards.WaveCleared(), id + " ends with the wave it was for");
                }
                else rewards.WaveCleared();
            }

            if (def.Timed)
            {
                Assert.AreEqual(0, rewards.Active.Count, id + " is gone");
                Assert.AreEqual(Expected(def, 0), Observe(def.Effect, rewards.Modifiers), Tolerance, id + " no longer applies");
            }
            else
            {
                Assert.AreEqual(1, rewards.StacksOf(id), id + " lasts the whole run");
                Assert.AreEqual(Expected(def, 1), Observe(def.Effect, rewards.Modifiers), Tolerance);
            }
        }

        [Test]
        public void Take_TimedRewardAgain_StartsItsWavesOver()
        {
            var timed = new RewardDef("t", RewardEffect.SlowUnits, "For a few waves", "T", "", 0.2f, 0f, 2, 3);
            var rewards = new RunRewards(new RewardSettings(3, 10, 10, 30, 0.5f, new[] { timed }));
            rewards.Take("t");
            rewards.WaveCleared();
            Assert.AreEqual(2, rewards.Active[0].WavesLeft);

            rewards.Take("t");

            Assert.AreEqual(3, rewards.Active[0].WavesLeft, "a second pick lasts its full number of waves again");
            Assert.AreEqual(2, rewards.Active[0].Stacks);
        }

        [Test]
        public void Modifiers_VolleyAndDamageRewards_Multiply()
        {
            RunRewards rewards = new RunRewards(Settings());
            rewards.Set("tower_damage", 2);
            rewards.Set("double_damage", 1);
            Assert.AreEqual(1.16 * 2.0, rewards.Modifiers.DamageFactor, Tolerance, "(1 + 2 × 8 %) × double damage");
        }

        [Test]
        public void DamageFactorAgainst_Piercing_AppliesOnlyToTheTypesTheRewardNames()
        {
            RunRewards rewards = new RunRewards(Settings());
            rewards.Set("piercing", 2);
            RewardModifiers m = rewards.Modifiers;
            Assert.AreEqual(2.0f, m.DamageFactorAgainst("brute"), Tolerance, "+50 % twice");
            Assert.AreEqual(2.0f, m.DamageFactorAgainst("ram"), Tolerance);
            Assert.AreEqual(1.0f, m.DamageFactorAgainst("walker"), Tolerance);
            Assert.AreEqual(1.0f, m.DamageFactorAgainst("climber"), Tolerance);
        }

        [Test]
        public void WaveIncome_IncomeRewardsAndInterest_AddUpAndTheCapHolds()
        {
            RunRewards rewards = new RunRewards(Settings());
            Assert.AreEqual(60, rewards.WaveIncome(60, 500), "no reward: the plain wave income");

            rewards.Set("wave_income", 2);
            Assert.AreEqual(100, rewards.WaveIncome(60, 500), "60 + 2 × 20");

            rewards.Set("interest", 1);
            Assert.AreEqual(100 + 20, rewards.WaveIncome(60, 200), "10 % of 200 unspent credits");
            Assert.AreEqual(100 + 30, rewards.WaveIncome(60, 5000), "interest stops at interest_cap (30)");
            Assert.AreEqual(100 + 3, rewards.WaveIncome(60, 39), "rounded down");
        }

        // ---- AC-2: what an offer shows ----

        [Test]
        public void Offer_AnySeed_NeverShowsTheSameRewardTwiceNorOneThatCannotApply()
        {
            RewardSettings settings = Settings();
            for (int seed = -50; seed < 150; seed++)
            {
                var rewards = new RunRewards(settings);
                rewards.Set("interest", 1); // at its maximum: never offered again
                var offer = new RewardOffer(rewards, seed, 3, type => type != "climber"); // no climbers yet
                for (int round = 0; round < 5; round++)
                {
                    Assert.AreEqual(3, offer.Cards.Count);
                    CollectionAssert.AllItemsAreUnique(offer.Cards, "seed " + seed + " reroll " + round);
                    foreach (RewardDef card in offer.Cards)
                    {
                        Assert.AreNotEqual("climb_limit", card.Id, "climbers have not appeared (seed " + seed + ")");
                        Assert.AreNotEqual("interest", card.Id, "held at its maximum (seed " + seed + ")");
                    }
                    offer.TryReroll(null, out _);
                }
            }
        }

        [Test]
        public void Offer_ClimbersAppeared_OffersTheClimberReward()
        {
            RewardSettings settings = Settings();
            bool seen = false;
            for (int seed = 0; seed < 100 && !seen; seed++)
                foreach (RewardDef card in new RewardOffer(new RunRewards(settings), seed, 1, type => true).Cards)
                    seen |= card.Id == "climb_limit";
            Assert.IsTrue(seen, "once climbers have appeared the reward is in the pool");
        }

        [Test]
        public void Offer_BrutesAndRamsNotYetSeen_NoPiercing()
        {
            RewardSettings settings = Settings();
            for (int seed = 0; seed < 100; seed++)
                foreach (RewardDef card in new RewardOffer(new RunRewards(settings), seed, 1, type => type == "walker").Cards)
                    Assert.AreNotEqual("piercing", card.Id);
        }

        [Test]
        public void Reroll_ShowsOtherRewardsWhileEnoughOthersExist()
        {
            RewardSettings settings = Settings();
            for (int seed = 0; seed < 50; seed++)
            {
                var offer = new RewardOffer(new RunRewards(settings), seed, 1);
                var before = new List<RewardDef>(offer.Cards);
                Assert.IsTrue(offer.TryReroll(null, out _));
                foreach (RewardDef card in offer.Cards) CollectionAssert.DoesNotContain(before, card, "seed " + seed);
            }
        }

        [Test]
        public void Offer_NothingLeftToOffer_HasNoCards()
        {
            RewardSettings settings = Settings();
            var rewards = new RunRewards(settings);
            foreach (RewardDef def in settings.Rewards) rewards.Set(def.Id, def.MaxStacks);
            var offer = new RewardOffer(rewards, 1, 1);
            Assert.AreEqual(0, offer.Cards.Count);
            Assert.IsFalse(offer.CanReroll);
        }

        [Test]
        public void Pick_TakesTheCardOnceAndClosesTheOffer()
        {
            var rewards = new RunRewards(Settings());
            var offer = new RewardOffer(rewards, 7, 1);
            RewardDef card = offer.Cards[1];

            Assert.IsFalse(offer.Pick(3), "no fourth card");
            Assert.IsTrue(offer.Pick(1));

            Assert.IsTrue(offer.Picked);
            Assert.AreSame(card, offer.PickedReward);
            Assert.AreEqual(1, rewards.StacksOf(card.Id));
            Assert.IsFalse(offer.Pick(0), "one pick only");
            Assert.AreEqual(1, rewards.Active.Count);
            Assert.IsFalse(offer.TryReroll(null, out _), "a closed offer rerolls no more");
        }

        // ---- AC-3: reroll prices ----

        private static CreditLedger Ledger(int credits)
        {
            var ledger = new CreditLedger(new EconomySettings(10f, 1.25f, 8f, -6f, -2f, 5, 25, 2, credits, 60, 1f, 100));
            return ledger;
        }

        [Test]
        public void RerollPrice_RisesWithEachRerollOfTheSameOffer()
        {
            var offer = new RewardOffer(new RunRewards(Settings()), 5, 1);
            var prices = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                prices.Add(offer.RerollPrice);
                offer.TryReroll(null, out _);
            }
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, prices, "reroll_cost, then + reroll_step each time");
        }

        [Test]
        public void TryReroll_ChargesTheShownPrice_AndRefusesWhatCreditsCannotCover()
        {
            CreditLedger ledger = Ledger(25);
            var offer = new RewardOffer(new RunRewards(Settings()), 5, 1);

            int shown = offer.RerollPrice;
            Assert.IsTrue(offer.TryReroll(ledger, out int paid));
            Assert.AreEqual(10, shown);
            Assert.AreEqual(shown, paid);
            Assert.AreEqual(15, ledger.Credits);

            var cards = new List<RewardDef>(offer.Cards);
            Assert.AreEqual(20, offer.RerollPrice);
            Assert.IsFalse(offer.TryReroll(ledger, out int refusedPrice), "20 credits asked, 15 left");
            Assert.AreEqual(20, refusedPrice);
            Assert.AreEqual(15, ledger.Credits, "a refused reroll costs nothing");
            CollectionAssert.AreEqual(cards, offer.Cards, "and changes nothing");
            Assert.AreEqual(1, offer.RerollsDone);
        }

        [Test]
        public void RerollPrice_FreeRerollReward_MakesTheNextRerollCostNothing()
        {
            CreditLedger ledger = Ledger(100);
            var rewards = new RunRewards(Settings());
            rewards.Set("free_rerolls", 1);
            var offer = new RewardOffer(rewards, 5, 1);

            Assert.AreEqual(0, offer.RerollPrice, "the first reroll is free");
            Assert.IsTrue(offer.TryReroll(ledger, out int first));
            Assert.AreEqual(0, first);
            Assert.AreEqual(100, ledger.Credits, "nothing was charged");
            Assert.AreEqual(10, offer.RerollPrice, "the next is 20 less half: 50 % off");
            Assert.IsTrue(offer.TryReroll(ledger, out int second));
            Assert.AreEqual(10, second);
            Assert.AreEqual(15, offer.RerollPrice, "30 less half");
            Assert.AreEqual(90, ledger.Credits);
        }

        [Test]
        public void RerollPrice_TwoFreeRerollRewards_MakeTwoFree()
        {
            var rewards = new RunRewards(Settings());
            rewards.Set("free_rerolls", 2);
            var offer = new RewardOffer(rewards, 5, 1);
            Assert.AreEqual(0, offer.RerollPrice);
            offer.TryReroll(null, out _);
            Assert.AreEqual(0, offer.RerollPrice);
            offer.TryReroll(null, out _);
            Assert.AreEqual(15, offer.RerollPrice, "the third reroll is at 30 less half");
        }

        // ---- AC-4: the same seed, the same offers ----

        private static string Ids(RewardOffer offer)
        {
            var ids = new List<string>();
            foreach (RewardDef def in offer.Cards) ids.Add(def.Id);
            return string.Join(",", ids);
        }

        [Test]
        public void Offer_SameSeedAndNumber_SameCardsAndSameRerolls()
        {
            RewardSettings settings = Settings();
            for (int seed = 0; seed < 30; seed++)
            {
                var a = new RewardOffer(new RunRewards(settings), seed, 4);
                var b = new RewardOffer(new RunRewards(settings), seed, 4);
                Assert.AreEqual(Ids(a), Ids(b), "seed " + seed);
                a.TryReroll(null, out _);
                b.TryReroll(null, out _);
                Assert.AreEqual(Ids(a), Ids(b), "seed " + seed + " after a reroll");
            }
        }

        [Test]
        public void Offer_DifferentSeeds_AreNotAllTheSame()
        {
            RewardSettings settings = Settings();
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 30; seed++) seen.Add(Ids(new RewardOffer(new RunRewards(settings), seed, 1)));
            Assert.Greater(seen.Count, 10);
        }

        [Test]
        public void Offer_LaterOfferDoesNotDependOnHowEarlierOnesWereRerolled()
        {
            RewardSettings settings = Settings();
            var first = new RewardOffer(new RunRewards(settings), 11, 1);
            for (int i = 0; i < 4; i++) first.TryReroll(null, out _);

            // Offer 2 is drawn from its own stream, so the first offer's four rerolls never moved it.
            string fresh = Ids(new RewardOffer(new RunRewards(settings), 11, 2));
            Assert.AreEqual(fresh, Ids(new RewardOffer(new RunRewards(settings), 11, 2)));
            Assert.AreNotEqual(Ids(new RewardOffer(new RunRewards(settings), 11, 1)), Ids(first), "(fixture) four rerolls moved the first offer on");
        }

        // ---- AC-5: switchable from outside (Sandbox) ----

        [Test]
        public void Set_SwitchesARewardOnAndOff_AndRaisesChanged()
        {
            var rewards = new RunRewards(Settings());
            int changes = 0;
            rewards.Changed += () => changes++;

            rewards.Set("tower_damage", 3);
            Assert.AreEqual(3, rewards.StacksOf("tower_damage"));
            Assert.AreEqual(1.24, rewards.Modifiers.DamageFactor, Tolerance, "+8 % three times");

            rewards.Set("tower_damage", 99);
            Assert.AreEqual(5, rewards.StacksOf("tower_damage"), "clamped to its maximum");

            rewards.Set("tower_damage", 0);
            Assert.AreEqual(0, rewards.StacksOf("tower_damage"));
            Assert.AreEqual(1.0, rewards.Modifiers.DamageFactor, Tolerance);
            Assert.AreEqual(3, changes);
        }

        [Test]
        public void Set_TimedRewardFromOutside_HoldsItsFullWaves()
        {
            var rewards = new RunRewards(Settings());
            rewards.Set("slow_units", 1);
            Assert.AreEqual(1, rewards.Active[0].WavesLeft);
            Assert.AreEqual(0.8f, rewards.Modifiers.UnitSpeedFactor, Tolerance);
        }

        [Test]
        public void Clear_DropsEveryReward()
        {
            var rewards = new RunRewards(Settings());
            rewards.Set("splash", 2);
            rewards.Set("fire_arrows", 1);
            rewards.Clear();
            Assert.AreEqual(0, rewards.Active.Count);
            Assert.AreEqual(0f, rewards.Modifiers.SplashFraction);
            Assert.AreEqual(0f, rewards.Modifiers.BurnPerSecond);
        }

        [Test]
        public void Set_UnknownReward_Throws() =>
            Assert.Throws<ArgumentException>(() => new RunRewards(Settings()).Set("nope", 1));

        // ---- What the rewards reach: health, prices, units, towers ----

        private const int Size = 9;
        private const int Side = Size + 1;

        private static int V(int x, int y) => y * Side + x;

        private static HealthSettings Health() =>
            new HealthSettings(gate: 25f, wall: 60f, tower: 80f, house: 40f, keep: 150f, column: 30f,
                chipBelowFraction: 0.8f, crackBelowFraction: 0.4f, gatehouse: 60f,
                keepGrowth: new KeepSettings(storeyBlocks: 1000, maxStoreys: 1, healthPerStorey: 0f),
                batter: new BatterSettings(height: 0, width: 0f, healthBonus: 0f), stair: 20f, drawbridge: 30f);

        private static GridData Board()
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++) vertices[y * Side + x] = new Vector2(x, y);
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

        private static VertexCastleState Castle()
        {
            GridData grid = Board();
            return new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", V(Size / 2 + 1, Size / 2 + 1));
        }

        [Test]
        public void HealthModel_WallAndTowerRewards_RaiseFullHealthButKeepTheDamage()
        {
            VertexCastleState castle = Castle();
            Assert.IsTrue(castle.TryPlace(new VertexAddress(V(1, 1), 0), "wall"));
            Assert.IsTrue(castle.TryPlace(new VertexAddress(V(2, 1), 0), "wall"));
            var health = new HealthModel(castle, Health());
            var wall = new VertexAddress(V(1, 1), 0);
            Assert.AreEqual(CellShape.Wall, castle.Classify(wall), "fixture: two blocks side by side are walls");
            Assert.AreEqual(60f, health.MaxHealthOf(wall));
            health.Damage(wall, 30f);
            Assert.AreEqual(0.5f, health.FractionAt(wall), Tolerance);

            var rewards = new RunRewards(Settings());
            rewards.Set("wall_health", 2);
            health.Rewards = rewards.Modifiers;

            Assert.AreEqual(120f, health.MaxHealthOf(wall), Tolerance, "+50 % twice");
            Assert.AreEqual(0.5f, health.FractionAt(wall), Tolerance, "half the wall is still gone");
            Assert.AreEqual(60f, health.HealthOf(wall), Tolerance);
        }

        [Test]
        public void Economy_HouseAndRepairRewards_ChangeThePrices()
        {
            var economy = new EconomySettings(10f, 1.25f, 8f, -6f, -2f, 5, 25, 2, 250, 60, 1f, 100);
            var rewards = new RunRewards(Settings());
            rewards.Set("cheap_houses", 1);
            rewards.Set("half_repairs", 1);
            RewardModifiers m = rewards.Modifiers;
            EconomySettings changed = economy.WithRewards(m.HouseCostFactor, m.RepairFactor);

            Assert.AreEqual(8, CostRule.BlockCost(economy, 0, CellShape.House));
            Assert.AreEqual(4, CostRule.BlockCost(changed, 0, CellShape.House), "8 × 0.5");
            Assert.AreEqual(CostRule.BlockCost(economy, 0, CellShape.Wall), CostRule.BlockCost(changed, 0, CellShape.Wall), "walls are as before");
            Assert.AreEqual(13, RepairRule.Cost(economy, CellShape.Tower, 0, 0.3f), "ceil(18 × 0.7)");
            Assert.AreEqual(7, RepairRule.Cost(changed, CellShape.Tower, 0, 0.3f), "ceil(18 × 0.5 × 0.7)");
            Assert.AreEqual(0.5f, changed.RepairFactor, Tolerance);
        }

        [Test]
        public void Ledger_SetEconomy_RepairsInBetweenWavesCostTheNewPrice()
        {
            VertexCastleState castle = Castle();
            var health = new HealthModel(castle, Health());
            var economy = new EconomySettings(10f, 1.25f, 8f, -6f, -2f, 5, 25, 2, 250, 60, 1f, 100);
            var ledger = new CreditLedger(economy);
            var tower = new VertexAddress(V(1, 1), 0);
            Assert.IsTrue(ledger.TryApply(castle, c => c.TryPlace(tower, "wall"), out _));
            ledger.MarkWaveFaced(castle);
            var mending = new BetweenWaves(health, ledger);
            health.Damage(tower, 0.7f * 80f);
            Assert.AreEqual(13, mending.RepairPrice(tower));

            ledger.SetEconomy(economy.WithRewards(1f, 0.5f));

            Assert.AreEqual(7, mending.RepairPrice(tower), "the half-price reward shows in the repair price");
        }

        [Test]
        public void UnitStats_WithSpeedFactor_SlowsWalkingAndClimbingAndKeepsTheRest()
        {
            var climber = new UnitStats("climber", 1.0f, 0.085f, 24f, 0f, 4f, 1f, 0.35f, UnitStrikes.Any, 1.5f, 0.2f, 1f,
                climbTimePerLevel: 1.5f);
            UnitStats slow = climber.WithSpeedFactor(0.8f);

            Assert.AreEqual(0.8f, slow.Speed, Tolerance);
            Assert.AreEqual(1.5f / 0.8f, slow.ClimbTimePerLevel, Tolerance, "a level takes longer too");
            Assert.AreEqual("climber", slow.Type);
            Assert.AreEqual(24f, slow.Health);
            Assert.AreEqual(4f, slow.Damage);
            Assert.IsTrue(slow.Climbs);
            Assert.AreSame(climber, climber.WithSpeedFactor(1f), "no reward: the very same stats");
        }

        [Test]
        public void TowerFireSettings_RangeAndFlankRewards_ScaleRangeAndTheFlankBonus()
        {
            TowerFireSettings tower = TowerFireSettings.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(TowerDataPath).text);
            float range = tower.RangeFor(2), plain = tower.DamageAgainst(false), flanked = tower.DamageAgainst(true);

            var rewards = new RunRewards(Settings());
            rewards.Set("tower_range", 2);
            rewards.Set("flank_bonus", 1);
            tower.RangeFactor = rewards.Modifiers.RangeFactor;
            tower.FlankBonusAdd = rewards.Modifiers.FlankBonusAdd;

            Assert.AreEqual(range * 1.2f, tower.RangeFor(2), Tolerance, "+10 % twice");
            Assert.AreEqual(plain, tower.DamageAgainst(false), Tolerance, "no flank, no change");
            Assert.AreEqual(flanked + plain * 1.0f, tower.DamageAgainst(true), Tolerance, "the flanking bonus grows by 100 points");
        }

        // ---- AC-1 in play: each reward where the game uses it (owner, 2026-12-24) ----
        // The tower rules run through RewardCombat and BurnTicker, which TowerFireController calls on every shot; health through
        // HealthModel on built castles; the climb limit through the pathfinder with SiegeDirector.ClimbRuleFor; the free repair
        // through WaveRewardPay, which SiegeDirector runs after each survived wave. Units are real walkers from a WaveSpawner.

        private static RewardModifiers With(params string[] ids)
        {
            var rewards = new RunRewards(Settings());
            foreach (string id in ids)
            {
                string[] parts = id.Split(':');
                rewards.Set(parts[0], parts.Length > 1 ? int.Parse(parts[1]) : 1);
            }
            return rewards.Modifiers;
        }

        private static float TowerDamage() =>
            TowerFireSettings.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(TowerDataPath).text).DamageAgainst(false);

        // Unit stats as the wave data has them (WaveData.json: brute armour 2, armour_min_damage 1), with health to spare.
        private static UnitStats Unit(string type, float armour = 0f, float minDamage = 1f) =>
            new UnitStats(type, 1f, 0.1f, 1000f, armour, 5f, 1f, 0.35f, UnitStrikes.Any, 1f, 0.2f, minDamage);

        private static float HealthOf(Walker walker) =>
            (float)typeof(Walker).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(walker);

        // Real walkers, one per stats entry, spawned by a WaveSpawner on a small board; the parent is destroyed after `body`.
        private static void WithUnits(UnitStats[] stats, Action<IReadOnlyList<Walker>> body)
        {
            // WalkerVisual removes the primitive's collider with Destroy, which edit mode reports as an error: not this story's subject.
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            var roster = new UnitRoster(stats);
            var groups = new List<WaveGroup>();
            foreach (UnitStats unit in stats) groups.Add(new WaveGroup(unit.Type, 1));
            var path = new EnemyPath(new[] { new PathStep(0, PathCellKind.Open, 0), new PathStep(1, PathCellKind.Open, 0) }, 1f);
            var parent = new GameObject("RewardTests");
            try
            {
                var look = SiegeLookSettings.Parse(System.IO.File.ReadAllText("Assets/Data/Siege/SiegeLookData.json")).Walker;
                var spawner = new WaveSpawner(roster, look, null, parent.transform, Board(), strikes => path, (v, d, f) => { });
                spawner.StartWave(new WaveDefinition(groups.ToArray(), 0f));
                spawner.Tick(0f);
                Assert.AreEqual(stats.Length, spawner.Alive.Count, "fixture: every unit spawned");
                body(spawner.Alive);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void ShotDamage_SharperArrowsAndVolley_AWalkerLosesTheRaisedDamage()
        {
            float plain = TowerDamage();
            WithUnits(new[] { Unit("walker") }, units =>
            {
                Walker walker = units[0];
                float before = HealthOf(walker);
                walker.TakeDamage(RewardCombat.ShotDamage(plain, With("tower_damage:2", "double_damage"), walker.Stats.Type));
                Assert.AreEqual(plain * 1.16f * 2f, before - HealthOf(walker), Tolerance, "(1 + 2 × 8 %) × 2");

                before = HealthOf(walker);
                walker.TakeDamage(RewardCombat.ShotDamage(plain, null, walker.Stats.Type));
                Assert.AreEqual(plain, before - HealthOf(walker), Tolerance, "no reward, no change");
            });
        }

        [Test]
        public void ShotDamage_PiercingHeads_HitBrutesHarderAndWalkersTheSame()
        {
            float plain = TowerDamage();
            RewardModifiers mods = With("piercing");
            WithUnits(new[] { Unit("brute", armour: 2f), Unit("walker") }, units =>
            {
                Walker brute = units[0], walker = units[1];
                float bruteBefore = HealthOf(brute), walkerBefore = HealthOf(walker);
                brute.TakeDamage(RewardCombat.ShotDamage(plain, mods, brute.Stats.Type));
                walker.TakeDamage(RewardCombat.ShotDamage(plain, mods, walker.Stats.Type));
                Assert.AreEqual(plain * 1.5f - 2f, bruteBefore - HealthOf(brute), Tolerance, "+50 %, then armour 2");
                Assert.AreEqual(plain, walkerBefore - HealthOf(walker), Tolerance);
            });
        }

        [Test]
        public void FireInterval_QuickHands_ShootsMoreOften()
        {
            Assert.AreEqual(1f / 1.25f, RewardCombat.FireInterval(1.25f, null), Tolerance);
            Assert.AreEqual(1f / (1.25f * 1.16f), RewardCombat.FireInterval(1.25f, With("fire_rate:2")), Tolerance, "+8 % twice");
        }

        [Test]
        public void DoubleShot_TallTowersShootTheTwoNearestUnits()
        {
            RewardModifiers mods = With("double_shot");
            Assert.IsFalse(RewardCombat.ShootsTwice(2, mods), "two levels: one arrow");
            Assert.IsTrue(RewardCombat.ShootsTwice(3, mods), "three levels: two");
            Assert.IsFalse(RewardCombat.ShootsTwice(5, null), "no reward: one");

            object near = new Vector3(1f, 0f, 0f), nearer = new Vector3(0.5f, 0f, 0f), far = new Vector3(3f, 0f, 0f),
                outOfRange = new Vector3(9f, 0f, 0f);
            Func<object, Vector3> at = unit => (Vector3)unit;
            object first = RewardCombat.NearestTwo(new List<object> { near, far, outOfRange, nearer }, at, Vector3.zero, 4f, out object second);
            Assert.AreSame(nearer, first);
            Assert.AreSame(near, second, "the second arrow goes to the next nearest");

            object only = RewardCombat.NearestTwo(new List<object> { far }, at, Vector3.zero, 4f, out object none);
            Assert.AreSame(far, only);
            Assert.IsNull(none, "one unit in range: the tower shoots it twice");
        }

        [Test]
        public void Splash_HurtsTheUnitsNearTheTargetOnly()
        {
            RewardModifiers mods = With("splash");
            float damage = TowerDamage();
            WithUnits(new[] { Unit("walker"), Unit("runner"), Unit("brute", armour: 2f) }, units =>
            {
                Walker target = units[0], close = units[1], away = units[2];
                var at = new Dictionary<Walker, Vector3>
                {
                    { target, Vector3.zero }, { close, new Vector3(0.2f, 0f, 0f) }, { away, new Vector3(0.5f, 0f, 0f) }
                };
                List<Walker> hit = RewardCombat.SplashTargets(units, w => at[w], target, Vector3.zero, mods);
                CollectionAssert.AreEqual(new[] { close }, hit, "within 0.3, the target itself excluded");

                float before = HealthOf(close);
                foreach (Walker unit in hit) unit.TakeDamage(RewardCombat.SplashDamage(damage, mods));
                Assert.AreEqual(damage * 0.15f, before - HealthOf(close), Tolerance, "15 % of the hit");
                Assert.AreEqual(0, RewardCombat.SplashTargets(units, w => at[w], target, Vector3.zero, null).Count, "no reward");
            });
        }

        [Test]
        public void FireArrows_BurnTheirDamageWhateverTheArmour_ThenGoOut()
        {
            RewardModifiers mods = With("fire_arrows"); // 4 a second for 3 seconds
            var ticker = new BurnTicker<Walker>();
            WithUnits(new[] { Unit("brute", armour: 2f) }, units =>
            {
                Walker brute = units[0];
                float before = HealthOf(brute);
                ticker.Ignite(brute, mods);
                for (int tick = 0; tick < 10; tick++)
                    ticker.Tick(0.5f, 0.5f, w => w.IsAlive, (w, burn) => w.TakeDamage(RewardCombat.ArmourIgnoringHit(w.Stats, burn)));
                Assert.AreEqual(3f * 3f, before - HealthOf(brute), Tolerance, "the whole burn, armour 2 ignored, nothing after 3 s");
                Assert.IsFalse(ticker.IsBurning(brute), "out");
            });
        }

        [Test]
        public void FireArrows_ANewHitStartsTheBurnAgain_ItDoesNotPileUp()
        {
            RewardModifiers mods = With("fire_arrows:3"); // 9 a second
            var ticker = new BurnTicker<object>();
            var unit = new object();
            float burned = 0f;
            ticker.Ignite(unit, mods);
            ticker.Tick(1f, 0.5f, u => true, (u, burn) => burned += burn);
            ticker.Ignite(unit, mods);
            ticker.Ignite(unit, mods);
            ticker.Tick(1f, 0.5f, u => true, (u, burn) => burned += burn);
            Assert.AreEqual(18f, burned, Tolerance, "one burn at a time: 9 a second for the 2 seconds");
            Assert.IsTrue(ticker.IsBurning(unit), "restarted: 2 of its 3 seconds left");
            ticker.Clear();
            Assert.AreEqual(0, ticker.Count, "the wave ended");
        }

        [Test]
        public void ArmourIgnoringHit_ASmallBurnBelowTheMinimum_LandsWholeNotMore()
        {
            UnitStats armoured = Unit("brute", armour: 2f, minDamage: 3f);
            Assert.AreEqual(2f, armoured.DamageAfterArmour(RewardCombat.ArmourIgnoringHit(armoured, 2f)), Tolerance,
                "2 is under the minimum of 3: dealt as it is");
            Assert.AreEqual(5f, armoured.DamageAfterArmour(RewardCombat.ArmourIgnoringHit(armoured, 5f)), Tolerance);
        }

        [Test]
        public void GatehouseFireBonus_StrongGatehouses_AddToTheWaveDataBonus() =>
            Assert.AreEqual(1.5f + 0.5f, RewardCombat.GatehouseFireBonus(1.5f, With("gatehouse")), Tolerance);

        private static HealthSettings Health(KeepSettings keep, BatterSettings batter) =>
            new HealthSettings(gate: 25f, wall: 60f, tower: 80f, house: 40f, keep: 150f, column: 30f,
                chipBelowFraction: 0.8f, crackBelowFraction: 0.4f, gatehouse: 60f, keepGrowth: keep, batter: batter, stair: 20f,
                drawbridge: 30f);

        private static void Place(VertexCastleState castle, int x, int y, int level = 0) =>
            Assert.IsTrue(castle.TryPlace(new VertexAddress(V(x, y), level), "wall"), "could not place " + x + "," + y + "," + level);

        [Test]
        public void HealthModel_IronGates_RaiseAGatesFullHealth()
        {
            VertexCastleState castle = Castle();
            Place(castle, 2, 1);
            Place(castle, 3, 1);
            Place(castle, 5, 1);
            Place(castle, 6, 1);
            var gate = new VertexAddress(V(4, 1), 0);
            Assert.AreEqual(CellShape.Gate, castle.Classify(gate), "fixture: the gap between two walls is a gate");
            var health = new HealthModel(castle, Health());
            Assert.AreEqual(25f, health.MaxHealthOf(gate));

            health.Rewards = With("gate_health");
            Assert.AreEqual(75f, health.MaxHealthOf(gate), Tolerance, "+200 %");
        }

        [Test]
        public void HealthModel_StrongGatehouses_AddGatehouseHealth()
        {
            VertexCastleState castle = Castle();
            Place(castle, 2, 1);
            Place(castle, 2, 1, 1);
            Place(castle, 6, 1);
            Place(castle, 6, 1, 1);
            Place(castle, 3, 1);
            Place(castle, 5, 1);
            var gap = new VertexAddress(V(4, 1), 0);
            Assert.AreEqual(CellShape.Gatehouse, castle.Classify(gap), "fixture: a gate between two towers is a gatehouse");
            var health = new HealthModel(castle, Health());
            Assert.AreEqual(60f, health.MaxHealthOf(gap));

            health.Rewards = With("gatehouse:2");
            Assert.AreEqual(60f + 2f * 120f, health.MaxHealthOf(gap), Tolerance);
        }

        [Test]
        public void HealthModel_SlopedFootings_RaiseTheBatteredBaseBonus()
        {
            VertexCastleState castle = Castle();
            var batter = new BatterSettings(height: 1, width: 0.2f, healthBonus: 0.5f);
            castle.SetBatter(batter);
            foreach (int x in new[] { 1, 2 })
            {
                Place(castle, x, 8);
                Place(castle, x, 8, 1);
            }
            var foot = new VertexAddress(V(1, 8), 0);
            Assert.AreEqual(CellShape.Wall, castle.Classify(foot), "fixture: a wall");
            Assert.IsTrue(castle.IsBattered(V(1, 8)), "fixture: two blocks tall over a batter height of 1");
            var health = new HealthModel(castle, Health(new KeepSettings(1000, 1, 0f), batter));
            Assert.AreEqual(60f * 1.5f, health.MaxHealthOf(foot), Tolerance);

            health.Rewards = With("batter_bonus");
            Assert.AreEqual(60f * (1.5f + 0.5f), health.MaxHealthOf(foot), Tolerance, "the bonus grows by 50 points");
            Assert.AreEqual(60f, health.MaxHealthOf(new VertexAddress(V(1, 8), 1)), Tolerance, "only the foot is battered");
        }

        [Test]
        public void HealthModel_DeepKeep_AddsForEachStoreyAboveTheFirst()
        {
            VertexCastleState castle = Castle();
            Place(castle, 1, 1);
            Place(castle, 8, 8);
            var keep = new KeepSettings(storeyBlocks: 1, maxStoreys: 3, healthPerStorey: 10f);
            var health = new HealthModel(castle, Health(keep, new BatterSettings(0, 0f, 0f)));
            Assert.AreEqual(150f + 2f * 10f, health.KeepMaxHealth, "fixture: three storeys");

            health.Rewards = With("keep_health:2");
            Assert.AreEqual(150f + 2f * 10f + 2f * (2f * 75f), health.KeepMaxHealth, Tolerance, "+75 per storey above the first, twice");
        }

        [Test]
        public void ClimbLimit_SmoothStone_ClimbersNoLongerCrossATwoLevelWall()
        {
            VertexCastleState castle = Castle();
            const int min = 3, max = 7, towerX = 5;
            for (int y = min; y <= max; y++)
                for (int x = min; x <= max; x++)
                    if (x == min || x == max || y == min || y == max)
                    {
                        Place(castle, x, y);
                        if (x != towerX || y != min) Place(castle, x, y, 1);
                    }
            for (int level = 1; level <= 3; level++) Place(castle, towerX, min, level); // a tower above the wall
            Assert.AreEqual(CellShape.Tower, castle.Classify(new VertexAddress(V(towerX, min), 0)), "fixture: one tower");
            var climber = new UnitStats("climber", 1f, 0.085f, 24f, 0f, 4f, 1f, 0.35f, UnitStrikes.Any, 1.5f, 0.2f, 1f,
                climbTimePerLevel: 1.5f);
            var settings = new PathfindingSettings();

            ClimbRule free = SiegeDirector.ClimbRuleFor(climber, new RunRewards(Settings()).Modifiers.ClimbLimit, 1f, 2f);
            EnemyPath over = EnemyPathfinder.FindPath(castle, settings, -1, null, free);
            Assert.IsTrue(over.Steps.Any(s => s.IsClimb && s.ClimbLevels == 2), "no reward: the climber goes over two levels");

            ClimbRule limited = SiegeDirector.ClimbRuleFor(climber, With("climb_limit").ClimbLimit, 1f, 2f);
            EnemyPath blocked = EnemyPathfinder.FindPath(castle, settings, -1, null, limited);
            Assert.IsFalse(blocked.Steps.Any(s => s.IsClimb), "Smooth stone: no climbing a wall of 2 levels");
            Assert.IsTrue(blocked.Steps.Any(s => s.MustBreak), "it breaks through instead");
        }

        [Test]
        public void WaveRewardPay_RoyalMasons_RepairEverythingDamagedButNotRubble()
        {
            var chipped = new VertexAddress(V(1, 1), 0);
            var cracked = new VertexAddress(V(1, 8), 0);
            var fallen = new VertexAddress(V(8, 1), 0);
            var economy = new EconomySettings(10f, 1.25f, 8f, -6f, -2f, 5, 25, 2, 250, 60, 1f, 100);

            HealthModel Damaged() // each on its own castle: a breach takes the block out of the castle
            {
                VertexCastleState castle = Castle();
                Place(castle, 1, 1);
                Place(castle, 1, 8);
                Place(castle, 8, 1);
                var model = new HealthModel(castle, Health());
                model.Damage(chipped, 10f);
                model.Damage(cracked, 50f);
                model.Damage(fallen, 1000f);
                return model;
            }

            HealthModel plain = Damaged();
            Assert.AreEqual(60, WaveRewardPay.Pay(plain, new CreditLedger(economy), new RunRewards(Settings())), "the wave income");
            Assert.IsTrue(plain.IsDamaged(chipped) && plain.IsDamaged(cracked), "no reward: still damaged");

            HealthModel mended = Damaged();
            var rewards = new RunRewards(Settings());
            rewards.Set("free_repair", 1);
            Assert.AreEqual(60, WaveRewardPay.Pay(mended, new CreditLedger(economy), rewards), "and the income as usual");
            Assert.AreEqual(1f, mended.FractionAt(chipped), Tolerance);
            Assert.AreEqual(1f, mended.FractionAt(cracked), Tolerance);
            Assert.IsTrue(mended.IsRubble(fallen), "rubble stays rubble");
        }

        // ---- AC-6: the picker's layout and the list's words ----

        [Test]
        public void CardWidthFor_NarrowCentre_ShrinksTheCardsToFit()
        {
            // 1080p at UI scale 150 %: three 300 px cards would be 450 px each; the centre is about 708 px.
            float width = RewardPickerSlot.CardWidthFor(708f, 3, 12f, 450f);
            Assert.AreEqual((708f - 24f) / 3f, width, Tolerance);
            Assert.LessOrEqual(width * 3f + 24f, 708f);
        }

        [Test]
        public void CardWidthFor_RoomyCentre_KeepsTheDesignWidth() =>
            Assert.AreEqual(300f, RewardPickerSlot.CardWidthFor(1200f, 3, 8f, 300f), Tolerance);

        [Test]
        public void RewardsList_Text_NamesTheStacksAndTheDuration()
        {
            var rewards = new RunRewards(Settings());
            rewards.Set("tower_damage", 3);
            rewards.Set("slow_units", 1);
            Assert.AreEqual("Sharper arrows ×3", RewardsListSlot.NameText(rewards.Active[0]));
            Assert.AreEqual("run", RewardsListSlot.DurationText(rewards.Active[0]));
            Assert.AreEqual("Mud on the road", RewardsListSlot.NameText(rewards.Active[1]));
            Assert.AreEqual("1 wave left", RewardsListSlot.DurationText(rewards.Active[1]));
        }
    }
}
