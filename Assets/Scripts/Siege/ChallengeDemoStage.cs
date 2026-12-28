using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Evidence for story 085, started by <see cref="SiegeDirector"/> for <c>--challenge-demo &lt;output folder&gt;</c> (Siege; add
    /// <c>--seed n</c> for another run seed, <c>--ui-gallery-scale 150</c> for another UI scale). It stages the fixed castle of
    /// <see cref="WaveReplayStage.StageCastle"/> with a house cluster added, so all three challenges can be drawn, then:
    /// captures the Build HUD before boss wave 5 (<c>preview.png</c>); plays wave 5 killing every unit as it appears and captures
    /// Review (<c>review-met.png</c>); plays boss wave 10, breaks the tower or house its challenge guards, ends the wave with
    /// units left and captures Review (<c>review-missed.png</c>). Logs each draw, outcome and the credits before and after, then
    /// quits. The run save and best score it writes are its own (<see cref="SiegeDirector.RunSaveStore"/>), not the player's.
    /// </summary>
    public sealed class ChallengeDemoStage : MonoBehaviour
    {
        /// <summary>The launch argument; the next argument is the output folder.</summary>
        public const string Argument = "--challenge-demo";

        private const string ScaleArgument = "--ui-gallery-scale";
        private const int MetWave = 5;             // the first boss wave
        private const int MissedWave = 10;         // the second
        private const float FrameTime = 0.05f;     // fixed step: 20 frames a game second
        private const int SettleFrames = 10;
        private const int MaxWaveFrames = 4000;    // 200 game seconds: a wave past this is stuck
        private const float BoardDistance = 17f, BoardYaw = 0f, BoardPitch = 70f; // the whole board from above

        private SiegeDirector _director;
        private string _folder;

        /// <summary>Stage the evidence into <paramref name="folder"/>.</summary>
        public void Begin(SiegeDirector director, string folder)
        {
            _director = director;
            _folder = Path.GetFullPath(folder);
            Application.runInBackground = true;
            Time.captureDeltaTime = FrameTime;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (_director.Generator == null || _director.Ledger == null || !_director.Ledger.Economy.HasChallenges)
            {
                Quit("needs a Siege run with the endless waves and the challenges settings.");
                yield break;
            }
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == ScaleArgument && int.TryParse(args[i + 1], out int percent)) ClayUi.UserScale = percent / 100f;
            ClayUi.ReduceMotion = true; // panels are in place when a shot is taken
            Directory.CreateDirectory(_folder);
            WaveReplayStage.StageCastle(_director);
            StageHouses();
            Frame(_director.BoardSides.Centre);

            if (!_director.SkipToWaveForDemo(MetWave))
            {
                Quit("could not skip to wave " + MetWave);
                yield break;
            }
            for (int i = 0; i < SettleFrames; i++) yield return null;
            Log("seed " + _director.Run.Seed + ", wave " + MetWave + " preview: challenge " + Drawn());
            yield return Shot("preview.png");

            // Met: every unit is killed as it appears, so nothing is lost and the timer is far from over.
            int before = _director.Ledger.Credits;
            if (!_director.StartWave())
            {
                Quit("wave " + MetWave + " did not start: " + _director.LastStartRefusal);
                yield break;
            }
            for (int frame = 0; frame < MaxWaveFrames && _director.Phases.Current == GamePhase.Test; frame++)
            {
                foreach (Walker walker in new List<Walker>(_director.Spawner.Alive)) walker.Kill();
                yield return null;
            }
            yield return Report(MetWave, before, "review-met.png");

            if (!_director.Continue() || !_director.SkipToWaveForDemo(MissedWave))
            {
                Quit("could not continue to wave " + MissedWave);
                yield break;
            }
            for (int i = 0; i < SettleFrames; i++) yield return null;
            ChallengeKind? next = _director.NextChallenge;
            Log("wave " + MissedWave + " preview: challenge " + Drawn());

            // Missed: the guarded tower or house is destroyed, and the wave ends with its units not killed.
            before = _director.Ledger.Credits;
            if (!_director.StartWave())
            {
                Quit("wave " + MissedWave + " did not start: " + _director.LastStartRefusal);
                yield break;
            }
            yield return null;
            if (next == ChallengeKind.LoseNoTower) Break(CellShape.Tower);
            else if (next == ChallengeKind.LoseNoHouse) Break(CellShape.House);
            yield return null;
            _director.EndWaveForDemo();
            yield return Report(MissedWave, before, "review-missed.png");
            Quit(null);
        }

        private IEnumerator Report(int wave, int before, string file)
        {
            _director.PickerHidden = true; // the reward picker would cover the board
            for (int i = 0; i < SettleFrames; i++) yield return null;
            ChallengeResult? result = _director.LastChallenge;
            Log("wave " + wave + ": phase " + _director.Phases.Current + ", " +
                (result.HasValue ? result.Value.Kind + (result.Value.Met ? " met, bonus " : " missed, bonus ") + result.Value.Bonus
                    : "no challenge result") +
                ", credits " + before + " -> " + _director.Ledger.Credits + " (income and bonus)");
            yield return Shot(file);
        }

        // One ground point away from the walls with all its neighbours: the point in the middle is a house.
        private void StageHouses()
        {
            VertexCastleState castle = _director.Placement.VertexState;
            string typeId = null;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            foreach (int spot in CreditsDemoStage.LoneSpots(castle))
            {
                int[] neighbours = castle.Topology.GetVertexNeighbors(spot);
                if (neighbours.Length < VertexClassifier.MinimumHouseNeighbors) continue;
                var edits = new List<VertexEdit> { VertexEdit.Place(new VertexAddress(spot, 0), typeId, 0) };
                foreach (int next in neighbours) edits.Add(VertexEdit.Place(new VertexAddress(next, 0), typeId, 0));
                castle.ApplyEdits(edits);
                // Story 081: a cluster that closes the staged castle's gate would refuse Test; take it back and try the next spot.
                if (castle.Classify(new VertexAddress(spot, 0)) == CellShape.House && !GateRule.Compute(castle).NeedsGate) return;
                var undo = new List<VertexEdit>();
                foreach (VertexEdit edit in edits) undo.Add(VertexEdit.Remove(edit.Vertex));
                castle.ApplyEdits(undo);
            }
            Log("no spot makes a house");
        }

        // The first ground block of the shape, in grid order, takes all its health.
        private void Break(CellShape shape)
        {
            VertexCastleState castle = _director.Placement.VertexState;
            var found = new List<int>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (block.Key.Level == 0 && castle.Classify(block.Key) == shape) found.Add(block.Key.VertexIndex);
            if (found.Count == 0)
            {
                Log("no ground " + shape + " to destroy");
                return;
            }
            found.Sort();
            var target = new VertexAddress(found[0], 0);
            _director.Health.Damage(target, _director.Health.MaxHealthOf(target));
            Log("destroyed the " + shape + " at point " + target.VertexIndex);
        }

        private string Drawn() => _director.NextChallenge.HasValue ? _director.NextChallenge.Value.ToString() : "none";

        private IEnumerator Shot(string file)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, file));
            for (int i = 0; i < SettleFrames; i++) yield return null; // the file is written after the frame
        }

        private static void Frame(Vector2 centre)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            GridRenderer grid = FindFirstObjectByType<GridRenderer>();
            if (orbit == null || grid == null) return;
            var focus = new GameObject("Challenge Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(centre.x, 0f, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(4f);
            orbit.SetView(BoardYaw, BoardPitch, BoardDistance);
        }

        private static void Log(string line) => Debug.Log("[challenge-demo] " + line);

        /// <summary>Where the demo keeps its own run save or best score (<paramref name="name"/>), never the player's.</summary>
        internal static string DemoFile(string name) => Path.Combine(Application.temporaryCachePath, name);

        /// <summary>The demo's run save.</summary>
        internal const string RunFile = "challenge-demo-run.json";

        /// <summary>The demo's best score.</summary>
        internal const string BestFile = "challenge-demo-best.json";

        // Its own files go with it, so the next demo starts from no save and no best (the same "new best" in every run).
        private static void Quit(string why)
        {
            if (why != null) Debug.LogWarning("[challenge-demo] " + why);
            foreach (string file in new[] { RunFile, BestFile })
                try { File.Delete(DemoFile(file)); }
                catch (IOException e) { Debug.LogWarning("[challenge-demo] could not delete " + file + ": " + e.Message); }
            Application.Quit();
        }
    }
}
