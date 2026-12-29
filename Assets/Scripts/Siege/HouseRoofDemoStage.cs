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
            { "row3", new[] { "##..##..##", "##..##..##" } },
        };

        // The footprint of each staged situation.
        // Block levels of the houses of the story 048 stagings.
        private static readonly Dictionary<string, int> StyleLevels = new Dictionary<string, int>
        { { "style-low", 2 }, { "style-half", 2 }, { "style-small", 3 }, { "style-tall", 5 }, { "style-long", 3 } };

        private static readonly Dictionary<string, string> PatternOf = new Dictionary<string, string>
        {
            { "wall", "hip" }, { "tower", "hip" }, { "cutaway", "hip" }, { "breach", "hip" }, { "damage", "hip" },
            { "colours", "hip" }, { "height", "gable" }, { "wide-breach", "wide-hip" },
            { "upper-damage", "wide-hip" }, { "upper-breach-review", "wide-hip" },
            { "stepped", "steps" }, { "neighbour-height", "gable" },
            { "taller-wall", "hip" }, { "lower-wall", "hip" }, { "tall-tower", "hip" },
            { "house-cutaway", "wide-hip" },
            // Story 048 look-gate stagings: house height and whether a taller wall stands beside it.
            { "style-low", "hip" }, { "style-half", "hip" }, { "style-small", "hip" }, { "style-tall", "hip" }, { "style-long", "gable" },
            // Story 048 AC-11 captures: three houses in a row, and one hip house grown, walled, coloured or fitted with a synthetic brace panel.
            { "ac11-styles", "row3" }, { "ac11-damage", "row3" }, { "ac11-damage-chip", "row3" }, { "ac11-damage-test", "row3" }, { "ac11-damage-lose", "row3" }, { "ac11-off", "row3" },
            // Story 077 captures and checks: the same row of houses, burning.
            { "ac11-damage-fire-chip", "row3" }, { "ac11-damage-fire-crack", "row3" }, { "ac11-damage-fire-lose", "row3" }, { "ac11-damage-fire-chip-lose", "row3" },
            { "ac11-damage-fire-review", "row3" }, { "ac11-damage-fire-check", "row3" }, { "ac11-damage-fire-perf", "row3" }, { "ac11-nowall", "hip" }, { "ac11-colours-framed", "hip" },
            { "ac11-colours-stone", "hip" }, { "ac11-corner", "hip" }, { "ac11-braces", "hip" }
        };

        /// <summary>Paint the footprint named by <paramref name="form"/>, stage what the form adds to it and frame it.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string form)
        {
            bool wallKit = form.StartsWith("walls-");
            if(wallKit) form=form.Substring("walls-".Length);
            VertexCastleState state = director.Placement.VertexState;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--house-walls-off") >= 0) AuthoredWallsOff();
            string[] pattern = Patterns[form.StartsWith("ac11-grow-") ? "hip" : PatternOf.TryGetValue(form, out string named) ? named : form];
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
                    form == "colours" || form.StartsWith("ac11-colours") ? Mathf.Max(0, houses.IndexOf(point)) : 0));
            if(wallKit)
                for(int level=1;level<(form.StartsWith("ac11-") ? 4 : StyleLevels.TryGetValue(form,out int styled)?styled:3);level++)
                    foreach(int point in houses)
                    {
                        int levels = StageLevels(form, houses, point) > 0 ? StageLevels(form, houses, point) : form == "stepped" ? houses.IndexOf(point) + 1 :
                            form == "neighbour-height" ? (houses.IndexOf(point) < houses.Count / 2 ? 2 : 3) : StyleLevels.TryGetValue(form, out int houseLevels) ? houseLevels : 3;
                        if (level < levels) edits.Add(VertexEdit.Place(new VertexAddress(point,level),typeId,
                            form=="colours" || form.StartsWith("ac11-colours") ? Mathf.Max(0,houses.IndexOf(point)) : 0));
                    }
            if (!wallKit && Upper.Contains(form))
                foreach (int point in houses) edits.Add(VertexEdit.Place(new VertexAddress(point, 1), typeId, 0));
            state.ApplyEdits(edits);
            Stage(director, grid, state, painted, houses, typeId, form);
            HouseStyleRule.ComputeAndLog(state, form);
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
            if (_focusOverride.HasValue) focus.position = _focusOverride.Value;
            // Capture hook: "--house-roof-focus N" frames the N-th house point of the staging instead of the middle of them.
            int focusArg = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--house-roof-focus");
            if (focusArg >= 0 && focusArg + 1 < System.Environment.GetCommandLineArgs().Length && int.TryParse(System.Environment.GetCommandLineArgs()[focusArg + 1], out int focusIndex) && focusIndex >= 0 && focusIndex < houses.Count)
                focus.position = grid.transform.TransformPoint(new Vector3(grid.Data.Vertices[houses[focusIndex]].x, 0.8f, grid.Data.Vertices[houses[focusIndex]].y));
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

        // Story 048 AC-11 capture hook: "--house-walls-off" turns the authored walls off in the player (in memory only), so the same staging
        // is drawn as at commit 4f7f4d8 would draw it with no module set.
        private static void AuthoredWallsOff()
        {
            var view = FindFirstObjectByType<DualCastleView>();
            object set = typeof(DualCastleView).GetField("_wallModules", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(view);
            set?.GetType().GetField("_useAuthoredWall", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(set, false);
            Debug.Log("[house-roof-demo] authored walls off: " + (set != null));
        }

        // Block levels of the story 048 AC-11 stagings: the row of three houses is low (plaster), tall and tall (the last gets a wall beside it).
        private static int StageLevels(string form, List<int> houses, int point)
        {
            if (form.StartsWith("ac11-grow-") && int.TryParse(form.Substring("ac11-grow-".Length), out int grown)) return grown;
            switch (form)
            {
                case "ac11-nowall": return 3;
                case "ac11-colours-stone": return 3;
                case "ac11-colours-framed":
                case "ac11-corner":
                case "ac11-braces": return 4;
                case "ac11-styles":
                case "ac11-damage":
                case "ac11-damage-chip":
                case "ac11-damage-test":
                case "ac11-damage-lose":
                case "ac11-damage-fire-chip":
                case "ac11-damage-fire-crack":
                case "ac11-damage-fire-lose":
                case "ac11-damage-fire-chip-lose":
                case "ac11-damage-fire-review":
                case "ac11-damage-fire-check":
                case "ac11-damage-fire-perf":
                case "ac11-off": return houses.IndexOf(point) % 6 / 2 == 0 ? 2 : 4;
            }
            return -1;
        }

        // Where a synthetic camera focus is wanted instead of the middle of the houses.
        private static Vector3? _focusOverride;

        // The two ring points farthest (in grid steps) from the first house of the row: a wall beside the last house, away from the others.
        private static void FarRingPair(VertexCastleState state, HashSet<int> painted, List<int> houses, out int first, out int second)
        {
            var steps = new Dictionary<int, int>();
            var queue = new Queue<int>();
            for (int i = 0; i < houses.Count; i++)
                if (i % 6 / 2 == 0) { steps[houses[i]] = 0; queue.Enqueue(houses[i]); }
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (int next in state.Topology.GetVertexNeighbors(at))
                    if (!steps.ContainsKey(next)) { steps[next] = steps[at] + 1; queue.Enqueue(next); }
            }
            first = second = -1;
            foreach (int point in painted)
                if (!houses.Contains(point) && (first < 0 || steps[point] > steps[first] || steps[point] == steps[first] && point < first)) first = point;
            foreach (int point in state.Topology.GetVertexNeighbors(first))
                if (painted.Contains(point) && !houses.Contains(point) && (second < 0 || steps[point] > steps[second] || steps[point] == steps[second] && point < second)) second = point;
        }

        // A synthetic panel of plaster with the real timber framing (DualHouseOpeningView.AppendFrame) round it: braces rarely fit on the real grid.
        private static void BraceDemo(GridRenderer grid, int near)
        {
            var view = FindFirstObjectByType<DualCastleView>();
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            object openings = typeof(DualCastleView).GetField("_houseOpenings", hidden)?.GetValue(view);
            var modules = typeof(DualCastleView).GetField("_wallModules", hidden)?.GetValue(view) as DualWallModuleSet;
            if (openings == null || modules == null) { Debug.LogError("[house-roof-demo] no house openings for the brace panel"); return; }
            var append = openings.GetType().GetMethod("AppendFrame", hidden);
            float height = (float)openings.GetType().GetField("_height", hidden).GetValue(openings);
            Vector2 start = grid.Data.Vertices[near] + new Vector2(0f, -2.4f);
            var parent = new GameObject("Brace panels").transform;
            parent.SetParent(grid.transform, false);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            // A blank face (posts, rail, braces) and a face with a window (posts beside it), side by side.
            var faces = new[] { (width: 1.3f, window: 0f, gap: 0f), (width: 1.3f, window: 0.13f, gap: 0.2f) };
            float x = 0f;
            foreach (var face in faces)
            {
                Vector2 a = start + new Vector2(x, 0f), b = a + new Vector2(face.width, 0f), centre = (a + b) * 0.5f;
                bool opening = face.window > 0f;
                append.Invoke(openings, new object[] { modules.Houses, (a, b, 0f, opening ? face.window : 0f, centre, 1 | (opening ? 2 : 0)), vertices, normals, triangles });
                var panel = CastleVisualStyle.Box(parent, "Plaster panel", new Vector3(centre.x, height * 0.5f, centre.y + 0.07f), new Vector3(face.width, height, 0.12f), CastleVisualStyle.PlasterFor(0), true);
                x += face.width + face.gap + 0.1f;
            }
            var mesh = new Mesh { name = "Brace panel timber", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            var timber = new GameObject("Brace panel timber");
            timber.transform.SetParent(parent, false);
            timber.AddComponent<MeshFilter>().sharedMesh = mesh;
            timber.AddComponent<MeshRenderer>().sharedMaterial = CastleVisualStyle.Wood;
            _focusOverride = grid.transform.TransformPoint(new Vector3(start.x + 1.0f, height * 0.5f, start.y));
            Debug.Log("[house-roof-demo] brace panels: " + vertices.Count + " timber vertices");
        }

        private static void Stage(SiegeDirector director, GridRenderer grid, VertexCastleState state, HashSet<int> painted, List<int> houses,
            string typeId, string form)
        {
            switch (form.StartsWith("ac11-grow-") ? "ac11-grow" : form)
            {
                case "ac11-grow":
                case "ac11-colours-stone":
                case "style-half":
                case "style-small":
                case "style-tall":
                case "style-long":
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
                    int neighbourLevels = form.StartsWith("ac11-") ? 5 : form == "lower-wall" ? 2 : form == "taller-wall" ? 5 : form == "style-half" ? 3 : form == "style-small" || form == "style-long" ? 4 : form == "style-tall" ? 6 : 4;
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
                case "ac11-braces":
                    BraceDemo(grid, houses[0]);
                    break;
                case "ac11-styles":
                case "ac11-damage":
                case "ac11-damage-chip":
                case "ac11-damage-test":
                case "ac11-damage-lose":
                case "ac11-damage-fire-chip":
                case "ac11-damage-fire-crack":
                case "ac11-damage-fire-lose":
                case "ac11-damage-fire-chip-lose":
                case "ac11-damage-fire-review":
                case "ac11-damage-fire-check":
                case "ac11-damage-fire-perf":
                case "ac11-off":
                    // A wall five blocks high beside the last house of the row, so that house has a stone base and the middle one does not.
                    FarRingPair(state, painted, houses, out int wallA, out int wallB);
                    var wallEdits = new List<VertexEdit>();
                    for (int level = 1; level < 5; level++)
                    {
                        wallEdits.Add(VertexEdit.Place(new VertexAddress(wallA, level), typeId, 0));
                        if (wallB >= 0) wallEdits.Add(VertexEdit.Place(new VertexAddress(wallB, level), typeId, 0));
                    }
                    state.ApplyEdits(wallEdits);
                    Debug.Log("[house-roof-demo] " + form + " wall beside the last house at " + wallA + "," + wallB);
                    if (!form.StartsWith("ac11-damage")) break;
                    if (form.StartsWith("ac11-damage-fire-")) { StageFire(director, state, houses, wallA, wallB, form); break; }
                    // Crack one block on each style and a wall block, break one framed block, then end the wave: Review keeps the marks.
                    if (!director.StartWave()) { Debug.LogError("[house-roof-demo] could not start the damage wave"); break; }
                    void Crack(int point, int level) =>
                        director.Health.Damage(new VertexAddress(point, level), director.Health.MaxHealthOf(new VertexAddress(point, level)) * (form == "ac11-damage-chip" ? 0.5f : 0.8f));
                    // Both rows of points, so the marks face the camera whichever way the row lies: plaster (A), framed (B), stone and framed (C).
                    foreach (int row in new[] { 0, 6 }) { Crack(houses[row], 1); Crack(houses[row + 2], 3); Crack(houses[row + 4], 1); Crack(houses[row + 5], 3); Crack(houses[row + 1], 1); }
                    Crack(wallA, 1); if (wallB >= 0) Crack(wallB, 1);
                    var framedBroken = new VertexAddress(houses[3], 3);
                    director.Health.Damage(framedBroken, director.Health.MaxHealthOf(framedBroken));
                    // Story 050 AC-10: "-test" stays in the wave, so the crack rims show; "-lose" then lets the keep fall (the Lose of the real flow).
                    if (form == "ac11-damage-lose") director.Health.Damage(state.KeepVertex, director.Health.KeepMaxHealth);
                    bool review = form != "ac11-damage-test" && form != "ac11-damage-lose" && director.EndWaveForDemo();
                    Debug.Log("[house-roof-demo] damage staged; framed block broken=" + !state.Contains(framedBroken) + " review=" + review + " phase=" + director.Phases.Current);
                    director.StartCoroutine(LogPatchAngles());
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

        /// <summary>
        /// Story 077 evidence: the story 050 row of houses (plaster A, framed B, stone and framed C, twice) struck during a wave, so the houses burn.
        /// "-chip" strikes to Chip, the others to Crack; the B house at index 3 is broken at its foot, so smoke rises over its rubble; a wall block is
        /// struck too and must not burn. "-lose" then lets the keep fall (Lose), "-chip-lose" the same at Chip; "-review" ends the wave won (the fire
        /// goes out); "-check" runs the lifecycle checks (AC-3); "-perf" strikes twenty house blocks and times the frames (AC-5).
        /// </summary>
        private static void StageFire(SiegeDirector director, VertexCastleState state, List<int> houses, int wallA, int wallB, string form)
        {
            if (!director.StartWave()) { Debug.LogError("[house-fire] could not start the wave"); return; }
            bool chip = form == "ac11-damage-fire-chip" || form == "ac11-damage-fire-chip-lose";
            void Hit(int point, int level, float share) =>
                director.Health.Damage(new VertexAddress(point, level), director.Health.MaxHealthOf(new VertexAddress(point, level)) * share);
            float strike = chip ? 0.5f : 0.8f;
            if (form == "ac11-damage-fire-perf")
            {
                // Every house block of the row, in turn at Chip and at Crack: the blocks with a free face burn (AC-5 asks for twenty).
                int struck = 0;
                for (int level = 0; level < 4; level++)
                    foreach (int point in houses)
                        if (state.Classify(new VertexAddress(point, level)) == CellShape.House) Hit(point, level, struck++ % 2 == 0 ? 0.5f : 0.8f);
                Debug.Log("[house-fire] perf: struck " + struck + " house blocks");
                director.StartCoroutine(FireFrames(director));
                return;
            }
            foreach (int row in new[] { 0, 6 }) { Hit(houses[row], 1, strike); Hit(houses[row + 2], 3, strike); Hit(houses[row + 4], 1, strike); Hit(houses[row + 5], 3, strike); Hit(houses[row + 1], 1, strike); }
            Hit(wallA, 1, strike);
            if (wallB >= 0) Hit(wallB, 1, strike);
            var broken = new VertexAddress(houses[3], 0);
            CellShape brokenShape = state.Classify(broken);
            Hit(houses[3], 0, 1f);
            Debug.Log("[house-fire] staged " + form + "; broken " + broken + " was " + brokenShape + ", fallen house=" + director.Health.IsFallenHouse(broken));
            if (form == "ac11-damage-fire-lose" || form == "ac11-damage-fire-chip-lose") director.Health.Damage(state.KeepVertex, director.Health.KeepMaxHealth);
            if (form == "ac11-damage-fire-review") director.EndWaveForDemo();
            director.StartCoroutine(FireReport(director, state, new VertexAddress(wallA, 1), broken, form == "ac11-damage-fire-check"));
        }

        // Story 077: waits until the damage view has drawn every mark (its face searches run on workers), at most ten seconds.
        private static System.Collections.IEnumerator SettleMarks(HealthDamageView damage)
        {
            for (int i = 0; i < 10; i++) yield return null;
            float until = Time.realtimeSinceStartup + 10f;
            while (damage.Behind > 0 && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 3; i++) yield return null;
        }

        // Story 077 evidence (AC-1, AC-2, AC-4): which blocks burn, their style and tier, and whether the fire shows; with "check", the AC-3
        // lifecycle checks: the fire matches a full redraw, a load and an undo, and clears on repair and on reset.
        private static System.Collections.IEnumerator FireReport(SiegeDirector director, VertexCastleState state, VertexAddress wall, VertexAddress broken, bool check)
        {
            for (int i = 0; i < 30; i++) yield return null; // the damage view binds to the siege in its first frames
            var damage = FindFirstObjectByType<HealthDamageView>(FindObjectsInactive.Include);
            GameObject marks = GameObject.Find("Damage Marks");
            Debug.Log("[house-fire] damage view " + (damage != null ? "found, enabled=" + damage.enabled + " active=" + damage.gameObject.activeInHierarchy + " fire=" + (damage.Fire != null) : "missing") +
                "; marks root " + (marks != null ? marks.transform.childCount + " children" : "missing"));
            if (damage == null || damage.Fire == null) { Debug.LogError("[house-fire] no damage view or no fire view"); yield break; }
            yield return SettleMarks(damage);
            Debug.Log("[house-fire] broken " + broken + " tier=" + director.Health.TierAt(broken) + " fallen house=" + director.Health.IsFallenHouse(broken) +
                " standing=" + state.Contains(broken) + " mark=" + (marks != null && marks.transform.Find("Damage Breach " + broken.VertexIndex + ":0") != null));
            Debug.Log("[house-fire] settled; behind=" + damage.Behind + " marks root " + (marks != null ? marks.transform.childCount + " children" : "missing"));
            HouseFireView fire = damage.Fire;
            Dictionary<VertexAddress, HouseStyle> styles = HouseStyleRule.Compute(state);
            foreach (VertexAddress block in fire.Blocks)
                Debug.Log("[house-fire] burning " + block + " tier=" + director.Health.TierAt(block) + " style=" +
                    (styles.TryGetValue(block, out HouseStyle style) ? style.ToString() : director.Health.IsFallenHouse(block) ? "rubble" : "none"));
            Debug.Log("[house-fire] tongues=" + fire.TongueCount + " puffs=" + fire.PuffCount + " burning=" + fire.Burning + " phase=" + director.Phases.Current +
                " end=" + director.EndState + " wall " + wall + " tier=" + director.Health.TierAt(wall) + " burns=" + new List<VertexAddress>(fire.Blocks).Contains(wall));
            // AC-1, AC-2: every Chip or Crack mark, its shape, its patches and its flame tongues (each patch of a house carries one flame).
            int perFlameCrack = director.Look.Fire.crack_tongues, perFlameChip = director.Look.Fire.chip_tongues;
            if (marks != null)
                foreach (Transform mark in marks.transform)
                {
                    string[] words = mark.name.Split(' ');
                    if (words.Length != 3 || (words[1] != "Chip" && words[1] != "Crack")) continue;
                    string[] at = words[2].Split(':');
                    var block = new VertexAddress(int.Parse(at[0]), int.Parse(at[1]));
                    int patches = 0;
                    foreach (Transform part in mark.GetComponentsInChildren<Transform>(true)) if (part.name == "Kiln Core patch") patches++;
                    int tongues = 0;
                    foreach (string line in fire.Describe().Split('\n'))
                        if (line.StartsWith(block.VertexIndex + ":" + block.Level + " ")) tongues = line.Split(new[] { " flame(" }, System.StringSplitOptions.None).Length - 1;
                    int expected = state.Classify(block) == CellShape.House ? patches * (words[1] == "Crack" ? perFlameCrack : perFlameChip) : 0;
                    Debug.Log("[house-fire-mark] " + block + " " + words[1] + " shape=" + state.Classify(block) + " patches=" + patches + " tongues=" + tongues +
                        (tongues == expected ? " ok" : " MISMATCH expected " + expected));
                }
            Debug.Log("[house-fire] fire\n" + fire.Describe());
            if (!check) yield break;

            int passed = 0, failed = 0;
            void Verdict(string name, bool ok, string detail)
            {
                if (ok) passed++; else failed++;
                Debug.Log("[house-fire-check] " + (ok ? "PASS " : "FAIL ") + name + (ok ? "" : ": " + detail));
            }
            string drawn = fire.Describe();
            Verdict("wall does not burn", !new List<VertexAddress>(fire.Blocks).Contains(wall), wall.ToString());
            Verdict("smoke over the broken house", fire.PuffCount > 0, "no puffs");
            // A full redraw: every mark drawn again from nothing.
            damage.RedrawAll();
            yield return SettleMarks(damage);
            Verdict("full redraw gives the same fire", fire.Describe() == drawn, fire.Describe());
            // A load (story 086): the saved damage put back on the castle as it stands.
            var entries = new List<(VertexAddress, float, CellShape)>(director.Health.DamageEntries);
            var rubble = new List<KeyValuePair<VertexAddress, CellShape>>(director.Health.RubbleEntries);
            director.Health.RestoreState(entries, rubble, director.Health.KeepFraction);
            yield return SettleMarks(damage);
            Verdict("load gives the same fire", fire.Describe() == drawn, fire.Describe());
            // An undo: the top storey of a burning stack taken off, then put back by the castle's undo.
            VertexAddress top = default;
            foreach (VertexAddress block in fire.Blocks)
                if (director.Health.TierAt(block) != DamageTier.Breach && state.Contains(new VertexAddress(block.VertexIndex, block.Level + 1)))
                { top = new VertexAddress(block.VertexIndex, block.Level + 1); break; }
            while (state.Contains(new VertexAddress(top.VertexIndex, top.Level + 1))) top = new VertexAddress(top.VertexIndex, top.Level + 1);
            bool removed = state.ApplyEdits(new List<VertexEdit> { VertexEdit.Remove(top) }) > 0;
            yield return SettleMarks(damage);
            string edited = fire.Describe();
            bool undone = state.Undo();
            yield return SettleMarks(damage);
            Verdict("undo gives the same fire", removed && undone && fire.Describe() == drawn, "removed " + top + "=" + removed + " undone=" + undone + " edited same=" + (edited == drawn) + "\n" + fire.Describe());
            // A repair clears that block's fire; a reset clears all of it.
            VertexAddress mended = default;
            foreach (VertexAddress block in fire.Blocks)
                if (director.Health.IsDamaged(block)) { mended = block; break; }
            director.Health.Repair(mended);
            yield return SettleMarks(damage);
            Verdict("repair clears the fire", !new List<VertexAddress>(fire.Blocks).Contains(mended), mended.ToString());
            director.Health.ResetAll();
            yield return SettleMarks(damage);
            Verdict("reset clears the fire", fire.TongueCount == 0 && fire.PuffCount == 0, fire.Describe());
            Debug.Log("[house-fire-check] " + passed + " passed, " + failed + " failed");
        }

        // Story 077 (AC-5): frame times during the wave once the marks have drawn: 900 frames, the worst, the 99th percentile and the mean.
        private static System.Collections.IEnumerator FireFrames(SiegeDirector director)
        {
            var damage = FindFirstObjectByType<HealthDamageView>();
            yield return SettleMarks(damage);
            for (int i = 0; i < 120; i++) yield return null;
            var times = new List<float>(900);
            int worstAt = 0;
            for (int i = 0; i < 900; i++)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000f);
                if (times[times.Count - 1] >= times[worstAt]) worstAt = times.Count - 1;
            }
            float mean = 0f;
            foreach (float time in times) mean += time / times.Count;
            times.Sort();
            HouseFireView fire = damage.Fire;
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[house-fire-perf] fire={0} tongues={1} burning blocks={2} enemies={3} phase={4} worst={5:F2}ms at frame {8} p99={6:F2}ms mean={7:F2}ms",
                fire != null ? "on" : "off", fire != null ? fire.TongueCount : 0, fire != null ? new List<VertexAddress>(fire.Blocks).Count : 0,
                director.Spawner.Alive.Count, director.Phases.Current, times[times.Count - 1], times[(int)(times.Count * 0.99f)], mean, worstAt));
        }

        // Story 050 AC-10 evidence: after the marks have drawn, one line per Kiln Core patch with its mark, centre, the yaw of its front
        // (the box's forward, 0 = +z), how far that front is turned off the nearest world axis, and the camera yaw that looks straight at it.
        private static System.Collections.IEnumerator LogPatchAngles()
        {
            for (int i = 0; i < 10; i++) yield return null;
            foreach (MeshFilter part in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (part.name != "Kiln Core patch" || !part.gameObject.activeInHierarchy) continue;
                Vector3 front = part.transform.forward;
                float yaw = Mathf.Repeat(Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg, 360f);
                float off = Mathf.Repeat(yaw, 90f);
                Transform mark = part.transform;
                while (mark.parent != null && !mark.name.StartsWith("Damage ")) mark = mark.parent;
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[house-damage-patch] {0} centre=({1:F3},{2:F3},{3:F3}) front yaw={4:F1} off axis={5:F1} camera yaw={6:F1}",
                    mark.name, part.transform.position.x, part.transform.position.y, part.transform.position.z, yaw, Mathf.Min(off, 90f - off), Mathf.Repeat(yaw + 180f, 360f)));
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
