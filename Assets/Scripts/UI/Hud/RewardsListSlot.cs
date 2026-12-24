using CastleArchitect.Mode;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Active rewards list (UX spec "Siege HUD", bottom-left): each picked reward with "run" or its waves left, folding
    /// from its header. Siege, every phase; the spec hides it while no reward is active, which story 083 adds to its own
    /// visibility. It starts collapsed when it would reach the help panel.
    /// TODO(083): placeholder from story 065, empty and hidden. Story 083 replaces this class's body and keeps the file,
    /// the zone, the order and the registration.
    /// </summary>
    public sealed class RewardsListSlot : HudPlaceholderSlot
    {
        /// <summary>The slot's place: the bottom of the bottom-left list.</summary>
        public const int SlotOrder = 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new RewardsListSlot());

        /// <inheritdoc/>
        public override HudZone Zone => HudZone.BottomLeft;

        /// <inheritdoc/>
        public override int Order => SlotOrder;

        /// <inheritdoc/>
        public override string OwnerStory => "083";

        /// <inheritdoc/>
        public override bool Collapsible => true;

        /// <inheritdoc/>
        public override bool InState(HudContext context) => context.Mode == GameMode.Siege && !context.EndScreenUp;
    }
}
