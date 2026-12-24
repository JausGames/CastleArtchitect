using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Between-waves panel (UX spec "Siege HUD"): the mend tool (K), repair all with its price (Shift+K) and the damaged and
    /// rubble counts. Siege Build and Review, under the next-wave panel. The spec shows it only while something is damaged
    /// or rubble remains; story 082 adds that to its own visibility. The stats panel folds while it is open whenever the
    /// column would reach it.
    /// TODO(082): placeholder from story 065, empty and hidden. Story 082 replaces this class's body and keeps the file,
    /// the zone, the order and the registration.
    /// </summary>
    public sealed class BetweenWavesSlot : HudPlaceholderSlot
    {
        /// <summary>The slot's place: under the next-wave panel.</summary>
        public const int SlotOrder = 200;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new BetweenWavesSlot());

        /// <inheritdoc/>
        public override HudZone Zone => HudZone.TopRightColumn;

        /// <inheritdoc/>
        public override int Order => SlotOrder;

        /// <inheritdoc/>
        public override string OwnerStory => "082";

        /// <inheritdoc/>
        public override bool InState(HudContext context) =>
            context.Mode == GameMode.Siege && context.Phase != GamePhase.Test && !context.EndScreenUp;
    }
}
