using System;
using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Sandbox attack setup (story 078; UX spec <c>front-end-screens.md</c>, "Sandbox attack panel"): a counter per unit type,
    /// the side chips around a board glyph (the six sides of story 075, by compass name, and Any), and the Attack button with
    /// the total. Sandbox Build, in place of the phase panel. Collapsible to one summary row and the Attack button; it starts
    /// collapsed when the column would reach the stats panel, and the stats panel folds while the player keeps it open.
    /// Attack is greyed with the reason chip while it would be refused (no unit, no side, a closed wall, water, a side cut off).
    /// A unit's icon opens the unit legend on it. Display and requests only: the setup is the director's
    /// <see cref="SiegeDirector.AttackSetup"/>. Keys: Enter attacks, Up/Down/Tab move between the counters and chips,
    /// Left/Right change the focused counter (Shift ±5), P shows the enemy route. Story 079: Rewards… (with the number
    /// switched on) opens the reward list and Scenarios… the save/load panel on its Scenarios tab.
    /// </summary>
    public sealed class AttackSetupSlot : IHudSlot
    {
        /// <summary>The slot's place: top of the column, where the phase panel is in the other phases.</summary>
        public const int SlotOrder = 0;

        // Spec mockup: rows a little tighter than the Settings rows, so the open panel fits 1080p at 100 %.
        private const float RowHeight = 36f;
        private const float RowGap = 4f;
        private const int SideColumns = 3, SideRows = 4;
        private const string FromText = "FROM";
        private const string AnyText = "Any";
        private const string TitleText = "Attack setup";
        private const string RewardsText = "Rewards…";
        private const string ScenariosText = "Scenarios…";

        // The compass layout of the spec's mockup: N on top, NW and NE beside the board glyph, SW and SE below, then S and Any.
        // Each entry is a side (0 to 5), AnySlot for the Any chip, GlyphSlot for the board, or EmptySlot. Read row by row.
        private const int AnySlot = -2, GlyphSlot = -3, EmptySlot = -4;
        private static readonly int[] s_sideGrid =
        {
            EmptySlot, 1, EmptySlot,
            2, GlyphSlot, 0,
            3, EmptySlot, 5,
            EmptySlot, 4, AnySlot
        };

        private readonly HudFrame _frame;
        private readonly FocusList _focus = new FocusList();
        private List<UnitLegendRow> _rows;
        private ClayGlyph[] _glyphs;
        private HudFold _fold = HudFold.Auto;
        private bool _drawnCollapsed;
        private int _summaryVersion = -1;
        private string _summary, _attackLabel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new AttackSetupSlot(frame));

        /// <summary>Make the slot for a frame.</summary>
        public AttackSetupSlot(HudFrame frame) => _frame = frame;

        /// <summary>
        /// Whether this panel takes the phase panel's place in Sandbox (read by <see cref="PhaseSlot"/>): always, since story 078
        /// filled it. In Sandbox Test and Review <see cref="SandboxAttackSlot"/> stands in for the phase panel.
        /// </summary>
        public static bool ReplacesPhasePanel => true;

        private SiegeDirector Director => _frame.Director;
        private SandboxAttack Setup => Director.AttackSetup;

        /// <inheritdoc/>
        public HudZone Zone => HudZone.TopRightColumn;

        /// <inheritdoc/>
        public int Order => SlotOrder;

        /// <inheritdoc/>
        public bool Collapsible => true;

        /// <summary>The player's fold choice from the fold button: Open or Closed once pressed, Auto before.</summary>
        public HudFold Fold => _fold;

        /// <summary>Sandbox Build with no end screen, once the director holds a setup.</summary>
        public bool Visible(HudContext context) =>
            context.Mode == GameMode.Sandbox && context.Phase == GamePhase.Build && !context.EndScreenUp && Setup != null;

        // ---- Layout, in 1080p pixels ---------------------------------------------------------------------------------

        private float RefusalHeight => Director.AttackRefusal != null ? ClayUi.Tuning.ChipHeight + ClayUi.Tuning.Gap : 0f;

        private float FooterHeight => RefusalHeight + ClayUi.Tuning.ButtonHeight;

        private float CountersHeight => Setup.Types.Count * RowHeight + Mathf.Max(0, Setup.Types.Count - 1) * RowGap;

        private const float SidesHeight = SideRows * RowHeight + (SideRows - 1) * RowGap;

        /// <summary>Title, counters, FROM and the side chips, the reason chip when refused, and Attack.</summary>
        public float Height(float width, HudContext context) => ClayUi.S(ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight +
            ClayUi.Tuning.Gap + CountersHeight + ClayUi.Tuning.Gap + ClayUi.Tuning.BodyLine + RowGap + SidesHeight +
            ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight + ClayUi.Tuning.Gap + FooterHeight);

        /// <summary>The summary row ("ATTACK · 24 units · 2 sides"), the reason chip when refused, and Attack.</summary>
        public float CollapsedHeight(float width, HudContext context) =>
            ClayUi.S(ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap + FooterHeight);

        /// <inheritdoc/>
        public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into) => into.Add(rect);

        // ---- Keys ----------------------------------------------------------------------------------------------------

        /// <summary>Enter: Attack (unless a side chip has the focus: Enter flips it); P: the enemy route.</summary>
        public void Tick(HudContext context)
        {
            if (SaveLoadPanel.IsOpen) return; // the save / load panel owns the keyboard while open (story 027)
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.enterKey.wasPressedThisFrame && !ChipFocused() && !HintDirector.TookEnter) Director.StartAttack(); // story 064: Enter on a hint is "Got it"
            else if (keyboard[PathPreviewView.ToggleKey].wasPressedThisFrame && Director.PathPreview != null)
                Director.PathPreview.Toggle();
        }

        // The counters come first in the focus order, then the side chips in grid order, then Rewards… and Scenarios….
        private bool ChipFocused() => !_drawnCollapsed && _focus.Focused >= Setup.Types.Count;

        // ---- Drawing -------------------------------------------------------------------------------------------------

        /// <inheritdoc/>
        public void Draw(Rect rect, HudContext context, bool collapsed)
        {
            ClayUi ui = _frame.Ui;
            _focus.Begin(Event.current);
            _drawnCollapsed = collapsed;

            Rect home = rect;
            Rect panel = ui.SlideIn("banner", "sandbox-setup", home, new Vector2(home.width + ClayUi.S(ClayUi.Tuning.Margin), 0f));
            ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float x = panel.x + pad;
            float width = panel.width - pad * 2f;
            float y = panel.y + pad;

            RefreshText();
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            DrawTitleRow(new Rect(x, y, width, titleRow), collapsed);
            y += titleRow + gap;

            if (!collapsed)
            {
                y = DrawCounters(x, y, width) + gap;
                ui.Label(new Rect(x, y, width, ClayUi.S(ClayUi.Tuning.BodyLine)), FromText, ClayText.Strong, ClayUi.Tuning.KilnInk);
                y += ClayUi.S(ClayUi.Tuning.BodyLine + RowGap);
                y = DrawSides(x, y, width) + gap;
                DrawExtras(x, y, width);
                y += ClayUi.S(ClayUi.Tuning.ButtonHeight) + gap;
            }

            string refusal = Director.AttackRefusal;
            float chipHeight = ClayUi.S(ClayUi.Tuning.ChipHeight);
            if (refusal != null)
            {
                ui.Chip(new Rect(x, y, width, chipHeight), ClayIcon.Refused, ClayUi.Tuning.InvalidGrey, refusal);
                y += chipHeight + gap;
            }
            if (ui.Button(new Rect(x, y, width, ClayUi.S(ClayUi.Tuning.ButtonHeight)), "attack", _attackLabel, "Enter", true,
                    refusal == null))
                Director.StartAttack();
        }

        // Open: the arch icon, "Attack setup" and the fold arrow (▴). Collapsed: the summary and the unfold arrow (▾).
        private void DrawTitleRow(Rect row, bool collapsed)
        {
            ClayUi ui = _frame.Ui;
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            ui.Icon(new Rect(row.x, row.y + (row.height - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.FiredTerracotta);
            var fold = new Rect(row.xMax - row.height, row.y, row.height, row.height);
            var text = new Rect(row.x + icon + gap, row.y, fold.x - row.x - icon - gap * 2f, row.height);
            if (collapsed) ui.Label(text, _summary, ClayText.Strong, ClayUi.Tuning.KilnInk);
            else ui.Label(text, TitleText, ClayText.Heading, ClayUi.Tuning.KilnInk);
            ui.Label(fold, collapsed ? "▾" : "▴", ClayText.Heading, ClayUi.Tuning.InnerLine, TextAnchor.MiddleCenter);
            if (fold.Contains(Event.current.mousePosition)) ui.FocusRing(fold);
            if (GUI.Button(fold, GUIContent.none, GUIStyle.none)) _fold = collapsed ? HudFold.Open : HudFold.Closed;
        }

        private float DrawCounters(float x, float y, float width)
        {
            ClayUi ui = _frame.Ui;
            EnsureRows();
            float row = ClayUi.S(RowHeight);
            for (int i = 0; i < Setup.Types.Count; i++)
            {
                string type = Setup.Types[i];
                UnitLegendRow legend = RowOf(type);
                var rect = new Rect(x, y, width, row);
                FocusState focus = _focus.Add(FocusKind.Counter, true, rect);
                CounterResult result = ui.Counter(rect, "sandbox-" + type, _glyphs[i], legend != null ? legend.Name : type,
                    Setup.CountOf(type), 0, Setup.Settings.MaxCount, null, focus);
                if (result.Value != Setup.CountOf(type)) Setup.SetCount(type, result.Value);
                if (result.IconClicked) OpenLegend(type);
                y += row + ClayUi.S(RowGap);
            }
            return y - ClayUi.S(RowGap);
        }

        private float DrawSides(float x, float y, float width)
        {
            ClayUi ui = _frame.Ui;
            float gap = ClayUi.S(RowGap);
            float row = ClayUi.S(RowHeight);
            float column = (width - gap * (SideColumns - 1)) / SideColumns;
            for (int i = 0; i < s_sideGrid.Length; i++)
            {
                var rect = new Rect(x + (i % SideColumns) * (column + gap), y + (i / SideColumns) * (row + gap), column, row);
                int slot = s_sideGrid[i];
                if (slot == EmptySlot) continue;
                if (slot == GlyphSlot)
                {
                    DrawBoardGlyph(new Rect(rect.x, rect.y, rect.width, row * 2f + gap)); // the cell under it is empty
                    continue;
                }
                bool any = slot == AnySlot;
                bool on = any ? Setup.AnySide : Setup.HasSide(slot);
                FocusState focus = _focus.Add(FocusKind.Chip, true, rect);
                bool next = ui.ChoiceChip(rect, any ? "sandbox-any" : "sandbox-side-" + slot,
                    any ? AnyText : SandboxAttack.SideLabel(slot), on, focus);
                if (next == on) continue;
                if (any) Setup.SetAnySide(next);
                else Setup.SetSide(slot, next);
            }
            return y + ClayUi.S(SidesHeight);
        }

        // Story 079: the two extras above Attack. A mouse click drops the focus, so the next Enter attacks, not reopens.
        private void DrawExtras(float x, float y, float width)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float half = (width - gap) * 0.5f;
            float height = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            int on = Director.Rewards != null ? Director.Rewards.Active.Count : 0;
            string rewards = on > 0 ? RewardsText + " (" + on + ")" : RewardsText;
            if (ExtraButton(new Rect(x, y, half, height), "sandbox-rewards", rewards, Director.CanSwitchRewards))
            {
                var panel = UnityEngine.Object.FindFirstObjectByType<RewardListPanel>();
                if (panel != null) panel.Open();
            }
            if (ExtraButton(new Rect(x + half + gap, y, half, height), "sandbox-scenarios", ScenariosText, true))
            {
                var panel = UnityEngine.Object.FindFirstObjectByType<SaveLoadPanel>();
                if (panel != null) panel.OpenScenarios();
            }
        }

        private bool ExtraButton(Rect rect, string id, string label, bool enabled)
        {
            FocusState focus = _focus.Add(FocusKind.Button, enabled, rect);
            bool clicked = _frame.Ui.Button(rect, id, label, null, false, enabled);
            if (focus.Focused) _frame.Ui.FocusRing(rect);
            if (clicked) _focus.Blur();
            return clicked || focus.Activated;
        }

        // The board between the chips: a recessed tile with a ring of dots, one per side, lit where units can come from.
        private void DrawBoardGlyph(Rect cell)
        {
            ClayUi ui = _frame.Ui;
            float size = Mathf.Min(cell.width, cell.height);
            var board = new Rect(cell.center.x - size * 0.5f, cell.center.y - size * 0.5f, size, size);
            ui.Tile(board, ClayUi.Tuning.PanelShade);
            float dot = ClayUi.S(10f);
            float radius = size * 0.32f;
            for (int side = 0; side < BoardSides.Count; side++)
            {
                float angle = (60f * side + 30f) * Mathf.Deg2Rad; // the middle of side k, counter-clockwise from east, north up
                var centre = new Vector2(board.center.x + Mathf.Cos(angle) * radius, board.center.y - Mathf.Sin(angle) * radius);
                bool lit = Setup.AnySide || Setup.HasSide(side);
                ui.Tile(new Rect(centre.x - dot * 0.5f, centre.y - dot * 0.5f, dot, dot),
                    lit ? ClayUi.Tuning.FiredTerracotta : ClayUi.Tuning.GlazeCream);
            }
        }

        // The summary row and the Attack label change only with the setup.
        private void RefreshText()
        {
            if (Setup.Version == _summaryVersion && _summary != null) return;
            _summaryVersion = Setup.Version;
            int total = Setup.Total;
            int sides = Setup.SideCount;
            string units = total == 1 ? "1 unit" : total + " units";
            _summary = "ATTACK · " + units + " · " + (Setup.AnySide ? "any side" : sides == 1 ? "1 side" : sides + " sides");
            _attackLabel = "Attack (" + units + ")";
        }

        // ---- Units: names, glyphs, legend ----------------------------------------------------------------------------

        // The legend's rows give each unit its name, letter and board tint, and its authored icon once there is one (story 066).
        private void EnsureRows()
        {
            if (_rows != null) return;
            var facts = new List<UnitFacts>();
            foreach (string id in Setup.Types) facts.Add(new UnitFacts(id, Director.Units[id].Speed, Director.Units[id].Health));
            var text = Resources.Load<TextAsset>(UnitLegendData.ResourcePath);
            List<UnitLegendEntry> entries = UnitLegendData.Parse(text != null ? text.text : null, Debug.LogWarning);
            _rows = UnitLegendData.BuildRows(entries, facts, TintOf, Debug.LogWarning);
            _glyphs = new ClayGlyph[Setup.Types.Count];
            for (int i = 0; i < _glyphs.Length; i++) _glyphs[i] = GlyphOf(RowOf(Setup.Types[i]));
        }

        private UnitLegendRow RowOf(string type)
        {
            if (_rows == null) return null;
            foreach (UnitLegendRow row in _rows)
                if (row.Id == type) return row;
            return null;
        }

        private static ClayGlyph GlyphOf(UnitLegendRow row)
        {
            if (row == null) return ClayGlyph.Letter('?', ClayUi.Tuning.SiegeIndigo);
            Texture2D icon = string.IsNullOrEmpty(row.IconPath) ? null : Resources.Load<Texture2D>(row.IconPath);
            return icon != null ? ClayGlyph.Picture(icon) : ClayGlyph.Letter(row.Letter, row.Tint);
        }

        // The unit's colour on the board, as the legend draws it.
        private Color TintOf(string id)
        {
            if (Director.Look != null && Director.Look.TryGetTint(id, out Color tint)) return tint;
            int index = Array.IndexOf(UnitRoster.TypeNames, id);
            Color[] placeholders = ClayUi.Tuning.PlaceholderUnitTints;
            return index >= 0 && index < placeholders.Length ? placeholders[index] : ClayUi.Tuning.SiegeIndigo;
        }

        private static void OpenLegend(string type)
        {
            var legend = UnityEngine.Object.FindFirstObjectByType<UnitLegend>();
            if (legend != null) legend.Open(type);
        }
    }
}
