using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 079 evidence and checks, started by <see cref="SiegeDirector"/> for
    /// <c>--scenario-demo rewards|save|load|replay|siege [&lt;log path&gt;]</c> with <c>--seed N</c>, <c>--save-root &lt;folder&gt;</c>
    /// (required by every stage but <c>rewards</c>, so the player's own saves are never touched) and, for all but <c>siege</c>,
    /// <c>--mode sandbox</c>. It builds a gated ring with towers, sets an attack and switches rewards on through the director, and
    /// saves and loads through the panel. <c>rewards</c> leaves the reward list open; <c>save</c> saves the scenario and leaves the
    /// Scenarios tab open; <c>load</c> saves, changes everything, loads and compares (AC-2); <c>replay</c> loads the file
    /// <c>save</c> wrote and fights it twice at a fixed frame time, logging a digest of each (AC-2, also across two processes);
    /// <c>siege</c> loads that file in Siege (AC-3). Lines start <c>EVIDENCE scenario-demo</c>; <c>--sandbox-shot &lt;absolute png
    /// path&gt;</c> captures the staged screen and quits, and a log path alone quits once the lines are written.
    /// </summary>
    public sealed class ScenarioDemoStage : MonoBehaviour
    {
        /// <summary>The launch argument that runs a stage.</summary>
        public const string Argument = "--scenario-demo";

        private const string ShotArgument = "--sandbox-shot";
        private const string ScenarioName = "Evidence scenario";
        private const int RingSteps = 4, TowerSteps = 6, TowerCount = 4, TowerBlocks = 3; // as the story 078 stage
        private const int SettleFrames = 6;
        private const int ShotSettleFrames = 20;
        private const float FrameSeconds = 1f / 50f;       // replay: the same frame time in every run
        private const float AttackTimeoutSeconds = 240f;
        private const int SampleFrames = 50;               // replay: unit positions and health go into the digest this often
        private const float CameraDistance = 12f, CameraPitch = 55f, CameraYaw = -30f;

        private static readonly (string Type, int Count)[] s_attack = { ("walker", 8), ("runner", 4), ("ram", 2) };
        private static readonly int[] s_sides = { 1, 5 };
        // One reward per category Sandbox can switch: Attack, Defence, For a few waves.
        private static readonly string[] s_rewards = { "tower_damage", "wall_health", "slow_units" };

        private SiegeDirector _director;
        private GridRenderer _grid;
        private SaveLoadPanel _panel;
        private string _demo;
        private string _logPath;
        private string _saveRoot;
        private readonly StringBuilder _log = new StringBuilder();

        /// <summary>Stage <paramref name="demo"/>; <paramref name="logPath"/> (absolute, or null) also gets the lines.</summary>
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
            string[] args = Environment.GetCommandLineArgs();
            string shot = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == ShotArgument) shot = args[i + 1];
                if (args[i] == SaveLoadPanel.SaveRootArgument) _saveRoot = args[i + 1];
            }
            for (int i = 0; i < SettleFrames; i++) yield return null;
            _panel = FindFirstObjectByType<SaveLoadPanel>();

            if (_demo != "rewards" && (string.IsNullOrEmpty(_saveRoot) || _panel == null || !_panel.Ready))
                Log("needs " + SaveLoadPanel.SaveRootArgument + " <folder> and a ready save panel");
            else if (_demo != "siege" && !_director.IsSandbox)
                Log("not a Sandbox run: launch with --mode sandbox");
            else
                switch (_demo)
                {
                    case "rewards": yield return Rewards(); break;
                    case "save": yield return Save(); break;
                    case "load": yield return Load(); break;
                    case "replay": yield return Replay(); break;
                    case "siege": yield return Siege(); break;
                    default: Log("unknown demo " + _demo); break;
                }
            Flush();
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

        private IEnumerator Rewards()
        {
            StageCastle();
            SetUp();
            yield return null;
            var list = FindFirstObjectByType<RewardListPanel>();
            if (list != null) list.Open();
            yield return null;
            Log("list open " + (list != null && list.IsOpen) + ", switched on " + SwitchedOn() +
                ", economy switch refused " + !_director.SwitchReward("interest", true));
        }

        private IEnumerator Save()
        {
            StageCastle();
            SetUp();
            yield return null;
            string problem = _panel.SaveScenarioNamed(ScenarioName);
            Log("saved " + Quote(ScenarioName) + ": " + (problem ?? "ok") + ", " + Describe() + ", castle " + CastleDigest());
            yield return null;
            _panel.OpenScenarios();
        }

        // AC-2: everything changed, then loaded back.
        private IEnumerator Load()
        {
            StageCastle();
            SetUp();
            yield return null;
            string setup = Describe();
            string castle = CastleDigest();
            string problem = _panel.SaveScenarioNamed(ScenarioName);
            Log("saved: " + (problem ?? "ok") + ", " + setup + ", castle " + castle);
            yield return null;

            SandboxAttack attack = _director.AttackSetup;
            foreach ((string type, int _) in s_attack) attack.SetCount(type, 0);
            attack.SetCount("brute", 3);
            attack.SetAnySide(true);
            foreach (string id in s_rewards) _director.SwitchReward(id, false);
            _director.SwitchReward("fire_rate", true);
            int removed = RemoveBlocks();
            yield return null;
            Log("changed: removed " + removed + " blocks, " + Describe() + ", castle " + CastleDigest());

            problem = _panel.LoadCastleFile(FileName());
            yield return null;
            Log("AC-2 loaded: " + (problem ?? "ok") + ", " + Describe() + ", castle " + CastleDigest() + " | setup and rewards match " +
                (Describe() == setup) + ", castle matches " + (CastleDigest() == castle));
        }

        // AC-2 / story 074 AC-2: the saved scenario attacks twice; run the stage again for a third and fourth, in a new process.
        private IEnumerator Replay()
        {
            var digests = new List<string>();
            for (int run = 1; run <= 2; run++)
            {
                string problem = _panel.LoadCastleFile(FileName());
                if (problem != null)
                {
                    Log("replay: " + problem + " (run the save stage first)");
                    yield break;
                }
                yield return null;
                Time.captureDeltaTime = FrameSeconds;
                if (!_director.StartAttack())
                {
                    Time.captureDeltaTime = 0f;
                    Log("replay: refused " + Quote(_director.LastStartRefusal));
                    yield break;
                }
                ulong hash = 14695981039346656037UL;
                int frames = 0;
                while (_director.AttackRunning && frames * FrameSeconds < AttackTimeoutSeconds)
                {
                    frames++;
                    if (frames % SampleFrames == 0) hash = Sample(hash);
                    yield return null;
                }
                Time.captureDeltaTime = 0f;
                if (_director.AttackRunning) _director.StopAttack();
                hash = Sample(hash);
                string digest = "frames " + frames + ", end " + _director.LastAttackEnd + ", killed " + _director.WalkersKilled +
                    ", pieces lost " + _director.PiecesLost + ", units left " + _director.UnitsLeft + ", keep held " +
                    _director.AttackSeconds.ToString("F2") + " s, trace " + hash.ToString("x16");
                digests.Add(digest);
                Log("attack " + run + " of " + Describe() + ": " + digest);
                if (run < 2) _director.ResetAttack();
                yield return null;
            }
            Log("AC-2 same attack twice " + (digests[0] == digests[1]));
        }

        // AC-3: the scenario file in Siege keeps only the castle and says so.
        private IEnumerator Siege()
        {
            if (_director.IsSandbox)
            {
                Log("siege: launch with --mode siege");
                yield break;
            }
            string problem = _panel.LoadCastleFile(FileName());
            _director.Placement.SetEditingAllowed(false); // no hover preview under a stray pointer
            yield return null;
            Log("AC-3 siege load: " + (problem ?? "ok") + ", castle " + CastleDigest() + ", rewards held " +
                (_director.Rewards != null ? _director.Rewards.Active.Count : 0) + ", attack setup " +
                (_director.AttackSetup == null ? "none" : "present") + ", climb limit " + _director.ClimbLimit);
            Frame(_grid.Data.Vertices[_director.Placement.VertexState.KeepVertex.VertexIndex]);
        }

        // ---- Staging -------------------------------------------------------------------------------------------------

        private static string FileName() => CastleSaveFile.SanitizeName(ScenarioName) + CastleSaveFile.JsonExtension;

        private void SetUp()
        {
            SandboxAttack setup = _director.AttackSetup;
            foreach ((string type, int count) in s_attack) setup.SetCount(type, count);
            foreach (int side in s_sides) setup.SetSide(side, true);
            foreach (string id in s_rewards) _director.SwitchReward(id, true);
        }

        private void StageCastle()
        {
            VertexCastleState castle = _director.Placement.VertexState;
            string typeId = null;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            int keep = castle.KeepVertex.VertexIndex;
            ClosedWallDemoStage.BuildRing(castle, typeId, ClosedWallDemoStage.Outline(_grid.Data, castle.Topology, keep, RingSteps), true);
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
        }

        // Take the top block off a few towers and walls, so a load has something to put back.
        private int RemoveBlocks()
        {
            VertexCastleState castle = _director.Placement.VertexState;
            var tops = new List<VertexAddress>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (block.Value.TypeId != castle.KeepTypeId &&
                    !castle.Contains(new VertexAddress(block.Key.VertexIndex, block.Key.Level + 1)))
                    tops.Add(block.Key);
            int removed = 0;
            for (int i = 0; i < tops.Count; i += 3)
                if (castle.TryRemove(tops[i])) removed++;
            return removed;
        }

        private void Frame(Vector2 point)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Scenario Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(point.x, 0.2f, point.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(CameraYaw, CameraPitch, CameraDistance);
        }

        // ---- Digests -------------------------------------------------------------------------------------------------

        // Block count and a hash of every block and water point, in a fixed order.
        private string CastleDigest()
        {
            VertexCastleState castle = _director.Placement.VertexState;
            var lines = new List<string>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                lines.Add(block.Key.VertexIndex + "/" + block.Key.Level + "/" + block.Value.TypeId + "/" + block.Value.ColorIndex);
            foreach (int water in castle.Water) lines.Add("water " + water);
            lines.Sort(StringComparer.Ordinal);
            ulong hash = 14695981039346656037UL;
            foreach (string line in lines) hash = Mix(hash, line);
            return lines.Count + " entries " + hash.ToString("x16");
        }

        // Every unit's type and place and every damaged piece's health, in an order that does not depend on collections.
        private ulong Sample(ulong hash)
        {
            var lines = new List<string>();
            foreach (Walker walker in _director.Spawner.Alive)
            {
                Vector3 at = walker.transform.position;
                lines.Add(walker.Stats.Type + " " + at.x.ToString("F3") + " " + at.z.ToString("F3"));
            }
            foreach (VertexAddress vertex in _director.Health.DamagedVertices)
                lines.Add(vertex.VertexIndex + "/" + vertex.Level + " " + _director.Health.HealthOf(vertex).ToString("F2"));
            lines.Sort(StringComparer.Ordinal);
            foreach (string line in lines) hash = Mix(hash, line);
            return hash;
        }

        private static ulong Mix(ulong hash, string text)
        {
            foreach (char c in text) hash = (hash ^ c) * 1099511628211UL; // FNV-1a
            return (hash ^ '\n') * 1099511628211UL;
        }

        private string Describe()
        {
            SandboxAttack setup = _director.AttackSetup;
            var text = new StringBuilder();
            foreach (string type in setup.Types)
                if (setup.CountOf(type) > 0) text.Append(setup.CountOf(type)).Append(' ').Append(type).Append(", ");
            var sides = new List<int>();
            setup.GetSides(sides);
            text.Append("from ");
            if (setup.AnySide) text.Append("any side");
            else for (int i = 0; i < sides.Count; i++) text.Append(i > 0 ? "+" : "").Append(SandboxAttack.SideLabel(sides[i]));
            return text.Append(", rewards ").Append(SwitchedOn()).ToString();
        }

        private string SwitchedOn()
        {
            var ids = new List<string>();
            if (_director.Rewards != null)
                foreach (ActiveReward reward in _director.Rewards.Active) ids.Add(reward.Def.Id);
            ids.Sort(StringComparer.Ordinal);
            return ids.Count == 0 ? "none" : string.Join(" ", ids);
        }

        private static string Quote(string text) => text == null ? "none" : "\"" + text + "\"";

        private void Log(string line)
        {
            string full = "EVIDENCE scenario-demo " + _demo + ": " + line;
            Debug.Log(full);
            _log.AppendLine(full);
        }

        private void Flush()
        {
            if (_logPath == null) return;
            try { File.AppendAllText(_logPath, _log.ToString()); }
            catch (Exception e) { Debug.LogWarning("scenario-demo: could not write " + _logPath + ": " + e.Message); }
            _log.Clear();
        }
    }
}
