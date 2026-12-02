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
    /// Screenshot aid for the Build-tool stories, started by <c>--ui-demo NAME</c> on the Siege preview player. It clears
    /// the seeded castle, builds a small scene through the normal placement rules, pins the hover where a player's pointer
    /// would rest (<see cref="BlockPlacementController.PinHover"/>) and logs what is drawn as <c>EVIDENCE</c> lines.
    /// Story 015 (tower range rings): <c>range-hover</c> (pointer on a tower's side), <c>range-raise</c> (pointer on a
    /// tower's top: the placement raises it), <c>range-raised</c> (the same tower after the click), <c>range-lost</c>
    /// (a placement turns a tower into a wall), <c>range-all</c> (every ring, as with R held) and <c>range-test</c> (the
    /// same with the wave running: no rings).
    /// Story 016 (refusal reasons): <c>refuse-height</c> (pointer on top of a full-height tower), <c>refuse-air</c> (level 3
    /// chosen with E over bare ground), <c>refuse-keep-ground</c> (the Keep selected, pointer on the side of a raised wall)
    /// and <c>refuse-column</c> (the Keep selected, level 1 chosen, pointer on a support column).
    /// </summary>
    public sealed class BuildUiDemoStage : MonoBehaviour
    {
        private const string Argument = "--ui-demo";

        /// <summary>The demo names this stage handles.</summary>
        public static readonly string[] Demos =
            { "range-hover", "range-raise", "range-raised", "range-lost", "range-all", "range-test",
              "refuse-height", "refuse-air", "refuse-keep-ground", "refuse-column" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string demo = Arg(Argument);
            if (demo == null || System.Array.IndexOf(Demos, demo) < 0) return;
            Application.runInBackground = true; // a screenshot run must keep rendering without focus
            var stage = new GameObject(nameof(BuildUiDemoStage)).AddComponent<BuildUiDemoStage>();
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

        private IEnumerator Run(string demo)
        {
            // Wait for the director to build the castle and the tower controller to create its ring view.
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
                case "range-hover":
                {
                    int tower = Tower(new Vector2(1.6f, 0.6f), 3);
                    int side = OpenNeighbor(tower);
                    _placement.PinHover(new CellAddress(side, 0), tower);
                    FrameOn(new[] { tower }, 6.5f, 48f);
                    break;
                }
                case "range-raise":
                case "range-raised":
                {
                    int tower = Tower(new Vector2(1.6f, 0.6f), 2);
                    if (demo == "range-raised")
                    {
                        Place(tower, 2); // the click the raise hover predicted
                        _placement.PinHover(new CellAddress(OpenNeighbor(tower), 0), tower);
                    }
                    else _placement.PinHover(new CellAddress(tower, 2), tower);
                    FrameOn(new[] { tower }, 6.5f, 48f);
                    break;
                }
                case "range-lost":
                {
                    int tower = Tower(new Vector2(1.6f, 0.6f), 1);
                    _placement.PinHover(new CellAddress(OpenNeighbor(tower), 0), tower);
                    FrameOn(new[] { tower }, 5.5f, 48f);
                    break;
                }
                case "range-all":
                case "range-test":
                {
                    var towers = new List<int>
                    {
                        Tower(new Vector2(1.8f, 0.4f), 1),
                        Tower(new Vector2(-1.4f, 1.6f), 2),
                        Tower(new Vector2(0.2f, -2.2f), 3),
                        Tower(new Vector2(-2.6f, -1.2f), 4),
                    };
                    _fire.Ranges.ShowAll = true;
                    FrameOn(towers, 10f, 58f);
                    if (demo == "range-test")
                    {
                        for (int i = 0; i < 10; i++) yield return null;
                        _director.StartWave();
                    }
                    break;
                }
                case "refuse-height":
                {
                    int tower = Tower(new Vector2(1.6f, 0.6f), _castle.MaximumHeightSteps);
                    _placement.PinHover(new CellAddress(tower, _castle.MaximumHeightSteps), tower);
                    FrameOn(new[] { tower }, 7.5f, 38f);
                    break;
                }
                case "refuse-air":
                {
                    int tower = Tower(new Vector2(1.6f, 0.6f), 2);
                    int air = FreeQuad(new Vector2(0.2f, 1.4f));
                    _placement.PinHover(new CellAddress(air, 2));
                    FrameOn(new[] { tower, air }, 6.5f, 40f);
                    break;
                }
                case "refuse-keep-ground":
                {
                    List<int> wall = Line(FreeQuad(new Vector2(1.6f, 0.6f)), 3);
                    foreach (int quad in wall) { Place(quad, 0); Place(quad, 1); }
                    _placement.SelectPaletteEntry(KeepEntry());
                    int beside = OpenNeighbor(wall[1]);
                    _placement.PinHover(new CellAddress(beside, 1), wall[1]);
                    FrameOn(wall, 6.5f, 40f);
                    break;
                }
                case "refuse-column":
                {
                    // A tower two high, then a deck on level 1 reaching out past the overhang limit: the support rule
                    // drops a column. The player has chosen level 1 with E and points at the column.
                    List<int> line = Line(FreeQuad(new Vector2(1.8f, 0.8f)), _castle.MaxOverhang + 3);
                    Place(line[0], 0);
                    foreach (int quad in line) Place(quad, 1);
                    CellAddress column = default;
                    foreach (CellAddress c in _castle.Columns)
                        if (c.HeightStep == 0) { column = c; break; }
                    _placement.SelectPaletteEntry(KeepEntry());
                    _placement.PinHover(column);
                    FrameOn(line, 6.5f, 30f);
                    break;
                }
            }
            for (int i = 0; i < 30; i++) yield return null;
            Debug.Log("EVIDENCE " + demo + ": phase " + _director.Phases.Current + "; " + DescribeRings());
        }

        private string DescribeRings()
        {
            var text = new StringBuilder();
            text.Append(_fire.Ranges.Rings.Count).Append(" rings");
            foreach (TowerRangeView.Ring ring in _fire.Ranges.Rings)
                text.Append(" [quad ").Append(ring.Quad).Append(", ").Append(ring.Height).Append(" blocks, ")
                    .Append(ring.Style).Append(", radius ").Append(_fire.Ranges.RadiusFor(ring.Height).ToString("0.00"))
                    .Append(']');
            PlacementHoverPreview hover = _placement.HoverPreview;
            if (hover != null && hover.HoveredCell.HasValue)
                text.Append("; hover ").Append(hover.HoveredCell.Value.QuadIndex).Append(':')
                    .Append(hover.HoveredCell.Value.HeightStep).Append(' ').Append(hover.HoveredTypeId)
                    .Append(hover.HoveredValid ? " valid" : " refused " + hover.HoveredRefusal);
            if (hover != null && hover.Description != null) text.Append("; hover note \"").Append(hover.Description).Append('"');
            return text.ToString();
        }

        private int KeepEntry()
        {
            IReadOnlyList<BlockDefinition> definitions = _placement.Palette.Definitions;
            for (int i = 0; i < definitions.Count; i++)
                if (definitions[i].Id == _castle.KeepTypeId) return i;
            throw new System.InvalidOperationException("The palette has no keep.");
        }

        // A straight run of `count` quads from `start`: each step leaves through the side opposite the one it entered by.
        private List<int> Line(int start, int count)
        {
            for (int side = 0; side < 4; side++)
            {
                var line = new List<int> { start };
                int quad = start, exit = side;
                while (line.Count < count)
                {
                    int next = _castle.Topology.GetNeighbor(quad, exit);
                    if (next < 0 || next == _castle.KeepCell.QuadIndex) break;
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

        // Start from a bare board around the keep, so only the demo castle is on screen.
        private void ClearBoard()
        {
            var seeded = new List<CellAddress>();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in _castle.Blocks)
                if (block.Value.TypeId != _castle.KeepTypeId) seeded.Add(block.Key);
            seeded.Sort((a, b) => b.HeightStep.CompareTo(a.HeightStep));
            foreach (CellAddress cell in seeded) _castle.TryRemove(cell);
        }

        // A free-standing tower `height` blocks tall on the free quad nearest the keep plus `offset`.
        private int Tower(Vector2 offset, int height)
        {
            int quad = FreeQuad(offset);
            for (int level = 0; level < height; level++) Place(quad, level);
            return quad;
        }

        private void Place(int quad, int level) =>
            _castle.TryPlace(new CellAddress(quad, level), _typeId, (quad + level) % 4);

        private int FreeQuad(Vector2 offset)
        {
            Vector2 aim = Centre(_castle.KeepCell.QuadIndex) + offset;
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

        // Empty, off the border, and with no built neighbour, so a column placed here is a tower.
        private bool IsClear(int quad)
        {
            if (_castle.TryGetBlock(new CellAddress(quad, 0), out _)) return false;
            for (int side = 0; side < 4; side++)
            {
                int next = _castle.Topology.GetNeighbor(quad, side);
                if (next < 0 || _castle.TryGetBlock(new CellAddress(next, 0), out _)) return false;
            }
            return true;
        }

        // The side neighbour of a quad that faces the camera best (lowest grid z after framing is irrelevant: first open).
        private int OpenNeighbor(int quad)
        {
            for (int side = 0; side < 4; side++)
            {
                int next = _castle.Topology.GetNeighbor(quad, side);
                if (next >= 0 && !_castle.TryGetBlock(new CellAddress(next, 0), out _) &&
                    next != _castle.KeepCell.QuadIndex) return next;
            }
            throw new System.InvalidOperationException("No open neighbour beside quad " + quad);
        }

        private Vector2 Centre(int quadIndex)
        {
            int[] quad = _grid.Quads[quadIndex];
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < 4; i++) sum += _grid.Vertices[quad[i]];
            return sum * 0.25f;
        }

        // Look down at the middle of the given quads from a fixed yaw.
        private void FrameOn(IEnumerable<int> quads, float distance, float pitch)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            Vector2 middle = Vector2.zero;
            int count = 0;
            foreach (int quad in quads) { middle += Centre(quad); count++; }
            middle /= Mathf.Max(1, count);
            var focus = new GameObject("UI Demo Focus").transform;
            focus.position = _gridTransform.TransformPoint(new Vector3(middle.x, 0.3f, middle.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(20f, pitch, distance);
        }
    }
}
