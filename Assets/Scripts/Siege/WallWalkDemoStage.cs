using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for story 020 (AC-7), started by <see cref="SiegeDirector"/> for
    /// <c>--wall-walk-demo ring|tower|noroom</c>. Builds a closed wall ring round the keep through the normal edit path
    /// (<see cref="VertexCastleState.ApplyEdits"/>, so the access rule applies) and frames the orbit camera on it.
    /// <c>ring</c> shows the derived stair and <c>tower</c> a taller point of the ring with its doors, both from inside;
    /// <c>noroom</c> shows, from outside, a ring so tight round the keep that no stair fits, so its top is flat.
    /// </summary>
    public sealed class WallWalkDemoStage : MonoBehaviour
    {
        private const int RingSteps = 4;      // the ring bounds the quads whose corners are this many edge steps from the keep
        private const int TightRingSteps = 2; // the quads round the keep itself: nothing but the keep inside
        private const int WallBlocks = 2;
        private const int TowerBlocks = 4;
        private const float CameraPitch = 38f, CameraDistance = 3.2f, FocusHeight = 0.5f;
        private const float CameraTurn = -35f; // degrees off the straight view at the wall, so faces show depth
        private const float StairTurn = -75f;  // the stair is seen along the wall, so the keep does not stand in front of it

        /// <summary>Build and frame <paramref name="demo"/>.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo)
        {
            VertexCastleState castle = director.Placement.VertexState;
            GridData data = grid.Data;
            string typeId = null;
            foreach (BlockDefinition definition in director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }

            List<int> ring = RingAround(castle.Topology, castle.KeepVertex.VertexIndex,
                demo == "noroom" ? TightRingSteps : RingSteps);
            var edits = new List<VertexEdit>();
            foreach (int vertex in ring) AddStack(edits, vertex, WallBlocks, typeId);
            int focus = ring[0];
            if (demo == "tower") AddStack(edits, focus, TowerBlocks, typeId);
            castle.ApplyEdits(edits);
            if (demo == "ring" && castle.Access.TryGetRun(focus, out AccessRun run) && run.Stair.HasValue)
                focus = run.Stair.Value.Wall;
            int stairs = castle.Stairs.Count, doors = 0;
            foreach (AccessRun each in castle.Access.Runs) doors += each.Doors.Count;
            Debug.Log("[wall-walk-demo] " + demo + ": ring of " + ring.Count + " points, " + castle.Access.Runs.Count + " runs, " +
                stairs + " stairs, " + doors + " doors, framed point " + focus + " has crenels: " + castle.Access.HasCrenels(focus));
            Vector2 look = data.Vertices[focus] - data.Vertices[castle.KeepVertex.VertexIndex];
            Frame(grid, data.Vertices[focus], demo == "noroom" ? -look : look,
                demo == "ring" ? StairTurn : CameraTurn);
        }

        private static void AddStack(List<VertexEdit> edits, int vertex, int blocks, string typeId)
        {
            for (int level = 0; level < blocks; level++)
                edits.Add(VertexEdit.Place(new VertexAddress(vertex, level), typeId, 0));
        }

        // The grid points on the outline of the quads that lie wholly within `reach` edge steps of the keep: a thin closed
        // wall whatever the grid looks like. Lowest index first.
        private static List<int> RingAround(QuadTopology topology, int keep, int reach)
        {
            var steps = new Dictionary<int, int> { { keep, 0 } };
            var frontier = new Queue<int>();
            frontier.Enqueue(keep);
            while (frontier.Count > 0)
            {
                int vertex = frontier.Dequeue();
                if (steps[vertex] == reach) continue;
                foreach (int next in topology.GetVertexNeighbors(vertex))
                    if (steps.TryAdd(next, steps[vertex] + 1)) frontier.Enqueue(next);
            }
            bool Inside(int quad) => quad >= 0 && Array.TrueForAll(topology.GetCorners(quad), steps.ContainsKey);
            var ring = new SortedSet<int>();
            for (int quad = 0; quad < topology.QuadCount; quad++)
                for (int side = 0; side < 4 && Inside(quad); side++)
                {
                    if (Inside(topology.GetNeighbor(quad, side))) continue;
                    ring.Add(topology.GetCorners(quad)[side]);
                    ring.Add(topology.GetCorners(quad)[(side + 1) % 4]);
                }
            return new List<int>(ring);
        }

        // Looks at `point` along `look`, turned by `turn` degrees.
        private static void Frame(GridRenderer grid, Vector2 point, Vector2 look, float turn)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            var focus = new GameObject("Wall Walk Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(point.x, FocusHeight, point.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            orbit.SetView(Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg + turn, CameraPitch, CameraDistance);
        }
    }
}
