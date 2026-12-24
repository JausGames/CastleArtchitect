using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 074 tuning aid: over each unit on the field, its distraction as a small label: top score / threshold, then "raid" while it
    /// raids, "cool 3.2" (seconds left) while it cools down, "never" for a unit that never diverts. Added by the
    /// <see cref="SiegeDirector"/> only for the launch argument <c>--distraction-overlay</c> (and by the <c>overlay</c> demo of
    /// <see cref="DistractionCheckStage"/>); off by default. IMGUI, so it costs nothing when absent.
    /// </summary>
    public sealed class DistractionOverlay : MonoBehaviour
    {
        /// <summary>The launch argument that adds the overlay.</summary>
        public const string Argument = "--distraction-overlay";

        // Layout of the debug labels, in screen pixels and world units; not gameplay values.
        private const float LabelWidth = 120f, LabelHeight = 20f, LiftAboveUnit = 0.25f;
        private const int FontSize = 12;

        private SiegeDirector _director;
        private GUIStyle _style;

        /// <summary>Show the overlay for the units of <paramref name="director"/>'s spawner.</summary>
        public void Begin(SiegeDirector director) => _director = director;

        private void OnGUI()
        {
            if (_director == null || _director.Spawner == null) return;
            Camera view = Camera.main;
            if (view == null) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { fontSize = FontSize, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            foreach (Walker unit in _director.Spawner.Alive)
            {
                DistractionScore score = unit.Distraction;
                if (score == null) continue;
                Vector3 screen = view.WorldToScreenPoint(unit.transform.position + Vector3.up * LiftAboveUnit);
                if (screen.z <= 0f) continue; // behind the camera
                var rect = new Rect(screen.x - LabelWidth * 0.5f, Screen.height - screen.y - LabelHeight, LabelWidth, LabelHeight);
                GUI.Label(rect, Describe(score), _style);
            }
        }

        private static string Describe(DistractionScore score)
        {
            if (score.Threshold <= 0f) return "never";
            float top = score.TopScore(out _);
            string state = score.IsRaiding ? " raid" : score.InCooldown ? $" cool {score.CooldownLeft:F1}" : "";
            return $"{top:F2}/{score.Threshold:F2}{state}";
        }
    }
}
