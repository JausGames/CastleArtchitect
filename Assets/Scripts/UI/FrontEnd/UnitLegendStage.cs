using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Launch arguments for the unit legend's run-and-observe evidence (story 066), never the real desktop:
    /// <list type="bullet">
    /// <item><c>--front-end units [&lt;id&gt;]</c> opens the legend after <c>--front-end-after</c> frames (default 60), on that
    /// unit if given, and logs an <c>EVIDENCE unit-legend open</c> line (rows, focus, scroll, rects). Story 060's stage sees
    /// the same <c>--front-end</c> and opens Pause underneath, so the legend opens from Pause. With
    /// <c>--ui-gallery-scale 150</c> for 150 %.</item>
    /// <item><c>--unit-legend-check keys</c> drives a virtual Input System keyboard: U in play, U and Esc over Pause, a unit
    /// icon's open, every row reached by keyboard and kept inside the list (AC-2, AC-6), and the open's frame timing (AC-8).</item>
    /// <item><c>--unit-legend-check freeze</c>, with <c>--siege-phase test</c>: U freezes the attack and closing resumes it
    /// with the same units, using story 060's <see cref="FrontEndCheckStage.Snapshot"/> (AC-5, AC-8).</item>
    /// </list>
    /// Checks log <c>EVIDENCE unit-legend-check</c> lines and quit.
    /// </summary>
    public sealed class UnitLegendStage : MonoBehaviour
    {
        private const string OpenArgument = "--front-end";
        private const string AfterArgument = "--front-end-after";
        private const string CheckArgument = "--unit-legend-check";
        private const string ScaleArgument = "--ui-gallery-scale";
        private const int DefaultAfter = 60;
        private const int SettleFrames = 30;
        private const int FrozenFrames = 120;
        private const int ResumedFrames = 60;
        private const int TimingWindow = 10;
        private const int BaselineFrames = 30;
        private const int WaitForUnitsFrames = 900;
        private const float SlideSettleSeconds = 0.5f;

        private string _unit;
        private bool _open;
        private string _check;
        private int _after = DefaultAfter;
        private FrontEndRoot _root;
        private UnitLegend _legend;
        private Keyboard _keyboard;
        private int _failures;
        private readonly List<float> _frameTimes = new List<float>();
        private readonly List<int> _frameNumbers = new List<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool open = false;
            string unit = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != OpenArgument || args[i + 1] != "units") continue;
                open = true;
                if (i + 2 < args.Length && !args[i + 2].StartsWith("--", StringComparison.Ordinal)) unit = args[i + 2];
            }
            string check = Arg(args, CheckArgument);
            if (!open && check == null) return;
            if (int.TryParse(Arg(args, ScaleArgument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent))
                ClayUi.UserScale = percent / 100f;
            Application.runInBackground = true;
            var stage = new GameObject(nameof(UnitLegendStage)).AddComponent<UnitLegendStage>();
            stage._open = open;
            stage._unit = unit;
            stage._check = check;
            if (int.TryParse(Arg(args, AfterArgument), out int after)) stage._after = after;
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
            yield return null; // UnitLegend attaches and starts in the scene's first frame
            _root = FindFirstObjectByType<FrontEndRoot>();
            _legend = _root != null ? _root.GetComponent<UnitLegend>() : null;
            if (_legend == null)
            {
                Debug.LogWarning("EVIDENCE unit-legend: no FrontEndRoot with a UnitLegend in the scene");
                yield break;
            }
            if (_open)
            {
                // Two frames after story 060's stage pauses at the same count, so the legend opens over Pause.
                for (int i = 0; i < _after + 2; i++) yield return null;
                _legend.Open(_unit);
                yield return new WaitForSecondsRealtime(SlideSettleSeconds); // the 200 ms slide-in has ended
                Debug.Log("EVIDENCE unit-legend open" + (_unit != null ? " " + _unit : "") + ": " + Describe());
                yield break;
            }

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _keyboard.MakeCurrent();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            switch (_check)
            {
                case "keys": yield return KeysCheck(); break;
                case "freeze": yield return FreezeCheck(); break;
                default: Fail("unknown check '" + _check + "'"); break;
            }
            Debug.Log("EVIDENCE unit-legend-check " + _check + ": result " + (_failures == 0 ? "PASS" : _failures + " FAIL"));
            InputSystem.RemoveDevice(_keyboard);
            Application.Quit();
        }

        // ---- AC-2, AC-6, AC-8: every way in and out, by keyboard -------------------------------------------------

        private IEnumerator KeysCheck()
        {
            FrontEndController controller = _root.Controller;
            int key = Time.frameCount;
            yield return Press(Key.U);
            yield return Timing("U opens the legend in play", key);
            Expect("U in play", "open from Play, Paused", State(), _legend.IsOpen && _legend.Opener == UnitLegendOpener.Play &&
                controller.State == FrontEndState.Paused);
            Expect("all seven listed", UnitRoster.TypeNames.Length + " rows", (_legend.Rows?.Count ?? 0) + " rows",
                _legend.Rows != null && _legend.Rows.Count == UnitRoster.TypeNames.Length);
            _legend.MoveFocus(3);
            yield return null;
            Expect("Down x3", "row 2 focused", "focus " + _legend.FocusedIndex, _legend.FocusedIndex == 2);
            key = Time.frameCount;
            yield return Press(Key.U);
            yield return Timing("U closes the legend in play", key);
            Expect("U closes to play", "closed, Playing", State(), !_legend.IsOpen && controller.IsPlaying);

            yield return Press(Key.Escape);
            Expect("Esc opens Pause", "Paused", controller.State.ToString(), controller.State == FrontEndState.Paused);
            Expect("Units on Pause", "Units button shows", string.Join(", ", _root.Pause.Entries(_root.DuringAttack)),
                _root.Pause.Entries(_root.DuringAttack).Contains(PauseEntry.Units));
            yield return Press(Key.U);
            Expect("U on Pause", "open from Pause (not closed by the same press)", State(),
                _legend.IsOpen && _legend.Opener == UnitLegendOpener.Pause);
            yield return Press(Key.Escape);
            Expect("Esc closes to Pause", "closed, Paused", State(), !_legend.IsOpen && controller.State == FrontEndState.Paused);
            yield return Press(Key.U);
            yield return Press(Key.U);
            Expect("U, U on Pause", "closed, Paused", State(), !_legend.IsOpen && controller.State == FrontEndState.Paused);
            yield return Press(Key.Escape);
            Expect("Esc resumes", "Playing", controller.State.ToString(), controller.IsPlaying);

            // A unit icon (084, 078, 064) opens on its unit; the last row is the one that needs a scroll.
            string last = UnitRoster.TypeNames[UnitRoster.TypeNames.Length - 1];
            _legend.Open(last);
            yield return new WaitForSecondsRealtime(SlideSettleSeconds);
            int lastIndex = _legend.Rows.Count - 1;
            Expect("opened on " + last, "row " + lastIndex + " focused and inside the list",
                "focus " + _legend.FocusedIndex + ", " + Inside(lastIndex), _legend.FocusedIndex == lastIndex && InsideList(lastIndex));
            Expect("panel on screen", "inside the screen", Rect(_legend.LastRect), OnScreen(_legend.LastRect));
            Debug.Log("EVIDENCE unit-legend-check keys: " + Describe());

            // Up through every row, then Down through every row: each focused row stays inside the list.
            bool allInside = true;
            var walk = new StringBuilder();
            for (int step = 0; step < 2 * _legend.Rows.Count; step++)
            {
                _legend.MoveFocus(step < _legend.Rows.Count ? -1 : 1);
                yield return null;
                int focus = _legend.FocusedIndex;
                bool inside = focus == _legend.Rows.Count || InsideList(focus); // Back is outside the list
                allInside &= inside;
                walk.Append(focus).Append(inside ? "" : "!").Append(' ');
            }
            Expect("keyboard walk scrolls", "every focused row inside the list (max scroll " +
                _legend.MaxScroll.ToString("F0", CultureInfo.InvariantCulture) + " px)", walk.ToString().Trim(), allInside);
            _legend.Close();
            yield return null;
            Expect("close to play", "closed, Playing", State(), !_legend.IsOpen && controller.IsPlaying);
        }

        // ---- AC-5, AC-8: U freezes an attack and closing resumes it with the same units -----------------------------

        private IEnumerator FreezeCheck()
        {
            SiegeDirector director = _root.Director;
            for (int i = 0; i < WaitForUnitsFrames && director.Spawner.Alive.Count < 2; i++) yield return null;
            if (director.Phases.Current != GamePhase.Test || director.Spawner.Alive.Count == 0)
            {
                Fail("no attack with units to freeze (phase " + director.Phases.Current + ")");
                yield break;
            }
            var before = FrontEndCheckStage.Snapshot.Take(director);
            int key = Time.frameCount;
            yield return Press(Key.U);
            yield return Timing("U opens the legend during an attack", key);
            var paused = FrontEndCheckStage.Snapshot.Take(director);
            Expect("U during an attack", "open from Play, Paused, time scale 0", State(),
                _legend.IsOpen && _legend.Opener == UnitLegendOpener.Play && _root.Controller.State == FrontEndState.Paused &&
                Time.timeScale == 0f && _root.Frozen);
            for (int i = 0; i < FrozenFrames; i++) yield return null;
            var frozen = FrontEndCheckStage.Snapshot.Take(director);
            Debug.Log("EVIDENCE unit-legend-check freeze: before  " + before);
            Debug.Log("EVIDENCE unit-legend-check freeze: opened  " + paused);
            Debug.Log("EVIDENCE unit-legend-check freeze: +" + FrozenFrames + " frames " + frozen);
            Expect("frozen " + FrozenFrames + " frames", "no unit moved, nothing changed", frozen.Differences(paused),
                frozen.Differences(paused) == "none");
            key = Time.frameCount;
            // Taken in the frame U closes: that frame's delta time was fixed while still frozen, so nothing has moved yet.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.U));
            yield return null;
            var resumed = FrontEndCheckStage.Snapshot.Take(director);
            bool playing = _root.Controller.IsPlaying && !_legend.IsOpen && Time.timeScale > 0f;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return Timing("U closes the legend during an attack", key);
            Debug.Log("EVIDENCE unit-legend-check freeze: closed  " + resumed);
            Expect("U closes and resumes", "Playing, same units and health (none lost or doubled)",
                (playing ? "Playing" : "not playing") + ", " + resumed.Differences(paused), playing && resumed.SameUnits(paused));
            for (int i = 0; i < ResumedFrames; i++) yield return null;
            var later = FrontEndCheckStage.Snapshot.Take(director);
            Debug.Log("EVIDENCE unit-legend-check freeze: +" + ResumedFrames + " frames after closing " + later);
            Expect("the attack goes on", "units moved", later.Differences(resumed), later.Differences(resumed) != "none");
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        // AC-8: drawn on the frame after the key, and no frame from the key on is longer than 16.6 ms.
        private IEnumerator Timing(string what, int keyFrame)
        {
            for (int i = 0; i < TimingWindow; i++) yield return null;
            float longest = 0f;
            int longestAt = -1;
            var baseline = new List<float>();
            for (int i = 0; i < _frameNumbers.Count; i++)
            {
                int frame = _frameNumbers[i];
                if (frame < keyFrame && frame >= keyFrame - BaselineFrames) baseline.Add(_frameTimes[i]);
                if (frame < keyFrame || frame > keyFrame + TimingWindow || _frameTimes[i] <= longest) continue;
                longest = _frameTimes[i];
                longestAt = frame;
            }
            baseline.Sort();
            float median = baseline.Count > 0 ? baseline[baseline.Count / 2] : 0f;
            float baselineLongest = baseline.Count > 0 ? baseline[baseline.Count - 1] : 0f;
            Debug.Log("EVIDENCE unit-legend-check timing " + what + ": key pressed in frame " + (keyFrame + 1) +
                      ", legend opened in frame " + _legend.OpenedFrame + ", drawn in frame " + _legend.DrawnFrame +
                      ", longest frame " + Ms(longest) + " ms (frame " + longestAt + ") of " + (TimingWindow + 1) +
                      " from the key; baseline " + baseline.Count + " frames before: median " + Ms(median) + " ms, longest " +
                      Ms(baselineLongest) + " ms; legend's own CPU on its first drawn frame " +
                      _legend.FirstDrawMs.ToString("F2", CultureInfo.InvariantCulture) + " ms, front end's transition " +
                      _root.LastTransitionMs.ToString("F2", CultureInfo.InvariantCulture) + " ms");
        }

        private string Describe()
        {
            var text = new StringBuilder();
            text.Append(State()).Append(", phase ").Append(_root.Director.Phases.Current).Append(", scale ")
                .Append(ClayUi.UserScale.ToString(CultureInfo.InvariantCulture)).Append(", screen ").Append(Screen.width)
                .Append('x').Append(Screen.height).Append(", panel ").Append(Rect(_legend.LastRect))
                .Append(OnScreen(_legend.LastRect) ? " on screen" : " OFF SCREEN").Append(", list ").Append(Rect(_legend.ListRect))
                .Append(", scroll ").Append(_legend.Scroll.ToString("F0", CultureInfo.InvariantCulture)).Append(" of ")
                .Append(_legend.MaxScroll.ToString("F0", CultureInfo.InvariantCulture)).Append(", focus ")
                .Append(_legend.FocusedIndex).Append("; rows:");
            if (_legend.Rows == null) return text.Append(" none (roster not loaded)").ToString();
            for (int i = 0; i < _legend.Rows.Count; i++)
            {
                UnitLegendRow row = _legend.Rows[i];
                text.Append(" [").Append(i).Append(' ').Append(row.Id).Append(" \"").Append(row.Name).Append("\" ").Append(row.Letter)
                    .Append(" #").Append(ColorUtility.ToHtmlStringRGB(row.Tint)).Append(" ink ")
                    .Append(ClayUi.ContrastRatio(ClayUi.LetterInk(row.Tint), row.Tint).ToString("F2", CultureInfo.InvariantCulture))
                    .Append(" speed ").Append(row.SpeedPips).Append(" health ").Append(row.HealthPips).Append(" attacks \"")
                    .Append(row.Attacks).Append("\"").Append(row.HasEntry ? "" : " NO ENTRY").Append(' ').Append(Inside(i)).Append(']');
            }
            return text.ToString();
        }

        private string State() => (_legend.IsOpen ? "open from " + _legend.Opener : "closed") + ", " + _root.Controller.State +
                                  ", time scale " + Time.timeScale.ToString(CultureInfo.InvariantCulture);

        private bool InsideList(int row)
        {
            Rect r = _legend.RowRect(row), list = _legend.ListRect;
            return r.height > 0f && r.yMin >= list.yMin - 0.5f && r.yMax <= list.yMax + 0.5f;
        }

        private string Inside(int row) => InsideList(row) ? "in view" : "scrolled out";

        private static bool OnScreen(Rect r) => r.xMin >= 0f && r.yMin >= 0f && r.xMax <= Screen.width && r.yMax <= Screen.height;

        private static string Rect(Rect r) => string.Format(CultureInfo.InvariantCulture, "({0:F0},{1:F0} {2:F0}x{3:F0})", r.x, r.y,
            r.width, r.height);

        private static string Ms(float seconds) => (seconds * 1000f).ToString("F1", CultureInfo.InvariantCulture);

        private void Expect(string step, string expected, string got, bool pass)
        {
            if (!pass) _failures++;
            Debug.Log("EVIDENCE unit-legend-check " + _check + " " + step + ": expected " + expected + ", got " + got + ": " +
                      (pass ? "PASS" : "FAIL"));
        }

        private void Fail(string why)
        {
            _failures++;
            Debug.Log("EVIDENCE unit-legend-check " + _check + ": FAIL " + why);
        }
    }
}
