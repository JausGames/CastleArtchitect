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
    /// The castle stats panel (story 026, brief building-tool item 24): a collapsible clay tile at the bottom-right, shown in
    /// Build and Review, with the counts of towers, walls, houses, gates and gatehouses, columns, total blocks, highest level,
    /// the enclosed ground and the length of the shortest enemy route. Once a wave has been fought it adds the last wave's
    /// result: walkers killed, blocks lost and the side the keep was hit from. The castle is counted again only after
    /// <see cref="VertexCastleState.CellsChanged"/> (a dirty flag, never per frame); the route length is read from the
    /// siege's own path (<see cref="SiegeDirector.CurrentPath"/>), which the enemy pathfinder keeps up to date.
    /// Display only: it reads the castle and the director and changes nothing. T folds the panel.
    /// </summary>
    public sealed class StatsPanel : MonoBehaviour
    {
        private const int CompassSectors = 8;
        private const float FullTurnDegrees = 360f;

        [SerializeField] private SiegeDirector _director;

        private static Rect s_rect;
        private static Rect s_openRect;

        private ClayUi _ui;
        private VertexCastleState _castle;
        private bool _dirty = true;
        private bool _collapsed = ClayUi.Tuning.StatsStartsCollapsed;

        private string _towers, _walls, _houses, _gates, _columns, _blocks, _highest, _enclosed;
        private bool _waveFought; // also shown in Build: a wave that takes the keep never reaches Review
        private const int NoRoute = -2;
        private int _routeSteps = -1;
        private string _route;
        private int _killedShown = -1, _lostShown = -1, _hitSector = -2;
        private string _killed, _lost, _hitFrom;

        /// <summary>
        /// Whether a screen position (IMGUI coordinates, y from the top) is over the panel as last drawn, so the HUD frame
        /// can add it to the placement controller's HUD hit test and a click on it never paints a block underneath.
        /// </summary>
        public static bool Covers(Vector2 guiPosition) => s_rect.Contains(guiPosition);

        /// <summary>The panel as last drawn (IMGUI coordinates), <see cref="Rect.zero"/> while hidden: for overlap checks.</summary>
        public static Rect DrawnRect => s_rect;

        /// <summary>
        /// The panel's rect at its open size while it is shown, folded or not, else <see cref="Rect.zero"/>: the HUD frame
        /// (story 065) stops its column above it, and asks the panel to fold when the column would reach it.
        /// </summary>
        public static Rect ExpandedRect => s_openRect;

        /// <summary>
        /// Set by the HUD frame while its top-right column would reach this panel (UX spec "Layout Zones"): the panel is
        /// drawn folded, whatever the player chose with T, until the request ends.
        /// </summary>
        public static bool FoldRequested { get; set; }

        /// <summary>Bind the director when authoring a scene through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        // Every scene with a siege director gets one panel, so no scene file or scene build script needs editing.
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
            if (director != null && director.GetComponent<StatsPanel>() == null)
                director.gameObject.AddComponent<StatsPanel>().Configure(director);
        }

        private void Start() => _ui = new ClayUi();

        private void OnDestroy()
        {
            if (_castle != null) _castle.CellsChanged -= OnCellsChanged;
            s_rect = Rect.zero;
            s_openRect = Rect.zero;
            _ui?.Dispose();
        }

        private void OnCellsChanged(IReadOnlyList<DualCellAddress> cells) => _dirty = true;

        private bool Visible
        {
            get
            {
                if (_director.Spawner == null || _director.EndState != SiegeEndState.None) return false;
                GamePhase phase = _director.Phases.Current;
                return phase == GamePhase.Build || phase == GamePhase.Review;
            }
        }

        private void Update()
        {
            if (_castle == null && _director.Placement.VertexState != null)
            {
                _castle = _director.Placement.VertexState;
                _castle.CellsChanged += OnCellsChanged;
            }
            if (_director.Phases != null && _director.Phases.Current != GamePhase.Build) _waveFought = true;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tKey.wasPressedThisFrame && Visible && !SaveLoadPanel.IsOpen)
                _collapsed = !_collapsed;
        }

        // One pass over the castle's blocks and one over the grid's points; run only when the castle changed.
        private void Recount()
        {
            _dirty = false;
            int towers = 0, walls = 0, houses = 0, gates = 0, total = 0, highest = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _castle.Blocks)
            {
                total++;
                highest = Mathf.Max(highest, block.Key.Level + 1);
                switch (_castle.Classify(block.Key))
                {
                    case CellShape.Tower: towers++; break;
                    case CellShape.Wall: walls++; break;
                    case CellShape.House: houses++; break;
                }
            }

            // Enclosed ground: the free, non-rock ground points the map border cannot reach over free ground. A ground
            // block, a column, a stair, a gate or a gatehouse (a closed door) closes the way, like the walls the enemy must break.
            QuadTopology topology = _castle.Topology;
            int count = topology.VertexCount;
            var closed = new bool[count];
            for (int v = 0; v < count; v++)
            {
                var ground = new VertexAddress(v, 0);
                if (_castle.Contains(ground) || _castle.IsColumn(ground) || _castle.IsStair(ground)) { closed[v] = true; continue; }
                if (VertexClassifier.IsGateway(_castle.Classify(ground))) { closed[v] = true; gates++; }
            }
            var reached = new bool[count];
            var frontier = new Queue<int>();
            for (int v = 0; v < count; v++)
                if (topology.IsBorderVertex(v) && !closed[v]) { reached[v] = true; frontier.Enqueue(v); }
            while (frontier.Count > 0)
                foreach (int next in topology.GetVertexNeighbors(frontier.Dequeue()))
                    if (!closed[next] && !reached[next]) { reached[next] = true; frontier.Enqueue(next); }
            int enclosed = 0;
            for (int v = 0; v < count; v++)
                if (!closed[v] && !reached[v] && !_castle.IsRock(v)) enclosed++;

            _towers = towers.ToString();
            _walls = walls.ToString();
            _houses = houses.ToString();
            _gates = gates.ToString();
            _columns = _castle.Columns.Count.ToString();
            _blocks = total.ToString();
            _highest = highest.ToString();
            _enclosed = enclosed.ToString();
        }

        // The last wave's numbers as text; rebuilt only when one of them changes.
        private void RefreshWaveText()
        {
            int killed = _director.WalkersKilled;
            int lost = _director.PiecesLost;
            int sector = -1;
            if (_director.TryGetAttackDirection(_castle.KeepVertex.VertexIndex, out Vector2 from))
            {
                float angle = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg;
                sector = Mathf.RoundToInt((angle + FullTurnDegrees) / (FullTurnDegrees / CompassSectors)) % CompassSectors;
            }
            if (killed == _killedShown && lost == _lostShown && sector == _hitSector) return;
            _killedShown = killed;
            _lostShown = lost;
            _hitSector = sector;
            _killed = killed.ToString();
            _lost = lost.ToString();
            _hitFrom = sector < 0 ? "not hit" : ClayUi.Tuning.StatsCompass[sector];
        }

        private void OnGUI()
        {
            s_rect = Rect.zero;
            s_openRect = Rect.zero;
            if (_ui == null || _castle == null || !Visible) return;

            // Grid edges from the map border to the keep, or no route at all when water leaves no way in (story 029).
            int steps = _director.CutOffByWater ? NoRoute : _director.CurrentPath.Steps.Count - 1;
            if (steps != _routeSteps)
            {
                _routeSteps = steps;
                _route = steps == NoRoute ? "none" : steps.ToString();
            }

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float line = ClayUi.S(ClayUi.Tuning.SmallLine);
            float width = ClayUi.S(ClayUi.Tuning.StatsWidth);
            float header = ClayUi.S(ClayUi.Tuning.StatsHeaderHeight);
            const int rows = 9;
            const int waveRows = 3;
            float openHeight = pad * 2f + header + gap + rows * line +
                (_waveFought ? gap + ClayUi.S(ClayUi.Tuning.BodyLine) + waveRows * line : 0f);
            float margin = ClayUi.S(ClayUi.Tuning.Margin);
            s_openRect = new Rect(Screen.width - margin - width, Screen.height - margin - openHeight, width, openHeight);
            bool collapsed = _collapsed || FoldRequested;
            float height = collapsed ? header : openHeight;
            var panel = new Rect(Screen.width - ClayUi.S(ClayUi.Tuning.Margin) - width,
                Screen.height - ClayUi.S(ClayUi.Tuning.Margin) - height, width, height);
            s_rect = panel;

            if (collapsed)
            {
                if (_ui.Button(panel, "stats-toggle", "Show castle stats", "T", false)) _collapsed = false;
                return;
            }
            if (_dirty) Recount();
            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);
            float x = panel.x + pad;
            float inner = panel.width - pad * 2f;
            float y = panel.y + pad;
            if (_ui.Button(new Rect(x, y, inner, header), "stats-toggle", "Hide castle stats", "T", false))
                _collapsed = true;
            y += header + gap;

            y = Row(x, y, inner, "Towers", _towers, ClayIcon.Action, ClayUi.Tuning.EmberGold);
            y = Row(x, y, inner, "Walls", _walls);
            y = Row(x, y, inner, "Houses", _houses);
            y = Row(x, y, inner, "Gates and gatehouses", _gates);
            y = Row(x, y, inner, "Columns", _columns);
            y = Row(x, y, inner, "Total blocks", _blocks);
            y = Row(x, y, inner, "Highest level", _highest);
            y = Row(x, y, inner, "Enclosed ground (points)", _enclosed);
            y = Row(x, y, inner, "Enemy route (steps)", _route, ClayIcon.Threat, ClayUi.Tuning.SiegeIndigo);
            if (!_waveFought) return;

            RefreshWaveText();
            float body = ClayUi.S(ClayUi.Tuning.BodyLine);
            _ui.Label(new Rect(x, y + gap, inner, body), "Last wave", ClayText.Strong, ClayUi.Tuning.KilnInk);
            y += gap + body;
            y = Row(x, y, inner, "Walkers killed", _killed, ClayIcon.Threat, ClayUi.Tuning.SiegeIndigo);
            y = Row(x, y, inner, "Blocks lost", _lost);
            Row(x, y, inner, "Keep hit from", _hitFrom, ClayIcon.Threat, ClayUi.Tuning.SiegeIndigo);
        }

        // One stat line: an optional stamp, the label and the value on the right, in Kiln Ink. Returns the y of the next line.
        private float Row(float x, float y, float width, string label, string value, ClayIcon? icon = null,
            Color iconColor = default)
        {
            float line = ClayUi.S(ClayUi.Tuning.SmallLine);
            float size = ClayUi.S(ClayUi.Tuning.StatsIconSize);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            if (icon.HasValue)
                _ui.Icon(new Rect(x, y + (line - size) * 0.5f, size, size), icon.Value, iconColor);
            float textX = x + size + gap;
            _ui.Label(new Rect(textX, y, width - size - gap, line), label, ClayText.Small, ClayUi.Tuning.KilnInk);
            _ui.Label(new Rect(textX, y, width - size - gap, line), value, ClayText.Small, ClayUi.Tuning.KilnInk,
                TextAnchor.MiddleRight);
            return y + line;
        }
    }
}
