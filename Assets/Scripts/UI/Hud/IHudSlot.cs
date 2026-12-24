using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The three zones the HUD frame owns (UX spec <c>front-end-screens.md</c>, "Layout Zones"). The help panel (top-left),
    /// the stats panel (bottom-right) and the hint tile (bottom-centre) keep their own places; the frame only reads them so
    /// its slots never overlap them.
    /// </summary>
    public enum HudZone
    {
        /// <summary>The top-right column (380 wide): slots stack top-down with the spec gap.</summary>
        TopRightColumn,

        /// <summary>The bottom-left list (active rewards): slots stack bottom-up from the bottom-left corner.</summary>
        BottomLeft,

        /// <summary>The centre (reward picker, end of run): visible slots are centred as one group.</summary>
        Centre
    }

    /// <summary>The player's choice for a collapsible slot.</summary>
    public enum HudFold
    {
        /// <summary>Open unless the zone runs out of room, then collapsed (the slot "starts collapsed").</summary>
        Auto,

        /// <summary>Opened by the player: stays open; in the column the stats panel folds instead.</summary>
        Open,

        /// <summary>Closed by the player: always collapsed.</summary>
        Closed
    }

    /// <summary>What a slot needs to know to decide whether and how it shows: the phase, the mode and the end screen.</summary>
    public readonly struct HudContext
    {
        /// <summary>The current phase (Build, Test, Review).</summary>
        public readonly GamePhase Phase;

        /// <summary>The run's mode (story 070).</summary>
        public readonly GameMode Mode;

        /// <summary>Whether an end screen (lost wave, won run, later end of run) is up.</summary>
        public readonly bool EndScreenUp;

        /// <summary>Make a context.</summary>
        public HudContext(GamePhase phase, GameMode mode, bool endScreenUp)
        {
            Phase = phase;
            Mode = mode;
            EndScreenUp = endScreenUp;
        }
    }

    /// <summary>
    /// One slot of the HUD frame (story 065): one small class per panel, in its own file, registered from that file with
    /// <see cref="HudFrame.Register{T}"/>. The frame asks every slot whether it is visible, how tall it is, lays the visible
    /// ones out in their zone and then has each draw into its rect. Adding a slot never edits the frame or another slot.
    /// Sizes and rects are screen pixels (already scaled by <see cref="ClayUi.S"/>), y from the top (IMGUI).
    /// </summary>
    public interface IHudSlot
    {
        /// <summary>The zone the slot sits in.</summary>
        HudZone Zone { get; }

        /// <summary>Its place in the zone: lower first (top of the column, bottom of the bottom-left list).</summary>
        int Order { get; }

        /// <summary>Whether the slot shows in this phase and mode. A slot that is not visible takes no space.</summary>
        bool Visible(HudContext context);

        /// <summary>The slot's open height for a given width.</summary>
        float Height(float width, HudContext context);

        /// <summary>Whether the slot can collapse to <see cref="CollapsedHeight"/> when the zone runs out of room.</summary>
        bool Collapsible { get; }

        /// <summary>The slot's collapsed height (used only when <see cref="Collapsible"/>).</summary>
        float CollapsedHeight(float width, HudContext context);

        /// <summary>The player's fold choice; <see cref="HudFold.Auto"/> for a slot that cannot collapse.</summary>
        HudFold Fold { get; }

        /// <summary>Draw the slot into its rect (inside <c>OnGUI</c>), collapsed or open as the frame decided.</summary>
        void Draw(Rect rect, HudContext context, bool collapsed);

        /// <summary>
        /// Add the rects that must catch clicks (so they never reach the board) to <paramref name="into"/>. Usually the
        /// whole rect; a slot whose rect has gaps (the phase panel and its buttons) or wide margins (a centred picker) adds
        /// only what it draws.
        /// </summary>
        void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into);

        /// <summary>Once per frame (<c>Update</c>) while visible: the slot's own keys.</summary>
        void Tick(HudContext context);
    }
}
