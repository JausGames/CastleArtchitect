using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>The buildings a <see cref="DistractionField"/> weighs (story 074): the castle seen through what the rule needs, so tests need no scene.</summary>
    public interface IDistractionCastle
    {
        /// <summary>Raised whenever the castle changes (a block placed, removed or destroyed).</summary>
        event Action Changed;

        /// <summary>
        /// Fill <paramref name="vertices"/> and <paramref name="kinds"/> (both cleared first) with every ground-level building that is a
        /// distraction target (<see cref="DistractionSettings.KindOf"/> not <see cref="DistractionKind.None"/>: never the keep), in
        /// ascending grid point order, with its path kind.
        /// </summary>
        void CollectBuildings(List<int> vertices, List<PathCellKind> kinds);
    }

    /// <summary>
    /// The game's castle as an <see cref="IDistractionCastle"/> (story 074): every grid point's ground-level kind as the pathfinder reads
    /// it (<see cref="EnemyPathfinder.KindOf"/>), so a gate, gatehouse or drawbridge point counts too, and the keep never does. The kinds come
    /// from the director's <see cref="PathGraph"/> of the current castle, shared with the raid searches, so the blocks are read once a change.
    /// </summary>
    public sealed class CastleBuildings : IDistractionCastle
    {
        private readonly VertexCastleState _castle;
        private readonly Func<PathGraph> _graph;

        /// <summary>Wrap <paramref name="castle"/>; <paramref name="graph"/> gives the path graph of its current state.</summary>
        public CastleBuildings(VertexCastleState castle, Func<PathGraph> graph)
        {
            _castle = castle;
            _graph = graph;
        }

        /// <inheritdoc/>
        public event Action Changed
        {
            add => _castle.StateChanged += value;
            remove => _castle.StateChanged -= value;
        }

        /// <inheritdoc/>
        public void CollectBuildings(List<int> vertices, List<PathCellKind> kinds)
        {
            vertices.Clear();
            kinds.Clear();
            PathCellKind[] all = _graph().Kinds;
            for (int v = 0; v < all.Length; v++)
            {
                PathCellKind kind = all[v];
                if (DistractionSettings.KindOf(kind) == DistractionKind.None) continue;
                vertices.Add(v);
                kinds.Add(kind);
            }
        }
    }

    /// <summary>
    /// Story 074, the organic siege: drives every unit's <see cref="DistractionScore"/> (the score, fade, threshold and cooldown rules are
    /// written there). Owned by the <see cref="SiegeDirector"/> and ticked once a frame during Test, right after the spawner. Each tick:
    /// <list type="number">
    /// <item><b>New units.</b> A unit seen for the first time in the alive list (spawn order) gets its score, its threshold drawn from the
    /// wave's random stream (<see cref="StartWave"/>), so the same wave and seed always give the same thresholds.</item>
    /// <item><b>Return.</b> A raider whose target point is no building it may strike any more (destroyed) ends its raid: its scores reset,
    /// its cooldown starts and it takes a fresh route to the keep from its last grid point. When the castle changed and the rest of a
    /// raider's route no longer meets what it was planned to (<see cref="Walker.RouteMatches"/>: a block on it is gone), its path to the
    /// target is searched again; if its approach now costs more than <c>give_up_path_cost</c> it gives up and returns the same way.</item>
    /// <item><b>Score.</b> Each unit on its route, out of cooldown, with a threshold above 0, gains <c>near_weight[kind] x dt</c> toward
    /// every building within <c>near_radius</c> (grid XZ) whose kind it may strike (<see cref="UnitStats.CanStrike"/>), except the block it
    /// is striking right now. A tower's hit adds <c>hit_weight</c> toward that tower the moment it lands (<see cref="Walker.HitByTower"/>).</item>
    /// <item><b>Divert</b>, in spawn order. A unit whose score tips (<see cref="DistractionScore.Tip"/>) asks for a path to that building.
    /// Approach cost above <c>give_up_path_cost</c> (<see cref="ApproachCost"/>): it gives up (scores reset, cooldown). Its type already
    /// <see cref="UnitStats.GroupSize"/> strong on the building: refused, that one score forgotten, no cooldown. Otherwise it turns on the
    /// building (<see cref="Walker.BeginRaid"/>, with the cue mark).</item>
    /// <item><b>Call</b> (owner decision 2026-12-24), breadth first so the order is fixed. A unit that diverts at chain depth d calls every
    /// other unit within <c>raid_call_radius</c> on its route, out of cooldown, threshold above 0, that may strike the building and whose
    /// type's group on it is not full: each gains <see cref="CallPoints"/> = <c>raid_call_points x raid_call_chain_factor^d x (1 -
    /// distance / raid_call_radius)</c> toward it, the nearest the most. One whose score toward that building now reaches its own threshold
    /// diverts the same way (path, give-up, group cap) at depth d + 1 and calls in turn.</item>
    /// <item><b>Fade.</b> Every score fades and every cooldown runs down (<see cref="DistractionScore.Tick"/>).</item>
    /// </list>
    /// Archers keep their own targeting (the nearest tower in range first); a raid on a tower ends at range like any block on a route.
    /// A raider killed or despawned simply leaves. No allocation per tick once the lists have grown.
    /// </summary>
    public sealed class DistractionField : IDisposable
    {
        private readonly DistractionSettings _settings;
        private readonly IDistractionCastle _castle;
        private readonly IReadOnlyList<Vector2> _points;
        private readonly IReadOnlyList<Walker> _alive;
        private readonly Func<Walker, int, EnemyPath> _raidPath;
        private readonly Func<Walker, Func<int, EnemyPath>> _returnPath;
        private readonly Func<PathCellKind, float> _breakCost;
        private readonly List<int> _buildings = new List<int>();
        private readonly List<PathCellKind> _kinds = new List<PathCellKind>();
        private readonly Dictionary<(int Goal, UnitStats Stats, int Start), EnemyPath> _paths = new Dictionary<(int, UnitStats, int), EnemyPath>();
        private readonly Queue<(Walker Caller, int Goal, int Depth)> _calls = new Queue<(Walker, int, int)>();
        private readonly Action<Walker, int> _onHit;
        private readonly Func<int, PathCellKind> _kindAt; // KindAt, made once: asked for every raider after a castle change
        private System.Random _stream = new System.Random(0);
        private bool _stale = true;      // the building list must be rebuilt
        private bool _castleChanged;     // raid paths must be searched again

        /// <summary>Raised when a unit turns on a building: (the unit, the building's grid point, call-chain depth; 0 for its own score).</summary>
        public event Action<Walker, int, int> Diverted;

        /// <summary>
        /// Raised when a unit is back on its route: (the unit, the building's grid point, gave up). Gave up is true when it dropped a target
        /// it could not reach (before or during the raid), false when the target broke.
        /// </summary>
        public event Action<Walker, int, bool> Returned;

        /// <summary>Off: no unit is adopted, scored or diverted (a check stage compares a wave with and without). On by default.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>The settings in use.</summary>
        public DistractionSettings Settings => _settings;

        /// <summary>Milliseconds the last <see cref="Tick"/> took, measured inside it (story 074 AC-7).</summary>
        public double LastTickMilliseconds { get; private set; }

        /// <summary>
        /// Create the field. <paramref name="points"/> are the grid vertex positions (grid XZ, the walkers' local space);
        /// <paramref name="alive"/> the units on the field in spawn order (<see cref="WaveSpawner.Alive"/>); <paramref name="raidPath"/>
        /// gives a unit's route from its <see cref="Walker.LastPoint"/> to a goal point (<see cref="EnemyPathfinder"/>'s goal overload, with
        /// the unit's strike and climb rules); <paramref name="returnPath"/> its route to the keep from a grid point, for
        /// <see cref="Walker.EndRaid"/>; <paramref name="breakCost"/> the path cost of breaking a block of a kind
        /// (<see cref="EnemyPathfinder.CostOf"/>), for <see cref="ApproachCost"/>.
        /// </summary>
        public DistractionField(DistractionSettings settings, IDistractionCastle castle, IReadOnlyList<Vector2> points, IReadOnlyList<Walker> alive,
            Func<Walker, int, EnemyPath> raidPath, Func<Walker, Func<int, EnemyPath>> returnPath, Func<PathCellKind, float> breakCost)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _castle = castle ?? throw new ArgumentNullException(nameof(castle));
            _points = points;
            _alive = alive;
            _raidPath = raidPath;
            _returnPath = returnPath;
            _breakCost = breakCost;
            _onHit = OnHit;
            _kindAt = KindAt;
            _castle.Changed += MarkStale;
        }

        /// <summary>
        /// Begin a wave: the threshold stream restarts from <paramref name="seed"/> (the director passes the wave index; story 084's run
        /// seed will join it). Units of the last wave are gone by now.
        /// </summary>
        public void StartWave(int seed)
        {
            _stream = new System.Random(seed);
            _calls.Clear();
            _paths.Clear();
            _stale = true;
        }

        /// <summary>Stop listening to the castle.</summary>
        public void Dispose() => _castle.Changed -= MarkStale;

        /// <summary>
        /// The path cost a raid weighs against <c>give_up_path_cost</c>: <paramref name="path"/>'s total (its goal costs nothing) without
        /// the entry cost of the step right before the goal when that step must be broken. A house is always ringed by blocks (every
        /// neighbour of a house point is occupied, <see cref="VertexClassifier"/>), so reaching one means breaking the one block in front of
        /// it; any block further out still counts, so a house behind a wall is given up. Infinite for a missing path.
        /// </summary>
        public static float ApproachCost(EnemyPath path, Func<PathCellKind, float> breakCost)
        {
            if (path == null || path.Steps.Count == 0) return float.PositiveInfinity;
            float cost = path.TotalCost;
            int count = path.Steps.Count;
            if (count >= 2 && path.Steps[count - 2].MustBreak) cost -= breakCost(path.Steps[count - 2].Kind);
            return cost;
        }

        /// <summary>
        /// The points a called unit gains: <c>raid_call_points x raid_call_chain_factor^depth x (1 - distance / raid_call_radius)</c>;
        /// 0 at or beyond the radius.
        /// </summary>
        public static float CallPoints(DistractionSettings settings, float distance, int depth)
        {
            if (!(settings.RaidCallRadius > 0f) || distance >= settings.RaidCallRadius) return 0f;
            return settings.RaidCallPoints * Mathf.Pow(settings.RaidCallChainFactor, depth) * (1f - distance / settings.RaidCallRadius);
        }

        /// <summary>
        /// Story 074's near rule for one unit and one tick: <paramref name="score"/> gains <c>near_weight[kind] x deltaTime</c> toward
        /// each building of <paramref name="vertices"/> / <paramref name="kinds"/> within <c>near_radius</c> of <paramref name="position"/>
        /// (grid XZ) whose kind <paramref name="stats"/> may strike, except <paramref name="attacked"/> (the block it strikes now).
        /// </summary>
        public static void ScoreNear(DistractionSettings settings, DistractionScore score, UnitStats stats, Vector2 position, int attacked,
            IReadOnlyList<int> vertices, IReadOnlyList<PathCellKind> kinds, IReadOnlyList<Vector2> points, float deltaTime)
        {
            if (!score.CanScore) return;
            float reach = settings.NearRadius * settings.NearRadius;
            for (int i = 0; i < vertices.Count; i++)
            {
                int vertex = vertices[i];
                if (vertex == attacked || !stats.CanStrike(kinds[i])) continue;
                if ((points[vertex] - position).sqrMagnitude > reach) continue;
                score.Add(vertex, settings.NearWeightOf(kinds[i]) * deltaTime);
            }
        }

        /// <summary>Advance the field by <paramref name="deltaTime"/> seconds (see the class summary for the order).</summary>
        public void Tick(float deltaTime)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            if (Enabled) Step(deltaTime);
            LastTickMilliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        /// <summary>The path kind of the building at grid point <paramref name="vertex"/> as last collected; <see cref="PathCellKind.Open"/> when none.</summary>
        public PathCellKind KindAt(int vertex)
        {
            int at = _buildings.BinarySearch(vertex);
            return at >= 0 ? _kinds[at] : PathCellKind.Open;
        }

        private void Step(float deltaTime)
        {
            if (_stale)
            {
                _stale = false;
                _castleChanged = true;
                _castle.CollectBuildings(_buildings, _kinds);
            }
            _paths.Clear();

            // New units, in spawn order: each takes the next number of the wave's stream.
            for (int i = 0; i < _alive.Count; i++)
            {
                Walker unit = _alive[i];
                if (unit.Distraction != null) continue;
                unit.Distraction = new DistractionScore(DistractionScore.DrawThreshold(unit.Stats.DistractionThreshold,
                    unit.Stats.DistractionVariation, _stream));
                unit.HitByTower += _onHit;
            }

            // Returns, and raid routes after a castle change.
            for (int i = 0; i < _alive.Count; i++)
            {
                Walker unit = _alive[i];
                if (!unit.IsAlive || !unit.Distraction.IsRaiding) continue;
                int goal = unit.Distraction.RaidTarget;
                PathCellKind kind = KindAt(goal);
                if (kind == PathCellKind.Open || !unit.Stats.CanStrike(kind)) Return(unit, goal, false);
                else if (_castleChanged && !unit.RouteMatches(_kindAt)) // blocks only fall during a wave: an unbroken route still holds
                {
                    EnemyPath path = RaidPath(unit, goal);
                    if (ApproachCost(path, _breakCost) > _settings.GiveUpPathCost) Return(unit, goal, true);
                    else unit.FollowRaid(path);
                }
            }
            _castleChanged = false;

            // Score.
            for (int i = 0; i < _alive.Count; i++)
            {
                Walker unit = _alive[i];
                if (!unit.IsAlive) continue;
                ScoreNear(_settings, unit.Distraction, unit.Stats, PositionOf(unit), unit.AttackedVertex, _buildings, _kinds, _points, deltaTime);
            }

            // Divert, then the call chain of each divert.
            for (int i = 0; i < _alive.Count; i++)
            {
                Walker unit = _alive[i];
                if (!unit.IsAlive) continue;
                int tip = unit.Distraction.Tip();
                if (tip < 0 || !TryDivert(unit, tip, 0)) continue;
                _calls.Enqueue((unit, tip, 0));
                while (_calls.Count > 0) Call(_calls.Dequeue());
            }

            // Fade and cooldowns.
            for (int i = 0; i < _alive.Count; i++)
                _alive[i].Distraction.Tick(deltaTime, _settings.FadePerSecond);
        }

        private void Call((Walker Caller, int Goal, int Depth) call)
        {
            PathCellKind kind = KindAt(call.Goal);
            Vector2 from = PositionOf(call.Caller);
            for (int i = 0; i < _alive.Count; i++)
            {
                Walker unit = _alive[i];
                if (unit == call.Caller || !unit.IsAlive || !unit.Distraction.CanScore || !unit.Stats.CanStrike(kind)) continue;
                float points = CallPoints(_settings, Vector2.Distance(PositionOf(unit), from), call.Depth);
                if (points <= 0f || GroupOn(call.Goal, unit.Stats) >= unit.Stats.GroupSize) continue;
                unit.Distraction.Add(call.Goal, points);
                if (unit.Distraction.Passes(call.Goal) && TryDivert(unit, call.Goal, call.Depth + 1))
                    _calls.Enqueue((unit, call.Goal, call.Depth + 1));
            }
        }

        // The divert rule for one unit and one building; true when it turned on it.
        private bool TryDivert(Walker unit, int goal, int depth)
        {
            DistractionScore score = unit.Distraction;
            // Already striking it (an archer shooting the tower, a unit at the block on its route): no raid needed.
            if (goal == unit.AttackedVertex || GroupOn(goal, unit.Stats) >= unit.Stats.GroupSize)
            {
                score.Clear(goal);
                return false;
            }
            EnemyPath path = RaidPath(unit, goal);
            if (ApproachCost(path, _breakCost) > _settings.GiveUpPathCost)
            {
                score.Reset(_settings.CooldownSeconds);
                Returned?.Invoke(unit, goal, true);
                return false;
            }
            score.BeginRaid(goal, depth);
            unit.BeginRaid(goal, path);
            Diverted?.Invoke(unit, goal, depth);
            return true;
        }

        private void Return(Walker unit, int goal, bool gaveUp)
        {
            unit.Distraction.Reset(_settings.CooldownSeconds);
            unit.EndRaid(_returnPath(unit));
            Returned?.Invoke(unit, goal, gaveUp);
        }

        // Units of this type raiding this building now.
        private int GroupOn(int goal, UnitStats stats)
        {
            int count = 0;
            for (int i = 0; i < _alive.Count; i++)
                if (_alive[i].IsAlive && _alive[i].RaidTarget == goal && _alive[i].Stats == stats) count++;
            return count;
        }

        // One search per (goal, type, start point) within a tick.
        private EnemyPath RaidPath(Walker unit, int goal)
        {
            var key = (goal, unit.Stats, unit.LastPoint);
            if (_paths.TryGetValue(key, out EnemyPath path)) return path;
            return _paths[key] = _raidPath(unit, goal);
        }

        private void OnHit(Walker unit, int tower)
        {
            if (!Enabled || unit.Distraction == null) return;
            PathCellKind kind = KindAt(tower);
            if (kind == PathCellKind.Open || !unit.Stats.CanStrike(kind)) return;
            unit.Distraction.Add(tower, _settings.HitWeight);
        }

        private static Vector2 PositionOf(Walker unit)
        {
            Vector3 position = unit.transform.localPosition;
            return new Vector2(position.x, position.z);
        }

        private void MarkStale() => _stale = true;
    }
}
