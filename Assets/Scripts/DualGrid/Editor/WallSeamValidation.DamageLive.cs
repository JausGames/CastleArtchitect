using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 050 slice 3 (<c>production/epics/castle-architect/story-050-damage-marks-on-faces.md</c>).
    /// <para>
    /// AC-6, <see cref="RunDamageLiveOnly"/>: the marks the live damage view keeps, bound to the siege's own events as in the game (the
    /// <c>LiveSiege</c> rig of story 045), must equal a full redraw of each block by a fresh damage view after a hit, a tier change, a restore
    /// (a repair), a load (the run save's <see cref="HealthModel.RestoreState"/>), the cutaway moving, Build returning, a block built beside a marked one and a wave starting.
    /// The redraw is drawn from the side the live mark was drawn from (a mark keeps its side until hit again). Equal means: the same mark shown or hidden, and for a shown mark, part for part the same name, mesh size and world matrix (within <see cref="LiveTolerance"/>). A planted stale mark (a block
    /// built beside a marked one, compared before the view's next frame) must be caught.
    /// </para>
    /// <para>
    /// AC-7, <see cref="RunTowerGateDamageDump"/>: the tower and gate marks, part by part, on the tower, gate, narrow-tower, stacked and style samples, at
    /// Chip and Crack from eight sides, with the tower and gatehouse meshes of each board. The same file is written on the code from before story 050 (a
    /// temporary git worktree) and compared line by line; <c>.planted</c> beside it holds the same dump with one part moved 0.0005, which that comparison
    /// must catch.
    /// </para>
    /// </summary>
    public static partial class WallSeamValidation
    {
        /// <summary>How far, in world units, a live mark's matrix may differ from the redraw's (float noise only: both run the same code).</summary>
        private const float LiveTolerance = 1e-4f;

        /// <summary>Story 050 AC-6 alone, to the file after <c>-validationPath</c>. Authored walls on, house look as in the game.</summary>
        public static void RunDamageLiveOnly()
        {
            Log.Clear();
            _failures = 0;
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            bool logs = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false; // outside Play mode Unity complains about every Destroy of the views
            try { CheckDamageLive(set); }
            finally { Debug.unityLogger.logEnabled = logs; }
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL " + _failures);
            File.WriteAllText(Argument("-validationPath"), Log.ToString());
        }

        private static void CheckDamageLive(DualWallModuleSet set)
        {
            const float chip = 0.45f, crack = 0.8f;
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            var steps = new[] { "a hit", "a tier change", "a restore", "a load", "the cutaway moving", "Build returning", "a block built beside a marked one", "a wave starting" };
            var wrong = steps.ToDictionary(step => step, step => 0);
            var compared = steps.ToDictionary(step => step, step => 0);
            var stillWrong = steps.ToDictionary(step => step, step => 0);
            int staleCaught = 0, staleTried = 0, marksSeen = 0, workerSearches = 0, workerErrors = 0;
            var catchUp = steps.ToDictionary(step => step, step => 0); // story 050 (AC-9): the most frames a step's marks took to catch up
            var detail = new StringBuilder();
            Sample beside = StyleSample("beside", false), warped = StyleSample("beside", true), plain = PlainHouseSample();
            beside.Name = "style-beside-regular"; warped.Name = "style-beside-warped"; plain.Name = "plain-house-regular";
            foreach (Sample sample in new[] { beside, warped, plain })
            {
                var siege = new LiveSiege(sample, set, look);
                siege.Capped = true; // story 050 (AC-9): the live view as in the game, its face searches within the per-frame budget
                try
                {
                    // The house look as in the game (BindHouseView does the same to a plain bound view).
                    LoadHouseDecorLook();
                    typeof(DualCastleView).GetMethod("SetHouseLook")?.Invoke(siege.View, new object[] { null, _houseDecorLook, null, false });
                    siege.Frame();
                    VertexCastleState castle = sample.Castle;
                    HealthModel health = siege.Rig.Health;
                    List<VertexAddress> blocks = castle.Blocks.Select(entry => entry.Key).Where(block => castle.Classify(block) == CellShape.Wall || castle.Classify(block) == CellShape.House)
                        .OrderBy(block => block.VertexIndex).ThenBy(block => block.Level).ToList();
                    // Each grid point is attacked from one of eight sides, in turn, before it is hit.
                    foreach (int point in blocks.Select(block => block.VertexIndex).Distinct())
                    {
                        float angle = point % 8 * 45f * Mathf.Deg2Rad;
                        siege.Rig.AttackFrom(point, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                    }
                    // After each step the live marks are compared with a full redraw. Where some differ, the live view is then made to redraw every mark
                    // it holds and they are compared again: equal then means the live view missed the step's event (it kept a stale mark), not that the
                    // redraw itself differs. The live view is left redrawn, so each step starts from marks equal to a redraw.
                    void Compare(string step)
                    {
                        // Story 050 (AC-9): marks whose face search went over a frame's budget are drawn in the frames after; the view must catch up.
                        catchUp[step] = Mathf.Max(catchUp[step], siege.CatchUp());
                        compared[step] += blocks.Count;
                        int differ = LiveMismatches(siege, blocks, sample.Name + ", after " + step, detail);
                        wrong[step] += differ;
                        if (differ == 0) return;
                        RedrawLive(siege);
                        int still = LiveMismatches(siege, blocks, sample.Name + ", after " + step + " and a forced redraw of the live view", detail);
                        stillWrong[step] += still;
                        Log.AppendLine($"INFO AC-6 {sample.Name} after {step}: {differ} shown marks differ from a full redraw; after the live view redraws every mark, {still}");
                    }

                    foreach (VertexAddress block in blocks) Quiet(() => health.Damage(block, chip * health.MaxHealthOf(block)));
                    siege.Frame();
                    catchUp["a hit"] = siege.CatchUp();
                    marksSeen += blocks.Count(block => siege.Mark(block) != null);
                    Compare("a hit");

                    for (int i = 0; i < blocks.Count; i += 2) { VertexAddress block = blocks[i]; Quiet(() => health.Damage(block, (crack - chip) * health.MaxHealthOf(block))); }
                    siege.Frame();
                    Compare("a tier change");

                    foreach (VertexAddress block in blocks.Where((block, i) => i % 5 == 1)) health.Repair(block);
                    siege.Frame();
                    Compare("a restore");

                    var damage = health.DamageEntries.ToList();
                    var rubble = health.RubbleEntries.ToList();
                    float keep = health.KeepFraction;
                    health.ResetAll();
                    siege.Frame();
                    health.RestoreState(damage, rubble, keep);
                    siege.Frame();
                    Compare("a load");

                    int levels = blocks.Max(block => block.Level) + 2;
                    for (int cut = 0; cut <= levels; cut++)
                    {
                        siege.View.Cutaway.Set(cut);
                        siege.Frame();
                        Compare("the cutaway moving");
                    }
                    siege.View.Cutaway.Set(levels + 2);
                    siege.Frame();

                    siege.Rig.Director.Phases.TryTransition(GamePhase.Review);
                    siege.Rig.Director.Phases.TryTransition(GamePhase.Build);
                    siege.Frame();
                    Compare("Build returning");
                    // Planted fault: a block built beside a marked ground block hides or moves a face; compared before the view's next frame the
                    // mark is stale and must differ from the redraw, then equal it after the frame. The first such neighbour on the board is used.
                    bool planted = false;
                    foreach (VertexAddress marked in blocks.Where(block => block.Level == 0 && siege.Mark(block) != null))
                    {
                        foreach (int next in castle.Topology.GetVertexNeighbors(marked.VertexIndex))
                        {
                            var added = new VertexAddress(next, 0);
                            if (castle.Contains(added) || next == castle.KeepVertex.VertexIndex || !castle.TryPlace(added, BlockId, 0)) continue;
                            staleTried++;
                            var scratch = new StringBuilder();
                            if (LiveMismatches(siege, blocks, "planted stale", scratch) > 0) { staleCaught++; planted = true; }
                            siege.Frame();
                            Compare("a block built beside a marked one");
                            if (planted) break;
                            castle.TryDemolish(added);
                            siege.Frame();
                        }
                        if (planted) break;
                    }
                    // A new wave forgets the sides the last one attacked from; a mark already drawn keeps its side until it is hit again.
                    siege.StartWave();
                    siege.Frame();
                    Compare("a wave starting");
                }
                finally
                {
                    workerSearches += siege.Workers.Searches;
                    workerErrors += siege.Workers.Errors;
                    siege.Release();
                }
            }
            Log.AppendLine($"INFO AC-9 face searches on worker threads: {workerSearches}, failed there {workerErrors}");
            Check("AC-9 face searches made on worker threads", true, workerSearches > 0);
            Check("AC-9 face searches that failed on a worker thread", 0, workerErrors);
            Log.AppendLine($"INFO AC-6 live marks against a full redraw: {marksSeen} marks drawn by the first hits on three boards");
            Log.AppendLine($"INFO AC-9 face searches within {look.Damage.face_search_budget_ms} ms a frame: most frames to catch up after each step: " +
                string.Join(", ", steps.Select(step => step + " " + catchUp[step])));
            foreach (string step in steps)
            {
                Log.AppendLine($"INFO AC-6 after {step}: {compared[step]} block comparisons, {wrong[step]} shown marks differ, {stillWrong[step]} still differ after a forced redraw of the live view");
                Check($"AC-6 live marks that differ from a full redraw after {step}", 0, wrong[step]);
                Check($"AC-6 comparisons made after {step}", true, compared[step] > 0);
            }
            Check("AC-6 marks drawn to compare", true, marksSeen > 0);
            Log.AppendLine($"INFO AC-6 planted stale mark: {staleTried} blocks built beside a marked one, {staleCaught} caught before the next frame");
            Check("AC-6 planted stale mark (a block built beside a marked one, before the next frame) is caught", true, staleCaught > 0);
            if (detail.Length > 0) Log.Append(detail);
        }

        // Blocks whose live mark differs from a fresh full redraw, with one line each in `detail` (the first 100).
        private static int LiveMismatches(LiveSiege siege, List<VertexAddress> blocks, string where, StringBuilder detail)
        {
            int bad = 0;
            foreach (VertexAddress block in blocks)
            {
                // The redraw is drawn from the side the live mark was drawn from: a mark keeps its side until the block is hit again, also once
                // a new wave has forgotten the last wave's sides (a view that never drew the block asks the siege, then guesses).
                var sides = (Dictionary<int, Vector2>)typeof(SiegeDirector).GetField("_attackFrom", Hidden).GetValue(siege.Rig.Director);
                bool hadSide = sides.TryGetValue(block.VertexIndex, out Vector2 siegeSide);
                if (LiveSide(siege, block, out Vector2 liveSide)) sides[block.VertexIndex] = liveSide;
                GameObject root = siege.Rig.Draw(block);
                if (hadSide) sides[block.VertexIndex] = siegeSide; else sides.Remove(block.VertexIndex);
                try
                {
                    GameObject fresh = root.transform.childCount > 0 ? root.transform.GetChild(0).gameObject : null;
                    string why = SameMark(siege.Mark(block), fresh);
                    if (why == null) continue;
                    bad++;
                    if (detail.Length < 20000) detail.AppendLine($"  DIFFERS {where}: block {block.VertexIndex}@{block.Level}: {why}; {SideNote(siege, block)}");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            return bad;
        }

        // The side the live view drew a block's mark from, if it drew one.
        private static bool LiveSide(LiveSiege siege, VertexAddress block, out Vector2 side)
        {
            object view = typeof(LiveSiege).GetField("_damage", Hidden).GetValue(siege);
            var drawn = (Dictionary<VertexAddress, Vector2>)typeof(HealthDamageView).GetField("_drawnFrom", Hidden).GetValue(view);
            return drawn.TryGetValue(block, out side);
        }

        // The side the live view drew a block's mark toward, and the side the siege now gives for its point (what a fresh view would use).
        private static string SideNote(LiveSiege siege, VertexAddress block)
        {
            object view = typeof(LiveSiege).GetField("_damage", Hidden).GetValue(siege);
            var drawn = (Dictionary<VertexAddress, Vector2>)typeof(HealthDamageView).GetField("_drawnFrom", Hidden).GetValue(view);
            string live = drawn.TryGetValue(block, out Vector2 side) ? $"({side.x:F2},{side.y:F2})" : "none";
            string now = siege.Rig.Director.TryGetAttackDirection(block.VertexIndex, out Vector2 from) ? $"({from.x:F2},{from.y:F2})" : "none (a fresh view guesses)";
            return $"live side {live}, siege side {now}, phase {siege.Rig.Director.Phases.Current}, cut {siege.View.Cutaway.HiddenAbove}";
        }

        // Null when two marks are the same (both missing, or shown alike with the same parts), else what differs first.
        private static string SameMark(GameObject live, GameObject fresh)
        {
            if (live == null || fresh == null) return live == fresh ? null : live == null ? "no live mark, the redraw has one" : "a live mark, the redraw has none";
            if (live.activeSelf != fresh.activeSelf) return $"shown {live.activeSelf}, the redraw {fresh.activeSelf}";
            if (!live.activeSelf) return null; // both hidden (above the cut): where a hidden mark stands is compared once the cut shows it
            List<(string Name, int Vertices, Matrix4x4 M)> a = MarkParts(live), b = MarkParts(fresh);
            if (a.Count != b.Count) return $"{a.Count} parts ({PartNames(a)}), the redraw {b.Count} ({PartNames(b)})";
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Name != b[i].Name || a[i].Vertices != b[i].Vertices) return $"part {i} {a[i].Name} ({a[i].Vertices} vertices), the redraw {b[i].Name} ({b[i].Vertices})";
                float off = 0f;
                for (int k = 0; k < 16; k++) off = Mathf.Max(off, Mathf.Abs(a[i].M[k] - b[i].M[k]));
                if (off > LiveTolerance) return $"{a[i].Name} off by {off:F5} (at {a[i].M.GetColumn(3):F3}, the redraw {b[i].M.GetColumn(3):F3})";
            }
            return null;
        }

        // The names of a mark's parts with their counts, as "Kiln Core patch 2, Crack rim 2".
        private static string PartNames(List<(string Name, int Vertices, Matrix4x4 M)> parts) =>
            string.Join(", ", parts.GroupBy(part => part.Name).Select(group => group.Key + " " + group.Count()));

        // Makes the live damage view redraw every mark it holds, as a hit on each block would (its private Refresh).
        private static void RedrawLive(LiveSiege siege)
        {
            object view = typeof(LiveSiege).GetField("_damage", Hidden).GetValue(siege);
            var marks = (Dictionary<VertexAddress, GameObject>)typeof(HealthDamageView).GetField("_marks", Hidden).GetValue(view);
            System.Reflection.MethodInfo refresh = typeof(HealthDamageView).GetMethod("Refresh", Hidden);
            bool capped = siege.Capped;
            siege.Capped = false; // story 050 (AC-9): the forced redraw draws every mark now
            try { foreach (VertexAddress vertex in marks.Keys.ToList()) refresh.Invoke(view, new object[] { vertex }); }
            finally { siege.Capped = capped; }
        }

        // A mark's parts in a fixed order: by name, then by position rounded to a millimetre.
        private static List<(string Name, int Vertices, Matrix4x4 M)> MarkParts(GameObject mark) =>
            mark.GetComponentsInChildren<MeshFilter>(true).Select(part => (part.name, part.sharedMesh != null ? part.sharedMesh.vertexCount : 0, part.transform.localToWorldMatrix))
                .OrderBy(part => part.name, StringComparer.Ordinal).ThenBy(part => Mathf.Round(part.localToWorldMatrix.m03 * 1000f)).ThenBy(part => Mathf.Round(part.localToWorldMatrix.m13 * 1000f))
                .ThenBy(part => Mathf.Round(part.localToWorldMatrix.m23 * 1000f)).ToList();

        /// <summary>
        /// Story 050 AC-7: the tower and gate marks, part by part, to the file after <c>-validationPath</c>, and the same with one part moved 0.0005 to
        /// <c>.planted</c>. Run on main and on the code from before story 050, then compared line by line (the comparison is outside Unity).
        /// </summary>
        public static void RunTowerGateDamageDump()
        {
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            var dump = new StringBuilder();
            var planted = new StringBuilder();
            bool plantDone = false;
            var samples = new List<Sample>(TowerSamples());
            foreach (bool warped in new[] { false, true })
                foreach (string kind in new[] { "plain", "angle", "tower", "setback", "tall", "over", "step", "border", "narrow", "wide" })
                    samples.Add(GateSample(warped, kind));
            samples.AddRange(NarrowTowers().Select(each => each.Sample));
            samples.AddRange(AirSamples().Where(each => each.Name.StartsWith("stack-tower") || each.Name.StartsWith("stack-gatehouse")));
            foreach (bool warped in new[] { false, true }) { Sample style = StyleSample("tower", warped); style.Name = "style-tower" + (warped ? "-warped" : "-regular"); samples.Add(style); }
            int parts = 0, marks = 0;
            bool logs = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false;
            try
            {
                foreach (Sample sample in samples)
                {
                    DualCastleView view = BindHouseView(sample, set);
                    var rig = new DamageRig(sample, view, look);
                    try
                    {
                        void Line(string text) { dump.AppendLine(text); planted.AppendLine(text); }
                        Line("BOARD " + sample.Name);
                        foreach (string table in new[] { "_towers", "_gatehouses" })
                            foreach ((int point, GameObject _, Mesh mesh) in PointObjects(view, table).OrderBy(entry => entry.Point))
                                Line($"  mesh {table.TrimStart('_')} {point}: {mesh.vertexCount} vertices, {mesh.triangles.Length / 3} triangles, sum {MeshSum(mesh)}");
                        VertexCastleState castle = sample.Castle;
                        foreach (VertexAddress block in castle.Blocks.Select(entry => entry.Key).OrderBy(each => each.VertexIndex).ThenBy(each => each.Level))
                        {
                            CellShape shape = castle.Classify(block);
                            if (shape != CellShape.Tower && shape != CellShape.Gate && shape != CellShape.Gatehouse && shape != CellShape.Drawbridge) continue;
                            foreach (float dealt in new[] { 0.45f, 0.8f })
                            {
                                Quiet(() => rig.Health.Damage(block, (dealt - (1f - rig.Health.FractionAt(block))) * rig.Health.MaxHealthOf(block)));
                                for (int d = 0; d < 8; d++)
                                {
                                    float angle = d * 45f * Mathf.Deg2Rad;
                                    rig.AttackFrom(block.VertexIndex, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                                    GameObject root = rig.Draw(block);
                                    try
                                    {
                                        marks++;
                                        Line($"  {shape} {block.VertexIndex}@{block.Level} {(dealt < 0.5f ? "chip" : "crack")} from {d * 45}:");
                                        foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>(true))
                                        {
                                            parts++;
                                            Transform t = part.transform;
                                            string text = PartLine(part, t.position);
                                            dump.AppendLine(text);
                                            // The planted copy: the first tower part moved 0.0005 along x.
                                            if (!plantDone && shape == CellShape.Tower) { plantDone = true; planted.AppendLine(PartLine(part, t.position + new Vector3(0.0005f, 0f, 0f))); }
                                            else planted.AppendLine(text);
                                        }
                                    }
                                    finally { UnityEngine.Object.DestroyImmediate(root); }
                                }
                            }
                            rig.Health.ResetAll();
                        }
                    }
                    finally { rig.Release(); Release(view); }
                }
            }
            finally { Debug.unityLogger.logEnabled = logs; }
            string output = Argument("-validationPath");
            string head = $"Story 050 tower and gate damage dump {DateTime.Now:yyyy-MM-dd HH:mm}: {samples.Count} boards, {marks} marks, {parts} parts\n";
            File.WriteAllText(output, head + dump);
            File.WriteAllText(output + ".planted", head + planted);
        }

        private static string PartLine(MeshFilter part, Vector3 position)
        {
            Transform t = part.transform;
            Mesh mesh = part.sharedMesh;
            return $"    {part.name} active {part.gameObject.activeInHierarchy} at {position.x:F5} {position.y:F5} {position.z:F5} turn {t.eulerAngles.x:F3} {t.eulerAngles.y:F3} {t.eulerAngles.z:F3} " +
                $"scale {t.lossyScale.x:F5} {t.lossyScale.y:F5} {t.lossyScale.z:F5} mesh {(mesh != null ? mesh.vertexCount + " " + MeshSum(mesh) : "none")}";
        }

        // The vertices of a mesh summed with weights, rounded: a change of a vertex shows, the order of identical meshes does not matter.
        private static string MeshSum(Mesh mesh)
        {
            double sum = 0;
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) sum += (i % 7 + 1) * (vertices[i].x * 1.0 + vertices[i].y * 3.0 + vertices[i].z * 7.0);
            return sum.ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
