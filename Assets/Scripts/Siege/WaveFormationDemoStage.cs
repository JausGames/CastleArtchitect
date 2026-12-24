using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for story 075, started by <see cref="SiegeDirector"/> for
    /// <c>--wave-formation-demo one-column|three-groups|sides-override &lt;screenshot path&gt;</c>. It stages the fixed castle of
    /// <see cref="WaveReplayStage.StageCastle"/>, fixes the frame time so every run steps the same, plans the Build path preview for a wave
    /// of walkers as one column (from any side) or as three groups on sides 0, 2 and 4, and captures it to the screenshot path
    /// (<c>sides-override</c>: the same three-group wave with sides 1, 3 and 5 set from outside, AC-3). It then
    /// starts that wave and, a few game seconds in, captures a second shot with the walkers on the field (the path with <c>-wave</c> before
    /// its extension). A log next to the screenshot (<c>.txt</c>) holds the routes drawn and, per group, its side, its spawn point and the
    /// time of its first spawn. Quits the player when done.
    /// </summary>
    public sealed class WaveFormationDemoStage : MonoBehaviour
    {
        /// <summary>The launch argument; the next two arguments are the demo name and the screenshot path.</summary>
        public const string Argument = "--wave-formation-demo";

        private const float FrameTime = 0.02f;            // fixed step: 50 frames a game second
        private const int SettleFrames = 5;
        private const int WaveShotFrames = 200;           // the second shot is taken 4 game seconds after the wave starts
        private const int Walkers = 9;                    // three to each group of the three-group wave
        private const float SpawnRate = 1.5f;
        private static readonly int[] ThreeSides = { 0, 2, 4 };
        private static readonly int[] OutsideSides = { 1, 3, 5 }; // set over the wave's own formation (AC-3)
        private const float BoardDistance = 17f, BoardYaw = 0f, BoardPitch = 70f; // the whole board from above

        private SiegeDirector _director;
        private string _demo, _shotPath;
        private readonly StringBuilder _log = new StringBuilder();

        /// <summary>Stage <paramref name="demo"/> and capture to <paramref name="shotPath"/>.</summary>
        public void Begin(SiegeDirector director, string demo, string shotPath)
        {
            _director = director;
            _demo = demo;
            _shotPath = shotPath;
            Application.runInBackground = true;
            Time.captureDeltaTime = FrameTime;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            WaveFormation formation = _demo != "one-column"
                ? WaveFormation.FromSides(ThreeSides, _director.Waves.FormationWindow)
                : WaveFormation.Column;
            var wave = new WaveDefinition(new[] { new WaveGroup("walker", Walkers) }, SpawnRate, formation);
            WaveReplayStage.StageCastle(_director);
            _director.ShowNextWaveForDemo(wave);
            if (_demo == "sides-override") SetSidesFromOutside(wave);
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            Frame(_director.BoardSides.Centre);
            for (int i = 0; i < SettleFrames; i++) yield return null;

            PathPreviewView preview = _director.PathPreview;
            _log.AppendLine($"wave formation demo \"{_demo}\": {Walkers} walkers at {SpawnRate}/s, {formation.Groups.Count} group(s), " +
                $"window {formation.Window}s, frame time {FrameTime}");
            _log.AppendLine($"preview: {preview.DrawnRoutes} route(s), sides [{string.Join(",", preview.DrawnSides)}], " +
                $"stamps [{string.Join(",", preview.StampVertices)}]");
            yield return Shot(_shotPath);

            if (!_director.StartWaveForDemo(wave))
            {
                _log.AppendLine("the wave did not start: " + _director.LastStartRefusal);
                Finish();
                yield break;
            }
            var seen = new HashSet<Walker>();
            var sidesSeen = new HashSet<int>();
            for (int frame = 0; frame < WaveShotFrames; frame++)
            {
                yield return null;
                foreach (Walker walker in _director.Spawner.Alive)
                {
                    if (!seen.Add(walker)) continue;
                    int side = _director.Spawner.SideOf(walker);
                    if (!sidesSeen.Add(side)) continue;
                    int spawn = _director.PathFor(walker.Stats, side).Steps[0].VertexIndex;
                    Vector2 point = data.Vertices[spawn];
                    _log.AppendLine($"group from side {(side == BoardSides.Any ? "any" : side.ToString())}: spawn point {spawn} " +
                        $"({point.x:F2}, {point.y:F2}, on side {_director.BoardSides.SideOf(spawn)}), first spawn at {frame * FrameTime:F2}s");
                }
            }
            _log.AppendLine($"after {WaveShotFrames * FrameTime:F1}s: {_director.Spawner.Alive.Count} on the field, {_director.Spawner.Unspawned} to spawn");
            yield return Shot(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_shotPath)),
                Path.GetFileNameWithoutExtension(_shotPath) + "-wave" + Path.GetExtension(_shotPath)));
            Finish();
        }

        // AC-3: sides set from outside replace the wave's own, clearing them gives the wave's own back, and a bad side changes nothing.
        private void SetSidesFromOutside(WaveDefinition wave)
        {
            var sides = new List<int>();
            bool set = _director.TrySetAttackSides(OutsideSides, out string reason);
            _director.GetNextWaveSides(sides);
            _log.AppendLine($"wave's own sides [{string.Join(",", ThreeSides)}]; set from outside [{string.Join(",", OutsideSides)}]: " +
                $"{(set ? "accepted" : "refused: " + reason)}; next wave comes from [{string.Join(",", sides)}]");
            _director.TrySetAttackSides(null, out _);
            _director.GetNextWaveSides(sides);
            _log.AppendLine($"cleared: next wave comes from [{string.Join(",", sides)}]");
            _director.TrySetAttackSides(OutsideSides, out _);
            bool bad = _director.TrySetAttackSides(new[] { 1, 6 }, out reason);
            _director.GetNextWaveSides(sides);
            _log.AppendLine($"set [1,6]: {(bad ? "accepted" : "refused: " + reason)}; next wave still comes from [{string.Join(",", sides)}]");
        }

        private void Finish()
        {
            string logPath = Path.ChangeExtension(Path.GetFullPath(_shotPath), ".txt");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            File.WriteAllText(logPath, _log.ToString());
            Debug.Log("[wave-formation-demo] written " + logPath + "\n" + _log);
            Application.Quit();
        }

        private static IEnumerator Shot(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            for (int i = 0; i < SettleFrames; i++) yield return null; // the file is written after the frame
        }

        private static void Frame(Vector2 centre)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            GridRenderer grid = FindFirstObjectByType<GridRenderer>();
            var focus = new GameObject("Wave Formation Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(centre.x, 0f, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(4f);
            orbit.SetView(BoardYaw, BoardPitch, BoardDistance);
        }
    }
}
