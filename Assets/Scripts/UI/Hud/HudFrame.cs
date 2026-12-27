using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The HUD frame (story 065): owns the top-right column, the bottom-left list and the centre (UX spec
    /// <c>front-end-screens.md</c>, "Layout Zones") and fills them with slots, one small <see cref="IHudSlot"/> class per
    /// panel. Each slot registers itself from its own file with <see cref="Register{T}"/>, so the mode stories (078, 080,
    /// 082–085) each add their slot without editing this file or <see cref="PhaseSlot"/>. Every frame the frame asks the
    /// slots what shows in the current phase and mode, lays them out with <see cref="HudColumnLayout"/>, asks the stats
    /// panel to fold when the column would reach it, draws the slots and reports every visible slot's rects to the
    /// placement controller's HUD hit test, so a click on any panel never reaches the board.
    /// </summary>
    public sealed class HudFrame : MonoBehaviour
    {
        private static readonly Dictionary<Type, Func<HudFrame, IHudSlot>> s_slotFactories =
            new Dictionary<Type, Func<HudFrame, IHudSlot>>();
        private static readonly Dictionary<Type, Func<HudFrame, IHudChip>> s_chipFactories =
            new Dictionary<Type, Func<HudFrame, IHudChip>>();

        [SerializeField] private SiegeDirector _director;

        private ClayUi _ui;
        private readonly List<IHudSlot> _slots = new List<IHudSlot>();
        private readonly List<Rect> _hits = new List<Rect>();
        private static HudFrame s_live; // story 082: the frame in the scene, for panels drawn outside it (BetweenWavesPanel)
        private static float s_columnBottom;
        private GameMode? _modeOverride;

        /// <summary>
        /// Register a slot type: the frame calls <paramref name="create"/> once when it starts. Call it from the slot's own
        /// file, in a <c>[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]</c> method. Keyed by
        /// type, so registering the same type again replaces the factory instead of adding a second slot.
        /// </summary>
        public static void Register<T>(Func<HudFrame, T> create) where T : class, IHudSlot =>
            s_slotFactories[typeof(T)] = frame => create(frame);

        /// <summary>Remove a registered slot type (tests).</summary>
        public static void Unregister<T>() where T : class, IHudSlot => s_slotFactories.Remove(typeof(T));

        /// <summary>Register a chip for the phase panel's chip row, the same way as <see cref="Register{T}"/>.</summary>
        public static void RegisterChip<T>(Func<HudFrame, T> create) where T : class, IHudChip =>
            s_chipFactories[typeof(T)] = frame => create(frame);

        /// <summary>Remove a registered chip type (tests).</summary>
        public static void UnregisterChip<T>() where T : class, IHudChip => s_chipFactories.Remove(typeof(T));

        /// <summary>Make one of every registered slot for <paramref name="frame"/> (null in tests), in registration order.</summary>
        public static List<IHudSlot> CreateSlots(HudFrame frame)
        {
            var slots = new List<IHudSlot>();
            foreach (Func<HudFrame, IHudSlot> create in s_slotFactories.Values) slots.Add(create(frame));
            return slots;
        }

        /// <summary>Make one of every registered chip for <paramref name="frame"/>, sorted by <see cref="IHudChip.Order"/>.</summary>
        public static List<IHudChip> CreateChips(HudFrame frame)
        {
            var chips = new List<IHudChip>();
            foreach (Func<HudFrame, IHudChip> create in s_chipFactories.Values)
            {
                IHudChip chip = create(frame);
                int at = chips.Count;
                while (at > 0 && chips[at - 1].Order > chip.Order) at--;
                chips.Insert(at, chip);
            }
            return chips;
        }

        /// <summary>The siege the HUD shows.</summary>
        public SiegeDirector Director => _director;

        /// <summary>The frame's one clay UI, shared by its slots (keys of slides and buttons must differ between slots).</summary>
        public ClayUi Ui => _ui;

        /// <summary>The run's mode (story 070), or the one a demo stage set.</summary>
        public GameMode Mode => _modeOverride ?? (_director != null && _director.Run != null ? _director.Run.Mode : GameMode.Siege);

        /// <summary>The slots of this frame.</summary>
        public IReadOnlyList<IHudSlot> Slots => _slots;

        /// <summary>The current phase, mode and end screen.</summary>
        public HudContext Context =>
            new HudContext(_director.Phases.Current, Mode, _director.EndState != SiegeEndState.None);

        /// <summary>Bind the director when authoring a scene through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        /// <summary>Show the HUD of another mode than the run's (demo stages only).</summary>
        public void OverrideMode(GameMode mode) => _modeOverride = mode;

        /// <summary>Add a slot to this frame only, after it started (demo stages: stub content).</summary>
        public void AddSlot(IHudSlot slot) => _slots.Add(slot);

        /// <summary>The screen and the panels the frame reads but does not own, as they are now.</summary>
        public HudScreen CurrentScreen => new HudScreen
        {
            Width = UnityEngine.Screen.width,
            Height = UnityEngine.Screen.height,
            Scale = ClayUi.Scale,
            HelpPanel = _director.Placement != null && _director.Placement.EditingAllowed
                ? _director.Placement.HelpPanel : Rect.zero,
            StatsPanel = StatsPanel.ExpandedRect
        };

        /// <summary>The slots laid out for the current context and screen.</summary>
        public HudArrangement Arrange() => HudColumnLayout.Arrange(_slots, Context, CurrentScreen);

        /// <summary>Add every visible slot's click rects to <paramref name="into"/>.</summary>
        public void CollectHitRects(HudArrangement arrangement, List<Rect> into)
        {
            HudContext context = Context;
            for (int i = 0; i < _slots.Count; i++)
                if (arrangement.Visible[i])
                    _slots[i].HitRects(arrangement.Rects[i], context, arrangement.Collapsed[i], into);
        }

        private bool Ready => _ui != null && _director != null && _director.Spawner != null;

        private void Start()
        {
            _ui = new ClayUi();
            _slots.AddRange(CreateSlots(this));
            s_live = this;
            // Clicks on any panel must not paint blocks underneath (screen y counts from the bottom).
            _director.Placement.SetAdditionalHudHitTest(position =>
            {
                var gui = new Vector2(position.x, UnityEngine.Screen.height - position.y);
                return Covers(gui) || StatsPanel.Covers(gui) || BetweenWavesPanel.Covers(gui);
            });
        }

        /// <summary>
        /// Story 082: whether a screen position (IMGUI coordinates, y from the top) is over any slot of the frame in the scene. For
        /// panels still drawn outside the frame (<see cref="BetweenWavesPanel"/>) until they move into their slot.
        /// </summary>
        public static bool AnyCovers(Vector2 gui) => s_live != null && s_live.Covers(gui);

        /// <summary>
        /// Story 082: the IMGUI y below the lowest top-right column slot drawn last frame (0 when none; the centre and bottom-left
        /// slots of story 083 do not count), so <see cref="BetweenWavesPanel"/> sits
        /// under the column. Temporary until that panel fills <see cref="BetweenWavesSlot"/>.
        /// </summary>
        public static float ColumnBottom => s_live != null ? s_columnBottom : 0f;

        private bool Covers(Vector2 gui)
        {
            if (!Ready) return false;
            if (HintDirector.Covers(gui)) return true; // story 064: the hint tile is drawn outside the slots
            _hits.Clear();
            CollectHitRects(Arrange(), _hits);
            foreach (Rect rect in _hits)
                if (rect.Contains(gui)) return true;
            return false;
        }

        private void OnDestroy()
        {
            if (_director != null && _director.Placement != null) _director.Placement.SetAdditionalHudHitTest(null);
            StatsPanel.FoldRequested = false;
            if (s_live == this)
            {
                s_live = null;
                s_columnBottom = 0f;
            }
            _ui?.Dispose();
        }

        private void Update()
        {
            if (!Ready) return;
            HudContext context = Context;
            // Copied first: a slot's key may change the phase, and with it which slots are visible.
            var visible = new List<IHudSlot>(_slots.Count);
            foreach (IHudSlot slot in _slots)
                if (slot.Visible(context)) visible.Add(slot);
            foreach (IHudSlot slot in visible) slot.Tick(context);
        }

        private void OnGUI()
        {
            if (!Ready) return;
            // Story 079: under the Save/Load panel or the reward list the HUD is drawn but takes no mouse or key.
            EventType type = Event.current.type;
            if (SaveLoadPanel.IsOpen && type != EventType.Repaint && type != EventType.Layout) return;
            HudArrangement arrangement = Arrange();
            // Story 078: the Repairs panel under the tall Sandbox setup (drawn outside the frame until it fills its slot) folds it too.
            StatsPanel.FoldRequested = arrangement.FoldStats || BetweenWavesPanel.ReachesStats;
            HudContext context = Context;
            float bottom = 0f;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (!arrangement.Visible[i]) continue;
                _slots[i].Draw(arrangement.Rects[i], context, arrangement.Collapsed[i]);
                if (_slots[i].Zone == HudZone.TopRightColumn) bottom = Mathf.Max(bottom, arrangement.Rects[i].yMax);
            }
            s_columnBottom = bottom;
        }
    }
}
