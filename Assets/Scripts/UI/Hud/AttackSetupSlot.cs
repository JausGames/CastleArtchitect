using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Sandbox attack setup (UX spec "Sandbox attack panel"): unit counters, sides, Rewards… and Scenarios…, and the Attack
    /// button. Sandbox Build, in place of the phase panel. Collapsible to one summary row; it starts collapsed when the
    /// column would reach the stats panel, and the stats panel folds while the player keeps it open.
    /// TODO(078): placeholder from story 065, empty and hidden. Story 078 replaces this class's body (it may implement
    /// <see cref="IHudSlot"/> directly, with <see cref="IHudSlot.Fold"/> following the summary row's fold button) and
    /// keeps the file, the zone, the order and the registration, and sets <see cref="ReplacesPhasePanel"/>.
    /// </summary>
    public sealed class AttackSetupSlot : HudPlaceholderSlot
    {
        /// <summary>The slot's place: top of the column, where the phase panel is in the other phases.</summary>
        public const int SlotOrder = 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new AttackSetupSlot());

        /// <summary>
        /// Whether this panel takes the phase panel's place in Sandbox Build (read by <see cref="PhaseSlot"/>). False until
        /// story 078 fills it, so Sandbox Build keeps today's phase panel and Test button; <see cref="HudDemoStage"/> sets
        /// it while its stub stands in.
        /// </summary>
        public static bool ReplacesPhasePanel { get; set; }

        /// <inheritdoc/>
        public override HudZone Zone => HudZone.TopRightColumn;

        /// <inheritdoc/>
        public override int Order => SlotOrder;

        /// <inheritdoc/>
        public override string OwnerStory => "078";

        /// <inheritdoc/>
        public override bool Collapsible => true;

        /// <inheritdoc/>
        public override bool InState(HudContext context) =>
            context.Mode == GameMode.Sandbox && context.Phase == GamePhase.Build && !context.EndScreenUp;
    }
}
