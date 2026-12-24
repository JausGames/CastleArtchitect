using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>The size of one slot as the layout needs it: computed by the frame from <see cref="IHudSlot"/>.</summary>
    public struct HudSlotSize
    {
        /// <summary>Whether the slot shows; a hidden slot takes no space.</summary>
        public bool Visible;

        /// <summary>Open height, screen pixels.</summary>
        public float Height;

        /// <summary>Whether the slot can collapse.</summary>
        public bool Collapsible;

        /// <summary>Collapsed height, screen pixels (used only when <see cref="Collapsible"/>).</summary>
        public float CollapsedHeight;

        /// <summary>The player's fold choice.</summary>
        public HudFold Fold;

        /// <summary>A slot that cannot collapse.</summary>
        public static HudSlotSize Fixed(float height, bool visible = true) =>
            new HudSlotSize { Visible = visible, Height = height };

        /// <summary>A collapsible slot.</summary>
        public static HudSlotSize Folding(float height, float collapsedHeight, HudFold fold = HudFold.Auto,
            bool visible = true) =>
            new HudSlotSize
            {
                Visible = visible, Height = height, Collapsible = true, CollapsedHeight = collapsedHeight, Fold = fold
            };
    }

    /// <summary>One stacked zone laid out: a rect per slot (<see cref="Rect.zero"/> when hidden) and the fold decisions.</summary>
    public sealed class HudStack
    {
        /// <summary>Each slot's rect, in the order given.</summary>
        public Rect[] Rects;

        /// <summary>Whether each slot is drawn collapsed.</summary>
        public bool[] Collapsed;

        /// <summary>Whether the stack still reaches its limit after collapsing every <see cref="HudFold.Auto"/> slot.</summary>
        public bool Reaches;
    }

    /// <summary>What the frame and the stage need to draw: the screen and the panels the frame does not own.</summary>
    public struct HudScreen
    {
        /// <summary>Screen width and height in pixels.</summary>
        public float Width, Height;

        /// <summary><see cref="ClayUi.Scale"/>: 1080p pixels to screen pixels, user scale included.</summary>
        public float Scale;

        /// <summary>The help panel (top-left) when shown, else <see cref="Rect.zero"/>.</summary>
        public Rect HelpPanel;

        /// <summary>The stats panel (bottom-right) at its open size when shown, else <see cref="Rect.zero"/>.</summary>
        public Rect StatsPanel;
    }

    /// <summary>Every slot of the frame laid out for one context.</summary>
    public sealed class HudArrangement
    {
        /// <summary>The slots, in the order given to <see cref="HudColumnLayout.Arrange"/>.</summary>
        public IReadOnlyList<IHudSlot> Slots;

        /// <summary>Whether each slot is visible.</summary>
        public bool[] Visible;

        /// <summary>Each slot's rect (<see cref="Rect.zero"/> when hidden).</summary>
        public Rect[] Rects;

        /// <summary>Whether each slot is drawn collapsed.</summary>
        public bool[] Collapsed;

        /// <summary>Whether the column reaches the stats panel, so the frame asks the stats panel to fold.</summary>
        public bool FoldStats;
    }

    /// <summary>
    /// The HUD frame's layout as pure functions (story 065 AC-3): heights in, rects and fold decisions out, no IMGUI and
    /// no scene. The top-right column stacks top-down with the spec gap; when it would reach the stats panel, collapsible
    /// slots the player has not opened collapse, and if it still reaches, the stats panel is asked to fold (spec "Layout
    /// Zones"). The bottom-left list stacks bottom-up and collapses the same way before it reaches the help panel. The
    /// centre group is centred on the screen inside the room the help panel and the column leave.
    /// </summary>
    public static class HudColumnLayout
    {
        /// <summary>Width of the bottom-left list (active rewards), in 1080p pixels.</summary>
        public const float BottomLeftWidth = 320f;

        /// <summary>
        /// Stack slots top-down from <paramref name="top"/>, in the order given, <paramref name="gap"/> apart. When the
        /// bottom would pass <paramref name="limit"/>, every <see cref="HudFold.Auto"/> collapsible slot collapses;
        /// <see cref="HudStack.Reaches"/> says whether the bottom still passes it.
        /// </summary>
        public static HudStack StackDown(IReadOnlyList<HudSlotSize> sizes, float x, float top, float width, float gap,
            float limit) => Stack(sizes, x, top, width, gap, limit, true);

        /// <summary>
        /// Stack slots bottom-up from <paramref name="bottom"/>, the first in order at the bottom. When the top would pass
        /// above <paramref name="limit"/>, every <see cref="HudFold.Auto"/> collapsible slot collapses.
        /// </summary>
        public static HudStack StackUp(IReadOnlyList<HudSlotSize> sizes, float x, float bottom, float width, float gap,
            float limit) => Stack(sizes, x, bottom, width, gap, limit, false);

        /// <summary>
        /// Centre the visible slots as one group, top-down in order and <paramref name="gap"/> apart, between
        /// <paramref name="left"/> and <paramref name="right"/> and in the middle of the screen's height. Each gets the
        /// full width; a slot draws its own content centred inside it.
        /// </summary>
        public static Rect[] Centre(IReadOnlyList<HudSlotSize> sizes, float left, float right, float screenHeight,
            float gap)
        {
            var collapsed = new bool[sizes.Count];
            float y = (screenHeight - Extent(sizes, collapsed, gap)) * 0.5f;
            var rects = new Rect[sizes.Count];
            for (int i = 0; i < sizes.Count; i++)
            {
                if (!sizes[i].Visible) continue;
                rects[i] = new Rect(left, y, right - left, sizes[i].Height);
                y += sizes[i].Height + gap;
            }
            return rects;
        }

        /// <summary>
        /// Lay out every slot for <paramref name="context"/> on <paramref name="screen"/>: each zone's visible slots in
        /// <see cref="IHudSlot.Order"/> (equal orders keep the order given), sized by the slots themselves.
        /// </summary>
        public static HudArrangement Arrange(IReadOnlyList<IHudSlot> slots, HudContext context, HudScreen screen)
        {
            int count = slots.Count;
            var result = new HudArrangement
            {
                Slots = slots, Visible = new bool[count], Rects = new Rect[count], Collapsed = new bool[count]
            };
            float s = screen.Scale;
            float margin = ClayUi.Tuning.Margin * s;
            float gap = ClayUi.Tuning.Gap * s;
            bool helpShown = screen.HelpPanel.height > 0f;
            bool statsShown = screen.StatsPanel.height > 0f;

            // Top-right column.
            float columnWidth = ClayUi.Tuning.PanelWidth * s;
            float columnX = screen.Width - margin - columnWidth;
            List<int> column = InZone(slots, HudZone.TopRightColumn);
            List<HudSlotSize> sizes = Sizes(slots, column, columnWidth, context, result.Visible);
            float columnLimit = statsShown ? screen.StatsPanel.y - gap : screen.Height - margin;
            HudStack stack = StackDown(sizes, columnX, margin, columnWidth, gap, columnLimit);
            Copy(stack, column, result);
            result.FoldStats = statsShown && stack.Reaches;
            bool columnShown = false;
            foreach (HudSlotSize size in sizes) columnShown |= size.Visible;

            // Bottom-left list.
            float listWidth = BottomLeftWidth * s;
            List<int> list = InZone(slots, HudZone.BottomLeft);
            sizes = Sizes(slots, list, listWidth, context, result.Visible);
            float listLimit = helpShown ? screen.HelpPanel.yMax + gap : margin;
            Copy(StackUp(sizes, margin, screen.Height - margin, listWidth, gap, listLimit), list, result);

            // Centre: as wide as the screen's middle allows, clear of the help panel and the column.
            float middle = screen.Width * 0.5f;
            float leftEdge = helpShown ? screen.HelpPanel.xMax + gap : margin;
            float rightEdge = columnShown ? columnX - gap : screen.Width - margin;
            float half = Mathf.Max(0f, Mathf.Min(middle - leftEdge, rightEdge - middle));
            List<int> centre = InZone(slots, HudZone.Centre);
            sizes = Sizes(slots, centre, half * 2f, context, result.Visible);
            Rect[] centred = Centre(sizes, middle - half, middle + half, screen.Height, gap);
            for (int i = 0; i < centre.Count; i++) result.Rects[centre[i]] = centred[i];
            return result;
        }

        private static HudStack Stack(IReadOnlyList<HudSlotSize> sizes, float x, float start, float width, float gap,
            float limit, bool down)
        {
            int count = sizes.Count;
            var collapsed = new bool[count];
            for (int i = 0; i < count; i++)
                collapsed[i] = sizes[i].Visible && sizes[i].Collapsible && sizes[i].Fold == HudFold.Closed;
            bool reaches = Passes(start, Extent(sizes, collapsed, gap), limit, down);
            if (reaches)
            {
                for (int i = 0; i < count; i++)
                    if (sizes[i].Visible && sizes[i].Collapsible && sizes[i].Fold == HudFold.Auto) collapsed[i] = true;
                reaches = Passes(start, Extent(sizes, collapsed, gap), limit, down);
            }

            var rects = new Rect[count];
            float cursor = start;
            for (int i = 0; i < count; i++)
            {
                if (!sizes[i].Visible) continue;
                float height = collapsed[i] ? sizes[i].CollapsedHeight : sizes[i].Height;
                rects[i] = down ? new Rect(x, cursor, width, height) : new Rect(x, cursor - height, width, height);
                cursor += down ? height + gap : -(height + gap);
            }
            return new HudStack { Rects = rects, Collapsed = collapsed, Reaches = reaches };
        }

        private static bool Passes(float start, float extent, float limit, bool down) =>
            extent > 0f && (down ? start + extent > limit : start - extent < limit);

        // Total height of the visible slots and the gaps between them.
        private static float Extent(IReadOnlyList<HudSlotSize> sizes, bool[] collapsed, float gap)
        {
            float extent = 0f;
            int shown = 0;
            for (int i = 0; i < sizes.Count; i++)
            {
                if (!sizes[i].Visible) continue;
                extent += collapsed[i] ? sizes[i].CollapsedHeight : sizes[i].Height;
                shown++;
            }
            return shown > 1 ? extent + gap * (shown - 1) : extent;
        }

        // The indices of a zone's slots, sorted by order; equal orders keep their given order (insertion sort is stable).
        private static List<int> InZone(IReadOnlyList<IHudSlot> slots, HudZone zone)
        {
            var indices = new List<int>();
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].Zone != zone) continue;
                int at = indices.Count;
                while (at > 0 && slots[indices[at - 1]].Order > slots[i].Order) at--;
                indices.Insert(at, i);
            }
            return indices;
        }

        private static List<HudSlotSize> Sizes(IReadOnlyList<IHudSlot> slots, List<int> indices, float width,
            HudContext context, bool[] visible)
        {
            var sizes = new List<HudSlotSize>(indices.Count);
            foreach (int index in indices)
            {
                IHudSlot slot = slots[index];
                bool shown = slot.Visible(context);
                visible[index] = shown;
                sizes.Add(new HudSlotSize
                {
                    Visible = shown,
                    Height = shown ? slot.Height(width, context) : 0f,
                    Collapsible = slot.Collapsible,
                    CollapsedHeight = shown && slot.Collapsible ? slot.CollapsedHeight(width, context) : 0f,
                    Fold = slot.Fold
                });
            }
            return sizes;
        }

        private static void Copy(HudStack stack, List<int> indices, HudArrangement result)
        {
            for (int i = 0; i < indices.Count; i++)
            {
                result.Rects[indices[i]] = stack.Rects[i];
                result.Collapsed[indices[i]] = stack.Collapsed[i];
            }
        }
    }
}
