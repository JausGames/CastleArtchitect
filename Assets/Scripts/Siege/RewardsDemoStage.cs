using System.Collections;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 083 evidence (<c>--rewards-demo picker|reroll|list|offers</c>), Siege only. <c>picker</c> buys four towers, lets a wave
    /// chip one and ends it into Review: the offer opens and the picker shows. <c>reroll</c> does the same, then rerolls twice through
    /// the offer (the second price is higher) and logs the prices and the cards. <c>list</c> holds several rewards (one timed), survives
    /// a wave and leaves the picker hidden over the list, so the list and the phase panel's "Choose reward" show. <c>offers</c> logs
    /// the next offers of the seed, with and without rerolls, for a same-seed comparison between two runs. A capture hook only.
    /// </summary>
    public sealed class RewardsDemoStage : MonoBehaviour
    {
        private const int Towers = 4;
        private const int OffersLogged = 4;
        private const int SettleFrames = 5;
        private const string ScaleArgument = "--ui-gallery-scale"; // the same UI-scale argument as the HUD demo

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
                default:
                    Debug.LogWarning("[rewards-demo] unknown mode " + _mode);
                    break;
            }
        }

        // Four lone towers bought through the ledger, then a wave that chips one and ends: the report, the damage and the offer.
        private IEnumerator BuildAndSurviveWave()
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
            _director.StartWave();
            if (towers.Count > 0) _director.Health.Damage(towers[0], 0.5f * _director.Health.MaxHealthOf(towers[0]));
            int credits = ledger.Credits;
            _director.EndWaveForDemo();
            Log("survived wave " + _director.Score.WavesSurvived + ": credits " + credits + " -> " + ledger.Credits);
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
