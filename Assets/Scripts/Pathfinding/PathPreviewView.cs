using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using CastleArchitect.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// Enemy path preview during Build (story 014, brief building-tool item 12; art bible 4.3 and 4.4): the route
    /// <see cref="EnemyPathfinder"/> finds for the current castle, drawn on the ground as a thin dotted Siege Indigo line at
    /// reduced opacity. Story 075: it draws one route per side the next wave's groups come from (<see cref="SiegeDirector.RouteFrom"/>;
    /// a column from any side is <see cref="EnemyPathTracker.Current"/>), and runs no pathfinding of its own. Where a route has to break something, a breach stamp (a ring with a
    /// wedge pointing the way the route arrives) marks the first such point: a gate, which the line goes through, or any other
    /// block (wall, tower, house, column), where the line ends because the wave has to break it. While a closed wall with no
    /// gate shuts the keep in (story 081), a plain ring of the same look sits on top of each of its blocks.
    /// Shown only in Build with no end screen up, and only while <see cref="Enabled"/> (on by default; the HUD button and
    /// <see cref="ToggleKey"/> flip it). The mesh is rebuilt only when the route changed, at most once per frame, so a paint
    /// stroke (one route change per painted point) draws the current route and never one through a block.
    /// Look values come from <c>SiegeLookData.json</c>, group <c>path_preview</c>.
    /// </summary>
    public sealed class PathPreviewView : MonoBehaviour
    {
        /// <summary>The key that shows or hides the preview.</summary>
        public const UnityEngine.InputSystem.Key ToggleKey = UnityEngine.InputSystem.Key.P;

        private const float WedgeBack = 0.5f, WedgeHalfWidth = 0.6f; // wedge proportions, as fractions of its length

        private SiegeDirector _director;
        private EnemyPathTracker _tracker;
        private GridData _grid;
        private SiegeLookSettings.PathPreviewLook _look;
        private Transform _root;
        private Mesh _lineMesh, _stampMesh, _climberMesh;
        private Material _lineMaterial, _stampMaterial, _climberMaterial;
        private readonly List<Vector3> _lineVertices = new List<Vector3>();
        private readonly List<int> _lineTriangles = new List<int>();
        private readonly List<Vector3> _stampVertices = new List<Vector3>();
        private readonly List<int> _stampTriangles = new List<int>();
        private readonly List<Vector3> _climberVertices = new List<Vector3>();
        private readonly List<int> _climberTriangles = new List<int>();
        // Story 075: the sides of the next wave's groups (one route each), as asked this frame and as last drawn, with the climbers'
        // route drawn for each drawn side (null for none) and each route's stamp point (-1 for none).
        private readonly List<int> _sides = new List<int>();
        private readonly List<int> _drawnSides = new List<int>();
        private readonly List<EnemyPath> _drawnClimberRoutes = new List<EnemyPath>();
        private readonly List<int> _stampPoints = new List<int>();
        private bool _dirty = true;
        private bool _shown;

        /// <summary>
        /// Story 073 AC-2: how many route points the last redraw drew of the climbers' routes (the second line, over the walls), summed
        /// over the sides drawn (story 075); 0 when it drew none: the next wave has no climbers, or they take the walkers' route.
        /// </summary>
        public int DrawnClimberSteps { get; private set; }

        /// <summary>
        /// Story 075 AC-4: how many walkers' routes the last redraw drew: one per side the next wave's groups come from (groups on one side
        /// share a route; "any side" is the route of <see cref="EnemyPathTracker.Current"/>).
        /// </summary>
        public int DrawnRoutes => _drawnSides.Count;

        /// <summary>Story 075: the sides of the routes the last redraw drew, in group order (<see cref="BoardSides.Any"/> for any side).</summary>
        public IReadOnlyList<int> DrawnSides => _drawnSides;

        /// <summary>Story 075: the breach stamp point of each route the last redraw drew, in the order of <see cref="DrawnSides"/>; -1 for none.</summary>
        public IReadOnlyList<int> StampVertices => _stampPoints;

        /// <summary>Whether the player wants the preview. On by default; it still hides itself outside Build.</summary>
        public bool Enabled { get; private set; } = true;

        /// <summary>Whether the line is on screen right now.</summary>
        public bool IsShown => _shown;

        /// <summary>
        /// Where the last redraw put the breach stamp of the first route drawn: the grid point of the block the route breaks, or -1 for
        /// none. Every route's stamp is in <see cref="StampVertices"/>.
        /// </summary>
        public int StampVertex { get; private set; } = -1;

        /// <summary>How many blocks of a closed wall with no gate the last redraw marked with a ring (story 081).</summary>
        public int RingMarks { get; private set; }

        /// <summary>How many route points the last redraw drew of the first route (the route up to the stamp when it ends at a wall).</summary>
        public int DrawnSteps { get; private set; }

        /// <summary>Start following <paramref name="tracker"/> and draw under <paramref name="gridTransform"/>.</summary>
        public void Begin(SiegeDirector director, EnemyPathTracker tracker, Transform gridTransform, GridData grid,
            SiegeLookSettings.PathPreviewLook look)
        {
            _director = director;
            _tracker = tracker;
            _grid = grid;
            _look = look;
            _root = new GameObject("Enemy Path Preview").transform;
            _root.SetParent(gridTransform, false);
            _lineMesh = NewMesh("Path preview line");
            _stampMesh = NewMesh("Path preview stamp");
            _lineMaterial = MakeMaterial("Path preview line", look.line_alpha, (int)RenderQueue.Transparent + 3);
            _stampMaterial = MakeMaterial("Path preview stamp", look.stamp_alpha, (int)RenderQueue.Transparent + 4);
            _climberMesh = NewMesh("Path preview climber line");
            _climberMaterial = MakeMaterial("Path preview climber line", look.line_alpha, (int)RenderQueue.Transparent + 3, look.ClimberLineColour);
            AddPart("Path preview line", _lineMesh, _lineMaterial);
            AddPart("Path preview stamp", _stampMesh, _stampMaterial);
            AddPart("Path preview climber line", _climberMesh, _climberMaterial);
            _root.gameObject.SetActive(false);
            _tracker.PathChanged += OnPathChanged;
        }

        /// <summary>Flip <see cref="Enabled"/> (the HUD button and the P key).</summary>
        public void Toggle() => Enabled = !Enabled;

        private void OnPathChanged(EnemyPath path) => _dirty = true;

        // Story 061: the front end disables this view while Title is up (the diorama shows no play layer); the line goes
        // with it, and Update shows it again when re-enabled.
        private void OnDisable()
        {
            if (_root != null) _root.gameObject.SetActive(false);
            _shown = false;
        }

        private void OnDestroy()
        {
            if (_tracker != null) _tracker.PathChanged -= OnPathChanged;
            if (_lineMesh != null) Destroy(_lineMesh);
            if (_stampMesh != null) Destroy(_stampMesh);
            if (_lineMaterial != null) Destroy(_lineMaterial);
            if (_stampMaterial != null) Destroy(_stampMaterial);
            if (_climberMesh != null) Destroy(_climberMesh);
            if (_climberMaterial != null) Destroy(_climberMaterial);
            if (_root != null) Destroy(_root.gameObject);
        }

        private void Update()
        {
            bool visible = Enabled && _director.Phases.Current == GamePhase.Build && _director.EndState == SiegeEndState.None;
            if (visible != _shown)
            {
                _shown = visible;
                _root.gameObject.SetActive(visible);
                if (visible) _dirty = true; // the castle may have changed while the preview was hidden
            }
            // Story 073: the climbers' route comes and goes with the next wave's mix and the climb limit, not only with the castle.
            // Story 075: so do the next wave's sides, with its formation and the attack sides.
            if (visible && !_dirty)
            {
                AskSides();
                if (_sides.Count != _drawnSides.Count) _dirty = true;
                for (int i = 0; i < _sides.Count && !_dirty; i++)
                    if (_sides[i] != _drawnSides[i] || !ReferenceEquals(_director.ClimberRouteFrom(_sides[i]), _drawnClimberRoutes[i])) _dirty = true;
            }
            if (visible && _dirty) Rebuild();
        }

        // The sides of the next wave's groups into _sides; any side when the director has none to give yet.
        private void AskSides()
        {
            _director.GetNextWaveSides(_sides);
            if (_sides.Count == 0) _sides.Add(BoardSides.Any);
        }

        /// <summary>
        /// Rebuild the line and stamp meshes: one route per side the next wave comes from (story 075; any side is
        /// <see cref="EnemyPathTracker.Current"/>). Called by Update when a route changed; public so the validation stage can time it.
        /// Allocates nothing once the lists have grown.
        /// </summary>
        public void Rebuild()
        {
            _dirty = false;
            _lineVertices.Clear();
            _lineTriangles.Clear();
            _stampVertices.Clear();
            _stampTriangles.Clear();
            _climberVertices.Clear();
            _climberTriangles.Clear();
            DrawnClimberSteps = 0;
            AskSides();
            _drawnSides.Clear();
            _drawnClimberRoutes.Clear();
            _stampPoints.Clear();
            VertexCastleState castle = _director.Placement.VertexState;
            for (int i = 0; i < _sides.Count; i++)
            {
                _drawnSides.Add(_sides[i]);
                int stamp = AddRoute(_director.RouteFrom(_sides[i]).Steps, castle, out int drawn);
                _stampPoints.Add(stamp);
                if (i == 0)
                {
                    StampVertex = stamp;
                    DrawnSteps = drawn;
                }
                EnemyPath climber = _director.ClimberRouteFrom(_sides[i]);
                _drawnClimberRoutes.Add(climber);
                if (climber != null) AddClimberLine(climber, castle);
            }
            IReadOnlyList<int> ring = _director.ClosedWallRing; // story 081: a closed wall with no gate, ringed once whatever the routes
            foreach (int vertex in ring) AddRingMark(vertex);
            RingMarks = ring.Count;
            Upload(_lineMesh, _lineVertices, _lineTriangles);
            Upload(_stampMesh, _stampVertices, _stampTriangles);
            Upload(_climberMesh, _climberVertices, _climberTriangles);
        }

        // One walkers' route: its dashed line, and its breach stamp when it breaks something. Returns the stamp point (-1 for none) and
        // gives the points drawn.
        private int AddRoute(IReadOnlyList<PathStep> steps, VertexCastleState castle, out int drawn)
        {
            int last = steps.Count - 1;
            int stampIndex = -1;
            for (int i = 0; i < steps.Count; i++)
                if (steps[i].MustBreak) { stampIndex = i; break; }
            // A gate, gatehouse or drawbridge is walked through (the wave breaks it on the way); any other block ends the route there.
            if (stampIndex >= 0 && steps[stampIndex].Kind != PathCellKind.Gate && steps[stampIndex].Kind != PathCellKind.Drawbridge &&
                steps[stampIndex].Kind != PathCellKind.Gatehouse) last = stampIndex;
            // Story 029: when water leaves no way in, the route is drawn as far as the bank; enemies never enter the water.
            for (int i = 1; i <= last; i++)
                if (!castle.WaterAllowsStep(steps[i - 1].VertexIndex, steps[i].VertexIndex)) last = i - 1;
            if (stampIndex > last) stampIndex = -1;
            drawn = last + 1;

            AddDashedLine(steps, last, _lineVertices, _lineTriangles);
            if (stampIndex < 0) return -1;
            AddStamp(steps, stampIndex);
            return steps[stampIndex].VertexIndex;
        }

        // Story 073 AC-2: the climbers' route as a second dotted line in its own colour, over the top of each wall it climbs, as far as
        // the walkers' line would go (to the first block it breaks that is not a gate, and never into water). No stamp of its own.
        private void AddClimberLine(EnemyPath route, VertexCastleState castle)
        {
            IReadOnlyList<PathStep> steps = route.Steps;
            int last = steps.Count - 1;
            for (int i = 0; i < steps.Count; i++)
                if (steps[i].MustBreak && steps[i].Kind != PathCellKind.Gate && steps[i].Kind != PathCellKind.Drawbridge &&
                    steps[i].Kind != PathCellKind.Gatehouse) { last = i; break; }
            for (int i = 1; i <= last; i++)
                if (!castle.WaterAllowsStep(steps[i - 1].VertexIndex, steps[i].VertexIndex)) { last = i - 1; break; }
            DrawnClimberSteps += last + 1;
            AddDashedLine(steps, last, _climberVertices, _climberTriangles);
        }

        // On the ground at the point, or for a climbed point (story 073) on top of the wall.
        private Vector3 PointOf(PathStep step)
        {
            Vector2 point = _grid.Vertices[step.VertexIndex];
            float wall = step.ClimbLevels * _director.Placement.BlockHeight;
            return new Vector3(point.x, step.GroundLevel * _grid.TerrainLevelHeight + wall + _look.ground_lift, point.y);
        }

        // Dashes along the polyline steps[0..last] into the given mesh lists; the dash phase carries on across corners.
        private void AddDashedLine(IReadOnlyList<PathStep> steps, int last, List<Vector3> vertices, List<int> triangles)
        {
            float period = _look.dash_length + _look.dash_gap;
            float phase = 0f;
            float half = _look.line_width * 0.5f;
            for (int i = 1; i <= last; i++)
            {
                Vector3 from = PointOf(steps[i - 1]), to = PointOf(steps[i]);
                if (steps[i - 1].Kind == PathCellKind.Drawbridge || steps[i].Kind == PathCellKind.Drawbridge)
                {
                    // Story 029: level above the deck all the way, which reaches a little over both banks.
                    from.y += CastleArchitect.Siege.MoatView.DeckHeight;
                    to.y += CastleArchitect.Siege.MoatView.DeckHeight;
                }
                float length = Vector3.Distance(from, to);
                if (length <= 0f) continue;
                Vector3 along = (to - from) / length;
                Vector3 side = new Vector3(-along.z, 0f, along.x).normalized * half;
                float at = 0f;
                while (at < length)
                {
                    bool dash = phase < _look.dash_length;
                    float run = Mathf.Min((dash ? _look.dash_length : period) - phase, length - at);
                    if (dash) AddQuad(from + along * at, from + along * (at + run), side, vertices, triangles);
                    at += run;
                    phase += run;
                    if (phase >= period - 1e-5f) phase = 0f;
                }
            }
        }

        private static void AddQuad(Vector3 a, Vector3 b, Vector3 side, List<Vector3> vertices, List<int> triangles)
        {
            int start = vertices.Count;
            vertices.Add(a - side); vertices.Add(a + side);
            vertices.Add(b - side); vertices.Add(b + side);
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start + 2); triangles.Add(start + 1); triangles.Add(start + 3);
        }

        // A ring round the broken block's point and a wedge inside it pointing the way the route arrives (art bible 4.3:
        // the wedge is the non-colour backup of threat).
        private void AddStamp(IReadOnlyList<PathStep> steps, int index)
        {
            Vector3 centre = PointOf(steps[index]);
            centre.y += StackHeight(steps[index].VertexIndex) + _look.ground_lift; // on top of the block, above the line it ends on
            Vector3 from = index > 0 ? PointOf(steps[index - 1]) : PointOf(steps[Mathf.Min(1, steps.Count - 1)]);
            Vector3 toward = index > 0 ? centre - from : from - centre;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 1e-8f ? toward.normalized : Vector3.forward;
            Vector3 across = new Vector3(-toward.z, 0f, toward.x);

            float inner = AddRing(centre);
            float length = inner * _look.stamp_wedge_size;
            int wedge = _stampVertices.Count;
            _stampVertices.Add(centre + toward * length);
            _stampVertices.Add(centre - toward * length * WedgeBack + across * length * WedgeHalfWidth);
            _stampVertices.Add(centre - toward * length * WedgeBack - across * length * WedgeHalfWidth);
            _stampTriangles.Add(wedge); _stampTriangles.Add(wedge + 1); _stampTriangles.Add(wedge + 2);
        }

        // The stamp's ring round `centre`, flat; returns its inner radius.
        private float AddRing(Vector3 centre)
        {
            float outer = _look.stamp_radius;
            float inner = Mathf.Max(0f, outer - _look.stamp_ring_width);
            int segments = _look.stamp_segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = 2f * Mathf.PI * i / segments, a1 = 2f * Mathf.PI * (i + 1) / segments;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                int start = _stampVertices.Count;
                _stampVertices.Add(centre + d0 * inner); _stampVertices.Add(centre + d0 * outer);
                _stampVertices.Add(centre + d1 * inner); _stampVertices.Add(centre + d1 * outer);
                _stampTriangles.Add(start); _stampTriangles.Add(start + 1); _stampTriangles.Add(start + 2);
                _stampTriangles.Add(start + 2); _stampTriangles.Add(start + 1); _stampTriangles.Add(start + 3);
            }
            return inner;
        }

        // Story 081: a plain ring (no wedge: nothing is broken here) on top of a block of the closed wall that needs a gate.
        private void AddRingMark(int vertex)
        {
            Vector2 point = _grid.Vertices[vertex];
            int ground = _director.Placement.VertexState.GroundLevel(vertex);
            var centre = new Vector3(point.x, ground * _grid.TerrainLevelHeight + _look.ground_lift, point.y);
            centre.y += StackHeight(vertex) + _look.ground_lift;
            AddRing(centre);
        }

        // Height of the blocks standing on a point above its ground. A gate is an empty point between walls, so it takes the
        // tallest stack among its neighbours: the stamp then sits on top of the wall line it opens.
        private float StackHeight(int vertex)
        {
            VertexCastleState castle = _director.Placement.VertexState;
            if (castle.IsDrawbridge(new VertexAddress(vertex, 0))) return CastleArchitect.Siege.MoatView.DeckHeight;
            int top = TopLevelCount(castle, vertex);
            if (top == 0)
                foreach (int next in castle.Topology.GetVertexNeighbors(vertex))
                    top = Mathf.Max(top, TopLevelCount(castle, next));
            return top * _director.Placement.BlockHeight;
        }

        private static int TopLevelCount(VertexCastleState castle, int vertex)
        {
            int count = 0;
            for (int level = 0; level < castle.LevelCap; level++)
                if (castle.Contains(new VertexAddress(vertex, level))) count = level + 1;
            return count;
        }

        private static void Upload(Mesh mesh, List<Vector3> vertices, List<int> triangles)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        private static Mesh NewMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            return mesh;
        }

        private void AddPart(string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(_root, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Unlit, transparent Siege Indigo (or `colour`), no depth write, drawn on both sides (as the range rings are).
        private static Material MakeMaterial(string name, float alpha, int queue, Color? colour = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) throw new System.InvalidOperationException("URP Unlit shader is missing from this build.");
            Color color = colour ?? ClayUi.Tuning.SiegeIndigo;
            color.a = Mathf.Clamp01(alpha);
            var material = new Material(shader) { name = name, color = color };
            material.SetFloat("_Surface", 1f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetInt("_ZWrite", 0);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.renderQueue = queue;
            return material;
        }
    }
}
