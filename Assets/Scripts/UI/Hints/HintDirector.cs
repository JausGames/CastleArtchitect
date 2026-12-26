using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The first-run hints in the play scene (story 064): reads the conditions from the game, runs the
    /// <see cref="HintQueue"/>, draws the <see cref="HintTile"/> and takes its Enter. It adds itself to the siege
    /// director's object when the scene loads, so no scene carries it. Display only: the one thing it writes is the
    /// settings store's seen flags and hints setting. Stories that own what a hint waits for call
    /// <see cref="ShowBossInPreview"/> or <see cref="ShowUnitTypes"/>. It runs before the HUD frame, so an Enter that
    /// dismisses a hint does not also reach the phase panel.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class HintDirector : MonoBehaviour
    {
        private const string SlideSlot = "hint";
        private const float SlideFrom = 24f; // px up at 1080p, as the modals; Reduce motion snaps (ClayUi.SlideIn)

        private static Rect s_rect;
        private static int s_enterFrame = -1;

        [SerializeField] private SiegeDirector _director;

        private HudFrame _frame;
        private FrontEndRoot _root;
        private UnitLegend _legend;
        private ClayUi _ui;
        private HintTable _table;
        private HintQueue _queue;
        private VertexCastleState _castle;
        private Func<HintDef, bool> _isTrue;
        private HintFacts _facts;
        private int _blocks;
        private int _startingBlocks;
        private float _buildSeconds;
        private bool _priceShown;
        private bool _bossShown;
        private string _drawnId;
        private int _drawnFrame = -1;
        private readonly HashSet<string> _unitTypes = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<Rect> _clear = new List<Rect>();
        private readonly List<string> _clearNames = new List<string>();
        private readonly List<Rect> _hits = new List<Rect>();

        /// <summary>Whether a hint took this frame's Enter; the phase panel then leaves it alone.</summary>
        public static bool TookEnter => s_enterFrame == Time.frameCount;

        /// <summary>Whether a screen position (IMGUI coordinates, y from the top) is over the tile as last drawn.</summary>
        public static bool Covers(Vector2 guiPosition) => s_rect.Contains(guiPosition);

        /// <summary>The hint last laid out (evidence).</summary>
        public string LastId { get; private set; }

        /// <summary>Where its tile went, <see cref="Rect.zero"/> when there was no room for it (evidence).</summary>
        public Rect LastTile { get; private set; }

        /// <summary>What its wedge pointed at (evidence).</summary>
        public Rect? LastTarget { get; private set; }

        /// <summary>The panels around it at that time, matching <see cref="LastPanelNames"/> (evidence).</summary>
        public IReadOnlyList<Rect> LastPanels => _clear;

        /// <summary>The names of <see cref="LastPanels"/>.</summary>
        public IReadOnlyList<string> LastPanelNames => _clearNames;

        /// <summary>Bind the director of the siege.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        /// <summary>Whether the next-wave preview shows a boss now (stories 084, 085): the <c>boss</c> hint's condition.</summary>
        public void ShowBossInPreview(bool shown) => _bossShown = shown;

        /// <summary>
        /// The unit types showing now: those in the next-wave preview in Siege (story 084), those counted above 0 in
        /// Sandbox (story 078). Replaces the last set; their first-appearance hints show during Build.
        /// </summary>
        public void ShowUnitTypes(IEnumerable<string> unitIds)
        {
            _unitTypes.Clear();
            _unitTypes.UnionWith(unitIds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        private static void Attach()
        {
            var director = FindFirstObjectByType<SiegeDirector>();
            if (director != null && director.GetComponent<HintDirector>() == null)
                director.gameObject.AddComponent<HintDirector>().Configure(director);
        }

        private void Start()
        {
            SettingsStore store = SettingsBoot.Store;
            _frame = FindFirstObjectByType<HudFrame>();
            if (store == null || _frame == null) return;
            var asset = Resources.Load<TextAsset>(HintTable.ResourceName);
            if (asset == null)
            {
                Debug.LogWarning("Hints table Resources/" + HintTable.ResourceName + ".json is missing: no hint shows.");
                return;
            }
            _table = HintTable.Parse(asset.text);

            HintLaunch launch = HintLaunch.Parse(Environment.GetCommandLineArgs());
            HintDef forced = null;
            if (launch.ForcedId != null)
            {
                forced = _table.Find(launch.ForcedId);
                if (forced == null) Debug.LogWarning(HintLaunch.ForceArgument + ": no hint '" + launch.ForcedId + "'.");
            }
            if (forced == null && !launch.Natural) return;

            _queue = new HintQueue(_table.Hints, store, forced);
            _queue.HintShown += id => Log("shown " + id);
            _queue.HintDismissed += id => Log("dismissed " + id);
            _queue.HintLeft += id => Log("left " + id);
            _isTrue = IsTrue;
            _root = FindFirstObjectByType<FrontEndRoot>();
            _legend = _root != null ? _root.GetComponent<UnitLegend>() : null;
            _ui = new ClayUi();
            if (forced != null) gameObject.AddComponent<HintStage>().Begin(this);
        }

        private void OnDisable() => s_rect = Rect.zero;

        private void OnDestroy()
        {
            if (_castle != null) _castle.StateChanged -= CountBlocks;
            s_rect = Rect.zero;
            s_enterFrame = -1;
            _ui?.Dispose();
        }

        // Enter is "Got it", and only for a tile the player could see.
        private void Update()
        {
            if (_queue == null) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.enterKey.wasPressedThisFrame) return;
            HintDef hint = _queue.Current;
            if (hint == null || hint.Id != _drawnId || Time.frameCount - _drawnFrame > 1 || Blocked()) return;
            if (!hint.EnterAlsoTests) s_enterFrame = Time.frameCount;
            _queue.Dismiss();
        }

        // After every Update, so the phase, the offer and the hover are this frame's when the tile is drawn.
        private void LateUpdate()
        {
            if (_queue == null || _director.Spawner == null) return;
            if (_castle == null)
            {
                _castle = _director.Placement.VertexState;
                _castle.StateChanged += CountBlocks;
                CountBlocks();
                _startingBlocks = _blocks;
            }

            GamePhase phase = _director.Phases.Current;
            if (phase != GamePhase.Build)
            {
                _buildSeconds = 0f;
                _priceShown = false;
            }
            else
            {
                if (_root == null || _root.Controller.IsPlaying) _buildSeconds += Time.unscaledDeltaTime;
                // Latched: moving the pointer to the tile hides the price it speaks of.
                BlockPlacementController placement = _director.Placement;
                if (_director.Ledger != null && placement.EditingAllowed && placement.HoverPreview != null &&
                    placement.HoverPreview.HoveredValid) _priceShown = true;
            }

            bool pickerUp = PickerShown();
            _facts = new HintFacts
            {
                Phase = phase,
                BlocksBuilt = _blocks - _startingBlocks,
                BuildSeconds = _buildSeconds,
                PriceShown = _priceShown,
                PickerShown = pickerUp,
                MendHasWork = _director.Mending != null && _director.Mending.HasWork,
                BossShown = _bossShown,
                AttackSetupShown = AttackSetupSlot.ReplacesPhasePanel,
                UnitTypes = _unitTypes
            };
            _queue.Update(_frame.Mode, _isTrue, Blocked(), pickerUp);
        }

        private bool IsTrue(HintDef hint) =>
            HintTriggers.IsTrue(hint, _facts) && (hint.UnitId == null || LegendRow(hint.UnitId) != null);

        // Never over the front end, a modal, the save panel or an end screen.
        private bool Blocked() =>
            !_frame.isActiveAndEnabled || _director.EndState != SiegeEndState.None || SaveLoadPanel.IsOpen ||
            (_root != null && (!_root.Controller.IsPlaying || _root.Esc.IsOpen(EscTier.Modal) || _root.Quit.IsOpen));

        private bool PickerShown()
        {
            HudContext context = _frame.Context;
            foreach (IHudSlot slot in _frame.Slots)
                if (slot is RewardPickerSlot && slot.Visible(context)) return true;
            return false;
        }

        private void CountBlocks()
        {
            _blocks = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> unused in _castle.Blocks) _blocks++;
        }

        // The unit's legend row: its description, letter and tint. Null until the legend has read the roster.
        private UnitLegendRow LegendRow(string unitId)
        {
            IReadOnlyList<UnitLegendRow> rows = _legend != null ? _legend.Rows : null;
            int index = UnitLegendData.IndexOf(rows, unitId);
            return index < 0 ? null : rows[index];
        }

        private void OnGUI()
        {
            GUI.depth = -10; // over the HUD, from the first pass
            s_rect = Rect.zero;
            LastTile = Rect.zero; // a blocked hint reports no tile, not the one it last drew
            LastTarget = null;
            if (_queue == null || !_queue.Showing || _queue.Current == null || Blocked()) return;
            HintDef hint = _queue.Current;
            string text = hint.Text;
            ClayGlyph stamp = default;
            if (hint.UnitId != null)
            {
                UnitLegendRow row = LegendRow(hint.UnitId);
                if (row == null) return;
                text = row.Description;
                stamp = ClayGlyph.Letter(row.Letter, row.Tint);
            }
            HudArrangement arrangement = _frame.Arrange();
            CollectPanels(arrangement);
            Rect picker = SlotBounds(arrangement, slot => slot is RewardPickerSlot);
            Rect? under = picker.height > 0f ? picker : (Rect?)null;
            Rect? target = Target(hint.Target, arrangement, picker);

            var screen = new Vector2(Screen.width, Screen.height);
            bool compact = false;
            bool fits = HintTile.TryPlace(screen, ClayUi.Scale, _table.MaxWidth, _table.BottomOffset, _clear, under,
                width => HintTile.Height(_ui, width, text, false), out Rect home);
            if (!fits)
            {
                compact = true;
                fits = HintTile.TryPlace(screen, ClayUi.Scale, _table.MaxWidth, _table.BottomOffset, _clear, under,
                    width => HintTile.Height(_ui, width, text, true), out home);
            }
            if (under.HasValue)
            {
                _clearNames.Add("reward picker");
                _clear.Add(picker);
            }
            LastId = hint.Id;
            LastTile = fits ? home : Rect.zero;
            LastTarget = target;
            if (!fits) return; // never over a card or a button; the hint stays unseen

            Rect rect = _ui.SlideIn(SlideSlot, hint.Id, home, new Vector2(0f, ClayUi.S(SlideFrom)));
            s_rect = rect;
            HintTileAction action = HintTile.Draw(_ui, rect, text, target, stamp, compact);
            if (Event.current.type == EventType.Repaint)
            {
                _drawnId = hint.Id;
                _drawnFrame = Time.frameCount;
                _queue.MarkDrawn();
            }
            switch (action)
            {
                case HintTileAction.GotIt: _queue.Dismiss(); break;
                case HintTileAction.HideAll: _queue.HideAll(); break;
                case HintTileAction.Stamp: _legend.Open(hint.UnitId); break;
            }
        }

        // What the tile must not overlap: the help panel, the stats panel, the column and the bottom-left list.
        private void CollectPanels(HudArrangement arrangement)
        {
            _clear.Clear();
            _clearNames.Clear();
            AddPanel("help panel", _frame.CurrentScreen.HelpPanel);
            AddPanel("stats panel", StatsPanel.DrawnRect);
            AddPanel("between waves", BetweenWavesPanel.DrawnRect);
            HudContext context = _frame.Context;
            for (int i = 0; i < arrangement.Slots.Count; i++)
            {
                IHudSlot slot = arrangement.Slots[i];
                if (!arrangement.Visible[i] || slot.Zone == HudZone.Centre) continue;
                _hits.Clear();
                slot.HitRects(arrangement.Rects[i], context, arrangement.Collapsed[i], _hits);
                foreach (Rect hit in _hits) AddPanel(slot.GetType().Name, hit);
            }
        }

        private void AddPanel(string panelName, Rect rect)
        {
            if (rect.height <= 0f) return;
            _clearNames.Add(panelName);
            _clear.Add(rect);
        }

        // The box around the click rects of the visible slots that match, or Rect.zero.
        private Rect SlotBounds(HudArrangement arrangement, Predicate<IHudSlot> match)
        {
            HudContext context = _frame.Context;
            _hits.Clear();
            for (int i = 0; i < arrangement.Slots.Count; i++)
                if (arrangement.Visible[i] && match(arrangement.Slots[i]))
                    arrangement.Slots[i].HitRects(arrangement.Rects[i], context, arrangement.Collapsed[i], _hits);
            Rect bounds = Rect.zero;
            foreach (Rect hit in _hits) bounds = Join(bounds, hit);
            return bounds;
        }

        private static Rect Join(Rect a, Rect b)
        {
            if (a.height <= 0f) return b;
            if (b.height <= 0f) return a;
            return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax),
                Mathf.Max(a.yMax, b.yMax));
        }

        private Rect? Target(HintTarget target, HudArrangement arrangement, Rect picker)
        {
            GamePhase phase = _director.Phases.Current;
            Rect rect = Rect.zero;
            switch (target)
            {
                case HintTarget.HelpPanel:
                    rect = _frame.CurrentScreen.HelpPanel;
                    break;
                case HintTarget.TestButton:
                    if (phase == GamePhase.Build && TryPhasePanel(arrangement, out PhaseSlot test)) rect = test.PrimaryButtonRect;
                    break;
                case HintTarget.RewardPicker:
                    rect = picker;
                    break;
                case HintTarget.BetweenWaves:
                    rect = BetweenWavesPanel.DrawnRect;
                    break;
                case HintTarget.NextWave:
                    rect = SlotBounds(arrangement,
                        slot => slot.Zone == HudZone.TopRightColumn && slot.Order == NextWaveSlot.SlotOrder);
                    break;
                case HintTarget.AttackSetup: // the setup takes the phase panel's place, at the same order
                    if (AttackSetupSlot.ReplacesPhasePanel)
                        rect = SlotBounds(arrangement,
                            slot => slot.Zone == HudZone.TopRightColumn && slot.Order == AttackSetupSlot.SlotOrder);
                    break;
                case HintTarget.ContinueRestore:
                    if (phase == GamePhase.Review && TryPhasePanel(arrangement, out PhaseSlot review))
                        rect = Join(review.PrimaryButtonRect, review.RestoreButtonRect);
                    break;
            }
            return rect.height > 0f ? rect : (Rect?)null;
        }

        private static bool TryPhasePanel(HudArrangement arrangement, out PhaseSlot panel)
        {
            for (int i = 0; i < arrangement.Slots.Count; i++)
                if (arrangement.Visible[i] && arrangement.Slots[i] is PhaseSlot slot)
                {
                    panel = slot;
                    return true;
                }
            panel = null;
            return false;
        }

        private static void Log(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[hints] {0}", line);
    }
}
