using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>
    /// Records the average frame time of each lighting state in a built player (art bible 8.2, 8.3). Runs with
    /// vsync and the frame cap off, holds each state for a warm-up and then a measured window, appends one CSV line
    /// per state to the output file, and quits.
    /// </summary>
    public sealed class LightingFrameTimeRecorder : MonoBehaviour
    {
        private const float WarmUpSeconds = 1.5f;

        private StateLightingController _controller;
        private float _seconds;
        private string _path;

        /// <summary>Start recording: each state is held for <paramref name="seconds"/> of measured time.</summary>
        public void Begin(StateLightingController controller, float seconds, string outputPath)
        {
            _controller = controller;
            _seconds = seconds;
            _path = outputPath;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSeconds(WarmUpSeconds);
            var report = new StringBuilder();
            report.AppendLine("scene,state,quality,resolution,avg_ms,max_ms,frames");
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            foreach (LightingProfile profile in _controller.Profiles.States)
            {
                _controller.ForceState(profile.Id, true);
                yield return new WaitForSeconds(WarmUpSeconds);
                float total = 0f, max = 0f;
                int frames = 0;
                while (total < _seconds)
                {
                    yield return null;
                    float dt = Time.unscaledDeltaTime;
                    total += dt;
                    if (dt > max) max = dt;
                    frames++;
                }
                bool constrained = profile.IsConstrained(_controller.Quality);
                report.AppendLine(string.Join(",", scene, profile.Id, constrained ? "constrained" : "full",
                    Screen.width + "x" + Screen.height,
                    (total / frames * 1000f).ToString("F3", CultureInfo.InvariantCulture),
                    (max * 1000f).ToString("F3", CultureInfo.InvariantCulture),
                    frames.ToString(CultureInfo.InvariantCulture)));
            }
            if (!string.IsNullOrEmpty(_path)) File.AppendAllText(_path, report.ToString());
            Debug.Log(report.ToString());
            Application.Quit();
        }
    }
}
