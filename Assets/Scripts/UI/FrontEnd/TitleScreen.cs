using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>What the Title column is doing.</summary>
    public enum TitlePhase
    {
        /// <summary>Waiting for the player.</summary>
        Idle,
        /// <summary>A board is being built after a button: the column is locked, the loading line may show.</summary>
        Loading,
        /// <summary>The board stands: the column slides off left while the camera eases to the play view.</summary>
        Leaving
    }

    /// <summary>What the column shows on one pass, worked out by <see cref="FrontEndRoot"/> from the rules.</summary>
    public struct TitleView
    {
        /// <summary>The buttons that show (<see cref="TitleRules.Entries"/>).</summary>
        public List<TitleEntry> Entries;
        /// <summary>The primary button.</summary>
        public TitleEntry Primary;
        /// <summary>The Siege autosave (Continue's wave, or the unreadable line).</summary>
        public RunSave Save;
        /// <summary>How many castles are saved: none disables Load castle and says so; -1 (not read yet) only disables it.</summary>
        public int SavedCastles;
        /// <summary>Whether the loading line shows under the pressed button.</summary>
        public bool ShowLoading;
        /// <summary>How far the column has slid off, 0 (home) to 1 (gone).</summary>
        public float Gone;
    }

    /// <summary>
    /// The Title column (story 061; UX spec <c>front-end-screens.md</c>, Title wireframe): bottom-left over the diorama, the
    /// game's name, then Resume / Continue (or the unreadable-save line), New Siege run and Sandbox with their lines, the
    /// Board seed field with its dice, Load castle, and Settings, Controls, Units and Quit two to a row. Every button works
    /// by keyboard alone: Up/Down/Tab move the focus ring, Enter activates (Enter in the seed field is the primary); keys
    /// are the root's (<see cref="TitleRules.EntryForKey"/>). Draws and reports; the <see cref="FrontEndRoot"/> acts.
    /// </summary>
    public sealed class TitleScreen
    {
        /// <summary>The IMGUI control name of the seed field.</summary>
        public const string SeedControl = "front-end.title.seed";

        private readonly FocusList _focus = new FocusList();
        private readonly TitleTuning _tuning;
        private bool _clearSeed;

        /// <summary>Make the column with its tuning.</summary>
        public TitleScreen(TitleTuning tuning)
        {
            _tuning = tuning;
        }

        /// <summary>The seed field's text: empty is Random, otherwise digits (<see cref="TitleRules.TypedSeed"/>).</summary>
        public string SeedText { get; private set; } = string.Empty;

        /// <summary>What the column is doing.</summary>
        public TitlePhase Phase { get; private set; } = TitlePhase.Idle;

        /// <summary>The button that started the board, while <see cref="TitlePhase.Loading"/> or <see cref="TitlePhase.Leaving"/>.</summary>
        public TitleEntry Pressed { get; private set; }

        /// <summary>Unscaled time the phase began.</summary>
        public float PhaseStart { get; private set; }

        /// <summary>Whether the seed field had the keyboard on the last pass (letter keys then type, not choose).</summary>
        public bool SeedFocused { get; private set; }

        /// <summary>The column's rect on the last pass (screen pixels), or empty.</summary>
        public Rect LastRect { get; private set; }

        /// <summary>The focused item's index, or -1 (nothing focused until the first key).</summary>
        public int FocusedIndex => _focus.Focused;

        /// <summary>The first frame the column was drawn since it last opened, or -1 (evidence, AC-11).</summary>
        public int DrawnFrame { get; set; } = -1;

        /// <summary>Whether a button pressed now would act (not while a board is being built or the column leaves).</summary>
        public bool Busy => Phase != TitlePhase.Idle;

        /// <summary>Set the seed field (a capture, or a test); text other than up to nine digits is Random.</summary>
        public void SetSeedText(string text) => SeedText = TitleRules.TypedSeed(text).HasValue ? text : string.Empty;

        /// <summary>Back to Random (the dice, Ctrl+Backspace).</summary>
        public void ClearSeed()
        {
            SeedText = string.Empty;
            _clearSeed = true;
        }

        /// <summary>Lock the column: <paramref name="pressed"/> started a board.</summary>
        public void BeginLoading(TitleEntry pressed)
        {
            Pressed = pressed;
            Phase = TitlePhase.Loading;
            PhaseStart = Time.unscaledTime;
        }

        /// <summary>Slide the column off: the board <paramref name="pressed"/> started stands.</summary>
        public void BeginLeaving(TitleEntry pressed)
        {
            Pressed = pressed;
            Phase = TitlePhase.Leaving;
            PhaseStart = Time.unscaledTime;
        }

        /// <summary>Back to waiting (a fresh Title).</summary>
        public void Reset()
        {
            Phase = TitlePhase.Idle;
            _focus.Blur();
            DrawnFrame = -1;
        }

        /// <summary>Drop the focus ring, so a mouse player reopening Title sees none.</summary>
        public void Blur() => _focus.Blur();

        /// <summary>
        /// Move the focus ring as Down (<paramref name="steps"/> &gt; 0) or Up would, against the items of the last pass
        /// (captures, which cannot send IMGUI keys, use this).
        /// </summary>
        public void MoveFocus(int steps)
        {
            for (int i = 0; i < Mathf.Abs(steps); i++) _focus.Press(steps > 0 ? FocusKey.Down : FocusKey.Up, false);
        }

        /// <summary>The column's height in screen pixels for <paramref name="view"/> (layout without drawing).</summary>
        public float Height(ClayUi ui, TitleView view) => Layout(ui, view, false, 0f, out _);

        /// <summary>Draw the column; returns the button clicked or activated on this pass, or null.</summary>
        public TitleEntry? Draw(ClayUi ui, TitleView view)
        {
            float height = Layout(ui, view, false, 0f, out _);
            Layout(ui, view, true, height, out TitleEntry? chosen);
            return chosen;
        }

        // One walk down the column: measures (draw false) or draws (draw true, at the measured height).
        private float Layout(ClayUi ui, TitleView view, bool draw, float height, out TitleEntry? chosen)
        {
            chosen = null;
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            float margin = ClayUi.S(ClayUi.Tuning.Margin);
            float width = Mathf.Min(ClayUi.S(_tuning.ColumnWidth), Screen.width - margin * 2f);
            float inner = width - pad * 2f;
            float button = ClayUi.S(ClayUi.Tuning.ButtonHeight), titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            float bodyLine = ClayUi.S(ClayUi.Tuning.BodyLine), icon = ClayUi.S(ClayUi.Tuning.IconSize);
            bool enabled = !Busy;

            Rect panel = default;
            if (draw)
            {
                float home = margin;
                float slide = (width + margin) * OrbitEase(view.Gone);
                panel = new Rect(home - slide, Screen.height - margin - height, width, height);
                LastRect = panel;
                ui.Tile(panel, ClayUi.Tuning.GlazeCream);
                _focus.Begin(Event.current);
                SeedFocused = GUI.GetNameOfFocusedControl() == SeedControl;
            }
            float x = panel.x + pad, y = panel.y + pad;

            if (draw)
            {
                ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.FiredTerracotta);
                ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, titleRow), TitleStrings.GameName, ClayText.Heading,
                    ClayUi.Tuning.KilnInk);
            }
            y += titleRow + gap;

            List<TitleEntry> entries = view.Entries;
            if (entries.Contains(TitleEntry.Resume))
                y = Big(ui, draw, view, TitleEntry.Resume, x, y, inner, enabled, ref chosen);
            if (entries.Contains(TitleEntry.Continue))
                y = Big(ui, draw, view, TitleEntry.Continue, x, y, inner, enabled, ref chosen);
            else if (view.Save.State == RunSaveState.Unreadable)
            {
                float lineHeight = Mathf.Max(bodyLine, ui.MeasureHeight(TitleStrings.SaveUnreadable, ClayText.Body, inner - icon - gap));
                if (draw)
                {
                    ui.Icon(new Rect(x, y + (bodyLine - icon) * 0.5f, icon, icon), ClayIcon.Refused, ClayUi.Tuning.InvalidGrey);
                    ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, lineHeight), TitleStrings.SaveUnreadable,
                        ClayText.Body, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
                }
                y += lineHeight + gap;
            }
            y = Big(ui, draw, view, TitleEntry.NewSiege, x, y, inner, enabled, ref chosen);
            y = ModeLine(ui, draw, TitleStrings.NewSiegeLine, x, y, inner);
            y = Big(ui, draw, view, TitleEntry.Sandbox, x, y, inner, enabled, ref chosen);
            y = ModeLine(ui, draw, TitleStrings.SandboxLine, x, y, inner);

            // Board: label, seed field, dice.
            float labelWidth = ui.Measure(TitleStrings.Board, ClayText.Strong) + gap;
            if (draw)
            {
                ui.Label(new Rect(x, y, labelWidth, button), TitleStrings.Board, ClayText.Strong, ClayUi.Tuning.KilnInk);
                var fieldRect = new Rect(x + labelWidth, y, inner - labelWidth - button - gap, button);
                var diceRect = new Rect(fieldRect.xMax + gap, y, button, button);
                FocusState fieldFocus = _focus.Add(FocusKind.Field, enabled, fieldRect);
                if (_clearSeed)
                {
                    if (SeedFocused) GUIUtility.keyboardControl = 0;
                    _clearSeed = false;
                }
                bool was = GUI.enabled;
                GUI.enabled = was && enabled;
                string text = ui.TextField(fieldRect, SeedControl, SeedText, ClayTextFilter.Digits, TitleRules.SeedMaxDigits,
                    TitleStrings.Random, fieldFocus);
                GUI.enabled = was;
                if (enabled) SeedText = TitleRules.TypedSeed(text).HasValue ? text : string.Empty;
                if (fieldFocus.Activated && enabled) chosen = view.Primary;

                bool random = SeedText.Length == 0;
                FocusState diceFocus = _focus.Add(FocusKind.Button, enabled && !random, diceRect);
                bool rolled = ui.Button(diceRect, "front-end.title.dice", string.Empty, null, false, enabled && !random);
                Die(ui, diceRect, enabled && !random);
                if (diceFocus.Focused) ui.FocusRing(diceRect);
                if ((rolled || diceFocus.Activated) && enabled && !random) ClearSeed();
            }
            y += button + gap;

            y = Big(ui, draw, view, TitleEntry.LoadCastle, x, y, inner, enabled && view.SavedCastles > 0, ref chosen);
            if (view.SavedCastles == 0)
            {
                float small = ClayUi.S(ClayUi.Tuning.SmallLine);
                if (draw)
                    ui.Label(new Rect(x, y - gap, inner, small), TitleStrings.NoSavedCastles, ClayText.Small,
                        ClayUi.Tuning.InnerLine);
                y += small;
            }

            // Settings, Controls, Units and Quit, two to a row.
            var small2 = new List<TitleEntry>();
            foreach (TitleEntry entry in entries)
                if (entry == TitleEntry.Settings || entry == TitleEntry.Controls || entry == TitleEntry.Units ||
                    entry == TitleEntry.Quit)
                    small2.Add(entry);
            float half = (inner - gap) * 0.5f;
            for (int i = 0; i < small2.Count; i++)
            {
                if (draw)
                {
                    var rect = new Rect(x + (i % 2) * (half + gap), y, half, button);
                    FocusState focus = _focus.Add(FocusKind.Button, enabled, rect);
                    bool clicked = ui.Button(rect, "front-end.title." + small2[i], Label(small2[i], view.Save), Key(small2[i]),
                        false, enabled);
                    if (focus.Focused) ui.FocusRing(rect);
                    if ((clicked || focus.Activated) && enabled) chosen = small2[i];
                }
                if (i % 2 == 1 || i == small2.Count - 1) y += button + gap;
            }
            y += pad - gap;
            return y - panel.y;
        }

        // A full-width button, and the loading line under it when it started the board.
        private float Big(ClayUi ui, bool draw, TitleView view, TitleEntry entry, float x, float y, float inner, bool enabled,
            ref TitleEntry? chosen)
        {
            float button = ClayUi.S(ClayUi.Tuning.ButtonHeight), gap = ClayUi.S(ClayUi.Tuning.Gap);
            if (draw)
            {
                var rect = new Rect(x, y, inner, button);
                FocusState focus = _focus.Add(FocusKind.Button, enabled, rect);
                bool clicked = ui.Button(rect, "front-end.title." + entry, Label(entry, view.Save), Key(entry),
                    entry == view.Primary || Busy && entry == Pressed, enabled);
                if (focus.Focused) ui.FocusRing(rect);
                if ((clicked || focus.Activated) && enabled) chosen = entry;
            }
            y += button + gap;
            if (view.ShowLoading && Phase == TitlePhase.Loading && entry == Pressed)
            {
                float line = ClayUi.S(ClayUi.Tuning.BodyLine), icon = ClayUi.S(ClayUi.Tuning.IconSize);
                if (draw)
                {
                    ui.Icon(new Rect(x, y + (line - icon) * 0.5f, icon, icon), ClayIcon.Info, ClayUi.Tuning.InnerLine);
                    ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, line), TitleStrings.Loading, ClayText.Body,
                        ClayUi.Tuning.KilnInk);
                }
                y += line + gap;
            }
            return y;
        }

        // The small wrapped line under a mode button.
        private static float ModeLine(ClayUi ui, bool draw, string text, float x, float y, float inner)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float height = Mathf.Max(ClayUi.S(ClayUi.Tuning.SmallLine), ui.MeasureHeight(text, ClayText.Small, inner));
            float top = y - gap * 0.5f;
            if (draw) ui.Label(new Rect(x, top, inner, height), text, ClayText.Small, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
            return top + height + gap;
        }

        // A five-pip die on the dice button (no font glyph needed); dimmed when the field already shows Random.
        private static void Die(ClayUi ui, Rect button, bool enabled)
        {
            float size = button.height * 0.5f;
            var face = new Rect(button.center.x - size * 0.5f, button.center.y - size * 0.5f, size, size);
            Color ink = enabled ? ClayUi.Tuning.KilnInk : ClayUi.Tuning.InvalidGrey;
            ui.Tile(face, ClayUi.Tuning.Chalk);
            float pip = Mathf.Max(3f, size * 0.18f);
            float inset = size * 0.24f;
            Vector2[] spots =
            {
                new Vector2(inset, inset), new Vector2(size - inset, inset), new Vector2(size * 0.5f, size * 0.5f),
                new Vector2(inset, size - inset), new Vector2(size - inset, size - inset)
            };
            foreach (Vector2 spot in spots)
                ui.Tile(new Rect(face.x + spot.x - pip * 0.5f, face.y + spot.y - pip * 0.5f, pip, pip), ink);
        }

        private static float OrbitEase(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>The label of a Title button (Continue carries the saved wave).</summary>
        public static string Label(TitleEntry entry, RunSave save)
        {
            switch (entry)
            {
                case TitleEntry.Resume: return TitleStrings.Resume;
                case TitleEntry.Continue: return TitleStrings.Continue(save.Wave);
                case TitleEntry.NewSiege: return TitleStrings.NewSiege;
                case TitleEntry.Sandbox: return TitleStrings.Sandbox;
                case TitleEntry.LoadCastle: return TitleStrings.LoadCastle;
                case TitleEntry.Settings: return TitleStrings.Settings;
                case TitleEntry.Controls: return TitleStrings.Controls;
                case TitleEntry.Units: return TitleStrings.Units;
                default: return TitleStrings.Quit;
            }
        }

        /// <summary>The keycap of a Title button.</summary>
        public static string Key(TitleEntry entry)
        {
            switch (entry)
            {
                case TitleEntry.Resume: return TitleStrings.ResumeKey;
                case TitleEntry.Continue: return TitleStrings.ContinueKey;
                case TitleEntry.NewSiege: return TitleStrings.NewSiegeKey;
                case TitleEntry.Sandbox: return TitleStrings.SandboxKey;
                case TitleEntry.LoadCastle: return TitleStrings.LoadCastleKey;
                case TitleEntry.Settings: return TitleStrings.SettingsKey;
                case TitleEntry.Controls: return TitleStrings.ControlsKey;
                case TitleEntry.Units: return TitleStrings.UnitsKey;
                default: return TitleStrings.QuitKey;
            }
        }
    }
}
