using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Phase banner with the Test / Continue button (Brief MVP feature 5). Calm cream in Build, dark red with a
    /// screen-edge vignette in Test, cool grey in Review. Placeholder until the clay-tile UI pass (story 011).
    /// </summary>
    public sealed class PhaseHud : MonoBehaviour
    {
        private const float BannerWidth = 380f;
        private const float BannerHeight = 112f;
        private const float BannerTop = 14f;
        private const float ButtonHeight = 34f;
        private const float VignetteThickness = 26f;

        [SerializeField] private SiegeDirector _director;

        private Texture2D _white;
        private GUIStyle _title;
        private GUIStyle _detail;
        private GUIStyle _button;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        private static Rect Banner =>
            new Rect((Screen.width - BannerWidth) * 0.5f, BannerTop, BannerWidth, BannerHeight);

        private void Start()
        {
            _white = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
            // Clicks on the banner must not paint blocks underneath (screen y counts from the bottom).
            _director.Placement.SetAdditionalHudHitTest(position =>
                Banner.Contains(new Vector2(position.x, Screen.height - position.y)));
        }

        private void OnDestroy()
        {
            if (_director != null && _director.Placement != null) _director.Placement.SetAdditionalHudHitTest(null);
            if (_white != null) Destroy(_white);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.enterKey.wasPressedThisFrame) PressPrimary();
        }

        private void PressPrimary()
        {
            if (_director.Phases.Current == GamePhase.Build) _director.StartWave();
            else if (_director.Phases.Current == GamePhase.Review) _director.Continue();
        }

        private void OnGUI()
        {
            if (_white == null || _director.Spawner == null) return;
            EnsureStyles();
            GamePhase phase = _director.Phases.Current;
            Rect banner = Banner;

            if (phase == GamePhase.Test) DrawVignette();

            Color panel, ink;
            string title, detail, action = null;
            int waveNumber = _director.WaveIndex + 1;
            switch (phase)
            {
                case GamePhase.Test:
                    panel = new Color(0.45f, 0.10f, 0.10f, 0.95f);
                    ink = new Color(1f, 0.92f, 0.82f);
                    title = "TEST - SIEGE";
                    detail = "Wave " + waveNumber + " of " + _director.WaveCount + "   Enemies: " +
                        (_director.Spawner.Alive.Count + _director.Spawner.Unspawned);
                    break;
                case GamePhase.Review:
                    panel = new Color(0.66f, 0.70f, 0.74f, 0.95f);
                    ink = new Color(0.14f, 0.17f, 0.22f);
                    title = "REVIEW";
                    detail = "Wave over - fix what let them in";
                    action = "Continue (Enter)";
                    break;
                default:
                    panel = new Color(0.96f, 0.91f, 0.80f, 0.92f);
                    ink = new Color(0.30f, 0.24f, 0.17f);
                    title = "BUILD";
                    detail = "Wave " + waveNumber + " of " + _director.WaveCount + " is next";
                    action = "Test (Enter)";
                    break;
            }

            Fill(banner, panel);
            _title.normal.textColor = ink;
            _detail.normal.textColor = ink;
            GUI.Label(new Rect(banner.x, banner.y + 6f, banner.width, 36f), title, _title);
            GUI.Label(new Rect(banner.x, banner.y + 42f, banner.width, 22f), detail, _detail);
            if (action != null &&
                GUI.Button(new Rect(banner.x + 60f, banner.y + banner.height - ButtonHeight - 8f,
                    banner.width - 120f, ButtonHeight), action, _button))
                PressPrimary();
        }

        private void DrawVignette()
        {
            var edge = new Color(0.75f, 0.1f, 0.05f, 0.35f);
            Fill(new Rect(0f, 0f, Screen.width, VignetteThickness), edge);
            Fill(new Rect(0f, Screen.height - VignetteThickness, Screen.width, VignetteThickness), edge);
            Fill(new Rect(0f, VignetteThickness, VignetteThickness, Screen.height - 2f * VignetteThickness), edge);
            Fill(new Rect(Screen.width - VignetteThickness, VignetteThickness, VignetteThickness,
                Screen.height - 2f * VignetteThickness), edge);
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
            _title = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _detail = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
        }
    }
}
