using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The phase panel (Brief MVP feature 5, clay-tile pass story 011): a Glaze Cream tile in the top-right corner with the
    /// phase name, status chips (wave, enemies: colour, icon and number), the Review report and the Test / Continue button.
    /// Keep health is not shown here: it is diegetic (the keep's pennant and cracks, art bible 7.3).
    /// </summary>
    public sealed class PhaseHud : MonoBehaviour
    {
        [SerializeField] private SiegeDirector _director;

        // Story 082: the banner and the buttons under it as last drawn, so the between-waves panel can sit below them.
        private static Rect s_column;

        /// <summary>Whether a screen position (IMGUI coordinates, y from the top) is over the panel or its buttons as last drawn.</summary>
        public static bool Covers(Vector2 guiPosition) => s_column.Contains(guiPosition);

        /// <summary>The IMGUI y below the panel and its buttons as last drawn (story 082: the between-waves panel goes there).</summary>
        public static float ColumnBottom => s_column.yMax;

        private ClayUi _ui;
        private int _textWave = -1;
        private int _textEnemies = -1;
        private string _waveText;
        private string _nextWaveText;
        private string _enemiesText;

        // Story 029 AC-7: why Test does not start, shown for as long as it is so.
        private const string CutOffText = "Water leaves no way to the keep";

        private bool ShowsCutOff(GamePhase phase) => phase == GamePhase.Build && _director.CutOffByWater;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        private Rect Banner(GamePhase phase)
        {
            float width = ClayUi.S(ClayUi.Tuning.PanelWidth);
            float height = ClayUi.S(BannerHeight(phase));
            return new Rect(Screen.width - ClayUi.S(ClayUi.Tuning.Margin) - width, ClayUi.S(ClayUi.Tuning.Margin),
                width, height);
        }

        // In 1080p pixels: padding, title row, chips, then per phase the report and the button.
        private float BannerHeight(GamePhase phase)
        {
            float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap + ClayUi.Tuning.ChipHeight;
            if (ShowsCutOff(phase)) height += ClayUi.Tuning.Gap + ClayUi.Tuning.ChipHeight;
            if (phase == GamePhase.Review)
                height += ClayUi.Tuning.Gap + ClayUi.Tuning.BodyLine * 2f;
            if (phase != GamePhase.Test)
                height += ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight;
            return height;
        }

        // Under the banner in Build: shows or hides the enemy path preview (story 014).
        private Rect RouteButton(GamePhase phase)
        {
            Rect banner = Banner(phase);
            return new Rect(banner.x, banner.yMax + ClayUi.S(ClayUi.Tuning.Gap), banner.width,
                ClayUi.S(ClayUi.Tuning.ButtonHeight));
        }

        // Under the banner, offered while a pre-wave snapshot can be restored (Review and Build after a wave);
        // in Build it sits under the route button.
        private Rect RestoreButton(GamePhase phase)
        {
            Rect banner = Banner(phase);
            float below = phase == GamePhase.Build ? ClayUi.Tuning.ButtonHeight + ClayUi.Tuning.Gap : 0f;
            return new Rect(banner.x, banner.yMax + ClayUi.S(ClayUi.Tuning.Gap + below), banner.width,
                ClayUi.S(ClayUi.Tuning.ButtonHeight));
        }

        private void Start()
        {
            _ui = new ClayUi();
            // Clicks on the panel must not paint blocks underneath (screen y counts from the bottom).
            _director.Placement.SetAdditionalHudHitTest(position =>
            {
                var gui = new Vector2(position.x, Screen.height - position.y);
                GamePhase phase = _director.Phases.Current;
                return Banner(phase).Contains(gui) || (phase == GamePhase.Build && RouteButton(phase).Contains(gui)) ||
                    (_director.CanRestoreCastle && RestoreButton(phase).Contains(gui)) || StatsPanel.Covers(gui) ||
                    BetweenWavesPanel.Covers(gui);
            });
        }

        private void OnDestroy()
        {
            if (_director != null && _director.Placement != null) _director.Placement.SetAdditionalHudHitTest(null);
            s_column = Rect.zero;
            _ui?.Dispose();
        }

        private void Update()
        {
            // An end screen owns the keyboard while it is up.
            if (_director.EndState != SiegeEndState.None) return;
            // So does the save / load panel (story 027): Enter there confirms a save, not the next wave.
            if (SaveLoadPanel.IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.enterKey.wasPressedThisFrame) PressPrimary();
            else if (keyboard[PathPreviewView.ToggleKey].wasPressedThisFrame && _director.PathPreview != null) _director.PathPreview.Toggle();
            // Ctrl+R, because a plain R is held to show every tower's range (story 015).
            else if (keyboard.rKey.wasPressedThisFrame &&
                (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed)) _director.RestoreCastle();
        }

        private void PressPrimary()
        {
            if (_director.EndState != SiegeEndState.None) return;
            if (_director.Phases.Current == GamePhase.Build) _director.StartWave();
            else if (_director.Phases.Current == GamePhase.Review) _director.Continue();
        }

        private void OnGUI()
        {
            if (_ui == null || _director.Spawner == null || _director.EndState != SiegeEndState.None)
            {
                s_column = Rect.zero;
                return;
            }
            GamePhase phase = _director.Phases.Current;
            RefreshText();

            Rect home = Banner(phase);
            s_column = home;
            if (phase == GamePhase.Build && _director.PathPreview != null) s_column.yMax = RouteButton(phase).yMax;
            if (_director.CanRestoreCastle) s_column.yMax = RestoreButton(phase).yMax;
            Rect banner = _ui.SlideIn("banner", phase.ToString(), home,
                new Vector2(home.width + ClayUi.S(ClayUi.Tuning.Margin), 0f));
            Vector2 slid = banner.position - home.position;
            _ui.Tile(banner, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float x = banner.x + pad;
            float width = banner.width - pad * 2f;
            float y = banner.y + pad;

            // Title row: arch frame = the primary context, then the phase name.
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            _ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected,
                ClayUi.Tuning.FiredTerracotta);
            _ui.Label(new Rect(x + icon + gap, y, width - icon - gap, titleRow), phase.ToString(), ClayText.Heading,
                ClayUi.Tuning.KilnInk);
            y += titleRow + gap;

            float chipHeight = ClayUi.S(ClayUi.Tuning.ChipHeight);
            if (phase == GamePhase.Test)
            {
                float half = (width - gap) * 0.5f;
                _ui.Chip(new Rect(x, y, half, chipHeight), ClayIcon.Info, ClayUi.Tuning.SiegeIndigo, _waveText);
                _ui.Chip(new Rect(x + half + gap, y, half, chipHeight), ClayIcon.Threat, ClayUi.Tuning.SiegeIndigo,
                    _enemiesText);
                return;
            }
            _ui.Chip(new Rect(x, y, width, chipHeight), ClayIcon.Info, ClayUi.Tuning.SiegeIndigo, _nextWaveText);
            y += chipHeight + gap;

            bool cutOff = ShowsCutOff(phase);
            if (cutOff)
            {
                _ui.Chip(new Rect(x, y, width, chipHeight), ClayIcon.Refused, ClayUi.Tuning.InvalidGrey, CutOffText);
                y += chipHeight + gap;
            }

            if (phase == GamePhase.Review)
            {
                float reportHeight = ClayUi.S(ClayUi.Tuning.BodyLine * 2f);
                _ui.Icon(new Rect(x, y + (ClayUi.S(ClayUi.Tuning.BodyLine) - icon) * 0.5f, icon, icon), ClayIcon.Info,
                    ClayUi.ReportColor(_director));
                _ui.Label(new Rect(x + icon + gap, y, width - icon - gap, reportHeight),
                    _ui.ReviewReport(_director), ClayText.Body, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
                y += reportHeight + gap;
            }

            var button = new Rect(x, y, width, ClayUi.S(ClayUi.Tuning.ButtonHeight));
            bool review = phase == GamePhase.Review;
            if (_ui.Button(button, review ? "continue" : "test", review ? "Continue" : "Test", "Enter", !cutOff))
                PressPrimary();
            if (phase == GamePhase.Build && _director.PathPreview != null)
            {
                Rect route = RouteButton(phase);
                route.position += slid;
                bool on = _director.PathPreview.Enabled;
                if (_ui.Button(route, "route", on ? "Hide enemy route" : "Show enemy route", "P", false))
                    _director.PathPreview.Toggle();
            }
            if (_director.CanRestoreCastle)
            {
                Rect restore = RestoreButton(phase);
                restore.position += slid;
                if (_ui.Button(restore, "restore", "Restore pre-wave castle", "Ctrl+R", false))
                    _director.RestoreCastle();
            }
        }

        // The status strings only change when a number in them does, so they are rebuilt then, not on every OnGUI event.
        private void RefreshText()
        {
            int wave = _director.WaveIndex + 1;
            int enemies = _director.Spawner.Alive.Count + _director.Spawner.Unspawned;
            if (wave == _textWave && enemies == _textEnemies) return;
            _textWave = wave;
            _textEnemies = enemies;
            _waveText = _director.Endless ? "Wave " + wave : "Wave " + wave + " of " + _director.WaveCount; // story 082
            _nextWaveText = _waveText + " is next";
            _enemiesText = "Enemies " + enemies;
        }
    }
}
