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
        }

        private void Accept()
        {
            if (_director.EndState == SiegeEndState.WaveLost) _director.AcknowledgeLoss();
            else if (_director.EndState == SiegeEndState.RunWon) _director.RestartRun();
        }

        private void RestoreAndAccept()
        {
            _director.RestoreCastle();
            _director.AcknowledgeLoss();
        }

        private void OnGUI()
        {
            if (_ui == null || _director.EndState == SiegeEndState.None) return;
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
    }
}
