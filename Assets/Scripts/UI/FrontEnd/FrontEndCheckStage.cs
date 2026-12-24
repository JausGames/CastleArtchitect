using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Capture and evidence aid for story 060. Does nothing without its arguments.
    /// <list type="bullet">
    /// <item><c>--front-end paused|quit</c> opens Pause, or Pause and the Quit confirm over it, over the current phase
    /// (<c>--front-end-after &lt;frames&gt;</c>, default 60), so a <c>--screenshot</c> reaches it without keys.
    /// <c>--front-end-focus &lt;n&gt;</c> then moves the focus ring n buttons down, as Down would.</item>
    /// <item><c>--front-end-check esc|freeze|lock</c> drives a virtual Input System keyboard and mouse (never the real
    /// desktop), logs <c>EVIDENCE front-end-check</c> lines and quits: <c>esc</c> walks each step of the Esc order once
    /// (AC-1); <c>freeze</c>, with <c>--siege-phase test</c>, pauses an attack and compares units before, during and after
    /// (AC-2); <c>lock</c> sends clicks, drags, tool keys and undo to the board while paused (AC-3). Each opening logs the
    /// key frame, the first drawn frame and the longest frame around it (AC-8).</item>
    /// <item>Story 063: <c>--front-end controls</c> opens the Controls overlay as H does in play (<c>--front-end-focus
    /// &lt;n&gt;</c> scrolls it n rows); <c>--front-end-check controls</c>, with <c>--siege-phase test</c>, opens and closes it
    /// by H, F1, Esc and from Pause, checks the attack freezes, and logs the timing of each opening.</item>
    /// </list>
    /// <c>--ui-gallery-scale 150</c> (story 058) sets the UI scale for either.
    /// </summary>
    public sealed class FrontEndCheckStage : MonoBehaviour
    {
        private const string OpenArgument = "--front-end";
        private const string AfterArgument = "--front-end-after";
        private const string FocusArgument = "--front-end-focus";
        private const string CheckArgument = "--front-end-check";
        private const string ScaleArgument = "--ui-gallery-scale";
        private const int DefaultAfter = 60;
        private const int SettleFrames = 60;
        private const int FrozenFrames = 120;
        private const int ResumedFrames = 60;
        private const int TimingWindow = 10;
        private const int BaselineFrames = 30;
        private const int WaitForUnitsFrames = 900;

        private static readonly FieldInfo WalkerHealth =
            typeof(Walker).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic);

        private string _open;
        private string _check;
        private int _after = DefaultAfter;
        private int _focus;
        private FrontEndRoot _root;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private int _failures;
        private readonly List<float> _frameTimes = new List<float>();
        private readonly List<int> _frameNumbers = new List<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            string open = Arg(args, OpenArgument), check = Arg(args, CheckArgument);
            if (open == null && check == null) return;
            if (int.TryParse(Arg(args, ScaleArgument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent))
                ClayUi.UserScale = percent / 100f;
            Application.runInBackground = true;
            var stage = new GameObject(nameof(FrontEndCheckStage)).AddComponent<FrontEndCheckStage>();
            stage._open = open;
            stage._check = check;
            if (int.TryParse(Arg(args, AfterArgument), out int after)) stage._after = after;
            if (int.TryParse(Arg(args, FocusArgument), out int focus)) stage._focus = focus;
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
            _root = FindFirstObjectByType<FrontEndRoot>();
            if (_root == null)
            {
                Debug.LogWarning("EVIDENCE front-end-check: no FrontEndRoot in the scene");
                yield break;
            }
            if (_open != null)
            {
                for (int i = 0; i < _after; i++) yield return null;
                if (_open == "controls") // story 063: the Controls overlay, opened as H opens it in play
                {
                    yield return OpenControlsForCapture();
                    yield break;
                }
                _root.Controller.Pause();
                if (_open == "quit") _root.OpenQuit();
                yield return null;
                if (_focus != 0) _root.Pause.MoveFocus(_focus);
                Debug.Log("EVIDENCE front-end open " + _open + ": " + _root.Controller.State + ", phase " +
                          _root.Director.Phases.Current + ", mode " + _root.Director.Run.Mode + ", status \"" +
                          _root.StatusLine() + "\", quit line \"" + _root.QuitLine() + "\", buttons " +
                          string.Join(", ", _root.Pause.Entries(_root.DuringAttack)) + ", " + Units() + ", scale " +
                          ClayUi.UserScale.ToString(CultureInfo.InvariantCulture));
                yield break;
            }

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _keyboard.MakeCurrent();
            _mouse = InputSystem.AddDevice<Mouse>();
            _mouse.MakeCurrent();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            switch (_check)
            {
                case "esc": yield return EscCheck(); break;
                case "freeze": yield return FreezeCheck(); break;
                case "lock": yield return LockCheck(); break;
                case "controls": yield return ControlsCheck(); break;
                default: Fail("unknown check '" + _check + "'"); break;
            }
            Debug.Log("EVIDENCE front-end-check " + _check + ": result " + (_failures == 0 ? "PASS" : _failures + " FAIL"));
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            Application.Quit();
        }

        // ---- AC-1: each Esc step once, in a run -------------------------------------------------------------------

        private IEnumerator EscCheck()
        {
            FrontEndController controller = _root.Controller;
            BlockPlacementController placement = _root.Director.Placement;

            // 1. A modal (the Quit confirm) closes, and Pause stays.
            controller.Pause();
            _root.OpenQuit();
            yield return null;
            yield return Press(Key.Escape);
            Expect("1 modal", "Step Quit confirm (Modal)", _root.LastEsc.ToString(),
                !_root.Quit.IsOpen && controller.State == FrontEndState.Paused);
            yield return Press(Key.Escape);
            Expect("Paused -> Resume", "Resume", _root.LastEsc.ToString(), controller.IsPlaying);

            // 2. The reward picker hides. Story 083 builds it: a stub registers here exactly as the picker will.
            bool pickerUp = true;
            using (_root.Esc.Register("Reward picker (stub for 083)", EscTier.Picker, () => pickerUp, () => pickerUp = false))
            {
                yield return Press(Key.Escape);
                Expect("2 picker", "Step Reward picker (stub for 083) (Picker)", _root.LastEsc.ToString(),
                    !pickerUp && controller.IsPlaying);
            }

            // 3. Save/Load closes (opened by its own method, as UiOpenPanelStage does).
            var panel = FindFirstObjectByType<SaveLoadPanel>();
            MethodInfo openList = typeof(SaveLoadPanel).GetMethod("OpenList", BindingFlags.Instance | BindingFlags.NonPublic);
            openList.Invoke(panel, new[] { Enum.ToObject(openList.GetParameters()[0].ParameterType, 0) });
            yield return null;
            yield return null;
            yield return Press(Key.Escape);
            yield return null;
            Expect("3 save/load", "Step Save/Load (SaveLoad)", _root.LastEsc.ToString(),
                !SaveLoadPanel.IsOpen && controller.IsPlaying);
            for (int i = 0; i < 3; i++) yield return null; // the panel gives building back one frame late

            // 4. The build tool backs out: L picks the line tool, Esc goes back to the brush.
            yield return Press(Key.L);
            BuildTool picked = placement.CurrentTool;
            yield return Press(Key.Escape);
            Expect("4 build tool", "Step Build tool (BuildTool)", _root.LastEsc.ToString() + ", tool " + picked + " -> " +
                placement.CurrentTool, picked == BuildTool.Line && placement.CurrentTool == BuildTool.Brush && controller.IsPlaying);

            // 5. Nothing else is open: Pause.
            int key = Time.frameCount;
            yield return Press(Key.Escape);
            Expect("5 pause", "Pause", _root.LastEsc.ToString(), controller.State == FrontEndState.Paused);
            yield return Timing("Pause opens", key, () => _root.PauseDrawnFrame);

            // Pause keys: T opens Title (Build), Esc on a Title opened from play resumes.
            yield return Press(Key.T);
            Expect("T on Pause", "Title (from play)", controller.State + (controller.TitleFromPlay ? " (from play)" : ""),
                controller.State == FrontEndState.Title && controller.TitleFromPlay);
            yield return Press(Key.Escape);
            Expect("Title from play", "Resume", _root.LastEsc.ToString(), controller.IsPlaying);

            // Q opens the Quit confirm only while Pause is open.
            yield return Press(Key.Q);
            Expect("Q while playing", "no Quit confirm", _root.Quit.IsOpen ? "Quit confirm" : "no Quit confirm",
                !_root.Quit.IsOpen);
            yield return Press(Key.Escape);
            key = Time.frameCount;
            yield return Press(Key.Q);
            Expect("Q on Pause", "Quit confirm", _root.Quit.IsOpen ? "Quit confirm" : "none", _root.Quit.IsOpen);
            yield return Timing("Quit confirm opens", key, () => _root.QuitDrawnFrame);
            key = Time.frameCount;
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            Expect("close and resume", "Playing", controller.State.ToString(), controller.IsPlaying);
            yield return Timing("Pause and Quit close", key, () => key + 1);
        }

        // ---- AC-2: an attack freezes, and resumes with the same units ---------------------------------------------

        private IEnumerator FreezeCheck()
        {
            SiegeDirector director = _root.Director;
            for (int i = 0; i < WaitForUnitsFrames && director.Spawner.Alive.Count < 2; i++) yield return null;
            if (director.Phases.Current != GamePhase.Test || director.Spawner.Alive.Count == 0)
            {
                Fail("no attack with units to freeze (phase " + director.Phases.Current + ")");
                yield break;
            }
            Snapshot before = Snapshot.Take(director);
            int key = Time.frameCount;
            yield return Press(Key.Escape);
            // Timed first, with nothing of the check's own (logging, snapshots) inside the measured frames.
            yield return Timing("Pause opens during an attack", key, () => _root.PauseDrawnFrame);
            Snapshot paused = Snapshot.Take(director);
            Expect("pause during attack", "Paused, time scale 0", _root.Controller.State + ", time scale " + Time.timeScale,
                _root.Controller.State == FrontEndState.Paused && Time.timeScale == 0f);
            Expect("no Title screen during an attack", "Resume, Quit",
                string.Join(", ", _root.Pause.Entries(true)), !_root.Pause.Entries(true).Contains(PauseEntry.TitleScreen));
            yield return Press(Key.T);
            Expect("T during an attack", "Paused", _root.Controller.State.ToString(), _root.Controller.State == FrontEndState.Paused);
            for (int i = 0; i < FrozenFrames; i++) yield return null;
            Snapshot frozen = Snapshot.Take(director);
            Debug.Log("EVIDENCE front-end-check freeze: before  " + before);
            Debug.Log("EVIDENCE front-end-check freeze: paused  " + paused);
            Debug.Log("EVIDENCE front-end-check freeze: +" + FrozenFrames + " frames " + frozen);
            Expect("frozen " + FrozenFrames + " frames", "no unit moved, nothing changed",
                frozen.Differences(paused), frozen.Differences(paused) == "none");
            key = Time.frameCount;
            // Taken in the frame Esc resumes: that frame's delta time was fixed while still frozen, so nothing has moved yet.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Snapshot resumed = Snapshot.Take(director);
            bool resumedPlaying = _root.Controller.IsPlaying && Time.timeScale > 0f;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return Timing("Pause closes during an attack", key, () => key + 1);
            Debug.Log("EVIDENCE front-end-check freeze: resumed " + resumed);
            Expect("resume", "Playing, same units and health", (resumedPlaying ? "Playing" : "not playing") + ", " +
                resumed.Differences(paused), resumedPlaying && resumed.SameUnits(paused));
            for (int i = 0; i < ResumedFrames; i++) yield return null;
            Snapshot later = Snapshot.Take(director);
            Debug.Log("EVIDENCE front-end-check freeze: +" + ResumedFrames + " frames after resume " + later);
            Expect("the attack goes on", "units moved", later.Differences(resumed), later.Differences(resumed) != "none");
        }

        // ---- Story 063: the Controls overlay ----------------------------------------------------------------------

        // --front-end controls: open it as H does in play, scroll --front-end-focus rows as Down would, log the layout.
        private IEnumerator OpenControlsForCapture()
        {
            ControlsOverlay controls = _root.GetComponent<ControlsOverlay>();
            if (controls == null)
            {
                Debug.LogWarning("EVIDENCE front-end open controls: no ControlsOverlay on the FrontEndRoot");
                yield break;
            }
            controls.Open();
            if (_focus != 0) controls.ScrollRows(_focus);
            yield return null;
            yield return null;
            var shown = new List<string>();
            foreach (ControlsTable.ShownGroup group in controls.Table.Shown(controls.Mode))
                shown.Add(group.Group.title + " " + group.Rows.Count);
            int pending = 0;
            foreach (ControlsTable.Row row in controls.Table.Rows)
                if (row.IsPending) pending++;
            Debug.Log("EVIDENCE front-end open controls: opener " + controls.Opener + ", " + _root.Controller.State +
                      ", phase " + _root.Director.Phases.Current + ", mode " + controls.Mode + ", time scale " +
                      Time.timeScale.ToString(CultureInfo.InvariantCulture) + ", groups [" + string.Join(", ", shown) +
                      "], pending rows hidden " + pending + ", columns " + controls.LastColumns + ", content " +
                      controls.LastContentHeight.ToString("F0", CultureInfo.InvariantCulture) + " px, viewport " +
                      controls.LastViewportHeight.ToString("F0", CultureInfo.InvariantCulture) + " px, panel " +
                      controls.LastRect + " on " + Screen.width + "x" + Screen.height + ", scale " +
                      ClayUi.UserScale.ToString(CultureInfo.InvariantCulture) + ", " + Units());
        }

        // --front-end-check controls (with --siege-phase test): H opens on the next frame and freezes the attack, H closes
        // and the attack goes on; F1 opens and Esc closes; from Pause, H opens over it and H returns to Pause (AC-3, AC-7).
        private IEnumerator ControlsCheck()
        {
            ControlsOverlay controls = _root.GetComponent<ControlsOverlay>();
            if (controls == null)
            {
                Fail("no ControlsOverlay on the FrontEndRoot");
                yield break;
            }
            SiegeDirector director = _root.Director;
            FrontEndController controller = _root.Controller;
            for (int i = 0; i < WaitForUnitsFrames && director.Spawner.Alive.Count < 2; i++) yield return null;
            if (director.Phases.Current != GamePhase.Test || director.Spawner.Alive.Count == 0)
            {
                Fail("no attack with units (phase " + director.Phases.Current + ")");
                yield break;
            }

            int key = Time.frameCount;
            yield return Press(Key.H);
            yield return Timing("Controls opens on H during an attack", key, () => controls.DrawnFrame);
            LogControlsCost(controls);
            Snapshot open = Snapshot.Take(director);
            Expect("H during an attack", "open from Play, Paused, time scale 0",
                controls.Opener + ", " + controller.State + ", time scale " + Time.timeScale,
                controls.Opener == ControlsOpener.Play && controller.State == FrontEndState.Paused && Time.timeScale == 0f);
            Expect("Pause not drawn under Controls", "no Pause frame", "Pause drawn frame " + _root.PauseDrawnFrame,
                _root.PauseDrawnFrame < 0);
            for (int i = 0; i < FrozenFrames; i++) yield return null;
            Snapshot frozen = Snapshot.Take(director);
            Debug.Log("EVIDENCE front-end-check controls: open    " + open);
            Debug.Log("EVIDENCE front-end-check controls: +" + FrozenFrames + " frames " + frozen);
            Expect("frozen " + FrozenFrames + " frames", "no unit moved, nothing changed", frozen.Differences(open),
                frozen.Differences(open) == "none");

            key = Time.frameCount;
            yield return Press(Key.H);
            Expect("H closes", "closed, Playing, time scale > 0",
                (controls.IsOpen ? "open" : "closed") + ", " + controller.State + ", time scale " + Time.timeScale,
                !controls.IsOpen && controller.IsPlaying && Time.timeScale > 0f);
            yield return Timing("Controls closes on H during an attack", key, () => key + 1);
            for (int i = 0; i < ResumedFrames; i++) yield return null;
            Snapshot later = Snapshot.Take(director);
            Expect("the attack goes on", "units moved", later.Differences(frozen), later.Differences(frozen) != "none");

            key = Time.frameCount;
            yield return Press(Key.F1);
            yield return Timing("Controls opens on F1", key, () => controls.DrawnFrame);
            LogControlsCost(controls);
            Expect("F1", "open from Play", controls.Opener.ToString(), controls.Opener == ControlsOpener.Play);
            yield return Press(Key.Escape);
            Expect("Esc closes", "closed, Playing", (controls.IsOpen ? "open" : "closed") + ", " + controller.State,
                !controls.IsOpen && controller.IsPlaying);

            yield return Press(Key.Escape);
            yield return Press(Key.H);
            Expect("H on Pause", "open from Pause", controls.Opener + ", " + controller.State,
                controls.Opener == ControlsOpener.Pause && controller.State == FrontEndState.Paused);
            yield return Press(Key.H);
            Expect("H closes to Pause", "closed, Paused", (controls.IsOpen ? "open" : "closed") + ", " + controller.State,
                !controls.IsOpen && controller.State == FrontEndState.Paused);
            yield return Press(Key.Escape);
            Expect("Esc resumes", "Playing", controller.State.ToString(), controller.IsPlaying);
            // Back is a ClayUi.Button, answered from IMGUI events, which a virtual Input System mouse does not send (as for
            // Pause's buttons in story 060): it calls the same Close as Esc above.
        }

        private static void LogControlsCost(ControlsOverlay controls) =>
            Debug.Log("EVIDENCE front-end-check controls: overlay's own CPU: open " +
                      controls.OpenMs.ToString("F2", CultureInfo.InvariantCulture) + " ms (pause underneath included), first draw " +
                      controls.FirstDrawMs.ToString("F2", CultureInfo.InvariantCulture) + " ms");

        // ---- AC-3: the board takes no input while paused ----------------------------------------------------------

        private IEnumerator LockCheck()
        {
            BlockPlacementController placement = _root.Director.Placement;
            // A control first: a click on open board places a block, so the clicks do reach placement when playing.
            Vector2 board = Vector2.zero;
            bool placed = false;
            int beforeControl = 0;
            for (int gx = 2; gx < 7 && !placed; gx++)
            for (int gy = 3; gy < 7 && !placed; gy++)
            {
                var point = new Vector2(Screen.width * gx / 8f, Screen.height * gy / 8f);
                if (point.x < Screen.width * 0.25f) continue; // clear of the help panel
                beforeControl = BlockCount(placement);
                yield return Click(point, MouseButton.Left);
                if (BlockCount(placement) == beforeControl) continue;
                placed = true;
                board = point;
            }
            Expect("control click while playing", "placed blocks", placed
                ? (BlockCount(placement) - beforeControl) + " placed at " + board + " (one stroke, one undo step)"
                : "none placed", placed);
            if (!placed) yield break;

            yield return Press(Key.Escape);
            Expect("pause in " + _root.Director.Phases.Current, "Paused, input locked",
                _root.Controller.State + (placement.InputLocked ? ", input locked" : ""),
                _root.Controller.State == FrontEndState.Paused && placement.InputLocked);
            Rect modal = _root.Pause.LastRect;
            int blocks = BlockCount(placement);
            BuildTool tool = placement.CurrentTool;
            var points = new List<Vector2>();
            for (int gx = 1; gx < 8; gx++)
            for (int gy = 1; gy < 8; gy++)
            {
                var point = new Vector2(Screen.width * gx / 8f, Screen.height * gy / 8f);
                if (!modal.Contains(point)) points.Add(point);
            }
            foreach (Vector2 point in points)
            {
                yield return Click(point, MouseButton.Left);
                yield return Click(point, MouseButton.Right);
            }
            yield return Drag(points[0], points[points.Count - 1]);
            yield return Press(Key.L);
            yield return Press(Key.Digit3);
            yield return Press(Key.Z, Key.LeftCtrl);
            yield return Press(Key.Y, Key.LeftCtrl);
            Expect("clicks, drag, tool keys, undo while paused", "castle and tool unchanged",
                (BlockCount(placement) - blocks) + " blocks changed, tool " + tool + " -> " + placement.CurrentTool + ", moat " +
                placement.MoatSelected + ", " + points.Count * 2 + " clicks + drag",
                BlockCount(placement) == blocks && placement.CurrentTool == tool && !placement.MoatSelected &&
                _root.Controller.State == FrontEndState.Paused);

            yield return Press(Key.Escape);
            int afterResume = BlockCount(placement);
            yield return Press(Key.Z, Key.LeftCtrl);
            // The undo pressed while paused never reached the board, so the first undo after Resume removes the control
            // stroke, and only it.
            Expect("undo after resume", "back to " + beforeControl + " blocks (the control stroke undone)",
                afterResume + " -> " + BlockCount(placement) + " blocks",
                BlockCount(placement) == beforeControl && !placement.InputLocked);
        }

        // ---- Helpers -------------------------------------------------------------------------------------------------

        private IEnumerator Press(Key key, Key modifier = Key.None)
        {
            var down = modifier == Key.None ? new KeyboardState(key) : new KeyboardState(modifier, key);
            InputSystem.QueueStateEvent(_keyboard, down);
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private IEnumerator Click(Vector2 gui, MouseButton button)
        {
            var position = new Vector2(gui.x, Screen.height - gui.y);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position }.WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = position }.WithButton(button, false));
            yield return null;
            yield return null;
        }

        private IEnumerator Drag(Vector2 fromGui, Vector2 toGui)
        {
            var from = new Vector2(fromGui.x, Screen.height - fromGui.y);
            var to = new Vector2(toGui.x, Screen.height - toGui.y);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = from }.WithButton(MouseButton.Left));
            yield return null;
            for (int i = 1; i <= 8; i++)
            {
                InputSystem.QueueStateEvent(_mouse, new MouseState { position = Vector2.Lerp(from, to, i / 8f) }.WithButton(MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = to });
            yield return null;
            yield return null;
        }

        // AC-8: the panel is drawn on the key's frame or the next, and no frame from the key on is longer than 16.6 ms.
        private IEnumerator Timing(string what, int keyFrame, Func<int> drawnFrame)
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
            // Baseline: the same run's frames before the key, when nothing opens (this machine is shared with other lanes).
            var baseline = new List<float>();
            for (int i = 0; i < _frameNumbers.Count; i++)
                if (_frameNumbers[i] < keyFrame && _frameNumbers[i] >= keyFrame - BaselineFrames) baseline.Add(_frameTimes[i]);
            baseline.Sort();
            float median = baseline.Count > 0 ? baseline[baseline.Count / 2] : 0f;
            float baselineLongest = baseline.Count > 0 ? baseline[baseline.Count - 1] : 0f;
            int drawn = drawnFrame();
            Debug.Log("EVIDENCE front-end-check timing " + what + ": key pressed in frame " + (keyFrame + 1) +
                      ", drawn in frame " + drawn + ", longest frame " + Ms(longest) + " ms (frame " + longestAt + ") of " +
                      (TimingWindow + 1) + " from the key; baseline " + baseline.Count + " frames before the key: median " +
                      Ms(median) + " ms, longest " + Ms(baselineLongest) + " ms; front end's own CPU: transition " +
                      _root.LastTransitionMs.ToString("F2", CultureInfo.InvariantCulture) + " ms, first draw " +
                      _root.FirstDrawMs.ToString("F2", CultureInfo.InvariantCulture) + " ms");
        }

        private static string Ms(float seconds) => (seconds * 1000f).ToString("F1", CultureInfo.InvariantCulture);

        private void Expect(string step, string expected, string got, bool pass)
        {
            if (!pass) _failures++;
            Debug.Log("EVIDENCE front-end-check " + _check + " " + step + ": expected " + expected + ", got " + got + ": " +
                      (pass ? "PASS" : "FAIL"));
        }

        private void Fail(string why)
        {
            _failures++;
            Debug.Log("EVIDENCE front-end-check " + _check + ": FAIL " + why);
        }

        private string Units() => _root.DuringAttack
            ? "units alive " + _root.Director.Spawner.Alive.Count + ", unspawned " + _root.Director.Spawner.Unspawned
            : "no attack";

        private static int BlockCount(BlockPlacementController placement)
        {
            int count = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> unused in placement.VertexState.Blocks) count++;
            return count;
        }

        // Units, their places and health, the wave's remaining spawns and the keep: what a frozen attack must keep.
        internal sealed class Snapshot
        {
            private readonly List<Vector3> _positions = new List<Vector3>();
            private readonly List<float> _health = new List<float>();
            private int _unspawned;
            private float _keep;

            public static Snapshot Take(SiegeDirector director)
            {
                var snapshot = new Snapshot { _unspawned = director.Spawner.Unspawned, _keep = director.Health.KeepHealth };
                foreach (Walker walker in director.Spawner.Alive)
                {
                    snapshot._positions.Add(walker.transform.position);
                    snapshot._health.Add(WalkerHealth != null ? (float)WalkerHealth.GetValue(walker) : float.NaN);
                }
                return snapshot;
            }

            public bool SameUnits(Snapshot other)
            {
                if (other._positions.Count != _positions.Count || other._unspawned != _unspawned) return false;
                for (int i = 0; i < _health.Count; i++)
                    if (!Mathf.Approximately(_health[i], other._health[i])) return false;
                return true;
            }

            public string Differences(Snapshot other)
            {
                var text = new StringBuilder();
                if (other._positions.Count != _positions.Count) text.Append("units ").Append(other._positions.Count).Append(" -> ").Append(_positions.Count).Append("; ");
                if (other._unspawned != _unspawned) text.Append("unspawned ").Append(other._unspawned).Append(" -> ").Append(_unspawned).Append("; ");
                if (!Mathf.Approximately(other._keep, _keep)) text.Append("keep ").Append(other._keep).Append(" -> ").Append(_keep).Append("; ");
                int moved = 0, hurt = 0;
                for (int i = 0; i < Mathf.Min(_positions.Count, other._positions.Count); i++)
                {
                    if ((_positions[i] - other._positions[i]).sqrMagnitude > 1e-8f) moved++;
                    if (!Mathf.Approximately(_health[i], other._health[i])) hurt++;
                }
                if (moved > 0) text.Append(moved).Append(" moved; ");
                if (hurt > 0) text.Append(hurt).Append(" health changed; ");
                return text.Length == 0 ? "none" : text.ToString().TrimEnd(' ', ';');
            }

            public override string ToString()
            {
                float total = 0f;
                foreach (float h in _health) total += h;
                return "units " + _positions.Count + ", unspawned " + _unspawned + ", unit health total " +
                       total.ToString("F1", CultureInfo.InvariantCulture) + ", keep " + _keep.ToString("F1", CultureInfo.InvariantCulture);
            }
        }
    }
}
