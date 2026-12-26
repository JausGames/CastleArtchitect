using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The new-board confirm (story 061; UX spec <c>front-end-screens.md</c>, "Entry &amp; Exit Points"): shown over Title
    /// exactly when a mode button would lose work (<see cref="TitleRules.ConfirmFor"/>), with its line, Start and Cancel.
    /// Start runs the action it was opened with; Cancel, or Esc through the <see cref="EscOrder"/> (a
    /// <see cref="EscTier.Modal"/> step), closes it and changes nothing. Same grammar as the <see cref="QuitConfirm"/>.
    /// </summary>
    public sealed class NewBoardConfirm
    {
        private const string SlideSlot = "front-end.new-board";
        private const float SlideFrom = 24f;
        private const float Width = 520f;

        private readonly FocusList _focus = new FocusList();
        private Action _start;

        /// <summary>Whether the confirm is up.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The confirm shown, or none.</summary>
        public BoardConfirmNeed Need { get; private set; }

        /// <summary>The button the confirm asks about.</summary>
        public TitleEntry Entry { get; private set; }

        /// <summary>The frame it opened on (so the key that opened it does not also answer it).</summary>
        public int OpenedFrame { get; private set; } = -1;

        /// <summary>The panel's rect on the last pass it was drawn (screen pixels), or empty.</summary>
        public Rect LastRect { get; private set; }

        /// <summary>The focused button's index (0 Cancel, 1 Start), or -1.</summary>
        public int FocusedIndex => _focus.Focused;

        /// <summary>Open it for <paramref name="need"/>; <paramref name="start"/> runs on Start.</summary>
        public void Open(TitleEntry entry, BoardConfirmNeed need, Action start)
        {
            _start = start ?? throw new ArgumentNullException(nameof(start));
            Entry = entry;
            Need = need;
            IsOpen = true;
            OpenedFrame = Time.frameCount;
            _focus.Blur();
        }

        /// <summary>Close it, changing nothing (Cancel, Esc).</summary>
        public void Close()
        {
            IsOpen = false;
            _start = null;
        }

        /// <summary>Start the new board.</summary>
        public void Confirm()
        {
            Action start = _start;
            Close();
            start?.Invoke();
        }

        /// <summary>
        /// Answer Enter (Start) pressed this frame while no button has the focus ring (with the ring, Enter is the focused
        /// button's, answered in <see cref="Draw"/>); Esc is the Esc order's. Returns true when it acted.
        /// </summary>
        public bool HandleKeys(Keyboard keyboard)
        {
            if (!IsOpen || keyboard == null || Time.frameCount == OpenedFrame || _focus.Focused >= 0) return false;
            if (!keyboard.enterKey.wasPressedThisFrame && !keyboard.numpadEnterKey.wasPressedThisFrame) return false;
            Confirm();
            return true;
        }

        /// <summary>Draw the scrim and the confirm, and act on a click or Enter.</summary>
        public void Draw(ClayUi ui)
        {
            if (!IsOpen) return;
            string line = Need.Line;
            ui.Scrim(ClayUi.Tuning.PauseScrimAlpha);
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            float width = ClayUi.S(Width);
            float inner = width - pad * 2f;
            float button = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float lineHeight = Mathf.Max(ClayUi.S(ClayUi.Tuning.BodyLine), ui.MeasureHeight(line, ClayText.Strong, inner));
            float height = pad * 2f + lineHeight + gap * 2f + button;
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            Rect panel = ui.SlideIn(SlideSlot, "open", home, new Vector2(0f, ClayUi.S(SlideFrom)));
            LastRect = panel;
            ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float x = panel.x + pad, y = panel.y + pad;
            ui.Label(new Rect(x, y, inner, lineHeight), line, ClayText.Strong, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
            y += lineHeight + gap * 2f;

            _focus.Begin(Event.current);
            float half = (inner - gap) * 0.5f;
            var cancelRect = new Rect(x, y, half, button);
            var startRect = new Rect(x + half + gap, y, half, button);
            FocusState cancel = _focus.Add(FocusKind.Button, true, cancelRect);
            FocusState start = _focus.Add(FocusKind.Button, true, startRect);
            bool cancelled = ui.Button(cancelRect, "front-end.new-board.cancel", TitleStrings.Cancel, TitleStrings.CancelKey,
                false);
            bool started = ui.Button(startRect, "front-end.new-board.start", TitleStrings.Start, TitleStrings.StartKey, true);
            if (cancel.Focused) ui.FocusRing(cancelRect);
            if (start.Focused) ui.FocusRing(startRect);
            if (started || start.Activated) Confirm();
            else if (cancelled || cancel.Activated) Close();
        }
    }
}
