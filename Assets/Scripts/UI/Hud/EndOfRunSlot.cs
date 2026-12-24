using CastleArchitect.Mode;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// End of run (UX spec "End of run (Siege)"): waves survived, best, the last wave's report, the board, and New run /
    /// Retry this board / Title screen, centred over Lose lighting. Siege, while the end screen is up; it replaces "Keep
    /// lost" in Siege, so story 082 also stops <see cref="EndScreens"/> drawing that panel in Siege.
    /// TODO(082): placeholder from story 065, empty and hidden. Story 082 replaces this class's body and keeps the file,
    /// the zone, the order and the registration.
    /// </summary>
    public sealed class EndOfRunSlot : HudPlaceholderSlot
    {
        /// <summary>The slot's place in the centre group (never shown with the picker).</summary>
        public const int SlotOrder = 10;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new EndOfRunSlot());

        /// <inheritdoc/>
        public override HudZone Zone => HudZone.Centre;

        /// <inheritdoc/>
        public override int Order => SlotOrder;

        /// <inheritdoc/>
        public override string OwnerStory => "082";

        /// <inheritdoc/>
        public override bool InState(HudContext context) => context.Mode == GameMode.Siege && context.EndScreenUp;
    }
}
