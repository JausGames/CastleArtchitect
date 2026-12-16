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
    /// <c>--wall-walk-demo ring|tower|noroom|ring1|ring1far|ring1low|ring1tower|ring1towerout|ring2far|ring2low|ring4out|towerout|setbackout|damageout|crenelout|crenelin|doorclose|stair3|stair3cut|batterout|batterin|shaftring|shaftringfar|shaftjoint|shaftsetback|shaftfree|shaftwarped|shaftneck|shafthouse|shaftfoot|shaftfootwall|shaftfootlow|shaftborder|shaftcut|shaftkeep|shaftnarrow|shaftnarrowcrown|shaftdoors</c> (story 042: a ring one block high; near, far, low and close, and with one tower for a battered base; story 043: the two-block ring far, and low from outside, a four-block ring with its battered base from outside, and the tower from outside, a run of three points raised to four blocks on the two-block ring (a setback), and the two-block ring in a siege with its damage tiers and one stack destroyed). Builds a closed wall ring round the keep through the normal edit path
    /// (<see cref="VertexCastleState.ApplyEdits"/>, so the access rule applies) and frames the orbit camera on it.
    /// <c>ring</c> shows the derived stair and <c>tower</c> a taller point of the ring with its doors, both from inside;
    /// <c>crenelout</c> and <c>crenelin</c> (story 044) are close-ups of the crenels at an outer and at an inner corner of the two-block ring;
    /// <c>doorclose</c> (story 044) a tower door close up; <c>stair3</c> the stair of a three-block ring and <c>stair3cut</c> the same with the
    /// cutaway at level 1, through the stair; <c>batterout</c> and <c>batterin</c> the battered base of the four-block ring close up at
    /// an outer and at an inner corner;
    /// the <c>shaft</c> views (story 045) show tower shafts from outside: <c>shaftring</c> and <c>shaftringfar</c> the two-block ring with
    /// two towers in it and two free-standing ones, <c>shaftjoint</c> a tower in the wall line close up, <c>shaftsetback</c> a tower rising
    /// from a wall two points deep, <c>shaftfree</c> a free-standing three-block tower and <c>shaftwarped</c> one on the most skewed cells, <c>shaftneck</c> the joint of a tower and the wall
    /// beside it from close by, and <c>shafthouse</c> a tower at the edge of a block of buildings, beside its house; the feet of
    /// battered towers are <c>shaftfoot</c> (free-standing), <c>shaftfootwall</c> (in a four-block ring with battered bases of its own),
    /// <c>shaftfootlow</c> (in the two-block ring, too low for them) and <c>shaftborder</c> (on the edge of the board);
    /// <c>shaftcut</c> cuts the tower of <c>shaftjoint</c> open below its top, <c>shaftkeep</c> is the tallest tower right beside the keep, and
    /// <c>shaftnarrow</c> and <c>shaftnarrowcrown</c> the narrowest tower of the board, free-standing and reached by a wall. After the name of
    /// any of them, in this order: <c>-cap</c> frames the tower's top; <c>-marks</c> shows it after a wave with two kills, <c>-band</c> with
    /// more than the notches hold; <c>-damaged</c> in a wave with its blocks chipped and cracked; <c>-fallen</c> in a wave that has broken it down; <c>-shot</c> stops the wave as its first shot leaves, seen from the side;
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
        private const float FootCameraDistance = 2.2f, FootCameraPitch = 38f, FootCameraTurn = 12f; // shaftfootwall, shaftfootlow: both joints, clear of the wall's bends
        private const int BatteredRingTowerBlocks = 6; // shaftfootwall: its tower rises over the four-block ring (story 045)
        private const int FreeTowerBlocks = 3;  // shaftfree, shaftwarped (story 045)
        private const float ShaftSpacing = 2f;  // shaftring: least distance between two of its towers
        private const float ShaftCameraDistance = 2.2f, ShaftCameraPitch = 24f, ShaftFocusHeight = 0.6f; // shaftfree, shaftwarped
        private const float JointCameraDistance = 3f; // shaftjoint, shaftsetback: a four-block tower and the wall on both sides
        private const float NeckCameraDistance = 1.3f, NeckCameraPitch = 30f; // shaftneck: the joint at the wall's top
        private const int ShaftCutLevel = 2;       // shaftcut: the third of the tower's four blocks
        private const int KeepTowerBlocks = 6;     // shaftkeep: the height limit
        private const float KeepCameraTurn = 80f, KeepCameraPitch = 14f, KeepFocusHeight = 1.1f; // shaftkeep: tower and keep side by side, at the height of their tops
        private const float DoorsCameraDistance = 1.3f, DoorsCameraPitch = 38f; // shaftdoors: a narrow tower with doors on two neighbouring sides, from between its walkways
        private const string CapSuffix = "-cap";
        private const string MarksSuffix = "-marks", BandSuffix = "-band", DamagedSuffix = "-damaged", ShotSuffix = "-shot", FallenSuffix = "-fallen"; // a siege at the framed tower
        private const int MarksKills = 2, BandKills = 7;
        private const float ShotNearTower = 0.8f; // -shot: a shot this close to the framed tower is its own
        private const float CapCameraDistance = 1.8f, CapCameraPitch = 24f; // -cap: a tower's top close up
        private const float CameraTurn = -35f; // degrees off the straight view at the wall, so faces show depth
        private const float StairTurn = -75f;  // the stair is seen along the wall, so the keep does not stand in front of it

        /// <summary>Build and frame <paramref name="demo"/>.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo)
        {
            Application.runInBackground = true; // a capture must not wait for its window to get the focus
            string siege = Array.Find(new[] { MarksSuffix, BandSuffix, DamagedSuffix, ShotSuffix, FallenSuffix }, demo.EndsWith);
            if (siege != null) demo = demo.Substring(0, demo.Length - siege.Length);
            bool capView = demo.EndsWith(CapSuffix);
            if (capView) demo = demo.Substring(0, demo.Length - CapSuffix.Length);
            bool single = demo.StartsWith("ring1"); // story 042: a one-block ring, so the authored wall pieces show
            VertexCastleState castle = director.Placement.VertexState;
            GridData data = grid.Data;
            string typeId = null;
            foreach (BlockDefinition definition in director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }

            List<int> ring = RingAround(castle.Topology, castle.KeepVertex.VertexIndex,
                demo == "noroom" ? TightRingSteps : RingSteps);
            var edits = new List<VertexEdit>();
            if (demo.StartsWith("shaft")) // the preview scene starts with a loose block; first, so a stack on its point stays whole
                foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                    if (block.Value.TypeId != castle.KeepTypeId) edits.Add(VertexEdit.Remove(block.Key));
            foreach (int vertex in ring) AddStack(edits, vertex, single ? 1 : demo == "ring4out" || demo.StartsWith("batter") || demo == "shaftfootwall" ? HighWallBlocks : demo.StartsWith("stair3") ? StairWallBlocks : WallBlocks, typeId);
            int focus = ring[0];
            if (demo.StartsWith("tower") || demo.StartsWith("ring1tower") || demo == "doorclose") AddStack(edits, focus, TowerBlocks, typeId);
            if (demo.StartsWith("shaft"))
            {
                focus = AddShafts(demo, castle, data, ring, edits, typeId, out int front);
                castle.ApplyEdits(edits);
                director.Placement.SetEditingAllowed(false);
                Vector2 outside = data.Vertices[front] - data.Vertices[focus];
                if (demo == "shaftcut") director.Placement.Cutaway.Set(ShaftCutLevel);
                int top = 0;
                while (castle.Contains(new VertexAddress(focus, top + 1))) top++;
                Debug.Log("[wall-walk-demo] " + demo + ": framed point " + focus + " is a " + castle.Classify(new VertexAddress(focus, 0)) + " with a " +
                    castle.TowerCapAt(new VertexAddress(focus, top)) + ", apothem " + TowerShaft.At(data, castle.Topology, focus, 1f).Apothem.ToString("F3"));
                if (siege != null) StartCoroutine(SiegeTower(director, grid, siege, focus, top, -outside));
                if (capView)
                    Frame(grid, data.Vertices[focus], outside, CameraTurn, demo.EndsWith("far") ? FarCameraDistance : demo == "shaftring" ? OutsideCameraDistance : CapCameraDistance,
                        CapCameraPitch, castle.GroundLevel(focus) * data.TerrainLevelHeight + (top + 1) * director.Placement.BlockHeight);
                else if (demo == "shaftdoors")
                {
                    int[] around = castle.Topology.GetVertexNeighbors(focus);
                    Frame(grid, data.Vertices[focus], 2f * data.Vertices[focus] - data.Vertices[around[0]] - data.Vertices[around[1]], 0f, DoorsCameraDistance, DoorsCameraPitch,
                        castle.GroundLevel(focus) * data.TerrainLevelHeight + WallBlocks * director.Placement.BlockHeight);
                }
                else if (demo.StartsWith("shaftring"))
                    Frame(grid, data.Vertices[focus], outside, CameraTurn, demo.EndsWith("far") ? FarCameraDistance : CameraDistance, CameraPitch);
                else if (demo == "shaftneck")
                {
                    // Square on to the edge between the tower and one of its wall points, at the wall's top.
                    int beside = Array.Find(castle.Topology.GetVertexNeighbors(focus), next => castle.Contains(new VertexAddress(next, 0)));
                    Frame(grid, (data.Vertices[focus] + data.Vertices[beside]) * 0.5f, outside, 0f, NeckCameraDistance, NeckCameraPitch,
                        (castle.GroundLevel(focus) + WallBlocks) * data.TerrainLevelHeight);
                }
                else if (demo == "shaftkeep")
                    Frame(grid, (data.Vertices[focus] + data.Vertices[front]) * 0.5f, outside, KeepCameraTurn, OutsideCameraDistance, KeepCameraPitch,
                        castle.GroundLevel(focus) * data.TerrainLevelHeight + KeepFocusHeight);
                else if (demo == "shaftfootwall" || demo == "shaftfootlow")
                    Frame(grid, data.Vertices[focus], outside, FootCameraTurn, FootCameraDistance, FootCameraPitch,
                        castle.GroundLevel(focus) * data.TerrainLevelHeight + BatterFocusHeight);
                else if (demo == "shaftfoot" || demo == "shaftborder")
                    Frame(grid, data.Vertices[focus], outside, CameraTurn, demo == "shaftborder" ? ShaftCameraDistance : BatterCameraDistance, BatterCameraPitch,
                        castle.GroundLevel(focus) * data.TerrainLevelHeight + BatterFocusHeight);
                else
                    Frame(grid, data.Vertices[focus], outside, CameraTurn, demo == "shaftjoint" || demo == "shaftsetback" || demo == "shaftcut" ? JointCameraDistance : ShaftCameraDistance, ShaftCameraPitch,
                        castle.GroundLevel(focus) * data.TerrainLevelHeight + ShaftFocusHeight);
                return;
            }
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

        // Story 045: adds the towers of a shaft view to the ring and returns the point to frame. The camera looks from it toward `front`:
        // the keep, or for a tower in the wall line the point behind it, so its outer face and both joints show.
        private static int AddShafts(string demo, VertexCastleState castle, GridData data, List<int> ring, List<VertexEdit> edits, string typeId, out int front)
        {
            QuadTopology topology = castle.Topology;
            // Points a tower can stand on alone: off the grid border, with nothing of the ring or the keep beside them.
            var free = new List<int>();
            for (int vertex = 0; vertex < data.Vertices.Count; vertex++)
                if (!topology.IsBorderVertex(vertex) && !castle.IsRock(vertex) && !ring.Contains(vertex) && vertex != castle.KeepVertex.VertexIndex &&
                    !Array.Exists(topology.GetVertexNeighbors(vertex), next => ring.Contains(next) || next == castle.KeepVertex.VertexIndex))
                    free.Add(vertex);
            // The tower in the ring stands where the wall runs straight on: two ring neighbours, one point outside and one inside.
            int focus = ring[0], outer = -1;
            float straightest = float.PositiveInfinity;
            front = castle.KeepVertex.VertexIndex;
            Vector2 keep = data.Vertices[front];
            foreach (int vertex in ring)
            {
                int[] around = topology.GetVertexNeighbors(vertex);
                int[] beside = Array.FindAll(around, ring.Contains), open = Array.FindAll(around, next => !ring.Contains(next));
                if (beside.Length != 2 || open.Length != 2) continue;
                float bend = Vector2.Dot((data.Vertices[beside[0]] - data.Vertices[vertex]).normalized, (data.Vertices[beside[1]] - data.Vertices[vertex]).normalized);
                if (bend >= straightest) continue;
                straightest = bend;
                focus = vertex;
                bool firstOut = Vector2.Distance(data.Vertices[open[0]], keep) > Vector2.Distance(data.Vertices[open[1]], keep);
                outer = firstOut ? open[0] : open[1];
                front = firstOut ? open[1] : open[0];
            }
            float FromFocus(int vertex) => Vector2.Distance(data.Vertices[vertex], data.Vertices[focus]);
            if (demo == "shaftborder")
            {
                // The point of the edge nearest to the ring, not a corner of the board.
                int edge = -1;
                for (int vertex = 0; vertex < data.Vertices.Count; vertex++)
                    if (topology.IsBorderVertex(vertex) && !castle.IsRock(vertex) && topology.GetVertexNeighbors(vertex).Length == 3 &&
                        (edge < 0 || FromFocus(vertex) < FromFocus(edge))) edge = vertex;
                focus = edge;
                AddStack(edits, focus, TowerBlocks, typeId);
                front = castle.KeepVertex.VertexIndex;
                return focus;
            }
            if (demo == "shaftkeep")
            {
                front = castle.KeepVertex.VertexIndex;
                focus = topology.GetVertexNeighbors(front)[0];
                AddStack(edits, focus, KeepTowerBlocks, typeId);
                return focus;
            }
            if (demo.StartsWith("shaftnarrow") || demo == "shaftdoors")
            {
                float Apothem(int vertex) => TowerShaft.At(data, topology, vertex, 1f).Apothem;
                free.Sort((a, b) => Apothem(a).CompareTo(Apothem(b)));
                focus = free[0];
                AddStack(edits, focus, TowerBlocks, typeId);
                if (demo == "shaftdoors")
                    for (int i = 0; i < 2; i++) AddStack(edits, topology.GetVertexNeighbors(focus)[i], WallBlocks, typeId);
                if (demo == "shaftnarrowcrown")
                    foreach (int point in topology.GetVertexNeighbors(focus)) // a piece of wall on every side but the camera's
                        if (Vector2.Dot(data.Vertices[point] - data.Vertices[focus], keep - data.Vertices[focus]) > 0f) AddStack(edits, point, WallBlocks, typeId);
                front = castle.KeepVertex.VertexIndex;
                return focus;
            }
            if (demo == "shaftfree" || demo == "shaftwarped" || demo == "shaftfoot")
            {
                free.Sort((a, b) => demo != "shaftwarped" ? FromFocus(a).CompareTo(FromFocus(b)) : Skew(topology, data, b).CompareTo(Skew(topology, data, a)));
                AddStack(edits, free[0], demo == "shaftfoot" ? TowerBlocks : FreeTowerBlocks, typeId);
                front = castle.KeepVertex.VertexIndex;
                return free[0];
            }
            if (demo == "shafthouse")
            {
                // A house is a block with every neighbour built: the points round it are walls, and one of them carries the tower.
                int house = free.Find(vertex => new List<int>(topology.GetVertexQuads(vertex)).TrueForAll(quad => Array.TrueForAll(topology.GetCorners(quad), free.Contains)));
                foreach (int quad in topology.GetVertexQuads(house))
                    foreach (int point in topology.GetCorners(quad))
                        if (!edits.Exists(edit => edit.Vertex.VertexIndex == point && !edit.IsRemoval)) AddStack(edits, point, 1, typeId);
                focus = topology.GetVertexNeighbors(house)[0];
                for (int level = 1; level < FreeTowerBlocks; level++) edits.Add(VertexEdit.Place(new VertexAddress(focus, level), typeId, 0));
                front = house;
                return focus;
            }
            AddStack(edits, focus, demo == "shaftfootwall" ? BatteredRingTowerBlocks : TowerBlocks, typeId);
            if (demo == "shaftsetback") AddStack(edits, outer, WallBlocks, typeId); // the wall is two points deep in front of the tower
            if (!demo.StartsWith("shaftring")) return focus;

            var towers = new List<int> { focus };
            foreach (List<int> candidates in new[] { ring, free }) // one more in the ring, then two that stand free
            {
                var nearest = new List<int>(candidates);
                nearest.Sort((a, b) => FromFocus(a).CompareTo(FromFocus(b)));
                int wanted = towers.Count + (candidates == ring ? 1 : 2);
                foreach (int vertex in nearest)
                {
                    if (towers.Count == wanted) break;
                    if (towers.Exists(tower => Vector2.Distance(data.Vertices[tower], data.Vertices[vertex]) < ShaftSpacing)) continue;
                    towers.Add(vertex);
                    AddStack(edits, vertex, TowerBlocks, typeId);
                }
            }
            return focus;
        }

        // How far the cells round a point are from square: the largest cosine between two sides of one of their corners.
        private static float Skew(QuadTopology topology, GridData data, int vertex)
        {
            float skew = 0f;
            foreach (int quad in topology.GetVertexQuads(vertex))
            {
                int[] corners = topology.GetCorners(quad);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 at = data.Vertices[corners[i]];
                    Vector2 next = (data.Vertices[corners[(i + 1) % 4]] - at).normalized, previous = (data.Vertices[corners[(i + 3) % 4]] - at).normalized;
                    skew = Mathf.Max(skew, Mathf.Abs(Vector2.Dot(next, previous)));
                }
            }
            return skew;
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

        // Story 045: a wave with something to see at the framed tower. Marks go on as in the tower-marks demo, after the wave has cleared the old ones.
        private System.Collections.IEnumerator SiegeTower(SiegeDirector director, GridRenderer grid, string siege, int tower, int top, Vector2 toCamera)
        {
            yield return null;
            yield return null;
            director.StartWave();
            var fire = FindFirstObjectByType<TowerFireController>();
            if (siege == DamagedSuffix)
                for (int level = 0; level <= top; level++)
                {
                    var block = new VertexAddress(tower, level);
                    director.Health.Damage(block, (level % 2 == 0 ? DamageChip : DamageCrack) * director.Health.MaxHealthOf(block));
                }
            if (siege == FallenSuffix) director.Health.Damage(new VertexAddress(tower, 0), director.Health.MaxHealthOf(new VertexAddress(tower, 0)));
            if (siege == ShotSuffix)
            {
                // The first shot of the framed tower, seen from the side so that nothing of the cap is before it.
                Vector2 centre = grid.Data.Vertices[tower], away = Vector2.zero;
                while (away == Vector2.zero)
                {
                    yield return null;
                    Transform shots = fire.transform.Find("Tower Shots");
                    for (int i = 0; shots != null && i < shots.childCount; i++)
                    {
                        Vector3 at = grid.transform.InverseTransformPoint(shots.GetChild(i).position);
                        Vector2 from = new Vector2(at.x, at.z) - centre;
                        if (from.magnitude < ShotNearTower) away = from;
                    }
                }
                Time.timeScale = 0f;
                Frame(grid, centre, away, 90f, CapCameraDistance, CapCameraPitch,
                    director.Placement.VertexState.GroundLevel(tower) * grid.Data.TerrainLevelHeight + (top + 1) * director.Placement.BlockHeight);
            }
            if (siege != MarksSuffix && siege != BandSuffix) yield break;
            yield return null;
            fire.MarkFirstShot(tower, grid.transform.TransformDirection(new Vector3(toCamera.x, 0f, toCamera.y)));
            for (int kill = 0; kill < (siege == MarksSuffix ? MarksKills : BandKills); kill++) fire.AddKillMark(tower);
            director.Phases.TryTransition(GamePhase.Review);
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
