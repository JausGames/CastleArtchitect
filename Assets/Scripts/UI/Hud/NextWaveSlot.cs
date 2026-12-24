using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Next-wave panel (UX spec "Siege HUD"): the next wave's units with counts and the boss mark (story 084) and, every
    /// fifth wave, the challenge row with its bonus (story 085). Siege Build, under the phase panel; hidden during a wave.
    /// TODO(084): placeholder from story 065, empty and hidden. Story 084 replaces this class's body and keeps the file,
    /// the zone, the order and the registration. TODO(085): the challenge row is drawn inside this panel.
    /// </summary>
    public sealed class NextWaveSlot : HudPlaceholderSlot
    {
        /// <summary>The slot's place: under the phase panel.</summary>
        public const int SlotOrder = 100;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new NextWaveSlot());

        /// <inheritdoc/>
        public override HudZone Zone => HudZone.TopRightColumn;

        /// <inheritdoc/>
        public override int Order => SlotOrder;

        /// <inheritdoc/>
        public override string OwnerStory => "084";

        /// <inheritdoc/>
        public override bool InState(HudContext context) =>
            context.Mode == GameMode.Siege && context.Phase == GamePhase.Build && !context.EndScreenUp;
    }
}
