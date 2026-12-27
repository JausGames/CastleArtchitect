using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Evidence for story 084, started by <see cref="SiegeDirector"/> for <c>--wave-generator-demo &lt;output folder&gt;</c> (Siege; add
    /// <c>--seed n</c> for another run seed than the scene's). It stages the fixed castle of <see cref="WaveReplayStage.StageCastle"/>,
    /// writes waves 1 to 30 of the run to <c>waves.txt</c> (the same seed writes the same bytes), captures the Build HUD with the
    /// next-wave panel before an ordinary wave (<c>preview-ordinary.png</c>) and before a boss wave (<c>preview-boss.png</c>), starts
    /// that boss wave and captures it a few game seconds in (<c>boss-wave.png</c>). Quits the player when done.
    /// </summary>
    public sealed class WaveGeneratorDemoStage : MonoBehaviour
    {
        /// <summary>The launch argument; the next argument is the output folder.</summary>
        public const string Argument = "--wave-generator-demo";

        private const int LoggedWaves = 30;
        private const int OrdinaryWave = 7;               // five types, one health step past the preset
        private const int BossWave = 10;                  // the second boss: three groups, six types
        private const float FrameTime = 0.02f;            // fixed step: 50 frames a game second
        private const int SettleFrames = 5;
        private const int BossShotFrames = 300;           // the boss wave is captured 6 game seconds in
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
            if (_director.Generator == null)
            {
                Debug.LogWarning("[wave-generator-demo] needs a Siege run with the endless block in the wave data file.");
                Application.Quit();
                yield break;
            }
            Directory.CreateDirectory(_folder);
            WaveReplayStage.StageCastle(_director);
            Frame(_director.BoardSides.Centre);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            WriteWaves();

            yield return Preview(OrdinaryWave, "preview-ordinary.png");
            yield return Preview(BossWave, "preview-boss.png");

            WaveDefinition previewed = _director.NextWaveDefinition;
            if (!_director.StartWave())
            {
                Debug.LogWarning("[wave-generator-demo] the boss wave did not start: " + _director.LastStartRefusal);
                Application.Quit();
                yield break;
            }
            for (int i = 0; i < BossShotFrames; i++) yield return null;
            Debug.Log("[wave-generator-demo] wave " + BossWave + ": previewed " + previewed.EnemyCount + " units in " +
                previewed.Formation.Groups.Count + " group(s); after " + (BossShotFrames * FrameTime) + "s " +
                _director.Spawner.Alive.Count + " on the field, " + _director.Spawner.Unspawned + " to spawn, " +
                _director.WalkersKilled + " killed");
            yield return Shot("boss-wave.png");
            Application.Quit();
        }

        private IEnumerator Preview(int wave, string file)
        {
            _director.SkipToWaveForDemo(wave);
            for (int i = 0; i < SettleFrames; i++) yield return null; // the panel and the path preview follow
            yield return Shot(file);
        }

        // One line a wave, invariant numbers and no timestamps: two runs of one seed write the same file.
        private void WriteWaves()
        {
            var log = new StringBuilder();
            log.Append("seed ").Append(Number(_director.Run.Seed)).Append(", waves 1 to ").Append(Number(LoggedWaves)).Append('\n');
            for (int number = 1; number <= LoggedWaves; number++)
            {
                GeneratedWave wave = _director.Generator.Generate(number);
                WaveDefinition arriving = wave.Arriving(side => _director.IsSideReachable(side, out _), _director.Waves.FormationWindow);
                log.Append("wave ").Append(Number(number)).Append(wave.Boss ? " BOSS" : "").Append(':');
                foreach (string type in UnitRoster.TypeNames)
                {
                    int count = 0;
                    foreach (WaveGroup group in wave.Mix)
                        if (group.Type == type) count += group.Count;
                    log.Append(' ').Append(type).Append(' ').Append(Number(count)).Append(',');
                }
                log.Append(" units ").Append(Number(arriving.EnemyCount))
                    .Append(" (uncapped ").Append(wave.UncappedCount.ToString("0", CultureInfo.InvariantCulture)).Append(')')
                    .Append(", rate ").Append(Decimal(wave.SpawnRate))
                    .Append(", health x").Append(Decimal(wave.HealthFactor))
                    .Append(", damage x").Append(Decimal(wave.DamageFactor))
                    .Append(", groups ").Append(Number(arriving.Formation.Groups.Count)).Append(", sides");
                foreach (FormationGroup group in arriving.Formation.Groups)
                    log.Append(' ').Append(group.Side == BoardSides.Any ? "any" : Number(group.Side));
                log.Append('\n');
            }
            string path = Path.Combine(_folder, "waves.txt");
            File.WriteAllText(path, log.ToString());
            Debug.Log("[wave-generator-demo] written " + path);
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Decimal(float value) => value.ToString("0.000", CultureInfo.InvariantCulture);

        private IEnumerator Shot(string file)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, file));
            for (int i = 0; i < SettleFrames; i++) yield return null; // the file is written after the frame
        }

        private static void Frame(Vector2 centre)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            GridRenderer grid = FindFirstObjectByType<GridRenderer>();
            var focus = new GameObject("Wave Generator Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(centre.x, 0f, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(4f);
            orbit.SetView(BoardYaw, BoardPitch, BoardDistance);
        }
    }
}
