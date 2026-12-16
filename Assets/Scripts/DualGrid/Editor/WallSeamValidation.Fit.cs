using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 045 slice 3 checks (<c>production/epics/castle-architect/story-045-bevelled-towers.md</c>): what touches an octagon tower fits it.
    /// Gatehouse plinths, tower doors, the place a shot leaves from and the kill marks are measured against the towers as drawn (AC-5).
    /// </summary>
    public static partial class WallSeamValidation
    {
        private static void CheckTowerFit(DualWallModuleSet set)
        {
            CheckDoorSides();
            CheckCrowdedDoors(set);
            CheckPlinths(set);
            CheckPlinthLiveUpdates(set);
            CheckMarksAndShots(set);
        }

        // The test grids, the game's board and the boards of forty other seeds.
        private static IEnumerable<GridData> Boards()
        {
            const int seeds = 40;
            yield return SquareGrid(false, null);
            yield return SquareGrid(true, null);
            yield return GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            for (int seed = 1; seed <= seeds; seed++) yield return GridGenerator.Generate(new GridSettings { Seed = seed }, Vector2Int.zero);
        }

        // Every point of the boards as a tower with a door to every neighbour: each has its own side of the octagon.
        private static void CheckDoorSides()
        {
            var look = new DualCastleLook();
            int boards = 0, points = 0, shared = 0;
            float closest = float.PositiveInfinity, narrowest = float.PositiveInfinity;
            foreach (GridData grid in Boards())
            {
                boards++;
                var topology = new QuadTopology(grid);
                for (int point = 0; point < grid.Vertices.Count; point++)
                {
                    points++;
                    TowerShaft shaft = TowerShaft.At(grid, topology, point, look.TowerSize);
                    List<Vector2> toward = topology.GetVertexNeighbors(point).Select(next => grid.Vertices[next] - shaft.Centre).ToList();
                    shared += toward.Count - toward.Select(shaft.SideToward).Distinct().Count();
                    for (int i = 0; i < toward.Count; i++)
                        for (int j = 0; j < i; j++) closest = Mathf.Min(closest, Vector2.Angle(toward[i], toward[j]));
                    narrowest = Mathf.Min(narrowest, shaft.SideLength);
                }
            }
            Log.AppendLine($"INFO tower points of {boards} boards: {points}, neighbours at least {closest:F1} degrees apart, narrowest side {narrowest:F3}");
            Check($"AC-5 neighbours that would share a side of the octagon for their doors (of {boards} boards)", 0, shared);
        }

        // The narrowest towers of the game's board, with a walkway on every neighbour but one (a tower closed in on all sides is a house), measured as drawn.
        private static void CheckCrowdedDoors(DualWallModuleSet set)
        {
            const int towers = 40;
            var look = new DualCastleLook();
            int frameTriangles = set.Details.GetPiece(WallDetail.DoorFrame).TriangleCount;
            int doors = 0, several = 0, sharing = 0, wide = 0, hanging = 0;
            float narrowest = float.PositiveInfinity, thinnest = float.PositiveInfinity;
            GridData grid = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            var topology = new QuadTopology(grid);
            List<int> narrowFirst = Enumerable.Range(0, grid.Vertices.Count).OrderBy(point => TowerShaft.At(grid, topology, point, look.TowerSize).Apothem).ToList();
            foreach (int point in narrowFirst.Take(towers))
            {
                int[] around = topology.GetVertexNeighbors(point).Skip(1).ToArray();
                int keep = Enumerable.Range(0, grid.Vertices.Count).OrderByDescending(each => Vector2.Distance(grid.Vertices[each], grid.Vertices[point])).First();
                var castle = new VertexCastleState(grid, topology, new BuildSettings(), KeepId, keep);
                castle.ApplyEdits(Enumerable.Range(0, 4).Select(level => VertexEdit.Place(new VertexAddress(point, level), BlockId, 0))
                    .Concat(around.SelectMany(next => Enumerable.Range(0, 2).Select(level => VertexEdit.Place(new VertexAddress(next, level), BlockId, 0)))).ToList());
                var sample = new Sample { Name = "crowded-" + point, Grid = grid, Castle = castle };
                DualCastleView view = BindView(sample, set);
                TowerShaft shaft = TowerShaft.At(grid, topology, point, look.TowerSize);
                var used = new List<int>();
                (Vector3[], int[])[] cells = { Soup(CellMeshes(view).Select(cell => cell.Value)) };
                foreach ((int walkway, GameObject _, Mesh mesh) in PointObjects(view, "_accessObjects"))
                {
                    if (!castle.Access.TryGetRun(walkway, out AccessRun run)) continue;
                    int here = run.Doors.Count(door => door.Walkway == walkway);
                    if (here == 0 || run.Doors.Any(door => door.Walkway == walkway && door.Tower != point)) continue;
                    foreach (DrawnPiece frame in PiecesOf(mesh, 2, Enumerable.Repeat(frameTriangles, here)))
                    {
                        doors++;
                        Vector2 middle = FootMiddle(frame), normal = shaft.NormalToward(middle - shaft.Centre), along = new Vector2(-normal.y, normal.x);
                        used.Add(shaft.SideToward(middle - shaft.Centre));
                        float half = frame.Corners.Max(corner => Mathf.Abs(Vector2.Dot(new Vector2(corner.x, corner.z) - shaft.Centre, along)));
                        if (half * 2f > shaft.SideLength * look.TowerDoorSideShare + WeldDistance) wide++;
                        narrowest = Mathf.Min(narrowest, shaft.SideLength);
                        thinnest = Mathf.Min(thinnest, half - shaft.SideLength * look.TowerDoorWidth * 0.5f);
                        // Somebody who steps out of the door stands on the walkway: right before the frame lies its floor.
                        float reach = frame.Corners.Max(corner => Vector2.Dot(new Vector2(corner.x, corner.z) - shaft.Centre, normal));
                        if (TopOf(cells, shaft.Centre + normal * reach) < frame.Bottom - WeldDistance) hanging++;
                    }
                }
                if (used.Count > 1) several++;
                sharing += used.Count - used.Distinct().Count();
                Release(view);
            }
            Log.AppendLine($"INFO the narrowest towers of the game board: {doors} doors, {several} towers with more than one, narrowest side {narrowest:F3}, thinnest frame {thinnest:F4}");
            Check("AC-5 towers with several doors: doors drawn on a side that has one already", 0, sharing);
            Check($"AC-5 towers with several doors: door frames wider than {look.TowerDoorSideShare} of their side", 0, wide);
            Check("AC-5 towers with several doors: doors with no walkway before them", 0, hanging);
            Check("AC-5 towers with several doors: every door has a frame, and there are towers with several doors", true, thinnest > WeldDistance && several > 0);
        }

        // Gatehouses without a batter: on the test grids with the towers at the gate and one point further, and on a game board.
        private static IEnumerable<(Sample Sample, int Gate)> PlinthSamples()
        {
            foreach (bool warped in new[] { false, true })
                foreach (int distance in new[] { 1, 2 })
                {
                    GridData grid = SquareGrid(warped, null);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
                    castle.ApplyEdits(All2(Row(2, 4, 5, 1), Row(6, 8, 5, 1), Column(5 - distance, 5, 1, 3), Column(5 + distance, 5, 1, 3)));
                    yield return (new Sample { Name = $"plinth-{distance}{(warped ? "-warped" : "-regular")}", Grid = grid, Castle = castle }, V(5, 5));
                }
            const int most = 24;
            GridData board = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            var topology = new QuadTopology(board);
            int found = 0;
            for (int gate = 0; gate < board.Vertices.Count && found < most; gate++)
            {
                int[] around = topology.GetVertexNeighbors(gate);
                if (topology.IsBorderVertex(gate) || around.Length != 4) continue;
                int keep = Enumerable.Range(0, board.Vertices.Count).OrderByDescending(each => Vector2.Distance(board.Vertices[each], board.Vertices[gate])).First();
                var castle = new VertexCastleState(board, topology, new BuildSettings(), KeepId, keep);
                // A wall point beyond each gate tower, so that the towers are walls at the ground.
                var edits = new List<VertexEdit>();
                foreach (int tower in new[] { around[0], around[2] })
                {
                    int beyond = topology.GetVertexNeighbors(tower).OrderByDescending(each => Vector2.Distance(board.Vertices[each], board.Vertices[gate])).First();
                    edits.AddRange(Enumerable.Range(0, 3).Select(level => VertexEdit.Place(new VertexAddress(tower, level), BlockId, 0)));
                    edits.Add(VertexEdit.Place(new VertexAddress(beyond, 0), BlockId, 0));
                }
                castle.ApplyEdits(edits);
                if (!VertexClassifier.TryGetGatehouse(castle, new VertexAddress(gate, 0), out _, out _, out _, out _)) continue;
                found++;
                yield return (new Sample { Name = "plinth-board-" + gate, Grid = board, Castle = castle }, gate);
            }
        }

        // The plinth of a gatehouse tower is a closed regular octagon of the old height and reach, and stays out of the passage.
        private static void CheckPlinths(DualWallModuleSet set)
        {
            const int flarePart = 1, perEdge = 8;
            var look = new DualCastleLook();
            float height = look.TowerFlareHeight * new BuildSettings().BlockHeight;
            float deepest = 0f;
            int plinths = 0, boards = 0, missing = 0, unsound = 0, uneven = 0, offLevel = 0, inPassage = 0, flickers = 0;
            foreach ((Sample sample, int gate) in PlinthSamples())
            {
                VertexCastleState castle = sample.Castle;
                DualCastleView view = BindView(sample, set);
                VertexClassifier.TryGetGatehouse(castle, new VertexAddress(gate, 0), out int wallA, out int wallB, out int towerA, out int towerB);
                Mesh gatehouse = PointObjects(view, "_gatehouses").Single(entry => entry.Point == gate).Mesh;
                Vector3[] vertices = gatehouse.vertices;
                int[] flare = gatehouse.GetTriangles(flarePart);
                if (sample.Name.StartsWith("plinth-board")) boards++;
                Vector2 at = sample.Grid.Vertices[gate], start = (at + sample.Grid.Vertices[wallA]) * 0.5f, end = (at + sample.Grid.Vertices[wallB]) * 0.5f;
                Vector2 along = (end - start).normalized, across = new Vector2(-along.y, along.x);
                float opening = (end - start).magnitude * (0.5f - look.PierWidth);
                int[] around = castle.Topology.GetVertexNeighbors(gate);
                float depth = around.Average(next => Vector2.Distance(at, sample.Grid.Vertices[next])) * 0.5f * (1f + look.GatehouseDepthOvershoot);
                for (int half = 0; half < 2; half++) // both plinths are the same piece
                {
                    plinths++;
                    int[] own = flare.Skip(half * flare.Length / 2).Take(flare.Length / 2).ToArray();
                    int point = half == 0 ? towerA : towerB;
                    TowerShaft shaft = TowerShaft.At(sample.Grid, castle.Topology, point, look.TowerSize);
                    float ground = castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                    var mesh = new Mesh { vertices = own.Select(index => vertices[index]).ToArray() };
                    mesh.triangles = Enumerable.Range(0, own.Length).ToArray();
                    SeamReport seams = Weld(new List<KeyValuePair<string, Mesh>> { new KeyValuePair<string, Mesh>("plinth", mesh) });
                    if (own.Length == 0 || seams.Open + seams.SameDirection + seams.NonManifold > 0) unsound++;
                    Vector3[] corners = mesh.vertices;
                    if (Mathf.Abs(corners.Min(v => v.y) - ground) > WeldDistance || Mathf.Abs(corners.Max(v => v.y) - ground - height) > WeldDistance) offLevel++;
                    // A side stands out as far as the others, or not at all; only one whose foot would come before the opening may be missing.
                    bool regular = true;
                    for (int side = 0; side < TowerShaft.Sides; side++)
                    {
                        Vector2 normal = shaft.Normal(side);
                        float reach = shaft.Apothem * look.TowerFlareScale, furthest = corners.Max(v => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, normal));
                        bool clear = Enumerable.Range(-perEdge, 2 * perEdge + 1).All(step => Mathf.Abs(Vector2.Dot(shaft.Centre + normal * reach +
                            new Vector2(-normal.y, normal.x) * (reach * Mathf.Tan(Mathf.PI / TowerShaft.Sides) * step / perEdge) - (start + end) * 0.5f, along)) > opening);
                        if (!clear) missing++;
                        regular &= clear ? Mathf.Abs(furthest - reach) < WeldDistance : furthest < shaft.Apothem;
                    }
                    if (!regular) uneven++;
                    bool inside = false;
                    for (int i = 0; i < corners.Length; i++)
                        for (int s = 0; s < perEdge; s++)
                        {
                            Vector3 p = Vector3.Lerp(corners[i], corners[i % 3 == 2 ? i - 2 : i + 1], (float)s / perEdge);
                            Vector2 from = new Vector2(p.x, p.z) - (start + end) * 0.5f;
                            if (Mathf.Abs(Vector2.Dot(from, across)) >= depth || Mathf.Abs(Vector2.Dot(from, along)) >= opening - WeldDistance) continue;
                            inside = true;
                            deepest = Mathf.Max(deepest, (opening - Mathf.Abs(Vector2.Dot(from, along))) / opening);
                        }
                    if (inside && inPassage++ < 3) Log.AppendLine($"  {sample.Name}: the plinth of tower {point} stands in the passage, shaft {opening - corners.Min(v => Mathf.Abs(Vector2.Dot(new Vector2(v.x, v.z) - (start + end) * 0.5f, along))):F3} of {opening:F3}, walls {Vector2.Angle(sample.Grid.Vertices[wallA] - at, sample.Grid.Vertices[wallB] - at):F0} degrees, apothem {shaft.Apothem:F3}");
                    var rest = new Mesh { vertices = vertices };
                    rest.triangles = Enumerable.Range(0, gatehouse.subMeshCount).Where(part => part != flarePart).SelectMany(part => gatehouse.GetTriangles(part)).ToArray();
                    var round = CellMeshes(view).Select(cell => cell.Value).Concat(PointObjects(view, "_towers").Select(entry => entry.Mesh)).Append(rest);
                    int coplanar = CoplanarPoints(mesh, round, shaft.Centre, shaft.Apothem * 3f);
                    if (coplanar > 0 && flickers++ < 3) Log.AppendLine($"  {sample.Name}: {coplanar} points of the plinth of tower {point} lie in another face");
                    UnityEngine.Object.DestroyImmediate(mesh);
                    UnityEngine.Object.DestroyImmediate(rest);
                }
                Release(view);
            }
            Log.AppendLine($"INFO plinths reach at most {deepest:P1} of the half opening into a passage");
            Check($"AC-5 plinths of gatehouse towers with an open, flipped or doubled edge (of {plinths}, {boards} gatehouses on the game board)", "0, any True", $"{unsound}, any {boards > 0}");
            Check($"AC-5 plinths not level from the ground to {height:F3} over it", 0, offLevel);
            Check($"AC-5 plinths whose sides do not all stand {look.TowerFlareScale} times as far out as the shaft's, but for {missing} sides that would come before a passage", 0, uneven);
            Check("AC-5 plinths that stand in the passage", 0, inPassage);
            Check("AC-2 plinths with a face lying in a cell, a tower or the gatehouse (flicker)", 0, flickers);
        }

        // A tower between two gates has a plinth from each: both stay out of both passages, also when the second gate or a moat comes later.
        private static void CheckPlinthLiveUpdates(DualWallModuleSet set)
        {
            List<VertexEdit> first = All2(Row(1, 2, 5, 1), Column(2, 5, 1, 3), Row(4, 4, 5, 3), Row(4, 4, 6, 1)), second = All2(Row(6, 7, 5, 1), Column(6, 5, 1, 3));
            Sample sample = LiveSample("live-plinth", _ => first);
            DualCastleView live = BindView(sample, set);
            void Compare(string label, int gatehouses)
            {
                DualCastleView fresh = BindFresh(sample, set, live.Cutaway.HiddenAbove);
                Dictionary<int, string> Hashes(DualCastleView view) => PointObjects(view, "_gatehouses").ToDictionary(entry => entry.Point, entry => HashOf(entry.Mesh));
                Dictionary<int, string> wanted = Hashes(fresh), drawn = Hashes(live);
                Release(fresh);
                Check($"AC-4 {label}: gatehouses, and how many differ from a fresh view", $"{gatehouses}, 0",
                    $"{drawn.Count}, {wanted.Keys.Union(drawn.Keys).Count(gate => !wanted.TryGetValue(gate, out string a) || !drawn.TryGetValue(gate, out string b) || a != b)}");
            }
            Compare("one gatehouse", 1);
            sample.Castle.ApplyEdits(second);
            Compare("a second gatehouse on the same tower", 2);
            sample.Castle.ApplyWater(new[] { V(4, 4) }, true);
            Compare("a moat beside that tower", 2);
            sample.Castle.ApplyEdits(second.AsEnumerable().Reverse().Select(edit => VertexEdit.Remove(edit.Vertex)).ToList());
            Compare("the second gatehouse is gone", 1);
            Release(live);
        }

        private static (float Low, float High) Extent(IEnumerable<Vector3> corners, Func<Vector3, float> along)
        {
            List<float> values = corners.Select(along).ToList();
            return (values.Min(), values.Max());
        }

        // AC-5: the tower shape reported to the siege views is the tower as drawn, the kill marks hug it, and a shot leaves outside the cap.
        private static void CheckMarksAndShots(DualWallModuleSet set)
        {
            const int directions = 64;
            var look = new DualCastleLook();
            SiegeLookSettings.MarkLook marks = SiegeLookSettings.Parse(System.IO.File.ReadAllText(SiegeLookPath)).Marks;
            float block = new BuildSettings().BlockHeight;
            float shot = TowerFireSettings.Parse(System.IO.File.ReadAllText(TowerDataPath)).ProjectileSize * 0.5f;
            int crowns = 0, cones = 0, wrongShape = 0, buried = 0, looseNotch = 0, looseBand = 0, looseSoot = 0, blockedShots = 0, offTop = 0;
            BatterSettings batter = GameBatter();
            var samples = TowerSamples().Concat(DetailSamples()).ToList();
            foreach (Sample sample in samples)
            {
                sample.Castle.SetBatter(batter);
                DualCastleView view = BindView(sample, set);
                Dictionary<int, Mesh> flares = PointObjects(view, "_batters").ToDictionary(entry => entry.Point, entry => entry.Mesh);
                foreach (DrawnCap cap in DrawnCaps(view, sample, set))
                {
                    if (!view.TryGetTowerShape(cap.Block, out TowerShape shape) || shape.Cap != cap.Cap)
                    {
                        wrongShape++;
                        continue;
                    }
                    bool crown = cap.Cap == TowerCap.Crown;
                    if (crown) crowns++;
                    else cones++;
                    TowerShaft shaft = shape.Shaft;
                    int point = cap.Block.VertexIndex;
                    float ground = sample.Castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight, top = cap.Foot;
                    float Out(Vector3 v, int side) => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, shaft.Normal(side));
                    float Along(Vector3 v, int side) => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, new Vector2(-shaft.Normal(side).y, shaft.Normal(side).x));

                    // The reported shape against the drawn triangles.
                    float capOut = cap.Body.Max(v => Out(v, 0));
                    bool right = Mathf.Abs(capOut - shape.CapApothem) < WeldDistance && Mathf.Abs(cap.Top - cap.Foot - shape.CapRise) < WeldDistance;
                    if (!crown) right &= Mathf.Abs(cap.Body.Where(v => Out(v, 0) > capOut - WeldDistance).Max(v => v.y) - top - shape.EaveHeight) < WeldDistance;
                    for (int side = 0; crown && side < TowerShaft.Sides; side++)
                    {
                        List<Vector3> crenel = cap.Crenels.OrderByDescending(each => each.Average(v => Out(v, side))).First();
                        (float low, float high) = Extent(crenel, v => Out(v, side));
                        (float left, float rightmost) = Extent(crenel, v => Along(v, side));
                        right &= Mathf.Abs((low + high) * 0.5f - shape.CrenelDistance) < 0.01f && Mathf.Abs(high - low - shape.CrenelSize.x) < 0.01f &&
                            Mathf.Abs(rightmost - left - shape.CrenelSize.z) < 0.01f && Mathf.Abs(crenel.Max(v => v.y) - top - shape.CapRise - shape.CrenelSize.y) < 0.01f;
                    }
                    if (flares.TryGetValue(point, out Mesh foot)) right &= Mathf.Abs(foot.vertices.Max(v => v.y) - ground - shape.ShaftStart) < WeldDistance;
                    if (!right && wrongShape++ < 3) Log.AppendLine($"  {sample.Name}: the shape of the tower at {point} is not the one drawn");

                    // The marks on it: first the last notches, then the crown band.
                    foreach (int kills in new[] { marks.notch_cap, marks.notch_cap + 1 })
                    {
                        var root = new GameObject("Marks");
                        var markView = new TowerMarkView(root.transform, point, marks, null, null);
                        for (int kill = 0; kill < kills; kill++) markView.AddKill();
                        markView.SetSootAngle(shaft.Turn);
                        markView.Redraw(shape, ground, top, block);
                        var soot = new List<(int Side, float Low, float High, float Bottom, float Top, float Width)>();
                        foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>())
                        {
                            List<Vector3> corners = part.sharedMesh.vertices.Select(part.transform.TransformPoint).ToList();
                            (float bottom, float high) = Extent(corners, v => v.y);
                            if (part.name.EndsWith("soot"))
                            {
                                Vector2 middle = new Vector2(corners.Average(v => v.x), corners.Average(v => v.z)) - shaft.Centre;
                                int side = shaft.SideToward(middle);
                                (float inner, float outer) = Extent(corners, v => Out(v, side));
                                (float left, float rightmost) = Extent(corners, v => Along(v, side));
                                soot.Add((side, inner, outer, bottom, high, rightmost - left));
                                continue;
                            }
                            bool band = part.name.StartsWith("Crown");
                            float around = band && crown ? capOut : shaft.Apothem;
                            // Each side lies a little outside the side of the tower it goes round: neither sunk in nor floating.
                            bool hugs = Enumerable.Range(0, TowerShaft.Sides).All(side =>
                            {
                                float past = corners.Max(v => Out(v, side)) - around;
                                return past > WeldDistance && past < shaft.Apothem * 0.15f;
                            });
                            if (band)
                            {
                                bool onPlace = crown ? bottom > top && high < cap.Top : high < top + WeldDistance && bottom > ground + shape.ShaftStart;
                                if (!hugs || !onPlace) looseBand++;
                            }
                            else
                            {
                                if (!hugs) looseNotch++;
                                if (bottom < ground + shape.ShaftStart || high > top) buried++;
                            }
                        }
                        // Three neighbouring sides, the middle one toward the first shot, each dark over its crenel or its piece of eave.
                        int half = marks.soot_merlon_count / 2;
                        bool placed = soot.Select(each => each.Side).OrderBy(side => side).SequenceEqual(
                            Enumerable.Range(-half, marks.soot_merlon_count).Select(offset => (offset + TowerShaft.Sides) % TowerShaft.Sides).OrderBy(side => side));
                        foreach (var each in soot)
                            placed &= crown
                                ? each.Low < shape.CrenelDistance - shape.CrenelSize.x * 0.5f && each.High > shape.CrenelDistance + shape.CrenelSize.x * 0.5f &&
                                    each.Top > cap.Top + shape.CrenelSize.y &&
                                    each.Bottom + (each.Top - each.Bottom) * CastleArchitect.View.CastleVisualStyle.BevelFraction < cap.Top + WeldDistance && each.Width > shape.CrenelSize.z
                                : each.Low < capOut && each.High > capOut && each.High < capOut + 0.02f && each.Bottom < top && each.Top > top + shape.EaveHeight;
                        if (!placed) looseSoot++;
                        UnityEngine.Object.DestroyImmediate(root);
                    }

                    // A shot's whole body starts past the widest side of the cap, between its foot and the tops of its crenels.
                    for (int i = 0; i < directions; i++)
                    {
                        float angle = 2f * Mathf.PI * i / directions;
                        var toward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        Vector3 from = shape.FiringOffset(toward, shot);
                        var flat = new Vector2(from.x, from.z);
                        float past = Enumerable.Range(0, TowerShaft.Sides).Max(side => Vector2.Dot(flat, shaft.Normal(side))) - capOut;
                        if (past < shot - WeldDistance || Vector2.Angle(flat, toward) > 0.1f) blockedShots++;
                        if (crown ? Mathf.Abs(from.y - shape.CapRise - look.CrenelHeight * block) > WeldDistance : from.y < 0f || from.y > shape.EaveHeight) offTop++;
                    }
                }
                Release(view);
            }
            Check($"AC-5 towers whose reported shape is not the one drawn (of {crowns} crowns, {cones} cones)", "0, both True", $"{wrongShape}, both {crowns > 0 && cones > 0}");
            Check("AC-5 kill notches that float off their shaft or sink into it", 0, looseNotch);
            Check("AC-5 kill notches in a tower's foot or over its top", 0, buried);
            Check("AC-5 crown bands not round the crown, or not under the eave of a cone", 0, looseBand);
            Check("AC-5 towers whose soot is not on the crenels or the eave toward the first shot", 0, looseSoot);
            Check($"AC-5 shots that leave from inside a cap or off their line (of {directions} directions each)", 0, blockedShots);
            Check("AC-5 shots that do not leave at the top of the crenels or at the eave", 0, offTop);
        }
    }
}
