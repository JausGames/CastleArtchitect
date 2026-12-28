using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 045 check (<c>production/epics/castle-architect/story-045-bevelled-towers.md</c>, AC-5): damage and kill marks while the game goes on.
    /// The bound views follow the siege's own events (strikes, the next wave, falling blocks, the cutaway) on the narrowest towers of the game's
    /// board, where a mark is thin enough for the smallest allowed feature to matter.
    /// </summary>
    public static partial class WallSeamValidation
    {
        // A siege round one tower whose views are bound as in the game. Unity does not call Update and LateUpdate here, so Frame does.
        private sealed class LiveSiege
        {
            public readonly DamageRig Rig;
            public readonly DualCastleView View;
            public readonly TowerFireController Fire;
            private readonly HealthDamageView _damage;
            private readonly EnemyPathTracker _tracker;
            private readonly GameObject _views = new GameObject("Live views");

            public LiveSiege(Sample sample, DualWallModuleSet set, SiegeLookSettings look)
            {
                WaveSet waves = WaveSet.Parse(System.IO.File.ReadAllText(WaveDataPath));
                View = BindView(sample, set);
                Rig = new DamageRig(sample, View, look);
                SiegeDirector director = Rig.Director;
                var grid = Rig.Holder.GetComponent<GridRenderer>();
                _tracker = new EnemyPathTracker(sample.Castle, new PathfindingSettings());
                DamageRig.Set(director, "_tracker", _tracker);
                DamageRig.Set(director, "_waves", waves);
                DamageRig.Set(director, "_spawner", new WaveSpawner(waves.Units, look.Walker, null, _views.transform, sample.Grid, strikes => _tracker.Current, (point, damage, from) => { }));
                var keep = Rig.Holder.AddComponent<KeepStoreyView>();
                DamageRig.Set(keep, "_director", director);
                DamageRig.Set(keep, "_grid", grid);
                DamageRig.Set(keep, "_castle", sample.Castle);
                typeof(SiegeDirector).GetProperty("KeepView").SetValue(director, keep);
                DamageRig.Set(director, "_ready", true);

                _views.SetActive(false);
                _damage = _views.AddComponent<HealthDamageView>();
                _damage.Configure(director, grid);
                Fire = _views.AddComponent<TowerFireController>();
                DamageRig.Set(Fire, "_director", director);
                DamageRig.Set(Fire, "_grid", grid);
                DamageRig.Set(Fire, "_towerData", AssetDatabase.LoadAssetAtPath<TextAsset>(TowerDataPath));
                // In the game the views run a first frame before the siege exists.
                HealthModel health = Rig.Health;
                DamageRig.Set(director, "_health", null);
                FrameOf(_damage);
                DamageRig.Set(director, "_health", health);
                Waits = _damage.enabled;
                _damage.Uncapped = true; // story 050 (AC-9): the checks see every mark drawn when its event comes, unless one asks for the budget (Capped)
                _damage.enabled = true; // the rest is checked either way
                StartWave(); // the range rings need the scene's preview, and show outside a wave only
                Frame();
            }

            private static void Call(object target, string method, params object[] arguments) =>
                target.GetType().GetMethod(method, Hidden)?.Invoke(target, arguments);

            // Whether the damage view still waited for the siege after that first frame.
            public readonly bool Waits;

            private static void FrameOf(MonoBehaviour view)
            {
                if (view.enabled) Call(view, "Update");
                if (view.enabled) Call(view, "LateUpdate");
            }

            public void Frame()
            {
                FrameOf(_damage);
                FrameOf(Fire);
            }

            /// <summary>Story 050 (AC-9): whether the damage view keeps its per-frame budget for face searches, as in the game.</summary>
            public bool Capped
            {
                get => !_damage.Uncapped;
                set { _damage.Uncapped = !value; _damage.ThreadsInEditMode = value; }
            }

            /// <summary>Story 050 (AC-9): searches the damage view made on worker threads, and those that failed there.</summary>
            public (int Searches, int Errors) Workers => (_damage.WorkerSearches, _damage.WorkerErrors);

            /// <summary>Story 050 (AC-9): frames until the damage view has drawn every waiting mark and re-checked every mark; the frames it took.</summary>
            public int CatchUp()
            {
                int frames = 0;
                for (; _damage.Behind > 0; frames++)
                {
                    if (frames == 100000) throw new InvalidOperationException("The damage view did not catch up in 100,000 frames.");
                    if (frames > 0) System.Threading.Thread.Sleep(1); // searches run on worker threads: a frame of the game is a few milliseconds
                    Frame();
                }
                return frames;
            }

            public void StartWave()
            {
                if (!Rig.Director.StartWave()) throw new InvalidOperationException("The wave did not start.");
            }

            public void NextWave()
            {
                Rig.Director.Phases.TryTransition(GamePhase.Review);
                Rig.Director.Phases.TryTransition(GamePhase.Build);
                StartWave();
            }

            // Milliseconds the damage marks take in a frame in which `falls` blocks fall and nothing beside the marks changes.
            public double MarkCost(int falls)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < falls; i++) Call(_damage, "OnCastleChanged");
                if (_damage.enabled) Call(_damage, "LateUpdate");
                return clock.Elapsed.TotalMilliseconds;
            }

            // A walker's strike that takes a share of the full health of the ground block.
            public void Strike(int point, float share, Vector2 from) =>
                Call(Rig.Director, "OnStrike", point, share * Rig.Health.MaxHealthOf(new VertexAddress(point, 0)), from);

            // The mark that stands for a block now.
            public GameObject Mark(VertexAddress block) =>
                ((Dictionary<VertexAddress, GameObject>)typeof(HealthDamageView).GetField("_marks", Hidden).GetValue(_damage)).TryGetValue(block, out GameObject mark) ? mark : null;

            public List<MeshFilter> Parts(VertexAddress block) => Mark(block).GetComponentsInChildren<MeshFilter>(true).ToList();

            public Transform KillMarks(int point)
            {
                object marks = ((System.Collections.IDictionary)typeof(TowerFireController).GetField("_marks", Hidden).GetValue(Fire))[point];
                return ((GameObject)typeof(TowerMarkView).GetField("_root", Hidden).GetValue(marks)).transform;
            }

            public void Release()
            {
                foreach (object view in new object[] { _damage, Fire }) Call(view, "OnDestroy");
                _tracker.Dispose();
                Rig.Release();
                UnityEngine.Object.DestroyImmediate(_views);
                WallSeamValidation.Release(View);
            }
        }

        // The narrowest towers of the game's board, four blocks high and standing free, with a lone wall far off.
        private static IEnumerable<(Sample Sample, int Point, int Far)> NarrowTowers()
        {
            const int towers = 12;
            GridData grid = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            var topology = new QuadTopology(grid);
            float size = new DualCastleLook().TowerSize;
            foreach (int point in Enumerable.Range(0, grid.Vertices.Count).Where(each => !topology.IsBorderVertex(each))
                .OrderBy(each => TowerShaft.At(grid, topology, each, size).Apothem).Take(towers))
            {
                List<int> farFirst = Enumerable.Range(0, grid.Vertices.Count).Where(each => !topology.IsBorderVertex(each))
                    .OrderByDescending(each => Vector2.Distance(grid.Vertices[each], grid.Vertices[point])).ToList();
                int keep = farFirst[0], far = farFirst.First(each => Vector2.Distance(grid.Vertices[each], grid.Vertices[keep]) > 3f);
                var castle = new VertexCastleState(grid, topology, new BuildSettings(), KeepId, keep);
                castle.SetBatter(GameBatter());
                castle.ApplyEdits(Enumerable.Range(0, 4).Select(level => VertexEdit.Place(new VertexAddress(point, level), BlockId, 0))
                    .Append(VertexEdit.Place(new VertexAddress(far, 0), BlockId, 0)).ToList());
                yield return (new Sample { Name = "narrow-" + point, Grid = grid, Castle = castle }, point, far);
            }
        }

        private static void CheckDamageEvents(DualWallModuleSet set)
        {
            const float crack = 0.8f, apart = 0.005f, settled = 0.002f, reach = 2f;
            const int kills = 4, falls = 20;
            var costs = new List<double>();
            SiegeLookSettings look = SiegeLookSettings.Parse(System.IO.File.ReadAllText(SiegeLookPath));
            int towers = 0, jumped = 0, deaf = 0, close = 0, rims = 0, sunk = 0, pieces = 0, atCut = 0, lost = 0, killsAtCut = 0, killsLost = 0, redrawn = 0, below = 0;
            int fewest = int.MaxValue, asleep = 0;
            bool logs = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false; // outside Play mode Unity complains about every Destroy of the views
            try
            {
                foreach ((Sample sample, int point, int far) in NarrowTowers())
                {
                    VertexCastleState castle = sample.Castle;
                    var siege = new LiveSiege(sample, set, look);
                    if (!siege.Waits) asleep++;
                    TowerShaft shaft = TowerShaft.At(sample.Grid, castle.Topology, point, new DualCastleLook().TowerSize);
                    var ground = new VertexAddress(point, 0);
                    Vector2 from = shaft.Normal(towers % TowerShaft.Sides), other = shaft.Normal(towers % TowerShaft.Sides + 2);
                    towers++;
                    string Places() => string.Join(";", siege.Parts(ground).Select(part => part.name + part.transform.localToWorldMatrix));
                    float Out(Vector3 v, int side) => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, shaft.Normal(side));

                    // A strike, the next wave, and a block that falls somewhere else: the mark stays. A strike from elsewhere moves it.
                    siege.Strike(point, crack * 0.5f, from);
                    siege.Strike(point, crack * 0.5f, from);
                    siege.Frame();
                    string struck = Places();
                    siege.NextWave();
                    castle.TryDemolish(new VertexAddress(far, 0));
                    siege.Frame();
                    if (Places() != struck) jumped++;
                    siege.Strike(point, 0.01f, other);
                    siege.Frame();
                    if (Places() == struck) deaf++;

                    // The rim lies behind the face of its patch, also where both are as thin as a feature may be.
                    foreach (int side in Enumerable.Range(0, TowerShaft.Sides))
                    {
                        float Face(string name) => siege.Parts(ground).Where(part => part.name == name && shaft.SideToward(new Vector2(part.transform.position.x, part.transform.position.z) - shaft.Centre) == side)
                            .SelectMany(part => part.sharedMesh.vertices.Select(part.transform.TransformPoint)).Select(v => Out(v, side)).DefaultIfEmpty(float.NaN).Max();
                        float gap = Face("Kiln Core patch") - Face("Crack rim");
                        if (float.IsNaN(gap)) continue;
                        rims++;
                        if (gap < apart) close++;
                    }

                    // Loose pieces lie on the ground, not in it.
                    var around = new Surroundings(sample, siege.View, shaft.Centre, reach, look.Moat.water_depth);
                    int Sunk(string name)
                    {
                        int count = 0;
                        foreach (MeshFilter part in siege.Parts(ground).Where(part => part.name == name))
                        {
                            pieces++;
                            Vector3 at = part.transform.position;
                            float bottom = part.sharedMesh.vertices.Min(v => part.transform.TransformPoint(v).y);
                            if (Mathf.Abs(around.Drop(new Vector3(at.x, bottom, at.z))) > settled) count++;
                        }
                        return count;
                    }
                    sunk += Sunk("Kiln Core chunk");

                    // Kill marks are drawn once for the same tower.
                    siege.Fire.MarkFirstShot(point, new Vector3(from.x, 0f, from.y));
                    for (int kill = 0; kill < kills; kill++) siege.Fire.AddKillMark(point);
                    siege.Frame();
                    int drawn = siege.KillMarks(point).childCount;
                    castle.TryPlace(new VertexAddress(far, 0), BlockId, 0);
                    siege.Frame();
                    if (siege.KillMarks(point).childCount != drawn) redrawn++;

                    // The block on the cut level is drawn as a plain one, so nothing made for the octagon shows on it. All comes back with the tower.
                    for (int level = 1; level < 4; level++)
                    {
                        var block = new VertexAddress(point, level);
                        siege.Rig.Health.Damage(block, crack * siege.Rig.Health.MaxHealthOf(block));
                    }
                    siege.Frame();
                    costs.Add(siege.MarkCost(falls));
                    float height = new BuildSettings().BlockHeight, foot = castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                    for (int cut = 0; cut < 4; cut++)
                    {
                        siege.View.Cutaway.Set(cut);
                        siege.Frame();
                        for (int level = 0; level < 4; level++)
                        {
                            GameObject mark = siege.Mark(new VertexAddress(point, level));
                            if (level == cut && mark.activeSelf && mark.GetComponentsInChildren<MeshFilter>(false).Length > 0) atCut++;
                            if (level < cut && !mark.activeSelf) lost++;
                            if (level < cut) below++;
                        }
                        foreach (Transform each in siege.KillMarks(point))
                            if (each.gameObject.activeSelf && each.position.y > foot + cut * height) killsAtCut++;
                    }
                    foreach (int open in new[] { 4, 5 }) // above the tower
                    {
                        siege.View.Cutaway.Set(open);
                        siege.Frame();
                        for (int level = 0; level < 4; level++)
                            if (!siege.Mark(new VertexAddress(point, level)).activeSelf) lost++;
                        foreach (Transform each in siege.KillMarks(point))
                            if (!each.gameObject.activeSelf) killsLost++;
                    }

                    // The tower falls: rubble on the ground, and enough of it.
                    siege.Strike(point, 1f, other);
                    siege.Frame();
                    around = new Surroundings(sample, siege.View, shaft.Centre, reach, look.Moat.water_depth);
                    sunk += Sunk("Rubble apron") + Sunk("Kiln Core scar");
                    fewest = Mathf.Min(fewest, siege.Parts(ground).Count(part => part.name == "Rubble apron"));
                    siege.Release();
                }
            }
            finally
            {
                Debug.unityLogger.logEnabled = logs;
            }
            Log.AppendLine($"INFO damage through the siege's events on the {towers} narrowest towers of the game board: {rims} rims, {pieces} loose pieces, at least {fewest} pieces of rubble for a fallen one; a frame with {falls} falling blocks costs the marks of one tower {costs.OrderBy(cost => cost).ElementAt(costs.Count / 2):F2} ms (median)");
            Check("AC-5 damage views that stop waiting for the siege in their first frame", 0, asleep);
            Check("AC-5 damaged towers whose marks move when the next wave starts and a block falls elsewhere", 0, jumped);
            Check("AC-5 damaged towers whose marks do not follow a strike from another side", 0, deaf);
            Check($"AC-5 crack rims less than {apart} behind the face of their patch", 0, close);
            Check("AC-5 chunks, rubble and scars that sink into the ground or float", 0, sunk);
            Check("AC-5 damage marks shown on a tower's cut level", 0, atCut);
            Check("AC-5 damage marks of towers hidden below or without the cut", 0, lost);
            Check("AC-5 kill marks shown on a tower's cut level", 0, killsAtCut);
            Check("AC-5 kill marks that stay hidden when the cut is above the tower", 0, killsLost);
            Check("kill marks drawn again though their tower did not change", 0, redrawn);
            Check($"AC-5 the fewest pieces of rubble of a fallen free-standing tower, of {look.Damage.apron_chunks}: at least half", true, fewest * 2 >= look.Damage.apron_chunks);
            Check("the damage events reached rims, pieces and levels under the cut", true, rims > 0 && pieces > 0 && below > 0);
        }

        // A tower door keeps a frame at the settings that leave it the least room.
        private static void CheckWidestDoors(DualWallModuleSet set)
        {
            Sample sample = LiveSample("widest-door", castle => Column(5, 5, 0, 4).Concat(Row(6, 8, 5, 2)).ToList());
            DualCastleView view = BindView(sample, set);
            var look = (DualCastleLook)typeof(DualCastleView).GetField("_look", Hidden).GetValue(view);
            look.TowerDoorWidth = 0.8f;
            look.TowerDoorSideShare = 0.5f;
            sample.Castle.TryDemolish(new VertexAddress(V(6, 5), 1));
            sample.Castle.TryPlace(new VertexAddress(V(6, 5), 1), BlockId, 0);
            TowerShaft shaft = TowerShaft.At(sample.Grid, sample.Castle.Topology, V(5, 5), look.TowerSize);
            Mesh mesh = PointObjects(view, "_accessObjects").Single(entry => entry.Point == V(6, 5)).Mesh;
            Vector3[] corners = mesh.vertices;
            float door = mesh.GetTriangles(1).Select(corner => Mathf.Abs(corners[corner].z - shaft.Centre.y)).DefaultIfEmpty(float.NaN).Max();
            float room = shaft.SideLength * 0.5f * look.TowerDoorSideShare;
            Log.AppendLine($"INFO the widest door in the least room: half {door:F3} of {room:F3}");
            Check("AC-5 a door leaves room for its frame at the widest settings", true, door < room - WeldDistance);
            Release(view);
        }
    }
}
