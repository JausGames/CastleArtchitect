using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Replay aid for story 071 AC-1, started by <see cref="SiegeDirector"/> for <c>--wave-replay &lt;log path&gt;</c>. It stages one
    /// fixed castle (a band of walls two points thick round the keep, with towers on some of its points and one gate through it), fixes the frame time so
    /// every run steps the same, plays the waves in order without repairs (the preset's; the generated ones of story 084 in Siege),
    /// and writes for each wave its outcome, frames,
    /// kills, blocks lost and keep health, with the frame of every kill and every destroyed block. Two runs of the same code and
    /// data write the same file; a change that alters play changes it. Quits the player when done.
    /// </summary>
    public sealed class WaveReplayStage : MonoBehaviour
    {
        /// <summary>The launch argument; the next argument is the log path.</summary>
        public const string Argument = "--wave-replay";

        private const float FrameTime = 0.02f;       // fixed step: 50 frames a game second
        private const int RingDistance = 3;          // the band is this many grid steps from the keep, and one more
        private const int TowerEvery = 5;            // every fifth outer band point carries a tower
        private const int TowerBlocksAbove = 2;      // blocks stacked on a tower's wall point
        private const int MaxWaveFrames = 30000;     // ten game minutes: a wave past this is logged as stuck
        private const int MaxWavesPlayed = 10;       // lost waves repeat; stop after this many waves in all

        private SiegeDirector _director;
        private string _logPath;
        private readonly StringBuilder _log = new StringBuilder();
        private int _frame;

        /// <summary>Stage the castle and play the waves, writing to <paramref name="logPath"/>.</summary>
        public void Begin(SiegeDirector director, string logPath)
        {
            _director = director;
            _logPath = logPath;
            Application.runInBackground = true;
            Time.captureDeltaTime = FrameTime;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            VertexCastleState castle = _director.Placement.VertexState;
            StageCastle(_director);
            for (int i = 0; i < 5; i++) yield return null; // the views and the path settle
            _log.AppendLine($"castle: {castle.Blocks.Count()} blocks, keep health {_director.Health.KeepHealth:F2}, frame time {FrameTime}, " +
                $"closed without gate {_director.ClosedWithoutGate}");
            _director.Health.VertexDestroyed += vertex => _log.AppendLine($"  frame {_frame}: destroyed {vertex.VertexIndex}/{vertex.Level}");
            _director.Spawner.EnemyRemoved += (walker, reason) => _log.AppendLine($"  frame {_frame}: {reason}");

            for (int played = 0; played < MaxWavesPlayed; played++)
            {
                int wave = _director.WaveIndex;
                if (!_director.StartWave())
                {
                    _log.AppendLine($"wave {wave + 1}: refused to start");
                    break;
                }
                _frame = 0;
                _log.AppendLine($"wave {wave + 1}:");
                while (_director.Phases.Current == GamePhase.Test && _frame < MaxWaveFrames)
                {
                    yield return null;
                    _frame++;
                }
                bool lost = _director.EndState == SiegeEndState.WaveLost;
                bool runOver = _director.EndState == SiegeEndState.RunOver; // story 082: the keep fell in endless Siege, the run is over
                _log.AppendLine($"wave {wave + 1} end: {(_frame >= MaxWaveFrames ? "STUCK" : runOver ? "run over" : lost ? "lost" : "cleared")} after {_frame} frames, " +
                    $"kills {_director.WalkersKilled}, blocks lost {_director.PiecesLost}, breaches [{string.Join(",", _director.BreachShapes)}], " +
                    $"keep health {_director.Health.KeepHealth:F2}, blocks left {castle.Blocks.Count()}");
                if (_frame >= MaxWaveFrames) break;
                if (_director.EndState == SiegeEndState.RunWon || runOver) break;
                if (lost) _director.AcknowledgeLoss();
                else _director.Continue();
                yield return null;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[wave-replay] written " + _logPath);
            Application.Quit();
        }

        /// <summary>The fixed castle the replay and the unit stages (story 072) use: see below.</summary>
        // The band: grid points RingDistance and RingDistance + 1 steps from the keep, off the map border; then towers on every
        // TowerEvery-th outer point, in grid order, so the same grid always gives the same castle. Story 081: a closed wall needs a
        // gate, so one passage stays open, the first outer point (grid order, no tower on it) and an inner band point beside it.
        public static void StageCastle(SiegeDirector director)
        {
            string typeId = null;
            VertexCastleState castle = director.Placement.VertexState;
            foreach (BlockDefinition definition in director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            int keep = castle.KeepVertex.VertexIndex;
            var distance = new Dictionary<int, int> { { keep, 0 } };
            var frontier = new Queue<int>();
            frontier.Enqueue(keep);
            var band = new List<int>();
            var outer = new List<int>();
            while (frontier.Count > 0)
            {
                int vertex = frontier.Dequeue();
                if (distance[vertex] >= RingDistance + 1) continue;
                foreach (int next in castle.Topology.GetVertexNeighbors(vertex))
                {
                    if (distance.ContainsKey(next)) continue;
                    distance[next] = distance[vertex] + 1;
                    frontier.Enqueue(next);
                    if (distance[next] < RingDistance || castle.Topology.IsBorderVertex(next) || castle.IsRock(next)) continue;
                    band.Add(next);
                    if (distance[next] == RingDistance + 1) outer.Add(next);
                }
            }
            var edits = new List<VertexEdit>();
            outer.Sort();
            var towers = new HashSet<int>();
            for (int i = 0; i < outer.Count; i += TowerEvery) towers.Add(outer[i]);
            var gate = new HashSet<int>(GatePassage(castle, band, outer, towers, distance));
            if (gate.Count == 0) Debug.LogError("[wave-replay] no passage through the band makes a gate");
            foreach (int vertex in band)
                if (!gate.Contains(vertex)) edits.Add(VertexEdit.Place(new VertexAddress(vertex, 0), typeId, 0));
            for (int i = 0; i < outer.Count; i += TowerEvery) // grid order, as before the gate
                for (int level = 1; level <= TowerBlocksAbove; level++)
                    edits.Add(VertexEdit.Place(new VertexAddress(outer[i], level), typeId, 0));
            castle.ApplyEdits(edits);
        }

        // The two band points left open as the gate: the first outer point, in grid order, with no tower and an inner band point
        // beside it, and that inner point. Empty when no outer point has one.
        private static int[] GatePassage(VertexCastleState castle, List<int> band, List<int> outer, HashSet<int> towers,
            Dictionary<int, int> distance)
        {
            var inBand = new HashSet<int>(band);
            foreach (int point in outer)
            {
                if (towers.Contains(point)) continue;
                foreach (int next in castle.Topology.GetVertexNeighbors(point))
                    if (inBand.Contains(next) && distance[next] == RingDistance) return new[] { point, next };
            }
            return new int[0];
        }
    }
}
