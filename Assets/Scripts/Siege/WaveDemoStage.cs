using System.Collections;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for the building-tool expansion stories, started by <c>--wave-demo NAME</c> on the Siege preview
    /// player. It clears the seeded castle, builds a scene through the normal placement rules, frames it, and logs what it
    /// built as <c>EVIDENCE</c> lines.
    /// Story 018: <c>flank-hover</c> (a tower set out beyond a wall's outer face, hovered). Story 021: <c>walltop</c> (a
    /// low wall, a tall wall with hoardings, a tall tower with machicolations). Story 022: <c>houses</c> (house blocks of
    /// several footprints, one against a wall). Story 028 (run with <c>--terrain</c>): <c>terrain-hill</c>,
    /// <c>terrain-castle</c> and <c>terrain-walkers</c>.
    /// </summary>
    public sealed class WaveDemoStage : MonoBehaviour
    {
        private const string Argument = "--wave-demo";

        /// <summary>The demo names this stage handles.</summary>
        public static readonly string[] Demos =
            { "flank-hover", "walltop", "walltop-close", "walltop-back", "walltop-top", "tower-close", "houses", "houses-wall", "terrain-hill", "terrain-castle", "terrain-walkers" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string demo = Arg(Argument);
            if (demo == null || System.Array.IndexOf(Demos, demo) < 0) return;
            Application.runInBackground = true;
            var stage = new GameObject(nameof(WaveDemoStage)).AddComponent<WaveDemoStage>();
            stage.StartCoroutine(stage.Run(demo));
        }

        private static string Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private SiegeDirector _director;
        private TowerFireController _fire;
        private BlockPlacementController _placement;
        private CastleState _castle;
        private GridData _grid;
        private Transform _gridTransform;
        private string _typeId;
        private readonly StringBuilder _log = new StringBuilder();

        private IEnumerator Run(string demo)
        {
            while (true)
            {
                if (_director == null) _director = FindFirstObjectByType<SiegeDirector>();
                if (_fire == null) _fire = FindFirstObjectByType<TowerFireController>();
                if (_director != null && _director.Spawner != null && _fire != null && _fire.Ranges != null) break;
                yield return null;
            }
            _placement = _director.Placement;
            _castle = _placement.State;
            var gridRenderer = FindFirstObjectByType<GridRenderer>();
            _grid = gridRenderer.Data;
            _gridTransform = gridRenderer.transform;
            foreach (BlockDefinition definition in _placement.Palette.Definitions)
                if (definition.Id != _castle.KeepTypeId) { _typeId = definition.Id; break; }
            ClearBoard();

            switch (demo)
            {
                case "flank-hover":
                {
                    List<int> wall = Line(FreeQuad(new Vector2(1.8f, 0.4f)), 5);
                    foreach (int quad in wall) { Place(quad, 0); Place(quad, 1); }
                    int towerQuad = -1;
                    // Try each open side neighbour of both wall ends; keep the first tower that flanks the wall.
                    foreach (int end in new[] { wall[0], wall[wall.Count - 1] })
                    {
                        for (int side = 0; side < 4 && towerQuad < 0; side++)
                        {
                            int candidate = _castle.Topology.GetNeighbor(end, side);
                            if (candidate < 0 || wall.Contains(candidate) || Occupied(candidate)) continue;
                            for (int level = 0; level < 3; level++) Place(candidate, level);
                            _placement.PinHover(new CellAddress(OpenNeighbor(candidate), 0), candidate);
                            for (int i = 0; i < 5; i++) yield return null;
                            if (_fire.Ranges.FlankedWalls.Count > 0) { towerQuad = candidate; break; }
                            for (int level = 2; level >= 0; level--)
                                _castle.TryRemove(new CellAddress(candidate, level));
                        }
                        if (towerQuad >= 0) break;
                    }
                    _log.Append("tower ").Append(towerQuad).Append(", flanked walls ")
                        .Append(_fire.Ranges.FlankedWalls.Count);
                    var framed = new List<int>(wall);
                    if (towerQuad >= 0) framed.Add(towerQuad);
                    FrameOn(framed, 6.5f, 50f);
                    break;
                }
                case "walltop":
                case "walltop-close":
                case "walltop-back":
                case "walltop-top":
                case "tower-close":
                {
                    List<int> low = Line(FreeQuad(new Vector2(-2.2f, 0.8f)), 4);
                    foreach (int quad in low) Place(quad, 0);
                    List<int> high = Line(FreeQuad(new Vector2(0.4f, 1.6f)), 4);
                    foreach (int quad in high) for (int level = 0; level < 3; level++) Place(quad, level);
                    int tower = Tower(new Vector2(2.4f, 0.2f), 5);
                    _log.Append("high wall quads ").Append(string.Join(",", high)).Append("; low wall 1 level ").Append(low.Count).Append(" cells, high wall 3 levels ")
                        .Append(high.Count).Append(" cells, tower 5 levels at ").Append(tower);
                    var all = new List<int>(low); all.AddRange(high); all.Add(tower);
                    if (demo == "walltop-close") { var close = new List<int>(high); close.Add(tower); FrameOn(close, 4.6f, 24f); }
                    else if (demo == "walltop-back") FrameOn(high, 3.6f, 26f, 200f);
                    else if (demo == "walltop-top") FrameOn(high, 3.4f, 85f, 20f, 1.1f);
                    else if (demo == "tower-close") FrameOn(new[] { tower }, 2.6f, 12f, 20f, 1.7f);
                    else FrameOn(all, 8.5f, 32f);
                    break;
                }
                case "houses":
                case "houses-wall":
                {
                    Vector2 keep = Centre(_castle.KeepCell.QuadIndex);
                    var built = new List<int>();
                    // A compact block (hipped), an elongated block, an L, and a block against a wall (stone base).
                    built.AddRange(Blob(keep + new Vector2(-2.4f, 1.2f), 0.55f, 0.55f));
                    built.AddRange(Blob(keep + new Vector2(0.4f, 2.0f), 1.1f, 0.45f));
                    List<int> armA = Blob(keep + new Vector2(2.6f, 0.4f), 0.45f, 1.1f);
                    List<int> armB = Blob(keep + new Vector2(3.3f, -0.4f), 1.0f, 0.4f);
                    built.AddRange(armA); built.AddRange(armB);
                    List<int> walled = Blob(keep + new Vector2(-1.0f, -2.2f), 0.55f, 0.55f);
                    built.AddRange(walled);
                    foreach (int quad in built) Place(quad, 0);
                    // Upper storeys on the elongated block, so a storey sits over a house storey.
                    int wallStart = FreeQuad(new Vector2(-1.0f, -3.4f));
                    if (wallStart >= 0)
                    {
                        List<int> wall = Line(wallStart, 4);
                        foreach (int quad in wall) { Place(quad, 0); Place(quad, 1); }
                        built.AddRange(wall);
                    }
                    var shapes = new Dictionary<CellShape, int>();
                    foreach (KeyValuePair<CellAddress, BlockRecord> block in _castle.Blocks)
                    {
                        CellShape shape = _castle.Classify(block.Key);
                        shapes.TryGetValue(shape, out int count);
                        shapes[shape] = count + 1;
                    }
                    foreach (KeyValuePair<CellShape, int> entry in shapes)
                        _log.Append(entry.Key).Append(' ').Append(entry.Value).Append("; ");
                    if (demo == "houses-wall") FrameOn(walled, 4.2f, 34f);
                    else FrameOn(built, 9.5f, 42f);
                    break;
                }
                case "terrain-hill":
                {
                    int top = HighestQuad();
                    _log.Append("highest quad ").Append(top).Append(" at terrain level ")
                        .Append(top >= 0 ? _grid.TerrainLevel(top) : -1).Append(", rocks ").Append(CountRocks());
                    FrameOn(new[] { top >= 0 ? top : _castle.KeepCell.QuadIndex }, 13f, 40f);
                    break;
                }
                case "terrain-castle":
                case "terrain-walkers":
                {
                    int top = HighestQuad();
                    Vector2 hill = Centre(top);
                    var ring = new List<int>();
                    for (int q = 0; q < _grid.Quads.Count; q++)
                    {
                        if (_grid.IsRock(q) || q == _castle.KeepCell.QuadIndex) continue;
                        float d = (Centre(q) - hill).magnitude;
                        if (d > 1.0f && d < 1.45f) ring.Add(q);
                    }
                    int placed = 0;
                    foreach (int quad in ring)
                    {
                        int ground = _grid.TerrainLevel(quad);
                        if (Place(quad, ground)) placed++;
                        Place(quad, ground + 1);
                    }
                    int towerQuad = FreeQuadNear(hill + new Vector2(0.4f, 0.4f));
                    if (towerQuad >= 0)
                        for (int level = 0; level < 3; level++) Place(towerQuad, _grid.TerrainLevel(towerQuad) + level);
                    _log.Append("hill quad ").Append(top).Append(" level ").Append(_grid.TerrainLevel(top))
                        .Append(", ring cells placed ").Append(placed).Append(" of ").Append(ring.Count);
                    FrameOn(ring.Count > 0 ? ring : new List<int> { top }, 9f, 38f);
                    if (demo == "terrain-walkers")
                    {
                        for (int i = 0; i < 10; i++) yield return null;
                        _director.StartWave();
                        FrameOn(new[] { top }, 13f, 46f);
                    }
                    break;
                }
            }
            for (int i = 0; i < 30; i++) yield return null;
            if (demo.StartsWith("walltop"))
            {
                // Story 021 check: which cells drew a hoarding gallery, and how each wall cell classifies.
                var galleries = new StringBuilder();
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.name == "Hoarding gallery" && t.parent != null)
                        galleries.Append(t.parent.name).Append(" @").Append(t.localPosition.ToString("F2")).Append(" | ");
                _log.Append("; galleries: ").Append(galleries);
            }
            Debug.Log("EVIDENCE " + demo + ": phase " + _director.Phases.Current + "; " + _log);
        }

        private int CountRocks()
        {
            int rocks = 0;
            for (int q = 0; q < _grid.Quads.Count; q++) if (_grid.IsRock(q)) rocks++;
            return rocks;
        }

        private int HighestQuad()
        {
            int best = -1, bestLevel = -1;
            float bestDistance = float.PositiveInfinity;
            Vector2 middle = Centre(_castle.KeepCell.QuadIndex);
            for (int q = 0; q < _grid.Quads.Count; q++)
            {
                if (_grid.IsRock(q)) continue;
                int level = _grid.TerrainLevel(q);
                float distance = (Centre(q) - middle).sqrMagnitude;
                if (level > bestLevel || (level == bestLevel && distance < bestDistance))
                {
                    best = q; bestLevel = level; bestDistance = distance;
                }
            }
            return best;
        }

        // Free quads (not built, not the keep, not on the border) whose centres fall inside an axis-aligned ellipse.
        private List<int> Blob(Vector2 centre, float radiusX, float radiusZ)
        {
            var result = new List<int>();
            for (int q = 0; q < _grid.Quads.Count; q++)
            {
                if (Occupied(q) || q == _castle.KeepCell.QuadIndex || _grid.IsRock(q)) continue;
                bool border = false;
                for (int side = 0; side < 4; side++) if (_castle.Topology.GetNeighbor(q, side) < 0) border = true;
                if (border) continue;
                Vector2 d = Centre(q) - centre;
                if ((d.x * d.x) / (radiusX * radiusX) + (d.y * d.y) / (radiusZ * radiusZ) <= 1f) result.Add(q);
            }
            return result;
        }

        private bool Occupied(int quad) => _castle.TryGetBlock(new CellAddress(quad, _grid.TerrainLevel(quad)), out _);

        private List<int> Line(int start, int count)
        {
            for (int side = 0; side < 4; side++)
            {
                var line = new List<int> { start };
                int quad = start, exit = side;
                while (line.Count < count)
                {
                    int next = _castle.Topology.GetNeighbor(quad, exit);
                    if (next < 0 || next == _castle.KeepCell.QuadIndex || Occupied(next)) break;
                    int entry = 0;
                    while (_castle.Topology.GetNeighbor(next, entry) != quad) entry++;
                    line.Add(next);
                    quad = next;
                    exit = (entry + 2) % 4;
                }
                if (line.Count == count) return line;
            }
            throw new System.InvalidOperationException("No straight line of " + count + " from quad " + start);
        }

        private void ClearBoard()
        {
            var seeded = new List<CellAddress>();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in _castle.Blocks)
                if (block.Value.TypeId != _castle.KeepTypeId) seeded.Add(block.Key);
            seeded.Sort((a, b) => b.HeightStep.CompareTo(a.HeightStep));
            foreach (CellAddress cell in seeded) _castle.TryRemove(cell);
        }

        private int Tower(Vector2 offset, int height)
        {
            int quad = FreeQuad(offset);
            int ground = _grid.TerrainLevel(quad);
            for (int level = 0; level < height; level++) Place(quad, ground + level);
            return quad;
        }

        private bool Place(int quad, int level) =>
            _castle.TryPlace(new CellAddress(quad, level), _typeId, (quad + level) % 4);

        private int FreeQuad(Vector2 offset) => FreeQuadNear(Centre(_castle.KeepCell.QuadIndex) + offset);

        private int FreeQuadNear(Vector2 aim)
        {
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int q = 0; q < _grid.Quads.Count; q++)
            {
                if (!IsClear(q)) continue;
                float distance = (Centre(q) - aim).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = q; }
            }
            return best;
        }

        private bool IsClear(int quad)
        {
            if (Occupied(quad) || _grid.IsRock(quad) || quad == _castle.KeepCell.QuadIndex) return false;
            for (int side = 0; side < 4; side++)
            {
                int next = _castle.Topology.GetNeighbor(quad, side);
                if (next < 0 || Occupied(next)) return false;
            }
            return true;
        }

        private int OpenNeighbor(int quad)
        {
            for (int side = 0; side < 4; side++)
            {
                int next = _castle.Topology.GetNeighbor(quad, side);
                if (next >= 0 && !Occupied(next) && next != _castle.KeepCell.QuadIndex) return next;
            }
            return quad;
        }

        private Vector2 Centre(int quadIndex)
        {
            int[] quad = _grid.Quads[quadIndex];
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < 4; i++) sum += _grid.Vertices[quad[i]];
            return sum * 0.25f;
        }

        private void FrameOn(IEnumerable<int> quads, float distance, float pitch, float yaw = 20f, float lift = 0f)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            Vector2 middle = Vector2.zero;
            int count = 0;
            float height = 0f;
            foreach (int quad in quads) { middle += Centre(quad); height += _grid.TerrainHeight(quad); count++; }
            middle /= Mathf.Max(1, count);
            height /= Mathf.Max(1, count);
            var focus = new GameObject("Wave Demo Focus").transform;
            focus.position = _gridTransform.TransformPoint(new Vector3(middle.x, 0.3f + height + lift, middle.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(yaw, pitch, distance);
        }
    }
}
