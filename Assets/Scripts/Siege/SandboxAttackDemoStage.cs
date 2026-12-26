using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 078 evidence and checks, started by <see cref="SiegeDirector"/> for
    /// <c>--mode sandbox --sandbox-demo setup|refused|attack|stop|keep|cleared|continue|reset [&lt;log path&gt;]</c>. It builds a gated
    /// ring of walls round the keep with a few towers outside it, sets an attack through the director's setup as the panel would,
    /// presses the panel's requests (<see cref="SiegeDirector.StartAttack"/>, <see cref="SiegeDirector.StopAttack"/>,
    /// <see cref="SiegeDirector.Continue"/>, <see cref="SiegeDirector.ResetAttack"/>) and logs <c>EVIDENCE sandbox-demo</c> lines:
    /// the units spawned per type and side against the setup (AC-2), how each ending leaves the attack (AC-3), the free repairs
    /// after Continue and the castle after Reset against the one before the attack (AC-4), the refusals (AC-5). The state is left
    /// on screen; <c>--sandbox-shot &lt;absolute png path&gt;</c> captures it once staged and quits (a frame count cannot wait for
    /// the timed states). Without a shot, a log path also quits once the lines are written. The keep's fall is staged as the <c>--siege-demo lose</c> stage does: the keep takes all
    /// its health at once during the attack.
    /// </summary>
    public sealed class SandboxAttackDemoStage : MonoBehaviour
    {
        private const int RingSteps = 4;             // the ring outlines the cells this many grid steps round the keep
        private const int TowerSteps = 6;            // towers stand on free points this many steps out, outside the ring
        private const int TowerCount = 4, TowerBlocks = 3;
        private const int SettleFrames = 6;
        private const float StopAfterSeconds = 6f;   // "stop" and "continue": the attack runs this long before Stop
        private const float KeepFallsAfterSeconds = 3f;
        private const float DamageTimeoutSeconds = 40f;
        private const float ClearTimeoutSeconds = 60f;
        private const float ResetWaitSeconds = 20f;
        private const float CameraDistance = 12f, CameraPitch = 55f, CameraYaw = -30f;
        private const string ShotArgument = "--sandbox-shot";
        private const int ShotSettleFrames = 20;     // the panel slides in (ClayUi.SlideIn) before the capture

        // The attack of AC-2: three types split over two sides (north and south-east), so each side gets half of each type.
        private static readonly (string Type, int Count)[] s_attack = { ("walker", 6), ("runner", 4), ("ram", 2) };
        private static readonly int[] s_sides = { 1, 5 };

        private SiegeDirector _director;
        private GridRenderer _grid;
        private string _demo;
        private string _logPath;
        private readonly StringBuilder _log = new StringBuilder();

        /// <summary>Build the castle and stage <paramref name="demo"/>; <paramref name="logPath"/> (absolute, or null) also gets the lines.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo, string logPath)
        {
            _director = director;
            _grid = grid;
            _demo = demo;
            _logPath = logPath;
            Application.runInBackground = true; // a capture must not wait for its window to get the focus
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            if (!_director.IsSandbox || _director.AttackSetup == null)
            {
                Log("not a Sandbox run: launch with --mode sandbox");
                yield break;
            }
            StageCastle();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            SandboxAttack setup = _director.AttackSetup;
            switch (_demo)
            {
                case "setup":
                    SetAttack(setup);
                    Log("setup " + Describe(setup) + ", refusal " + Quote(_director.AttackRefusal) + ", phase " + _director.Phases.Current);
                    break;
                case "refused": yield return Refused(setup); break;
                case "attack": yield return Attack(setup); break;
                case "stop": yield return Stop(setup, false); break;
                case "continue": yield return Stop(setup, true); break;
                case "keep": yield return KeepFalls(setup); break;
                case "cleared": yield return Cleared(setup); break;
                case "reset": yield return Reset(setup); break;
                default: Log("unknown demo " + _demo); break;
            }
            Flush();
            string shot = null;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == ShotArgument) shot = args[i + 1];
            if (shot == null && _logPath == null) yield break;
            if (shot != null)
            {
                for (int i = 0; i < ShotSettleFrames; i++) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(shot);
                for (int i = 0; i < 3; i++) yield return null; // the file is written after the frame
            }
            Application.Quit();
        }

        // AC-5: no unit, then no side; each refused with its reason and nothing starts. The screenshot shows the no-unit refusal.
        private IEnumerator Refused(SandboxAttack setup)
        {
            setup.SetAnySide(false);
            yield return null;
            bool started = _director.StartAttack();
            Log("refused no-side and no-unit: started " + started + ", reason " + Quote(_director.LastStartRefusal) + ", phase " +
                _director.Phases.Current + ", expected " + Quote(SandboxAttack.NoUnitsReason));
            SetAttack(setup);
            setup.SetSide(1, false);
            setup.SetSide(5, false);
            yield return null;
            started = _director.StartAttack();
            Log("refused no-side: started " + started + ", reason " + Quote(_director.LastStartRefusal) + ", phase " +
                _director.Phases.Current + ", expected " + Quote(SandboxAttack.NoSideReason));
            foreach ((string type, int _) in s_attack) setup.SetCount(type, 0);
            setup.SetAnySide(true);
            yield return null;
            Log("left on screen: " + Describe(setup) + ", refusal " + Quote(_director.AttackRefusal));
        }

        // AC-2: every unit the spawner puts on the field, by type and side, against the setup; then the attack is left running.
        private IEnumerator Attack(SandboxAttack setup)
        {
            SetAttack(setup);
            yield return null;
            bool started = _director.StartAttack();
            Log("attack: " + Describe(setup) + ", started " + started + ", refusal " + Quote(_director.LastStartRefusal));
            if (!started) yield break;
            var seen = new HashSet<Walker>();
            var spawned = new SortedDictionary<string, int>();
            while (_director.AttackRunning && _director.Spawner.Unspawned > 0)
            {
                Count(seen, spawned);
                yield return null;
            }
            Count(seen, spawned);
            var expected = new SortedDictionary<string, int>();
            foreach ((string type, int count) in s_attack)
                for (int g = 0; g < s_sides.Length; g++)
                    expected[type + "@" + SandboxAttack.SideLabel(s_sides[g])] = count / s_sides.Length + (g < count % s_sides.Length ? 1 : 0);
            string got = Join(spawned), want = Join(expected);
            Log("AC-2 spawned " + got + " | expected " + want + " | match " + (got == want) + " | units left " + _director.UnitsLeft +
                ", phase " + _director.Phases.Current);
        }

        private void Count(HashSet<Walker> seen, SortedDictionary<string, int> spawned)
        {
            foreach (Walker walker in _director.Spawner.Alive)
            {
                if (!seen.Add(walker)) continue;
                int side = _director.Spawner.SideOf(walker);
                string key = walker.Stats.Type + "@" + (BoardSides.IsSide(side) ? SandboxAttack.SideLabel(side) : "any");
                spawned[key] = spawned.TryGetValue(key, out int n) ? n + 1 : 1;
            }
        }

        // AC-3 Stop: units still on the field or still to come are removed and the report shows. With `thenContinue` (AC-4): the
        // attack runs until two pieces are damaged, then Stop, Continue: one free repair, the other left for the Repairs panel.
        private IEnumerator Stop(SandboxAttack setup, bool thenContinue)
        {
            SetAttack(setup);
            yield return null;
            if (!_director.StartAttack())
            {
                Log("stop: refused " + Quote(_director.LastStartRefusal));
                yield break;
            }
            float waited = 0f;
            while (_director.AttackRunning &&
                (waited < StopAfterSeconds || (thenContinue && _director.Mending.DamagedCount < 2 && waited < DamageTimeoutSeconds)))
            {
                waited += Time.deltaTime;
                yield return null;
            }
            int before = _director.UnitsLeft;
            bool stopped = _director.StopAttack();
            yield return null;
            Log("AC-3 stop after " + waited.ToString("F1") + " s: stopped " + stopped + ", units left before " + before + ", after " +
                _director.UnitsLeft + " (alive " + _director.Spawner.Alive.Count + ", to come " + _director.Spawner.Unspawned + "), end " +
                _director.LastAttackEnd + ", phase " + _director.Phases.Current + ", end screen " + _director.EndState + ", keep held " +
                _director.AttackSeconds.ToString("F1") + " s, killed " + _director.WalkersKilled + ", pieces lost " + _director.PiecesLost);
            if (!thenContinue) yield break;

            bool continued = _director.Continue();
            yield return null;
            BetweenWaves mending = _director.Mending;
            int damaged = mending.DamagedCount, rubble = mending.RubbleCount;
            int price = mending.RepairAllPrice();
            Log("AC-4 continue: continued " + continued + ", phase " + _director.Phases.Current + ", damaged " + damaged + ", rubble " +
                rubble + ", can mend " + _director.CanMend + ", ledger " + (mending.Ledger == null ? "none" : mending.Ledger.Credits.ToString()) +
                ", repair-all price " + price + ", editing allowed " + _director.Placement.EditingAllowed);
            // One repair to show it is free; the rest stay damaged for the screenshot of the Repairs panel.
            foreach (VertexAddress vertex in _director.Health.DamagedVertices)
            {
                bool repaired = mending.TryRepair(vertex, out int paid);
                Log("AC-4 free repair of " + vertex.VertexIndex + "/" + vertex.Level + ": repaired " + repaired + ", paid " + paid +
                    ", still damaged " + _director.Health.IsDamaged(vertex) + ", damaged now " + mending.DamagedCount);
                break;
            }
        }

        // AC-3 the keep falls: the attack ends into the report, no lose screen.
        private IEnumerator KeepFalls(SandboxAttack setup)
        {
            SetAttack(setup);
            yield return null;
            if (!_director.StartAttack())
            {
                Log("keep: refused " + Quote(_director.LastStartRefusal));
                yield break;
            }
            yield return new WaitForSeconds(KeepFallsAfterSeconds);
            int before = _director.UnitsLeft;
            _director.Health.Damage(_director.Placement.VertexState.KeepVertex, _director.Health.KeepMaxHealth);
            yield return null;
            Log("AC-3 keep fell: units left before " + before + ", after " + _director.UnitsLeft + ", end " + _director.LastAttackEnd +
                ", phase " + _director.Phases.Current + ", end screen " + _director.EndState + ", keep held " +
                _director.AttackSeconds.ToString("F1") + " s, can reset " + _director.CanResetAttack);
        }

        // AC-3 every unit down: two sappers, which blow up the first block on their way (or strike the keep) and are gone.
        private IEnumerator Cleared(SandboxAttack setup)
        {
            setup.SetCount("sapper", 2);
            yield return null;
            if (!_director.StartAttack())
            {
                Log("cleared: refused " + Quote(_director.LastStartRefusal));
                yield break;
            }
            float waited = 0f;
            while (_director.AttackRunning && waited < ClearTimeoutSeconds)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Log("AC-3 all down after " + waited.ToString("F1") + " s: " + Describe(setup) + ", end " + _director.LastAttackEnd + ", phase " +
                _director.Phases.Current + ", end screen " + _director.EndState + ", units left " + _director.UnitsLeft + ", pieces lost " +
                _director.PiecesLost + ", keep held " + _director.AttackSeconds.ToString("F1") + " s");
        }

        // AC-4 Reset: an attack from every side breaks what it can; if nothing broke within ResetWaitSeconds, one wall block takes all
        // its health at once (staged, as the keep's fall). Stop, Reset: the castle must equal the one before the attack, at full
        // health, back in Build.
        private IEnumerator Reset(SandboxAttack setup)
        {
            setup.SetCount("walker", 10);
            setup.SetCount("brute", 4);
            setup.SetCount("sapper", 2);
            for (int side = 0; side < BoardSides.Count; side++) setup.SetSide(side, true);
            yield return null;
            VertexCastleState castle = _director.Placement.VertexState;
            VertexCastleSnapshot before = castle.Capture();
            if (!_director.StartAttack())
            {
                Log("reset: refused " + Quote(_director.LastStartRefusal));
                yield break;
            }
            float waited = 0f;
            while (_director.AttackRunning && _director.PiecesLost == 0 && waited < ResetWaitSeconds)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            string broke = _director.PiecesLost > 0 ? "by the attack" : "staged";
            if (_director.PiecesLost == 0 && _director.AttackRunning)
                foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                    if (block.Key.Level == 0 && block.Value.TypeId != castle.KeepTypeId)
                    {
                        _director.Health.Damage(block.Key, _director.Health.MaxHealthOf(block.Key));
                        break;
                    }
            yield return null;
            _director.StopAttack();
            yield return null;
            int lost = _director.PiecesLost;
            int changed = Differences(before, castle.Capture());
            bool reset = _director.ResetAttack();
            yield return null;
            int differences = Differences(before, castle.Capture());
            int damaged = _director.Mending.DamagedCount, rubble = _director.Mending.RubbleCount;
            Log("AC-4 reset: broken " + broke + " after " + waited.ToString("F1") + " s, pieces lost " + lost + ", blocks differing before reset " + changed + ", reset " + reset + ", blocks differing after " +
                differences + ", damaged " + damaged + ", rubble " + rubble + ", phase " + _director.Phases.Current + ", equal to the pre-attack castle " +
                (differences == 0 && damaged == 0 && rubble == 0));
        }

        // ---- Staging -------------------------------------------------------------------------------------------------

        private static void SetAttack(SandboxAttack setup)
        {
            foreach ((string type, int count) in s_attack) setup.SetCount(type, count);
            foreach (int side in s_sides) setup.SetSide(side, true);
        }

        // A gated ring round the keep (story 081's demo ring), and towers on free points outside it, every one isolated.
        private void StageCastle()
        {
            VertexCastleState castle = _director.Placement.VertexState;
            string typeId = null;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            int keep = castle.KeepVertex.VertexIndex;
            int gate = ClosedWallDemoStage.BuildRing(castle, typeId, ClosedWallDemoStage.Outline(_grid.Data, castle.Topology, keep, RingSteps), true);
            List<int> sites = ClosedWallDemoStage.Outline(_grid.Data, castle.Topology, keep, TowerSteps);
            int every = Mathf.Max(1, sites.Count / TowerCount), towers = 0;
            for (int i = 0; i < sites.Count && towers < TowerCount; i += every)
            {
                int site = sites[i];
                bool isolated = !castle.Contains(new VertexAddress(site, 0)) && !castle.IsRock(site);
                foreach (int next in castle.Topology.GetVertexNeighbors(site))
                    if (castle.Contains(new VertexAddress(next, 0))) isolated = false;
                if (!isolated) continue;
                for (int level = 0; level < TowerBlocks; level++) castle.TryPlace(new VertexAddress(site, level), typeId);
                towers++;
            }
            _director.Placement.SetEditingAllowed(false); // no hover preview under a stray pointer
            Frame(_grid.Data.Vertices[keep]);
            Log("castle: gate at " + gate + ", towers " + towers + ", closed without gate " + _director.ClosedWithoutGate);
        }

        private void Frame(Vector2 point)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Sandbox Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(point.x, 0.2f, point.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(CameraYaw, CameraPitch, CameraDistance);
        }

        // Blocks present in one snapshot and not the other, or different, plus water points that differ.
        private static int Differences(VertexCastleSnapshot a, VertexCastleSnapshot b)
        {
            int differences = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in a.Blocks)
                if (!b.TryGet(block.Key, out BlockRecord other) || !other.Equals(block.Value)) differences++;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in b.Blocks)
                if (!a.TryGet(block.Key, out BlockRecord _)) differences++;
            foreach (int water in a.Water) if (!b.Water.Contains(water)) differences++;
            foreach (int water in b.Water) if (!a.Water.Contains(water)) differences++;
            return differences;
        }

        private static string Describe(SandboxAttack setup)
        {
            var text = new StringBuilder();
            foreach (string type in setup.Types)
                if (setup.CountOf(type) > 0) text.Append(text.Length > 0 ? ", " : "").Append(setup.CountOf(type)).Append(' ').Append(type);
            if (text.Length == 0) text.Append("no unit");
            var sides = new List<int>();
            setup.GetSides(sides);
            text.Append(" from ");
            if (setup.AnySide) text.Append("any side");
            else if (sides.Count == 0) text.Append("no side");
            else for (int i = 0; i < sides.Count; i++) text.Append(i > 0 ? "+" : "").Append(SandboxAttack.SideLabel(sides[i]));
            return text.Append(" (total ").Append(setup.Total).Append(')').ToString();
        }

        private static string Join(SortedDictionary<string, int> counts)
        {
            var text = new StringBuilder();
            foreach (KeyValuePair<string, int> pair in counts) text.Append(text.Length > 0 ? " " : "").Append(pair.Key).Append('=').Append(pair.Value);
            return text.ToString();
        }

        private static string Quote(string text) => text == null ? "none" : "\"" + text + "\"";

        private void Log(string line)
        {
            string full = "EVIDENCE sandbox-demo " + _demo + ": " + line;
            Debug.Log(full);
            _log.AppendLine(full);
        }

        private void Flush()
        {
            if (_logPath == null) return;
            try { File.AppendAllText(_logPath, _log.ToString()); }
            catch (Exception e) { Debug.LogWarning("sandbox-demo: could not write " + _logPath + ": " + e.Message); }
            _log.Clear();
        }
    }
}
