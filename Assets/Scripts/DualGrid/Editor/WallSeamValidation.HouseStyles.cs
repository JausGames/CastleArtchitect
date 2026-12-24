using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 048 checks (<c>production/epics/castle-architect/story-048-house-styles.md</c>): AC-1 the rule table, AC-5 the freeze for a wave, and
    /// AC-6 the live updates (equal to a full rebuild, and only the touched cells redrawn). Run through <see cref="RunHousesOnly"/> and <c>Run</c>.
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const HouseStyle P = HouseStyle.Plaster, S = HouseStyle.Stone, F = HouseStyle.Framed;

        private static Dictionary<VertexAddress, HouseStyle> ViewStyles(DualCastleView view) =>
            new Dictionary<VertexAddress, HouseStyle>((Dictionary<VertexAddress, HouseStyle>)typeof(DualCastleView).GetField("_houseStyles", Hidden).GetValue(view));

        private static string StyleText(IReadOnlyDictionary<VertexAddress, HouseStyle> styles) => HouseStyleRule.Describe(styles);

        // A level-0 slab of points, x0..x1 by y0..y1.
        private static List<VertexEdit> Slab(int x0, int x1, int y0, int y1)
        {
            var edits = new List<VertexEdit>();
            for (int y = y0; y <= y1; y++) edits.AddRange(Row(x0, x1, y, 0, 1));
            return edits;
        }

        // The upper levels (1 .. levels - 1) of the points x0..x1 by y0..y1: houses where the slab under them is a house.
        private static List<VertexEdit> Upper(int levels, int x0, int x1, int y0, int y1)
        {
            var edits = new List<VertexEdit>();
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) edits.AddRange(Column(x, y, 1, levels));
            return edits;
        }

        private static List<VertexEdit> Join(params List<VertexEdit>[] parts) => parts.SelectMany(part => part).ToList();

        // Two houses A (x 2..4) and B (x 6..8) on one slab with a hole at (5,5) between them. A and B are two groups until (5,5) is built.
        private static List<VertexEdit> TwoHouses()
        {
            var edits = new List<VertexEdit>();
            for (int y = 3; y <= 7; y++)
            {
                if (y != 5) edits.AddRange(Row(1, 9, y, 0, 1));
                else { edits.AddRange(Row(1, 4, y, 0, 1)); edits.AddRange(Row(6, 9, y, 0, 1)); }
            }
            edits.AddRange(Column(3, 5, 1, 3));
            edits.AddRange(Column(7, 5, 1, 3));
            return edits;
        }

        private static VertexAddress At(int x, int y, int level) => new VertexAddress(V(x, y), level);

        /// <summary>AC-1: the rule table over real castles, then the freeze (AC-5) and the live updates (AC-6).</summary>
        private static void ValidateHouseStyles(DualWallModuleSet set)
        {
            CheckStyleTable();
            CheckStyleFreeze(set);
            CheckStyleUpdates(set);
        }

        private static void CheckStyleTable()
        {
            Func<int, int> step = column => column >= 5 ? 1 : 0;
            var slab = Slab(3, 7, 3, 7);
            var cases = new List<(string Name, List<VertexEdit> Edits, Func<int, int> Terrain, (int X, int Y, int Level, HouseStyle Style)[] Probes)>
            {
                ("1 level, a tall wall beside", Join(slab, Column(7, 5, 1, 4)), null, new[] { (5, 5, 0, P), (6, 5, 0, P) }),
                ("2 levels, a tall wall beside", Join(slab, Upper(2, 4, 6, 4, 6), Column(7, 5, 1, 4)), null, new[] { (5, 5, 0, P), (5, 5, 1, P) }),
                ("3 levels, only the level-0 ring beside", Join(slab, Upper(3, 4, 6, 4, 6)), null, new[] { (5, 5, 0, P), (5, 5, 1, P), (5, 5, 2, F) }),
                ("5 levels, only the level-0 ring beside", Join(slab, Upper(5, 4, 6, 4, 6)), null, new[] { (5, 5, 0, P), (5, 5, 1, P), (5, 5, 2, F), (5, 5, 4, F) }),
                ("3 levels, a lower wall beside (one block high)", Join(slab, Upper(3, 4, 6, 4, 6), Column(7, 5, 1, 2)), null, new[] { (5, 5, 0, S), (5, 5, 1, S), (5, 5, 2, F) }),
                ("3 levels, a level wall beside", Join(slab, Upper(3, 4, 6, 4, 6), Column(7, 5, 1, 3)), null, new[] { (5, 5, 0, S), (5, 5, 1, S), (5, 5, 2, F) }),
                ("3 levels, a taller wall beside", Join(slab, Upper(3, 4, 6, 4, 6), Column(7, 5, 1, 5)), null, new[] { (5, 5, 0, S), (5, 5, 1, S), (5, 5, 2, F) }),
                ("3 levels, a tower beside", Join(slab, Upper(3, 4, 6, 4, 5), Column(5, 7, 1, 4)), null, new[] { (5, 4, 0, S), (5, 4, 1, S), (5, 4, 2, F), (5, 6, 0, S) }),
                ("3 levels, a tall tower far away", Join(slab, Upper(3, 4, 6, 4, 6), Column(9, 9, 0, 4)), null, new[] { (5, 5, 0, P), (5, 5, 1, P), (5, 5, 2, F) }),
                ("an L-shaped house, no wall", Join(Slab(2, 8, 3, 7), LShape()), null, new[] { (3, 5, 2, F), (5, 6, 1, P), (7, 4, 0, P) }),
                ("an L-shaped house touching a tall wall at one end", Join(Slab(2, 8, 3, 7), LShape(), Column(2, 4, 1, 4)), null,
                    new[] { (3, 5, 2, F), (5, 6, 1, S), (7, 4, 0, S), (3, 4, 0, S) }),
                ("3 levels on a terrain step, a level wall beside", Join(slab, Upper(3, 4, 6, 4, 6), Column(7, 5, 1, 3)), step, new[] { (4, 5, 0, S), (6, 5, 1, S), (5, 5, 2, F) }),
                ("5 levels on a terrain step, no wall beside", Join(slab, Upper(5, 4, 6, 4, 6)), step, new[] { (4, 5, 0, P), (6, 5, 1, P), (5, 5, 3, F) }),
            };
            foreach (var each in cases)
            {
                Sample sample = LiveSample("styles-" + each.Name, _ => each.Edits, each.Terrain);
                var styles = HouseStyleRule.Compute(sample.Castle);
                foreach (var probe in each.Probes)
                {
                    VertexAddress at = At(probe.X, probe.Y, probe.Level);
                    Check($"AC-1 {each.Name}: block {probe.X},{probe.Y}@{probe.Level}", probe.Style, styles.TryGetValue(at, out HouseStyle got) ? (object)got : "not a house block");
                }
            }

            // Two houses joined by one block and split again: the stone belongs to the whole house, and goes when the house is cut in two.
            Sample two = LiveSample("styles-two-houses", _ => Join(TwoHouses(), Column(1, 5, 1, 3)));
            HouseStyle StyleOfB() => HouseStyleRule.Compute(two.Castle).TryGetValue(At(7, 5, 0), out HouseStyle s) ? s : HouseStyle.Framed;
            Check("AC-1 two houses: A has a tower beside it, B has none (A stone)", S, HouseStyleRule.Compute(two.Castle)[At(3, 5, 0)]);
            Check("AC-1 two houses: B stays plaster while the houses are apart", P, StyleOfB());
            Check("AC-1 two houses: one block joins them", true, two.Castle.TryPlace(At(5, 5, 0), BlockId, 0));
            Check("AC-1 two houses joined: B takes the stone", S, StyleOfB());
            Check("AC-1 two houses joined: B's framed storey stays framed", F, HouseStyleRule.Compute(two.Castle)[At(7, 5, 2)]);
            Check("AC-1 two houses: the joining block comes out", true, two.Castle.TryRemove(At(5, 5, 0)));
            Check("AC-1 two houses split again: B is plaster", P, StyleOfB());
            Check("AC-1 two houses split again: A is still stone", S, HouseStyleRule.Compute(two.Castle)[At(3, 5, 0)]);
        }

        // The upper two levels of an L: three points down the west side of the interior and two along the north.
        private static List<VertexEdit> LShape() => Join(Column(3, 4, 1, 3), Column(3, 5, 1, 3), Column(3, 6, 1, 3), Column(4, 6, 1, 3), Column(5, 6, 1, 3));

        // ---- AC-5: the wave's picture ----

        private static void CheckStyleFreeze(DualWallModuleSet set)
        {
            foreach (string exit in new[] { "release drawbridges (Build returns)", "restore", "edit in Review" })
            {
                Sample sample = LiveSample("freeze", _ => Join(TwoHouses(), Column(1, 5, 1, 3)));
                DualCastleView view = BindHouseView(sample, set);
                try
                {
                    VertexCastleState castle = sample.Castle;
                    VertexCastleSnapshot before = castle.Capture();
                    var atStart = ViewStyles(view);
                    Check($"AC-5 freeze ({exit}): the tower beside A gives A its stone", S, atStart[At(3, 5, 0)]);
                    string key = new DualCellAddress(sample.Grid.Quads.ToList().FindIndex(quad => quad.Contains(V(3, 5)) && quad.Contains(V(4, 4))), 0).ToString();
                    string stoneHash = HashOf(CellMeshes(view).First(cell => cell.Key == key).Value);
                    castle.BeginSiege();
                    Check($"AC-5 freeze ({exit}): the castle is frozen", true, castle.SiegeFrozen);
                    Check($"AC-5 freeze ({exit}): the siege takes the tower down", true, Quiet(() => castle.TryDemolish(At(1, 5, 2)) && castle.TryDemolish(At(1, 5, 1))));
                    Check($"AC-5 freeze ({exit}): the rule alone would now say plaster", P, HouseStyleRule.Compute(castle)[At(3, 5, 0)]);
                    Check($"AC-5 freeze ({exit}): the view keeps the wave's styles", StyleText(atStart), StyleText(ViewStyles(view)));
                    Check($"AC-5 freeze ({exit}): a house cell away from the fallen wall is drawn as before", stoneHash, HashOf(CellMeshes(view).First(cell => cell.Key == key).Value));
                    if (exit.StartsWith("release")) castle.ReleaseDrawbridges();
                    else if (exit == "restore") castle.Restore(before);
                    else
                    {
                        castle.EndSiege();
                        Check($"AC-5 freeze ({exit}): the end of the siege alone keeps the picture", StyleText(atStart), StyleText(ViewStyles(view)));
                        Check("AC-5 freeze (edit in Review): a block placed in Review", true, castle.TryPlace(At(9, 9, 0), BlockId, 0));
                    }
                    var after = ViewStyles(view);
                    var wanted = HouseStyleRule.Compute(castle);
                    Check($"AC-5 freeze ({exit}): the styles follow the castle again", StyleText(wanted), StyleText(after));
                    LifecycleParity(sample, view, set, "after the freeze ended by " + exit);
                }
                finally { Release(view); }
            }

            // Planted fault: with the freeze knocked out (the view forgets it has derived styles), the check sees the styles move.
            Sample planted = LiveSample("freeze-planted", _ => Join(TwoHouses(), Column(1, 5, 1, 3)));
            DualCastleView plantedView = BindHouseView(planted, set);
            try
            {
                var wave = ViewStyles(plantedView);
                planted.Castle.BeginSiege();
                Quiet(() => planted.Castle.TryDemolish(At(1, 5, 2)));
                typeof(DualCastleView).GetField("_houseStylesKnown", Hidden).SetValue(plantedView, false); // the freeze knocked out for the step that matters
                Quiet(() => planted.Castle.TryDemolish(At(1, 5, 1)));
                Check("AC-5 planted unfrozen view is caught (its styles moved)", false, StyleText(wave) == StyleText(ViewStyles(plantedView)));
            }
            finally { Release(plantedView); }

            // A view bound in a wave derives the styles once, from the castle as it stands.
            Sample late = LiveSample("freeze-late", _ => Join(TwoHouses(), Column(1, 5, 1, 3)));
            late.Castle.BeginSiege();
            Quiet(() => late.Castle.TryDemolish(At(1, 5, 2)));
            Quiet(() => late.Castle.TryDemolish(At(1, 5, 1)));
            DualCastleView lateView = BindHouseView(late, AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath));
            try { Check("AC-5 freeze: a view bound during a wave derives its styles from the castle then", StyleText(HouseStyleRule.Compute(late.Castle)), StyleText(ViewStyles(lateView))); }
            finally { Release(lateView); }
        }

        // ---- AC-6: live updates ----

        private static Dictionary<VertexAddress, (string Type, int Colour)> BlocksOf(VertexCastleState castle) =>
            castle.Blocks.ToDictionary(block => block.Key, block => (block.Value.TypeId, block.Value.ColorIndex));

        private static void CheckStyleUpdates(DualWallModuleSet set)
        {
            Sample sample = LiveSample("updates", _ => TwoHouses());
            DualCastleView view = BindHouseView(sample, set);
            view.TrackRebuiltCells = true;
            try
            {
                VertexCastleState castle = sample.Castle;
                VertexCastleSnapshot start = castle.Capture();
                var far = new[] { At(7, 5, 0), At(7, 5, 1), At(7, 5, 2) };
                var near = new[] { At(3, 5, 0), At(3, 5, 1), At(3, 5, 2) };
                void Step(string label, Action edit, VertexAddress[] untouched, bool mustChangeStyle) =>
                    StyleUpdate(sample, view, set, label, edit, untouched, mustChangeStyle);
                Step("a wall built beside house A", () => castle.TryPlace(At(1, 5, 1), BlockId, 0), far, true);
                // Planted faults: the checks must see a cell that differs from a full rebuild, and a redraw outside the touched area.
                var someCell = CellMeshes(view).First(cell => cell.Value.vertexCount > 0).Value;
                Vector3[] kept = someCell.vertices;
                someCell.vertices = kept.Select(v => v + Vector3.up * 0.01f).ToArray();
                Check("AC-6 planted cell that differs from a full rebuild is caught", true, DifferencesFromFresh(view, sample, set, out _).Count > 0);
                someCell.vertices = kept;
                Check("AC-6 the redraw count sees redrawn cells (a step that allowed none would fail)", true, view.RebuiltCells.Count > 0);
                Step("the wall grows", () => castle.TryPlace(At(1, 5, 2), BlockId, 0), far, false);
                Step("a recolour inside house A", () => castle.TryPlace(At(3, 5, 1), BlockId, 2), far, false);
                Step("undo of the recolour", () => castle.Undo(), far, false);
                Step("redo of the recolour", () => castle.Redo(), far, false);
                Step("two houses joined by one block", () => castle.TryPlace(At(5, 5, 0), BlockId, 0), Array.Empty<VertexAddress>(), true);
                Step("the joined houses split again", () => castle.TryRemove(At(5, 5, 0)), Array.Empty<VertexAddress>(), true);
                Step("a recolour inside house B", () => castle.TryPlace(At(7, 5, 1), BlockId, 3), near, false);
                Step("the cutaway moves down", () => view.Cutaway.Set(1), Array.Empty<VertexAddress>(), false);
                Step("the cutaway goes away", () => view.Cutaway.Set(int.MaxValue), Array.Empty<VertexAddress>(), false);
                Step("a saved castle is loaded (the start)", () => castle.Restore(start), Array.Empty<VertexAddress>(), true);
                Step("a wall built beside house A again", () => castle.TryPlace(At(1, 5, 1), BlockId, 0), far, true);
                Step("the wall is taken down", () => castle.TryRemove(At(1, 5, 1)), far, true);
            }
            finally { Release(view); }
        }

        private static void StyleUpdate(Sample sample, DualCastleView view, DualWallModuleSet set, string label, Action edit, VertexAddress[] untouched, bool mustChangeStyle)
        {
            VertexCastleState castle = sample.Castle;
            var blocksBefore = BlocksOf(castle);
            var stylesBefore = new Dictionary<VertexAddress, HouseStyle>(HouseStyleRule.Compute(castle));
            int cutBefore = view.Cutaway.HiddenAbove;
            view.ClearRebuiltCells();
            edit();
            int cutAfter = view.Cutaway.HiddenAbove;
            var blocksAfter = BlocksOf(castle);
            var stylesAfter = HouseStyleRule.Compute(castle);
            var changed = blocksBefore.Keys.Union(blocksAfter.Keys)
                .Where(block => !blocksBefore.TryGetValue(block, out var a) || !blocksAfter.TryGetValue(block, out var b) || !a.Equals(b)).ToList();
            var restyled = stylesBefore.Keys.Union(stylesAfter.Keys)
                .Where(block => !stylesBefore.TryGetValue(block, out HouseStyle a) || !stylesAfter.TryGetValue(block, out HouseStyle b) || a != b).ToList();
            var touchedQuads = new HashSet<int>();
            foreach (VertexAddress block in changed)
                foreach (int vertex in castle.GetAffectedVertices(block))
                    foreach (int quad in castle.Topology.GetVertexQuads(vertex)) touchedQuads.Add(quad);
            var restyledCells = new HashSet<DualCellAddress>();
            foreach (VertexAddress block in restyled)
                foreach (int quad in castle.Topology.GetVertexQuads(block.VertexIndex))
                    for (int level = Math.Max(0, block.Level - 1); level <= block.Level + 1 && level < castle.LevelCap; level++) restyledCells.Add(new DualCellAddress(quad, level));
            var rebuilt = new HashSet<DualCellAddress>(view.RebuiltCells);
            // A moved cut redraws the cut levels and the level under each (OnCutawayChanged); an edit redraws the cells round it and the restyled houses.
            int outside = cutBefore != cutAfter
                ? rebuilt.Count(cell => cell.Level != cutBefore && cell.Level != cutAfter && cell.Level != cutBefore - 1 && cell.Level != cutAfter - 1)
                : rebuilt.Count(cell => !touchedQuads.Contains(cell.QuadIndex) && !restyledCells.Contains(cell));
            int total = CellMeshes(view).Count;

            Check($"AC-6 {label}: the view's styles equal the rule on the new castle", StyleText(stylesAfter), StyleText(ViewStyles(view)));
            List<string> different = DifferencesFromFresh(view, sample, set, out string counts);
            Check($"AC-6 {label}: live cells, details and flares equal a full rebuild ({counts})", 0, different.Count);
            if (different.Count > 0) Log.AppendLine("  differing: " + string.Join(", ", different.Take(8)));
            LifecycleParity(sample, view, set, label);
            Check($"AC-6 {label}: only cells around the edit or the restyled houses were redrawn ({rebuilt.Count} of {total} cells; {restyled.Count} blocks restyled)", 0, outside);
            if (mustChangeStyle)
                Check($"AC-6 {label}: the restyled blocks' own cells were redrawn", 0, restyled.Where(block => stylesBefore.ContainsKey(block) && stylesAfter.ContainsKey(block))
                    .SelectMany(block => castle.Topology.GetVertexQuads(block.VertexIndex).Select(quad => new DualCellAddress(quad, block.Level))).Count(cell => !rebuilt.Contains(cell)));
            else if (cutBefore == cutAfter)
                Check($"AC-6 {label}: no house changed its style", 0, restyled.Count);
            Check($"AC-6 {label}: the houses nothing touched were not redrawn", 0, untouched.Sum(block =>
                castle.Topology.GetVertexQuads(block.VertexIndex).Count(quad => rebuilt.Contains(new DualCellAddress(quad, block.Level)))));
        }
    }
}
namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        // The view's own Destroy calls log an error for every redrawn cell outside play mode (as Release knows); a siege edit would flood the editor log.
        private static T Quiet<T>(System.Func<T> action)
        {
            bool logging = UnityEngine.Debug.unityLogger.logEnabled;
            UnityEngine.Debug.unityLogger.logEnabled = false;
            try { return action(); }
            finally { UnityEngine.Debug.unityLogger.logEnabled = logging; }
        }
    }
}
