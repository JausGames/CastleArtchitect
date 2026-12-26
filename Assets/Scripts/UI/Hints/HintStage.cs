using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Story 064 evidence (<c>--hint &lt;id&gt;</c>, added by <see cref="HintDirector"/>): once the tile has held still it
    /// logs one <c>EVIDENCE hint</c> line with the tile, its target and any panel it overlaps, and again if they move.
    /// A capture hook only.
    /// </summary>
    public sealed class HintStage : MonoBehaviour
    {
        private const int SettledFrames = 30;

        private HintDirector _hints;
        private Rect _tile;
        private Rect? _target;
        private int _still;

        /// <summary>Watch the tile of <paramref name="hints"/>.</summary>
        public void Begin(HintDirector hints) => _hints = hints;

        private void LateUpdate()
        {
            if (_hints.LastId == null) return;
            if (_hints.LastTile != _tile || _hints.LastTarget != _target)
            {
                _tile = _hints.LastTile;
                _target = _hints.LastTarget;
                _still = 0;
                return;
            }
            if (++_still != SettledFrames) return;

            var overlaps = new List<string>();
            for (int i = 0; i < _hints.LastPanels.Count; i++)
                if (_tile.Overlaps(_hints.LastPanels[i])) overlaps.Add(_hints.LastPanelNames[i]);
            Debug.Log("EVIDENCE hint " + _hints.LastId + ": screen " + Screen.width + "x" + Screen.height + ", scale " +
                ClayUi.UserScale.ToString(CultureInfo.InvariantCulture) + ", tile " +
                (_tile.height > 0f ? Describe(_tile) : "none (blocked, or no room)") + ", target " +
                (_target.HasValue ? Describe(_target.Value) : "none") + ", overlaps " +
                (overlaps.Count == 0 ? "none" : string.Join(", ", overlaps)));
        }

        private static string Describe(Rect r) =>
            string.Format(CultureInfo.InvariantCulture, "({0:0},{1:0} {2:0}x{3:0})", r.x, r.y, r.width, r.height);
    }
}
