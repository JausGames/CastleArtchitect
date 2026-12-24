using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Reward picker (UX spec "Reward picker"): three cards, Reroll and Look at the castle, centred over the Review scene
    /// with no scrim. Siege Review. The slot is given the centre's width, the room the help panel and the column leave;
    /// at UI scale 150 % on 1080p that is about 700 px, narrower than three 300 px cards scaled to 450, so the picker must
    /// fit its cards into the width it is given (and report only the cards and buttons as its hit rects).
    /// TODO(083): placeholder from story 065, empty and hidden. Story 083 replaces this class's body and keeps the file,
    /// the zone, the order and the registration.
    /// </summary>
    public sealed class RewardPickerSlot : HudPlaceholderSlot
    {
        /// <summary>The slot's place in the centre group.</summary>
        public const int SlotOrder = 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new RewardPickerSlot());

        /// <inheritdoc/>
        public override HudZone Zone => HudZone.Centre;

        /// <inheritdoc/>
        public override int Order => SlotOrder;

        /// <inheritdoc/>
        public override string OwnerStory => "083";

        /// <inheritdoc/>
        public override bool InState(HudContext context) =>
            context.Mode == GameMode.Siege && context.Phase == GamePhase.Review && !context.EndScreenUp;
    }
}
