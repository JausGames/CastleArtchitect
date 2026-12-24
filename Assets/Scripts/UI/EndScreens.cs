using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The lose and win screens (Brief MVP feature 6, clay-tile pass story 011). Lose: the keep fell; dismiss it to go back
    /// to Build with the castle as the wave left it, or choose to restore the pre-wave castle. Win: every wave survived;
    /// restart. A centred clay-tile modal (the one panel allowed over the diorama); the world's Win and Lose lighting
    /// (story 009) supplies the mood. Display and requests only: all state lives in the <see cref="SiegeDirector"/>.
    /// Story 082: in Siege the keep's fall ends the run instead, with the end of run screen: waves survived, the best score
    /// (or "New best!"), the last wave's report and the board, then New run (Enter) or Retry this board (R).
    /// </summary>
    public sealed class EndScreens : MonoBehaviour
    {
        [SerializeField] private SiegeDirector _director;

        private SiegeEndState _seenState;
        private ClayUi _ui;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        private void Start() => _ui = new ClayUi();

        private void OnDestroy() => _ui?.Dispose();

        // LateUpdate, so the phase HUD (which reads Enter in Update) has already seen the end screen and stayed out.
        private void LateUpdate()
        {
            // A key pressed on the frame a screen first appears was meant for the game, not for the screen.
            bool appearedThisFrame = _director.EndState != _seenState;
            _seenState = _director.EndState;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || appearedThisFrame) return;
            if (keyboard.enterKey.wasPressedThisFrame) Accept();
            else if (keyboard.rKey.wasPressedThisFrame && _director.EndState == SiegeEndState.WaveLost) RestoreAndAccept();
            else if (keyboard.rKey.wasPressedThisFrame && _director.EndState == SiegeEndState.RunOver) _director.NewRun(true);
        }

        private void Accept()
        {
            if (_director.EndState == SiegeEndState.WaveLost) _director.AcknowledgeLoss();
            else if (_director.EndState == SiegeEndState.RunWon) _director.RestartRun();
            else if (_director.EndState == SiegeEndState.RunOver) _director.NewRun(false);
        }

        private void RestoreAndAccept()
        {
            _director.RestoreCastle();
            _director.AcknowledgeLoss();
        }

        private void OnGUI()
        {
            if (_ui == null || _director.EndState == SiegeEndState.None) return;
            if (_director.EndState == SiegeEndState.RunOver)
            {
                DrawRunOver();
                return;
            }
            bool won = _director.EndState == SiegeEndState.RunWon;
            bool canRestore = !won && _director.CanRestoreCastle;

            // In 1080p pixels: padding, title row, two lines of text, the Lose report row, then the buttons.
            float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap +
                ClayUi.Tuning.BodyLine * 2f + ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight;
            if (!won) height += ClayUi.Tuning.BodyLine * 2f + ClayUi.Tuning.Gap;
            if (canRestore) height += ClayUi.Tuning.ButtonHeight + ClayUi.Tuning.Gap;
            float width = ClayUi.S(ClayUi.Tuning.ModalWidth);
            height = ClayUi.S(height);
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            Rect box = _ui.SlideIn("modal", _director.EndState.ToString(), home, new Vector2(0f, -home.yMax));
            _ui.Tile(box, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float x = box.x + pad;
            float inner = box.width - pad * 2f;
            float y = box.y + pad;

            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            _ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected,
                won ? ClayUi.Tuning.FiredTerracotta : ClayUi.Tuning.KilnCore);
            _ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, titleRow), won ? "Victory" : "Keep lost",
                ClayText.Heading, ClayUi.Tuning.KilnInk);
            y += titleRow + gap;

            float textHeight = ClayUi.S(ClayUi.Tuning.BodyLine * 2f);
            _ui.Label(new Rect(x, y, inner, textHeight),
                won ? "The keep survived every wave." : "The keep fell. The castle is as the wave left it.",
                ClayText.Body, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
            y += textHeight + gap;

            if (!won)
            {
                _ui.Icon(new Rect(x, y + (ClayUi.S(ClayUi.Tuning.BodyLine) - icon) * 0.5f, icon, icon), ClayIcon.Info,
                    ClayUi.ReportColor(_director));
                _ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, textHeight), _ui.ReviewReport(_director),
                    ClayText.Body, ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
                y += textHeight + gap;
            }

            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            if (canRestore)
            {
                if (_ui.Button(new Rect(x, y, inner, buttonHeight), "restore", "Restore pre-wave castle", "R", false))
                    RestoreAndAccept();
                y += buttonHeight + gap;
            }
            if (_ui.Button(new Rect(x, y, inner, buttonHeight), "accept", won ? "Restart" : "Back to Build", "Enter", true))
                Accept();
        }

        // Story 082, the Siege end of run (UX spec "End of run (Siege)"): waves survived, then the best, what broke, the
        // board, and the next action. The spec's 64 px display number waits for its art direction: the score is a heading.
        private void DrawRunOver()
        {
            SiegeRun score = _director.Score;
            float body = ClayUi.Tuning.BodyLine;
            float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.TitleRowHeight + ClayUi.Tuning.Gap +
                ClayUi.Tuning.TitleRowHeight + body + ClayUi.Tuning.Gap + body * 3f + ClayUi.Tuning.Gap + body +
                ClayUi.Tuning.Gap + (ClayUi.Tuning.ButtonHeight + ClayUi.Tuning.Gap) * 2f;
            float width = ClayUi.S(ClayUi.Tuning.ModalWidth);
            height = ClayUi.S(height);
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            Rect box = _ui.SlideIn("modal", _director.EndState.ToString(), home, new Vector2(0f, -home.yMax));
            _ui.Tile(box, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float line = ClayUi.S(body);
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            float x = box.x + pad;
            float inner = box.width - pad * 2f;
            float y = box.y + pad;

            _ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.KilnCore);
            _ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, titleRow), "The keep has fallen", ClayText.Heading,
                ClayUi.Tuning.KilnInk);
            y += titleRow + gap;

            int survived = score != null ? score.WavesSurvived : 0;
            _ui.Label(new Rect(x, y, inner, titleRow), survived.ToString(), ClayText.Heading, ClayUi.Tuning.FiredTerracotta,
                TextAnchor.MiddleCenter);
            y += titleRow;
            _ui.Label(new Rect(x, y, inner, line), survived == 1 ? "wave survived" : "waves survived", ClayText.Body,
                ClayUi.Tuning.KilnInk, TextAnchor.MiddleCenter);
            y += line + gap;

            bool newBest = score != null && score.NewBest;
            if (newBest)
            {
                _ui.Icon(new Rect(x, y + (line - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.FiredTerracotta);
                _ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, line), "New best!", ClayText.Strong, ClayUi.Tuning.KilnInk);
            }
            else _ui.Label(new Rect(x, y, inner, line), "Best: " + (score != null ? score.Best : 0), ClayText.Strong,
                ClayUi.Tuning.KilnInk);
            y += line;

            float report = line * 2f;
            _ui.Icon(new Rect(x, y + (line - icon) * 0.5f, icon, icon), ClayIcon.Info, ClayUi.ReportColor(_director));
            _ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, report), _ui.ReviewReport(_director), ClayText.Body,
                ClayUi.Tuning.KilnInk, TextAnchor.UpperLeft, true);
            y += report + gap;

            if (_director.Run != null)
                _ui.Label(new Rect(x, y, inner, line), "Board " + _director.Run.Seed, ClayText.Small, ClayUi.Tuning.InnerLine);
            y += line + gap;

            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            if (_ui.Button(new Rect(x, y, inner, buttonHeight), "new-run", "New run", "Enter", true)) _director.NewRun(false);
            y += buttonHeight + gap;
            if (_ui.Button(new Rect(x, y, inner, buttonHeight), "retry-board", "Retry this board", "R", false))
                _director.NewRun(true);
        }
    }
}
