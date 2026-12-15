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
    /// <c>--wall-walk-demo ring|tower|noroom|ring1|ring1far|ring1low|ring1tower|ring1towerout|ring2far|ring2low|ring4out|towerout|setbackout|damageout|crenelout|crenelin|doorclose|stair3|stair3cut|batterout|batterin</c> (story 042: a ring one block high; near, far, low and close, and with one tower for a battered base; story 043: the two-block ring far, and low from outside, a four-block ring with its battered base from outside, and the tower from outside, a run of three points raised to four blocks on the two-block ring (a setback), and the two-block ring in a siege with its damage tiers and one stack destroyed). Builds a closed wall ring round the keep through the normal edit path
    /// (<see cref="VertexCastleState.ApplyEdits"/>, so the access rule applies) and frames the orbit camera on it.
    /// <c>ring</c> shows the derived stair and <c>tower</c> a taller point of the ring with its doors, both from inside;
    /// <c>crenelout</c> and <c>crenelin</c> (story 044) are close-ups of the crenels at an outer and at an inner corner of the two-block ring;
    /// <c>doorclose</c> (story 044) a tower door close up; <c>stair3</c> the stair of a three-block ring and <c>stair3cut</c> the same with the
    /// cutaway at level 1, through the stair; <c>batterout</c> and <c>batterin</c> the battered base of the four-block ring close up at
    /// an outer and at an inner corner;
    /// <c>noroom</c> shows, from outside, a ring so tight round the keep that no stair fits, so its top is flat.
    /// </summary>
    public sealed class WallWalkDemoStage : MonoBehaviour
    {
        private const int RingSteps = 4;      // the ring bounds the quads whose corners are this many edge steps from the keep
        private const int TightRingSteps = 2; // the quads round the keep itself: nothing but the keep inside
        private const int WallBlocks = 2;
        private const int TowerBlocks = 4;
        private const int HighWallBlocks = 4;
        private const int StairWallBlocks = 3; // stair3, stair3cut: a stair of three levels (story 044)
        private const int StairCutLevel = 1;   // stair3cut: the cutaway shows levels 0 and 1, so it slices the stair // ring4out: high enough for a battered base (story 043)
        private const float CameraPitch = 38f, CameraDistance = 3.2f, FocusHeight = 0.5f;
        private const float FarCameraDistance = 6.5f; // ring1far: the far camera of story 042
        private const float LowCameraDistance = 1.5f, LowCameraPitch = 12f; // ring1low: a low, close look along a wall face (story 042)
        private const float LowOutsideCameraDistance = 2f; // ring2low: low from outside, clear of the wall (story 043)
        private const float OutsideCameraDistance = 4.5f; // setbackout, damageout (story 043)
        private const float DamageChip = 0.45f, DamageCrack = 0.8f; // damageout: fraction of full health taken from every second and third point
        private const float CrenelCameraDistance = 1.3f, CrenelCameraPitch = 32f, CrenelCameraTurn = -18f; // crenelout, crenelin (story 044)
        private const float BatterCameraDistance = 1.6f, BatterCameraPitch = 22f, BatterCameraTurn = -18f, BatterFocusHeight = 0.15f; // batterout, batterin (story 044)
        private const float InnerBatterCameraDistance = 1f, InnerBatterCameraPitch = 35f, InnerBatterCameraTurn = 0f; // batterin: close, so the keep stays behind the camera
        private const float DoorCameraDistance = 1.4f, DoorCameraPitch = 16f, DoorCameraTurn = -25f; // doorclose (story 044)
        private const float CameraTurn = -35f; // degrees off the straight view at the wall, so faces show depth
        private const float StairTurn = -75f;  // the stair is seen along the wall, so the keep does not stand in front of it

        /// <summary>Build and frame <paramref name="demo"/>.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo)
        {
            Application.runInBackground = true; // a capture must not wait for its window to get the focus
            bool single = demo.StartsWith("ring1"); // story 042: a one-block ring, so the authored wall pieces show
            VertexCastleState castle = director.Placement.VertexState;
            GridData data = grid.Data;
            string typeId = null;
            foreach (BlockDefinition definition in director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }

            List<int> ring = RingAround(castle.Topology, castle.KeepVertex.VertexIndex,
                demo == "noroom" ? TightRingSteps : RingSteps);
            var edits = new List<VertexEdit>();
            foreach (int vertex in ring) AddStack(edits, vertex, single ? 1 : demo == "ring4out" || demo.StartsWith("batter") ? HighWallBlocks : demo.StartsWith("stair3") ? StairWallBlocks : WallBlocks, typeId);
            int focus = ring[0];
            if (demo.StartsWith("tower") || demo.StartsWith("ring1tower") || demo == "doorclose") AddStack(edits, focus, TowerBlocks, typeId);
            if (demo == "setbackout") // the focus and its two ring neighbours rise to four blocks: a higher wall on a lower one
            {
                AddStack(edits, focus, HighWallBlocks, typeId);
                int raised = 0;
                foreach (int neighbour in castle.Topology.GetVertexNeighbors(focus))
                    if (raised < 2 && ring.Contains(neighbour)) { AddStack(edits, neighbour, HighWallBlocks, typeId); raised++; }
            }
            castle.ApplyEdits(edits);
            director.Placement.SetEditingAllowed(false); // story 044: no placement preview where the pointer happens to rest in a capture
            if (demo == "stair3cut") director.Placement.Cutaway.Set(StairCutLevel);
            if (demo == "damageout") StartCoroutine(DamageAndStartWave(director, ring));
            if ((demo == "ring" || demo == "ring1" || demo == "ring1far" || demo == "ring1low" || demo.StartsWith("ring2") || demo.StartsWith("stair3")) && castle.Access.TryGetRun(focus, out AccessRun run) && run.Stair.HasValue)
                focus = run.Stair.Value.Wall;
            int stairs = castle.Stairs.Count, doors = 0;
            foreach (AccessRun each in castle.Access.Runs) doors += each.Doors.Count;
            Debug.Log("[wall-walk-demo] " + demo + ": ring of " + ring.Count + " points, " + castle.Access.Runs.Count + " runs, " +
                stairs + " stairs, " + doors + " doors, framed point " + focus + " has crenels: " + castle.Access.HasCrenels(focus));
            if (demo.StartsWith("crenel") && TryFindCorner(castle, data, ring, demo == "crenelout", out Vector2 corner, out Vector2 into))
            {
                float top = castle.GroundLevel(focus) * data.TerrainLevelHeight + WallBlocks * director.Placement.BlockHeight;
                Frame(grid, corner, into, CrenelCameraTurn, CrenelCameraDistance, CrenelCameraPitch, top);
                return;
            }
            if (demo.StartsWith("batter") && TryFindCorner(castle, data, ring, demo == "batterout", out Vector2 foot, out Vector2 toWall))
            {
                bool outer = demo == "batterout";
                Frame(grid, foot, toWall, outer ? BatterCameraTurn : InnerBatterCameraTurn, outer ? BatterCameraDistance : InnerBatterCameraDistance,
                    outer ? BatterCameraPitch : InnerBatterCameraPitch,
                    castle.GroundLevel(focus) * data.TerrainLevelHeight + BatterFocusHeight);
                return;
            }
            if (demo == "doorclose")
                foreach (AccessRun each in castle.Access.Runs)
                    foreach (AccessDoor door in each.Doors)
                    {
                        if (door.Tower != focus) continue;
                        Vector2 tower = data.Vertices[door.Tower], walkway = data.Vertices[door.Walkway];
                        float sill = castle.GroundLevel(door.Walkway) * data.TerrainLevelHeight + (each.Level + 1) * director.Placement.BlockHeight;
                        Frame(grid, (tower + walkway) * 0.5f, tower - walkway, DoorCameraTurn, DoorCameraDistance, DoorCameraPitch, sill);
                        return;
                    }
            Vector2 look = data.Vertices[focus] - data.Vertices[castle.KeepVertex.VertexIndex];
            Frame(grid, data.Vertices[focus], demo == "noroom" || demo.EndsWith("out") || demo == "ring2low" ? -look : look,
                demo == "ring" || demo == "ring2far" || demo.StartsWith("stair3") || (single && !demo.StartsWith("ring1tower")) ? StairTurn : CameraTurn, demo.EndsWith("far") || demo == "ring4out" ? FarCameraDistance : demo == "setbackout" || demo == "damageout" ? OutsideCameraDistance : demo == "ring2low" ? LowOutsideCameraDistance : demo == "ring1low" ? LowCameraDistance : CameraDistance, demo.EndsWith("low") ? LowCameraPitch : CameraPitch);
        }

        // damageout: after the castle has settled, chip and crack every second and third ring point and destroy the first one
        // (its whole stack comes down), then start the wave so the damage shows as in a siege.
        private System.Collections.IEnumerator DamageAndStartWave(SiegeDirector director, List<int> ring)
        {
            yield return null;
            yield return null;
            for (int i = 1; i < ring.Count; i++)
            {
                if (i % 3 == 0) continue;
                var vertex = new VertexAddress(ring[i], 0);
                director.Health.Damage(vertex, (i % 3 == 1 ? DamageChip : DamageCrack) * director.Health.MaxHealthOf(vertex));
            }
            var breach = new VertexAddress(ring[0], 0);
            director.Health.Damage(breach, director.Health.MaxHealthOf(breach));
            director.StartWave();
        }

        private static void AddStack(List<VertexEdit> edits, int vertex, int blocks, string typeId)
        {
            for (int level = 0; level < blocks; level++)
                edits.Add(VertexEdit.Place(new VertexAddress(vertex, level), typeId, 0));
        }

        // The grid points on the outline of the quads that lie wholly within `reach` edge steps of the keep: a thin closed
        // wall whatever the grid looks like. Lowest index first.
        internal static List<int> RingAround(QuadTopology topology, int keep, int reach)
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

        // The first corner of the ring that points outward (one ring point with two open sides in a quad) or inward (an open point
        // between two ring points), where it stands in its quad, and the direction from the open side into the wall.
        private static bool TryFindCorner(VertexCastleState castle, GridData data, List<int> ring, bool outer, out Vector2 corner, out Vector2 into)
        {
            bool Open(int vertex) => !castle.Contains(new VertexAddress(vertex, 0)) && !castle.IsStair(new VertexAddress(vertex, 0));
            foreach (int vertex in ring)
                foreach (int quad in castle.Topology.GetVertexQuads(vertex))
                {
                    int[] corners = data.Quads[quad];
                    int at = Array.IndexOf(corners, vertex), opposite = corners[(at + 2) % 4];
                    int next = corners[(at + 1) % 4], previous = corners[(at + 3) % 4];
                    if (!Open(opposite) || (outer ? !Open(next) || !Open(previous) : !ring.Contains(next) || !ring.Contains(previous))) continue;
                    corner = (data.Vertices[vertex] + data.Vertices[opposite] + data.Vertices[next] + data.Vertices[previous]) * 0.25f;
                    into = data.Vertices[vertex] - data.Vertices[opposite];
                    return true;
                }
            corner = into = default;
            return false;
        }

        // Looks at `point` along `look`, turned by `turn` degrees.
        private static void Frame(GridRenderer grid, Vector2 point, Vector2 look, float turn, float distance, float pitch, float height = FocusHeight)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            var focus = new GameObject("Wall Walk Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(point.x, height, point.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            orbit.SetView(Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg + turn, pitch, distance);
        }
    }
}
