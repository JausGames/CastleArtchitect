using System.Collections;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 086 evidence (<c>--autosave-demo state|pick|build|wave|lose</c>), Siege only, usually after <c>--continue</c>. Every
    /// mode first logs an <c>EVIDENCE autosave</c> line with the run's state (phase, wave, score, credits, blocks, damage, rubble,
    /// the keep, rewards, the offer's cards), so two launches can be compared line for line. <c>pick</c> takes the first card.
    /// <c>build</c> takes a card if one waits, presses Continue and buys a tower (Build, with an unsaved edit the leave save keeps).
    /// <c>wave</c> starts the next wave and lets it run (a quit now must restart it). <c>lose</c> starts the next wave and breaks the
    /// keep: the run is over and its save is deleted. Each mode logs the state again after it acts. A capture hook only.
    /// </summary>
    public sealed class RunAutosaveDemoStage : MonoBehaviour
    {
        /// <summary>The launch argument that starts this stage.</summary>
        public const string Argument = "--autosave-demo";

        private const int SettleFrames = 5;
        private SiegeDirector _director;
        private string _mode;

        /// <summary>Stage <paramref name="mode"/> once the run (resumed or not) exists.</summary>
        public void Begin(SiegeDirector director, string mode)
        {
            _director = director;
            _mode = mode;
            StartCoroutine(Stage());
        }

        private IEnumerator Stage()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (!_director.IsSiege)
            {
                Debug.LogWarning("[autosave-demo] needs a Siege run.");
                yield break;
            }
            Log("launch", State());
            switch (_mode)
            {
                case "state":
                    yield break;
                case "pick":
                    Log("pick", "card " + (_director.Offer != null ? _director.Offer.Cards[0].Id : "none") + ": " + (_director.Offer?.Pick(0) ?? false));
                    break;
                case "build":
                    if (_director.RewardPending) _director.Offer.Pick(0);
                    Log("continue", _director.Continue().ToString());
                    Log("buy", BuyTower());
                    break;
                case "wave":
                    Log("start wave", _director.StartWave().ToString());
                    break;
                case "lose":
                    Log("start wave", _director.StartWave().ToString());
                    _director.Health.Damage(_director.Placement.VertexState.KeepVertex, _director.Health.KeepMaxHealth);
                    Log("run over", "end state " + _director.EndState + ", save exists " + SiegeDirector.RunSaveStore().Exists +
                        ", best " + _director.Score.Best);
                    break;
                default:
                    Debug.LogWarning("[autosave-demo] unknown mode " + _mode);
                    yield break;
            }
            for (int i = 0; i < SettleFrames; i++) yield return null;
            Log("after " + _mode, State());
        }

        // A lone tower bought through the ledger, beside the ones already standing.
        private string BuyTower()
        {
            BlockPlacementController placement = _director.Placement;
            VertexCastleState castle = placement.VertexState;
            string typeId = null;
            foreach (BlockDefinition definition in placement.Palette.Definitions)
                if (!definition.IsKeep) { typeId = definition.Id; break; }
            foreach (int spot in CreditsDemoStage.LoneSpots(castle))
            {
                var at = new VertexAddress(spot, 0);
                if (_director.Ledger.TryApply(castle, c => c.TryPlace(at, typeId), out EditQuote quote))
                    return "tower at " + spot + " for " + quote.Price + ", credits " + _director.Ledger.Credits;
            }
            return "no tower bought";
        }

        // The run's state in one line, the same fields a save holds.
        private string State()
        {
            VertexCastleState castle = _director.Placement.VertexState;
            int blocks = 0, unfaced = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
            {
                blocks++;
                if (_director.Ledger != null && !_director.Ledger.IsBlockFaced(block.Key)) unfaced++;
            }
            int damaged = 0;
            foreach (VertexAddress _ in _director.Health.DamagedVertices) damaged++;
            var text = new StringBuilder();
            text.Append("seed ").Append(_director.Run.Seed)
                .Append(", phase ").Append(_director.Phases.Current)
                .Append(", next wave ").Append(_director.WaveIndex + 1)
                .Append(", survived ").Append(_director.Score.WavesSurvived)
                .Append(", best ").Append(_director.Score.Best)
                .Append(", credits ").Append(_director.Ledger != null ? _director.Ledger.Credits.ToString() : "none")
                .Append(", blocks ").Append(blocks).Append(" (").Append(unfaced).Append(" unfaced)")
                .Append(", damaged ").Append(damaged)
                .Append(", rubble ").Append(_director.Health.Breaches.Count)
                .Append(", keep ").Append(_director.Health.KeepFraction.ToString("0.###"))
                .Append(", rewards [");
            if (_director.Rewards != null)
                for (int i = 0; i < _director.Rewards.Active.Count; i++)
                {
                    ActiveReward reward = _director.Rewards.Active[i];
                    text.Append(i > 0 ? ", " : "").Append(reward.Def.Id).Append(" x").Append(reward.Stacks);
                    if (reward.Def.Timed) text.Append(" ").Append(reward.WavesLeft).Append("w");
                }
            text.Append("], offer ");
            if (_director.Offer == null) text.Append("none");
            else
            {
                text.Append(_director.Offer.Picked ? "picked" : "open").Append(" #").Append(_director.Offer.Index)
                    .Append(" rerolls ").Append(_director.Offer.RerollsDone).Append(" [");
                for (int i = 0; i < _director.Offer.Cards.Count; i++) text.Append(i > 0 ? ", " : "").Append(_director.Offer.Cards[i].Id);
                text.Append("]");
            }
            text.Append(", resumed ").Append(_director.Resumed);
            if (_director.ResumeRefusal != null) text.Append(", refused: ").Append(_director.ResumeRefusal);
            return text.ToString();
        }

        private static void Log(string step, string line) => Debug.Log("EVIDENCE autosave " + step + ": " + line);
    }
}
