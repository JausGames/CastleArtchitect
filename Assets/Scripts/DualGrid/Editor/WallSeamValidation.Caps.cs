using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 045 slice 2 checks (<c>production/epics/castle-architect/story-045-bevelled-towers.md</c>): every octagon tower carries the cap
    /// of <see cref="TowerCapRule"/> (AC-3), also while the castle changes and through a siege (AC-4), it rests on its shaft, its crenels stand
    /// clear of each other, it keeps to its triangle budget (AC-6), and a pennant stands on it.
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const string CrownMaterial = "Dual Tower Crown", ConeMaterial = "Dual Tower Cone";

        // One cap as drawn: the corners of the triangles of its ring or cone, and of each crenel of a crown.
        private sealed class DrawnCap
        {
            public VertexAddress Block;
            public TowerCap Cap;
            public List<Vector3> Body;
            public List<List<Vector3>> Crenels = new List<List<Vector3>>();
            public int Triangles => (Body.Count + Crenels.Sum(crenel => crenel.Count)) / 3;
            public float Foot => Body.Min(v => v.y);
            public float Top => Body.Max(v => v.y);
        }

        private static int TrianglesOf(Mesh mesh) => mesh.triangles.Length / 3;

        // The number of triangles of a crown's ring and of one of its crenels, from the pieces.
        private static (int Ring, int Crenel, int Cone) CapSizes(DualWallModuleSet set)
        {
            var serialized = new SerializedObject(set.Towers);
            Mesh Piece(TowerPiece piece) => (Mesh)serialized.FindProperty("_slots").GetArrayElementAtIndex((int)piece).FindPropertyRelative("Mesh").objectReferenceValue;
            return (TrianglesOf(Piece(TowerPiece.Crown)), TrianglesOf((Mesh)serialized.FindProperty("_crenel").objectReferenceValue), TrianglesOf(Piece(TowerPiece.Cone)));
        }

        // The caps in the towers' meshes: the sub-meshes with a cap's material, cut into pieces by their triangle counts.
        private static List<DrawnCap> DrawnCaps(DualCastleView view, Sample sample, DualWallModuleSet set)
        {
            (int ring, int crenel, int cone) = CapSizes(set);
            float height = new BuildSettings().BlockHeight;
            var caps = new List<DrawnCap>();
            foreach ((int point, GameObject child, Mesh mesh) in PointObjects(view, "_towers"))
            {
                Vector3[] vertices = mesh.vertices;
                Material[] materials = child.GetComponent<Renderer>().sharedMaterials;
                for (int part = 0; part < materials.Length; part++)
                {
                    bool crown = materials[part].name.StartsWith(CrownMaterial);
                    if (!crown && !materials[part].name.StartsWith(ConeMaterial)) continue;
                    List<Vector3> corners = mesh.GetTriangles(part).Select(index => vertices[index]).ToList();
                    int body = 3 * (crown ? ring : cone), whole = body + (crown ? 3 * TowerShaft.Sides * crenel : 0);
                    for (int at = 0; at < corners.Count; at += whole)
                    {
                        var cap = new DrawnCap { Cap = crown ? TowerCap.Crown : TowerCap.Cone, Body = corners.GetRange(at, body) };
                        for (int from = at + body; from < at + whole; from += 3 * crenel) cap.Crenels.Add(corners.GetRange(from, 3 * crenel));
                        float ground = sample.Castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                        cap.Block = new VertexAddress(point, Mathf.RoundToInt((cap.Foot - ground) / height) - 1);
                        caps.Add(cap);
                    }
                }
            }
            return caps;
        }

        // A copy of a tower's mesh without its caps, or only without their crenels, whose open feet stand in the ring. The caller destroys it.
        private static Mesh WithoutCaps(GameObject tower, Mesh mesh, DualWallModuleSet set, bool onlyCrenels)
        {
            (int ring, int crenel, int _) = CapSizes(set);
            int crown = ring + TowerShaft.Sides * crenel;
            Vector3[] vertices = mesh.vertices;
            Material[] materials = tower.GetComponent<Renderer>().sharedMaterials;
            var kept = new List<int>();
            for (int part = 0; part < materials.Length; part++)
            {
                bool isCrown = materials[part].name.StartsWith(CrownMaterial), isCap = isCrown || materials[part].name.StartsWith(ConeMaterial);
                if (isCap && !onlyCrenels) continue;
                int[] triangles = mesh.GetTriangles(part);
                kept.AddRange(isCrown ? triangles.Where((_, i) => i / 3 % crown < ring) : triangles);
            }
            var places = new Dictionary<int, int>();
            foreach (int index in kept) places.TryAdd(index, places.Count);
            var copy = new Mesh { vertices = places.Keys.Select(index => vertices[index]).ToArray() };
            copy.triangles = kept.Select(index => places[index]).ToArray();
            return copy;
        }

        // The caps the rule asks for, worked out here again from the blocks and the doors.
        private static Dictionary<VertexAddress, TowerCap> CapsByRule(VertexCastleState castle)
        {
            var reached = new HashSet<int>(AccessRule.Compute(castle).Runs.SelectMany(run => run.Doors).Select(door => door.Tower));
            return castle.Blocks.Select(entry => entry.Key).Where(block => castle.Classify(block) == CellShape.Tower && !Solid(castle, block.VertexIndex, block.Level + 1))
                .ToDictionary(block => block, block => reached.Contains(block.VertexIndex) ? TowerCap.Crown : TowerCap.Cone);
        }

        private static bool SameCaps(Dictionary<VertexAddress, TowerCap> wanted, List<DrawnCap> drawn) =>
            wanted.Count == drawn.Count && drawn.Select(cap => cap.Block).Distinct().Count() == drawn.Count && drawn.All(cap => wanted.TryGetValue(cap.Block, out TowerCap kind) && kind == cap.Cap);

        // The decor of a castle as the game binds it: to the view's cutaway and cap heights.
        private static DecorView BindDecor(Sample sample, DualCastleView view, SiegeLookSettings look)
        {
            var root = new GameObject("Cap decor");
            DecorView decor = root.AddComponent<DecorView>();
            decor.Bind(sample.Castle, sample.Grid, root.transform, look.Decor, new BuildSettings().BlockHeight, view.Cutaway, new PhaseMachine(),
                AssetDatabase.LoadAssetAtPath<Material>(CastleArchitect.Siege.Editor.SiegePreviewBuild.DecorMaterialPath),
                AssetDatabase.LoadAssetAtPath<Material>(CastleArchitect.Siege.Editor.SiegePreviewBuild.DecorGlowMaterialPath), view.TowerCapRise);
            decor.RefreshNow();
            return decor;
        }

        private static void ReleaseDecor(DecorView decor)
        {
            decor.Unbind();
            UnityEngine.Object.DestroyImmediate(decor.gameObject);
        }

        // The pennants' poles that show under the cutaway: wooden parts on the axis of a tower (a banner's posts stand on none).
        private static List<(int Point, int Level, float Foot)> PolesOf(DecorView decor, Sample sample)
        {
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            var wood = (Mesh)typeof(DecorView).GetField("_woodMesh", Private).GetValue(decor);
            int hidden = ((CutawayState)typeof(DecorView).GetField("_cutaway", Private).GetValue(decor)).HiddenAbove;
            var poles = new List<(int, int, float)>();
            foreach (object part in (IList)typeof(DecorView).GetField("_parts", Private).GetValue(decor))
            {
                var level = (int)part.GetType().GetField("Level").GetValue(part);
                if ((Mesh)part.GetType().GetField("Mesh").GetValue(part) != wood || level > hidden) continue;
                var local = (Matrix4x4)part.GetType().GetField("Local").GetValue(part);
                Vector3 middle = local.MultiplyPoint3x4(Vector3.zero);
                int point = Enumerable.Range(0, sample.Grid.Vertices.Count).Where(each =>
                    Vector2.Distance(sample.Grid.Vertices[each], new Vector2(middle.x, middle.z)) < WeldDistance).DefaultIfEmpty(-1).First();
                if (point >= 0 && sample.Castle.Classify(new VertexAddress(point, level)) == CellShape.Tower)
                    poles.Add((point, level, wood.vertices.Min(v => local.MultiplyPoint3x4(v).y)));
            }
            return poles;
        }

        private static void CheckTowerCaps(DualWallModuleSet set)
        {
            float height = new BuildSettings().BlockHeight, size = new DualCastleLook().TowerSize, narrowest = float.PositiveInfinity, nearest = float.PositiveInfinity,
                leastOut = float.PositiveInfinity, mostOut = 0f;
            int towers = 0, crowns = 0, cones = 0, wrongSamples = 0, gaps = 0, loose = 0, crowded = 0, largest = 0, wrongRise = 0, pennants = 0, offCap = 0, onCrown = 0, onCone = 0, overAir = 0;
            int withoutWalls = 0;
            SiegeLookSettings look = SiegeLookSettings.Parse(System.IO.File.ReadAllText(SiegeLookPath));
            foreach (Sample sample in ReferenceSamples())
            {
                if (CountShape(sample, CellShape.Tower) == 0) continue;
                DualCastleView plain = BindView(sample, null);
                withoutWalls += PointObjects(plain, "_towers").Count() + sample.Castle.Blocks.Select(entry => entry.Key).Count(block => plain.TowerCapRise(block) != 0f);
                Release(plain);
                DualCastleView view = BindView(sample, set);
                List<DrawnCap> caps = DrawnCaps(view, sample, set);
                Dictionary<VertexAddress, TowerCap> wanted = CapsByRule(sample.Castle);
                towers += wanted.Count;
                overAir += wanted.Keys.Count(block => Enumerable.Range(0, block.Level).Any(level => !Solid(sample.Castle, block.VertexIndex, level)));
                if (!SameCaps(wanted, caps) && wrongSamples++ < 3)
                    Log.AppendLine($"  {sample.Name}: wanted {string.Join(", ", wanted.Select(pair => pair.Key + " " + pair.Value))}; drawn {string.Join(", ", caps.Select(cap => cap.Block + " " + cap.Cap))}");
                foreach (DrawnCap cap in caps)
                {
                    if (cap.Cap == TowerCap.Crown) crowns++;
                    else cones++;
                    largest = Mathf.Max(largest, cap.Triangles);
                    TowerShaft shaft = TowerShaft.At(sample.Grid, sample.Castle.Topology, cap.Block.VertexIndex, size);
                    narrowest = Mathf.Min(narrowest, shaft.Apothem);
                    float top = sample.Castle.GroundLevel(cap.Block.VertexIndex) * sample.Grid.TerrainLevelHeight + (cap.Block.Level + 1) * height;
                    Vector3[] body = cap.Body.ToArray();
                    int[] order = Enumerable.Range(0, body.Length).ToArray();

                    // No gap: the cap starts at the shaft's top, and its flat foot covers that top on every side.
                    List<Vector3> foot = cap.Body.Where(v => v.y < cap.Foot + WeldDistance).ToList();
                    bool covers = Mathf.Abs(cap.Foot - top) < WeldDistance;
                    float furthest = 0f;
                    for (int side = 0; side < TowerShaft.Sides; side++)
                    {
                        float turn = shaft.Turn + 2f * Mathf.PI * side / TowerShaft.Sides;
                        var normal = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                        var centre = new Vector3(shaft.Centre.x, 0f, shaft.Centre.y);
                        covers &= foot.Max(v => Vector3.Dot(v - centre, normal)) > shaft.Apothem - WeldDistance;
                        furthest = Mathf.Max(furthest, cap.Body.Max(v => Vector3.Dot(v - centre, normal)));
                    }
                    if (!covers) gaps++;
                    leastOut = Mathf.Min(leastOut, furthest - shaft.Apothem);
                    mostOut = Mathf.Max(mostOut, furthest - shaft.Apothem);
                    if (Mathf.Abs(view.TowerCapRise(cap.Block) - (cap.Top - top)) > WeldDistance) wrongRise++;

                    // Every crenel stands with its whole foot in the ring, rises over the floor and stays in its own eighth of the crown.
                    for (int side = 0; side < cap.Crenels.Count; side++)
                    {
                        List<Vector3> crenel = cap.Crenels[side];
                        float lowest = crenel.Min(v => v.y);
                        if (crenel.Max(v => v.y) < cap.Top + height * 0.1f || crenel.Where(v => v.y < lowest + WeldDistance).Any(v => !Inside(body, order, v))) loose++;
                        float turn = shaft.Turn + (2f * side + 1f) * Mathf.PI / TowerShaft.Sides, before = turn - 2f * Mathf.PI / TowerShaft.Sides;
                        float room = crenel.Min(v => Mathf.Min((v.x - shaft.Centre.x) * Mathf.Sin(turn) - (v.z - shaft.Centre.y) * Mathf.Cos(turn),
                            (v.z - shaft.Centre.y) * Mathf.Cos(before) - (v.x - shaft.Centre.x) * Mathf.Sin(before)));
                        nearest = Mathf.Min(nearest, 2f * room);
                        if (room <= WeldDistance) crowded++;
                    }
                }

                // A pennant's pole stands on the highest cap of its point.
                DecorView decor = BindDecor(sample, view, look);
                List<(int Point, int Level, float Foot)> poles = PolesOf(decor, sample);
                foreach ((int point, int _, float foot) in poles)
                {
                    DrawnCap highest = caps.Where(cap => cap.Block.VertexIndex == point).OrderBy(cap => cap.Top).Last();
                    if (highest.Cap == TowerCap.Crown) onCrown++;
                    else onCone++;
                    if (Mathf.Abs(foot - highest.Top) > WeldDistance) offCap++;
                }
                pennants += decor.PennantCount;
                offCap += Mathf.Abs(decor.PennantCount - poles.Count);
                ReleaseDecor(decor);
                Release(view);
            }
            Log.AppendLine($"INFO tower caps: {crowns} crowns and {cones} cones on {towers} towers ({overAir} over air), narrowest apothem {narrowest:F3}; they stand {leastOut:F3} to {mostOut:F3} out; " +
                $"at least {nearest:F3} between two crenels; {pennants} pennants ({onCrown} on crowns, {onCone} on cones)");
            Check($"AC-3 samples where a tower's cap is missing or not the one of the rule (of {towers} towers)", 0, wrongSamples);
            Check("the samples hold crowns, cones, capped towers over air, and pennants on both caps", true, crowns > 0 && cones > 0 && overAir > 0 && onCrown > 0 && onCone > 0);
            Check("AC-2 caps with a gap to their shaft: not on its top, or not covering it", 0, gaps);
            Check("crenels of crowns that float, or do not rise over the floor", 0, loose);
            Check("crenels of crowns that reach into the next one's side", 0, crowded);
            Check($"AC-6 the largest complete cap keeps to {set.Towers.TriangleBudget(TowerPiece.Crown)} triangles ({largest})", true, largest <= set.Towers.TriangleBudget(TowerPiece.Crown));
            Check("caps whose reported height is not the height drawn", 0, wrongRise);
            Check($"pennants that do not stand on the crown's floor or the cone's tip (of {pennants})", 0, offCap);
            Check("AC-5 tower columns and cap heights with authored walls off", 0, withoutWalls);
            CheckNarrowCrown(set);
        }

        // The narrowest tower of the game board is about half as wide as the narrowest sample, so a crown is fitted to it here.
        private static void CheckNarrowCrown(DualWallModuleSet set)
        {
            Sample sample = LiveSample("cap-narrow", _ => Column(5, 5, 0, 3));
            const float boardShare = 0.27f; // an apothem of 0.135 on a grid with edges of 1; the game's narrowest is 0.142
            TowerShaft shaft = TowerShaft.At(sample.Grid, sample.Castle.Topology, V(5, 5), boardShare * boardShare);
            var look = new DualCastleLook();
            float inner = set.Towers.GetPiece(TowerPiece.Crown).ApothemOn(shaft) * (1f - look.CrenelInset - look.CrenelDepth);
            float outer = set.Towers.GetPiece(TowerPiece.Crown).ApothemOn(shaft) * look.CrenelWidth;
            Check($"a crown on a shaft of apothem {shaft.Apothem:F3} has room between its crenels ({(inner - outer) * 2f * Mathf.Sin(Mathf.PI / TowerShaft.Sides):F3})", true, inner > outer);
        }

        // Blocks whose reported cap height is not that of the cap drawn on them: 0 where none is drawn.
        private static int WrongRises(DualCastleView view, Sample sample, List<DrawnCap> caps) => sample.Castle.Blocks.Select(entry => entry.Key).Count(block =>
        {
            DrawnCap cap = caps.Find(each => each.Block.Equals(block));
            return Mathf.Abs(view.TowerCapRise(block) - (cap == null ? 0f : cap.Top - cap.Foot)) > WeldDistance;
        });

        // AC-5: with the cut at a tower's top level its cap is gone and the pennant stands on the flat cut; below that it is hidden too.
        private static void CheckPennantsUnderCut(DualWallModuleSet set)
        {
            float height = new BuildSettings().BlockHeight;
            SiegeLookSettings look = SiegeLookSettings.Parse(System.IO.File.ReadAllText(SiegeLookPath));
            Sample sample = LiveDetailSample("live-cap-cut", All2(SquareRing(2, 8, 2), Column(4, 4, 0, 4), Column(5, 2, 2, 4)));
            DualCastleView view = BindView(sample, set);
            DecorView decor = BindDecor(sample, view, look);
            foreach (int cut in new[] { 3, 2, 4 })
            {
                view.Cutaway.Set(cut);
                decor.RefreshNow();
                List<DrawnCap> caps = DrawnCaps(view, sample, set);
                List<(int Point, int Level, float Foot)> poles = PolesOf(decor, sample);
                int floating = poles.Count(pole => Mathf.Abs(pole.Foot - sample.Castle.GroundLevel(pole.Point) * sample.Grid.TerrainLevelHeight - (pole.Level + 1) * height -
                    caps.Where(cap => cap.Block.VertexIndex == pole.Point).Select(cap => cap.Top - cap.Foot).FirstOrDefault()) > WeldDistance);
                Check($"AC-5 cut at level {cut}, towers topping out at level 3: pennants, caps", cut == 2 ? "0, 0" : cut == 3 ? "2, 0" : "2, 2", $"{poles.Count}, {caps.Count}");
                Check($"AC-5 cut at level {cut}: pennants off the top that is drawn", 0, floating);
                Check($"AC-5 cut at level {cut}: tops whose reported cap height is not the height drawn", 0, WrongRises(view, sample, caps));
            }
            ReleaseDecor(decor);
            Release(view);
        }

        // AC-5: a house that loses its neighbours in a wave is a Tower to the classifier while its broken roof still stands on it.
        private static void CheckCapUnderRuin(DualWallModuleSet set)
        {
            Sample sample = LiveDetailSample("live-cap-ruin", All2(Row(4, 6, 4, 1), Row(4, 6, 5, 1), Row(4, 6, 6, 1)));
            VertexCastleState castle = sample.Castle;
            var house = new VertexAddress(V(5, 5), 0);
            DualCastleView live = BindView(sample, set);
            Check("the ruin sample starts as a house", CellShape.House, castle.Classify(house));
            void Expect(string label, bool ruin, TowerCap wanted)
            {
                var roofs = (DualHouseRoofView)typeof(DualCastleView).GetField("_houseRoofs", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(live);
                Check($"AC-5 {label}: the house is a {CellShape.Tower} under its broken roof", $"Tower {ruin}", $"{castle.Classify(house)} {roofs.IsUnderRuin(house.VertexIndex, 0)}");
                List<DrawnCap> caps = DrawnCaps(live, sample, set);
                Check($"AC-5 {label}: its cap", wanted, caps.Where(cap => cap.Block.Equals(house)).Select(cap => cap.Cap).FirstOrDefault());
                Check($"AC-5 {label}: tops whose reported cap height is not the height drawn", 0, WrongRises(live, sample, caps));
            }
            castle.BeginSiege();
            for (int x = 4; x <= 6; x++)
                for (int y = 4; y <= 6; y++)
                    if (x != 5 || y != 5) castle.TryDemolish(new VertexAddress(V(x, y), 0));
            Expect("siege, a house alone", true, TowerCap.None);
            castle.EndSiege();
            Expect("Review, a house alone", true, TowerCap.None);
            castle.ReleaseDrawbridges();
            Expect("Build, a house alone", true, TowerCap.None);
            castle.ApplyEdits(Column(9, 9, 0, 1));
            Expect("Build, an edit elsewhere", true, TowerCap.None);
            castle.ApplyEdits(new[] { VertexEdit.Place(new VertexAddress(V(5, 5), 1), BlockId, 0) });
            castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(5, 5), 1)) });
            Expect("Build, the player has built on it", false, TowerCap.Cone);
            Release(live);
        }

        // AC-4 in the order of the game: a lost wave, Review, Build again, a second wave, an edit in Review, Build. The phases call the castle as SiegeDirector.OnPhaseChanged does.
        private static void CheckCapsThroughPhases(DualWallModuleSet set)
        {
            Sample sample = LiveDetailSample("live-cap-phases", All2(SquareRing(2, 8, 2), Column(4, 4, 0, 4), Column(6, 6, 0, 4), Column(3, 4, 0, 2), Column(7, 6, 0, 2)));
            VertexCastleState castle = sample.Castle;
            DualCastleView live = BindView(sample, set);
            var phases = new PhaseMachine();
            phases.PhaseChanged += (previous, next) =>
            {
                if (previous == GamePhase.Test) castle.EndSiege();
                if (next == GamePhase.Build) castle.ReleaseDrawbridges();
            };
            void Go(GamePhase next)
            {
                Check($"the phases allow {next}", true, phases.TryTransition(next));
                if (next == GamePhase.Test) castle.BeginSiege();
            }
            void Break(int x, int y)
            {
                for (int level = 1; level >= 0; level--) castle.TryDemolish(new VertexAddress(V(x, y), level));
            }
            void Expect(string label, TowerCap first, TowerCap second)
            {
                List<DrawnCap> caps = DrawnCaps(live, sample, set);
                TowerCap At(int x, int y) => caps.Where(cap => cap.Block.Equals(new VertexAddress(V(x, y), 3))).Select(cap => cap.Cap).FirstOrDefault();
                Check($"AC-4 phases, {label}: the caps of both towers", $"{first} {second}", $"{At(4, 4)} {At(6, 6)}");
                Check($"AC-5 phases, {label}: tops whose reported cap height is not the height drawn", 0, WrongRises(live, sample, caps));
                CompareLive("caps in phases: " + label, live, sample, set);
            }
            Expect("Build", TowerCap.Crown, TowerCap.Crown);
            Go(GamePhase.Test);
            Break(3, 4);
            Expect("first wave, one wall falls", TowerCap.Crown, TowerCap.Crown);
            Go(GamePhase.Review);
            Expect("Review after the loss", TowerCap.Crown, TowerCap.Crown);
            Go(GamePhase.Build);
            Expect("Build to try again, unrepaired", TowerCap.Cone, TowerCap.Crown);
            Go(GamePhase.Test);
            Break(7, 6);
            Expect("second wave, the other wall falls", TowerCap.Cone, TowerCap.Crown);
            Go(GamePhase.Review);
            Expect("Review after the second wave", TowerCap.Cone, TowerCap.Crown);
            castle.ApplyEdits(Column(3, 4, 0, 2));
            Expect("the first wall built again in Review", TowerCap.Crown, TowerCap.Cone);
            Go(GamePhase.Build);
            Expect("Build again", TowerCap.Crown, TowerCap.Cone);
            Release(live);
        }

        // AC-3, AC-4: a wall that reaches a tower and goes again, undo and redo, a far edit, the cut, and a siege up to the restored castle.
        private static void CheckCapLiveUpdates(DualWallModuleSet set)
        {
            Sample sample = LiveDetailSample("live-caps", All2(SquareRing(2, 8, 2), Column(4, 4, 0, 4), Column(6, 6, 0, 4), Column(5, 2, 2, 4)));
            VertexCastleState castle = sample.Castle;
            DualCastleView live = BindView(sample, set);
            var near = new VertexAddress(V(4, 4), 3);
            var marked = new Bounds(Vector3.one * 1234f, Vector3.one);
            Dictionary<int, TowerCap> shown = null;
            void Step(string label, TowerCap? expected, Action change, Dictionary<VertexAddress, TowerCap> frozen = null, int? redrawn = null)
            {
                foreach ((int _, GameObject _, Mesh mesh) in PointObjects(live, "_towers")) mesh.bounds = marked; // a redraw sets them again
                change();
                int drawnAgain = PointObjects(live, "_towers").Count(entry => entry.Mesh.bounds != marked);
                foreach ((int _, GameObject _, Mesh mesh) in PointObjects(live, "_towers")) mesh.RecalculateBounds();
                List<DrawnCap> caps = DrawnCaps(live, sample, set);
                shown = caps.ToDictionary(cap => cap.Block.VertexIndex, cap => cap.Cap);
                TowerCap now = caps.Where(cap => cap.Block.Equals(near)).Select(cap => cap.Cap).FirstOrDefault();
                if (expected.HasValue) Check($"AC-4 {label}: the tower's cap", expected.Value, now);
                int cut = live.Cutaway.HiddenAbove;
                Dictionary<VertexAddress, TowerCap> wanted = (frozen ?? CapsByRule(castle)).Where(pair => castle.Contains(pair.Key) && pair.Key.Level < cut)
                    .ToDictionary(pair => pair.Key, pair => pair.Value);
                Check($"AC-4 {label}: every cap is the one it should be", true, SameCaps(wanted, caps));
                Check($"AC-5 {label}: tops whose reported cap height is not the height drawn", 0, WrongRises(live, sample, caps));
                if (redrawn.HasValue) Check($"AC-4 {label}: towers drawn again", redrawn.Value, drawnAgain);
                CompareLive("caps: " + label, live, sample, set);
            }
            // Both blocks of the wall at the tower: one alone, left hanging or standing, still reaches it.
            void BreakWall()
            {
                for (int level = 1; level >= 0; level--) castle.TryDemolish(new VertexAddress(V(3, 4), level));
                castle.CollapseUnsupported();
            }
            VertexEdit[] removeWall = { VertexEdit.Remove(new VertexAddress(V(3, 4), 1)), VertexEdit.Remove(new VertexAddress(V(3, 4), 0)) };
            void Place(int x, int y, int from, int to) => castle.ApplyEdits(Column(x, y, from, to));

            Step("a free tower", TowerCap.Cone, () => { });
            Step("a wall reaches the tower", TowerCap.Crown, () => Place(3, 4, 0, 2), null, 1);
            Step("undo", TowerCap.Cone, () => castle.Undo(), null, 1);
            Step("redo", TowerCap.Crown, () => castle.Redo(), null, 1);
            Step("the wall removed", TowerCap.Cone, () => castle.ApplyEdits(removeWall), null, 1);
            Step("undo of that", TowerCap.Crown, () => castle.Undo(), null, 1);
            Step("a block far from every tower", TowerCap.Crown, () => Place(9, 9, 0, 1), null, 1); // that block is a tower of its own
            Step("a tower raised by one block", null, () => Place(4, 4, 4, 5), null, 1);
            Step("undo of the raise", TowerCap.Crown, () => castle.Undo(), null, 1);
            foreach (int cut in new[] { 4, 3, 2, 0 })
                Step("cut at level " + cut, cut == 4 ? TowerCap.Crown : TowerCap.None, () => live.Cutaway.Set(cut));
            Step("cut removed", TowerCap.Crown, () => live.Cutaway.Toggle(0));

            VertexCastleSnapshot before = castle.Capture();
            Dictionary<VertexAddress, TowerCap> start = CapsByRule(castle);
            Step("the siege begins", TowerCap.Crown, castle.BeginSiege, start, 0);
            Step("siege: the wall at the tower falls", TowerCap.Crown, BreakWall, start, 0);
            Check("siege: the rule alone would show a cone now", TowerCap.Cone, TowerCapRule.Compute(castle, near));
            Step("siege: the top of another tower falls", TowerCap.Crown, () => castle.TryDemolish(new VertexAddress(V(6, 6), 3)), start, 1);
            Check("siege: that stump has no cap", false, shown.ContainsKey(V(6, 6)));
            Step("the siege ends, the castle still broken", TowerCap.Crown, castle.EndSiege, start);
            Check("caps: the snapshot changed the castle", true, castle.Restore(before));
            Step("the castle restored", TowerCap.Crown, () => { });
            Step("after the restore the wall goes: the rule counts again", TowerCap.Cone, () => castle.ApplyEdits(removeWall), null, 1);
            castle.Undo();

            // Nobody restores: the caps follow the rule when Build returns, or as soon as the player builds in Review.
            foreach (bool builds in new[] { false, true })
            {
                VertexCastleSnapshot whole = castle.Capture();
                castle.BeginSiege();
                BreakWall();
                castle.EndSiege();
                if (builds) Step("a block placed in Review", TowerCap.Cone, () => Place(8, 10, 0, 1));
                else Step("Build returns", TowerCap.Cone, castle.ReleaseDrawbridges);
                castle.Restore(whole);
            }
            Step("the tower falls", TowerCap.None, () => castle.ApplyEdits(Enumerable.Range(0, 4).Select(level => VertexEdit.Remove(new VertexAddress(V(4, 4), 3 - level))).ToList()));
            Release(live);

            CheckPennantsUnderCut(set);
            CheckCapUnderRuin(set);
            CheckCapsThroughPhases(set);

            // The wall that reaches a tower changes its height, then its far end does.
            Sample far = LiveDetailSample("live-caps-far", All2(Row(3, 6, 5, 2), Column(2, 5, 0, 4)));
            DualCastleView farView = BindView(far, set);
            foreach ((string label, List<VertexEdit> edits) in new[] { ("the whole wall raised", Row(3, 6, 5, 2, 4)), ("the far end raised", Column(6, 5, 4, 6)) })
            {
                far.Castle.ApplyEdits(edits);
                Check($"AC-4 a wall with a tower at its end, {label}: every cap is the one of the rule", true, SameCaps(CapsByRule(far.Castle), DrawnCaps(farView, far, set)));
                CompareLive("caps: " + label, farView, far, set);
            }
            Release(farView);
        }
    }
}
