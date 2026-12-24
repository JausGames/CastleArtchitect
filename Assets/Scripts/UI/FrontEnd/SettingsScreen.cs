using System;
using System.Collections.Generic;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The Settings modal (story 062; UX spec <c>front-end-screens.md</c>, Settings): a 640 px clay tile over the scrim with
    /// Display (UI scale, ambient occlusion and its help line), Camera (orbit and zoom speed), Comfort (reduce motion,
    /// first-run hints, Show again; the colourblind slot is reserved), Restore defaults and Back. Every change writes
    /// <see cref="SettingsBoot.Store"/> at once, and story 059's applier applies it the same call; the modal re-lays
    /// itself out when UI scale changes (<see cref="SettingsLayout"/>).
    /// <para>Opens from Pause (S) and from Title: it registers <see cref="PauseEntry.Settings"/> with
    /// <see cref="PausePanel.RegisterScreen"/>, so a Title calls <c>root.Pause.OpenScreen(PauseEntry.Settings)</c>. Esc is a
    /// <see cref="EscTier.Modal"/> step of the root's <see cref="EscOrder"/>; closing shows the opener again, because the
    /// root draws Pause (or Title) only while no modal is open. Keyboard: Up/Down/Tab move the focus ring, Left/Right
    /// change, Enter toggles or presses; the mouse works on every control.</para>
    /// <para>Not placed in a scene: every scene load adds it next to the scene's <see cref="FrontEndRoot"/>.</para>
    /// </summary>
    public sealed class SettingsScreen : MonoBehaviour
    {
        private const string SlideSlot = "front-end.settings";
        private const float SlideFrom = 24f; // px down at 1080p; Reduce motion snaps (ClayUi.SlideIn)
        private const int GuiDepth = -110;   // over the root (-100) and every HUD

        private readonly FocusList _focus = new FocusList();
        private readonly Queue<Event> _keys = new Queue<Event>();
        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        private FrontEndRoot _root;
        private ClayUi _ui;
        private StateLightingController _lighting;
        private IDisposable _escStep;
        private bool _warmed;

        /// <summary>Whether the modal is up.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The rows over the game's store, or null when the store does not exist (no defaults file).</summary>
        public SettingsRows Rows { get; private set; }

        /// <summary>The panel's rect on the last pass it was drawn (screen pixels), or empty.</summary>
        public Rect LastRect { get; private set; }

        /// <summary>The layout of the last pass it was drawn.</summary>
        public SettingsLayout LastLayout { get; private set; }

        /// <summary>The frame it last opened on, or -1.</summary>
        public int OpenedFrame { get; private set; } = -1;

        /// <summary>The first frame it was drawn after it last opened, or -1 (evidence, AC-6).</summary>
        public int DrawnFrame { get; private set; } = -1;

        /// <summary>The frame it last closed on, or -1.</summary>
        public int ClosedFrame { get; private set; } = -1;

        /// <summary>CPU milliseconds of every IMGUI pass of the frame it was first drawn (evidence, AC-6).</summary>
        public double FirstDrawMs { get; private set; }

        /// <summary>The focused row, or null.</summary>
        public SettingsRow? FocusedRow =>
            _focus.Focused >= 0 && _focus.Focused < SettingsRows.Order.Length ? SettingsRows.Order[_focus.Focused] : (SettingsRow?)null;

        /// <summary>Raised when the modal closes (Back, Esc, or the game resuming under it).</summary>
        public event Action Closed;

        /// <summary>Open the modal (does nothing when there is no settings store).</summary>
        public void Open()
        {
            if (Rows == null || IsOpen) return;
            IsOpen = true;
            OpenedFrame = Time.frameCount;
            DrawnFrame = -1;
            FirstDrawMs = 0d;
            _focus.Blur();
            _keys.Clear();
            Log("[settings] open");
        }

        /// <summary>Close the modal; the opener shows again.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            _focus.Blur();
            _keys.Clear();
            Log("[settings] close");
            Closed?.Invoke();
        }

        /// <summary>
        /// Answer a key as the keyboard would, on the next pass: the key goes through the same focus list as a real key
        /// event. Captures use it: a virtual Input System keyboard cannot send IMGUI key events.
        /// </summary>
        public void SendKey(KeyCode key, bool shift = false)
        {
            if (!IsOpen) return;
            _keys.Enqueue(new Event { type = EventType.KeyDown, keyCode = key, shift = shift });
        }

        /// <summary>Whether keys sent with <see cref="SendKey"/> are still waiting for a pass.</summary>
        public bool KeysPending => _keys.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // After the scene's Awake and before its Start, so the screen registers in the same Start pass as the root's.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (FrontEndRoot root in FindObjectsByType<FrontEndRoot>(FindObjectsSortMode.None))
                if (root.GetComponent<SettingsScreen>() == null) root.gameObject.AddComponent<SettingsScreen>();
        }

        private void Start()
        {
            _root = GetComponent<FrontEndRoot>();
            SettingsStore store = SettingsBoot.Store;
            if (_root == null || store == null)
            {
                Debug.LogWarning("[settings] " + (_root == null ? "no FrontEndRoot" : "no settings store") +
                                 ": the Settings screen is not available.");
                enabled = false;
                return;
            }
            Rows = new SettingsRows(store);
            _lighting = FindFirstObjectByType<StateLightingController>();
            _ui = new ClayUi();
            _escStep = _root.Esc.Register("Settings", EscTier.Modal, () => IsOpen, Close);
            _root.Pause.RegisterScreen(PauseEntry.Settings, Open);
            _root.Controller.FrontEndChanged += OnFrontEndChanged;
        }

        private void OnDestroy()
        {
            _escStep?.Dispose();
            if (_root != null && _root.Controller != null) _root.Controller.FrontEndChanged -= OnFrontEndChanged;
            _ui?.Dispose();
        }

        // Back in the game (a Title starting a board, Resume): nothing of the front end stays open.
        private void OnFrontEndChanged(FrontEndState old, FrontEndState now)
        {
            if (now == FrontEndState.Playing) Close();
        }

        private void OnGUI()
        {
            if (_ui == null) return;
            if (!_warmed && Event.current.type == EventType.Repaint) WarmUpText();
            if (!IsOpen) return;
            GUI.depth = GuiDepth;
            _watch.Restart();
            int frame = Time.frameCount;
            if (DrawnFrame < 0 && Event.current.type == EventType.Repaint) DrawnFrame = frame;

            // A sent key is answered on the frame's first pass, as a real key-down would be on its own pass.
            Event keyEvent = Event.current;
            if (_keys.Count > 0 && Event.current.type == EventType.Layout)
            {
                keyEvent = _keys.Dequeue();
                keyEvent.mousePosition = Event.current.mousePosition;
            }
            Rows.AmbientOcclusionLocked = _lighting != null && _lighting.AmbientOcclusionLocked;
            Draw(keyEvent);

            _watch.Stop();
            if (frame == DrawnFrame) FirstDrawMs += _watch.Elapsed.TotalMilliseconds;
        }

        private void Draw(Event keyEvent)
        {
            SettingsLayout layout = SettingsLayout.For(Screen.width, Screen.height, ClayUi.UserScale);
            LastLayout = layout;
            _ui.Scrim(ClayUi.Tuning.PauseScrimAlpha);
            Rect panel = _ui.SlideIn(SlideSlot, "open", layout.Panel, new Vector2(0f, ClayUi.S(SlideFrom)));
            Vector2 shift = panel.position - layout.Panel.position;
            LastRect = panel;
            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            _ui.Label(Move(layout.Title, shift), SettingsStrings.Title, ClayText.Heading, ClayUi.Tuning.KilnInk);
            _ui.Label(Move(layout.DisplayHeading, shift), SettingsStrings.Display, ClayText.Strong, ClayUi.Tuning.KilnInk);
            _ui.Label(Move(layout.CameraHeading, shift), SettingsStrings.Camera, ClayText.Strong, ClayUi.Tuning.KilnInk);
            _ui.Label(Move(layout.ComfortHeading, shift), SettingsStrings.Comfort, ClayText.Strong, ClayUi.Tuning.KilnInk);
            _ui.Label(Move(layout.AmbientOcclusionHelp, shift), SettingsStrings.AmbientOcclusionHelp, ClayText.Small,
                ClayUi.Tuning.KilnInk);

            // Changes are collected and written after the pass, so a UI scale change never mixes two layouts in one pass.
            SettingsRow? stepped = null, toggled = null, pressed = null;
            float steppedTo = 0f;
            bool toggledTo = false;

            _focus.Begin(keyEvent);
            foreach (SettingsRow row in SettingsRows.Order)
            {
                Rect rect = Move(layout.Row(row), shift);
                bool enabled = Rows.IsEnabled(row);
                FocusState focus = _focus.Add(SettingsRows.Kind(row), enabled, rect);
                switch (SettingsRows.Kind(row))
                {
                    case FocusKind.Stepper:
                        _ui.Label(Move(layout.Label(row), shift), SettingsRows.Label(row), ClayText.Body,
                            ClayUi.Tuning.KilnInk);
                        if (!enabled)
                        {
                            _ui.Tile(rect, ClayUi.Tuning.PanelShade);
                            _ui.Label(rect, Rows.Text(row), ClayText.Body, ClayUi.Tuning.KilnInk, TextAnchor.MiddleCenter);
                            break;
                        }
                        StepperRange range = Rows.Range(row);
                        float shown = ClayUi.SnapValue(Rows.Value(row), range);
                        bool track = row == SettingsRow.OrbitSpeed || row == SettingsRow.ZoomSpeed;
                        float next = _ui.Stepper(rect, "front-end.settings." + row, shown, range, Rows.Text(row), focus, track);
                        if (!Mathf.Approximately(next, shown))
                        {
                            stepped = row;
                            steppedTo = next;
                        }
                        break;
                    case FocusKind.Toggle:
                        bool on = Rows.IsOn(row);
                        bool now = _ui.Toggle(rect, "front-end.settings." + row, SettingsRows.Label(row), on,
                            SettingsStrings.On, SettingsStrings.OffState, focus);
                        if (now != on)
                        {
                            toggled = row;
                            toggledTo = now;
                        }
                        break;
                    default:
                        bool back = row == SettingsRow.Back;
                        bool clicked = _ui.Button(rect, "front-end.settings." + row, SettingsRows.Label(row),
                            back ? SettingsStrings.BackKey : null, back, enabled);
                        if (focus.Focused) _ui.FocusRing(rect);
                        if (enabled && (clicked || focus.Activated)) pressed = row;
                        break;
                }
            }

            if (stepped.HasValue)
            {
                Rows.Set(stepped.Value, steppedTo);
                Log("[settings] " + SettingsRows.Label(stepped.Value) + ": " + Rows.Text(stepped.Value));
            }
            if (toggled.HasValue)
            {
                Rows.SetOn(toggled.Value, toggledTo);
                Log("[settings] " + SettingsRows.Label(toggled.Value) + ": " + (toggledTo ? "on" : "off"));
            }
            if (pressed.HasValue) Press(pressed.Value);
        }

        private void Press(SettingsRow row)
        {
            Log("[settings] " + SettingsRows.Label(row));
            switch (row)
            {
                case SettingsRow.ShowAgain: Rows.ShowAgain(); break;
                case SettingsRow.RestoreDefaults: Rows.RestoreDefaults(); break;
                case SettingsRow.Back: Close(); break;
            }
        }

        private static Rect Move(Rect rect, Vector2 shift) => new Rect(rect.position + shift, rect.size);

        // The first draw of new text sizes builds their glyphs: do it on the first frame, so opening never pays for it.
        private void WarmUpText()
        {
            _warmed = true;
            const string digits = "0123456789 %";
            _ui.Measure(SettingsStrings.Title, ClayText.Heading);
            _ui.Measure(SettingsStrings.Display + SettingsStrings.Camera + SettingsStrings.Comfort + SettingsStrings.On +
                        SettingsStrings.OffState + SettingsStrings.ShowAgain + SettingsStrings.RestoreDefaults +
                        SettingsStrings.Back, ClayText.Strong);
            _ui.Measure(SettingsStrings.UiScale + SettingsStrings.AmbientOcclusion + SettingsStrings.OrbitSpeed +
                        SettingsStrings.ZoomSpeed + SettingsStrings.ReduceMotion + SettingsStrings.Hints +
                        SettingsStrings.Full + SettingsStrings.Soft + SettingsStrings.AmbientOcclusionLocked + digits,
                ClayText.Body);
            _ui.Measure(SettingsStrings.AmbientOcclusionHelp + SettingsStrings.BackKey, ClayText.Small);
        }

        private static void Log(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);
    }
}
