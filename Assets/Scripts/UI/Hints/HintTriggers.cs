using System.Collections.Generic;
using CastleArchitect.Siege;

namespace CastleArchitect.UI
{
    /// <summary>What the hint conditions read from the game, as it is now (story 064).</summary>
    public struct HintFacts
    {
        /// <summary>The current phase.</summary>
        public GamePhase Phase;
        /// <summary>Blocks above the number the board started with.</summary>
        public int BlocksBuilt;
        /// <summary>Time played in the current Build.</summary>
        public float BuildSeconds;
        /// <summary>Whether a price has shown by the cursor in the current Build.</summary>
        public bool PriceShown;
        /// <summary>Whether the reward picker is on screen.</summary>
        public bool PickerShown;
        /// <summary>Whether something is damaged or left as rubble.</summary>
        public bool MendHasWork;
        /// <summary>Whether the next-wave preview shows a boss.</summary>
        public bool BossShown;
        /// <summary>Whether the Sandbox attack setup panel is there.</summary>
        public bool AttackSetupShown;
        /// <summary>The unit types showing in the preview (Siege) or counted above 0 (Sandbox); may be null.</summary>
        public ICollection<string> UnitTypes;
    }

    /// <summary>
    /// The hint conditions as pure functions. Each is bounded to its phase, so a hint whose moment has passed leaves and
    /// never holds back the next one. The mode is the table's (<see cref="HintDef.ShowsIn"/>), checked by the queue.
    /// </summary>
    public static class HintTriggers
    {
        /// <summary>Whether <paramref name="hint"/>'s condition holds.</summary>
        public static bool IsTrue(HintDef hint, in HintFacts facts)
        {
            bool build = facts.Phase == GamePhase.Build;
            switch (hint.Trigger)
            {
                case HintTrigger.FirstBuild: return build;
                case HintTrigger.BlocksBuilt: return build && facts.BlocksBuilt >= hint.Blocks;
                case HintTrigger.PriceShown: return build && facts.PriceShown;
                case HintTrigger.BuildReady:
                    return build && (facts.BlocksBuilt >= hint.Blocks || facts.BuildSeconds >= hint.Seconds);
                case HintTrigger.Attack: return facts.Phase == GamePhase.Test;
                case HintTrigger.RewardPicker: return facts.PickerShown;
                case HintTrigger.BuildDamaged: return build && facts.MendHasWork;
                case HintTrigger.BossPreview: return build && facts.BossShown;
                case HintTrigger.SandboxSetup: return build && facts.AttackSetupShown;
                case HintTrigger.SandboxReport: return facts.Phase == GamePhase.Review;
                case HintTrigger.UnitShowing:
                    return build && facts.UnitTypes != null && facts.UnitTypes.Contains(hint.UnitId);
                default: return false;
            }
        }
    }
}
