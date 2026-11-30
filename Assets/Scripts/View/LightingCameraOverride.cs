using System.Collections;
using System.Globalization;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>
    /// Screenshot aid for <c>--lighting-camera yaw,pitch,distance</c>: a few frames after start, centres the orbit camera
    /// on the board and sets that view, for example to show the whole diorama on the Menu backdrop.
    /// </summary>
    public sealed class LightingCameraOverride : MonoBehaviour
    {
        private const int SettleFrames = 20;

        /// <summary>The raw argument text, three comma-separated numbers.</summary>
        public string Argument { get; set; }

        private IEnumerator Start()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
            string[] parts = (Argument ?? string.Empty).Split(',');
            var orbit = FindFirstObjectByType<OrbitCamera>();
            var grid = FindFirstObjectByType<GridRenderer>();
            if (orbit == null || parts.Length != 3) yield break;
            float[] v = new float[3];
            for (int i = 0; i < 3; i++)
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) yield break;
            if (grid != null) orbit.SetTarget(grid.transform);
            orbit.SetMinimumDistance(1f);
            orbit.SetView(v[0], v[1], v[2]);
        }
    }
}
