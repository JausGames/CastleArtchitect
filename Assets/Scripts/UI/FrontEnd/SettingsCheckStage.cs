using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Capture and evidence aid for story 062. Does nothing without its arguments. Pass <c>--settings-folder &lt;dir&gt;</c>
    /// (<see cref="SettingsBoot"/>) with each, so the player's own settings file is never touched.
    /// <list type="bullet">
    /// <item><c>--front-end settings</c> opens Pause, then Settings over it (<c>--front-end-after &lt;frames&gt;</c>, default
    /// 60), so a <c>--screenshot</c> reaches it without keys. <c>--settings-focus &lt;n&gt;</c> then sends n Down keys and
    /// <c>--settings-step &lt;n&gt;</c> n Right keys (Left when negative) through the screen's focus list.</item>
    /// <item><c>--settings-check keys</c> works every row by keyboard alone, presses Restore defaults and Back, then opens
    /// with S and closes with Esc on a virtual Input System keyboard (never the real desktop); logs <c>EVIDENCE
    /// settings-check</c> lines, the frame of opening and closing and the longest frame around them, and quits.
    /// <c>--settings-check locked</c>, with <c>--lighting-quality constrained</c>, checks the ambient occlusion row is
    /// locked. <c>--settings-check set</c> changes four rows by keyboard and quits, for a restart check: the next launch on
    /// the same folder shows them kept.</item>
    /// </list>
    /// In-panel keys go through <see cref="SettingsScreen.SendKey"/>: a virtual keyboard cannot send IMGUI key events.
    /// </summary>
    public sealed class SettingsCheckStage : MonoBehaviour
    {
        private const string OpenArgument = "--front-end";
        private const string OpenValue = "settings";
        private const string AfterArgument = "--front-end-after";
        private const string FocusArgument = "--settings-focus";
        private const string StepArgument = "--settings-step";
        private const string CheckArgument = "--settings-check";
        private const int DefaultAfter = 60;
        private const int SettleFrames = 60;
        private const int TimingWindow = 10;
        private const int BaselineFrames = 30;
        private const int KeyTimeoutFrames = 30;

        private string _check;
        private bool _open;
        private int _after = DefaultAfter;
        private int _focusKeys;
        private int _stepKeys;
        private FrontEndRoot _root;
        private SettingsScreen _screen;
        private Keyboard _keyboard;
        private int _failures;
        private readonly List<float> _frameTimes = new List<float>();
        private readonly List<int> _frameNumbers = new List<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool open = Arg(args, OpenArgument) == OpenValue;
            string check = Arg(args, CheckArgument);
            if (!open && check == null) return;
            Application.runInBackground = true;
            var stage = new GameObject(nameof(SettingsCheckStage)).AddComponent<SettingsCheckStage>();
            stage._open = open;
            stage._check = check;
            if (int.TryParse(Arg(args, AfterArgument), out int after)) stage._after = after;
            if (int.TryParse(Arg(args, FocusArgument), out int focus)) stage._focusKeys = focus;
            if (int.TryParse(Arg(args, StepArgument), out int step)) stage._stepKeys = step;
        }

        private static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private void Update()
        {
            _frameTimes.Add(Time.unscaledDeltaTime);
            _frameNumbers.Add(Time.frameCount);
        }

        private IEnumerator Start()
        {
            yield return null; // the screen registers in its own Start
            _root = FindFirstObjectByType<FrontEndRoot>();
            _screen = _root != null ? _root.GetComponent<SettingsScreen>() : null;
            if (_screen == null || _screen.Rows == null)
            {
                Debug.LogWarning("EVIDENCE settings-check: no Settings screen in the scene");
                yield break;
            }
            Debug.Log("EVIDENCE settings boot: file " + SettingsBoot.Store.Location + ", read from file " +
                      SettingsBoot.Store.LoadedFromFile + ", " + Values());

            if (_check == null)
            {
                for (int i = 0; i < _after; i++) yield return null;
                _root.Controller.Pause();
                _root.Pause.OpenScreen(PauseEntry.Settings);
                yield return null;
                for (int i = 0; i < _focusKeys; i++) yield return Tap(KeyCode.DownArrow);
                for (int i = 0; i < Mathf.Abs(_stepKeys); i++) yield return Tap(_stepKeys > 0 ? KeyCode.RightArrow : KeyCode.LeftArrow);
                yield return null;
                Debug.Log("EVIDENCE settings open: " + _root.Controller.State + ", open " + _screen.IsOpen + ", focus " +
                          _screen.FocusedRow + ", " + Values() + ", panel " + RectText(_screen.LastRect) + " on " +
                          Screen.width + "x" + Screen.height + ", inside " + Inside(_screen.LastRect) + ", row " +
                          Px(_screen.LastLayout.RowPx) + " px, fit " + Px(_screen.LastLayout.Fit) + ", smallest text " +
                          _screen.LastLayout.SmallestFontPx + " px, AO locked " + _screen.Rows.AmbientOcclusionLocked);
                yield break;
            }

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _keyboard.MakeCurrent();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            _root.Controller.Pause();
            yield return null;
            switch (_check)
            {
                case "keys": yield return KeysCheck(); break;
                case "locked": yield return LockedCheck(); break;
                case "set": yield return SetCheck(); break;
                default: Fail("unknown check '" + _check + "'"); break;
            }
            Debug.Log("EVIDENCE settings-check " + _check + ": result " + (_failures == 0 ? "PASS" : _failures + " FAIL"));
            InputSystem.RemoveDevice(_keyboard);
            Application.Quit();
        }

        // ---- AC-1, AC-4, AC-6: every row by keyboard, Restore defaults, Back, S and Esc ----------------------------

        private IEnumerator KeysCheck()
        {
            SettingsStore store = SettingsBoot.Store;
            SettingsDefaults d = store.Defaults;
            store.MarkHintSeen("settings-check");

            // Open with S on Pause: drawn the frame the key is read.
            int key = Time.frameCount;
            yield return Press(Key.S);
            Expect("S on Pause", "Settings open over Pause", Open(), _screen.IsOpen && _root.Controller.State == FrontEndState.Paused);
            yield return Timing("Settings opens", key, () => _screen.DrawnFrame, _screen.OpenedFrame);

            yield return Tap(KeyCode.DownArrow);
            Expect("Down", "focus UiScale", "focus " + _screen.FocusedRow, _screen.FocusedRow == SettingsRow.UiScale);
            int top = d.UiScaleChoices[d.UiScaleChoices.Count - 1];
            yield return Tap(KeyCode.RightArrow);
            yield return Tap(KeyCode.RightArrow);
            yield return null;
            Expect("Right x2 on UI scale", "UI scale " + top + " %, ClayUi scale " + top / 100f + ", modal on screen",
                "UI scale " + store.UiScale + " %, ClayUi scale " + Px(ClayUi.UserScale) + ", panel " +
                RectText(_screen.LastRect) + " inside " + Inside(_screen.LastRect) + ", smallest text " +
                _screen.LastLayout.SmallestFontPx + " px",
                store.UiScale == top && Mathf.Approximately(ClayUi.UserScale, top / 100f) && Inside(_screen.LastRect) &&
                _screen.LastLayout.SmallestFontPx >= ClayUi.Tuning.MinFontPx);
            yield return Tap(KeyCode.LeftArrow);
            yield return Tap(KeyCode.LeftArrow);
            Expect("Left x2 on UI scale", "UI scale " + d.UiScaleChoices[0] + " %", "UI scale " + store.UiScale + " %",
                store.UiScale == d.UiScaleChoices[0]);

            StateLightingController lighting = FindFirstObjectByType<StateLightingController>();
            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.LeftArrow);
            Expect("Left on AO", "Soft, applied Soft", "AO " + store.AmbientOcclusion + ", applied " + Applied(lighting),
                store.AmbientOcclusion == AmbientOcclusionStrength.Soft &&
                (lighting == null || lighting.AmbientOcclusion == AmbientOcclusionStrength.Soft));
            yield return Tap(KeyCode.LeftArrow);
            yield return Tap(KeyCode.LeftArrow);
            Expect("Left x2 more on AO", "Off (held at the bottom)", "AO " + store.AmbientOcclusion + ", applied " +
                Applied(lighting), store.AmbientOcclusion == AmbientOcclusionStrength.Off);
            yield return Tap(KeyCode.RightArrow);
            yield return Tap(KeyCode.RightArrow);
            Expect("Right x2 on AO", "Full", "AO " + store.AmbientOcclusion + ", applied " + Applied(lighting),
                store.AmbientOcclusion == AmbientOcclusionStrength.Full);

            yield return Tap(KeyCode.DownArrow);
            int orbit = store.OrbitSpeed;
            yield return Tap(KeyCode.RightArrow);
            yield return Tap(KeyCode.RightArrow, true);
            int orbitWant = Mathf.Min(d.CameraSpeedMax, orbit + SettingsRows.SpeedStep * (1 + ClayUi.Tuning.ShiftSteps));
            Expect("Right, Shift+Right on orbit speed", orbitWant + " %", store.OrbitSpeed + " %", store.OrbitSpeed == orbitWant);

            yield return Tap(KeyCode.DownArrow);
            int zoom = store.ZoomSpeed;
            yield return Tap(KeyCode.LeftArrow);
            Expect("Left on zoom speed", (zoom - SettingsRows.SpeedStep) + " %", store.ZoomSpeed + " %",
                store.ZoomSpeed == zoom - SettingsRows.SpeedStep);

            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.Return);
            Expect("Enter on reduce motion", "on, ClayUi reduce motion on", "reduce motion " + store.ReduceMotion +
                ", ClayUi " + ClayUi.ReduceMotion, store.ReduceMotion && ClayUi.ReduceMotion);

            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.Return);
            Expect("Enter on hints", "off", "hints " + store.Hints, !store.Hints);

            yield return Tap(KeyCode.DownArrow);
            Expect("Down", "focus ShowAgain", "focus " + _screen.FocusedRow, _screen.FocusedRow == SettingsRow.ShowAgain);
            yield return Tap(KeyCode.Return);
            Expect("Enter on Show again", "seen flags cleared, hints on", "seen " + store.SeenHints.Count + ", hints " +
                store.Hints, store.SeenHints.Count == 0 && store.Hints);

            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.Return);
            bool defaults = store.UiScale == d.UiScale && store.AmbientOcclusion == d.AmbientOcclusion &&
                            store.OrbitSpeed == d.OrbitSpeed && store.ZoomSpeed == d.ZoomSpeed &&
                            store.ReduceMotion == d.ReduceMotion && store.Hints == d.Hints;
            Expect("Enter on Restore defaults", "the data-file values, AO Full", Values(),
                defaults && store.AmbientOcclusion == AmbientOcclusionStrength.Full);

            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.Return);
            Expect("Enter on Back", "closed, Pause shows again", Open(), !_screen.IsOpen && _root.Controller.State == FrontEndState.Paused);

            yield return Press(Key.S);
            yield return Tap(KeyCode.Tab, true);
            Expect("S, Shift+Tab", "open, focus wraps to Back", Open() + ", focus " + _screen.FocusedRow,
                _screen.IsOpen && _screen.FocusedRow == SettingsRow.Back);
            for (int i = 0; i < TimingWindow; i++) yield return null;
            key = Time.frameCount;
            yield return Press(Key.Escape);
            Expect("Esc", "closed, still Paused", Open() + ", last Esc " + _root.LastEsc,
                !_screen.IsOpen && _root.Controller.State == FrontEndState.Paused);
            yield return Timing("Settings closes", key, () => _screen.ClosedFrame, _screen.ClosedFrame);
            yield return Press(Key.Escape);
            Expect("Esc again", "Playing", _root.Controller.State.ToString(), _root.Controller.IsPlaying);
        }

        // ---- AC-3: the AO row under Constrained quality ---------------------------------------------------------

        private IEnumerator LockedCheck()
        {
            SettingsStore store = SettingsBoot.Store;
            AmbientOcclusionStrength before = store.AmbientOcclusion;
            _root.Pause.OpenScreen(PauseEntry.Settings);
            yield return null;
            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.DownArrow);
            Expect("Down from UI scale", "focus OrbitSpeed (AO skipped)", "focus " + _screen.FocusedRow + ", AO text \"" +
                _screen.Rows.Text(SettingsRow.AmbientOcclusion) + "\"",
                _screen.FocusedRow == SettingsRow.OrbitSpeed &&
                _screen.Rows.Text(SettingsRow.AmbientOcclusion) == SettingsStrings.AmbientOcclusionLocked);
            _screen.Rows.Step(SettingsRow.AmbientOcclusion, -1);
            Expect("Step the locked row", "AO unchanged (" + before + ")", "AO " + store.AmbientOcclusion,
                store.AmbientOcclusion == before);
        }

        // ---- AC-1: values survive a restart (this run sets them; the next launch reads them) ----------------------

        private IEnumerator SetCheck()
        {
            SettingsStore store = SettingsBoot.Store;
            _root.Pause.OpenScreen(PauseEntry.Settings);
            yield return null;
            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.RightArrow); // UI scale up one
            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.LeftArrow);  // AO Soft
            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.RightArrow, true); // orbit +50
            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.Return);     // reduce motion on
            Expect("set", "four rows changed and written", Values() + ", file " + store.Location,
                store.UiScale != store.Defaults.UiScale && store.AmbientOcclusion == AmbientOcclusionStrength.Soft &&
                store.OrbitSpeed != store.Defaults.OrbitSpeed && store.ReduceMotion);
        }

        // ---- Helpers ------------------------------------------------------------------------------------------

        private IEnumerator Tap(KeyCode key, bool shift = false)
        {
            if (!_screen.IsOpen)
            {
                Fail("key " + key + " sent while Settings is closed");
                yield break;
            }
            _screen.SendKey(key, shift);
            for (int i = 0; i < KeyTimeoutFrames && _screen.KeysPending; i++) yield return null;
            yield return null;
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private IEnumerator Timing(string what, int keyFrame, Func<int> drawnFrame, int actedFrame)
        {
            for (int i = 0; i < TimingWindow; i++) yield return null;
            float longest = 0f;
            int longestAt = -1;
            for (int i = 0; i < _frameNumbers.Count; i++)
            {
                if (_frameNumbers[i] < keyFrame || _frameNumbers[i] > keyFrame + TimingWindow) continue;
                if (_frameTimes[i] <= longest) continue;
                longest = _frameTimes[i];
                longestAt = _frameNumbers[i];
            }
            var baseline = new List<float>();
            for (int i = 0; i < _frameNumbers.Count; i++)
                if (_frameNumbers[i] < keyFrame && _frameNumbers[i] >= keyFrame - BaselineFrames) baseline.Add(_frameTimes[i]);
            baseline.Sort();
            float median = baseline.Count > 0 ? baseline[baseline.Count / 2] : 0f;
            float baselineLongest = baseline.Count > 0 ? baseline[baseline.Count - 1] : 0f;
            Debug.Log("EVIDENCE settings-check timing " + what + ": key pressed in frame " + (keyFrame + 1) +
                      ", acted in frame " + actedFrame + ", drawn in frame " + drawnFrame() + ", first draw CPU " +
                      _screen.FirstDrawMs.ToString("0.00", CultureInfo.InvariantCulture) + " ms, longest frame " +
                      Ms(longest) + " ms (frame " + longestAt + ") of " + (TimingWindow + 1) + " from the key; baseline " +
                      baseline.Count + " frames before: median " + Ms(median) + " ms, longest " + Ms(baselineLongest) + " ms");
        }

        private string Values()
        {
            SettingsStore s = SettingsBoot.Store;
            return "UI scale " + s.UiScale + " %, AO " + s.AmbientOcclusion + ", orbit " + s.OrbitSpeed + " %, zoom " +
                   s.ZoomSpeed + " %, reduce motion " + s.ReduceMotion + ", hints " + s.Hints + ", seen hints " +
                   s.SeenHints.Count;
        }

        private string Open() => (_screen.IsOpen ? "open" : "closed") + ", " + _root.Controller.State;

        private static string Applied(StateLightingController lighting) =>
            lighting != null ? lighting.AmbientOcclusion.ToString() : "no lighting controller";

        private static bool Inside(Rect rect) =>
            rect.width > 0f && rect.xMin >= 0f && rect.yMin >= 0f && rect.xMax <= Screen.width && rect.yMax <= Screen.height;

        private static string RectText(Rect r) =>
            Px(r.x) + "," + Px(r.y) + " " + Px(r.width) + "x" + Px(r.height);

        private static string Px(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Ms(float seconds) => (seconds * 1000f).ToString("0.0", CultureInfo.InvariantCulture);

        private void Expect(string step, string expected, string got, bool pass)
        {
            if (!pass) _failures++;
            Debug.Log("EVIDENCE settings-check " + _check + " " + step + ": expected " + expected + ", got " + got + ": " +
                      (pass ? "PASS" : "FAIL"));
        }

        private void Fail(string why)
        {
            _failures++;
            Debug.Log("EVIDENCE settings-check " + _check + ": FAIL " + why);
        }
    }
}
