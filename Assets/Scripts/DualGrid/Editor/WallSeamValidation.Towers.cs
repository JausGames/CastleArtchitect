using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 045 slice 1 checks (<c>production/epics/castle-architect/story-045-bevelled-towers.md</c>): octagon tower columns in every place
    /// the shaft decides (AC-1, AC-2), their live updates (AC-7) and the timing ring with four towers (AC-10).
    /// </summary>
    public static partial class WallSeamValidation
    {
        // Name, keep point, edits, terrain level of a quad column.
        private static IEnumerable<(string Name, (int X, int Y) Keep, List<VertexEdit> Edits, Func<int, int> Terrain)> TowerLayouts()
        {
            (int, int) far = (0, 10);
            Func<int, int> step = column => column >= 5 ? 1 : 0;
            foreach (int blocks in new[] { 1, 3, 6 }) yield return ("tower-alone" + blocks, far, Column(5, 5, 0, blocks), null);
            yield return ("tower-line", far, All2(Row(3, 7, 5, 2), Column(5, 5, 2, 5)), null);
            yield return ("tower-line-end", far, All2(Row(3, 6, 5, 2), Column(3, 5, 2, 4)), null);
            yield return ("tower-corner", far, All2(Row(3, 7, 3, 2), Row(7, 7, 4, 2), Row(7, 7, 5, 2), Column(7, 3, 2, 4)), null);
            yield return ("tower-tee", far, All2(Row(3, 7, 3, 2), Row(5, 5, 4, 2), Row(5, 5, 5, 2), Column(5, 3, 2, 4)), null);
            yield return ("tower-setback", far, All2(Row(3, 7, 5, 2), Row(3, 7, 6, 2), Column(5, 5, 2, 4)), null);
            yield return ("tower-house", far, All2(Row(4, 6, 4, 1), Row(4, 6, 5, 1), Row(4, 6, 6, 1), Column(5, 4, 1, 3)), null);
            yield return ("tower-air", far, All2(Column(5, 5, 0, 3), Column(6, 5, 1, 4)), null);
            yield return ("tower-pier", far, All2(Column(2, 5, 0, 3), Column(8, 5, 0, 3), Row(3, 7, 5, 2, 3), Column(5, 5, 3, 5)), null);
            yield return ("tower-step-alone", far, Column(5, 5, 0, 3), step);
            yield return ("tower-step", far, All2(Row(3, 7, 5, 2), Column(5, 5, 2, 4)), step);
            yield return ("tower-step-low", far, All2(Row(3, 7, 5, 2), Column(4, 5, 2, 4)), step);
            // Over air beside a block on other ground: they meet at one height, not on one level number.
            yield return ("tower-step-air", far, All2(Column(4, 5, 0, 3), Column(5, 5, 2, 5), Column(6, 5, 0, 2)), step);
            yield return ("tower-step-air-wall", far, All2(Column(4, 5, 0, 3), Column(5, 5, 2, 5), Row(6, 7, 5, 2)), step);
            yield return ("tower-step-air-high", far, All2(Column(5, 5, 0, 3), Column(6, 5, 2, 5)), step);
            yield return ("tower-border", far, Column(5, 0, 0, 3), null);
            yield return ("tower-border-corner", far, Column(0, 0, 0, 3), null);
            yield return ("tower-border-line", far, All2(Row(3, 7, 0, 2), Column(5, 0, 2, 4)), null);
            yield return ("tower-diagonal", far, All2(Column(4, 4, 0, 3), Column(5, 5, 0, 3)), null);
            yield return ("tower-keep", (6, 5), Column(5, 5, 0, 4), null);
        }

        private static IEnumerable<Sample> TowerSamples()
        {
            foreach (bool warped in new[] { false, true })
                foreach (var layout in TowerLayouts())
                {
                    GridData grid = SquareGrid(warped, layout.Terrain);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(layout.Keep.X, layout.Keep.Y));
                    castle.ApplyEdits(layout.Edits);
                    yield return new Sample { Name = layout.Name + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
                }
        }

        // What this story redraws in a sample, as the dumps name it: the cells with something solid at a tower's point, on the tower's levels
        // and the ones right above and below, and the door parts of the walkways with a door in a tower. On a terrain step also the cells of a
        // block beside the tower at its height, whose level number is another. And the feet of battered towers and the flares that share a cell
        // with one, which end at it. The rest must not change.
        private static HashSet<string> CellsAtTowers(Sample sample)
        {
            var lines = new HashSet<string>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in sample.Castle.Blocks)
            {
                if (sample.Castle.Classify(block.Key) != CellShape.Tower) continue;
                for (int level = block.Key.Level - 1; level <= block.Key.Level + 1; level++)
                    if (Solid(sample.Castle, block.Key.VertexIndex, level))
                        foreach (int quad in sample.Castle.Topology.GetVertexQuads(block.Key.VertexIndex))
                            lines.Add($"{sample.Name} cell {new DualCellAddress(quad, level)} ");
                int tower = block.Key.VertexIndex;
                bool battered = sample.Castle.Batter != null && block.Key.Level == 0 && BatterRule.IsBattered(sample.Castle, tower, sample.Castle.Batter);
                foreach (int quad in sample.Castle.Topology.GetVertexQuads(tower))
                    foreach (int point in sample.Grid.Quads[quad])
                    {
                        if (battered) lines.Add($"{sample.Name} flare {point} ");
                        int rise = sample.Castle.GroundLevel(point) - sample.Castle.GroundLevel(tower);
                        for (int level = block.Key.Level - rise - 1; level <= block.Key.Level - rise + 1 && rise != 0; level++)
                            if (Solid(sample.Castle, point, level)) lines.Add($"{sample.Name} cell {new DualCellAddress(quad, level)} ");
                    }
            }
            foreach (AccessDoor door in sample.Castle.Access.Runs.SelectMany(run => run.Doors))
                for (int part = 1; part < AccessParts.Length; part++) lines.Add($"{sample.Name} {AccessParts[part]} {door.Walkway} ");
            return lines;
        }

        private static bool Solid(VertexCastleState castle, int point, int level) =>
            castle.Contains(new VertexAddress(point, level)) || castle.IsColumn(new VertexAddress(point, level));

        private static void CheckTowers(DualWallModuleSet set)
        {
            foreach (Sample sample in TowerSamples().Concat(DetailSamples().Where(sample => CountShape(sample, CellShape.Tower) > 0)))
            {
                CheckSampleSeams(sample, set);
                if (sample.Name.StartsWith("tower-")) Check(sample.Name + ": has a tower", true, CountShape(sample, CellShape.Tower) > 0);
                if (sample.Name.StartsWith("tower-air")) Check(sample.Name + ": has a tower over air", true, sample.Castle.Blocks.Any(block =>
                    block.Key.Level > 0 && sample.Castle.Classify(block.Key) == CellShape.Tower && !Solid(sample.Castle, block.Key.VertexIndex, block.Key.Level - 1)));
                if (sample.Name.StartsWith("tower-house")) Check(sample.Name + ": has a house", true, CountShape(sample, CellShape.House) > 0);
            }
            CheckDrawnTowers(set);
            CheckTowerGaps(set);
            CheckTowerBases(set);
            CheckTowerMismatch(set);
            CheckTowerLiveUpdates(set);
            CheckTowerCaps(set);
            CheckCapLiveUpdates(set);
            CheckTowerFit(set);
            CheckTowerDamage(set);
            CheckDamageEvents(set);
            CheckWidestDoors(set);
        }

        // The areas of the eight flat sides of a tower column, and the furthest any of their corners lies off its side's plane.
        private static (float Smallest, float Largest, float Off) SidesOf(Mesh mesh, TowerShaft shaft)
        {
            const float step = 2f * Mathf.PI / TowerShaft.Sides;
            var areas = new float[TowerShaft.Sides];
            float off = 0f;
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]], cross = Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a);
                if (Mathf.Abs(cross.y) > 0.01f * cross.magnitude) continue; // a bevel, a groove, the roof or the foot
                float side = (Mathf.Atan2(cross.z, cross.x) - shaft.Turn) / step;
                if (Mathf.Abs(side - Mathf.Round(side)) > 0.25f) continue; // a corner bevel, half a step off
                areas[((Mathf.RoundToInt(side) % TowerShaft.Sides) + TowerShaft.Sides) % TowerShaft.Sides] += cross.magnitude * 0.5f;
                Vector2 normal = shaft.NormalToward(new Vector2(cross.x, cross.z));
                for (int corner = 0; corner < 3; corner++)
                {
                    Vector3 v = vertices[triangles[t + corner]];
                    off = Mathf.Max(off, Mathf.Abs(Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, normal) - shaft.Apothem));
                }
            }
            return (areas.Min(), areas.Max(), off);
        }

        // AC-1, read from the drawn columns: no tower block is procedural, every column is a closed regular octagon of the right size.
        private static void CheckDrawnTowers(DualWallModuleSet set)
        {
            const float same = 1e-3f; // share of a side's area
            int blocks = 0, procedural = 0, columns = 0, uneven = 0, unsound = 0, caught = 0, wrongSpan = 0;
            float narrowest = float.PositiveInfinity, widest = 0f, size = new DualCastleLook().TowerSize;
            foreach (Sample sample in ReferenceSamples())
            {
                if (CountShape(sample, CellShape.Tower) == 0) continue;
                DualCastleView view = BindView(sample, set);
                (int count, int fallback) = view.CountTowerBlocks();
                blocks += count;
                procedural += fallback;
                foreach ((int point, GameObject child, Mesh whole) in PointObjects(view, "_towers"))
                {
                    Mesh mesh = WithoutCaps(child, whole, set, false); // the shaft; CheckTowerCaps looks at what stands on it
                    TowerShaft shaft = TowerShaft.At(sample.Grid, sample.Castle.Topology, point, size);
                    narrowest = Mathf.Min(narrowest, shaft.Apothem);
                    widest = Mathf.Max(widest, shaft.Apothem);
                    columns++;
                    // From the foot of its lowest tower block to the top of its highest.
                    float ground = sample.Castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight, height = new BuildSettings().BlockHeight;
                    List<int> levels = sample.Castle.Blocks.Where(block => block.Key.VertexIndex == point && sample.Castle.Classify(block.Key) == CellShape.Tower)
                        .Select(block => block.Key.Level).ToList();
                    if (Mathf.Abs(mesh.vertices.Min(v => v.y) - ground - levels.Min() * height) > WeldDistance ||
                        Mathf.Abs(mesh.vertices.Max(v => v.y) - ground - (levels.Max() + 1) * height) > WeldDistance) wrongSpan++;
                    bool Regular(Mesh drawn)
                    {
                        (float smallest, float largest, float off) = SidesOf(drawn, shaft);
                        return smallest > 0f && largest - smallest <= same * largest && off < WeldDistance;
                    }
                    if (!Regular(mesh)) uneven++;
                    SeamReport seams = Weld(new List<KeyValuePair<string, Mesh>> { new KeyValuePair<string, Mesh>("tower", mesh) });
                    if (seams.Open + seams.SameDirection + seams.NonManifold > 0) unsound++;
                    Mesh squeezed = UnityEngine.Object.Instantiate(mesh);
                    squeezed.vertices = squeezed.vertices.Select(v => new Vector3(shaft.Centre.x + (v.x - shaft.Centre.x) * (1f - MismatchPull), v.y, v.z)).ToArray();
                    if (!Regular(squeezed)) caught++;
                    UnityEngine.Object.DestroyImmediate(squeezed);
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
                Release(view);
            }
            Log.AppendLine($"INFO tower columns: {columns}, apothem {narrowest:F3} to {widest:F3}");
            Check($"AC-1 tower blocks that stayed procedural in all samples (of {blocks})", 0, procedural);
            Check($"AC-1 tower columns whose eight sides are not equal and equally far from the axis (of {columns})", 0, uneven);
            Check($"AC-1 tower columns that do not reach from their lowest to their highest tower block (of {columns})", 0, wrongSpan);
            Check($"that check catches a column squeezed by {MismatchPull:P0}", columns, caught);
            Check($"AC-2 tower columns with an open, flipped or doubled edge (of {columns})", 0, unsound);
        }

        // The battered feet (owner, 2026-12-15): every one is a closed skirt, level all round, whose slopes stand equally far out from the
        // octagon with feet of equal length, on ground no lower than the tower's, and no face of it lies in a face of what is round it.
        // Toward water and gateways it has no slope, as the procedural flares have none.
        private static void CheckTowerBases(DualWallModuleSet set)
        {
            var look = new DualCastleLook();
            float top = look.BatterFlareHeight * new BuildSettings().BlockHeight - look.BatterLedgeDrop;
            int bases = 0, missing = 0, unsound = 0, uneven = 0, offLevel = 0, floating = 0, overEdge = 0, flickers = 0, closedSides = 0;
            BatterSettings batter = GameBatter();
            foreach (Sample sample in DetailSamples().Concat(TowerSamples()))
            {
                VertexCastleState castle = sample.Castle;
                castle.SetBatter(batter);
                DualCastleView view = BindView(sample, set);
                Dictionary<int, Mesh> flares = PointObjects(view, "_batters").ToDictionary(entry => entry.Point, entry => entry.Mesh);
                foreach (int point in Enumerable.Range(0, sample.Grid.Vertices.Count))
                {
                    if (!castle.IsBattered(point) || castle.Classify(new VertexAddress(point, 0)) != CellShape.Tower) continue;
                    bases++;
                    if (!flares.TryGetValue(point, out Mesh mesh))
                    {
                        missing++;
                        continue;
                    }
                    SeamReport seams = Weld(new List<KeyValuePair<string, Mesh>> { new KeyValuePair<string, Mesh>("foot", mesh) });
                    if (seams.Open + seams.SameDirection + seams.NonManifold > 0) unsound++;
                    Vector3[] vertices = mesh.vertices;
                    float ground = castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                    if (Mathf.Abs(vertices.Min(v => v.y) - ground) > WeldDistance || Mathf.Abs(vertices.Max(v => v.y) - ground - top) > WeldDistance) offLevel++;

                    TowerShaft shaft = TowerShaft.At(sample.Grid, castle.Topology, point, look.TowerSize);
                    int[] neighbours = castle.Topology.GetVertexNeighbors(point);
                    float footLine = shaft.Apothem + neighbours.Average(next => Vector2.Distance(sample.Grid.Vertices[next], shaft.Centre)) * 0.5f * batter.Width;
                    var closed = new HashSet<int>();
                    foreach (int next in neighbours)
                        if (castle.IsWater(next) || VertexClassifier.IsGateway(castle.Classify(new VertexAddress(next, 0))))
                            for (int by = -1; by <= 1; by++) closed.Add((shaft.SideToward(sample.Grid.Vertices[next] - shaft.Centre) + by + TowerShaft.Sides) % TowerShaft.Sides);
                    closedSides += closed.Count;
                    List<Vector2> feet = vertices.Where(v => v.y < ground + WeldDistance).Select(v => new Vector2(v.x, v.z)).ToList();
                    var lengths = new List<float>();
                    bool regular = true;
                    for (int side = 0; side < TowerShaft.Sides; side++)
                    {
                        float turn = shaft.Turn + 2f * Mathf.PI * side / TowerShaft.Sides;
                        Vector2 normal = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), along = new Vector2(-normal.y, normal.x);
                        float Out(Vector2 p) => Vector2.Dot(p - shaft.Centre, normal);
                        float furthest = vertices.Max(v => Out(new Vector2(v.x, v.z)));
                        if (closed.Contains(side))
                        {
                            regular &= furthest < shaft.Apothem; // nothing shows past the shaft there
                            continue;
                        }
                        regular &= Mathf.Abs(furthest - footLine) < WeldDistance;
                        if (closed.Contains((side + 1) % TowerShaft.Sides) || closed.Contains((side + TowerShaft.Sides - 1) % TowerShaft.Sides)) continue;
                        List<float> onLine = feet.Where(p => Out(p) > footLine - WeldDistance).Select(p => Vector2.Dot(p - shaft.Centre, along)).ToList();
                        lengths.Add(onLine.Count == 0 ? 0f : onLine.Max() - onLine.Min());
                    }
                    if (!regular || (lengths.Count > 0 && (lengths.Min() <= 0f || lengths.Max() - lengths.Min() > WeldDistance))) uneven++;

                    int outside = 0;
                    foreach (Vector2 foot in feet.Distinct())
                    {
                        List<int> under = Enumerable.Range(0, sample.Grid.Quads.Count).Where(quad => InQuad(sample.Grid, quad, foot)).ToList();
                        if (under.Count == 0) outside++;
                        else if (under.Min(quad => castle.Topology.GroundLevel(quad)) < castle.GroundLevel(point)) floating++;
                    }
                    if (outside > 0) overEdge++;

                    var round = CellMeshes(view).Select(cell => cell.Value).Concat(PointObjects(view, "_towers").Select(entry => entry.Mesh))
                        .Concat(flares.Where(entry => entry.Key != point).Select(entry => entry.Value));
                    int coplanar = CoplanarPoints(mesh, round, shaft.Centre, footLine * 1.5f);
                    if (coplanar > 0 && flickers++ < 3) Log.AppendLine($"  {sample.Name}: {coplanar} points of the foot of tower {point} lie in another face");
                }
                Release(view);
            }
            Log.AppendLine($"INFO feet of battered towers: {bases}, {closedSides} sides without a slope toward water or a gateway, {overEdge} feet reaching over the edge of the board");
            Check($"battered towers without a foot round their octagon (of {bases})", "0, any True", $"{missing}, any {bases > 0}");
            Check("AC-2 feet of battered towers with an open, flipped or doubled edge", 0, unsound);
            Check("AC-1 feet of battered towers whose sides are not equal and equally far out, or that show toward water or a gateway", 0, uneven);
            Check($"feet of battered towers not level from their ground to {top:F3} above it, the top of the walls' flares", 0, offLevel);
            Check("foot corners of battered towers over ground lower than the tower's", 0, floating);
            Check("AC-2 feet of battered towers with a face lying in a cell, tower or wall flare beside it (flicker)", 0, flickers);
            Check("the samples hold battered towers beside water or a gateway, and on the edge of the board", true, closedSides > 0 && overEdge > 0);
        }

        private static bool InQuad(GridData grid, int quad, Vector2 p)
        {
            int left = 0;
            for (int i = 0; i < 4; i++)
                if (Cross2(grid.Vertices[grid.Quads[quad][(i + 1) % 4]] - grid.Vertices[grid.Quads[quad][i]], p - grid.Vertices[grid.Quads[quad][i]]) >= 0f) left++;
            return left == 4 || left == 0;
        }

        // How many probe points on the faces of a mesh, its underside left out, lie in a face of the other meshes near a place.
        private static int CoplanarPoints(Mesh mesh, IEnumerable<Mesh> others, Vector2 near, float reach)
        {
            const float parallel = 0.9999f;
            var faces = new List<(Vector3 A, Vector3 B, Vector3 C, Vector3 Normal)>();
            foreach (Mesh other in others)
            {
                Vector3[] v = other.vertices;
                int[] t = other.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], middle = (a + b + c) / 3f;
                    if (Vector2.Distance(new Vector2(middle.x, middle.z), near) < reach) faces.Add((a, b, c, Vector3.Cross(b - a, c - a).normalized));
                }
            }
            int found = 0;
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]], normal = Vector3.Cross(b - a, c - a).normalized;
                if (normal.y < -parallel) continue;
                foreach (Vector3 w in new[] { new Vector3(1, 1, 1), new Vector3(4, 1, 1), new Vector3(1, 4, 1), new Vector3(1, 1, 4) })
                {
                    Vector3 p = (a * w.x + b * w.y + c * w.z) / (w.x + w.y + w.z);
                    foreach ((Vector3 A, Vector3 B, Vector3 C, Vector3 Normal) face in faces)
                    {
                        if (Mathf.Abs(Vector3.Dot(face.Normal, normal)) < parallel || Mathf.Abs(Vector3.Dot(p - face.A, face.Normal)) > WeldDistance) continue;
                        if (Vector3.Dot(Vector3.Cross(face.B - face.A, p - face.A), face.Normal) < 0f || Vector3.Dot(Vector3.Cross(face.C - face.B, p - face.B), face.Normal) < 0f ||
                            Vector3.Dot(Vector3.Cross(face.A - face.C, p - face.C), face.Normal) < 0f) continue;
                        found++;
                        break;
                    }
                }
            }
            return found;
        }

        // AC-2: no gap between a tower and a block beside it, nor between a tower and what it stands on. Points in the joint between the
        // neighbour's end and the tower's axis must lie inside the tower or inside the neck.
        private static void CheckTowerGaps(DualWallModuleSet set)
        {
            float height = new BuildSettings().BlockHeight;
            int joints = 0, points = 0, gaps = 0, withoutNeck = 0, stands = 0, hollow = 0, stubs = 0;
            foreach (Sample sample in TowerSamples().Concat(DetailSamples()))
            {
                VertexCastleState castle = sample.Castle;
                if (CountShape(sample, CellShape.Tower) == 0) continue;
                DualCastleView view = BindView(sample, set);
                // Without the caps: the open feet of their crenels would upset the ray count of Inside.
                var columns = PointObjects(view, "_towers").ToDictionary(entry => entry.Point, entry =>
                {
                    Mesh shaft = WithoutCaps(entry.Object, entry.Mesh, set, false);
                    (Vector3[] vertices, int[] triangles) soup = (shaft.vertices, shaft.triangles);
                    UnityEngine.Object.DestroyImmediate(shaft);
                    return soup;
                });
                (Vector3[] vertices, int[] triangles) cells = Soup(CellMeshes(view).Select(cell => cell.Value));
                bool IsTower(int point, int level) => castle.Contains(new VertexAddress(point, level)) && castle.Classify(new VertexAddress(point, level)) == CellShape.Tower;
                float Ground(int point) => castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                foreach (int tower in columns.Keys)
                {
                    bool InTower(Vector3 p) => Inside(columns[tower].vertices, columns[tower].triangles, p);
                    Vector2 axis = sample.Grid.Vertices[tower];
                    foreach (int quad in castle.Topology.GetVertexQuads(tower))
                    {
                        int[] corners = sample.Grid.Quads[quad];
                        int at = Array.IndexOf(corners, tower);
                        Vector2 centre = corners.Aggregate(Vector2.zero, (sum, corner) => sum + sample.Grid.Vertices[corner]) / 4f;
                        foreach (int beside in new[] { corners[(at + 1) % 4], corners[(at + 3) % 4] })
                            for (int level = 0; level < castle.LevelCap; level++)
                            {
                                if (!Solid(castle, beside, level)) continue; // another tower only on other ground: at one height, not on one level
                                joints++;
                                int gapsHere = 0;
                                foreach (float up in new[] { 0.11f, 0.5f, 0.82f }) // clear of the bevels of the top and the underside
                                {
                                    float y = Ground(beside) + (level + up) * height;
                                    int towerLevel = Mathf.FloorToInt((y - Ground(tower)) / height);
                                    bool towerHere = IsTower(tower, towerLevel);
                                    if (!towerHere && Solid(castle, tower, towerLevel)) continue; // a wall or pier there fills its quarter itself
                                    foreach (float along in new[] { 0.13f, 0.52f, 0.97f })
                                        foreach (float inward in new[] { 0.01f, 0.07f, 0.17f, 0.37f, 0.71f })
                                        {
                                            Vector2 end = Vector2.Lerp((axis + sample.Grid.Vertices[beside]) * 0.5f, centre, along), flat = Vector2.Lerp(end, axis, inward);
                                            var p = new Vector3(flat.x, y, flat.y);
                                            if (!towerHere)
                                            {
                                                if (!Inside(cells.vertices, cells.triangles, p)) continue;
                                                if (stubs++ < 3) Log.AppendLine($"  {sample.Name}: a neck toward tower {tower} from {beside} at level {level}, where no tower stands at that height");
                                                continue;
                                            }
                                            points++;
                                            if (InTower(p)) continue;
                                            withoutNeck++;
                                            if (!Inside(cells.vertices, cells.triangles, p)) gapsHere++;
                                        }
                                }
                                if (gapsHere == 0) continue;
                                if (gaps++ < 3) Log.AppendLine($"  {sample.Name}: {gapsHere} points of the joint of tower {tower} and {beside} at level {level} lie in the open");
                            }
                    }
                    for (int level = 1; level < castle.LevelCap; level++)
                    {
                        if (!IsTower(tower, level) || IsTower(tower, level - 1) || !Solid(castle, tower, level - 1)) continue;
                        stands++;
                        TowerShaft shaft = TowerShaft.At(sample.Grid, castle.Topology, tower, new DualCastleLook().TowerSize);
                        for (int i = 0; i < TowerShaft.Sides; i++)
                        {
                            float turn = 0.3f + 2f * Mathf.PI * i / TowerShaft.Sides;
                            Vector2 flat = axis + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (shaft.Apothem * 0.5f);
                            float joint = Ground(tower) + level * height;
                            if (InTower(new Vector3(flat.x, joint + WeldDistance, flat.y)) &&
                                Inside(cells.vertices, cells.triangles, new Vector3(flat.x, joint - WeldDistance, flat.y))) continue;
                            hollow++;
                        }
                    }
                }
                Release(view);
            }
            Log.AppendLine($"INFO tower joints: {points} points in {joints} joints, {withoutNeck} of them outside the octagon, where only the neck closes the joint");
            Check($"AC-2 joints of a tower and the block beside it with a gap (of {joints})", 0, gaps);
            Check("AC-2 points of a neck where no tower stands at its height", 0, stubs);
            Check("the joints hold points that only a neck fills", true, withoutNeck > 0);
            Check($"AC-2 points where a tower does not rest on the block it stands on (of {stands} towers on a wall, pier or house)", 0, hollow);
            Check("the samples hold towers that stand on a block", true, stands > 0);
        }

        private static (Vector3[] vertices, int[] triangles) Soup(IEnumerable<Mesh> meshes)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Mesh mesh in meshes)
            {
                int first = vertices.Count;
                vertices.AddRange(mesh.vertices);
                triangles.AddRange(mesh.triangles.Select(index => first + index));
            }
            return (vertices.ToArray(), triangles.ToArray());
        }

        // A joint piece that is narrower at its top than the next one at its foot must open an edge.
        private static void CheckTowerMismatch(DualWallModuleSet set)
        {
            DualWallModuleSet bad = Clone(set, (code, top, mesh) => mesh);
            DualTowerPieceSet pieces = UnityEngine.Object.Instantiate(set.Towers);
            var serialized = new SerializedObject(pieces);
            SerializedProperty joint = serialized.FindProperty("_slots").GetArrayElementAtIndex((int)TowerPiece.Joint).FindPropertyRelative("Mesh");
            Mesh narrow = UnityEngine.Object.Instantiate((Mesh)joint.objectReferenceValue);
            narrow.vertices = narrow.vertices.Select(v => v.y > 0.99f ? new Vector3(v.x * (1f - MismatchPull), v.y, v.z * (1f - MismatchPull)) : v).ToArray();
            joint.objectReferenceValue = narrow;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var modules = new SerializedObject(bad);
            modules.FindProperty("_towers").objectReferenceValue = pieces;
            modules.ApplyModifiedPropertiesWithoutUndo();
            foreach (Sample sample in TowerSamples().Where(sample => sample.Name.StartsWith("tower-alone3")))
                Check(sample.Name + ": the seam check catches a mismatched tower piece (open edges found)", true, SeamsOf(sample, bad, out int _).Open > 0);
        }

        // AC-7: place, undo, redo, remove, an edit while the cut is down, the cut moved through every level, a siege and a load.
        private static void CheckTowerLiveUpdates(DualWallModuleSet set)
        {
            LiveCases("a wall point raised to a tower", set, Row(3, 7, 5, 2), Column(5, 5, 2, 4), new VertexAddress(V(5, 5), 3), Column(6, 5, 2, 3));
            LiveCases("a tower in a wall line", set, All2(Row(3, 7, 5, 2), Column(5, 5, 2, 4)), Column(6, 5, 2, 4), new VertexAddress(V(5, 5), 3), Column(4, 5, 2, 5));
            LiveCases("a wall built up to a tower", set, Column(5, 5, 0, 4), Column(6, 5, 0, 2), new VertexAddress(V(5, 5), 3), Column(5, 6, 0, 3));
            LiveCases("a tower beside a house", set, All2(Row(4, 6, 4, 1), Row(4, 6, 5, 1), Row(4, 6, 6, 1), Column(5, 4, 1, 2)), Column(5, 4, 2, 4),
                new VertexAddress(V(4, 4), 0), Column(6, 4, 1, 3));
            LiveCases("a tower on a pier", set, All2(Column(2, 5, 0, 3), Column(8, 5, 0, 3), Row(3, 7, 5, 2, 3)), Column(5, 5, 3, 5),
                new VertexAddress(V(4, 5), 2), Column(6, 5, 3, 4));
            Func<int, int> step = column => column >= 5 ? 1 : 0;
            LiveCases("a tower over air at a terrain step", set, All2(Column(4, 5, 0, 3), Column(5, 5, 2, 4)), Row(6, 7, 5, 2), new VertexAddress(V(5, 5), 3),
                Column(6, 5, 2, 3), step);
            LiveCases("a tower over air on the high side of a step", set, All2(Column(5, 5, 0, 3), Column(6, 5, 2, 4)), All2(Column(6, 5, 4, 5), Column(5, 5, 3, 4)),
                new VertexAddress(V(6, 5), 4), Column(5, 4, 0, 3), step);
            LiveCases("a battered tower at a terrain step", set, Row(3, 7, 5, 2), Column(5, 5, 2, 5), new VertexAddress(V(6, 5), 1), Column(6, 5, 1, 4), step);
            Sample stepped = LiveSample("live-step-cuts", _ => All2(Column(4, 5, 0, 3), Column(5, 5, 2, 5), Row(6, 7, 5, 3)), step);
            DualCastleView cutView = BindView(stepped, set);
            foreach (int cut in new[] { 4, 3, 2, 1, 0, 2, 4 })
            {
                cutView.Cutaway.Set(cut);
                CompareLive("a terrain step: cut at level " + cut, cutView, stepped, set);
            }
            cutView.Cutaway.Toggle(4);
            CompareLive("a terrain step: cut removed", cutView, stepped, set);
            Release(cutView);

            Sample sample = LiveDetailSample("live-towers", All2(SquareRing(3, 7, 2), Column(3, 5, 2, 5), Column(5, 5, 0, 5)));
            VertexCastleState castle = sample.Castle;
            DualCastleView live = BindView(sample, set);
            foreach (int cut in new[] { 4, 3, 2, 1, 0, 3 })
            {
                live.Cutaway.Set(cut);
                CompareLive("towers: cut at level " + cut, live, sample, set);
            }
            live.Cutaway.Toggle(3);
            CompareLive("towers: cut removed", live, sample, set);
            VertexCastleSnapshot before = castle.Capture();
            castle.BeginSiege();
            castle.TryDemolish(new VertexAddress(V(3, 5), 4));
            CompareLive("towers in a siege: a top block destroyed", live, sample, set);
            castle.TryDemolish(new VertexAddress(V(5, 5), 2));
            castle.CollapseUnsupported();
            CompareLive("towers in a siege: a tower broken in the middle", live, sample, set);
            castle.TryDemolish(new VertexAddress(V(3, 4), 1));
            CompareLive("towers in a siege: the wall beside a tower destroyed", live, sample, set);
            castle.TryDemolish(new VertexAddress(V(3, 5), 0));
            castle.CollapseUnsupported();
            CompareLive("towers in a siege: a tower fallen", live, sample, set);
            castle.EndSiege();
            CompareLive("towers: the siege ended", live, sample, set);
            Check("towers: the snapshot changed the castle", true, castle.Restore(before));
            CompareLive("towers: loaded from the snapshot", live, sample, set);
            Release(live);
        }

        // AC-10: the 24-point 4-block ring with two towers in it, which its wall-walk reaches, and two free-standing ones inside,
        // five blocks each, so a block still fits on top (the height limit is six).
        private static Sample TowerRing()
        {
            Sample ring = LiveDetailSample("ring24-towers", All2(SquareRing(2, 8, 4), Column(2, 5, 4, 5), Column(8, 5, 4, 5), Column(4, 4, 0, 5), Column(6, 6, 0, 5)));
            var reached = new HashSet<int>(ring.Castle.Access.Runs.SelectMany(run => run.Doors).Select(door => door.Tower));
            Check("the timing ring has two towers with doors and two without", "reached True True, free True True",
                $"reached {reached.Contains(V(2, 5))} {reached.Contains(V(8, 5))}, " +
                $"free {!reached.Contains(V(4, 4))} {!reached.Contains(V(6, 6))}");
            return ring;
        }
    }
}
