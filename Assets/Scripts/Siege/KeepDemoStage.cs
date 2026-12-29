using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot and validation aid for story 023 (<c>design/game-brief.md</c>, the growing keep), started by
    /// <see cref="SiegeDirector"/> for <c>--keep-demo 1|2|max</c> and <c>--keep-validate &lt;log path&gt;</c>. The demo clears the
    /// castle, builds exactly enough ground blocks, on the points farthest from the keep, through <see cref="VertexCastleState.ApplyEdits"/>,
    /// for the keep to have that many storeys, and frames the keep in Build. The validation writes PASS or FAIL lines
    /// and a final RESULT line for the story's rules.
    /// Story 049 adds the views of the bevelled keep: <c>--keep-demo 3|4</c>, and <c>wall</c> (walls one level lower than, level with and taller
    /// than a three-storey keep), <c>house</c> (a house beside it), <c>ring</c> (fully surrounded), <c>top</c> (a block on the top storey) and
    /// <c>castle</c> (houses round the keep, a wall ring and free towers), and <c>gate</c> (a gate two steps away, seen from behind it, which the
    /// keep's door faces). <c>--keep-camera yaw,pitch,distance</c> overrides the framing and
    /// <c>--keep-walls-off</c> turns the authored walls off in memory, so the same staging shows the keep as before story 049.
    /// </summary>
    public sealed class KeepDemoStage : MonoBehaviour
    {
        private const int SettleFrames = 5;
        private const float MarksWaitLimit = 60f;  // seconds the --keep-siege log waits for the damage marks
        private static readonly float[] MarkLogTimes = { 1f, 4f }; // seconds after the staging the --keep-siege log describes the keep's mark
        private const float CameraDistance = 3.4f, CameraPitch = 22f, CameraYaw = 35f; // framing, not gameplay
        private const float FractionTolerance = 1e-4f;
        private const float DamagedFraction = 0.6f;     // keep health fraction carried through the storey changes
        private const int TowerBlocks = 3;              // blocks of the validation's tall tower
        private const int BlockedLevel = 1; // the level above the keep's own block, which the validation fills
        private const int BlockedStoreyLevel = 2; // the level above the keep's second storey, which the "blocked" demo fills
        private const int TowerDemoBlocks = 4;     // blocks of the "tower" demo's tower
        private const float FillerDistance = 1.5f; // grid-space distance from the keep of the demo's filler blocks

        private SiegeDirector _director;
        private string _demo, _logPath;
        private VertexCastleState _castle;
        private HealthModel _health;
        private string _typeId;
        private readonly List<int> _sites = new List<int>();
        private int _placed, _nearSite;
        private GridData _grid;
        private Transform _gridTransform;
        private readonly StringBuilder _log = new StringBuilder();
        private bool _allPassed = true;
        private Vector2? _stagedFrom; // story 049: the grid direction a staging is best seen from, or null for the default yaw

        /// <summary>Stage <paramref name="demo"/> ("1", "2" or "max", null for none) and, when <paramref name="logPath"/> is set, validate.</summary>
        public void Begin(SiegeDirector director, string demo, string logPath)
        {
            _director = director;
            _demo = demo;
            _logPath = logPath;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            _castle = _director.Placement.VertexState;
            _health = _director.Health;
            GridRenderer gridRenderer = FindFirstObjectByType<GridRenderer>();
            _grid = gridRenderer.Data;
            _gridTransform = gridRenderer.transform;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != _castle.KeepTypeId) { _typeId = definition.Id; break; }
            FindSites();
            ClearCastle();
            if (_logPath != null) Validate();
            if (_demo == null) yield break;

            KeepSettings rules = _health.KeepRules;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--keep-walls-off") >= 0) AuthoredWallsOff();
            // "tower" keeps one storey (no filler); "blocked" has the filler for the max and a block the keep cannot grow past.
            int storeys = _demo == "max" || _demo == "blocked" || _demo == "castle" ? rules.MaxStoreys : _demo == "wall" ? 3 :
                _demo == "house" || _demo == "ring" || _demo == "top" || _demo == "gate" ? 2 : int.TryParse(_demo, out int asked) ? Mathf.Clamp(asked, 1, rules.MaxStoreys) : 1;
            float distance = CameraDistance, yaw = CameraYaw;
            if (!StageStory049(storeys, ref distance)) SetBlocks((storeys - 1) * rules.StoreyBlocks);
            Vector2 focus = _grid.Vertices[_castle.KeepVertex.VertexIndex];
            if (_stagedFrom.HasValue)
            {
                Vector3 from = _gridTransform.TransformDirection(new Vector3(_stagedFrom.Value.x, 0f, _stagedFrom.Value.y));
                yaw = Mathf.Atan2(-from.x, -from.z) * Mathf.Rad2Deg;
            }
            if (_demo == "tower")
            {
                // The nearest free point is the tower's: the keep and the tower side by side, seen from the side.
                int site = _nearSite;
                for (int level = 0; level < TowerDemoBlocks; level++)
                    _castle.TryPlace(new VertexAddress(site, level), _typeId, 0);
                Vector2 between = _grid.Vertices[site] - focus;
                focus += between * 0.5f;
                distance += between.magnitude;
                Vector3 side = _gridTransform.TransformDirection(new Vector3(-between.y, 0f, between.x));
                yaw = Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg;
            }
            else if (_demo == "blocked") StageBlocked();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            Frame(focus, distance, yaw);
            var castleView = FindFirstObjectByType<DualCastleView>();
            string door = castleView != null && castleView.TryGetKeepDoorSide(out int doorSide) ? ", door side " + doorSide : "";
            Debug.Log("[keep-demo] " + _demo + ": keep storeys " + _health.KeepStoreys + ", blocks " + (CountBlocks() - 1) + door);
            // Story 049: "--keep-siege wave|chip|crack|win|lose" puts the staged keep in the wave, damaged (struck from the camera's side) or in Win or Lose.
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "--keep-siege");
            if (at < 0 || at + 1 >= args.Length) yield break;
            Vector3 toCamera = _gridTransform.InverseTransformDirection(Camera.main.transform.position - _gridTransform.TransformPoint(new Vector3(focus.x, 0f, focus.y)));
            _director.StageKeepSiege(args[at + 1], new Vector2(toCamera.x, toCamera.z));
            float staged = Time.realtimeSinceStartup;
            for (int i = 0; i < SettleFrames; i++) yield return null;
            Debug.Log("[keep-demo] siege look " + args[at + 1] + ": keep health " + _health.FractionAt(_castle.KeepVertex).ToString("F2") + ", end state " + _director.EndState);
            // How long the damage marks wait for their face searches (story 050) after the staged damage.
            var damageView = FindFirstObjectByType<HealthDamageView>();
            while (damageView != null && damageView.Behind > 0 && Time.realtimeSinceStartup - staged < MarksWaitLimit) yield return null;
            Debug.Log("[keep-demo] marks drawn " + (Time.realtimeSinceStartup - staged).ToString("F2") + " s after the staging" +
                (damageView != null && damageView.Behind > 0 ? ", " + damageView.Behind + " searches still waiting" : "") + "; keep health " +
                _health.FractionAt(_castle.KeepVertex).ToString("F2") + ", end state " + _director.EndState + ", phase " + _director.Phases.Current +
                (_director.LastStartRefusal != null ? ", wave refused: " + _director.LastStartRefusal : ""));
            // What stands drawn on the keep a while after the staging: its mark's parts, and the sides story 050 left without a mark.
            foreach (float at2 in MarkLogTimes)
            {
                while (Time.realtimeSinceStartup - staged < at2) yield return null;
                Debug.Log("[keep-demo] at " + at2 + " s: " + DescribeKeepMark(damageView));
            }
        }

        // Story 049: the stagings round the keep, then filler blocks far from it until the keep has `storeys` storeys. False for the
        // stagings of story 023, which it leaves alone.
        private bool StageStory049(int storeys, ref float distance)
        {
            if (_demo != "wall" && _demo != "house" && _demo != "ring" && _demo != "top" && _demo != "castle" && _demo != "gate") return false;
            VertexAddress keep = _castle.KeepVertex;
            Dictionary<int, int> steps = StepsFromKeep();
            int[] around = _castle.Topology.GetVertexNeighbors(keep.VertexIndex);
            var edits = new List<VertexEdit>();
            void Column(int point, int levels)
            {
                for (int level = 0; level < levels; level++) edits.Add(VertexEdit.Place(new VertexAddress(point, level), _typeId, 0));
            }
            bool Free(int point) => !_castle.Topology.IsBorderVertex(point) && !_castle.IsRock(point) && !_castle.IsWater(point);
            int reach = 1;
            switch (_demo)
            {
                case "wall":
                    // Three straight walls out from every other neighbour: one level lower than the keep, level with it, and taller.
                    int[] heights = { storeys - 1, storeys, storeys + 1 };
                    for (int i = 0, used = 0; i < around.Length && used < heights.Length; i++)
                    {
                        if (!Free(around[i])) continue;
                        int previous = keep.VertexIndex, point = around[i];
                        for (int k = 0; k < 3 && point >= 0; k++)
                        {
                            Column(point, heights[used]);
                            int next = Straightest(previous, point);
                            previous = point;
                            point = next;
                        }
                        used++;
                        i++; // skip the next neighbour, so the walls do not touch each other
                    }
                    reach = 3;
                    break;
                case "house":
                    // The first free neighbour with every one of its own neighbours filled is a house; the keep counts as one of them.
                    foreach (int point in around)
                    {
                        if (!Free(point)) continue;
                        Column(point, 2);
                        foreach (int other in _castle.Topology.GetVertexNeighbors(point))
                            if (other != keep.VertexIndex && Free(other)) Column(other, 1);
                        break;
                    }
                    reach = 2;
                    break;
                case "ring":
                    foreach (int point in around) if (Free(point)) Column(point, 2);
                    break;
                case "top":
                    // A block on the keep's top storey, held up by a column of blocks on a neighbour.
                    foreach (int point in around)
                    {
                        if (!Free(point)) continue;
                        Column(point, keep.Level + storeys + 1);
                        break;
                    }
                    edits.Add(VertexEdit.Place(new VertexAddress(keep.VertexIndex, keep.Level + storeys), _typeId, 0));
                    break;
                case "gate":
                    // A gate two steps from the keep: two short walls on opposite sides of an empty point, none touching the keep.
                    foreach (KeyValuePair<int, int> point in steps)
                    {
                        if (point.Value != 2 || !Free(point.Key)) continue;
                        int[] ring = _castle.Topology.GetVertexNeighbors(point.Key);
                        int first = -1, second = -1;
                        for (int i = 0; i < ring.Length && second < 0; i++)
                        {
                            if (!steps.TryGetValue(ring[i], out int a) || a < 2 || !Free(ring[i])) continue;
                            int j = (i + ring.Length / 2) % ring.Length;
                            if (ring.Length < 4 || !steps.TryGetValue(ring[j], out int b) || b < 2 || !Free(ring[j])) continue;
                            first = ring[i];
                            second = ring[j];
                        }
                        if (second < 0) continue;
                        foreach (int end in new[] { first, second })
                        {
                            Column(end, 1);
                            int beyond = Straightest(point.Key, end);
                            if (beyond >= 0 && Free(beyond)) Column(beyond, 1);
                        }
                        _stagedFrom = _grid.Vertices[point.Key] - _grid.Vertices[keep.VertexIndex];
                        Debug.Log("[keep-demo] gate at point " + point.Key);
                        break;
                    }
                    reach = 3;
                    break;
                case "castle":
                    // Houses all round the keep (every point one step away), a wall ring two steps away, free towers four steps away.
                    foreach (KeyValuePair<int, int> point in steps)
                    {
                        if (!Free(point.Key)) continue;
                        if (point.Value == 1 || point.Value == 2) Column(point.Key, 2);
                        else if (point.Value == 4 && point.Key % 5 == 0) Column(point.Key, 3);
                    }
                    reach = 4;
                    break;
            }
            _castle.ApplyEdits(edits);
            // Filler, far enough away not to touch the staging.
            foreach (int site in _sites)
            {
                if (_health.KeepStoreys >= storeys) break;
                if (!steps.TryGetValue(site, out int step) || step < reach + 3 || _castle.Contains(new VertexAddress(site, 0))) continue;
                bool alone = true;
                foreach (int other in _castle.Topology.GetVertexNeighbors(site)) alone &= !_castle.Contains(new VertexAddress(other, 0));
                if (alone) _castle.TryPlace(new VertexAddress(site, 0), _typeId, 0);
            }
            distance += reach * 0.5f;
            return true;
        }

        // Grid steps from the keep's point to every point.
        private Dictionary<int, int> StepsFromKeep()
        {
            var steps = new Dictionary<int, int> { { _castle.KeepVertex.VertexIndex, 0 } };
            var queue = new Queue<int>();
            queue.Enqueue(_castle.KeepVertex.VertexIndex);
            while (queue.Count > 0)
            {
                int point = queue.Dequeue();
                foreach (int next in _castle.Topology.GetVertexNeighbors(point))
                    if (!steps.ContainsKey(next))
                    {
                        steps.Add(next, steps[point] + 1);
                        queue.Enqueue(next);
                    }
            }
            return steps;
        }

        // The neighbour of `point` that goes on most nearly in the direction from `previous` to `point`; -1 on the border.
        private int Straightest(int previous, int point)
        {
            Vector2 heading = (_grid.Vertices[point] - _grid.Vertices[previous]).normalized;
            int best = -1;
            float bestDot = 0.5f;
            foreach (int next in _castle.Topology.GetVertexNeighbors(point))
            {
                float dot = Vector2.Dot((_grid.Vertices[next] - _grid.Vertices[point]).normalized, heading);
                if (dot > bestDot && !_castle.Topology.IsBorderVertex(next)) { bestDot = dot; best = next; }
            }
            return best;
        }

        // Story 049 capture hook: turns the authored walls off in the player (in memory only), as HouseRoofDemoStage's "--house-walls-off".
        private static void AuthoredWallsOff()
        {
            var view = FindFirstObjectByType<DualCastleView>();
            object set = typeof(DualCastleView).GetField("_wallModules", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(view);
            set?.GetType().GetField("_useAuthoredWall", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(set, false);
            Debug.Log("[keep-demo] authored walls off: " + (set != null));
        }

        // A stack on a neighbour of the keep's point holds a block on the keep's own point one level above the second storey,
        // so the 3rd storey cannot rise and the keep stops at 2.
        private void StageBlocked()
        {
            VertexAddress keep = _castle.KeepVertex;
            foreach (int neighbor in _castle.Topology.GetVertexNeighbors(keep.VertexIndex))
            {
                if (_castle.Topology.IsBorderVertex(neighbor) || _castle.IsRock(neighbor)) continue;
                for (int level = 0; level <= keep.Level + BlockedStoreyLevel; level++)
                    _castle.TryPlace(new VertexAddress(neighbor, level), _typeId, 0);
                break;
            }
            bool placed = _castle.TryPlace(new VertexAddress(keep.VertexIndex, keep.Level + BlockedStoreyLevel), _typeId, 0);
            Debug.Log("[keep-demo] blocked: block placed " + placed + ", keep storeys " + _health.KeepStoreys);
        }

        // Ground points a block can go on, at mid distance from the keep first (so the castle shows round the keep without
        // hiding it or sitting on the horizon).
        private void FindSites()
        {
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            int keep = _castle.KeepVertex.VertexIndex;
            Vector2 keepPoint = data.Vertices[keep];
            for (int vertex = 0; vertex < _castle.Topology.VertexCount; vertex++)
                if (vertex != keep && !_castle.Topology.IsBorderVertex(vertex) && !_castle.IsRock(vertex) &&
                    System.Array.IndexOf(_castle.Topology.GetVertexNeighbors(keep), vertex) < 0) _sites.Add(vertex);
            _nearSite = _sites[0];
            foreach (int site in _sites)
                if (Vector2.Distance(data.Vertices[site], keepPoint) < Vector2.Distance(data.Vertices[_nearSite], keepPoint)) _nearSite = site;
            _sites.Sort((a, b) => Mathf.Abs(Vector2.Distance(data.Vertices[a], keepPoint) - FillerDistance)
                .CompareTo(Mathf.Abs(Vector2.Distance(data.Vertices[b], keepPoint) - FillerDistance)));
        }

        private void ClearCastle()
        {
            var edits = new List<VertexEdit>();
            foreach (var block in _castle.Blocks)
                if (block.Value.TypeId != _castle.KeepTypeId) edits.Add(VertexEdit.Remove(block.Key));
            _castle.ApplyEdits(edits);
            _placed = 0;
        }

        // The castle holds exactly `count` ground blocks at the first sites (all in one undo step). Returns how many stand.
        private int SetBlocks(int count)
        {
            count = Mathf.Min(count, _sites.Count);
            var edits = new List<VertexEdit>();
            for (int i = _placed; i < count; i++) edits.Add(VertexEdit.Place(new VertexAddress(_sites[i], 0), _typeId, 0));
            for (int i = count; i < _placed; i++) edits.Add(VertexEdit.Remove(new VertexAddress(_sites[i], 0)));
            _castle.ApplyEdits(edits);
            _placed = count;
            return count;
        }

        // The keep and its pole fill the middle of the screen, clear of the top-left help panel and the top-right panel.
        // The keep's damage mark as drawn now: its name, and how many of its renderers are shown, by part name.
        private string DescribeKeepMark(HealthDamageView damageView)
        {
            VertexAddress keep = _castle.KeepVertex;
            string suffix = " " + keep.VertexIndex + ":" + keep.Level;
            GameObject root = GameObject.Find("Damage Marks");
            var text = new StringBuilder();
            if (root != null)
                foreach (Transform mark in root.transform)
                {
                    if (!mark.name.StartsWith("Damage ") || !mark.name.EndsWith(suffix)) continue;
                    var parts = new SortedDictionary<string, int>();
                    foreach (Renderer part in mark.GetComponentsInChildren<Renderer>(true))
                        if (part.enabled && part.gameObject.activeInHierarchy) { parts.TryGetValue(part.name, out int n); parts[part.name] = n + 1; }
                    text.Append(mark.name + (mark.gameObject.activeInHierarchy ? "" : " (hidden)") + ":");
                    foreach (var part in parts) text.Append(" " + part.Key + " x" + part.Value);
                    text.Append("; ");
                }
            if (text.Length == 0) text.Append("no mark on the keep; ");
            if (damageView != null) text.Append("sides skipped since bound " + string.Join(",", damageView.SkippedSides) + ", behind " + damageView.Behind);
            text.Append(", tier " + _health.TierAt(keep) + ", health " + _health.FractionAt(keep).ToString("F2"));
            return text.ToString();
        }

        private void Frame(Vector2 point, float distance, float yaw)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            _director.KeepView.GetPole(out float poleBase, out float poleTop);
            var focus = new GameObject("Keep Demo Focus").transform;
            focus.position = _gridTransform.TransformPoint(new Vector3(point.x, poleTop * 0.5f, point.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            float pitch = CameraPitch;
            // Story 049 capture override, e.g. --keep-camera 28,62,20 (the default camera's angle at its largest distance).
            string[] args = System.Environment.GetCommandLineArgs();
            int cameraArg = System.Array.IndexOf(args, "--keep-camera");
            if (cameraArg >= 0 && cameraArg + 1 < args.Length)
            {
                string[] values = args[cameraArg + 1].Split(',');
                bool Number(string value, out float parsed) => float.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed);
                if (values.Length == 3 && Number(values[0], out float chosenYaw) && Number(values[1], out float chosenPitch) && Number(values[2], out float chosenDistance))
                { yaw = chosenYaw; pitch = Mathf.Clamp(chosenPitch, 5f, 89f); distance = Mathf.Max(1f, chosenDistance); }
                else Debug.LogWarning("[keep-camera] expected finite yaw,pitch,distance; using the staged view");
            }
            orbit.SetView(yaw, pitch, distance);
        }

        private void Check(string rule, bool passed)
        {
            _allPassed &= passed;
            _log.AppendLine((passed ? "PASS: " : "FAIL: ") + rule);
        }

        private void Validate()
        {
            _log.AppendLine("Story 023 keep validation, " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            KeepSettings rules = _health.KeepRules;
            int perStorey = rules.StoreyBlocks;
            var keep = _castle.KeepVertex;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            float block = _director.Placement.BlockHeight;
            bool enough = _sites.Count >= rules.MaxStoreys * perStorey + 1;
            Check("the grid has enough free ground points (" + _sites.Count + ") to reach the cap", enough);

            // 1. An empty castle: one storey, the base health.
            Check("an empty castle gives the keep 1 storey", _health.KeepStoreys == 1);
            float baseHealth = _health.KeepMaxHealth;
            Check("... at the base health " + baseHealth + " (health.keep)", Mathf.Approximately(baseHealth, _health.MaxHealthOf(keep)));
            float oneStoreyTop = _director.KeepView.KeepTop();

            // 2. The threshold.
            SetBlocks(perStorey - 1);
            Check((perStorey - 1) + " blocks leave the keep at 1 storey", _health.KeepStoreys == 1);
            SetBlocks(perStorey);
            Check(perStorey + " blocks (keep_storey_blocks) give the keep its 2nd storey", _health.KeepStoreys == 2);
            Check("... and the keep is taller: " + _director.KeepView.KeepTop() + " against " + oneStoreyTop,
                _director.KeepView.KeepTop() > oneStoreyTop);

            // 3. The cap.
            SetBlocks((rules.MaxStoreys - 1) * perStorey);
            Check("(max - 1) * keep_storey_blocks blocks give the max " + rules.MaxStoreys + " storeys", _health.KeepStoreys == rules.MaxStoreys);
            SetBlocks(rules.MaxStoreys * perStorey + 1);
            Check("blocks beyond that do not add a storey beyond keep_max_storeys", _health.KeepStoreys == rules.MaxStoreys);

            // 4. A block in the way: the keep stops one storey lower and the block stays.
            SetBlocks((rules.MaxStoreys - 1) * perStorey);
            var inWay = new VertexAddress(keep.VertexIndex, keep.Level + BlockedLevel);
            int before = CountBlocks();
            bool placed = _castle.TryPlace(inWay, _typeId, 0);
            Check("a block can be placed on the keep's point one level up" + (placed ? "" : " (refused)"), placed);
            Check("the keep stops at 1 storey with a block on its next level", _health.KeepStoreys == 1);
            _director.KeepView.GetPole(out _, out float buriedTop);
            Check("the pole still clears the block on the keep's point (" + buriedTop + ")",
                buriedTop >= _castle.GroundLevel(keep.VertexIndex) * data.TerrainLevelHeight +
                    (keep.Level + BlockedLevel + 1) * block + _director.Look.Keep.pole_margin * block - FractionTolerance);
            Check("the block survives and no block was deleted (" + before + " + 1 = " + CountBlocks() + ")",
                _castle.Contains(inWay) && CountBlocks() == before + 1);
            _castle.TryRemove(inWay);
            Check("with the way clear again the keep is back at the max", _health.KeepStoreys == rules.MaxStoreys);

            // 5. Health scales and keeps its fraction; restores and loss still work.
            float maxHealth = _health.KeepMaxHealth;
            Check("max storeys give max health " + maxHealth + " = health.keep + (storeys - 1) * keep_health_per_storey",
                Mathf.Approximately(maxHealth, baseHealth + (rules.MaxStoreys - 1) * rules.HealthPerStorey));
            _health.RestoreKeep();
            _health.Damage(keep, (1f - DamagedFraction) * maxHealth);
            Check("the keep took damage down to fraction " + DamagedFraction,
                Mathf.Abs(_health.FractionAt(keep) - DamagedFraction) < FractionTolerance);
            SetBlocks(0);
            Check("fewer blocks shrink the keep to 1 storey and its max health to " + baseHealth,
                _health.KeepStoreys == 1 && Mathf.Approximately(_health.KeepMaxHealth, baseHealth));
            Check("... and the health fraction stays " + DamagedFraction + " (health " + _health.KeepHealth + ")",
                Mathf.Abs(_health.FractionAt(keep) - DamagedFraction) < FractionTolerance &&
                Mathf.Abs(_health.KeepHealth - DamagedFraction * baseHealth) < FractionTolerance * baseHealth);
            SetBlocks(perStorey);
            Check("growing again raises the max and keeps the fraction",
                _health.KeepStoreys == 2 && Mathf.Abs(_health.FractionAt(keep) - DamagedFraction) < FractionTolerance &&
                Mathf.Approximately(_health.KeepMaxHealth, rules.MaxHealthFor(baseHealth, 2)));
            _health.RestoreKeep();
            Check("restoring the keep gives it its full current max health", Mathf.Approximately(_health.KeepHealth, _health.KeepMaxHealth));
            int destroyed = 0;
            void OnDestroyed() => destroyed++;
            _health.KeepDestroyed += OnDestroyed;
            bool fell = _health.Damage(keep, _health.KeepMaxHealth);
            _health.KeepDestroyed -= OnDestroyed;
            Check("damage equal to the new max destroys the keep (the loss path)", fell && destroyed == 1 && _health.KeepHealth <= 0f);
            _health.RestoreKeep();
            SetBlocks(0);

            // 6. Undo and redo.
            SetBlocks(perStorey);
            Check("the blocks that make the 2nd storey are one undo step: 2 storeys", _health.KeepStoreys == 2);
            Check("undo shrinks the keep to 1 storey", _castle.Undo() && _health.KeepStoreys == 1);
            Check("redo grows it to 2 storeys again", _castle.Redo() && _health.KeepStoreys == 2);
            VertexCastleSnapshot snapshot = _castle.Capture();
            SetBlocks(0);
            _castle.Restore(snapshot);
            _placed = perStorey;
            Check("restoring a saved castle (load) brings the 2nd storey back", _health.KeepStoreys == 2);
            SetBlocks(0);

            // 7. A tower taller than the keep raises the pennant pole.
            _director.KeepView.GetPole(out float poleBase, out float poleTop);
            Check("with no tower the pole is the keep top plus pole_margin",
                Mathf.Approximately(poleTop, _director.KeepView.KeepTop() + _director.Look.Keep.pole_margin * block));
            int site = _sites[0];
            bool built = true;
            for (int level = 0; level < TowerBlocks; level++) built &= _castle.TryPlace(new VertexAddress(site, level), _typeId, 0);
            float towerTop = _castle.GroundLevel(site) * data.TerrainLevelHeight + TowerBlocks * block;
            Check("a " + TowerBlocks + "-block isolated tower stands" + (built ? "" : " (a placement was refused)"),
                built && _castle.Classify(new VertexAddress(site, 0)) == CellShape.Tower);
            _director.KeepView.GetPole(out float tallBase, out float tallTop);
            Check("the tower (top " + towerTop + ") is above the keep (top " + _director.KeepView.KeepTop() + ")", towerTop > _director.KeepView.KeepTop());
            // Story 049 (item 6): the tower's crown, cone and pennant count too, so the pole rises above the tower's highest point, not its blocks.
            float towerHighest = _director.KeepView.TallestTowerTop();
            Check("the pole rises to the tower's highest point (" + towerHighest + ", its blocks end at " + towerTop + ") plus pole_margin (" + tallTop + ")",
                towerHighest >= towerTop && Mathf.Abs(tallTop - (towerHighest + _director.Look.Keep.pole_margin * block)) < FractionTolerance && tallTop > poleTop);
            Check("the pole still starts on the keep's cap", Mathf.Approximately(tallBase, poleBase));
            for (int level = TowerBlocks - 1; level >= 0; level--) _castle.TryRemove(new VertexAddress(site, level));

            _log.AppendLine(_allPassed ? "RESULT: PASS" : "RESULT: FAIL");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[keep-validate] wrote " + _logPath);
        }

        private int CountBlocks()
        {
            int count = 0;
            foreach (var _ in _castle.Blocks) count++;
            return count;
        }
    }
}
