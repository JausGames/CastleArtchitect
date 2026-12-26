using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The Sandbox attack and its report (story 078; UX spec <c>front-end-screens.md</c>, "Sandbox attack panel"), the phase
    /// panel's place in Sandbox Test and Review. During the attack: title "Attack", the chips "Units left 12" and the elapsed
    /// time, and Stop (S). Nothing else: no wave chips in Sandbox. After it: how it ended, the Review report, how long the keep
    /// held and the kills, then Continue (Enter: the damaged castle, repairs free) and Reset to before the attack (Ctrl+R).
    /// Display and requests only: the attack is the <see cref="SiegeDirector"/>'s.
    /// </summary>
    public sealed class SandboxAttackSlot : IHudSlot
    {
        /// <summary>The slot's place: top of the column, where the phase panel is in Siege.</summary>
        public const int SlotOrder = 0;

        private const string AttackTitle = "Attack";
        private const string ReviewTitle = "Review";

        private readonly HudFrame _frame;
        private int _unitsShown = -1, _secondsShown = -1, _killsShown = -1, _heldShown = -1;
        private SandboxAttackEnd _endShown = (SandboxAttackEnd)(-1);
        private string _unitsText, _timeText, _endText, _heldText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new SandboxAttackSlot(frame));

        /// <summary>Make the slot for a frame.</summary>
        public SandboxAttackSlot(HudFrame frame) => _frame = frame;

        private SiegeDirector Director => _frame.Director;

        /// <inheritdoc/>
        public HudZone Zone => HudZone.TopRightColumn;

        /// <inheritdoc/>
        public int Order => SlotOrder;

        /// <inheritdoc/>
        public bool Collapsible => false;

        /// <inheritdoc/>
        public HudFold Fold => HudFold.Auto;

        /// <summary>Sandbox Test and Review with no end screen.</summary>
        public bool Visible(HudContext context) =>
            context.Mode == GameMode.Sandbox && context.Phase != GamePhase.Build && !context.EndScreenUp;

        // In 1080p pixels. Test: title, chips, Stop. Review: title, how it ended, the two-line report, the keep line, Continue, Reset.
        private static float BodyHeight(GamePhase phase) => phase == GamePhase.Test
            ? ClayUi.Tuning.ChipHeight + ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight
            : ClayUi.Tuning.BodyLine * 4f + ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight * 2f + ClayUi.Tuning.Gap;

        /// <inheritdoc/>
        public float Height(float width, HudContext context) =>
            ClayUi.S(ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap + BodyHeight(context.Phase));

        /// <inheritdoc/>
        public float CollapsedHeight(float width, HudContext context) => Height(width, context);

        /// <inheritdoc/>
        public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into) => into.Add(rect);

        /// <summary>Test: S stops the attack. Review: Enter continues, Ctrl+R resets to before the attack.</summary>
        public void Tick(HudContext context)
        {
            if (SaveLoadPanel.IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            if (context.Phase == GamePhase.Test)
            {
                if (keyboard.sKey.wasPressedThisFrame && !ctrl) Director.StopAttack();
                return;
            }
            if (keyboard.enterKey.wasPressedThisFrame && !HintDirector.TookEnter) Director.Continue(); // story 064: Enter on a hint is "Got it"
            else if (keyboard.rKey.wasPressedThisFrame && ctrl) Director.ResetAttack();
        }

        /// <inheritdoc/>
        public void Draw(Rect rect, HudContext context, bool collapsed)
        {
            ClayUi ui = _frame.Ui;
            GamePhase phase = context.Phase;
            Rect panel = ui.SlideIn("banner", "sandbox-" + phase, rect, new Vector2(rect.width + ClayUi.S(ClayUi.Tuning.Margin), 0f));
            ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float x = panel.x + pad;
            float width = panel.width - pad * 2f;
            float y = panel.y + pad;

            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.FiredTerracotta);
            ui.Label(new Rect(x + icon + gap, y, width - icon - gap, titleRow), phase == GamePhase.Test ? AttackTitle : ReviewTitle,
                ClayText.Heading, ClayUi.Tuning.KilnInk);
            y += titleRow + gap;
            RefreshText();

            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            if (phase == GamePhase.Test)
            {
                float chipHeight = ClayUi.S(ClayUi.Tuning.ChipHeight);
                float half = (width - gap) * 0.5f;
                ui.Chip(new Rect(x, y, half, chipHeight), ClayIcon.Threat, ClayUi.Tuning.SiegeIndigo, _unitsText);
                ui.Chip(new Rect(x + half + gap, y, half, chipHeight), ClayIcon.Info, ClayUi.Tuning.SiegeIndigo, _timeText);
                y += chipHeight + gap;
                if (ui.Button(new Rect(x, y, width, buttonHeight), "sandbox-stop", "Stop", "S", false)) Director.StopAttack();
                return;
            }

            float line = ClayUi.S(ClayUi.Tuning.BodyLine);
            ui.Icon(new Rect(x, y + (line - icon) * 0.5f, icon, icon), ClayIcon.Info, ClayUi.ReportColor(Director));
            ui.Label(new Rect(x + icon + gap, y, width - icon - gap, line), _endText, ClayText.Strong, ClayUi.Tuning.KilnInk);
            y += line;
            ui.Label(new Rect(x + icon + gap, y, width - icon - gap, line * 2f), ui.ReviewReport(Director), ClayText.Body,
                ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
            y += line * 2f;
            ui.Label(new Rect(x + icon + gap, y, width - icon - gap, line), _heldText, ClayText.Body, ClayUi.Tuning.KilnInk);
            y += line + gap;
            if (ui.Button(new Rect(x, y, width, buttonHeight), "sandbox-continue", "Continue", "Enter", true)) Director.Continue();
            y += buttonHeight + gap;
            if (ui.Button(new Rect(x, y, width, buttonHeight), "sandbox-reset", "Reset to before the attack", "Ctrl+R", false,
                    Director.CanResetAttack))
                Director.ResetAttack();
        }

        // Each string is rebuilt only when a number in it changes, not on every OnGUI event.
        private void RefreshText()
        {
            int units = Director.UnitsLeft;
            if (units != _unitsShown)
            {
                _unitsShown = units;
                _unitsText = "Units left " + units;
            }
            int seconds = Mathf.FloorToInt(Director.AttackSeconds);
            if (seconds != _secondsShown)
            {
                _secondsShown = seconds;
                _timeText = Clock(seconds);
            }
            SandboxAttackEnd end = Director.LastAttackEnd;
            if (end != _endShown)
            {
                _endShown = end;
                _endText = end == SandboxAttackEnd.KeepFell ? "The keep fell"
                    : end == SandboxAttackEnd.Stopped ? "Attack stopped" : "Every unit is down";
            }
            int kills = Director.WalkersKilled;
            if (kills != _killsShown || seconds != _heldShown)
            {
                _killsShown = kills;
                _heldShown = seconds;
                _heldText = "Keep held " + Clock(seconds) + " · " + kills + (kills == 1 ? " unit killed" : " units killed");
            }
        }

        /// <summary>Seconds as the HUD writes a time: "0:42", "12:05".</summary>
        public static string Clock(int seconds) => (seconds / 60) + ":" + (seconds % 60).ToString("00");
    }
}
