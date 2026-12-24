using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 080 evidence (<c>--credits-demo price|refuse</c>): builds lone towers around the keep through the Siege
    /// <see cref="CreditLedger"/>, so the credits really drop, then pins the pointer so the hover note shows a price.
    /// <c>price</c> hovers the top of the first tower (the price of a level-2 block); <c>refuse</c> spends until a lone tower
    /// is no longer affordable and hovers free ground (the "Not enough credits" refusal). A capture hook only.
    /// </summary>
    public sealed class CreditsDemoStage : MonoBehaviour
    {
        private const int MinimumDistance = 3; // grid steps from the keep, so the towers stand clear of it
        private const int Towers = 3;

        private SiegeDirector _director;
        private GridRenderer _grid;
        private string _mode;

        /// <summary>Stage <paramref name="mode"/> (<c>price</c> or <c>refuse</c>) once the castle and the credits exist.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string mode)
        {
            _director = director;
            _grid = grid;
            _mode = mode;
            StartCoroutine(Stage());
        }

        private IEnumerator Stage()
        {
            yield return null;
            BlockPlacementController placement = _director.Placement;
            VertexCastleState castle = placement.VertexState;
            CreditLedger ledger = _director.Ledger;
            if (ledger == null)
            {
                Debug.LogWarning("[credits-demo] no credits: launch in Siege with the economy data file.");
                yield break;
            }
            string typeId = null;
            foreach (BlockDefinition definition in placement.Palette.Definitions)
                if (!definition.IsKeep) { typeId = definition.Id; break; }

            List<int> spots = LoneSpots(castle);
            int built = 0, next = 0;
            int wanted = _mode == "refuse" ? int.MaxValue : Towers;
            while (built < wanted && next < spots.Count - 1)
            {
                var spot = new VertexAddress(spots[next], 0);
                if (!ledger.TryApply(castle, c => c.TryPlace(spot, typeId), out EditQuote quote))
                {
                    if (quote.Refusal == PlacementRefusal.NotEnoughCredits) break;
                    next++;
                    continue;
                }
                next++;
                built++;
            }
            Debug.Log("[credits-demo] " + _mode + ": built " + built + " towers, credits " + ledger.Credits);

            int first = spots[0];
            var hover = _mode == "refuse"
                ? new Vector3(_grid.Data.Vertices[spots[next]].x, GroundHeight(castle, spots[next]), _grid.Data.Vertices[spots[next]].y)
                : new Vector3(_grid.Data.Vertices[first].x, GroundHeight(castle, first) + placement.BlockHeight * 0.98f,
                    _grid.Data.Vertices[first].y);
            Frame(_grid.Data.Vertices[_mode == "refuse" ? spots[next] : first]);
            yield return null;
            yield return null;
            UnityEngine.Camera view = UnityEngine.Camera.main;
            Vector3 screen = view.WorldToScreenPoint(_grid.transform.TransformPoint(hover));
            placement.PinnedPointer = new Vector2(screen.x, screen.y);
            Debug.Log("[credits-demo] pointer pinned at " + placement.PinnedPointer + " over point " +
                (_mode == "refuse" ? spots[next] : first));
        }

        private float GroundHeight(VertexCastleState castle, int vertex) =>
            castle.GroundLevel(vertex) * _grid.Data.TerrainLevelHeight;

        // Buildable ground points at least MinimumDistance steps from the keep, none beside another or a block, nearest first.
        internal static List<int> LoneSpots(VertexCastleState castle)
        {
            int keep = castle.KeepVertex.VertexIndex;
            var distance = new Dictionary<int, int> { { keep, 0 } };
            var order = new List<int>();
            var queue = new Queue<int>();
            queue.Enqueue(keep);
            while (queue.Count > 0)
            {
                int point = queue.Dequeue();
                order.Add(point);
                foreach (int next in castle.Topology.GetVertexNeighbors(point))
                    if (!distance.ContainsKey(next))
                    {
                        distance.Add(next, distance[point] + 1);
                        queue.Enqueue(next);
                    }
            }
            var taken = new HashSet<int>();
            var spots = new List<int>();
            foreach (int point in order)
            {
                if (distance[point] < MinimumDistance || castle.Topology.IsBorderVertex(point) || taken.Contains(point)) continue;
                if (!castle.CanPlace(new VertexAddress(point, 0), "probe", 0, out _) || castle.IsWater(point)) continue;
                bool crowded = false;
                foreach (int next in castle.Topology.GetVertexNeighbors(point))
                    if (taken.Contains(next) || castle.Contains(new VertexAddress(next, 0))) crowded = true;
                if (crowded) continue;
                spots.Add(point);
                taken.Add(point);
                foreach (int next in castle.Topology.GetVertexNeighbors(point)) taken.Add(next);
            }
            return spots;
        }

        private void Frame(Vector2 centre)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Credits Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(centre.x, 0f, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            orbit.SetView(35f, 50f, 3.5f);
        }
    }
}
