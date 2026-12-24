using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>The buttons of the Pause modal, top to bottom.</summary>
    public enum PauseEntry
    {
        /// <summary>Back to the game (Esc).</summary>
        Resume,
        /// <summary>The Settings screen (S, story 062).</summary>
        Settings,
        /// <summary>The Controls screen (H, story 063).</summary>
        Controls,
        /// <summary>The Unit legend (U, story 066).</summary>
        Units,
        /// <summary>The Title screen (T; hidden during an attack).</summary>
        TitleScreen,
        /// <summary>The Quit confirm (Q).</summary>
        Quit
    }

    /// <summary>
    /// The Pause modal (story 060; UX spec <c>front-end-screens.md</c>, Pause wireframe): a 520 px clay tile centred over a
    /// Kiln Ink scrim at 40 %, with a title, the status line and one button per <see cref="PauseEntry"/> that shows.
    /// Settings, Controls and Units show only once their screen is registered with <see cref="RegisterScreen"/> (stories
    /// 062, 063, 066); Title screen is hidden during an attack. Every button works by keyboard alone: Up/Down/Tab move the
    /// focus ring, Enter activates, and each has its key (<see cref="KeyEntry"/>). Draws and reports; the
    /// <see cref="FrontEndRoot"/> acts on what it reports.
    /// </summary>
    public sealed class PausePanel
    {
        private const string SlideSlot = "front-end.pause";
        private const float SlideFrom = 24f; // px down at 1080p; Reduce motion snaps (ClayUi.SlideIn)

        private readonly FocusList _focus = new FocusList();
        private readonly Dictionary<PauseEntry, Action> _screens = new Dictionary<PauseEntry, Action>();

        /// <summary>The panel's rect on the last pass it was drawn (screen pixels), or empty.</summary>
        public Rect LastRect { get; private set; }

        /// <summary>
        /// Let a later screen open from Pause: <paramref name="entry"/> (Settings, Controls or Units) shows from now on and
        /// <paramref name="open"/> opens it. Resume, Title screen and Quit are the panel's own and cannot be registered.
        /// </summary>
        public void RegisterScreen(PauseEntry entry, Action open)
        {
            if (entry != PauseEntry.Settings && entry != PauseEntry.Controls && entry != PauseEntry.Units)
                throw new ArgumentException("Only Settings, Controls and Units open other screens.", nameof(entry));
            _screens[entry] = open ?? throw new ArgumentNullException(nameof(open));
        }

        /// <summary>Open the screen registered for <paramref name="entry"/>; false when none is.</summary>
        public bool OpenScreen(PauseEntry entry)
        {
            if (!_screens.TryGetValue(entry, out Action open)) return false;
            open();
            return true;
        }

        /// <summary>Whether a screen is registered for <paramref name="entry"/>.</summary>
        public bool HasScreen(PauseEntry entry) => _screens.ContainsKey(entry);

        /// <summary>
        /// The buttons that show, top to bottom, given which later screens exist and whether an attack runs.
        /// </summary>
        public static List<PauseEntry> Entries(bool settings, bool controls, bool units, bool duringAttack)
        {
            var entries = new List<PauseEntry> { PauseEntry.Resume };
            if (settings) entries.Add(PauseEntry.Settings);
            if (controls) entries.Add(PauseEntry.Controls);
            if (units) entries.Add(PauseEntry.Units);
            if (!duringAttack) entries.Add(PauseEntry.TitleScreen);
            entries.Add(PauseEntry.Quit);
            return entries;
        }

        /// <summary>The buttons that show now.</summary>
        public List<PauseEntry> Entries(bool duringAttack) => Entries(HasScreen(PauseEntry.Settings),
            HasScreen(PauseEntry.Controls), HasScreen(PauseEntry.Units), duringAttack);

        /// <summary>The entry a key pressed this frame chooses (S, H, U, T, Q), if that entry shows; Esc is the Esc order's.</summary>
        public PauseEntry? KeyEntry(Keyboard keyboard, bool duringAttack)
        {
            if (keyboard == null) return null;
            PauseEntry? entry = keyboard.sKey.wasPressedThisFrame ? PauseEntry.Settings
                : keyboard.hKey.wasPressedThisFrame ? PauseEntry.Controls
                : keyboard.uKey.wasPressedThisFrame ? PauseEntry.Units
                : keyboard.tKey.wasPressedThisFrame ? PauseEntry.TitleScreen
                : keyboard.qKey.wasPressedThisFrame ? PauseEntry.Quit
                : (PauseEntry?)null;
            return entry.HasValue && Entries(duringAttack).Contains(entry.Value) ? entry : null;
        }

        /// <summary>Drop the focus ring (the panel closing), so a mouse player reopening it sees none.</summary>
        public void Blur() => _focus.Blur();

        /// <summary>The focused button's index, or -1.</summary>
        public int FocusedIndex => _focus.Focused;

        /// <summary>
        /// Move the focus ring as Down (<paramref name="steps"/> &gt; 0) or Up would, against the buttons of the last pass.
        /// The keys arrive as IMGUI events; captures, which cannot send those, use this.
        /// </summary>
        public void MoveFocus(int steps)
        {
            for (int i = 0; i < Mathf.Abs(steps); i++) _focus.Press(steps > 0 ? FocusKey.Down : FocusKey.Up, false);
        }

        /// <summary>
        /// Draw the scrim and the modal; returns the entry clicked or activated by Enter on this pass. Not drawn while a
        /// modal is open over it (the root draws that one alone).
        /// </summary>
        public PauseEntry? Draw(ClayUi ui, string status, bool duringAttack)
        {
            ui.Scrim(ClayUi.Tuning.PauseScrimAlpha);
            List<PauseEntry> entries = Entries(duringAttack);
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            float width = ClayUi.S(ClayUi.Tuning.ModalWidth);
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight), line = ClayUi.S(ClayUi.Tuning.BodyLine);
            float button = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float height = pad * 2f + titleRow + line + gap + entries.Count * button + (entries.Count - 1) * gap;
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            Rect panel = ui.SlideIn(SlideSlot, "open", home, new Vector2(0f, ClayUi.S(SlideFrom)));
            LastRect = panel;
            ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float x = panel.x + pad, inner = panel.width - pad * 2f, y = panel.y + pad;
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.PanelShade);
            ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, titleRow), PauseStrings.Title, ClayText.Heading,
                ClayUi.Tuning.KilnInk);
            y += titleRow;
            ui.Label(new Rect(x, y, inner, line), status, ClayText.Body, ClayUi.Tuning.KilnInk);
            y += line + gap;

            _focus.Begin(Event.current);
            PauseEntry? chosen = null;
            foreach (PauseEntry entry in entries)
            {
                var rect = new Rect(x, y, inner, button);
                FocusState focus = _focus.Add(FocusKind.Button, true, rect);
                bool clicked = ui.Button(rect, "front-end.pause." + entry, Label(entry), Key(entry),
                    entry == PauseEntry.Resume);
                if (focus.Focused) ui.FocusRing(rect);
                if (clicked || focus.Activated) chosen = entry;
                y += button + gap;
            }
            return chosen;
        }

        private static string Label(PauseEntry entry)
        {
            switch (entry)
            {
                case PauseEntry.Resume: return PauseStrings.Resume;
                case PauseEntry.Settings: return PauseStrings.Settings;
                case PauseEntry.Controls: return PauseStrings.Controls;
                case PauseEntry.Units: return PauseStrings.Units;
                case PauseEntry.TitleScreen: return PauseStrings.TitleScreen;
                default: return PauseStrings.Quit;
            }
        }

        private static string Key(PauseEntry entry)
        {
            switch (entry)
            {
                case PauseEntry.Resume: return PauseStrings.ResumeKey;
                case PauseEntry.Settings: return PauseStrings.SettingsKey;
                case PauseEntry.Controls: return PauseStrings.ControlsKey;
                case PauseEntry.Units: return PauseStrings.UnitsKey;
                case PauseEntry.TitleScreen: return PauseStrings.TitleScreenKey;
                default: return PauseStrings.QuitKey;
            }
        }
    }
}
