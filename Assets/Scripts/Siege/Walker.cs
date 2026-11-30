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
        /// <summary>It reached the keep cell (own call for this story: counts as the walker's end).</summary>
        ReachedKeep,
        /// <summary>It was killed through <see cref="Walker.Kill"/>.</summary>
        Killed
    }

    /// <summary>
    /// The one enemy type. Walks the current <see cref="EnemyPath"/> quad centre by quad centre.
    /// It does not break anything yet: damage and breaches are Story 006.
    /// </summary>
    public sealed class Walker : MonoBehaviour
    {
        private WalkerStats _stats;
        private GridData _grid;
        private IReadOnlyList<PathStep> _steps;
        private int _target;
        private bool _removed;

        /// <summary>Raised once when the walker leaves the field, before it is destroyed.</summary>
        public event Action<Walker, WalkerRemoval> Removed;

        /// <summary>Create a walker standing on the first cell of <paramref name="path"/> (a map-edge quad).</summary>
        public static Walker Create(WalkerStats stats, Material material, Transform parent, GridData grid, EnemyPath path)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Walker";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(parent, false);
            body.transform.localScale = Vector3.one * stats.BodyScale;
            if (material != null) body.GetComponent<MeshRenderer>().sharedMaterial = material;
            var walker = body.AddComponent<Walker>();
            walker._stats = stats;
            walker._grid = grid;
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

        /// <summary>Remove the walker as killed. Story 006 calls this when damage kills it.</summary>
        public void Kill() => Remove(WalkerRemoval.Killed);

        private void Update()
        {
            float budget = _stats.Speed * Time.deltaTime;
            while (_target < _steps.Count)
            {
                Vector3 position = transform.localPosition;
                Vector3 toGoal = CentreOf(_steps[_target].QuadIndex) - position;
                float distance = toGoal.magnitude;
                if (distance <= budget)
                {
                    transform.localPosition = position + toGoal;
                    budget -= distance;
                    _target++;
                    continue;
                }
                transform.localPosition = position + toGoal / distance * budget;
                transform.localRotation = Quaternion.LookRotation(new Vector3(toGoal.x, 0f, toGoal.z));
                return;
            }
            Remove(WalkerRemoval.ReachedKeep);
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
