using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The lose and win screens (Brief MVP feature 6). Lose: the keep fell; dismiss it to go back to Build with the
    /// castle as the wave left it, or choose to restore the pre-wave castle. Win: every wave survived; restart.
    /// Display and requests only: all state lives in the <see cref="SiegeDirector"/>. Placeholder until the clay-tile UI
    /// pass (story 011).
    /// </summary>
    public sealed class EndScreens : MonoBehaviour
    {
        private const float PanelWidth = 460f;
        private const float PanelHeight = 250f;
        private const float ButtonHeight = 36f;

        [SerializeField] private SiegeDirector _director;

        private SiegeEndState _seenState;
        private Texture2D _white;
        private GUIStyle _title;
        private GUIStyle _detail;
        private GUIStyle _button;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        private void Start()
        {
            _white = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }

        private void OnDestroy()
        {
            if (_white != null) Destroy(_white);
        }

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
            if (_white == null || _director.EndState == SiegeEndState.None) return;
            EnsureStyles();
            bool won = _director.EndState == SiegeEndState.RunWon;

            // Win is warm and lit, lose is cool and dim (art bible 2 and 4.4).
            Fill(new Rect(0f, 0f, Screen.width, Screen.height),
                won ? new Color(0.95f, 0.78f, 0.45f, 0.30f) : new Color(0.06f, 0.09f, 0.18f, 0.55f));
            Color panel = won ? new Color(0.96f, 0.91f, 0.80f, 0.97f) : new Color(0.20f, 0.23f, 0.30f, 0.97f);
            Color ink = won ? new Color(0.30f, 0.24f, 0.17f) : new Color(0.92f, 0.93f, 0.96f);
            var box = new Rect((Screen.width - PanelWidth) * 0.5f, (Screen.height - PanelHeight) * 0.5f,
                PanelWidth, PanelHeight);
            Fill(box, panel);
            _title.normal.textColor = ink;
            _detail.normal.textColor = ink;

            GUI.Label(new Rect(box.x, box.y + 18f, box.width, 44f), won ? "VICTORY" : "KEEP LOST", _title);
            GUI.Label(new Rect(box.x + 20f, box.y + 70f, box.width - 40f, 50f),
                won ? "The keep survived every wave." : "The keep fell. The castle is as the wave left it.", _detail);

            float buttonY = box.yMax - ButtonHeight - 18f;
            var wide = new Rect(box.x + 40f, buttonY, box.width - 80f, ButtonHeight);
            if (won)
            {
                if (GUI.Button(wide, "Restart (Enter)", _button)) Accept();
                return;
            }
            if (GUI.Button(wide, "Back to Build (Enter)", _button)) Accept();
            if (_director.CanRestoreCastle &&
                GUI.Button(new Rect(wide.x, buttonY - ButtonHeight - 8f, wide.width, ButtonHeight),
                    "Restore pre-wave castle (R)", _button))
                RestoreAndAccept();
        }

        private void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _white);
            GUI.color = previous;
        }

        private void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _detail = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
        }
    }
}
