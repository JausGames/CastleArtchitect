using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        private static void LifecycleField(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        // Include physical roofs as well as cells, posts, bands, doors, shutters and glass. Sort triangle coordinates
        // independently of the renderer partition, so this also compares a newly bound view with an incrementally edited one.
        private static Dictionary<string, string> LifecycleDrawn(DualCastleView view)
        {
            var result = HouseDrawn(view);
            for (int key = 0; key <= 14; key++)
            {
                var vertices = RoofKeyTriangles(view.gameObject, key, key);
                var triangles = new List<string>();
                for (int i = 0; i < vertices.Count; i += 3)
                    triangles.Add(string.Join("/", vertices.Skip(i).Take(3).Select(p =>
                        p.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," +
                        p.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," +
                        p.z.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
                triangles.Sort(StringComparer.Ordinal);
                result["physical roof material " + key] = string.Join(";", triangles);
            }
            return result;
        }

        private static void LifecycleParity(Sample sample, DualCastleView live, DualWallModuleSet set, string action)
        {
            var fresh = BindHouseView(sample, set);
            try
            {
                fresh.Cutaway.Set(live.Cutaway.HiddenAbove);
                Check(sample.Name + " " + action + " physical walls/openings/roof equal fresh view", true,
                    SameGateDrawn(LifecycleDrawn(fresh), LifecycleDrawn(live)));
                Check(sample.Name + " " + action + " facade plan equal independent new view",
                    FacadeSignature(fresh.HouseFacades), FacadeSignature(live.HouseFacades));
            }
            finally { Release(fresh); }
        }

        private static bool LifecycleEmission(DualCastleView view, Material glow, bool expectedLit)
        {
            if (view.HouseWindowMesh == null || view.HouseWindowMesh.vertexCount == 0) return false;
            var renderer = view.GetComponentsInChildren<MeshFilter>().First(f => f.sharedMesh == view.HouseWindowMesh)
                .GetComponent<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            var kit = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath).Houses;
            Vector4 expected = expectedLit ? (Vector4)(glow.GetColor("_EmissionColor") * kit.Openings.Glow) : Vector4.zero;
            return view.HouseWindowsLit == expectedLit && (!expectedLit || renderer.sharedMaterial == glow) &&
                (properties.GetVector("_EmissionColor") - expected).sqrMagnitude < 1e-10f;
        }

        /// <summary>
        /// Story 047 lifecycle oracle. Run with -executeMethod CastleArchitect.DualGrid.Editor.WallSeamValidation.ValidateHouseLifecycle
        /// and -validationPath &lt;log&gt;. Runs no player and modifies no scene asset.
        /// </summary>
        public static void ValidateHouseLifecycle()
        {
            Log.Clear(); _failures = 0; LoadHouseDecorLook();
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Siege/DecorGlow.mat");
            foreach (bool warped in new[] { false, true })
            {
                var sample = OpeningSample(warped, 3);
                sample.Name = "lifecycle-" + (warped ? "warped" : "regular");
                var live = BindHouseView(sample, set);
                try
                {
                    var target = new VertexAddress(V(4, 4), 2);
                    var saved = sample.Castle.Capture();
                    var initial = LifecycleDrawn(live);
                    Check(sample.Name + " fixture has physical posts windows and roof rim", true,
                        live.HouseTimberMesh.vertexCount > 0 && live.HouseWindowMesh.vertexCount > 0 &&
                        RoofKeyTriangles(live.gameObject, 13, 13).Count > 0);
                    Check(sample.Name + " recolour changes castle", true, sample.Castle.TryPlace(target, BlockId, 2));
                    LifecycleParity(sample, live, set, "recolour");
                    Check(sample.Name + " recolour changes rendered palette partitions", false,
                        SameGateDrawn(initial, LifecycleDrawn(live)));
                    Check(sample.Name + " remove changes castle", true, sample.Castle.TryRemove(target));
                    LifecycleParity(sample, live, set, "remove");
                    Check(sample.Name + " undo removal", true, sample.Castle.Undo());
                    LifecycleParity(sample, live, set, "undo removal");
                    Check(sample.Name + " redo removal", true, sample.Castle.Redo());
                    LifecycleParity(sample, live, set, "redo removal");
                    Check(sample.Name + " snapshot restore changes castle", true, sample.Castle.Restore(saved));
                    LifecycleParity(sample, live, set, "snapshot restore");
                    Check(sample.Name + " restored physical parts equal original", true,
                        SameGateDrawn(initial, LifecycleDrawn(live)));

                    var identity = GridIdentity.From(sample.Grid, null, Vector2Int.zero);
                    string json = CastleSaveFile.WriteCastleJson(sample.Castle, identity, "House lifecycle", new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc));
                    var loaded = CastleSaveFile.ReadCastleJson(json, SaveLoadRules.For(sample.Castle,
                        sample.Grid.Vertices.Count, identity, id => id == BlockId));
                    Check(sample.Name + " production JSON save/load accepted", true, loaded.Success);
                    sample.Castle.TryRemove(target);
                    sample.Castle.Restore(loaded.Snapshot);
                    LifecycleParity(sample, live, set, "JSON load into live castle");
                    Check(sample.Name + " JSON loaded physical parts equal saved", true,
                        SameGateDrawn(initial, LifecycleDrawn(live)));
                    live.Cutaway.Set(1); LifecycleParity(sample, live, set, "cut through house");
                    live.Cutaway.Set(int.MaxValue); LifecycleParity(sample, live, set, "uncut");

                    var vertices = live.HouseWindowMesh.vertices;
                    var shifted = (Vector3[])vertices.Clone(); shifted[0] += Vector3.up;
                    live.HouseWindowMesh.vertices = shifted;
                    Check(sample.Name + " planted floating pane rejected by physical oracle", false,
                        SameGateDrawn(initial, LifecycleDrawn(live)));
                    live.HouseWindowMesh.vertices = vertices;
                    Check(sample.Name + " restored pane accepted", true, SameGateDrawn(initial, LifecycleDrawn(live)));
                    LifecycleSiege(sample, live, set, glow);
                }
                finally { Release(live); }
            }
            Log.AppendLine("LIMIT: inactive fixture wires the exact production SiegeDirector phase callbacks; does not execute Initialise, StartWave, wave spawning, live DecorView registration or enemies. Scene evidence must verify those paths and accessibility/contrast/damage readability.");
            Log.AppendLine("LIMIT: ruined roofs retain pre-damage topology in the view. Siege parity uses an independent pre-wave view plus real HealthModel replay and full cut rebuild; snapshot/JSON intentionally do not preserve ruins (story 022).");
            string output = OptionalArgument("-validationPath") ?? "production/qa/evidence/story-047-bevelled-houses/lifecycle-validation.log";
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL " + _failures);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, Log.ToString());
            if (_failures > 0) throw new InvalidOperationException("House lifecycle validation failed, see " + output);
        }

        private static void LifecycleSiege(Sample sample, DualCastleView live, DualWallModuleSet set, Material glow)
        {
            var host = new GameObject("Inactive director lifecycle fixture"); host.SetActive(false);
            var placement = host.AddComponent<BlockPlacementController>();
            LifecycleField(placement, "_vertexState", sample.Castle); LifecycleField(placement, "_castleView", live);
            var director = host.AddComponent<SiegeDirector>();
            var look = SiegeLookSettings.Parse(File.ReadAllText("Assets/Data/Siege/SiegeLookData.json"));
            var healthSettings = WaveSet.Parse(File.ReadAllText("Assets/Data/Waves/WaveData.json")).Health;
            using (var health = new HealthModel(sample.Castle, healthSettings))
            {
                LifecycleField(director, "_placement", placement); LifecycleField(director, "_look", look);
                LifecycleField(director, "_decorGlowMaterial", glow); LifecycleField(director, "_health", health);
                LifecycleField(director, "_ready", true); LifecycleField(director, "_preWaveSnapshot", sample.Castle.Capture());
                Action<GamePhase, GamePhase> Callback(string method) =>
                    (Action<GamePhase, GamePhase>)Delegate.CreateDelegate(typeof(Action<GamePhase, GamePhase>), director,
                        typeof(SiegeDirector).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic));
                var phaseCallback = Callback("OnPhaseChanged"); var houseCallback = Callback("OnHousePhaseChanged");
                director.Phases.PhaseChanged += phaseCallback; director.Phases.PhaseChanged += houseCallback;
                try
                {
                    // Enter through actual events, never call SetHouseLook to manufacture the observed live result.
                    Check(sample.Name + " initial Build physically dark", true, LifecycleEmission(live, glow, false));
                    live.Cutaway.Set(1);
                    Check(sample.Name + " phase Test accepted", true, director.Phases.TryTransition(GamePhase.Test));
                    Check(sample.Name + " director suspends cut in Test", int.MaxValue, live.Cutaway.HiddenAbove);
                    Check(sample.Name + " director Test physically lit", true, LifecycleEmission(live, glow, true));
                    var renderer = live.GetComponentsInChildren<MeshFilter>().First(f => f.sharedMesh == live.HouseWindowMesh).GetComponent<MeshRenderer>();
                    var properties = new MaterialPropertyBlock(); renderer.GetPropertyBlock(properties);
                    renderer.SetPropertyBlock(new MaterialPropertyBlock());
                    Check(sample.Name + " planted lost Test emission detected", false, LifecycleEmission(live, glow, true));
                    renderer.SetPropertyBlock(properties);
                    sample.Castle.BeginSiege();

                    var replay = OpeningSample(sample.Name.EndsWith("warped", StringComparison.Ordinal), 3);
                    // Replay starts before damage so its independent roof planner knows the original topology.
                    var reference = BindHouseView(replay, set);
                    try
                    {
                        replay.Castle.BeginSiege();
                        using (var replayHealth = new HealthModel(replay.Castle, healthSettings))
                        {
                            var struck = new VertexAddress(V(4, 4), 2);
                            Check(sample.Name + " health destroys visible upper house", true, health.Damage(struck, health.MaxHealthOf(struck)));
                            replayHealth.Damage(struck, replayHealth.MaxHealthOf(struck));
                            reference.Cutaway.Set(0); reference.Cutaway.Set(int.MaxValue);
                            Check(sample.Name + " damaged physical parts equal independent replay/full cut rebuild", true,
                                SameGateDrawn(LifecycleDrawn(reference), LifecycleDrawn(live)));
                            var torn = RoofKeyTriangles(live.gameObject, 14, 14);
                            Check(sample.Name + " broken roof retains physical torn edge", true, torn.Count > 0);
                            var withoutTorn = LifecycleDrawn(live); withoutTorn["physical roof material 14"] = "";
                            Check(sample.Name + " planted missing torn edge rejected", false,
                                SameGateDrawn(LifecycleDrawn(reference), withoutTorn));
                        }
                    }
                    finally { Release(reference); }
                    Check(sample.Name + " phase Review accepted", true, director.Phases.TryTransition(GamePhase.Review));
                    // The player's selected cut returns on leaving Test; reveal the windows for the physical emission probe.
                    live.Cutaway.Set(int.MaxValue);
                    Check(sample.Name + " director Review physically dark", true, LifecycleEmission(live, glow, false));
                    Check(sample.Name + " director RestoreCastle accepted", true, director.RestoreCastle());
                    LifecycleParity(sample, live, set, "director restore in Review");
                    Check(sample.Name + " restored Review physically dark", true, LifecycleEmission(live, glow, false));
                    Check(sample.Name + " director Continue accepted", true, director.Continue());
                    Check(sample.Name + " continued Build physically dark", true, LifecycleEmission(live, glow, false));
                    Check(sample.Name + " no torn surfaces after restore", 0, RoofKeyTriangles(live.gameObject, 14, 14).Count);
                }
                finally
                {
                    director.Phases.PhaseChanged -= phaseCallback; director.Phases.PhaseChanged -= houseCallback;
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }
    }
}
