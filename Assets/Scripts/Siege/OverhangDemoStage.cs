using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for story 040 (AC-12), started by <see cref="SiegeDirector"/> for
    /// <c>--overhang-demo bridge|bridge-below|overhang|aqueduct|collapse</c> (story 043: <c>bridge-below</c> looks up at the span from the ground, which the orbit camera cannot). Builds the layout through the normal edit path
    /// (<see cref="VertexCastleState.ApplyEdits"/>, so the support rule applies) and frames the orbit camera on it.
    /// With <c>--siege-phase test</c> the wave starts after the layout stands; <c>collapse</c> starts a wave itself after a
    /// delay and destroys one ground column through the health model, so the blocks it held fall.
    /// </summary>
    public sealed class OverhangDemoStage : MonoBehaviour
    {
        private const int BridgePoints = 6;      // two ends plus four interior points: the 2N span that needs no column
        private const int OverhangPoints = 10;   // a base point and a long cantilever
        private const int AqueductPoints = 11;   // two towers and nine interior points per tier
        private const int AqueductTierGap = 2;   // levels between tiers: tier levels 1, 3, 5
        private const float OverhangRowOffset = -2f, AqueductRowOffset = 2.5f;
        private const float CollapseDelaySeconds = 2f;
        private const int BridgePathIndex = 5;     // path step the bridge crosses: walkers arrive within seconds
        private const float SideOnYaw = 0f;
        private const float BelowCameraDistance = 1.1f, BelowCameraHeight = 0.1f, BelowLookHeight = 0.45f; // bridge-below
        private const float CameraYaw = 25f, CameraPitch = 35f, CameraDistance = 7f;

        private SiegeDirector _director;
        private string _demo;
        private bool _startWave;

        /// <summary>Stage <paramref name="demo"/>; <paramref name="startWave"/> starts a wave once the layout stands.</summary>
        public void Begin(SiegeDirector director, string demo, bool startWave)
        {
            Application.runInBackground = true; // a capture must not wait for its window to get the focus
            _director = director;
            _demo = demo;
            _startWave = startWave;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            VertexCastleState castle = _director.Placement.VertexState;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            string typeId = null;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            Vector2 keep = data.Vertices[castle.KeepVertex.VertexIndex];
            var edits = new List<VertexEdit>();
            Vector2 focus;
            float yaw = CameraYaw, pitch = CameraPitch, distance = CameraDistance;
            switch (_demo)
            {
                case "bridge":
                case "bridge-below": focus = StageBridge(castle, data, typeId, edits); pitch = 20f; distance = 3.5f; break;
                case "aqueduct":
                    focus = StageSpan(castle, data, typeId, edits, keep, AqueductRowOffset, AqueductPoints, 3);
                    yaw = SideOnYaw; pitch = 15f; distance = 9f;
                    break;
                default:
                    focus = StageSpan(castle, data, typeId, edits, keep, OverhangRowOffset, OverhangPoints, 1);
                    yaw = SideOnYaw; pitch = 12f; distance = 5f;
                    break;
            }
            int changed = castle.ApplyEdits(edits);
            Debug.Log("[overhang-demo] " + _demo + ": " + changed + " of " + edits.Count + " edits applied, " +
                castle.Columns.Count + " columns standing");
            Frame(focus, yaw, pitch, distance);
            if (_demo == "bridge-below") LookUpAtSpan();
            if (_demo == "collapse")
            {
                yield return new WaitForSeconds(CollapseDelaySeconds);
                _director.StartWave();
                VertexAddress? pick = PickColumnToBreak(castle);
                int before = Count(castle);
                if (pick.HasValue) _director.Health.Damage(pick.Value, _director.Health.MaxHealthOf(pick.Value));
                Debug.Log("[overhang-demo] broke column at vertex " + (pick.HasValue ? pick.Value.VertexIndex : -1) + ": " +
                    (before - Count(castle)) + " blocks fell");
            }
            else if (_startWave) _director.StartWave();
            if (_demo == "bridge") StartCoroutine(WatchUnderSpan(data));
        }

        // The ground column whose loss leaves the most blocks beyond reach (ties: lower vertex index).
        private static VertexAddress? PickColumnToBreak(VertexCastleState castle)
        {
            VertexAddress? best = null;
            int bestFalling = -1;
            foreach (VertexAddress column in castle.Columns)
            {
                if (column.Level != 0) continue;
                var remaining = new HashSet<VertexAddress>(castle.Columns);
                for (int level = 0; remaining.Remove(new VertexAddress(column.VertexIndex, level)); level++) { }
                var blocks = new List<VertexAddress>();
                foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks) blocks.Add(block.Key);
                int falling = SupportRule.FindUnsupported(castle.Topology, blocks, remaining, castle.MaxOverhang).Count;
                if (falling > bestFalling || (falling == bestFalling && column.VertexIndex < best.Value.VertexIndex))
                { best = column; bestFalling = falling; }
            }
            return best;
        }

        private static int Count(VertexCastleState castle)
        {
            int count = 0;
            foreach (var _ in castle.Blocks) count++;
            return count;
        }

        // Logs when the first walker passes the ground point under the middle of the span.
        private IEnumerator WatchUnderSpan(GridData data)
        {
            float start = Time.time;
            while (_director.Spawner != null)
            {
                foreach (Walker walker in _director.Spawner.Alive)
                {
                    Vector3 local = walker.transform.localPosition;
                    if ((new Vector2(local.x, local.z) - _underPoint).magnitude < _underRadius)
                    {
                        Debug.Log("[overhang-demo] first enemy under the span after " + (Time.time - start).ToString("F1") + " s");
                        yield break;
                    }
                }
                yield return null;
            }
        }

        private Vector2 _underPoint, _underAlong;
        private float _underRadius;

        // Two one-level towers across an early point of the enemy path (walkers get there within seconds), joined by a
        // level-1 deck of BridgePoints grid points that follows grid edges, so every point leans on its neighbour.
        private Vector2 StageBridge(VertexCastleState castle, GridData data, string typeId, List<VertexEdit> edits)
        {
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            int index = Mathf.Clamp(BridgePathIndex, 1, steps.Count - 2);
            int atVertex = steps[index].VertexIndex;
            Vector2 at = data.Vertices[atVertex];
            Vector2 along = data.Vertices[steps[index + 1].VertexIndex] - data.Vertices[steps[index - 1].VertexIndex];
            Vector2 across = new Vector2(-along.y, along.x).normalized;
            List<int> left = Walk(castle, data, atVertex, -across, BridgePoints / 2 + 1);
            List<int> right = Walk(castle, data, atVertex, across, BridgePoints - BridgePoints / 2);
            var line = new List<int>();
            for (int i = left.Count - 1; i >= 1; i--) line.Add(left[i]);
            line.AddRange(right);
            _underPoint = at;
            _underAlong = along.normalized;
            _underRadius = EdgeLength(castle, data, atVertex) * 0.6f;
            edits.Add(VertexEdit.Place(new VertexAddress(line[0], 0), typeId, 0));
            edits.Add(VertexEdit.Place(new VertexAddress(line[line.Count - 1], 0), typeId, 0));
            foreach (int vertex in line) edits.Add(VertexEdit.Place(new VertexAddress(vertex, 1), typeId, 0));
            return at;
        }

        // A deck along the board beside the keep. tiers == 1: a base tower and a level-1 cantilever beyond it. Otherwise two
        // towers reaching the top level with tiers at levels 1, 3, 5 between them.
        private Vector2 StageSpan(VertexCastleState castle, GridData data, string typeId, List<VertexEdit> edits, Vector2 keep,
            float rowOffset, int count, int tiers)
        {
            float edge = EdgeLength(castle, data, castle.KeepVertex.VertexIndex);
            Vector2 min = data.Vertices[0], max = data.Vertices[0];
            foreach (Vector2 vertex in data.Vertices) { min = Vector2.Min(min, vertex); max = Vector2.Max(max, vertex); }
            float direction = max.x - keep.x > keep.x - min.x ? 1f : -1f;
            Vector2 start = new Vector2(keep.x - direction * edge * (count - 1) * 0.5f, keep.y + rowOffset);
            List<int> line = Walk(castle, data, Nearest(data, start), new Vector2(direction, 0f), count);
            if (tiers == 1)
            {
                edits.Add(VertexEdit.Place(new VertexAddress(line[0], 0), typeId, 0));
                foreach (int vertex in line) edits.Add(VertexEdit.Place(new VertexAddress(vertex, 1), typeId, 0));
                return data.Vertices[line[line.Count / 2]];
            }
            int first = line[0], last = line[line.Count - 1];
            for (int level = 0; level < castle.LevelCap; level++)
            {
                edits.Add(VertexEdit.Place(new VertexAddress(first, level), typeId, 0));
                edits.Add(VertexEdit.Place(new VertexAddress(last, level), typeId, 0));
            }
            for (int tier = 0; tier < tiers; tier++)
                foreach (int vertex in line)
                    edits.Add(VertexEdit.Place(new VertexAddress(vertex, 1 + tier * AqueductTierGap), typeId, 0));
            return data.Vertices[line[line.Count / 2]];
        }

        // `count` grid points joined by grid edges, from `start`, each step to the unvisited neighbour that points most
        // along `direction` (the grid is irregular, so nearest-point sampling would skip across non-neighbours).
        private static List<int> Walk(VertexCastleState castle, GridData data, int start, Vector2 direction, int count)
        {
            var line = new List<int> { start };
            var seen = new HashSet<int> { start };
            int current = start;
            while (line.Count < count)
            {
                int best = -1;
                float bestDot = 0.2f;
                foreach (int next in castle.Topology.GetVertexNeighbors(current))
                {
                    if (seen.Contains(next)) continue;
                    float dot = Vector2.Dot((data.Vertices[next] - data.Vertices[current]).normalized, direction);
                    if (dot > bestDot) { bestDot = dot; best = next; }
                }
                if (best < 0) break;
                line.Add(best);
                seen.Add(best);
                current = best;
            }
            return line;
        }

        private static float EdgeLength(VertexCastleState castle, GridData data, int vertex)
        {
            int[] around = castle.Topology.GetVertexNeighbors(vertex);
            return around.Length == 0 ? 0.5f : (data.Vertices[around[0]] - data.Vertices[vertex]).magnitude;
        }

        private static int Nearest(GridData data, Vector2 point)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int vertex = 0; vertex < data.Vertices.Count; vertex++)
            {
                float distance = (data.Vertices[vertex] - point).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = vertex; }
            }
            return best;
        }

        // Puts the camera on the ground beside the span, looking up at its underside.
        private void LookUpAtSpan()
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            orbit.enabled = false;
            Transform board = FindFirstObjectByType<GridRenderer>().transform;
            Vector2 eye = _underPoint + _underAlong * BelowCameraDistance;
            orbit.transform.position = board.TransformPoint(new Vector3(eye.x, BelowCameraHeight, eye.y));
            orbit.transform.LookAt(board.TransformPoint(new Vector3(_underPoint.x, BelowLookHeight, _underPoint.y)));
        }

        private void Frame(Vector2 centre, float yaw, float pitch, float distance)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Overhang Demo Focus").transform;
            focus.position = FindFirstObjectByType<GridRenderer>().transform.TransformPoint(new Vector3(centre.x, 0.3f, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(yaw, pitch, distance);
        }
    }
}
