using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The Quit confirm (story 060; UX spec <c>front-end-screens.md</c>, "States &amp; Variants"): "Quit Castle
    /// Architect?" with the line for the mode and phase (<see cref="QuitConfirmStrings.LineFor"/>), Quit and Cancel.
    /// Quit calls the action it was made with (<c>Application.Quit</c> in the game); Cancel, or Esc through the
    /// <see cref="EscOrder"/> (a <see cref="EscTier.Modal"/> step), closes it. Opens over Pause or Title.
    /// </summary>
    public sealed class QuitConfirm
    {
        private const string SlideSlot = "front-end.quit";
        private const float SlideFrom = 24f;
        private const float Width = 520f;

        private readonly Action _quit;
        private readonly FocusList _focus = new FocusList();

        /// <summary>Make the confirm; <paramref name="quit"/> leaves the game.</summary>
        public QuitConfirm(Action quit)
        {
            _quit = quit ?? throw new ArgumentNullException(nameof(quit));
        }

        /// <summary>Whether the confirm is up.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The frame it opened on (so the key that opened it does not also answer it).</summary>
        public int OpenedFrame { get; private set; } = -1;

        /// <summary>The panel's rect on the last pass it was drawn (screen pixels), or empty.</summary>
        public Rect LastRect { get; private set; }

        /// <summary>Open it.</summary>
        public void Open()
        {
            IsOpen = true;
            OpenedFrame = Time.frameCount;
            _focus.Blur();
        }

        /// <summary>Close it without quitting (Cancel, Esc).</summary>
        public void Close() => IsOpen = false;

        /// <summary>Quit the game.</summary>
        public void Confirm()
        {
            IsOpen = false;
            _quit();
        }

        /// <summary>Answer Q (Quit) pressed this frame; Esc is the Esc order's. Returns true when it acted.</summary>
        public bool HandleKeys(Keyboard keyboard)
        {
            if (!IsOpen || keyboard == null || Time.frameCount == OpenedFrame) return false;
            if (!keyboard.qKey.wasPressedThisFrame) return false;
            Confirm();
            return true;
        }

        /// <summary>Draw the scrim and the confirm with <paramref name="line"/>, and act on a click or Enter.</summary>
        public void Draw(ClayUi ui, string line)
        {
            if (!IsOpen) return;
            ui.Scrim(ClayUi.Tuning.PauseScrimAlpha);
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            float width = ClayUi.S(Width);
            float inner = width - pad * 2f;
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight), button = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float lineHeight = Mathf.Max(ClayUi.S(ClayUi.Tuning.BodyLine), ui.MeasureHeight(line, ClayText.Body, inner));
            float height = pad * 2f + titleRow + lineHeight + gap * 2f + button;
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            Rect panel = ui.SlideIn(SlideSlot, "open", home, new Vector2(0f, ClayUi.S(SlideFrom)));
            LastRect = panel;
            ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float x = panel.x + pad, y = panel.y + pad;
            ui.Label(new Rect(x, y, inner, titleRow), QuitConfirmStrings.Title, ClayText.Heading, ClayUi.Tuning.KilnInk);
            y += titleRow;
            ui.Label(new Rect(x, y, inner, lineHeight), line, ClayText.Body, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
            y += lineHeight + gap * 2f;

            _focus.Begin(Event.current);
            float half = (inner - gap) * 0.5f;
            var cancelRect = new Rect(x, y, half, button);
            var quitRect = new Rect(x + half + gap, y, half, button);
            FocusState cancel = _focus.Add(FocusKind.Button, true, cancelRect);
            FocusState quit = _focus.Add(FocusKind.Button, true, quitRect);
            bool cancelled = ui.Button(cancelRect, "front-end.quit.cancel", QuitConfirmStrings.Cancel,
                QuitConfirmStrings.CancelKey, false);
            bool confirmed = ui.Button(quitRect, "front-end.quit.quit", QuitConfirmStrings.Quit, QuitConfirmStrings.QuitKey, true);
            if (cancel.Focused) ui.FocusRing(cancelRect);
            if (quit.Focused) ui.FocusRing(quitRect);
            if (confirmed || quit.Activated) Confirm();
            else if (cancelled || cancel.Activated) Close();
        }
    }
}
