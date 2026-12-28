using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Mode;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The phase panel (Brief MVP feature 5, clay-tile pass story 011), the first slot of the HUD frame's column (story
    /// 065, which moved it here from <c>PhaseHud</c> unchanged): a Glaze Cream tile with the phase name, a row of chips
    /// (<see cref="IHudChip"/>: wave and enemies built in, others registered by their own stories), the chip saying why Test
    /// is refused (water cuts the keep off, story 029, or a closed wall needs a gate, story 081),
    /// the Review report (with, after a boss wave, how its challenge ended, story 085) and the Test / Continue button; under it in Build the enemy route button and, while a pre-wave
    /// snapshot can be restored, the restore button. Keep health is not shown here: it is diegetic (the keep's pennant and
    /// cracks, art bible 7.3).
    /// </summary>
    public sealed class PhaseSlot : IHudSlot
    {
        /// <summary>The slot's place: top of the column.</summary>
        public const int SlotOrder = 0;

        // Story 029 AC-7: why Test does not start, shown for as long as it is so.
        private const string CutOffText = "Water leaves no way to the keep";

        private readonly HudFrame _frame;
        private List<IHudChip> _chips;
        private string _closedWallText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist()
        {
            HudFrame.Register(frame => new PhaseSlot(frame));
            HudFrame.RegisterChip(frame => new NextWaveChip(frame));
            HudFrame.RegisterChip(frame => new WaveChip(frame));
            HudFrame.RegisterChip(frame => new EnemiesChip(frame));
        }

        /// <summary>Make the slot for a frame.</summary>
        public PhaseSlot(HudFrame frame) => _frame = frame;

        /// <summary>The Test or Continue button as last drawn (the hints point at it), <see cref="Rect.zero"/> in Test.</summary>
        public Rect PrimaryButtonRect { get; private set; }

        /// <summary>The restore button as last drawn, <see cref="Rect.zero"/> while it is not offered.</summary>
        public Rect RestoreButtonRect { get; private set; }

        private SiegeDirector Director => _frame.Director;
        private ClayUi Ui => _frame.Ui;

        /// <inheritdoc/>
        public HudZone Zone => HudZone.TopRightColumn;

        /// <inheritdoc/>
        public int Order => SlotOrder;

        /// <inheritdoc/>
        public bool Collapsible => false;

        /// <inheritdoc/>
        public HudFold Fold => HudFold.Auto;

        /// <summary>
        /// Shown in every phase while no end screen is up, in Siege. In Sandbox (story 078, spec "Sandbox attack panel") the attack
        /// setup takes its place in Build and <see cref="SandboxAttackSlot"/> in Test and Review: Sandbox shows no wave chips.
        /// </summary>
        public bool Visible(HudContext context) =>
            !context.EndScreenUp && !(context.Mode == GameMode.Sandbox && AttackSetupSlot.ReplacesPhasePanel);

        private bool ShowsCutOff(GamePhase phase) => RefusalLine(phase) != null;

        // Why Test is refused in Build, if it is: water first (story 029), then a closed wall with no gate (story 081, its line
        // from PlacementReasons.json). Null when Test may start.
        private string RefusalLine(GamePhase phase)
        {
            if (phase != GamePhase.Build) return null;
            if (Director.CutOffByWater) return CutOffText;
            if (!Director.ClosedWithoutGate) return null;
            return _closedWallText ?? (_closedWallText = Director.Placement.HoverPreview != null
                ? Director.Placement.HoverPreview.Line(PlacementRefusal.ClosedWallNeedsGate)
                : PlacementRefusal.ClosedWallNeedsGate.ToString());
        }

        // In 1080p pixels: padding, title row, chips, then per phase the report and the button.
        private float BannerHeight(GamePhase phase)
        {
            float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap + ClayUi.Tuning.ChipHeight;
            if (ShowsCutOff(phase)) height += ClayUi.Tuning.Gap + ClayUi.Tuning.ChipHeight;
            if (phase == GamePhase.Review)
                height += ClayUi.Tuning.Gap + ClayUi.Tuning.BodyLine * 2f;
            if (phase == GamePhase.Review && Director.LastChallenge.HasValue)
                height += ClayUi.Tuning.Gap + ClayUi.Tuning.BodyLine * 2f;
            if (phase != GamePhase.Test)
                height += ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight;
            return height;
        }

        private static Rect Banner(Rect slot, float bannerHeight) =>
            new Rect(slot.x, slot.y, slot.width, ClayUi.S(bannerHeight));

        // Under the banner in Build: shows or hides the enemy path preview (story 014).
        private static Rect RouteButton(Rect banner) =>
            new Rect(banner.x, banner.yMax + ClayUi.S(ClayUi.Tuning.Gap), banner.width,
                ClayUi.S(ClayUi.Tuning.ButtonHeight));

        // Under the banner, offered while a pre-wave snapshot can be restored (Review and Build after a wave);
        // in Build it sits under the route button.
        private static Rect RestoreButton(Rect banner, GamePhase phase)
        {
            float below = phase == GamePhase.Build ? ClayUi.Tuning.ButtonHeight + ClayUi.Tuning.Gap : 0f;
            return new Rect(banner.x, banner.yMax + ClayUi.S(ClayUi.Tuning.Gap + below), banner.width,
                ClayUi.S(ClayUi.Tuning.ButtonHeight));
        }

        /// <summary>The banner plus, below it, the route button in Build and the restore button while it is offered.</summary>
        public float Height(float width, HudContext context)
        {
            GamePhase phase = context.Phase;
            var banner = new Rect(0f, 0f, width, ClayUi.S(BannerHeight(phase)));
            float bottom = banner.yMax;
            if (phase == GamePhase.Build) bottom = RouteButton(banner).yMax;
            if (Director.CanRestoreCastle) bottom = Mathf.Max(bottom, RestoreButton(banner, phase).yMax);
            return bottom;
        }

        /// <inheritdoc/>
        public float CollapsedHeight(float width, HudContext context) => Height(width, context);

        /// <summary>The banner, the route button (Build) and the restore button (while offered), not the gaps between.</summary>
        public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into)
        {
            GamePhase phase = context.Phase;
            Rect banner = Banner(rect, BannerHeight(phase));
            into.Add(banner);
            if (phase == GamePhase.Build) into.Add(RouteButton(banner));
            if (Director.CanRestoreCastle) into.Add(RestoreButton(banner, phase));
        }

        /// <summary>Enter: Test or Continue; P: the enemy route; Ctrl+R: restore the pre-wave castle.</summary>
        public void Tick(HudContext context)
        {
            // The save / load panel (story 027) owns the keyboard while open: Enter there confirms a save, not the next wave.
            if (SaveLoadPanel.IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.enterKey.wasPressedThisFrame && !HintDirector.TookEnter) PressPrimary(); // story 064: "Got it"
            else if (keyboard[PathPreviewView.ToggleKey].wasPressedThisFrame && Director.PathPreview != null)
                Director.PathPreview.Toggle();
            // Ctrl+R, because a plain R is held to show every tower's range (story 015).
            else if (keyboard.rKey.wasPressedThisFrame &&
                (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed)) Director.RestoreCastle();
        }

        private void PressPrimary()
        {
            if (Director.EndState != SiegeEndState.None) return;
            if (Director.Phases.Current == GamePhase.Build) Director.StartWave();
            else if (Director.Phases.Current == GamePhase.Review)
            {
                // Story 083: a reward must be picked before Continue; while the picker is hidden the button brings it back.
                if (Director.RewardPending) Director.PickerHidden = false;
                else Director.Continue();
            }
        }

        /// <inheritdoc/>
        public void Draw(Rect rect, HudContext context, bool collapsed)
        {
            if (_chips == null) _chips = HudFrame.CreateChips(_frame);
            GamePhase phase = context.Phase;
            ClayUi ui = Ui;

            Rect home = Banner(rect, BannerHeight(phase));
            Rect banner = ui.SlideIn("banner", phase.ToString(), home,
                new Vector2(home.width + ClayUi.S(ClayUi.Tuning.Margin), 0f));
            Vector2 slid = banner.position - home.position;
            ui.Tile(banner, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float x = banner.x + pad;
            float width = banner.width - pad * 2f;
            float y = banner.y + pad;

            // Title row: arch frame = the primary context, then the phase name.
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected,
                ClayUi.Tuning.FiredTerracotta);
            ui.Label(new Rect(x + icon + gap, y, width - icon - gap, titleRow), phase.ToString(), ClayText.Heading,
                ClayUi.Tuning.KilnInk);
            y += titleRow + gap;

            float chipHeight = ClayUi.S(ClayUi.Tuning.ChipHeight);
            DrawChipRow(new Rect(x, y, width, chipHeight), context);
            PrimaryButtonRect = RestoreButtonRect = Rect.zero;
            if (phase == GamePhase.Test) return;
            y += chipHeight + gap;

            string refusal = RefusalLine(phase);
            bool cutOff = refusal != null;
            if (cutOff)
            {
                ui.Chip(new Rect(x, y, width, chipHeight), ClayIcon.Refused, ClayUi.Tuning.InvalidGrey, refusal);
                y += chipHeight + gap;
            }

            if (phase == GamePhase.Review)
            {
                float reportHeight = ClayUi.S(ClayUi.Tuning.BodyLine * 2f);
                ui.Icon(new Rect(x, y + (ClayUi.S(ClayUi.Tuning.BodyLine) - icon) * 0.5f, icon, icon), ClayIcon.Info,
                    ClayUi.ReportColor(Director));
                ui.Label(new Rect(x + icon + gap, y, width - icon - gap, reportHeight),
                    ui.ReviewReport(Director), ClayText.Body, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
                y += reportHeight + gap;

                if (Director.LastChallenge is ChallengeResult challenge)
                {
                    float challengeHeight = ClayUi.S(ClayUi.Tuning.BodyLine * 2f);
                    DrawChallengeResult(new Rect(x, y, width, challengeHeight), challenge);
                    y += challengeHeight + gap;
                }
            }

            var button = new Rect(x, y, width, ClayUi.S(ClayUi.Tuning.ButtonHeight));
            PrimaryButtonRect = button;
            bool review = phase == GamePhase.Review;
            bool pick = review && Director.RewardPending; // story 083: Continue stays locked until a reward is picked
            if (pick && !Director.PickerHidden)
                ui.Button(button, "continue", "Pick a reward first", "Enter", false, false);
            else if (ui.Button(button, review ? "continue" : "test", pick ? "Choose reward" : review ? "Continue" : "Test", "Enter", !cutOff))
                PressPrimary();
            if (phase == GamePhase.Build && Director.PathPreview != null)
            {
                Rect route = RouteButton(home);
                route.position += slid;
                bool on = Director.PathPreview.Enabled;
                if (ui.Button(route, "route", on ? "Hide enemy route" : "Show enemy route", "P", false))
                    Director.PathPreview.Toggle();
            }
            if (Director.CanRestoreCastle)
            {
                Rect restore = RestoreButton(home, phase);
                restore.position += slid;
                RestoreButtonRect = restore;
                if (ui.Button(restore, "restore", "Restore pre-wave castle", "Ctrl+R", false))
                    Director.RestoreCastle();
            }
        }

        // Story 085: met (with the bonus) or missed, then the goal, under the report's two lines. The two texts are made once per
        // result, not on every OnGUI event.
        private ChallengeResult? _shownChallenge;
        private float _shownKillSeconds;
        private string _challengeHeading, _challengeGoal;

        private void DrawChallengeResult(Rect area, ChallengeResult challenge)
        {
            float killSeconds = Director.Ledger.Economy.ChallengeKillSeconds;
            if (!_shownChallenge.HasValue || _shownChallenge.Value.Kind != challenge.Kind ||
                _shownChallenge.Value.Met != challenge.Met || _shownChallenge.Value.Bonus != challenge.Bonus || _shownKillSeconds != killSeconds)
            {
                _shownChallenge = challenge;
                _shownKillSeconds = killSeconds;
                _challengeHeading = challenge.Met ? "Challenge met: +" + challenge.Bonus + " credits" : "Challenge missed";
                _challengeGoal = NextWaveSlot.GoalText(challenge.Kind, killSeconds);
            }
            float line = area.height * 0.5f;
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float textX = area.x + icon + ClayUi.S(ClayUi.Tuning.Gap);
            Ui.Icon(new Rect(area.x, area.y + (line - icon) * 0.5f, icon, icon), ClayIcon.Challenge,
                challenge.Met ? ClayUi.Tuning.EmberGold : ClayUi.Tuning.InvalidGrey);
            Ui.Label(new Rect(textX, area.y, area.xMax - textX, line),
                _challengeHeading,
                ClayText.Strong, ClayUi.Tuning.KilnInk);
            Ui.Label(new Rect(textX, area.y + line, area.xMax - textX, line),
                _challengeGoal,
                ClayText.Body, ClayUi.Tuning.KilnInk);
        }

        // The visible chips share the row's width equally, in order, a gap apart.
        private void DrawChipRow(Rect row, HudContext context)
        {
            int shown = 0;
            foreach (IHudChip chip in _chips)
                if (chip.Visible(context)) shown++;
            if (shown == 0) return;
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float width = shown == 1 ? row.width : (row.width - gap * (shown - 1)) / shown;
            float x = row.x;
            foreach (IHudChip chip in _chips)
            {
                if (!chip.Visible(context)) continue;
                chip.Draw(new Rect(x, row.y, width, row.height), context);
                x += width + gap;
            }
        }

        // ---- Built-in chips -----------------------------------------------------------------------------------------
        // Each status string is rebuilt only when a number in it changes, not on every OnGUI event.

        /// <summary>Build and Review: "Wave 2 of 5 is next".</summary>
        private sealed class NextWaveChip : IHudChip
        {
            private readonly HudFrame _frame;
            private int _wave = -1, _count = -1;
            private string _text;

            public NextWaveChip(HudFrame frame) => _frame = frame;
            public int Order => 100;
            public bool Visible(HudContext context) => context.Phase != GamePhase.Test;

            public void Draw(Rect rect, HudContext context)
            {
                SiegeDirector director = _frame.Director;
                if (director.WaveIndex + 1 != _wave || director.WaveCount != _count)
                {
                    _wave = director.WaveIndex + 1;
                    _count = director.WaveCount;
                    _text = (director.Endless ? "Wave " + _wave : "Wave " + _wave + " of " + _count) + " is next"; // story 082: endless in Siege
                }
                _frame.Ui.Chip(rect, ClayIcon.Info, ClayUi.Tuning.SiegeIndigo, _text);
            }
        }

        /// <summary>Test: "Wave 2 of 5".</summary>
        private sealed class WaveChip : IHudChip
        {
            private readonly HudFrame _frame;
            private int _wave = -1, _count = -1;
            private string _text;

            public WaveChip(HudFrame frame) => _frame = frame;
            public int Order => 100;
            public bool Visible(HudContext context) => context.Phase == GamePhase.Test;

            public void Draw(Rect rect, HudContext context)
            {
                SiegeDirector director = _frame.Director;
                if (director.WaveIndex + 1 != _wave || director.WaveCount != _count)
                {
                    _wave = director.WaveIndex + 1;
                    _count = director.WaveCount;
                    _text = director.Endless ? "Wave " + _wave : "Wave " + _wave + " of " + _count; // story 082: endless in Siege
                }
                _frame.Ui.Chip(rect, ClayIcon.Info, ClayUi.Tuning.SiegeIndigo, _text);
            }
        }

        /// <summary>Test: "Enemies 12", alive plus still to spawn.</summary>
        private sealed class EnemiesChip : IHudChip
        {
            private readonly HudFrame _frame;
            private int _enemies = -1;
            private string _text;

            public EnemiesChip(HudFrame frame) => _frame = frame;
            public int Order => 110;
            public bool Visible(HudContext context) => context.Phase == GamePhase.Test;

            public void Draw(Rect rect, HudContext context)
            {
                WaveSpawner spawner = _frame.Director.Spawner;
                int enemies = spawner.Alive.Count + spawner.Unspawned;
                if (enemies != _enemies)
                {
                    _enemies = enemies;
                    _text = "Enemies " + enemies;
                }
                _frame.Ui.Chip(rect, ClayIcon.Threat, ClayUi.Tuning.SiegeIndigo, _text);
            }
        }
    }
}
