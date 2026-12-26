using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 083 evidence (<c>--rewards-demo picker|reroll|list|offers|fight|keys</c>), Siege only. <c>picker</c> buys four towers, lets a wave
    /// chip one and ends it into Review: the offer opens and the picker shows. <c>reroll</c> does the same, then rerolls twice through
    /// the offer (the second price is higher) and logs the prices and the cards. <c>list</c> holds several rewards (one timed), survives
    /// a wave and leaves the picker hidden over the list, so the list and the phase panel's "Choose reward" show. <c>offers</c> logs
    /// the next offers of the seed, with and without rerolls, for a same-seed comparison between two runs. <c>fight</c> buys the same
    /// towers and lets a fixed staged wave (ten walkers, six armoured brutes) play out at three times speed, then logs what the towers did to the units (damage, hits,
    /// kills, time): run it once plain and once with <c>--rewards</c> holding combat rewards to see them at work. <c>keys</c> opens the
    /// picker and presses keys on a staged keyboard: building is paused while it shows, Esc hides it without opening Pause, the
    /// card keys wait while Save/Load holds the keyboard, and 3 picks the third card without picking the Moat tool. A capture hook only.
    /// </summary>
    public sealed class RewardsDemoStage : MonoBehaviour
    {
        private const int Towers = 4;
        private const int OffersLogged = 4;
        private const int SettleFrames = 5;
        private const string ScaleArgument = "--ui-gallery-scale"; // the same UI-scale argument as the HUD demo
        private const float FightTimeScale = 3f;
        private const float FightTimeout = 240f; // game seconds before the fight log is written anyway
        private const int FightWalkers = 10, FightBrutes = 6;
        private const float FightSpawnRate = 1.5f;
        private static readonly FieldInfo WalkerHealth = typeof(Walker).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic);

        private SiegeDirector _director;
        private string _mode;

        /// <summary>Stage <paramref name="mode"/> once the castle, the credits and the rewards exist.</summary>
        public void Begin(SiegeDirector director, string mode)
        {
            _director = director;
            _mode = mode;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == ScaleArgument && int.TryParse(args[i + 1], out int percent)) ClayUi.UserScale = percent / 100f;
            StartCoroutine(Stage());
        }

        private IEnumerator Stage()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (!_director.IsSiege || _director.Ledger == null || _director.Rewards == null)
            {
                Debug.LogWarning("[rewards-demo] needs a Siege run with the economy and reward data files.");
                yield break;
            }
            switch (_mode)
            {
                case "offers":
                    LogOffers();
                    break;
                case "picker":
                case "reroll":
                    yield return BuildAndSurviveWave();
                    Log("offer " + _director.Offer.Index + ": " + Cards(_director.Offer) + "; reroll price " + _director.Offer.RerollPrice +
                        ", credits " + _director.Ledger.Credits);
                    if (_mode == "reroll")
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            int before = _director.Ledger.Credits, price = _director.Offer.RerollPrice;
                            bool done = _director.Offer.TryReroll(_director.Ledger, out _);
                            Log("reroll " + (i + 1) + ": " + done + ", price " + price + ", credits " + before + " -> " +
                                _director.Ledger.Credits + ", cards " + Cards(_director.Offer) + ", next price " + _director.Offer.RerollPrice);
                        }
                    }
                    break;
                case "list":
                    _director.Rewards.Set("tower_damage", 3);
                    _director.Rewards.Set("interest", 1);
                    _director.Rewards.Set("half_repairs", 1);
                    yield return BuildAndSurviveWave();
                    _director.Rewards.Set("free_repair", 1);
                    _director.PickerHidden = true;
                    Log("active " + Active() + "; picker hidden, Continue locked: " + _director.RewardPending);
                    break;
                case "keys":
                    yield return BuildAndSurviveWave();
                    yield return Keys();
                    break;
                case "fight":
                    yield return Fight();
                    break;
                default:
                    Debug.LogWarning("[rewards-demo] unknown mode " + _mode);
                    break;
            }
        }

        // Four lone towers bought through the ledger, then a wave that chips one and ends: the report, the damage and the offer.
        private IEnumerator BuildAndSurviveWave()
        {
            List<VertexAddress> towers = BuildTowers();
            CreditLedger ledger = _director.Ledger;
            _director.StartWave();
            if (towers.Count > 0) _director.Health.Damage(towers[0], 0.5f * _director.Health.MaxHealthOf(towers[0]));
            int credits = ledger.Credits;
            _director.EndWaveForDemo();
            Log("survived wave " + _director.Score.WavesSurvived + ": credits " + credits + " -> " + ledger.Credits);
            for (int i = 0; i < SettleFrames; i++) yield return null;
        }

        // Up to four lone towers, bought through the ledger nearest the keep first.
        private List<VertexAddress> BuildTowers()
        {
            BlockPlacementController placement = _director.Placement;
            VertexCastleState castle = placement.VertexState;
            CreditLedger ledger = _director.Ledger;
            string typeId = null;
            foreach (BlockDefinition definition in placement.Palette.Definitions)
                if (!definition.IsKeep) { typeId = definition.Id; break; }
            var towers = new List<VertexAddress>();
            foreach (int spot in CreditsDemoStage.LoneSpots(castle))
            {
                var at = new VertexAddress(spot, 0);
                if (ledger.TryApply(castle, c => c.TryPlace(at, typeId), out _)) towers.Add(at);
                if (towers.Count == Towers) break;
            }
            return towers;
        }

        // A staged wave fought for real by the towers BuildTowers bought; the units' health is read every frame.
        private IEnumerator Fight()
        {
            List<VertexAddress> towers = BuildTowers();
            Log("fight: " + towers.Count + " towers, rewards " + (Active().Length > 0 ? Active() : "none"));
            var start = new Dictionary<Walker, float>();
            var last = new Dictionary<Walker, float>();
            var hits = new Dictionary<Walker, int>();
            int killed = 0, other = 0;
            bool ended = false;
            WaveOutcome outcome = WaveOutcome.Cleared;
            void OnEnded(WaveOutcome o) { ended = true; outcome = o; }
            void OnRemoved(Walker walker, WalkerRemoval removal)
            {
                if (removal == WalkerRemoval.Killed) killed++;
                else other++;
                hits[walker] = walker.HitsTaken;
                last[walker] = (float)WalkerHealth.GetValue(walker);
                if (!start.ContainsKey(walker)) start[walker] = last[walker];
            }
            _director.WaveEnded += OnEnded;
            _director.Spawner.EnemyRemoved += OnRemoved;
            float keepBefore = _director.Health.KeepHealth, began = Time.time;
            Time.timeScale = FightTimeScale;
            _director.StartWaveForDemo(new WaveDefinition(new[] { new WaveGroup("walker", FightWalkers), new WaveGroup("brute", FightBrutes) },
                FightSpawnRate));
            while (!ended && Time.time - began < FightTimeout)
            {
                foreach (Walker walker in _director.Spawner.Alive)
                {
                    float health = (float)WalkerHealth.GetValue(walker);
                    if (!start.ContainsKey(walker)) start[walker] = health;
                    last[walker] = health;
                    hits[walker] = walker.HitsTaken;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            _director.WaveEnded -= OnEnded;
            _director.Spawner.EnemyRemoved -= OnRemoved;
            float damage = 0f;
            int hitCount = 0;
            foreach (KeyValuePair<Walker, float> unit in start)
            {
                damage += unit.Value - Mathf.Max(0f, last[unit.Key]); // overkill does not count
                hitCount += hits[unit.Key];
            }
            Log("fight ended: " + (ended ? outcome.ToString() : "timed out") + " after " + (Time.time - began).ToString("0.0") +
                " s; units " + start.Count + ", killed " + killed + ", reached or left " + other + "; damage to units " +
                damage.ToString("0") + " in " + hitCount + " tower hits; keep " + keepBefore.ToString("0") + " -> " +
                _director.Health.KeepHealth.ToString("0"));
        }

        // The picker's keys pressed on a staged keyboard, each step logged with what the game did.
        private IEnumerator Keys()
        {
            var root = FindFirstObjectByType<FrontEndRoot>();
            BlockPlacementController placement = _director.Placement;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            string State(string step) => step + ": picker " + (_director.PickerShowing ? "showing" : _director.RewardPending ? "hidden" : "done") +
                ", building " + (placement.EditingAllowed ? "on" : "paused") + ", save panel " + (SaveLoadPanel.IsOpen ? "open" : "closed") +
                ", front end " + (root != null ? root.Controller.State.ToString() : "none") + ", moat tool " + placement.MoatSelected;

            Log(State("offer up"));
            yield return Press(keyboard, Key.Escape);
            Log(State("Esc"));
            yield return Press(keyboard, Key.S, Key.LeftCtrl);
            Log(State("Ctrl+S"));
            _director.PickerHidden = false; // Choose reward clicked while the panel is open
            for (int i = 0; i < SettleFrames; i++) yield return null;
            yield return Press(keyboard, Key.Digit1);
            yield return Press(keyboard, Key.R);
            Log(State("1 and R with the panel open") + ", credits " + _director.Ledger.Credits + ", picked " + _director.Offer.Picked);
            yield return Press(keyboard, Key.Escape);
            Log(State("Esc"));
            yield return Press(keyboard, Key.Escape);
            Log(State("Esc"));
            _director.PickerHidden = false;
            for (int i = 0; i < SettleFrames; i++) yield return null;
            Log(State("picker back"));
            string third = _director.Offer.Cards[2].Id;
            // Read after the director's own handler, in the frame of the pick: building must still be paused, or the 3 that
            // picked the card can also reach the Build tools (the Moat) when they update later in the same frame.
            string inPickFrame = "not seen";
            void OnPick() { if (_director.Offer.Picked) inPickFrame = placement.EditingAllowed ? "on" : "paused"; }
            _director.Offer.Changed += OnPick;
            yield return Press(keyboard, Key.Digit3);
            _director.Offer.Changed -= OnPick;
            Log(State("3") + ", picked " + _director.Offer.Picked + " (" + third + "), building in the frame of the pick " + inPickFrame +
                ", active " + Active());
            InputSystem.RemoveDevice(keyboard);
        }

        private static IEnumerator Press(Keyboard keyboard, Key key, Key modifier = Key.None)
        {
            InputSystem.QueueStateEvent(keyboard, modifier == Key.None ? new KeyboardState(key) : new KeyboardState(modifier, key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            for (int i = 0; i < SettleFrames; i++) yield return null;
        }

        private void LogOffers()
        {
            int seed = _director.Run.Seed;
            for (int index = 1; index <= OffersLogged; index++)
            {
                var offer = new RewardOffer(new RunRewards(_director.Rewards.Settings), seed, index, _director.UnitTypeAppeared);
                string line = "offer " + index + ": " + Cards(offer);
                offer.TryReroll(null, out _);
                line += " | reroll: " + Cards(offer);
                Log("seed " + seed + " " + line);
            }
        }

        private static string Cards(RewardOffer offer)
        {
            var text = new StringBuilder();
            foreach (RewardDef def in offer.Cards) text.Append(text.Length > 0 ? ", " : "").Append(def.Id);
            return text.ToString();
        }

        private string Active()
        {
            var text = new StringBuilder();
            foreach (ActiveReward reward in _director.Rewards.Active)
                text.Append(text.Length > 0 ? ", " : "").Append(reward.Def.Id).Append(" x").Append(reward.Stacks)
                    .Append(reward.Def.Timed ? " (" + reward.WavesLeft + " waves left)" : " (run)");
            return text.ToString();
        }

        private static void Log(string line) => Debug.Log("[rewards-demo] " + line);
    }
}
