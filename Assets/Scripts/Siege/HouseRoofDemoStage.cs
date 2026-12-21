using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Stages House footprints for story 022 screenshots via --house-roof-demo. Each footprint is a pattern of grid steps laid on
    /// the part of the irregular grid with the most room around it, so an L is an L however skewed its cells are.
    /// </summary>
    public sealed class HouseRoofDemoStage : MonoBehaviour
    {
        // House points as rows of the pattern; every point around them is filled with Walls, which makes them Houses. The footprints
        // with arms get a second storey: on the ground the Walls also close in the inner corner, and that point becomes a House.
        private static readonly HashSet<string> Upper = new HashSet<string> { "l", "t", "wide-l", "wide-t" };
        private static readonly Dictionary<string, string[]> Patterns = new Dictionary<string, string[]>
        {
            { "single", new[] { "#" } },
            { "gable", new[] { "####" } },
            { "hip", new[] { "##", "##" } },
            { "l", new[] { "###", "#..", "#.." } },
            { "t", new[] { "#####", "..#..", "..#.." } },
            { "wide-hip", new[] { "####", "####", "####" } },
            { "wide-l", new[] { "#####", "#####", "##...", "##...", "##..." } },
            { "wide-t", new[] { "######", "######", "..##..", "..##..", "..##.." } },
            { "steps", new[] { "###" } },
        };

        // The footprint of each staged situation.
        private static readonly Dictionary<string, string> PatternOf = new Dictionary<string, string>
        {
            { "wall", "hip" }, { "tower", "hip" }, { "cutaway", "hip" }, { "breach", "hip" }, { "damage", "hip" },
            { "colours", "hip" }, { "height", "gable" }, { "wide-breach", "wide-hip" },
            { "upper-damage", "wide-hip" }, { "upper-breach-review", "wide-hip" },
            { "stepped", "steps" }, { "neighbour-height", "gable" },
            { "taller-wall", "hip" }, { "lower-wall", "hip" }, { "tall-tower", "hip" },
            { "house-cutaway", "wide-hip" }
        };

        /// <summary>Paint the footprint named by <paramref name="form"/>, stage what the form adds to it and frame it.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string form)
        {
            bool wallKit = form.StartsWith("walls-");
            if(wallKit) form=form.Substring("walls-".Length);
            VertexCastleState state = director.Placement.VertexState;
            string[] pattern = Patterns[PatternOf.TryGetValue(form, out string named) ? named : form];
            List<int> houses = FindPlace(state, pattern);
            if (houses == null)
            {
                Debug.LogError("[house-roof-demo] no room for " + form);
                return;
            }
            var painted = new HashSet<int>(houses);
            foreach (int point in houses) painted.UnionWith(state.Topology.GetVertexNeighbors(point));
            string typeId = null;
            foreach (BlockDefinition definition in director.Placement.Palette.Definitions)
                if (!definition.IsKeep) { typeId = definition.Id; break; }
            var edits = new List<VertexEdit>();
            foreach (int point in painted)
                edits.Add(VertexEdit.Place(new VertexAddress(point, 0), typeId,
                    form == "colours" ? Mathf.Max(0, houses.IndexOf(point)) : 0));
            if(wallKit)
                for(int level=1;level<3;level++)
                    foreach(int point in houses)
                    {
                        int levels = form == "stepped" ? houses.IndexOf(point) + 1 :
                            form == "neighbour-height" ? (houses.IndexOf(point) < houses.Count / 2 ? 2 : 3) : 3;
                        if (level < levels) edits.Add(VertexEdit.Place(new VertexAddress(point,level),typeId,
                            form=="colours" ? Mathf.Max(0,houses.IndexOf(point)) : 0));
                    }
            if (!wallKit && Upper.Contains(form))
                foreach (int point in houses) edits.Add(VertexEdit.Place(new VertexAddress(point, 1), typeId, 0));
            state.ApplyEdits(edits);
            Stage(director, state, painted, houses, typeId, form);
            int classified = 0;
            foreach (int point in painted)
                if (state.Classify(new VertexAddress(point, 0)) == CellShape.House) classified++;
            Debug.Log("[house-roof-demo] " + form + ": points " + string.Join(",", houses) + "; painted " + painted.Count + ", " +
                classified + " houses now");

            director.Placement.SetEditingAllowed(false); // no hover preview under a stray pointer
            // "--house-hover" (story 047 AC-7): the real placement preview on top of the first house point, shown after editing is
            // locked so no pointer moves or hides it. A capture hook only; it changes nothing in the castle.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--house-hover") >= 0)
            {
                var above = new VertexAddress(houses[0], TopStorey(state, houses[0]) + 1);
                director.Placement.HoverPreview.Show(above, typeId, 0, director.Placement.BlockHeight);
                Debug.Log("[house-roof-demo] hover preview at " + above + " valid=" + director.Placement.HoverPreview.HoveredValid);
            }
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            Vector2 middle = Vector2.zero;
            foreach (int point in houses) middle += grid.Data.Vertices[point] / houses.Count;
            float reach = 0f;
            foreach (int point in houses) reach = Mathf.Max(reach, Vector2.Distance(middle, grid.Data.Vertices[point]));
            var focus = new GameObject("House Roof Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(middle.x, wallKit ? 0.8f : 0.45f, middle.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            var args = System.Environment.GetCommandLineArgs();
            bool far = System.Array.IndexOf(args, "--house-roof-far") >= 0;
            float yaw = 35f, pitch = wallKit ? 24f : 48f, distance = far ? 6f : 2.8f + reach * 1.2f;
            // QA capture override, e.g. --house-roof-camera 215,30,2.4. The staged focus stays unchanged.
            int cameraArg = System.Array.IndexOf(args, "--house-roof-camera");
            if (cameraArg >= 0 && cameraArg + 1 < args.Length)
            {
                string[] values = args[cameraArg + 1].Split(',');
                bool Number(string value, out float parsed) => float.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed);
                if (values.Length == 3 && Number(values[0], out float chosenYaw) && Number(values[1], out float chosenPitch) && Number(values[2], out float chosenDistance))
                { yaw = chosenYaw; pitch = Mathf.Clamp(chosenPitch, 10f, 89f); distance = Mathf.Max(1f, chosenDistance); }
                else Debug.LogWarning("[house-roof-camera] expected finite yaw,pitch,distance; using default view");
            }
            orbit.SetView(yaw, pitch, distance);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[house-roof-camera] yaw={0:F2} pitch={1:F2} distance={2:F3}", yaw, pitch, distance));
        }

        private static void Stage(SiegeDirector director, VertexCastleState state, HashSet<int> painted, List<int> houses,
            string typeId, string form)
        {
            switch (form)
            {
                case "taller-wall":
                case "lower-wall":
                case "tall-tower":
                    int beside = -1;
                    foreach (int point in state.Topology.GetVertexNeighbors(houses[0]))
                        if (!houses.Contains(point)) { beside = point; break; }
                    int next = -1;
                    foreach (int candidate in state.Topology.GetVertexNeighbors(beside))
                        if (painted.Contains(candidate) && !houses.Contains(candidate) &&
                            (next < 0 || candidate < next)) next = candidate;
                    if (beside < 0 || form != "tall-tower" && next < 0)
                    {
                        Debug.LogError("[house-roof-demo] no edge-adjacent ring pair for " + form);
                        break;
                    }
                    var neighbourEdits = new List<VertexEdit>();
                    int neighbourLevels = form == "lower-wall" ? 2 : form == "taller-wall" ? 5 : 4;
                    for (int level = 1; level < neighbourLevels; level++)
                    {
                        neighbourEdits.Add(VertexEdit.Place(new VertexAddress(beside, level), typeId, 0));
                        if (form != "tall-tower") neighbourEdits.Add(VertexEdit.Place(new VertexAddress(next, level), typeId, 0));
                    }
                    state.ApplyEdits(neighbourEdits);
                    CellShape neighbourShape = state.Classify(new VertexAddress(beside, 0));
                    CellShape expectedShape = form == "tall-tower" ? CellShape.Tower : CellShape.Wall;
                    if (neighbourShape != expectedShape || form != "tall-tower" &&
                        state.Classify(new VertexAddress(next, 0)) != CellShape.Wall)
                        Debug.LogError("[house-roof-demo] " + form + " expected " + expectedShape + " but got " + neighbourShape);
                    Debug.Log("[house-roof-demo] " + form + " neighbour=" + beside + " edgeNeighbour=" + next +
                        " levels=" + neighbourLevels + " shape=" + neighbourShape);
                    break;
                case "upper-damage":
                    // This explicit story-047 fixture hits visible upper walls. The historical damage fixture stays unchanged.
                    foreach (int index in new[] { 0, houses.Count - 1 })
                    {
                        var visible = new VertexAddress(houses[index], TopStorey(state, houses[index]));
                        director.Health.Damage(visible, director.Health.MaxHealthOf(visible) * (index == 0 ? 0.4f : 0.8f));
                        Debug.Log("[house-roof-demo] upper damage at " + visible + " tier=" + director.Health.TierAt(visible));
                    }
                    break;
                case "upper-breach-review":
                    // Use real health destruction and the director's normal end-wave path; no phase-only staging.
                    int broken = houses[houses.Count / 2];
                    var upperTarget = new VertexAddress(broken, TopStorey(state, broken));
                    if (!director.StartWave()) { Debug.LogError("[house-roof-demo] could not start upper-breach wave"); break; }
                    bool destroyed = director.Health.Damage(upperTarget, director.Health.MaxHealthOf(upperTarget));
                    int enemiesBeforeEnd = director.Spawner.Alive.Count;
                    bool ended = director.EndWaveForDemo();
                    Debug.Log("[house-roof-demo] upper breach=" + upperTarget + " destroyed=" + destroyed +
                        " blockStillPresent=" + state.Contains(upperTarget) + " demoEnd=" + ended +
                        " actualPhase=" + director.Phases.Current + " enemiesBeforeEnd=" + enemiesBeforeEnd +
                        " enemiesAfterEnd=" + director.Spawner.Alive.Count + "; staged direct health damage, not walker strike");
                    break;
                case "house-cutaway":
                    director.Placement.Cutaway.Set(1);
                    break;
                case "wall":
                case "tower":
                    // An isolated upper block turns its Wall column into a Tower; two adjacent ones stay a Wall.
                    int first = -1, second = -1;
                    foreach (int point in state.Topology.GetVertexNeighbors(houses[0]))
                        if (!houses.Contains(point)) { first = point; break; }
                    foreach (int point in state.Topology.GetVertexNeighbors(first))
                        if (painted.Contains(point) && !houses.Contains(point)) second = point;
                    var upper = new List<VertexEdit> { VertexEdit.Place(new VertexAddress(first, 1), typeId, 0) };
                    if (form == "wall")
                    {
                        // Along the outline: the wall point that shares a quad with the first one and stands beside a house too.
                        if (second < 0) second = NextAlong(state, painted, houses, first);
                        upper.Add(VertexEdit.Place(new VertexAddress(second, 1), typeId, 0));
                    }
                    state.ApplyEdits(upper);
                    Debug.Log("[house-roof-demo] " + form + " neighbor " + first + " classified " +
                        state.Classify(new VertexAddress(first, 0)));
                    break;
                case "height":
                    state.ApplyEdits(new[] { VertexEdit.Place(new VertexAddress(houses[0], 1), typeId, 0),
                        VertexEdit.Place(new VertexAddress(houses[1], 1), typeId, 0) });
                    break;
                case "cutaway":
                    var storey = new List<VertexEdit>();
                    foreach (int point in houses) storey.Add(VertexEdit.Place(new VertexAddress(point, 1), typeId, 0));
                    state.ApplyEdits(storey);
                    director.Placement.Cutaway.Set(0);
                    break;
                case "damage":
                    for (int i = 0; i < 2; i++)
                    {
                        var target = new VertexAddress(houses[i], 0);
                        director.Health.Damage(target, director.Health.MaxHealthOf(target) * (i == 0 ? 0.4f : 0.8f));
                        Debug.Log("[house-roof-demo] damaged " + houses[i] + ": " + director.Health.TierAt(target));
                    }
                    break;
                case "breach":
                case "wide-breach":
                    int struck = houses[1];
                    director.BreachForDemo(struck, Vector2.down); // the siege's own strike, then Review
                    Debug.Log("[house-roof-demo] breached " + struck);
                    Debug.Log("[house-breach-point] " + new VertexAddress(struck, 0) + " contains=" + state.Contains(new VertexAddress(struck, 0)) +
                        " stair=" + state.IsStair(new VertexAddress(struck, 0)) + " shape=" + state.Classify(new VertexAddress(struck, 0)) +
                        " healthBreaches=" + string.Join(",", director.Health.Breaches));
                    director.StartCoroutine(LogBreachMark(struck));
                    break;
            }
        }

        // Story 047 AC-7 evidence: after the marks have redrawn, log the breach mark's parts and every other renderer whose
        // bounds overlap them, so a capture that shows no rubble can say whether it was drawn and what covers it.
        private static System.Collections.IEnumerator LogBreachMark(int point)
        {
            for (int i = 0; i < 10; i++) yield return null;
            var damage = FindFirstObjectByType<HealthDamageView>();
            Debug.Log("[house-breach-mark] " + (damage != null ? damage.DescribeGatewayDamage(point) : "no HealthDamageView"));
            var parts = new List<Renderer>();
            foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (renderer.name.StartsWith("Rubble") || renderer.name.StartsWith("Kiln Core scar")) parts.Add(renderer);
            foreach (Renderer part in parts)
            {
                if (!part.transform.parent || !part.transform.parent.name.EndsWith(" " + point + ":0")) continue;
                var covers = new List<string>();
                foreach (Renderer other in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (other != part && !parts.Contains(other) && other.enabled && other.gameObject.activeInHierarchy &&
                        other.bounds.Contains(part.bounds.center)) covers.Add(other.name + " " + other.bounds.min.y.ToString("F3") + ".." + other.bounds.max.y.ToString("F3"));
                Debug.Log("[house-breach-part] " + part.name + " centre=" + part.bounds.center.ToString("F3") + " size=" + part.bounds.size.ToString("F3") +
                    " insideBoundsOf=[" + string.Join("; ", covers) + "]");
            }
        }

        private static int TopStorey(VertexCastleState state, int point)
        {
            int level = 0;
            while (state.Contains(new VertexAddress(point, level + 1))) level++;
            return level;
        }

        /// <summary>The grid points the named footprint would be laid on, or null when the board has no room for it.</summary>
        internal static List<int> FindPattern(VertexCastleState state, string form) => FindPlace(state, Patterns[form]);

        private static int NextAlong(VertexCastleState state, HashSet<int> painted, List<int> houses, int wall)
        {
            foreach (int quad in state.Topology.GetVertexQuads(wall))
                foreach (int corner in state.Topology.GetCorners(quad))
                    if (corner != wall && painted.Contains(corner) && !houses.Contains(corner)) return corner;
            return wall;
        }

        // The grid points under the pattern, walked step by step over the grid's own edges. Of all places where the walk works and
        // nothing is in the way, the one farthest from the border, the rocks and the keep.
        private static List<int> FindPlace(VertexCastleState state, string[] pattern)
        {
            int[] room = RoomAround(state);
            List<int> best = null;
            int bestRoom = 1;
            for (int origin = 0; origin < state.Topology.VertexCount; origin++)
            {
                if (room[origin] < 2) continue;
                for (int turn = 0; turn < state.Topology.GetVertexNeighbors(origin).Length; turn++)
                {
                    List<int> points = Walk(state.Topology, origin, turn, pattern);
                    if (points == null) continue;
                    int least = int.MaxValue;
                    foreach (int point in points) least = Mathf.Min(least, room[point]);
                    if (least <= bestRoom) continue;
                    bestRoom = least;
                    best = points;
                }
            }
            return best;
        }

        // Edge steps from each point to the nearest place that cannot be built on.
        private static int[] RoomAround(VertexCastleState state)
        {
            var room = new int[state.Topology.VertexCount];
            var queue = new Queue<int>();
            for (int point = 0; point < room.Length; point++)
            {
                bool blocked = state.Topology.IsBorderVertex(point) || state.IsRock(point) || point == state.KeepVertex.VertexIndex;
                room[point] = blocked ? 0 : -1;
                if (blocked) queue.Enqueue(point);
            }
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (int next in state.Topology.GetVertexNeighbors(at))
                    if (room[next] < 0) { room[next] = room[at] + 1; queue.Enqueue(next); }
            }
            return room;
        }

        private static List<int> Walk(QuadTopology topology, int origin, int turn, string[] pattern)
        {
            int width = pattern[0].Length, height = pattern.Length;
            var at = new int[width, height];
            int[] around = topology.GetVertexNeighbors(origin);
            if (around.Length != 4) return null;
            // Coming from `from`, straight on is two places round a four-neighbour point, and the pattern's next row is three.
            int from = around[(turn + 2) % 4];
            at[0, 0] = origin;
            for (int x = 0; x < width; x++)
            {
                int point = at[x, 0];
                int[] neighbors = topology.GetVertexNeighbors(point);
                if (neighbors.Length != 4 || topology.IsBorderVertex(point)) return null;
                int back = System.Array.IndexOf(neighbors, from);
                int previous = point, current = neighbors[(back + 3) % 4];
                for (int y = 1; y < height; y++)
                {
                    at[x, y] = current;
                    int[] next = topology.GetVertexNeighbors(current);
                    if (next.Length != 4 || topology.IsBorderVertex(current)) return null;
                    if (x > 0 && System.Array.IndexOf(next, at[x - 1, y]) < 0) return null;
                    int onward = next[(System.Array.IndexOf(next, previous) + 2) % 4];
                    previous = current;
                    current = onward;
                }
                if (x + 1 == width) break;
                at[x + 1, 0] = neighbors[(back + 2) % 4];
                from = point;
            }
            var points = new List<int>();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (pattern[y][x] == '#') points.Add(at[x, y]);
            return points;
        }
    }
}
