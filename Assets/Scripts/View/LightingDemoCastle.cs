using System.Collections;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>
    /// Screenshot aid for <c>--lighting-castle</c>: builds a small walled castle (ring wall with a gate gap, corner
    /// towers, inner houses) around the keep and frames the orbit camera on it, so each lighting state has something
    /// to light. Uses the normal placement rules; cells the rules refuse are skipped.
    /// </summary>
    public sealed class LightingDemoCastle : MonoBehaviour
    {
        private const float RingRadius = 2.1f;
        private const float RingHalfWidth = 0.27f;
        private const float GateHalfAngle = 16f;
        private const float GateAngle = -90f;
        private const int WallLayers = 2;
        private const float CameraYaw = 35f;
        private const float CameraPitch = 38f;
        private const float CameraDistance = 8.5f;

        private IEnumerator Start()
        {
            var placement = FindFirstObjectByType<BlockPlacementController>();
            var grid = FindFirstObjectByType<GridRenderer>();
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (placement == null || grid == null) yield break;
            while (placement.State == null) yield return null;
            yield return null;

            CastleState castle = placement.State;
            GridData data = grid.Data;
            string typeId = null;
            foreach (BlockDefinition definition in placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            // The gallery parks the keep on the board border; bring it to the middle so the ring fits on the board.
            if (Centre(data, castle.KeepCell.QuadIndex).magnitude > RingRadius)
                castle.TryPlace(new CellAddress(Nearest(data, Vector2.zero), 0), castle.KeepTypeId);
            Vector2 keep = Centre(data, castle.KeepCell.QuadIndex);

            var towerQuads = new int[4];
            var towerBest = new float[] { 999f, 999f, 999f, 999f };
            for (int quad = 0; quad < data.Quads.Count; quad++)
            {
                Vector2 offset = Centre(data, quad) - keep;
                float ringError = Mathf.Abs(offset.magnitude - RingRadius);
                if (ringError > RingHalfWidth) continue;
                float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(angle, GateAngle)) < GateHalfAngle) continue;
                for (int layer = 0; layer < WallLayers; layer++)
                    castle.TryPlace(new CellAddress(quad, layer), typeId, quad % 4);
                for (int t = 0; t < 4; t++)
                {
                    float error = Mathf.Abs(Mathf.DeltaAngle(angle, 45f + 90f * t)) + ringError * 20f;
                    if (error < towerBest[t]) { towerBest[t] = error; towerQuads[t] = quad; }
                }
            }
            foreach (int quad in towerQuads)
                for (int layer = WallLayers; layer < castle.MaximumHeightSteps; layer++)
                    castle.TryPlace(new CellAddress(quad, layer), typeId, 1);

            // Inner houses: a quad and one neighbour at fixed offsets from the keep, the neighbour two blocks high.
            Vector2[] houseOffsets = { new Vector2(-1.0f, 0.5f), new Vector2(0.9f, 0.7f), new Vector2(0.2f, -1.1f) };
            for (int h = 0; h < houseOffsets.Length; h++)
            {
                int quad = Nearest(data, keep + houseOffsets[h]);
                castle.TryPlace(new CellAddress(quad, 0), typeId, 2 + h % 2);
                int next = castle.Topology.GetNeighbor(quad, h % 4);
                if (next >= 0 && (Centre(data, next) - keep).magnitude < RingRadius - 0.5f)
                {
                    castle.TryPlace(new CellAddress(next, 0), typeId, 2 + h % 2);
                    castle.TryPlace(new CellAddress(next, 1), typeId, 2 + h % 2);
                }
            }

            if (orbit == null) yield break;
            var focus = new GameObject("Lighting Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(keep.x, 0.3f, keep.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(4f);
            orbit.SetView(CameraYaw, CameraPitch, CameraDistance);
        }

        private static Vector2 Centre(GridData data, int quad)
        {
            Vector2 sum = Vector2.zero;
            foreach (int vertex in data.Quads[quad]) sum += data.Vertices[vertex];
            return sum * 0.25f;
        }

        private static int Nearest(GridData data, Vector2 point)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int quad = 0; quad < data.Quads.Count; quad++)
            {
                float distance = (Centre(data, quad) - point).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = quad; }
            }
            return best;
        }
    }
}
