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
    /// The one enemy type. Walks the current <see cref="EnemyPath"/> quad centre by quad centre. When the next cell
    /// must be broken, or is the keep, it stops at attack range and strikes it at the data-defined rate (Story 006).
    /// </summary>
    public sealed class Walker : MonoBehaviour
    {
        private WalkerStats _stats;
        private GridData _grid;
        private IReadOnlyList<PathStep> _steps;
        private int _target;
        private Action<int, float> _strike;
        private float _cooldown;
        private float _health;
        private bool _removed;

        /// <summary>Raised once when the walker leaves the field, before it is destroyed.</summary>
        public event Action<Walker, WalkerRemoval> Removed;

        /// <summary>Create a walker standing on the first cell of <paramref name="path"/> (a map-edge quad).</summary>
        public static Walker Create(WalkerStats stats, Material material, Transform parent, GridData grid, EnemyPath path,
            Action<int, float> strike)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Walker";
            Destroy(body.GetComponent<Collider>());
            body.layer = CastleArchitect.View.GradeExempt.Layer; // keeps its colour in Lose (art bible 2.5)
            body.transform.SetParent(parent, false);
            body.transform.localScale = Vector3.one * stats.BodyScale;
            if (material != null) body.GetComponent<MeshRenderer>().sharedMaterial = material;
            var walker = body.AddComponent<Walker>();
            walker._stats = stats;
            walker._health = stats.Health;
            walker._grid = grid;
            walker._strike = strike;
            walker._steps = path.Steps;
            walker.transform.localPosition = walker.CentreOf(path.Steps[0].QuadIndex);
            walker._target = 0;
            return walker;
        }

        /// <summary>Follow a new path from where the walker stands, heading for its nearest cell first.</summary>
        public void SetPath(EnemyPath path)
        {
            _steps = path.Steps;
            Vector3 here = transform.localPosition;
            float best = float.PositiveInfinity;
            for (int i = 0; i < _steps.Count; i++)
            {
                float distance = (CentreOf(_steps[i].QuadIndex) - here).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                _target = i;
            }
        }

        /// <summary>Remove the walker as killed. <see cref="TakeDamage"/> calls this when health reaches zero.</summary>
        public void Kill() => Remove(WalkerRemoval.Killed);

        /// <summary>Take tower damage (Story 007); the walker is killed when its health reaches zero. Ignored once removed.</summary>
        public void TakeDamage(float amount)
        {
            if (_removed) return;
            _health -= amount;
            if (_health <= 0f) Kill();
        }

        /// <summary>Remove the walker without a kill (the wave was aborted).</summary>
        public void Despawn() => Remove(WalkerRemoval.Despawned);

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
                Vector3 toGoal = CentreOf(step.QuadIndex) - position;
                float distance = toGoal.magnitude;
                float walk = Mathf.Max(0f, distance - stopAt);
                if (walk <= budget)
                {
                    if (walk > 0f) transform.localPosition = position + toGoal / distance * walk;
                    budget -= walk;
                    if (attacks)
                    {
                        Face(toGoal);
                        Strike(step);
                        return;
                    }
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

        private void Strike(PathStep step)
        {
            _cooldown -= Time.deltaTime;
            if (_cooldown > 0f) return;
            _cooldown = _stats.AttackInterval;
            _strike(step.QuadIndex, _stats.Damage);
        }

        private void Remove(WalkerRemoval reason)
        {
            if (_removed) return;
            _removed = true;
            Removed?.Invoke(this, reason);
            Destroy(gameObject);
        }

        private Vector3 CentreOf(int quadIndex)
        {
            int[] quad = _grid.Quads[quadIndex];
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < 4; i++) centre += _grid.Vertices[quad[i]];
            centre *= 0.25f;
            // The capsule is two body-scales tall, so lifting by one scale stands it on the ground.
            return new Vector3(centre.x, _stats.BodyScale, centre.y);
        }

    }
}
