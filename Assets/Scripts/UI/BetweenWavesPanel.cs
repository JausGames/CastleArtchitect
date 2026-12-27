using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The Siege "Between waves" panel (story 082; UX spec <c>design/ux/front-end-screens.md</c>, Siege HUD). Under the phase
    /// panel in Build and Review whenever something is damaged or left as rubble: the Mend tool (K: click a damaged block to
    /// repair it for its price, click rubble to clear it for free), Repair all (Shift+K, all or nothing, its price on the
    /// button) and the damaged and rubble counts. Painting on rubble rebuilds at full price through the placement controller.
    /// Display and requests only: the rules are <see cref="BetweenWaves"/>'s. Temporary layout: story 065 moves this into its
    /// Siege HUD slot, and 058's CostLabel replaces the plain prices. Story 078: in Sandbox the same panel, titled "Repairs",
    /// mends for free (no ledger).
    /// </summary>
    public sealed class BetweenWavesPanel : MonoBehaviour
    {
        private const float FeedbackSeconds = 2.5f;

        [SerializeField] private SiegeDirector _director;

        private static Rect s_rect;

        private ClayUi _ui;
        private bool _mending;
        private string _hoverNote;
        private bool _hoverRefused;
        private string _feedback;
        private float _feedbackUntil;

        /// <summary>
        /// Story 078: whether the panel as last drawn reaches the stats panel's open rect (one gap apart), so the HUD frame folds the
        /// stats panel as it does for its own column. False while the panel is hidden.
        /// </summary>
        public static bool ReachesStats
        {
            get
            {
                if (s_rect.height <= 0f) return false;
                Rect stats = StatsPanel.ExpandedRect;
                float gap = ClayUi.S(ClayUi.Tuning.Gap);
                return stats.height > 0f && s_rect.xMax > stats.x && s_rect.x < stats.xMax && s_rect.yMax + gap > stats.y;
            }
        }

        /// <summary>Whether a screen position (IMGUI coordinates, y from the top) is over the panel as last drawn.</summary>
        public static bool Covers(Vector2 guiPosition) => s_rect.Contains(guiPosition);

        /// <summary>The panel as last drawn, <see cref="Rect.zero"/> while hidden (story 064: the mend hint points at it).</summary>
        public static Rect DrawnRect => s_rect;

        /// <summary>Whether the mend tool is on: the pointer repairs and clears instead of painting.</summary>
        public bool Mending => _mending;

        /// <summary>Bind the director when authoring a scene through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        /// <summary>Screenshot aid (story 082 evidence): turn the mend tool on or off as K does.</summary>
        internal void SetMending(bool on) => _mending = on && _director.CanMend;

        // Every scene with a siege director gets one panel, so no scene file or scene build script needs editing (as StatsPanel).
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
            if (director != null && director.GetComponent<BetweenWavesPanel>() == null)
                director.gameObject.AddComponent<BetweenWavesPanel>().Configure(director);
        }

        private void Start()
        {
            _ui = new ClayUi();
            _director.Placement.SetPointerCapture(() => _mending && _director.CanMend);
        }

        private void OnDestroy()
        {
            if (_director != null && _director.Placement != null) _director.Placement.SetPointerCapture(null);
            s_rect = Rect.zero;
            _ui?.Dispose();
        }

        private bool Visible => _director.CanMend && (_mending || _director.Mending.HasWork);

        private void Update()
        {
            _hoverNote = null;
            if (!_director.CanMend)
            {
                _mending = false;
                return;
            }
            BetweenWaves mending = _director.Mending;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !SaveLoadPanel.IsOpen)
            {
                bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                if (keyboard.kKey.wasPressedThisFrame && shift) RepairAll();
                else if (keyboard.kKey.wasPressedThisFrame) _mending = !_mending;
                if (keyboard.escapeKey.wasPressedThisFrame) _mending = false;
            }
            if (!_mending || SaveLoadPanel.IsOpen) return; // story 079: no mending through an open panel
            if (!mending.HasWork)
            {
                _mending = false; // nothing left to mend: the pointer paints again
                return;
            }

            BlockPlacementController placement = _director.Placement;
            Vector2? pointer = placement.PointerPosition;
            if (!pointer.HasValue) return;
            var gui = new Vector2(pointer.Value.x, Screen.height - pointer.Value.y);
            if (Covers(gui) || HudFrame.AnyCovers(gui) || StatsPanel.Covers(gui)) return;
            if (!placement.TryPickPoints(pointer.Value, out VertexAddress? solid, out VertexAddress? empty) ||
                !mending.TryFindTarget(solid, empty, placement.VertexState.KeepVertex, out VertexAddress target)) return;

            bool rubble = _director.Health.IsRubble(target);
            int price = rubble ? 0 : mending.RepairPrice(target);
            _hoverRefused = !rubble && CannotAfford(price);
            _hoverNote = rubble ? "Clear rubble  •  free" : _hoverRefused ? RefusalLine(price)
                : "Repair " + ShapeName(_director.Health.ShapeAt(target)) + "  •  " + PriceWord(price);
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) MendAt(target);
        }

        /// <summary>A click of the mend tool on <paramref name="target"/>: clear its rubble, or repair it and pay.</summary>
        internal void MendAt(VertexAddress target)
        {
            BetweenWaves mending = _director.Mending;
            if (_director.Health.IsRubble(target))
            {
                if (mending.ClearRubble(target)) Say("Rubble cleared");
                return;
            }
            if (mending.TryRepair(target, out int price)) Say("Repaired  •  " + PriceWord(price));
            else if (CannotAfford(price)) Say(RefusalLine(price));
        }

        // Story 078: Sandbox has no ledger, and nothing is ever too dear.
        private bool CannotAfford(int price) => _director.Mending.Ledger != null && price > _director.Mending.Ledger.Credits;

        private void RepairAll()
        {
            BetweenWaves mending = _director.Mending;
            if (mending.TryRepairAll(out int price)) Say("Repaired all  •  " + PriceWord(price));
            else if (CannotAfford(price)) Say(RefusalLine(price));
        }

        private void Say(string text)
        {
            _feedback = text;
            _feedbackUntil = Time.unscaledTime + FeedbackSeconds;
        }

        private string RefusalLine(int price) =>
            _director.Placement.RefusalLine(PlacementRefusal.NotEnoughCredits) + ": " + price + " needed, " +
            _director.Mending.Ledger.Credits + " left";

        private static string PriceWord(int price) => price == 0 ? "free" : price + " credits";

        private static string ShapeName(CellShape shape) => shape.ToString().ToLowerInvariant();

        private void OnGUI()
        {
            if (_ui == null || _director.Mending == null || !Visible)
            {
                s_rect = Rect.zero;
                return;
            }
            EventType type = Event.current.type;
            if (SaveLoadPanel.IsOpen && type != EventType.Repaint && type != EventType.Layout) return;
            BetweenWaves mending = _director.Mending;
            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float width = ClayUi.S(ClayUi.Tuning.PanelWidth);
            float bodyLine = ClayUi.S(ClayUi.Tuning.BodyLine);
            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float height = pad * 2f + bodyLine + gap + (buttonHeight + gap) * 2f + bodyLine;
            var home = new Rect(Screen.width - ClayUi.S(ClayUi.Tuning.Margin) - width, HudFrame.ColumnBottom + gap, width, height);
            Rect panel = _ui.SlideIn("between", "waves", home, new Vector2(home.width + ClayUi.S(ClayUi.Tuning.Margin), 0f));
            s_rect = panel;
            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float x = panel.x + pad;
            float inner = panel.width - pad * 2f;
            float y = panel.y + pad;
            _ui.Label(new Rect(x, y, inner, bodyLine), _director.IsSandbox ? "REPAIRS" : "BETWEEN WAVES", ClayText.Strong,
                ClayUi.Tuning.KilnInk);
            y += bodyLine + gap;

            if (_ui.Button(new Rect(x, y, inner, buttonHeight), "mend", _mending ? "Mend tool (on)" : "Mend tool", "K", _mending))
                _mending = !_mending;
            y += buttonHeight + gap;

            int damaged = mending.DamagedCount;
            int price = mending.RepairAllPrice();
            string repairAll = damaged == 0 ? "Nothing to repair"
                : CannotAfford(price) ? "Repair all  •  " + price + " (not enough)"
                : "Repair all  •  " + PriceWord(price);
            if (_ui.Button(new Rect(x, y, inner, buttonHeight), "repair-all", repairAll, "Shift+K", false)) RepairAll();
            y += buttonHeight + gap;

            _ui.Label(new Rect(x, y, inner, bodyLine), damaged + " damaged  •  " + mending.RubbleCount + " rubble",
                ClayText.Body, ClayUi.Tuning.KilnInk);

            if (Time.unscaledTime < _feedbackUntil)
                DrawNote(new Vector2(panel.x, panel.yMax + gap), _feedback, ClayIcon.Info, ClayUi.Tuning.InnerLine);
            Vector2? pointer = _director.Placement.PointerPosition;
            if (_hoverNote != null && pointer.HasValue)
                DrawNote(new Vector2(pointer.Value.x + 16f, Screen.height - pointer.Value.y + 16f), _hoverNote,
                    _hoverRefused ? ClayIcon.Refused : ClayIcon.Action,
                    _hoverRefused ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.FiredTerracotta);
        }

        // A one-line clay tile with an icon at `corner`, kept on screen (the placement controller's hover note look).
        private void DrawNote(Vector2 corner, string text, ClayIcon icon, Color iconColor)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float size = ClayUi.S(ClayUi.Tuning.IconSize);
            float width = _ui.Measure(text, ClayText.Body) + size + gap * 4f;
            float height = ClayUi.S(ClayUi.Tuning.ChipHeight);
            var rect = new Rect(Mathf.Min(corner.x, Screen.width - width - gap),
                Mathf.Min(corner.y, Screen.height - height - gap), width, height);
            _ui.Tile(rect, ClayUi.Tuning.GlazeCream);
            _ui.Icon(new Rect(rect.x + gap, rect.y + (height - size) * 0.5f, size, size), icon, iconColor);
            _ui.Label(new Rect(rect.x + gap * 2f + size, rect.y, rect.width - size - gap * 3f, height), text,
                ClayText.Body, ClayUi.Tuning.KilnInk);
        }
    }
}
