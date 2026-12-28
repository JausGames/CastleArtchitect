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
using RunSave = CastleArchitect.UI.RunSave;
using RunSaveState = CastleArchitect.UI.RunSaveState;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Siege
{
    /// <summary>
    /// Story 086: the Siege run autosave. Every field a save holds goes out and comes back (AC-5); a loaded run resumes where it
    /// was, with the same offer, the same refunds and the timed rewards' waves left (AC-1, AC-2); a save of another format or
    /// with anything out of range is refused whole, with a reason (AC-4); the best score outlives a deleted save (AC-3).
    /// Runs on a regular square grid with the balance review's prices and WaveData.json's health, and the real reward file
    /// with "Mud on the road" lasting <see cref="SlowWaves"/> waves, so waves left are worth checking.
    /// </summary>
    public class RunAutosaveTests
    {
        private const string RewardDataPath = "Assets/Data/Siege/RewardData.json";
        private const int Size = 13;
        private const int Side = Size + 1;
        private const int Centre = Size / 2 + 1;
        private const string KeepId = "keep";
        private const string BlockId = "wall";
        private const float TowerHealth = 80f;
        private const float KeepHealth = 150f;
        private const int SlowWaves = 3;
        private const int RunSeed = 424242;
        private const int SavedWaves = 3;
        private const int StoredBest = 7;
        private static readonly DateTime SavedAt = new DateTime(2026, 12, 24, 18, 30, 0, DateTimeKind.Utc);

        private static int V(int x, int y) => y * Side + x;

        private static VertexAddress At(int x, int y, int level = 0) => new VertexAddress(V(x, y), level);

        private static readonly VertexAddress TowerA = At(2, 2);      // two blocks tall, its base damaged
        private static readonly VertexAddress TowerB = At(10, 2);     // destroyed: rubble
        private static readonly VertexAddress TowerC = At(2, 10);     // faced a wave, undamaged
        private static readonly VertexAddress TowerD = At(10, 10);    // bought after the wave: refunds in full

        // ---- Fixtures ----

        private static EconomySettings Economy() =>
            new EconomySettings(baseCost: 10f, heightFactor: 1.25f, towerModifier: 8f, wallModifier: -6f,
                houseModifier: -2f, columnCost: 5, gatehouseCost: 25, waterCost: 2, startingCredits: 250,
                waveIncome: 60, repairFactor: 1f, keepRepairValue: 100);

        private static HealthSettings Health() =>
            new HealthSettings(gate: 25f, wall: 60f, tower: TowerHealth, house: 40f, keep: KeepHealth, column: 30f,
                chipBelowFraction: 0.8f, crackBelowFraction: 0.4f, gatehouse: 60f,
                keepGrowth: new KeepSettings(storeyBlocks: 1000, maxStoreys: 1, healthPerStorey: 0f),
                batter: new BatterSettings(height: 0, width: 0f, healthBonus: 0f), stair: 20f, drawbridge: 30f);

        // The real reward list, with slow_units lasting SlowWaves waves instead of one.
        private static RewardSettings Rewards()
        {
            string json = AssetDatabase.LoadAssetAtPath<TextAsset>(RewardDataPath).text;
            int at = json.IndexOf("\"slow_units\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, "fixture: slow_units is in the reward file");
            Match waves = new Regex("\"waves\"\\s*:\\s*\\d+").Match(json, at);
            Assert.IsTrue(waves.Success, "fixture: slow_units has a waves field");
            json = json.Substring(0, waves.Index) + "\"waves\": " + SlowWaves + json.Substring(waves.Index + waves.Length);
            return RewardSettings.Parse(json);
        }

        private static GridData CreateGrid(int size = Size)
        {
            int side = size + 1;
            var vertices = new Vector2[side * side];
            for (int y = 0; y <= size; y++)
                for (int x = 0; x <= size; x++)
                    vertices[y * side + x] = new Vector2(x, y);
            var quads = new int[size * size][];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int v = y * side + x;
                    quads[y * size + x] = new[] { v, v + 1, v + side + 1, v + side };
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private sealed class Run
        {
            public GridData Grid;
            public VertexCastleState Castle;
            public HealthModel Health;
            public CreditLedger Ledger;
            public RunRewards Rewards;
            public SiegeRun Score;
            public MemoryBestScoreStore Best;
            public RewardOffer Offer;
            public int WaveIndex;

            public GridIdentity Board => GridIdentity.From(Grid, null, Vector2Int.zero);

            public SaveLoadRules Rules => SaveLoadRules.For(Castle, Grid.Vertices.Count, Board, id => id == BlockId);

            public RunParts Parts(SavedRunPhase phase) => new RunParts
            {
                Seed = RunSeed, Castle = Castle, Board = Board, Phase = phase, WaveIndex = WaveIndex, Score = Score,
                Ledger = Ledger, Health = Health, Rewards = Rewards, Offer = Offer
            };
        }

        // A run that has just started: the keep alone, starting credits, no reward, the stored best.
        private static Run FreshRun()
        {
            GridData grid = CreateGrid();
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(Centre, Centre));
            var ledger = new CreditLedger(Economy());
            ledger.MarkWaveFaced(castle);
            var best = new MemoryBestScoreStore(StoredBest);
            return new Run
            {
                Grid = grid, Castle = castle, Ledger = ledger, Health = new HealthModel(castle, Health()),
                Rewards = new RunRewards(Rewards()), Score = new SiegeRun(best), Best = best
            };
        }

        // A run after SavedWaves waves, in Review: towers bought and faced, one destroyed (rubble), one damaged, the keep hurt,
        // a tower bought since the wave, two rewards (one timed, part-way through), and an open offer rerolled once.
        private static Run PlayedRun()
        {
            Run run = FreshRun();
            foreach (VertexAddress tower in new[] { TowerA, At(2, 2, 1), TowerB, TowerC })
                Assert.IsTrue(run.Ledger.TryApply(run.Castle, c => c.TryPlace(tower, BlockId), out _), "fixture: buy " + tower);
            run.Ledger.MarkWaveFaced(run.Castle); // the wave starts
            run.Health.Damage(TowerB, TowerHealth);           // destroyed: rubble
            run.Health.Damage(TowerA, 0.55f * TowerHealth);   // cracked
            run.Health.Damage(run.Castle.KeepVertex, 40f);    // the keep is hurt
            run.Ledger.MarkWaveFaced(run.Castle); // the wave ends
            for (int i = 0; i < SavedWaves; i++) run.Score.WaveSurvived();
            run.WaveIndex = SavedWaves;
            run.Ledger.AddCredits(Economy().WaveIncome);
            run.Rewards.Set("tower_damage", 2);
            run.Rewards.Set("slow_units", 1);
            run.Rewards.WaveCleared(); // slow_units: SlowWaves - 1 left
            Assert.IsTrue(run.Ledger.TryApply(run.Castle, c => c.TryPlace(TowerD, BlockId), out _), "fixture: buy D after the wave");
            run.Offer = new RewardOffer(run.Rewards, RunSeed, SavedWaves);
            Assert.IsTrue(run.Offer.TryReroll(run.Ledger, out _), "fixture: one paid reroll");
            return run;
        }

        private static RunLoadResult SaveAndRead(Run from, Run into, SavedRunPhase phase = SavedRunPhase.Review) =>
            RunAutosave.Read(RunAutosave.Write(from.Parts(phase), SavedAt), into.Rules, into.Rewards.Settings);

        private static RewardOffer Resume(Run played, out Run resumed, SavedRunPhase phase = SavedRunPhase.Review)
        {
            resumed = FreshRun();
            RunLoadResult save = SaveAndRead(played, resumed, phase);
            Assert.IsTrue(save.Success, "save should load: " + save.Message);
            resumed.WaveIndex = save.WaveIndex;
            return resumed.Offer = RunAutosave.Apply(save, resumed.Parts(save.Phase), null);
        }

        private static List<string> Blocks(VertexCastleState castle)
        {
            var list = new List<string>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                list.Add(block.Key.VertexIndex + ":" + block.Key.Level + "=" + block.Value.TypeId + "/" + block.Value.ColorIndex);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static List<string> Sorted<T>(IEnumerable<T> items)
        {
            var list = new List<string>();
            foreach (T item in items) list.Add(item.ToString());
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static List<string> CardIds(RewardOffer offer)
        {
            var ids = new List<string>();
            foreach (RewardDef card in offer.Cards) ids.Add(card.Id);
            return ids;
        }

        // ---- AC-5: every field goes out and comes back ----

        [Test]
        public void Read_SavedRun_CarriesTheRunsHeaderFields()
        {
            Run played = PlayedRun();
            RunLoadResult save = SaveAndRead(played, FreshRun());

            Assert.IsTrue(save.Success, save.Message);
            Assert.AreEqual(RunSeed, save.Seed);
            Assert.AreEqual(SavedRunPhase.Review, save.Phase);
            Assert.AreEqual(SavedWaves, save.WaveIndex);
            Assert.AreEqual(SavedWaves, save.WavesSurvived);
            Assert.AreEqual(StoredBest, save.BestScore);
            Assert.AreEqual(SavedAt, save.SavedUtc);
            Assert.IsTrue(save.HasOffer);
            Assert.AreEqual(SavedWaves, save.OfferIndex);
            Assert.AreEqual(1, save.OfferRerolls);
            Assert.IsFalse(save.OfferPicked);
        }

        [Test]
        public void Apply_SavedRun_PutsTheCastleBackBlockForBlock()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            CollectionAssert.AreEqual(Blocks(played.Castle), Blocks(resumed.Castle));
            Assert.AreEqual(played.Castle.KeepVertex, resumed.Castle.KeepVertex);
            CollectionAssert.AreEquivalent(played.Castle.Water, resumed.Castle.Water);
        }

        [Test]
        public void Apply_SavedRun_PutsTheCreditsAndEveryFacedMarkBack()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            Assert.AreEqual(played.Ledger.Credits, resumed.Ledger.Credits);
            CollectionAssert.AreEquivalent(Sorted(played.Ledger.FacedBlocks), Sorted(resumed.Ledger.FacedBlocks));
            CollectionAssert.AreEquivalent(Sorted(played.Ledger.FacedColumns), Sorted(resumed.Ledger.FacedColumns));
            CollectionAssert.AreEquivalent(played.Ledger.FacedGatehouses, resumed.Ledger.FacedGatehouses);
            CollectionAssert.AreEquivalent(played.Ledger.FacedWater, resumed.Ledger.FacedWater);
            Assert.IsTrue(resumed.Ledger.IsBlockFaced(TowerC), "a block that faced the wave is still marked");
            Assert.IsFalse(resumed.Ledger.IsBlockFaced(TowerD), "a block bought since the wave is still unmarked");
        }

        [Test]
        public void Apply_SavedRun_PutsDamageRubbleAndTheKeepsHealthBack()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            Assert.AreEqual(played.Health.FractionAt(TowerA), resumed.Health.FractionAt(TowerA));
            Assert.AreEqual(played.Health.TierAt(TowerA), resumed.Health.TierAt(TowerA));
            Assert.IsTrue(resumed.Health.IsRubble(TowerB));
            CollectionAssert.AreEquivalent(Sorted(played.Health.RubbleEntries), Sorted(resumed.Health.RubbleEntries));
            CollectionAssert.AreEquivalent(Sorted(played.Health.DamageEntries), Sorted(resumed.Health.DamageEntries));
            Assert.AreEqual(played.Health.KeepFraction, resumed.Health.KeepFraction);
            Assert.AreEqual(played.Health.KeepHealth, resumed.Health.KeepHealth);
        }

        [Test]
        public void Apply_SavedRun_PutsTheRewardsBackWithStacksAndWavesLeft()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            Assert.AreEqual(played.Rewards.Active.Count, resumed.Rewards.Active.Count);
            for (int i = 0; i < played.Rewards.Active.Count; i++)
            {
                Assert.AreEqual(played.Rewards.Active[i].Def.Id, resumed.Rewards.Active[i].Def.Id, "order kept");
                Assert.AreEqual(played.Rewards.Active[i].Stacks, resumed.Rewards.Active[i].Stacks);
                Assert.AreEqual(played.Rewards.Active[i].WavesLeft, resumed.Rewards.Active[i].WavesLeft);
            }
            Assert.AreEqual(played.Rewards.Modifiers.DamageFactor, resumed.Rewards.Modifiers.DamageFactor);
            Assert.AreEqual(played.Rewards.Modifiers.UnitSpeedFactor, resumed.Rewards.Modifiers.UnitSpeedFactor);
        }

        [Test]
        public void Apply_SavedRun_PutsTheWavesSurvivedBackAndKeepsTheBest()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            Assert.AreEqual(SavedWaves, resumed.Score.WavesSurvived);
            Assert.AreEqual(StoredBest, resumed.Score.Best);
            Assert.IsFalse(resumed.Score.Ended);
        }

        [Test]
        public void Write_SameRunTwice_GivesTheSameText()
        {
            Run played = PlayedRun();

            Assert.AreEqual(RunAutosave.Write(played.Parts(SavedRunPhase.Review), SavedAt),
                RunAutosave.Write(played.Parts(SavedRunPhase.Review), SavedAt));
        }

        [Test]
        public void Write_ResumedRun_GivesTheSameTextAsTheRunItCameFrom()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            Assert.AreEqual(RunAutosave.Write(played.Parts(SavedRunPhase.Review), SavedAt),
                RunAutosave.Write(resumed.Parts(SavedRunPhase.Review), SavedAt));
        }

        // ---- AC-1: the run picks up exactly where it was ----

        [Test]
        public void Apply_OpenOffer_ShowsTheSameCardsAfterItsRerolls()
        {
            Run played = PlayedRun();
            RewardOffer offer = Resume(played, out _);

            Assert.IsNotNull(offer, "an offer not yet picked comes back");
            CollectionAssert.AreEqual(CardIds(played.Offer), CardIds(offer));
            Assert.AreEqual(1, offer.RerollsDone);
            Assert.AreEqual(played.Offer.RerollPrice, offer.RerollPrice, "the next reroll costs the same");
            Assert.IsFalse(offer.Picked);
        }

        [Test]
        public void Apply_OpenOffer_ReplaysItsRerollsWithoutTakingCredits()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            Assert.AreEqual(played.Ledger.Credits, resumed.Ledger.Credits, "the reroll was paid before the save");
        }

        [Test]
        public void Apply_PickedOffer_LeavesNoOfferToPick()
        {
            Run played = PlayedRun();
            Assert.IsTrue(played.Offer.Pick(0), "fixture: pick the first card");

            RewardOffer offer = Resume(played, out Run resumed);

            Assert.IsNull(offer, "a picked offer does not lock Continue again");
            Assert.AreEqual(played.Rewards.StacksOf(played.Offer.PickedReward.Id),
                resumed.Rewards.StacksOf(played.Offer.PickedReward.Id), "the picked reward is held");
        }

        [Test]
        public void Apply_SavedRun_LoadedBlocksRefundAsTheyDidBeforeTheSave()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            foreach (VertexAddress tower in new[] { TowerC, TowerD })
            {
                EditQuote before = played.Ledger.Quote(played.Castle, c => c.TryDemolish(tower));
                EditQuote after = resumed.Ledger.Quote(resumed.Castle, c => c.TryDemolish(tower));
                Assert.AreEqual(before.Price, after.Price, "refund of " + tower);
                Assert.AreEqual(before.RemovesWaveFaced, after.RemovesWaveFaced, "faced or not: " + tower);
            }
            Assert.AreEqual(0, resumed.Ledger.Quote(resumed.Castle, c => c.TryDemolish(TowerC)).Price, "faced: refunds nothing");
            Assert.Less(resumed.Ledger.Quote(resumed.Castle, c => c.TryDemolish(TowerD)).Price, 0, "bought since: refunds");
        }

        [Test]
        public void Apply_SavedRun_CannotBeUndone()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);

            Assert.IsFalse(resumed.Castle.Undo(), "undo would take the loaded castle away");
            CollectionAssert.AreEqual(Blocks(played.Castle), Blocks(resumed.Castle));
        }

        [Test]
        public void Apply_TimedReward_EndsAfterTheWavesItHadLeft()
        {
            Run played = PlayedRun();
            Resume(played, out Run resumed);
            int left = played.Rewards.Active[1].WavesLeft;
            Assert.AreEqual(SlowWaves - 1, left, "fixture: slow_units part-way through");

            for (int i = 0; i < left - 1; i++) CollectionAssert.IsEmpty(resumed.Rewards.WaveCleared(), "still running");
            CollectionAssert.AreEqual(new[] { "slow_units" }, resumed.Rewards.WaveCleared());
        }

        [Test]
        public void Apply_SavedRun_RaisesHealthChangedForEveryMarkedPoint()
        {
            Run played = PlayedRun();
            Run resumed = FreshRun();
            RunLoadResult save = SaveAndRead(played, resumed);
            var changed = new HashSet<VertexAddress>();
            resumed.Health.HealthChanged += vertex => changed.Add(vertex);

            RunAutosave.Apply(save, resumed.Parts(save.Phase), null);

            Assert.IsTrue(changed.Contains(TowerA), "the damaged tower redraws its marks");
            Assert.IsTrue(changed.Contains(TowerB), "the rubble redraws");
            Assert.IsTrue(changed.Contains(resumed.Castle.KeepVertex), "the keep redraws");
        }

        [Test]
        public void ResumeInReview_FreshMachine_GoesToReviewOnce()
        {
            var phases = new PhaseMachine();
            var seen = new List<(GamePhase, GamePhase)>();
            phases.PhaseChanged += (from, to) => seen.Add((from, to));

            Assert.IsTrue(phases.ResumeInReview());
            Assert.IsFalse(phases.ResumeInReview(), "only from Build");

            Assert.AreEqual(GamePhase.Review, phases.Current);
            CollectionAssert.AreEqual(new[] { (GamePhase.Build, GamePhase.Review) }, seen);
            Assert.IsTrue(phases.TryTransition(GamePhase.Build), "Continue leaves Review as usual");
        }

        // ---- AC-2: a wave quit midway restarts from its start ----

        [Test]
        public void Apply_WaveStartSave_ResumesInBuildBeforeThatWave()
        {
            Run played = PlayedRun();
            played.Offer = null; // a wave start closes the offer
            Resume(played, out Run resumed, SavedRunPhase.Build);
            RunLoadResult save = SaveAndRead(played, FreshRun(), SavedRunPhase.Build);

            Assert.AreEqual(SavedRunPhase.Build, save.Phase);
            Assert.AreEqual(SavedWaves, save.WaveIndex, "the wave about to start is played again");
            Assert.IsNull(resumed.Offer);
            Assert.AreEqual(played.Ledger.Credits, resumed.Ledger.Credits);
            CollectionAssert.AreEqual(Blocks(played.Castle), Blocks(resumed.Castle));
        }

        // ---- AC-3: a lost run deletes its save; the best stays ----

        [Test]
        public void LostRun_SaveDeleted_BestScoreRemains()
        {
            Run played = PlayedRun();
            var store = new MemoryRunSaveStore();
            store.Write(RunAutosave.Write(played.Parts(SavedRunPhase.Review), SavedAt));
            for (int i = 0; i < StoredBest; i++) played.Score.WaveSurvived(); // 10 waves: a new best

            played.Score.End();
            store.Delete();

            Assert.IsFalse(RunAutosave.Peek(store).Exists);
            Assert.AreEqual(SavedWaves + StoredBest, played.Best.Load(), "the best is in its own store");
        }

        // ---- AC-4: another format, or anything out of range, is refused whole ----

        [TestCase(0, RunAutosave.OlderRunMessage)]
        [TestCase(1, RunAutosave.OlderRunMessage)] // story 085 raised the format to 2
        [TestCase(RunAutosave.FormatVersion + 1, RunAutosave.NewerRunMessage)]
        public void Read_OtherFormat_IsRefusedWithItsReason(int format, string reason)
        {
            Run played = PlayedRun();
            string json = Replace(RunAutosave.Write(played.Parts(SavedRunPhase.Review), SavedAt), "format_version", format.ToString());

            RunLoadResult save = RunAutosave.Read(json, FreshRun().Rules, Rewards());

            Assert.IsFalse(save.Success);
            Assert.AreEqual(reason, save.Message);
        }

        [Test]
        public void Peek_OlderFormat_CannotContinueAndSaysWhy()
        {
            var store = new MemoryRunSaveStore();
            store.Write(Replace(RunAutosave.Write(PlayedRun().Parts(SavedRunPhase.Review), SavedAt), "format_version", "0"));

            RunSavePeek peek = RunAutosave.Peek(store);

            Assert.IsTrue(peek.Exists);
            Assert.IsFalse(peek.Loadable);
            Assert.AreEqual(RunAutosave.OlderRunMessage, peek.Refusal);
        }

        [Test]
        public void Peek_GoodSave_OffersContinueWithItsRun()
        {
            var store = new MemoryRunSaveStore();
            store.Write(RunAutosave.Write(PlayedRun().Parts(SavedRunPhase.Review), SavedAt));

            RunSavePeek peek = RunAutosave.Peek(store);

            Assert.IsTrue(peek.Loadable, peek.Refusal);
            Assert.AreEqual(RunSeed, peek.Seed);
            Assert.AreEqual(SavedWaves, peek.WavesSurvived);
            Assert.AreEqual(SavedWaves + 1, peek.NextWave, "the title's Continue names the wave the run goes on with, from 1");
            Assert.AreEqual(SavedRunPhase.Review, peek.Phase);
            Assert.AreEqual(SavedAt, peek.SavedUtc);
        }

        [Test]
        public void Peek_NoSave_HasNothingToContinue()
        {
            RunSavePeek peek = RunAutosave.Peek(new MemoryRunSaveStore());

            Assert.IsFalse(peek.Exists);
            Assert.IsFalse(peek.Loadable);
        }

        [TestCase("credits", "-1")]
        [TestCase("wave_index", "-1")]
        [TestCase("waves_survived", "-2")]
        [TestCase("keep_fraction", "0.0")]
        [TestCase("keep_fraction", "1.5")]
        [TestCase("offer_rerolls", "-1")]
        [TestCase("offer_rerolls", "100000")]
        [TestCase("phase", "\"test\"")]
        [TestCase("kind", "\"castle\"")]
        public void Read_ValueOutOfRange_IsRefusedWhole(string field, string value)
        {
            string json = Replace(RunAutosave.Write(PlayedRun().Parts(SavedRunPhase.Review), SavedAt), field, value);

            RunLoadResult save = RunAutosave.Read(json, FreshRun().Rules, Rewards());

            Assert.IsFalse(save.Success, field + " = " + value + " should refuse");
            Assert.IsNotEmpty(save.Message);
        }

        [TestCase("\"fraction\": 1.0")]
        [TestCase("\"vertex\": 99999")]
        [TestCase("\"derived\": \"Spire\"")]
        [TestCase("\"stacks\": 9")]
        [TestCase("\"waves_left\": 7")]
        [TestCase("\"id\": \"golden_moat\"")]
        public void Read_BadEntryInAList_IsRefusedWhole(string entry)
        {
            string json = RunAutosave.Write(PlayedRun().Parts(SavedRunPhase.Review), SavedAt);
            string key = entry.Substring(0, entry.IndexOf(':'));
            // Replace the first entry of that key: one bad value spoils the save.
            Match first = new Regex(Regex.Escape(key) + ":\\s*(\"[^\"]*\"|-?[0-9.eE+-]+)").Match(json);
            Assert.IsTrue(first.Success, "fixture: the save has " + key);
            json = json.Substring(0, first.Index) + entry + json.Substring(first.Index + first.Length);

            RunLoadResult save = RunAutosave.Read(json, FreshRun().Rules, Rewards());

            Assert.IsFalse(save.Success, entry + " should refuse");
            Assert.IsNotEmpty(save.Message);
        }

        [Test]
        public void Read_DamagedText_IsRefused()
        {
            RunLoadResult save = RunAutosave.Read("{ \"kind\": \"siege-run\", ", FreshRun().Rules, Rewards());

            Assert.IsFalse(save.Success);
            Assert.IsNotEmpty(save.Message);
        }

        [Test]
        public void Read_AnotherBoard_IsRefused()
        {
            string json = RunAutosave.Write(PlayedRun().Parts(SavedRunPhase.Review), SavedAt);
            GridData other = CreateGrid(Size - 2);
            var castle = new VertexCastleState(other, new QuadTopology(other), new BuildSettings(), KeepId, (Size - 1) / 2 * Size);
            var rules = SaveLoadRules.For(castle, other.Vertices.Count, GridIdentity.From(other, null, Vector2Int.zero), id => id == BlockId);

            RunLoadResult save = RunAutosave.Read(json, rules, Rewards());

            Assert.IsFalse(save.Success);
            StringAssert.StartsWith("The saved castle cannot be loaded", save.Message);
        }

        [Test]
        public void Read_UnknownBlockType_IsRefusedNotHalfLoaded()
        {
            string json = RunAutosave.Write(PlayedRun().Parts(SavedRunPhase.Review), SavedAt);
            Run into = FreshRun();
            var rules = SaveLoadRules.For(into.Castle, into.Grid.Vertices.Count, into.Board, id => false); // no block type is known

            RunLoadResult save = RunAutosave.Read(json, rules, into.Rewards.Settings);

            Assert.IsFalse(save.Success, "a castle that would load with blocks left out is refused");
            Assert.AreEqual(1, Blocks(into.Castle).Count, "nothing was applied: the keep alone");
        }

        [Test]
        public void Apply_RefusedSave_Throws()
        {
            Run into = FreshRun();
            RunLoadResult refused = RunAutosave.Read("not json", into.Rules, into.Rewards.Settings);

            Assert.Throws<ArgumentException>(() => RunAutosave.Apply(refused, into.Parts(SavedRunPhase.Build), null));
        }

        // ---- AC-6: a broken save is set aside, never deleted; the title is told once; a new run saves cleanly ----

        private static readonly DateTime SetAsideAt = new DateTime(2026, 12, 27, 9, 30, 5, DateTimeKind.Local);
        private const string SetAsideName = "siege-run.unreadable-20261227-093005.json";

        private static string GoodSave() => RunAutosave.Write(PlayedRun().Parts(SavedRunPhase.Review), SavedAt);

        // A save cut off part-way, as a crash mid-write on another file system would leave it; the cut is a share of its length.
        private static string Truncated(float share)
        {
            string json = GoodSave();
            return json.Substring(0, Math.Max(1, (int)(json.Length * share)));
        }

        // A save with bytes in its middle overwritten, as a bad disk sector or a hand edit would leave it.
        private static string Corrupted()
        {
            string json = GoodSave();
            int middle = json.Length / 2;
            return json.Substring(0, middle) + "\u0000\uFFFD#@!\u0001" + json.Substring(middle + 6);
        }

        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(0.9f)]
        public void PeekAndSetAside_TruncatedSave_IsSetAsideUnchanged(float share)
        {
            string truncated = Truncated(share);
            var store = new MemoryRunSaveStore { Text = truncated };

            RunSavePeek peek = RunAutosave.PeekAndSetAside(store, SetAsideAt);

            Assert.IsTrue(peek.Exists, "the peek describes the save as it was found");
            Assert.IsFalse(peek.Loadable);
            Assert.IsTrue(peek.Damaged, peek.Refusal);
            Assert.AreEqual(SetAsideName, peek.SetAsideAs);
            Assert.IsFalse(store.Exists, "the slot is empty: nothing can write over the broken save");
            Assert.AreEqual(truncated, store.SetAsideFiles[SetAsideName], "set aside unchanged, not deleted");
        }

        [Test]
        public void PeekAndSetAside_CorruptedSave_IsSetAsideUnchanged()
        {
            string corrupted = Corrupted();
            var store = new MemoryRunSaveStore { Text = corrupted };

            RunSavePeek peek = RunAutosave.PeekAndSetAside(store, SetAsideAt);

            Assert.IsTrue(peek.Damaged, peek.Refusal);
            Assert.AreEqual(SetAsideName, peek.SetAsideAs);
            Assert.IsFalse(store.Exists);
            Assert.AreEqual(corrupted, store.SetAsideFiles[SetAsideName]);
        }

        [Test]
        public void PeekAndSetAside_OlderFormat_IsLeftUntouched()
        {
            string older = Replace(GoodSave(), "format_version", "0");
            var store = new MemoryRunSaveStore { Text = older };

            RunSavePeek peek = RunAutosave.PeekAndSetAside(store, SetAsideAt);

            Assert.IsFalse(peek.Damaged, "an older format is refused, not broken (AC-4)");
            Assert.IsNull(peek.SetAsideAs);
            Assert.AreEqual(older, store.Text, "left where it was");
            Assert.AreEqual(0, store.SetAsideFiles.Count);
        }

        [Test]
        public void PeekAndSetAside_GoodSave_IsLeftInPlace()
        {
            string good = GoodSave();
            var store = new MemoryRunSaveStore { Text = good };

            RunSavePeek peek = RunAutosave.PeekAndSetAside(store, SetAsideAt);

            Assert.IsTrue(peek.Loadable, peek.Refusal);
            Assert.IsNull(peek.SetAsideAs);
            Assert.AreEqual(good, store.Text);
        }

        [Test]
        public void TitleSave_BrokenSave_UnreadableOnceThenNone()
        {
            string corrupted = Corrupted();
            var store = new MemoryRunSaveStore { Text = corrupted };

            RunSave first = CastleArchitect.UI.FrontEndRoot.TitleSave(SiegeDirector.MeetSavedRun(store));
            RunSave second = CastleArchitect.UI.FrontEndRoot.TitleSave(SiegeDirector.MeetSavedRun(store));

            Assert.AreEqual(RunSaveState.Unreadable, first.State, "the title is told, and shows its error");
            Assert.AreEqual(RunSaveState.None, second.State, "the broken save was set aside: there is no save now");
            Assert.AreEqual(1, store.SetAsideFiles.Count);
            CollectionAssert.Contains(store.SetAsideFiles.Values, corrupted);
        }

        [Test]
        public void NewRunFirstAutosave_AfterSetAside_WritesCleanSave()
        {
            string truncated = Truncated(0.5f);
            var store = new MemoryRunSaveStore { Text = truncated };
            Run fresh = FreshRun();

            SiegeDirector.MeetSavedRun(store); // a run's first autosave meets the slot first
            store.Write(RunAutosave.Write(fresh.Parts(SavedRunPhase.Build), SavedAt));

            RunSavePeek peek = RunAutosave.Peek(store);
            Assert.IsTrue(peek.Loadable, peek.Refusal);
            Assert.AreEqual(1, peek.NextWave, "the new run's own save");
            Assert.IsTrue(RunAutosave.Read(store.Read(), fresh.Rules, fresh.Rewards.Settings).Success);
            CollectionAssert.AreEqual(new[] { truncated }, store.SetAsideFiles.Values, "the broken save is still kept, unchanged");
        }

        [Test]
        public void SetAsideFileName_SameSecond_AddsACount()
        {
            Assert.AreEqual(SetAsideName, RunAutosave.SetAsideFileName(FileRunSaveStore.FileName, SetAsideAt, 1));
            Assert.AreEqual("siege-run.unreadable-20261227-093005-2.json",
                RunAutosave.SetAsideFileName(FileRunSaveStore.FileName, SetAsideAt, 2));
        }

        // The file store itself: the one test here that touches the disk, in a folder of its own that it removes. The set-aside
        // file must keep the broken save's bytes exactly, including bytes that are not text.
        [Test]
        public void FileStore_BrokenSave_IsRenamedWithItsBytesUnchanged()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "run-autosave-test-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                string path = System.IO.Path.Combine(folder, FileRunSaveStore.FileName);
                byte[] head = System.Text.Encoding.UTF8.GetBytes(Truncated(0.5f));
                var broken = new byte[head.Length + 4];
                head.CopyTo(broken, 0);
                new byte[] { 0xFF, 0xFE, 0x00, 0xC3 }.CopyTo(broken, head.Length); // not UTF-8: read as text, these would change
                System.IO.File.WriteAllBytes(path, broken);
                var store = new FileRunSaveStore(path);

                RunSavePeek peek = RunAutosave.PeekAndSetAside(store, SetAsideAt);
                System.IO.File.WriteAllBytes(path, broken);
                RunSavePeek again = RunAutosave.PeekAndSetAside(store, SetAsideAt); // a second one in the same second

                string first = System.IO.Path.Combine(folder, SetAsideName);
                Assert.AreEqual(first, peek.SetAsideAs);
                Assert.AreEqual(System.IO.Path.Combine(folder, "siege-run.unreadable-20261227-093005-2.json"), again.SetAsideAs);
                Assert.IsFalse(System.IO.File.Exists(path), "the slot is empty");
                CollectionAssert.AreEqual(broken, System.IO.File.ReadAllBytes(first), "the first is not written over");
                CollectionAssert.AreEqual(broken, System.IO.File.ReadAllBytes(again.SetAsideAs));
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
            }
        }

        // Replace the value of a top-level field of the save's JSON.
        private static string Replace(string json, string field, string value)
        {
            Match match = new Regex("\"" + Regex.Escape(field) + "\":\\s*(\"[^\"]*\"|-?[0-9.eE+-]+|true|false)").Match(json);
            Assert.IsTrue(match.Success, "fixture: the save has " + field);
            return json.Substring(0, match.Index) + "\"" + field + "\": " + value + json.Substring(match.Index + match.Length);
        }
    }
}
