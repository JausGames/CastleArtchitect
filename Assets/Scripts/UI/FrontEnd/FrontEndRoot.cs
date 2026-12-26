using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.View;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The front end in the play scene (story 060; UX spec <c>front-end-screens.md</c>, "Navigation Position"). Owns the
    /// <see cref="FrontEndController"/>, the <see cref="EscOrder"/>, the <see cref="PausePanel"/> and the
    /// <see cref="QuitConfirm"/>, and is the only reader of Esc: it runs before every other behaviour, so a key that
    /// opens Pause never also reaches the board. While the state is not Playing it locks world input (placement and the
    /// orbit camera), hides the HUD frame, the stats panel and the help panel, and freezes an attack with
    /// <c>Time.timeScale = 0</c>; it puts each back as it was on Resume. Losing window focus during an attack opens
    /// Pause. Later screens (061–066, 083) register their Esc steps on <see cref="Esc"/> and their Pause buttons on
    /// <see cref="Pause"/>, and find this component in the scene; it is not a singleton.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed partial class FrontEndRoot : MonoBehaviour
    {
        [SerializeField] private SiegeDirector _director;

        private readonly List<Behaviour> _hidden = new List<Behaviour>();
        private ClayUi _ui;
        private BlockPlacementController _placement;
        private IDisposable _quitStep;
        private IDisposable _buildStep;
        private bool _frozen;
        private float _savedTimeScale = 1f;
        private bool _seenFocus;
        private bool _warmed;
        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        private int _guiFrame = -1;
        private double _guiFrameMs;

        /// <summary>The front-end state machine.</summary>
        public FrontEndController Controller { get; private set; }

        /// <summary>The one Esc order of the scene.</summary>
        public EscOrder Esc { get; private set; }

        /// <summary>The Pause modal.</summary>
        public PausePanel Pause { get; private set; }

        /// <summary>The Quit confirm.</summary>
        public QuitConfirm Quit { get; private set; }

        /// <summary>The frame of the last Esc and what it did (evidence, AC-1 and AC-8).</summary>
        public int LastEscFrame { get; private set; } = -1;

        /// <summary>What the last Esc did.</summary>
        public EscOutcome LastEsc { get; private set; }

        /// <summary>The first frame Pause was drawn after it last opened, or -1 (evidence, AC-8).</summary>
        public int PauseDrawnFrame { get; private set; } = -1;

        /// <summary>The first frame the Quit confirm was drawn after it last opened, or -1 (evidence, AC-8).</summary>
        public int QuitDrawnFrame { get; private set; } = -1;

        /// <summary>CPU milliseconds of the last state change: locks, HUD, freeze (evidence, AC-8).</summary>
        public double LastTransitionMs { get; private set; }

        /// <summary>CPU milliseconds of every IMGUI pass (Layout included) of the frame Pause, the Quit confirm or Title was first drawn.</summary>
        public double FirstDrawMs { get; private set; }

        /// <summary>The siege the front end sits over.</summary>
        public SiegeDirector Director => _director;

        /// <summary>Whether an attack (a wave, or a Sandbox attack) is running under the front end.</summary>
        public bool DuringAttack => _director != null && _director.Phases.Current == GamePhase.Test;

        /// <summary>Whether an end-of-run screen is up: Esc then does nothing.</summary>
        public bool EndOfRun => _director != null && _director.EndState != SiegeEndState.None;

        /// <summary>Whether the attack is frozen by the front end now.</summary>
        public bool Frozen => _frozen;

        /// <summary>
        /// Whether the Siege run is autosaved (story 086): it has a save to continue from. Until its first wave starts a fresh
        /// run has none, and the Quit confirm shows the "not saved" line, which is true then.
        /// </summary>
        public bool RunAutosaved => _director != null && _director.RunAutosaved;

        private GameMode Mode => _director != null && _director.Run != null ? _director.Run.Mode : GameMode.Siege;

        /// <summary>Bind the director when authoring a scene through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        /// <summary>The Pause status line: "Siege · wave {n} · board {seed}" or "Sandbox · board {seed}".</summary>
        public string StatusLine() => PauseStrings.Status(Mode, _director != null ? _director.WaveIndex + 1 : 1,
            _director != null && _director.Run != null ? _director.Run.Seed : 0);

        /// <summary>The Quit confirm's line for the current mode and phase.</summary>
        public string QuitLine() => QuitConfirmStrings.LineFor(Mode, DuringAttack, RunAutosaved);

        /// <summary>Act on a Pause button, as a click, Enter or its key does.</summary>
        public void Choose(PauseEntry entry)
        {
            switch (entry)
            {
                case PauseEntry.Resume:
                    Controller.Resume();
                    break;
                case PauseEntry.TitleScreen:
                    if (!DuringAttack) Controller.OpenTitleFromPause();
                    break;
                case PauseEntry.Quit:
                    OpenQuit();
                    break;
                default:
                    Pause.OpenScreen(entry);
                    break;
            }
        }

        /// <summary>Open the Quit confirm (over Pause or Title).</summary>
        public void OpenQuit()
        {
            Quit.Open();
            QuitDrawnFrame = -1;
        }

        private void Awake()
        {
            Controller = new FrontEndController(TitleAwake());
            Esc = new EscOrder();
            Pause = new PausePanel();
            Quit = new QuitConfirm(Application.Quit);
            _quitStep = Esc.Register("Quit confirm", EscTier.Modal, () => Quit.IsOpen, Quit.Close);
            RegisterTitleSteps();
            Controller.FrontEndChanged += OnFrontEndChanged;
        }

        private void Start()
        {
            if (_director == null) _director = FindFirstObjectByType<SiegeDirector>();
            _placement = _director != null ? _director.Placement : FindFirstObjectByType<BlockPlacementController>();
            if (_placement != null)
            {
                _placement.SetEscapeRouted(true);
                _buildStep = Esc.Register("Build tool", EscTier.BuildTool, () => _placement.CanBackOut, _placement.BackOut);
            }
            _ui = new ClayUi();
            TitleStart();
        }

        private void OnDestroy()
        {
            Controller.FrontEndChanged -= OnFrontEndChanged;
            Unfreeze();
            _quitStep?.Dispose();
            _buildStep?.Dispose();
            TitleOnDestroy();
            if (_placement != null)
            {
                _placement.SetEscapeRouted(false);
                _placement.SetInputLocked(false);
            }
            _ui?.Dispose();
        }

        private void Update()
        {
            TitleFrame();
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            // While Title builds a board or leaves, Esc does nothing (spec, "Board loading").
            bool titleBusy = Controller.State == FrontEndState.Title && Title != null && Title.Busy;
            if (keyboard.escapeKey.wasPressedThisFrame && !titleBusy)
            {
                LastEscFrame = Time.frameCount;
                LastEsc = Esc.Press(Controller, EndOfRun);
                Log("[front-end] Esc: " + LastEsc + " (now " + Controller.State + ", phase " +
                          (_director != null ? _director.Phases.Current.ToString() : "none") + ")");
                return;
            }
            if (Quit.IsOpen)
            {
                Quit.HandleKeys(keyboard);
                return;
            }
            if (Controller.State == FrontEndState.Title)
            {
                UpdateTitleKeys(keyboard);
                return;
            }
            // S, H, U, T and Q act only while Pause is open and no screen is open over it.
            if (Controller.State != FrontEndState.Paused || Esc.IsOpen(EscTier.Modal)) return;
            PauseEntry? entry = Pause.KeyEntry(keyboard, DuringAttack);
            if (entry.HasValue) Choose(entry.Value);
        }

        private void OnApplicationFocus(bool focused)
        {
            // Only a real loss after the window had focus: a launch that never gets focus (a hidden capture) is not one.
            if (focused)
            {
                _seenFocus = true;
                return;
            }
            if (_seenFocus && Controller != null && Controller.IsPlaying && DuringAttack && !EndOfRun)
            {
                Log("[front-end] Focus lost during an attack: Pause");
                Controller.Pause();
            }
        }

        private void OnFrontEndChanged(FrontEndState old, FrontEndState now)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            if (now == FrontEndState.Title && _director != null) _director.AutosaveNow(); // story 086: leaving for the title saves the run, before Title reads the save
            ApplyLock(now != FrontEndState.Playing);
            TitleStateChanged(old, now);
            if (now == FrontEndState.Paused)
            {
                PauseDrawnFrame = -1;
                FirstDrawMs = 0d;
            }
            else Pause.Blur();
            LastTransitionMs = watch.Elapsed.TotalMilliseconds;
            Log("[front-end] " + old + " -> " + now + " (phase " +
                      (_director != null ? _director.Phases.Current.ToString() : "none") + ", time scale " +
                      Time.timeScale + ")");
        }

        // World input locks, the HUD hides and an attack freezes while the front end is up; all of it comes back on play.
        private void ApplyLock(bool locked)
        {
            if (_placement != null) _placement.SetInputLocked(locked);
            OrbitCamera orbit = _orbit != null ? _orbit : FindFirstObjectByType<OrbitCamera>();
            if (orbit != null) orbit.SetInputLocked(locked);
            if (locked)
            {
                HideWorldLayers();
                if (DuringAttack) Freeze();
            }
            else
            {
                Quit.Close();
                ShowWorldLayers();
                Unfreeze();
            }
        }

        // The HUD frame and the stats panel hide while the front end is up. Only what this disabled is enabled again, so a
        // capture's --hide-hud stays hidden. The orbit camera stays enabled with its input locked (story 061: the Title
        // turntable turns it).
        private void HideWorldLayers()
        {
            Hide(FindFirstObjectByType<HudFrame>());
            Hide(FindFirstObjectByType<StatsPanel>());
        }

        private void Hide(Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            behaviour.enabled = false;
            _hidden.Add(behaviour);
        }

        private void ShowWorldLayers()
        {
            foreach (Behaviour behaviour in _hidden)
                if (behaviour != null) behaviour.enabled = true;
            _hidden.Clear();
        }

        private void Freeze()
        {
            if (_frozen) return;
            _savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            _frozen = true;
        }

        private void Unfreeze()
        {
            if (!_frozen) return;
            Time.timeScale = _savedTimeScale;
            _frozen = false;
        }

        // The first draw of new text sizes builds their glyphs (18 to 28 ms on this machine, measured in a frozen
        // attack): do it once on the first frame instead, so opening Pause or the Quit confirm never pays for it.
        private void WarmUpText()
        {
            _warmed = true;
            const string digits = "0123456789";
            _ui.Measure(PauseStrings.Title + QuitConfirmStrings.Title, ClayText.Heading);
            _ui.Measure(PauseStrings.Status(GameMode.Siege, 0, 0) + PauseStrings.Status(GameMode.Sandbox, 0, 0) + digits +
                        QuitConfirmStrings.NotSaved + QuitConfirmStrings.SiegeSaved + QuitConfirmStrings.SiegeMidWave,
                ClayText.Body);
            _ui.Measure(PauseStrings.Resume + PauseStrings.Settings + PauseStrings.Controls + PauseStrings.Units +
                        PauseStrings.TitleScreen + PauseStrings.Quit + QuitConfirmStrings.Cancel, ClayText.Strong);
            _ui.Measure(PauseStrings.ResumeKey + PauseStrings.SettingsKey + PauseStrings.ControlsKey + PauseStrings.UnitsKey +
                        PauseStrings.TitleScreenKey + PauseStrings.QuitKey, ClayText.Small);
            WarmUpTitleText();
        }

        private static void Log(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);

        private void OnGUI()
        {
            if (_ui != null && !_warmed && Event.current.type == EventType.Repaint) WarmUpText();
            if (_ui == null || Controller.IsPlaying && !Quit.IsOpen) return;
            GUI.depth = -100; // over every HUD
            _watch.Restart();
            int frame = Time.frameCount;
            // A modal over Pause (the Quit confirm; later Settings, Controls, Units) draws alone over its own scrim.
            if (Controller.State == FrontEndState.Paused && !Esc.IsOpen(EscTier.Modal))
            {
                if (PauseDrawnFrame < 0 && Event.current.type == EventType.Repaint) PauseDrawnFrame = frame;
                PauseEntry? chosen = Pause.Draw(_ui, StatusLine(), DuringAttack);
                if (chosen.HasValue) Choose(chosen.Value);
            }
            if (Controller.State == FrontEndState.Title && Title != null) DrawTitle(frame);
            if (Quit.IsOpen)
            {
                if (QuitDrawnFrame < 0 && Event.current.type == EventType.Repaint)
                {
                    QuitDrawnFrame = frame;
                    FirstDrawMs = 0d;
                }
                Quit.Draw(_ui, QuitLine());
            }
            _watch.Stop();
            // Every pass of the frame counts, the Layout before the Repaint that marks it drawn included (story 061: the
            // Layout pass held most of a first draw's cost, which counting from the Repaint left out).
            if (frame != _guiFrame)
            {
                _guiFrame = frame;
                _guiFrameMs = 0d;
            }
            _guiFrameMs += _watch.Elapsed.TotalMilliseconds;
            if (frame == PauseDrawnFrame || frame == QuitDrawnFrame || Title != null && frame == Title.DrawnFrame)
                FirstDrawMs = _guiFrameMs;
        }
    }
}
