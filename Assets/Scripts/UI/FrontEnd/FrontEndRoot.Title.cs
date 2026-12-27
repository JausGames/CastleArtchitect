using System;
using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Story 061: the Title screen in the play scene. The game opens on it (<see cref="TitleLaunch.OpensOnTitle"/>); Pause →
    /// Title screen opens it over the run. While it is up the lighting holds the <c>menu</c> state (no grid lines), the
    /// camera turns slowly around the board and takes no mouse input, and the HUD is hidden, as for Pause. A mode button
    /// asks the new-board confirm when work would be lost, then raises <see cref="RunRequested"/>, queues the run for the
    /// next director (<see cref="SiegeDirector.QueueRun"/>) and reloads the play scene, holding the old scene on screen
    /// while the new board builds ("Building the board…" past the threshold). The new scene opens on a leaving Title: the
    /// column slides off left, the lighting blends Menu → phase and the camera eases from the turntable to the play view.
    /// Reduce motion cuts all of it and stops the turntable.
    /// </summary>
    public sealed partial class FrontEndRoot
    {
        /// <summary>The lighting state Title holds.</summary>
        public const string MenuLightingState = "menu";

        private TitleTuning _titleTuning;
        private OrbitCamera _orbit;
        private StateLightingController _lighting;
        private SaveLoadPanel _saveLoad;
        private TitleArrival _arrival;
        private bool _launchTitle;
        private float _awakeRealtime;
        private bool _firstUpdateDone;
        private bool _hasViewBeforeTitle;
        private Vector3 _viewBeforeTitle;
        private IDisposable _confirmStep;
        private IDisposable _pickerStep;
        private string _pendingCastle;
        private float _boardDelay;
        private int _savedCastles = -1;
        private RunSave _save = RunSave.None;
        private int _viewFrame = -1;
        private TitleView _view;
        private int _loadingDrawnFrame = -1;

        /// <summary>The Title column (null when its tuning could not be read; the game then starts in play).</summary>
        public TitleScreen Title { get; private set; }

        /// <summary>The new-board confirm.</summary>
        public NewBoardConfirm BoardConfirm { get; private set; }

        /// <summary>
        /// What the Siege autosave is: story 086's run save (<see cref="SiegeDirector.PeekSavedRun"/>) unless replaced.
        /// </summary>
        public static Func<RunSave> RunSaveQuery { get; set; } = SiegeRunSave;

        /// <summary>
        /// Story 086: the Siege run save as Title shows it: Continue at its next wave, a refused line, or nothing. A broken save is
        /// set aside as Title reads it (AC-6): Title shows its error this time, and finds no save after.
        /// </summary>
        public static RunSave SiegeRunSave() => TitleSave(SiegeDirector.PeekSavedRun());

        /// <summary>Story 086: what Title shows for the run save <paramref name="peek"/> describes.</summary>
        public static RunSave TitleSave(RunSavePeek peek)
        {
            if (peek == null || !peek.Exists) return RunSave.None;
            return peek.Loadable ? RunSave.Readable(peek.NextWave) : RunSave.Unreadable;
        }

        /// <summary>A capture stub for the autosave (<c>--title-autosave</c>), in place of <see cref="RunSaveQuery"/>.</summary>
        public static RunSave? RunSaveOverride { get; set; }

        /// <summary>
        /// Raised when a Title button starts a board, with the run asked for and whether it continues the autosave (spec
        /// event <c>RunRequested(mode, seed, continue)</c>; story 086 listens).
        /// </summary>
        public event Action<RunSettings, bool> RunRequested;

        /// <summary>The Siege autosave as Title read it when it opened.</summary>
        public RunSave Save => _save;

        /// <summary>The turntable and play camera, if the scene has one.</summary>
        public OrbitCamera Orbit => _orbit;

        /// <summary>The lighting controller, if the scene has one.</summary>
        public StateLightingController Lighting => _lighting;

        /// <summary>Whether the game opened on Title (the launch Title).</summary>
        public bool LaunchedOnTitle => _launchTitle;

        /// <summary>The board build of this scene: seconds from Awake to the first frame (evidence).</summary>
        public float BoardBuildSeconds { get; private set; } = -1f;

        /// <summary>What the Title's rules read about the game under it now.</summary>
        public TitleContext TitleContextNow() => new TitleContext
        {
            FromPlay = Controller.TitleFromPlay,
            PlayMode = Mode,
            PlayWave = _director != null ? _director.WaveIndex + 1 : 1,
            RunAutosaved = RunAutosaved,
            CastleUnsaved = _saveLoad != null && _saveLoad.CastleUnsaved,
            Save = _save
        };

        /// <summary>The buttons Title shows now.</summary>
        public List<TitleEntry> TitleEntries() => TitleRules.Entries(Controller.TitleFromPlay, _save,
            Pause.HasScreen(PauseEntry.Settings), Pause.HasScreen(PauseEntry.Controls), Pause.HasScreen(PauseEntry.Units));

        /// <summary>Act on a Title button, as a click, Enter or its key does.</summary>
        public void ChooseTitle(TitleEntry entry)
        {
            if (Title == null || Title.Busy || Controller.State != FrontEndState.Title) return;
            if (!TitleEntries().Contains(entry)) return;
            Log("[title] " + entry);
            switch (entry)
            {
                case TitleEntry.Resume:
                    Controller.Resume();
                    break;
                case TitleEntry.Settings:
                    Pause.OpenScreen(PauseEntry.Settings);
                    break;
                case TitleEntry.Controls:
                    Pause.OpenScreen(PauseEntry.Controls);
                    break;
                case TitleEntry.Units:
                    Pause.OpenScreen(PauseEntry.Units);
                    break;
                case TitleEntry.Quit:
                    OpenQuit();
                    break;
                case TitleEntry.LoadCastle:
                    if (_saveLoad == null || SavedCastles() <= 0) return;
                    _saveLoad.OpenCastlePicker((file, seed) => AskThenStart(TitleEntry.LoadCastle, GameMode.Sandbox, seed, file));
                    break;
                case TitleEntry.Continue:
                    AskThenStart(entry, GameMode.Siege, null, null);
                    break;
                case TitleEntry.NewSiege:
                    AskThenStart(entry, GameMode.Siege, null, null);
                    break;
                case TitleEntry.Sandbox:
                    AskThenStart(entry, GameMode.Sandbox, null, null);
                    break;
            }
        }

        // ---- Lifecycle (called from FrontEndRoot.cs) ------------------------------------------------------------------

        // Awake, before the controller is made: decide the initial state.
        private FrontEndState TitleAwake()
        {
            _awakeRealtime = Time.realtimeSinceStartup;
            string[] args = Environment.GetCommandLineArgs();
            bool launch = TitleLaunch.TakeLaunch();
            _arrival = TitleLaunch.TakeArrival();
            _boardDelay = TitleLaunch.BoardDelay(args);
            try
            {
                _titleTuning = TitleTuning.Load();
            }
            catch (Exception exception) when (exception is FormatException || exception is InvalidOperationException)
            {
                Debug.LogError(exception.Message + " The game starts in play, without Title.");
                _arrival = null;
                return FrontEndState.Playing;
            }
            Title = new TitleScreen(_titleTuning);
            BoardConfirm = new NewBoardConfirm();
            _launchTitle = launch && TitleLaunch.OpensOnTitle(args);
            return _launchTitle || _arrival != null ? FrontEndState.Title : FrontEndState.Playing;
        }

        // Awake, after the Esc order exists.
        private void RegisterTitleSteps()
        {
            if (BoardConfirm == null) return;
            _confirmStep = Esc.Register("New-board confirm", EscTier.Modal, () => BoardConfirm.IsOpen, BoardConfirm.Close);
            _pickerStep = Esc.Register("Castle list", EscTier.Modal, () => _saveLoad != null && _saveLoad.PickingCastle,
                () => _saveLoad.CloseCastlePicker());
        }

        // Start, after the placement is found.
        private void TitleStart()
        {
            _orbit = FindFirstObjectByType<OrbitCamera>();
            _lighting = FindFirstObjectByType<StateLightingController>();
            _saveLoad = FindFirstObjectByType<SaveLoadPanel>();
            if (Controller.State != FrontEndState.Title) return;
            ApplyLock(true);
            _save = ReadSave();
            if (_lighting != null) _lighting.Hold(MenuLightingState, true);
            if (_arrival == null)
            {
                StartTurntable();
                Log("[title] Launch opens on Title (" + _save + ")");
            }
        }

        private void TitleOnDestroy()
        {
            _confirmStep?.Dispose();
            _pickerStep?.Dispose();
        }

        // Every frame, before keys: the build measure, the arrival and the leaving column.
        private void TitleFrame()
        {
            if (!_firstUpdateDone)
            {
                _firstUpdateDone = true;
                BoardBuildSeconds = Time.realtimeSinceStartup - _awakeRealtime;
                TitleLaunch.LastBoardBuildSeconds = BoardBuildSeconds;
                if (Controller.State != FrontEndState.Title) return;
                HideWorldLayers(); // the HUD and stats panel some scenes add after this Start
                if (_arrival != null) BeginArrival();
            }
            if (Title == null || Controller.State != FrontEndState.Title) return;
            // The path preview is made at the director's first ready frame, after this Start: hide it once it exists. It
            // comes back with the HUD on play.
            if (_director != null && _director.PathPreview != null && _director.PathPreview.enabled) Hide(_director.PathPreview);
            if (_pendingCastle != null && _saveLoad == null)
            {
                Debug.LogWarning("[title] No Save/Load panel in this scene: \"" + _pendingCastle + "\" is not loaded.");
                _pendingCastle = null;
            }
            if (_pendingCastle != null && _saveLoad.Ready)
            {
                string refusal = _saveLoad.LoadCastleFile(_pendingCastle);
                Log("[title] Load castle \"" + _pendingCastle + "\": " + (refusal ?? "loaded"));
                _pendingCastle = null;
            }
            if (Title.Phase == TitlePhase.Leaving && LeavingProgress() >= 1f && _pendingCastle == null)
            {
                Title.Reset();
                Controller.StartFromTitle();
            }
        }

        // The board started from Title stands: play the transition from the old scene's camera to this one's play view.
        private void BeginArrival()
        {
            bool cut = ClayUi.ReduceMotion;
            Title.BeginLeaving(_arrival.Pressed);
            _pendingCastle = _arrival.CastleFile;
            if (_lighting != null) _lighting.Release(cut);
            if (_orbit != null)
            {
                Vector3 play = _orbit.View;
                if (_arrival.HasCameraView) _orbit.SetView(_arrival.CameraView.x, _arrival.CameraView.y, _arrival.CameraView.z);
                _orbit.EaseTo(play.x, play.y, play.z, cut ? 0f : _titleTuning.TransitionSeconds);
            }
            Log("[title] Arrived: " + _arrival.Pressed + " started " + _arrival.Mode +
                (_arrival.CastleFile != null ? " with \"" + _arrival.CastleFile + "\"" : "") + (cut ? " (reduce motion: cut)" : ""));
            _arrival = null;
        }

        private float LeavingProgress() => ClayUi.ReduceMotion ? 1f
            : Mathf.Clamp01((Time.unscaledTime - Title.PhaseStart) / _titleTuning.TransitionSeconds);

        // From OnFrontEndChanged.
        private void TitleStateChanged(FrontEndState old, FrontEndState now)
        {
            if (Title == null) return;
            bool cut = ClayUi.ReduceMotion;
            if (now == FrontEndState.Title)
            {
                Title.Reset();
                _save = ReadSave();
                _savedCastles = -1;
                FirstDrawMs = 0d;
                if (_orbit != null)
                {
                    _viewBeforeTitle = _orbit.View;
                    _hasViewBeforeTitle = true;
                }
                if (_lighting != null) _lighting.Hold(MenuLightingState, cut);
                StartTurntable();
                return;
            }
            if (old != FrontEndState.Title) return;
            BoardConfirm.Close();
            if (_saveLoad != null) _saveLoad.CloseCastlePicker();
            Title.Blur();
            if (_lighting != null) _lighting.Release(cut);
            if (_orbit != null)
            {
                _orbit.StopTurntable();
                if (_hasViewBeforeTitle)
                    _orbit.EaseTo(_viewBeforeTitle.x, _viewBeforeTitle.y, _viewBeforeTitle.z, cut ? 0f : _titleTuning.TransitionSeconds);
            }
            _hasViewBeforeTitle = false;
        }

        private void StartTurntable()
        {
            if (_orbit == null) return;
            if (ClayUi.ReduceMotion) _orbit.StopTurntable();
            else _orbit.StartTurntable(_titleTuning.TurntableDegreesPerSecond);
        }

        private static RunSave ReadSave()
        {
            if (RunSaveOverride.HasValue) return RunSaveOverride.Value;
            return RunSaveQuery != null ? RunSaveQuery() : RunSave.None;
        }

        private int SavedCastles()
        {
            if (_savedCastles < 0 && _saveLoad != null) _savedCastles = _saveLoad.SavedCastleCount(); // -1 until it starts
            return _savedCastles;
        }

        // ---- Keys --------------------------------------------------------------------------------------------------

        // While Title is up, no confirm, no Quit confirm and no castle list: Enter, N, B, Ctrl+O, S, H, U, Q, Ctrl+Backspace.
        private void UpdateTitleKeys(Keyboard keyboard)
        {
            if (Title == null || Title.Busy) return;
            if (BoardConfirm.IsOpen)
            {
                BoardConfirm.HandleKeys(keyboard);
                return;
            }
            if (Esc.IsOpen(EscTier.Modal) || SaveLoadPanel.IsOpen) return;
            bool control = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            if (control && keyboard.backspaceKey.wasPressedThisFrame)
            {
                Title.ClearSeed();
                return;
            }
            if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) && Title.FocusedIndex < 0)
            {
                ChooseTitle(TitleRules.Primary(Controller.TitleFromPlay, _save));
                return;
            }
            if (Title.SeedFocused && !control) return; // typing in the seed field
            Key[] keys = { Key.N, Key.B, Key.O, Key.S, Key.H, Key.U, Key.Q };
            foreach (Key key in keys)
            {
                if (!keyboard[key].wasPressedThisFrame) continue;
                TitleEntry? entry = TitleRules.EntryForKey(key, control, TitleEntries());
                if (entry.HasValue) ChooseTitle(entry.Value);
                return;
            }
        }

        // ---- Starting a board ------------------------------------------------------------------------------------------

        private void AskThenStart(TitleEntry entry, GameMode mode, int? castleSeed, string castleFile)
        {
            BoardConfirmNeed need = TitleRules.ConfirmFor(entry, TitleContextNow());
            if (!need.Asks)
            {
                StartBoard(entry, mode, castleSeed, castleFile);
                return;
            }
            Log("[title] " + entry + " asks: " + need);
            BoardConfirm.Open(entry, need, () => StartBoard(entry, mode, castleSeed, castleFile));
        }

        private void StartBoard(TitleEntry entry, GameMode mode, int? castleSeed, string castleFile)
        {
            if (Title.Busy) return;
            bool resume = entry == TitleEntry.Continue;
            // Story 086: Continue queues the saved run (its board, then the run put back); a capture stub with no real save
            // (--title-autosave) still gets a fresh Siege board.
            RunSettings saved = resume && !RunSaveOverride.HasValue ? SiegeDirector.QueueSavedRun() : null;
            if (resume && saved == null && !RunSaveOverride.HasValue)
            {
                Log("[title] Continue refused: the saved run cannot be continued now");
                _save = ReadSave();
                return;
            }
            RunSettings run = castleSeed.HasValue ? new RunSettings(GameMode.Sandbox, castleSeed.Value, SeedSource.Typed)
                : resume ? saved ?? new RunSettings(GameMode.Siege, RunSettings.NewRandomSeed(), SeedSource.Random)
                : TitleRules.RunFor(mode, Title.SeedText, RunSettings.NewRandomSeed);
            // Story 086: a new Siege run over the autosave was confirmed ("run lost"): that run is gone now.
            if (entry == TitleEntry.NewSiege && !RunSaveOverride.HasValue) SiegeDirector.DiscardSavedRun();
            Log("[title] RunRequested(" + run.Mode + ", seed " + run.Seed + " " + run.Source + ", continue " + resume + ")" +
                (castleFile != null ? " to load \"" + castleFile + "\"" : ""));
            RunRequested?.Invoke(run, resume);
            SiegeDirector.QueueRun(run);
            TitleLaunch.SetArrival(new TitleArrival
            {
                Pressed = entry,
                Mode = run.Mode,
                CameraView = _orbit != null ? _orbit.View : Vector3.zero,
                HasCameraView = _orbit != null,
                CastleFile = castleFile
            });
            Title.BeginLoading(entry);
            _loadingDrawnFrame = -1;
            StartCoroutine(BuildBoard());
        }

        // Load the play scene again in the background; the old one keeps drawing (the turntable turns, the column is
        // locked) until the new one activates. --board-delay holds it for the loading capture.
        private IEnumerator BuildBoard()
        {
            Scene scene = SceneManager.GetActiveScene();
            AsyncOperation load = scene.buildIndex >= 0 ? SceneManager.LoadSceneAsync(scene.buildIndex)
                : SceneManager.LoadSceneAsync(scene.path);
            if (load == null)
            {
                Debug.LogError("[title] The play scene could not be loaded again (" + scene.path + ").");
                Title.Reset();
                yield break;
            }
            load.allowSceneActivation = false;
            float start = Time.unscaledTime;
            while (load.progress < 0.9f || Time.unscaledTime - start < _boardDelay) yield return null;
            // The new board builds inside one long frame: when it will take past the threshold, the loading line must be on
            // screen before it starts.
            for (int i = 0; i < 3 && LoadingShows() && _loadingDrawnFrame < 0; i++) yield return null;
            Log("[title] Board ready to build after " + (Time.unscaledTime - start).ToString("F2") + " s (loading line " +
                (_loadingDrawnFrame >= 0 ? "shown" : "not needed") + ")");
            load.allowSceneActivation = true;
        }

        private bool LoadingShows() => Title.Phase == TitlePhase.Loading &&
            TitleRules.ShowsLoading(Time.unscaledTime - Title.PhaseStart, _titleTuning.LoadingThresholdSeconds,
                TitleLaunch.LastBoardBuildSeconds);

        // ---- Drawing -----------------------------------------------------------------------------------------------

        private TitleView ViewNow()
        {
            if (_viewFrame == Time.frameCount) return _view;
            _viewFrame = Time.frameCount;
            _view = new TitleView
            {
                Entries = TitleEntries(),
                Primary = TitleRules.Primary(Controller.TitleFromPlay, _save),
                Save = _save,
                SavedCastles = SavedCastles(),
                ShowLoading = LoadingShows(),
                Gone = Title.Phase == TitlePhase.Leaving ? LeavingProgress() : 0f
            };
            return _view;
        }

        // OnGUI while Title is up. Under its own confirms (new board, Quit) the column still shows but takes no input; under
        // another screen (Settings, Controls, Units) or the castle list it is not drawn.
        private void DrawTitle(int frame)
        {
            bool picker = _saveLoad != null && _saveLoad.PickingCastle;
            bool modal = Esc.IsOpen(EscTier.Modal);
            bool ownModal = BoardConfirm.IsOpen || Quit.IsOpen;
            EventType type = Event.current.type;
            if (!picker && (!modal || ownModal) && (!modal || type == EventType.Repaint || type == EventType.Layout))
            {
                TitleView view = ViewNow();
                if (Title.DrawnFrame < 0 && type == EventType.Repaint) Title.DrawnFrame = frame;
                if (view.ShowLoading && type == EventType.Repaint && _loadingDrawnFrame < 0) _loadingDrawnFrame = frame;
                TitleEntry? chosen = Title.Draw(_ui, view);
                if (chosen.HasValue && !modal) ChooseTitle(chosen.Value);
            }
            if (BoardConfirm.IsOpen) BoardConfirm.Draw(_ui);
        }

        private void WarmUpTitleText()
        {
            if (Title == null) return;
            _ui.Measure(TitleStrings.GameName, ClayText.Heading);
            _ui.Measure(TitleStrings.Resume + TitleStrings.Continue(0) + TitleStrings.NewSiege + TitleStrings.Sandbox +
                        TitleStrings.Board + TitleStrings.LoadCastle + TitleStrings.Settings + TitleStrings.Controls +
                        TitleStrings.Units + TitleStrings.Quit + TitleStrings.Start + TitleStrings.Cancel +
                        TitleStrings.RunLost(0) + TitleStrings.CastleUnsaved, ClayText.Strong);
            _ui.Measure(TitleStrings.NewSiegeLine + TitleStrings.SandboxLine + TitleStrings.NoSavedCastles + TitleStrings.Random +
                        TitleStrings.ContinueKey + TitleStrings.NewSiegeKey + TitleStrings.SandboxKey + TitleStrings.LoadCastleKey,
                ClayText.Small);
            _ui.Measure(TitleStrings.SaveUnreadable + TitleStrings.Loading, ClayText.Body);

            // The first GUI.TextField of the process costs ~55 ms (IMGUI's text field path, measured on this machine), which
            // broke the 16.6 ms budget on the frame Title opens from play (AC-11). Draw the seed field once now, on the
            // scene's first frame (already a board-build frame), invisible and disabled, so opening Title pays nothing.
            Color color = GUI.color;
            bool enabled = GUI.enabled;
            GUI.color = Color.clear;
            GUI.enabled = false;
            _ui.TextField(new Rect(0f, 0f, 160f, 40f), "front-end.title.warm-up", "0", ClayTextFilter.Digits,
                TitleRules.SeedMaxDigits, TitleStrings.Random);
            // The column's first draw measured 8-20 ms more (first-time text measuring), on the frame it opens and on the
            // frame a confirm first opens over it. Draw it once now, the same way, in each variant play can open.
            foreach (bool fromPlay in new[] { true, false })
                Title.Draw(_ui, new TitleView
                {
                    Entries = TitleRules.Entries(fromPlay, RunSave.None, true, true, true),
                    Primary = TitleRules.Primary(fromPlay, RunSave.None),
                    Save = RunSave.None,
                    SavedCastles = 0
                });
            GUI.color = color;
            GUI.enabled = enabled;
        }
    }
}
