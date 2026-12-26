using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>What the player did to the hint tile on this pass.</summary>
    public enum HintTileAction
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>Clicked "Got it".</summary>
        GotIt,
        /// <summary>Clicked "Hide all hints".</summary>
        HideAll,
        /// <summary>Clicked the unit's stamp.</summary>
        Stamp
    }

    /// <summary>
    /// The hint tile (story 064; UX spec "Hint tile"): a <see cref="ClayUi.Callout"/> with "Got it" and "Hide all hints"
    /// under the text, bottom-centre. Its place is a pure function, so EditMode tests call it without IMGUI.
    /// </summary>
    public static class HintTile
    {
        // 1080p pixels: the shorter buttons of the compact tile, used only where the full one has no room under the picker.
        private const float CompactButtonHeight = ClayUi.Tuning.KeycapHeight + ClayUi.Tuning.Gap * 0.5f;

        /// <summary>How far a callout's wedge reaches out of the tile, in screen pixels.</summary>
        public static float WedgeReach(float scale) => ClayUi.Tuning.WedgeSize * (1f - ClayUi.Tuning.WedgeTuck) * scale;

        /// <summary>
        /// Where the tile goes: centred, <paramref name="bottomOffset"/> above the bottom, no wider than
        /// <paramref name="maxWidth"/>, moved or narrowed to stay off <paramref name="keepClear"/> and on the screen. With
        /// <paramref name="under"/> (the reward picker) it stays below that rect and its wedge, sitting as low as the screen
        /// margin if it has to; false when even that leaves no room.
        /// </summary>
        /// <param name="screen">Screen size in pixels.</param>
        /// <param name="scale"><see cref="ClayUi.Scale"/>.</param>
        /// <param name="maxWidth">Widest tile, 1080p pixels.</param>
        /// <param name="bottomOffset">Space under the tile, 1080p pixels.</param>
        /// <param name="keepClear">Panels left and right of centre the tile must not overlap (screen pixels).</param>
        /// <param name="under">A rect the tile must stay below, or null.</param>
        /// <param name="heightFor">The tile's height at a given width.</param>
        /// <param name="tile">The place found.</param>
        public static bool TryPlace(Vector2 screen, float scale, float maxWidth, float bottomOffset,
            IReadOnlyList<Rect> keepClear, Rect? under, Func<float, float> heightFor, out Rect tile)
        {
            float margin = ClayUi.Tuning.Margin * scale;
            float gap = ClayUi.Tuning.Gap * scale;
            float left = margin, right = screen.x - margin;
            while (true)
            {
                float width = Mathf.Min(maxWidth * scale, right - left);
                float height = heightFor(width);
                float y = screen.y - bottomOffset * scale - height;
                if (under.HasValue)
                    y = Mathf.Min(Mathf.Max(y, under.Value.yMax + WedgeReach(scale)), screen.y - margin - height);
                tile = new Rect(Mathf.Clamp((screen.x - width) * 0.5f, left, right - width), y, width, height);

                // A panel level with the tile moves that side's limit in; the limits only tighten, so this ends.
                bool tightened = false;
                foreach (Rect panel in keepClear)
                {
                    if (panel.height <= 0f || panel.yMax + gap <= tile.y || panel.y - gap >= tile.yMax) continue;
                    if (panel.center.x < screen.x * 0.5f)
                    {
                        if (panel.xMax + gap <= left) continue;
                        left = panel.xMax + gap;
                    }
                    else
                    {
                        if (panel.x - gap >= right) continue;
                        right = panel.x - gap;
                    }
                    tightened = true;
                }
                if (!tightened) break;
            }
            return !under.HasValue || tile.y >= under.Value.yMax + WedgeReach(scale) - 0.5f;
        }

        /// <summary>The tile's height at <paramref name="width"/>: the callout's text with the buttons under it.</summary>
        public static float Height(ClayUi ui, float width, string text, bool compact)
        {
            float full = ui.CalloutHeight(width, text) + ClayUi.S(ClayUi.Tuning.Gap);
            return compact
                ? full - ClayUi.S(ClayUi.Tuning.Pad) + ClayUi.S(CompactButtonHeight + ClayUi.Tuning.Gap)
                : full + ClayUi.S(ClayUi.Tuning.ButtonHeight);
        }

        /// <summary>
        /// Draw the tile into <paramref name="rect"/> (sized by <see cref="Height"/>), its wedge toward
        /// <paramref name="target"/>. A unit hint's <paramref name="stamp"/> replaces the info icon and can be clicked.
        /// </summary>
        public static HintTileAction Draw(ClayUi ui, Rect rect, string text, Rect? target, ClayGlyph stamp, bool compact)
        {
            rect = ui.Callout(rect, text, target); // clamped on screen, also while it slides in: the buttons follow it
            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            var action = HintTileAction.None;

            if (!stamp.IsNone)
            {
                float size = ClayUi.S(ClayUi.Tuning.IconSize);
                var icon = new Rect(rect.x + pad, rect.y + pad, size, size);
                ui.Glyph(icon, stamp);
                if (icon.Contains(Event.current.mousePosition)) ui.FocusRing(icon);
                if (GUI.Button(icon, GUIContent.none, GUIStyle.none)) action = HintTileAction.Stamp;
            }

            float height = ClayUi.S(compact ? CompactButtonHeight : ClayUi.Tuning.ButtonHeight);
            float y = rect.yMax - (compact ? gap : pad) - height;
            float gotWidth = ui.Measure(HintStrings.GotIt, ClayText.Strong) + ui.KeycapWidth(HintStrings.GotItKey) + gap * 5f;
            float hideWidth = ui.Measure(HintStrings.HideAll, ClayText.Strong) + gap * 4f;
            var got = new Rect(rect.xMax - pad - gotWidth, y, gotWidth, height);
            var hide = new Rect(got.x - gap - hideWidth, y, hideWidth, height);
            if (ui.Button(got, "hint.got", HintStrings.GotIt, HintStrings.GotItKey, true)) action = HintTileAction.GotIt;
            if (ui.Button(hide, "hint.hide", HintStrings.HideAll, string.Empty, false)) action = HintTileAction.HideAll;
            return action;
        }
    }
}
