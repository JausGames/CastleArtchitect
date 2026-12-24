using System;
using System.Collections.Generic;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>Why a walker left the field.</summary>
    public enum WalkerRemoval
    {
        /// <summary>It was killed through <see cref="Walker.Kill"/>. Only this counts as a kill.</summary>
        Killed,
        /// <summary>It was taken off the field without being killed, for example when the wave was lost.</summary>
        Despawned
    }

    /// <summary>
    /// An enemy unit of any type (story 071), with the stats of its type. Walks the current <see cref="EnemyPath"/> grid point by grid point,
    /// at each point's ground height. When the next cell must be broken, or is the keep, it stops at attack range and strikes it at the
    /// data-defined rate (Story 006), if its type may strike that kind of cell (story 072: a ram never strikes a house, tower or the keep,
    /// and gives up after <see cref="UnitStats.IdleGiveUpSeconds"/>); a sapper blows it up once and is gone. Its look is a
    /// <see cref="WalkerVisual"/> (story 010). A killed walker leaves the count at once but tips over and stays down until
    /// <see cref="Dismiss"/>; a despawned one is destroyed.
    /// Story 073: a climber goes over a climbed point of its route (<see cref="PathStep.ClimbLevels"/>): it walks to the wall's face,
    /// goes straight up, taking <see cref="UnitStats.ClimbTimePerLevel"/> a level, crosses the top and drops down the far side. An archer
    /// (<see cref="UnitStats.Ranged"/>) stops for the nearest tower within its range, even off its route, and its strikes are shots
    /// (<see cref="UnitSurroundings.Shoot"/>) that land when they arrive.
    /// Story 074: the <see cref="DistractionField"/> may turn it off its route to raid a building (<see cref="BeginRaid"/>) and send it
    /// back (<see cref="EndRaid"/>); while it raids, the spawner leaves its route alone. An archer still shoots the nearest tower in range
    /// first, raid or not, and a raid on a tower ends at range like any block on its route.
    /// </summary>
    public sealed class Walker : MonoBehaviour
    {
        // The face of a wall stands about half an edge from its grid point (SiegeLookData.md, damage.patch_centre); a climber climbs
        // there, its body half a body-scale clear of it.
        private const float FaceFraction = 0.5f;

        private UnitStats _stats;
        private GridData _grid;
        private UnitSurroundings _around;
        private IReadOnlyList<PathStep> _steps;
        private int _target;
        private int _lastPoint; // the grid point it last stood on (story 029)
        private readonly Queue<(Vector3 Point, bool Climb)> _legs = new Queue<(Vector3, bool)>(); // story 073: up and over a wall
        private int _plannedFor = -1; // the step whose climb was planned into _legs
        private Action<int, float, Vector2> _strike;
        private WalkerVisual _visual;
        private float _cooldown;
        private float _idle; // seconds spent standing in front of something this type may not strike
        private float _health;
        private float _clearDelay;
        private bool _removed;

        /// <summary>
        /// Story 074: raised when a tower's shot hits this unit and it survives, with the tower's grid point; the distraction field adds
        /// <c>hit_weight</c> toward that tower.
        /// </summary>
        public event Action<Walker, int> HitByTower;

        /// <summary>The grid point this walker last stood on (story 029); raids and returns start from it (story 074).</summary>
        public int LastPoint => _lastPoint;

        /// <summary>Story 074: this unit's distraction score, given by the <see cref="DistractionField"/> when it first sees the unit; null without one.</summary>
        public DistractionScore Distraction { get; set; }

        /// <summary>Story 074: the grid point of the building this unit raids; -1 while it follows its route to the keep.</summary>
        public int RaidTarget { get; private set; } = -1;

        /// <summary>Story 074: whether the raid cue shows above this unit now (screenshot aid).</summary>
        public bool CueShowing => _visual.CueShowing;

        /// <summary>Story 074: whether the unit has left its route to raid a building (<see cref="BeginRaid"/>).</summary>
        public bool IsRaiding => RaidTarget >= 0;

        /// <summary>Raised once when the walker leaves the field, before it is destroyed or tips over.</summary>
        public event Action<Walker, WalkerRemoval> Removed;

        /// <summary>Hits this unit has taken from towers; counted before armour, so a hit that armour reduces still counts.</summary>
        public int HitsTaken { get; private set; }

        /// <summary>The stats of this unit's type, its name included (story 071).</summary>
        public UnitStats Stats => _stats;

        /// <summary>False once the walker was killed or despawned; a fallen walker is not alive.</summary>
        public bool IsAlive => !_removed;

        /// <summary>
        /// The grid point this walker is standing at and striking (story 017, the gatehouse fire bonus); -1 while it walks.
        /// Cleared when it takes a new path.
        /// </summary>
        public int AttackedVertex { get; private set; } = -1;

        /// <summary>Story 073: the grid point of the wall this climber is going up right now; -1 while it walks, crosses the top or drops.</summary>
        public int ClimbingVertex => _legs.Count > 0 && _legs.Peek().Climb && _target < _steps.Count ? _steps[_target].VertexIndex : -1;

        /// <summary>
        /// Create a walker standing on the first cell of <paramref name="path"/> (a border vertex).
        /// <paramref name="strike"/> receives (vertex index, damage, direction from the struck cell toward the walker, in grid XZ).
        /// <paramref name="surroundings"/> (story 073) gives a climber the block height and an archer its towers and shots; without it a
        /// climber does not rise and an archer strikes at once, like any walker.
        /// </summary>
        public static Walker Create(UnitStats stats, SiegeLookSettings.WalkerLook look, Material material, Transform parent,
            GridData grid, EnemyPath path, Action<int, float, Vector2> strike, UnitSurroundings surroundings = null)
        {
            var root = new GameObject("Walker (" + stats.Type + ")");
            root.transform.SetParent(parent, false);
            var walker = root.AddComponent<Walker>();
            walker._stats = stats;
            walker._health = stats.Health;
            walker._grid = grid;
            walker._around = surroundings;
            walker._strike = strike;
            walker._steps = path.Steps;
            walker._clearDelay = look.fallen_clear_delay;
            walker.transform.localPosition = walker.PositionOf(path.Steps[0]);
            walker._target = 0;
            walker._lastPoint = path.Steps[0].VertexIndex;
            // The body is two body-scales tall; the walker's position is its centre.
            walker._visual = WalkerVisual.Build(root.transform, stats.BodyScale * 2f, look, material);
            CastleArchitect.View.GradeExempt.Assign(root); // keeps its colour in Lose (art bible 2.5)
            return walker;
        }

        /// <summary>
        /// Follow a new path from where the walker stands, heading for its nearest cell first. A climber part-way up or down a wall
        /// (story 073) finishes that move first when the new path still goes through the point it was heading for.
        /// </summary>
        public void SetPath(EnemyPath path)
        {
            int heading = _legs.Count > 0 && _target < _steps.Count ? _steps[_target].VertexIndex : -1;
            _steps = path.Steps;
            AttackedVertex = -1;
            for (int i = 0; heading >= 0 && i < _steps.Count; i++)
                if (_steps[i].VertexIndex == heading)
                {
                    _target = i;
                    _plannedFor = i;
                    return;
                }
            _legs.Clear();
            _plannedFor = -1;
            Vector3 here = transform.localPosition;
            float best = float.PositiveInfinity;
            for (int i = 0; i < _steps.Count; i++)
            {
                float distance = (PositionOf(_steps[i]) - here).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                _target = i;
            }
        }

        /// <summary>
        /// Follow a new path that starts at the grid point this walker last stood on (story 029), by grid edges only, so it never
        /// cuts across water: straight on if the path still goes that way, otherwise back to that point first.
        /// </summary>
        public void Reroute(Func<int, EnemyPath> pathFrom)
        {
            int heading = _target < _steps.Count ? _steps[_target].VertexIndex : _lastPoint;
            _steps = pathFrom(_lastPoint).Steps;
            AttackedVertex = -1;
            _legs.Clear();
            _plannedFor = -1;
            _target = _steps.Count > 1 && _steps[1].VertexIndex == heading ? 1 : 0;
        }

        /// <summary>
        /// Story 074: leave the route to raid the building at grid point <paramref name="goal"/>, following <paramref name="path"/> (a
        /// route from <see cref="LastPoint"/> to it, as <see cref="Reroute"/> follows one), and show the cue mark above the head.
        /// </summary>
        public void BeginRaid(int goal, EnemyPath path)
        {
            RaidTarget = goal;
            Reroute(_ => path);
            _visual.Cue();
        }

        /// <summary>Story 074: follow a new route to the raided building (the castle changed during the raid), from <see cref="LastPoint"/>. No cue.</summary>
        public void FollowRaid(EnemyPath path)
        {
            if (IsRaiding) Reroute(_ => path);
        }

        /// <summary>
        /// Story 074: whether the rest of this unit's route (from the point it heads for) still meets what it was planned to meet:
        /// <paramref name="kindAt"/> gives each point's kind now (the keep's point is not asked). False once a block it meant to break
        /// is gone, or a point changed kind, so its route must be searched again; true while it can follow it as it is.
        /// </summary>
        public bool RouteMatches(Func<int, PathCellKind> kindAt)
        {
            for (int i = _target; i < _steps.Count; i++)
                if (_steps[i].Kind != PathCellKind.Keep && kindAt(_steps[i].VertexIndex) != _steps[i].Kind) return false;
            return true;
        }

        /// <summary>
        /// Story 074: the raid is over (its target broke, or the unit gave up): back to a fresh route to the keep, asked of
        /// <paramref name="pathFrom"/> from <see cref="LastPoint"/> (<see cref="Reroute"/>), with the cue mark shown.
        /// </summary>
        public void EndRaid(Func<int, EnemyPath> pathFrom)
        {
            RaidTarget = -1;
            Reroute(pathFrom);
            _visual.Cue();
        }

        /// <summary>Remove the walker as killed. <see cref="TakeDamage"/> calls this when health reaches zero.</summary>
        public void Kill() => Remove(WalkerRemoval.Killed);

        /// <summary>
        /// Take tower damage (Story 007), less the type's armour (story 071, <see cref="UnitStats.DamageAfterArmour"/>); the walker is
        /// killed when its health reaches zero. Ignored once removed. <paramref name="fromTower"/> (story 074) is the grid point of the tower
        /// that shot, or -1; a unit that survives a tower's hit raises <see cref="HitByTower"/>.
        /// </summary>
        public void TakeDamage(float amount, int fromTower = -1)
        {
            if (_removed) return;
            HitsTaken++;
            _health -= _stats.DamageAfterArmour(amount);
            if (_health <= 0f) Kill();
            else
            {
                _visual.Hit();
                if (fromTower >= 0) HitByTower?.Invoke(this, fromTower);
            }
        }

        /// <summary>Remove the walker without a kill (the wave was aborted).</summary>
        public void Despawn() => Remove(WalkerRemoval.Despawned);

        /// <summary>Take a fallen walker off the board, after the data-defined delay.</summary>
        public void Dismiss() => Destroy(gameObject, _clearDelay);

        private void Update()
        {
            if (_removed) return;
            if (Advance()) // standing in front of something it may not strike (story 072): it waits, and may give up
            {
                _idle += Time.deltaTime;
                if (_stats.GivesUpAfter(_idle)) Despawn();
            }
            else _idle = 0f;
        }

        // Walks along the path for this frame, or strikes what blocks it. True when what blocks it is something this type may not strike.
        private bool Advance()
        {
            float budget = _stats.Speed * Time.deltaTime;
            if (_stats.Ranged && ShootNearestTower()) return false; // story 073: a tower in range comes first, on its route or not
            if (_legs.Count > 0 && (budget = WalkLegs(budget)) <= 0f && _legs.Count > 0) return false;
            while (_target < _steps.Count)
            {
                PathStep step = _steps[_target];
                if (step.IsClimb && _plannedFor != _target && PlanClimb(step) && (budget = WalkLegs(budget)) <= 0f && _legs.Count > 0)
                    return false;
                // A block in the way, or the keep itself, is attacked from range instead of walked into.
                bool blocked = step.MustBreak || step.Kind == PathCellKind.Keep;
                float stopAt = blocked ? _stats.AttackRange : 0f;
                Vector3 position = transform.localPosition;
                // Story 073: an archer's range is longer than a grid edge, so it stops as soon as the next block on its route, or the keep,
                // is in range, however many points before it. (A unit with a short reach meets it only on the step before.)
                if (_stats.Ranged && !blocked && TryNextBlockInRange(position, out PathStep ahead, out Vector3 toAhead))
                {
                    Face(toAhead);
                    if (!_stats.CanStrike(ahead.Kind)) { AttackedVertex = -1; return true; }
                    Strike(ahead.VertexIndex, ahead.Kind, toAhead);
                    return false;
                }
                Vector3 toGoal = PositionOf(step) - position;
                float distance = toGoal.magnitude;
                float walk = Mathf.Max(0f, distance - stopAt);
                if (walk <= budget)
                {
                    if (walk > 0f) transform.localPosition = position + toGoal / distance * walk;
                    budget -= walk;
                    if (blocked)
                    {
                        Face(toGoal);
                        if (_stats.CanStrike(step.Kind))
                        {
                            Strike(step.VertexIndex, step.Kind, toGoal);
                            return false;
                        }
                        AttackedVertex = -1;
                        return true;
                    }
                    _lastPoint = step.VertexIndex;
                    _target++;
                    if (step.IsClimb && _target < _steps.Count && PlanDescent(step, _steps[_target]) &&
                        (budget = WalkLegs(budget)) <= 0f && _legs.Count > 0) return false;
                    continue;
                }
                transform.localPosition = position + toGoal / distance * budget;
                Face(toGoal);
                return false;
            }
            return false;
        }

        private void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0f) transform.localRotation = Quaternion.LookRotation(direction);
        }

        private void Strike(int vertex, PathCellKind kind, Vector3 toGoal)
        {
            AttackedVertex = vertex;
            _cooldown -= Time.deltaTime;
            if (_cooldown > 0f) return;
            _cooldown = _stats.AttackInterval;
            Vector2 from = new Vector2(-toGoal.x, -toGoal.z).normalized;
            if (!_stats.Blasts)
            {
                float damage = _stats.StrikeDamageAt(kind);
                // An archer's strike is a shot (story 073): it lands when it arrives, and on nothing if the target is gone by then.
                if (_stats.Ranged && _around != null && _around.Shoot != null) _around.Shoot(this, vertex, damage, from);
                else _strike(vertex, damage, from);
                return;
            }
            // A sapper (story 072): the blast destroys the block whatever its health, or hurts the keep by its data value, and is gone.
            _strike(vertex, kind == PathCellKind.Keep ? _stats.BlastKeepDamage : float.PositiveInfinity, from);
            Despawn();
        }

        // Story 073: the first block on the rest of the route, or the keep, when it lies within attack range of `position`.
        private bool TryNextBlockInRange(Vector3 position, out PathStep ahead, out Vector3 toAhead)
        {
            for (int i = _target; i < _steps.Count; i++)
            {
                if (!_steps[i].MustBreak && _steps[i].Kind != PathCellKind.Keep) continue;
                ahead = _steps[i];
                toAhead = PositionOf(ahead) - position;
                return toAhead.magnitude <= _stats.AttackRange;
            }
            ahead = default;
            toAhead = default;
            return false;
        }

        // Story 073: the archer stops for the nearest tower within its range, wherever it stands, and shoots it. False when none is in range.
        private bool ShootNearestTower()
        {
            if (_around == null) return false;
            Vector3 here = transform.localPosition;
            int tower = _around.NearestTower(new Vector2(here.x, here.z), _stats.AttackRange);
            if (tower < 0) return false;
            Vector2 point = _grid.Vertices[tower];
            Vector3 toTower = new Vector3(point.x - here.x, 0f, point.y - here.z);
            Face(toTower);
            Strike(tower, PathCellKind.Tower, toTower);
            return true;
        }

        // Story 073: from where the climber stands to the face of the wall at `step`, at its feet's height, then straight up to the top.
        // False when it already stands as high as the top (along a wall walk): it walks on.
        private bool PlanClimb(PathStep step)
        {
            _plannedFor = _target;
            Vector3 here = transform.localPosition, top = PositionOf(step);
            if (top.y <= here.y + 1e-4f) return false;
            Vector2 wall = _grid.Vertices[step.VertexIndex], away = new Vector2(here.x, here.z) - wall;
            float reach = away.magnitude;
            float edge = _target > 0 ? Vector2.Distance(wall, _grid.Vertices[_steps[_target - 1].VertexIndex]) : reach;
            Vector2 face = reach > 1e-5f ? wall + away / reach * Mathf.Min(reach, edge * FaceFraction + _stats.BodyScale * 0.5f) : wall;
            _legs.Enqueue((new Vector3(face.x, here.y, face.y), false));
            _legs.Enqueue((new Vector3(face.x, top.y, face.y), true));
            return true;
        }

        // Story 073: off the climbed point `wall` toward `next`: along the top to the far face, then down to the height of `next`. False
        // when `next` stands as high or higher (a wall walk, or a taller wall to climb): nothing to drop.
        private bool PlanDescent(PathStep wall, PathStep next)
        {
            Vector3 here = transform.localPosition, below = PositionOf(next);
            if (below.y >= here.y - 1e-4f) return false;
            Vector2 from = _grid.Vertices[wall.VertexIndex], toward = _grid.Vertices[next.VertexIndex] - from;
            float edge = toward.magnitude;
            if (edge <= 1e-5f) return false;
            Vector2 face = from + toward / edge * Mathf.Min(edge, edge * FaceFraction + _stats.BodyScale * 0.5f);
            _legs.Enqueue((new Vector3(face.x, here.y, face.y), false));
            _legs.Enqueue((new Vector3(face.x, below.y, face.y), false));
            return true;
        }

        // Moves along the planned legs; returns the walking budget left. A climb leg costs the time of the levels it rises
        // (climb_time_per_level each), spent from the same budget; the other legs cost their length.
        private float WalkLegs(float budget)
        {
            while (_legs.Count > 0)
            {
                (Vector3 point, bool climb) = _legs.Peek();
                Vector3 position = transform.localPosition, toPoint = point - position;
                float distance = toPoint.magnitude;
                float height = _around != null ? _around.BlockHeight : 0f;
                float cost = climb && height > 0f ? _stats.Speed * _stats.ClimbTimePerLevel * distance / height : distance;
                Face(toPoint);
                if (cost > budget)
                {
                    transform.localPosition = position + toPoint * (budget / cost);
                    return 0f;
                }
                transform.localPosition = point;
                budget -= cost;
                _legs.Dequeue();
            }
            return budget;
        }

        private void Remove(WalkerRemoval reason)
        {
            if (_removed) return;
            _removed = true;
            Removed?.Invoke(this, reason);
            if (reason == WalkerRemoval.Killed) _visual.Fall(); // stays down until Dismiss
            else Destroy(gameObject);
        }

        private Vector3 PositionOf(PathStep step)
        {
            Vector2 point = _grid.Vertices[step.VertexIndex];
            // The body is two body-scales tall, so lifting by one scale stands it on the ground: the vertex's terrain
            // level (story 028; zero on a flat map). Between two terraces the walker moves straight up the step.
            // A climbed point (story 073) stands it on top of the wall.
            float wall = step.IsClimb && _around != null ? step.ClimbLevels * _around.BlockHeight : 0f;
            return new Vector3(point.x, step.GroundLevel * _grid.TerrainLevelHeight + wall + _stats.BodyScale, point.y);
        }
    }
}
