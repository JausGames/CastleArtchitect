using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        // These predicates are also called by the original story-045 checks. Fault proofs therefore exercise the same
        // acceptance boundary, rather than a second oracle which a broken original check could silently bypass.
        private static bool FitDoorWidth(float half, float sideLength, float share) => half * 2f <= sideLength * share + WeldDistance;
        private static bool FitDoorFloor(float floor, float bottom) => floor >= bottom - WeldDistance;
        private static bool FitPlinthLevel(IEnumerable<Vector3> corners, float ground, float height) =>
            Mathf.Abs(corners.Min(v => v.y) - ground) <= WeldDistance && Mathf.Abs(corners.Max(v => v.y) - ground - height) <= WeldDistance;
        private static bool FitPointInPassage(Vector2 from, Vector2 across, Vector2 along, float depth, float opening) =>
            Mathf.Abs(Vector2.Dot(from, across)) < depth && Mathf.Abs(Vector2.Dot(from, along)) < opening - WeldDistance;
        private static bool FitPlinthSides(IEnumerable<Vector3> corners, TowerShaft shaft, float scale, Vector2 centre, Vector2 along, float opening, out int absent)
        {
            const int perEdge = 8;
            bool regular = true;
            absent = 0;
            for (int side = 0; side < TowerShaft.Sides; side++)
            {
                Vector2 normal = shaft.Normal(side);
                float reach = shaft.Apothem * scale, furthest = corners.Max(v => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, normal));
                bool clear = Enumerable.Range(-perEdge, 2 * perEdge + 1).All(step => Mathf.Abs(Vector2.Dot(shaft.Centre + normal * reach +
                    new Vector2(-normal.y, normal.x) * (reach * Mathf.Tan(Mathf.PI / TowerShaft.Sides) * step / perEdge) - centre, along)) > opening);
                if (!clear) absent++;
                regular &= clear ? Mathf.Abs(furthest - reach) < WeldDistance : furthest < shaft.Apothem;
            }
            return regular;
        }
        private static bool FitMarkHugs(IEnumerable<Vector3> corners, TowerShaft shaft, float around) =>
            Enumerable.Range(0, TowerShaft.Sides).All(side =>
            {
                float past = corners.Max(v => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, shaft.Normal(side))) - around;
                return past > WeldDistance && past < shaft.Apothem * 0.15f;
            });
        private static bool FitBandHeight(bool crown, float bottom, float high, float top, float capTop, float shaftStart) =>
            crown ? bottom > top && high < capTop : high < top + WeldDistance && bottom > shaftStart;
        private static bool FitNotchHeight(float bottom, float high, float shaftStart, float shaftTop) => bottom >= shaftStart && high <= shaftTop;
        private static bool FitSoot(bool crown, float low, float high, float bottom, float top, float width,
            TowerShape shape, float capTop, float capOut, float shaftTop) => crown
                ? low < shape.CrenelDistance - shape.CrenelSize.x * 0.5f && high > shape.CrenelDistance + shape.CrenelSize.x * 0.5f &&
                  top > capTop + shape.CrenelSize.y && bottom + (top - bottom) * CastleArchitect.View.CastleVisualStyle.BevelFraction < capTop + WeldDistance && width > shape.CrenelSize.z
                : low < capOut && high > capOut && high < capOut + 0.02f && bottom < shaftTop && top > shaftTop + shape.EaveHeight;
        private static bool FitShotClear(float past, float shot, Vector2 flat, Vector2 toward) =>
            past >= shot - WeldDistance && Vector2.Angle(flat, toward) <= 0.1f;
        private static bool FitShotHeight(bool crown, float y, float rise, float crenelHeight, float eaveHeight) =>
            crown ? Mathf.Abs(y - rise - crenelHeight) <= WeldDistance : y >= 0f && y <= eaveHeight;

        /// <summary>Prove inherited tower fit checks against displaced real geometry and firing anchors; throws on any missed fault.</summary>
        public static void RunFitFaults()
        {
            Log.Clear();
            _failures = 0;
            string path = "production/qa/evidence/story-046-bevelled-gates/fit-fault-validation.log";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "RESULT FAIL: interrupted before proof completion");
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            bool completed = false;
            try
            {
                ProofDoorPredicates(set);
                ProofPlinthPredicates(set);
                ProofMarkAndShotPredicates(set);
                completed = true;
            }
            finally
            {
                Log.AppendLine(completed && _failures == 0 ? "RESULT PASS" : "RESULT FAIL: " + _failures + (completed ? "" : " (interrupted)"));
                File.WriteAllText(path, Log.ToString());
            }
            if (_failures != 0) throw new InvalidOperationException("Inherited tower fit fault proofs failed: " + path);
        }

        private static void ProofDoorPredicates(DualWallModuleSet set)
        {
            var look = new DualCastleLook();
            Sample sample = TowerSamples().First(each => each.Name == "tower-line-regular");
            DualCastleView view = BindView(sample, set);
            int measured = 0;
            try
            {
                (Vector3[], int[])[] cells = { Soup(CellMeshes(view).Select(each => each.Value)) };
                foreach ((int walkway, GameObject _, Mesh mesh) in PointObjects(view, "_accessObjects"))
                {
                    if (!sample.Castle.Access.TryGetRun(walkway, out AccessRun run)) continue;
                    var doors = run.Doors.Where(door => door.Walkway == walkway).ToArray();
                    int count = set.Details.GetPiece(WallDetail.DoorFrame).TriangleCount;
                    var frames = PiecesOf(mesh, 2, Enumerable.Repeat(count, doors.Length));
                    for (int i = 0; i < frames.Count; i++)
                    {
                        DrawnPiece frame = frames[i];
                        TowerShaft shaft = TowerShaft.At(sample.Grid, sample.Castle.Topology, doors[i].Tower, look.TowerSize);
                        Vector2 middle = FootMiddle(frame), normal = shaft.NormalToward(middle - shaft.Centre), along = new Vector2(-normal.y, normal.x);
                        float half = frame.Corners.Max(v => Mathf.Abs(Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, along)));
                        float reach = frame.Corners.Max(v => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, normal));
                        float floor = TopOf(cells, shaft.Centre + normal * reach);
                        Check("fit fault door: rendered frame width accepted", true, FitDoorWidth(half, shaft.SideLength, look.TowerDoorSideShare));
                        Check("fit fault door: frame widened past octagon side rejected", false, FitDoorWidth(shaft.SideLength, shaft.SideLength, look.TowerDoorSideShare));
                        Check("fit fault door: rendered walkway contact accepted", true, FitDoorFloor(floor, frame.Bottom));
                        Check("fit fault door: raised frame with no floor rejected", false, FitDoorFloor(floor, floor + 0.05f));
                        measured++;
                    }
                }
                Check("fit fault door: real frames exercised", true, measured > 0);
            }
            finally { Release(view); }
        }

        private static void ProofPlinthPredicates(DualWallModuleSet set)
        {
            var item = PlinthSamples().First();
            DualCastleView view = BindView(item.Sample, set);
            try
            {
                Mesh gateway = PointObjects(view, "_gatehouses").Single(each => each.Point == item.Gate).Mesh;
                Vector3[] source = gateway.vertices;
                int[] indices = gateway.GetTriangles(1);
                List<Vector3> corners = indices.Select(index => source[index]).ToList();
                float ground = corners.Min(v => v.y), height = new DualCastleLook().TowerFlareHeight * new BuildSettings().BlockHeight;
                Check("fit fault plinth: rendered ground/height accepted", true, FitPlinthLevel(corners, ground, height));
                Check("fit fault plinth: floating skirt rejected", false, FitPlinthLevel(corners.Select(v => v + Vector3.up * 0.05f), ground, height));
                Check("fit fault plinth: over-tall skirt rejected", false, FitPlinthLevel(corners.Select(v => new Vector3(v.x, ground + (v.y - ground) * 2f, v.z)), ground, height));
                VertexClassifier.TryGetGatehouse(item.Sample.Castle, new VertexAddress(item.Gate, 0), out int wallA, out int wallB, out int towerA, out _);
                Vector2 at = item.Sample.Grid.Vertices[item.Gate];
                Vector2 start = (at + item.Sample.Grid.Vertices[wallA]) * 0.5f, end = (at + item.Sample.Grid.Vertices[wallB]) * 0.5f;
                TowerShaft shaft = TowerShaft.At(item.Sample.Grid, item.Sample.Castle.Topology, towerA, new DualCastleLook().TowerSize);
                List<Vector3> one = indices.Take(indices.Length / 2).Select(index => source[index]).ToList();
                float opening = (end - start).magnitude * (0.5f - new DualCastleLook().PierWidth);
                Check("fit fault plinth: rendered equal side reaches accepted", true, FitPlinthSides(one, shaft, new DualCastleLook().TowerFlareScale, (start + end) * 0.5f, (end - start).normalized, opening, out _));
                Check("fit fault plinth: stretched skirt footprint rejected", false, FitPlinthSides(one.Select(v => new Vector3(shaft.Centre.x + (v.x - shaft.Centre.x) * 1.5f, v.y, shaft.Centre.y + (v.z - shaft.Centre.y) * 1.5f)), shaft, new DualCastleLook().TowerFlareScale, (start + end) * 0.5f, (end - start).normalized, opening, out _));
                // Passage-clearance is the same signed projection predicate used for every sampled plinth edge in CheckPlinths.
                Vector2 along = Vector2.right, across = Vector2.up;
                Check("fit fault plinth: outside passage is clear", false, FitPointInPassage(new Vector2(0.6f, 0f), across, along, 0.5f, 0.5f));
                Check("fit fault plinth: planted skirt point in passage detected", true, FitPointInPassage(new Vector2(0.4f, 0f), across, along, 0.5f, 0.5f));
                // Exercise the existing welded topology detector with actual plinth faces, then remove/reverse/duplicate a face.
                var mesh = new Mesh { vertices = source };
                mesh.triangles = indices;
                try
                {
                    bool Sound() { SeamReport report = Weld(new List<KeyValuePair<string, Mesh>> { new KeyValuePair<string, Mesh>("fault plinth", mesh) }); return report.Open + report.SameDirection + report.NonManifold == 0; }
                    Check("fit fault plinth: rendered closed mesh accepted", true, Sound());
                    Check("fit fault plinth: planted coplanar duplicate detected", true, CoplanarPoints(mesh, new[] { mesh }, shaft.Centre, shaft.Apothem * 3f) > 0);
                    mesh.triangles = indices.Skip(3).ToArray();
                    Check("fit fault plinth: missing face rejected", false, Sound());
                    int[] flipped = (int[])indices.Clone();
                    int save = flipped[1]; flipped[1] = flipped[2]; flipped[2] = save;
                    mesh.triangles = flipped;
                    Check("fit fault plinth: flipped face rejected", false, Sound());
                    mesh.triangles = indices.Concat(indices.Take(3)).ToArray();
                    Check("fit fault plinth: doubled face rejected", false, Sound());
                }
                finally { UnityEngine.Object.DestroyImmediate(mesh); }
            }
            finally { Release(view); }
        }

        private static void ProofMarkAndShotPredicates(DualWallModuleSet set)
        {
            var look = new DualCastleLook();
            SiegeLookSettings.MarkLook marks = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath)).Marks;
            float block = new BuildSettings().BlockHeight;
            float shot = TowerFireSettings.Parse(File.ReadAllText(TowerDataPath)).ProjectileSize * 0.5f;
            var done = new HashSet<TowerCap>();
            int notches = 0, bands = 0, sootSegments = 0;
            foreach (Sample sample in TowerSamples())
            {
                DualCastleView view = BindView(sample, set);
                try
                {
                    foreach (DrawnCap cap in DrawnCaps(view, sample, set))
                    {
                        if (done.Contains(cap.Cap) || !view.TryGetTowerShape(cap.Block, out TowerShape shape)) continue;
                        bool crown = cap.Cap == TowerCap.Crown;
                        TowerShaft shaft = shape.Shaft;
                        float ground = sample.Castle.GroundLevel(cap.Block.VertexIndex) * sample.Grid.TerrainLevelHeight, top = cap.Foot;
                        float Out(Vector3 v, int side) => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, shaft.Normal(side));
                        float capOut = cap.Body.Max(v => Out(v, 0));
                        foreach (int kills in new[] { marks.notch_cap, marks.notch_cap + 1 })
                        {
                            var root = new GameObject("Fault proof marks");
                            try
                            {
                                var markView = new TowerMarkView(root.transform, cap.Block.VertexIndex, marks, null, null);
                                for (int kill = 0; kill < kills; kill++) markView.AddKill();
                                markView.SetSootAngle(shaft.Turn);
                                markView.Redraw(shape, ground, top, block);
                                foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>())
                                {
                                    List<Vector3> corners = part.sharedMesh.vertices.Select(part.transform.TransformPoint).ToList();
                                    float bottom = corners.Min(v => v.y), high = corners.Max(v => v.y);
                                    string label = $"fit fault {cap.Cap} {part.name}";
                                    if (part.name.EndsWith("soot"))
                                    {
                                        sootSegments++;
                                        Vector2 middle = new Vector2(corners.Average(v => v.x), corners.Average(v => v.z)) - shaft.Centre;
                                        int side = shaft.SideToward(middle);
                                        float low = corners.Min(v => Out(v, side)), outer = corners.Max(v => Out(v, side));
                                        Vector2 tangent = new Vector2(-shaft.Normal(side).y, shaft.Normal(side).x);
                                        float width = corners.Max(v => Vector2.Dot(new Vector2(v.x, v.z), tangent)) - corners.Min(v => Vector2.Dot(new Vector2(v.x, v.z), tangent));
                                        bool Fits(float a, float b, float c, float d, float e) => FitSoot(crown, a, b, c, d, e, shape, cap.Top, capOut, top);
                                        Check(label + " rendered contact accepted", true, Fits(low, outer, bottom, high, width));
                                        Check(label + " lifted above cap rejected", false, Fits(low, outer, high + 1f, high + 2f, width));
                                        Check(label + " buried inside cap rejected", false, Fits(low, low, bottom, high, width));
                                        if (crown) Check(label + " too narrow to cover crenel rejected", false, Fits(low, outer, bottom, high, 0f));
                                        else Check(label + " floating far outside eave rejected", false, Fits(low, capOut + 0.1f, bottom, high, width));
                                        continue;
                                    }
                                    bool band = part.name.StartsWith("Crown");
                                    if (band) bands++; else notches++;
                                    float around = band && crown ? capOut : shaft.Apothem;
                                    Check(label + " rendered radial contact accepted", true, FitMarkHugs(corners, shaft, around));
                                    IEnumerable<Vector3> Scale(float factor) => corners.Select(v => new Vector3(shaft.Centre.x + (v.x - shaft.Centre.x) * factor, v.y, shaft.Centre.y + (v.z - shaft.Centre.y) * factor));
                                    Check(label + " shrunken into shaft rejected", false, FitMarkHugs(Scale(0.5f), shaft, around));
                                    Check(label + " floated off shaft rejected", false, FitMarkHugs(Scale(2f), shaft, around));
                                    if (band)
                                    {
                                        Check(label + " rendered vertical place accepted", true, FitBandHeight(crown, bottom, high, top, cap.Top, ground + shape.ShaftStart));
                                        Check(label + " displaced above tower rejected", false, FitBandHeight(crown, top + 2f, top + 3f, top, cap.Top, ground + shape.ShaftStart));
                                    }
                                    else
                                    {
                                        Check(label + " rendered shaft height accepted", true, FitNotchHeight(bottom, high, ground + shape.ShaftStart, top));
                                        Check(label + " lowered into foot rejected", false, FitNotchHeight(ground + shape.ShaftStart - 0.05f, high, ground + shape.ShaftStart, top));
                                        Check(label + " lifted above shaft rejected", false, FitNotchHeight(bottom, top + 0.05f, ground + shape.ShaftStart, top));
                                    }
                                }
                            }
                            finally { UnityEngine.Object.DestroyImmediate(root); }
                        }
                        for (int direction = 0; direction < 8; direction++)
                        {
                            float angle = direction * Mathf.PI / 4f;
                            Vector2 toward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                            Vector3 from = shape.FiringOffset(toward, shot);
                            Vector2 flat = new Vector2(from.x, from.z);
                            float past = Enumerable.Range(0, TowerShaft.Sides).Max(side => Vector2.Dot(flat, shaft.Normal(side))) - capOut;
                            Check($"fit fault {cap.Cap} shot rendered clearance accepted", true, FitShotClear(past, shot, flat, toward));
                            Check($"fit fault {cap.Cap} shot inside cap rejected", false, FitShotClear(-capOut, shot, flat, toward));
                            Check($"fit fault {cap.Cap} shot off target line rejected", false, FitShotClear(past, shot, flat, -toward));
                            Check($"fit fault {cap.Cap} shot rendered height accepted", true, FitShotHeight(crown, from.y, shape.CapRise, look.CrenelHeight * block, shape.EaveHeight));
                            Check($"fit fault {cap.Cap} shot above cap rejected", false, FitShotHeight(crown, from.y + 1f, shape.CapRise, look.CrenelHeight * block, shape.EaveHeight));
                        }
                        done.Add(cap.Cap);
                    }
                }
                finally { Release(view); }
                if (done.Contains(TowerCap.Crown) && done.Contains(TowerCap.Cone)) break;
            }
            Check("fit fault marks/shots: real crown and cone exercised", true, done.Contains(TowerCap.Crown) && done.Contains(TowerCap.Cone));
            Check("fit fault marks: real notches exercised", true, notches > 0);
            Check("fit fault marks: real crown bands exercised", true, bands > 0);
            Check("fit fault marks: real soot surfaces exercised", true, sootSegments > 0);
        }
    }
}
