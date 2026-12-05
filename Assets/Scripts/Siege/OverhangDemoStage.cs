using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.View;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for story 013 (overhangs and support columns), started by <c>--siege-demo NAME</c>:
    /// <c>overhang-bridge</c> (a wall line with a bridge gap on the enemy path, wave running), <c>raised-house</c>,
    /// <c>long-overhang</c>, <c>column-fall-before</c> and <c>column-fall</c> (the same castle before and after the siege
    /// breaks a column), and <c>aqueduct</c> (three arched tiers between two towers). Builds through the normal placement
    /// rules, so every column on screen is one the support rule made.
    /// </summary>
    public sealed class OverhangDemoStage : MonoBehaviour
    {
        /// <summary>The demo names this stage handles.</summary>
        public static readonly string[] Demos =
            { "overhang-bridge", "raised-house", "long-overhang", "column-fall-before", "column-fall", "aqueduct" };

        // A screenshot run must keep rendering when its window does not have focus.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void KeepRunningForScreenshots()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "--siege-demo" && System.Array.IndexOf(Demos, args[i + 1]) >= 0)
                    Application.runInBackground = true;
        }

        private SiegeDirector _director;
        private GridData _grid;
        private Transform _gridTransform;
        private CastleState _castle;
        private string _typeId;

        /// <summary>Stage one demo on the director's castle.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo)
        {
            _director = director;
            _grid = grid.Data;
            _gridTransform = grid.transform;
            _castle = director.Placement.State;
            foreach (BlockDefinition definition in director.Placement.Palette.Definitions)
                if (definition.Id != _castle.KeepTypeId) { _typeId = definition.Id; break; }
            StartCoroutine(Stage(demo));
        }

        private IEnumerator Stage(string demo)
        {
            yield return null;
            // Start from a bare board around the keep, so only the demo castle is on screen.
            var seeded = new List<CellAddress>();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in _castle.Blocks)
                if (block.Value.TypeId != _castle.KeepTypeId) seeded.Add(block.Key);
            seeded.Sort((a, b) => b.HeightStep.CompareTo(a.HeightStep));
            foreach (CellAddress cell in seeded) _castle.TryRemove(cell);
            switch (demo)
            {
                case "overhang-bridge": StageBridge(); break;
                case "raised-house": StageRaisedHouse(); break;
                case "long-overhang":
                case "column-fall-before": StageLongOverhang(); break;
                case "column-fall":
                    List<int> line = StageLongOverhang();
                    // Let the solver draw the full castle, then the wave starts (columns freeze) and the last column breaks.
                    for (int i = 0; i < 20; i++) yield return null;
                    _director.StartWave();
                    var column = new CellAddress(line[9], 0);
                    Debug.Log("EVIDENCE before break: " + Describe(line));
                    bool destroyed = _director.Health.Damage(column, _director.Health.MaxHealthOf(column));
                    Debug.Log("EVIDENCE column destroyed=" + destroyed + " frozen=" + _castle.ColumnsFrozen + "; after: " +
                        Describe(line));
                    break;
                case "aqueduct": StageAqueduct(); break;
            }
        }

        // A wall line two blocks high across the enemy path, with a three-cell gap at ground level bridged on level 1.
        private void StageBridge()
        {
            // The keep goes to the middle of the board, so the walkers' path is long enough to cross the bridge.
            int middle = 0;
            for (int q = 1; q < _grid.Quads.Count; q++)
                if (Centre(q).sqrMagnitude < Centre(middle).sqrMagnitude) middle = q;
            _castle.TryPlace(new CellAddress(middle, 0), _castle.KeepTypeId);
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            int at = Mathf.Min(4, steps.Count / 3);
            int gap = steps[at].VertexIndex;
            Vector2 along = Centre(gap) - Centre(steps[at - 1].VertexIndex);
            int side = MostAligned(gap, new Vector2(-along.y, along.x));
            List<int> left = Walk(gap, side, 6), right = Walk(gap, (side + 2) % 4, 6);
            var line = new List<int>();
            for (int i = left.Count - 1; i >= 0; i--) line.Add(left[i]);
            int centre = line.Count;
            line.Add(gap);
            line.AddRange(right);
            for (int i = 0; i < line.Count; i++)
                if (Mathf.Abs(i - centre) > 1) Place(line[i], 0);
            for (int i = 0; i < line.Count; i++)
                if (Mathf.Abs(i - centre) > 1) Place(line[i], 1);
            for (int i = centre - 1; i <= centre + 1; i++) Place(line[i], 1);
            Frame(Centre(gap), new Vector2(-along.y, along.x), 4.5f, 14f);
            Time.timeScale = 3f; // the walkers reach the bridge sooner
            _director.StartWave();
        }

        // A tower two blocks up and a house floor beside it on level 2, beyond reach in places, so columns hold it up.
        private void StageRaisedHouse()
        {
            int tower = FreeQuad(new Vector2(1.6f, 1.2f));
            for (int level = 0; level <= 2; level++) Place(tower, level);
            int start = _castle.Topology.GetNeighbor(tower, MostAligned(tower, Centre(tower) - KeepCentre()));
            var blob = new List<int>();
            var seen = new HashSet<int> { tower, start };
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0 && blob.Count < 9)
            {
                int quad = queue.Dequeue();
                if (IsNearKeep(quad)) continue;
                blob.Add(quad);
                for (int s = 0; s < 4; s++)
                {
                    int next = _castle.Topology.GetNeighbor(quad, s);
                    if (next >= 0 && seen.Add(next)) queue.Enqueue(next);
                }
            }
            foreach (int quad in blob) Place(quad, 2);
            Vector2 middle = Vector2.zero;
            foreach (int quad in blob) middle += Centre(quad);
            middle /= blob.Count;
            Vector2 across = middle - Centre(tower);
            Frame(middle, new Vector2(-across.y, across.x), 5.5f, 16f);
        }

        // A tower one block up, then ten cells reaching out on level 1: a column every N + 1 cells, and two blocks stacked
        // on the far end, so a fall shows the cascade.
        private List<int> StageLongOverhang()
        {
            List<int> line = FindLine(11);
            Place(line[0], 0);
            Place(line[0], 1);
            for (int i = 1; i < line.Count; i++) Place(line[i], 1);
            Place(line[line.Count - 1], 2);
            Place(line[line.Count - 2], 2);
            Vector2 a = Centre(line[0]), b = Centre(line[line.Count - 1]);
            Frame((a + b) * 0.5f, b - a, 5.5f, 12f);
            return line;
        }

        // Two towers up to the top level and three decks between them, on levels 1, 3 and 5. Each deck is built sideways
        // from a tower; the support rule drops its piers onto the deck below, or onto the ground for the lowest one.
        private void StageAqueduct()
        {
            List<int> line = FindLine(11);
            int top = _castle.MaximumHeightSteps - 1;
            for (int level = 0; level <= top; level++)
            {
                Place(line[0], level);
                Place(line[line.Count - 1], level);
            }
            for (int deck = 1; deck <= top; deck += 2)
                for (int i = 1; i < line.Count - 1; i++) Place(line[i], deck);
            Vector2 a = Centre(line[0]), b = Centre(line[line.Count - 1]);
            Frame((a + b) * 0.5f, b - a, 7.5f, 10f);
        }

        // Which cells of the line hold a block (B) or a column (C) on levels 0 to 2, for the run log.
        private string Describe(List<int> line)
        {
            var text = new System.Text.StringBuilder();
            for (int level = 2; level >= 0; level--)
            {
                text.Append(" L").Append(level).Append('=');
                foreach (int quad in line)
                {
                    var cell = new CellAddress(quad, level);
                    text.Append(_castle.TryGetBlock(cell, out _) ? 'B' : _castle.IsColumn(cell) ? 'C' : '.');
                }
            }
            return text.ToString();
        }

        private void Place(int quad, int level) =>
            _castle.TryPlace(new CellAddress(quad, level), _typeId, (quad + level) % 4);

        // A straight line of free cells (each step leaves through the side opposite its entry), away from the keep.
        private List<int> FindLine(int length)
        {
            Vector2 keep = KeepCentre();
            var starts = new List<int>();
            for (int q = 0; q < _grid.Quads.Count; q++) starts.Add(q);
            Vector2 aim = keep + new Vector2(1.5f, 1.0f);
            starts.Sort((x, y) => (Centre(x) - aim).sqrMagnitude.CompareTo((Centre(y) - aim).sqrMagnitude));
            foreach (int start in starts)
            {
                if (IsNearKeep(start) || OnBorder(start)) continue;
                for (int side = 0; side < 4; side++)
                {
                    List<int> rest = Walk(start, side, length - 1);
                    if (rest.Count < length - 1) continue;
                    bool clear = true;
                    foreach (int quad in rest) clear &= !IsNearKeep(quad) && !OnBorder(quad);
                    if (!clear) continue;
                    rest.Insert(0, start);
                    return rest;
                }
            }
            throw new System.InvalidOperationException("No straight line of " + length + " free cells.");
        }

        private List<int> Walk(int start, int side, int count)
        {
            var result = new List<int>();
            int quad = start, exit = side;
            while (result.Count < count)
            {
                int next = _castle.Topology.GetNeighbor(quad, exit);
                if (next < 0) break;
                int entry = 0;
                while (_castle.Topology.GetNeighbor(next, entry) != quad) entry++;
                result.Add(next);
                quad = next;
                exit = (entry + 2) % 4;
            }
            return result;
        }

        private int MostAligned(int quad, Vector2 direction)
        {
            int best = 0;
            float bestDot = float.NegativeInfinity;
            for (int side = 0; side < 4; side++)
            {
                int next = _castle.Topology.GetNeighbor(quad, side);
                if (next < 0) continue;
                float dot = Vector2.Dot((Centre(next) - Centre(quad)).normalized, direction.normalized);
                if (dot > bestDot) { bestDot = dot; best = side; }
            }
            return best;
        }

        private int FreeQuad(Vector2 offset)
        {
            Vector2 aim = KeepCentre() + offset;
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int q = 0; q < _grid.Quads.Count; q++)
            {
                if (IsNearKeep(q) || OnBorder(q)) continue;
                float distance = (Centre(q) - aim).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = q; }
            }
            return best;
        }

        private bool IsNearKeep(int quad)
        {
            int keep = _castle.KeepCell.QuadIndex;
            if (quad == keep) return true;
            for (int side = 0; side < 4; side++)
                if (_castle.Topology.GetNeighbor(keep, side) == quad) return true;
            return false;
        }

        private bool OnBorder(int quad)
        {
            for (int side = 0; side < 4; side++)
                if (_castle.Topology.GetNeighbor(quad, side) < 0) return true;
            return false;
        }

        private Vector2 KeepCentre() => Centre(_castle.KeepCell.QuadIndex);

        private Vector2 Centre(int quadIndex)
        {
            int[] quad = _grid.Quads[quadIndex];
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < 4; i++) sum += _grid.Vertices[quad[i]];
            return sum * 0.25f;
        }

        // Look across `along` (side-on to a line), at a low angle like the reference photograph.
        private void Frame(Vector2 centre, Vector2 along, float distance, float pitch)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Overhang Demo Focus").transform;
            focus.position = _gridTransform.TransformPoint(new Vector3(centre.x, 0.45f, centre.y));
            Vector2 look = new Vector2(-along.y, along.x);
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, pitch, distance);
        }
    }
}
