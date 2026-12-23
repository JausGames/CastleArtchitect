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
    /// An enemy unit of any type (story 071), with the stats of its type; every type behaves as the walker so far. Walks the current <see cref="EnemyPath"/> grid point by grid point, at each point's ground height. When the next cell
    /// must be broken, or is the keep, it stops at attack range and strikes it at the data-defined rate (Story 006).
    /// Its look is a <see cref="WalkerVisual"/> (story 010). A killed walker leaves the count at once but tips over and
    /// stays down until <see cref="Dismiss"/>; a despawned one is destroyed.
    /// </summary>
    public sealed class Walker : MonoBehaviour
    {
        private UnitStats _stats;
        private GridData _grid;
        private IReadOnlyList<PathStep> _steps;
        private int _target;
        private int _lastPoint; // the grid point it last stood on (story 029)
        private Action<int, float, Vector2> _strike;
        private WalkerVisual _visual;
        private float _cooldown;
        private float _health;
        private float _clearDelay;
        private bool _removed;

        /// <summary>Raised once when the walker leaves the field, before it is destroyed or tips over.</summary>
        public event Action<Walker, WalkerRemoval> Removed;

        /// <summary>The stats of this unit's type, its name included (story 071).</summary>
        public UnitStats Stats => _stats;

        /// <summary>False once the walker was killed or despawned; a fallen walker is not alive.</summary>
        public bool IsAlive => !_removed;

        /// <summary>
        /// The grid point this walker is standing at and striking (story 017, the gatehouse fire bonus); -1 while it walks.
        /// Cleared when it takes a new path.
        /// </summary>
        public int AttackedVertex { get; private set; } = -1;

        /// <summary>
        /// Create a walker standing on the first cell of <paramref name="path"/> (a border vertex).
        /// <paramref name="strike"/> receives (vertex index, damage, direction from the struck cell toward the walker, in grid XZ).
        /// </summary>
        public static Walker Create(UnitStats stats, SiegeLookSettings.WalkerLook look, Material material, Transform parent,
            GridData grid, EnemyPath path, Action<int, float, Vector2> strike)
        {
            var root = new GameObject("Walker (" + stats.Type + ")");
            root.transform.SetParent(parent, false);
            var walker = root.AddComponent<Walker>();
            walker._stats = stats;
            walker._health = stats.Health;
            walker._grid = grid;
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

        /// <summary>Follow a new path from where the walker stands, heading for its nearest cell first.</summary>
        public void SetPath(EnemyPath path)
        {
            _steps = path.Steps;
            AttackedVertex = -1;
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
            _target = _steps.Count > 1 && _steps[1].VertexIndex == heading ? 1 : 0;
        }

        /// <summary>Remove the walker as killed. <see cref="TakeDamage"/> calls this when health reaches zero.</summary>
        public void Kill() => Remove(WalkerRemoval.Killed);

        /// <summary>
        /// Take tower damage (Story 007), less the type's armour (story 071, <see cref="UnitStats.DamageAfterArmour"/>); the walker is
        /// killed when its health reaches zero. Ignored once removed.
        /// </summary>
        public void TakeDamage(float amount)
        {
            if (_removed) return;
            _health -= _stats.DamageAfterArmour(amount);
            if (_health <= 0f) Kill();
            else _visual.Hit();
        }

        /// <summary>Remove the walker without a kill (the wave was aborted).</summary>
        public void Despawn() => Remove(WalkerRemoval.Despawned);

        /// <summary>Take a fallen walker off the board, after the data-defined delay.</summary>
        public void Dismiss() => Destroy(gameObject, _clearDelay);

        private void Update()
        {
            if (_removed) return;
            float budget = _stats.Speed * Time.deltaTime;
            while (_target < _steps.Count)
            {
                PathStep step = _steps[_target];
                // A block in the way, or the keep itself, is attacked from range instead of walked into.
                bool attacks = step.MustBreak || step.Kind == PathCellKind.Keep;
                float stopAt = attacks ? _stats.AttackRange : 0f;
                Vector3 position = transform.localPosition;
                Vector3 toGoal = PositionOf(step) - position;
                float distance = toGoal.magnitude;
                float walk = Mathf.Max(0f, distance - stopAt);
                if (walk <= budget)
                {
                    if (walk > 0f) transform.localPosition = position + toGoal / distance * walk;
                    budget -= walk;
                    if (attacks)
                    {
                        Face(toGoal);
                        Strike(step, toGoal);
                        return;
                    }
                    _lastPoint = step.VertexIndex;
                    _target++;
                    continue;
                }
                transform.localPosition = position + toGoal / distance * budget;
                Face(toGoal);
                return;
            }
        }

        private void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0f) transform.localRotation = Quaternion.LookRotation(direction);
        }

        private void Strike(PathStep step, Vector3 toGoal)
        {
            AttackedVertex = step.VertexIndex;
            _cooldown -= Time.deltaTime;
            if (_cooldown > 0f) return;
            _cooldown = _stats.AttackInterval;
            _strike(step.VertexIndex, _stats.Damage, new Vector2(-toGoal.x, -toGoal.z).normalized);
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
            return new Vector3(point.x, step.GroundLevel * _grid.TerrainLevelHeight + _stats.BodyScale, point.y);
        }
    }
}
