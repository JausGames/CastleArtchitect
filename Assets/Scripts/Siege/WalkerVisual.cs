using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// The look and motion of the basic walker (story 010, art bible 3.3 and 5): a flat Siege Indigo rounded pebble with one
    /// spike helmet, leaning forward, standing flat on the board. It rocks in a stiff waddle while it moves, squashes and
    /// recoils when hit, and tips over when defeated. Built under a <see cref="Walker"/> whose position is the body centre;
    /// the pivot of this object is at the feet. No face, no limbs. Story 076: a type with a model in <c>UnitModels.asset</c> draws it
    /// in place of the pebble and helmet, with the same motion.
    /// </summary>
    public sealed class WalkerVisual : MonoBehaviour
    {
        // Helmet base sits this fraction of the way up the body so the cone grows out of the dome instead of floating on it.
        private const float HelmetSeat = 0.9f;
        private const int HelmetSides = 8;
        private const float MovingDistanceSquared = 1e-8f;
        private const float WaddleBlendRate = 6f;

        private static Mesh _helmetMesh;

        private SiegeLookSettings.WalkerLook _look;
        private Transform _walker;
        private float _height;
        private float _width;
        private Vector3 _lastPosition;
        private float _phase;
        private float _moving;
        private float _hitAge;
        private float _fallAge = -1f;
        private float _fallSide;

        /// <summary>Whether the walker has been tipped over.</summary>
        public bool HasFallen => _fallAge >= 0f;

        // Story 076: a model leans the models' common lean (its trait is in the mesh); a placeholder its type's own.
        private float Lean => _look.Model != null ? _look.model_lean_degrees : _look.lean_degrees;

        /// <summary>
        /// Build the look under <paramref name="walker"/>, whose total height is <paramref name="height"/>: the type's model when
        /// <paramref name="look"/> has one (story 076), else the pebble and helmet.
        /// </summary>
        public static WalkerVisual Build(Transform walker, float height, SiegeLookSettings.WalkerLook look, Material material)
        {
            var root = new GameObject("Walker Visual");
            root.transform.SetParent(walker, false);
            root.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);

            float width = look.Model != null ? BuildModel(root.transform, look, material) : BuildPlaceholder(root.transform, height, look, material);

            var visual = root.AddComponent<WalkerVisual>();
            visual._look = look;
            visual._walker = walker;
            visual._height = height;
            visual._width = width;
            visual._lastPosition = walker.position;
            visual._hitAge = look.hit_duration;
            visual.Apply();
            return visual;
        }

        // Story 076: the type's model, in walker heights, scaled to the game; returns its width (what it rests on when fallen).
        private static float BuildModel(Transform root, SiegeLookSettings.WalkerLook look, Material material)
        {
            var model = new GameObject("Model");
            model.transform.SetParent(root, false);
            model.transform.localScale = Vector3.one * look.model_height;
            model.AddComponent<MeshFilter>().sharedMesh = look.Model;
            model.AddComponent<MeshRenderer>().sharedMaterial = material;
            return look.Model.bounds.size.x * look.model_height;
        }

        // Story 010's pebble and spike helmet, for a type without a model; returns the body's width.
        private static float BuildPlaceholder(Transform root, float height, SiegeLookSettings.WalkerLook look, Material material)
        {
            float spikeHeight = height * look.spike_height_fraction;
            float bodyHeight = (height - spikeHeight) / HelmetSeat;
            float width = height * look.body_width_ratio;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "Pebble";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(0f, bodyHeight * 0.5f, 0f);
            body.transform.localScale = new Vector3(width, bodyHeight, width * look.body_length_ratio); // z is the way it faces (story 072: a ram is long)
            body.GetComponent<MeshRenderer>().sharedMaterial = material;

            if (spikeHeight > 0f) // story 072: a sapper has none
            {
                var helmet = new GameObject("Spike Helmet");
                helmet.transform.SetParent(root, false);
                helmet.transform.localPosition = new Vector3(0f, bodyHeight * HelmetSeat, 0f);
                float baseDiameter = width * look.spike_base_ratio;
                helmet.transform.localScale = new Vector3(baseDiameter, spikeHeight, baseDiameter);
                helmet.AddComponent<MeshFilter>().sharedMesh = HelmetMesh;
                helmet.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            return width;
        }

        /// <summary>Start the quick squash-and-recoil.</summary>
        public void Hit()
        {
            if (!HasFallen) _hitAge = 0f;
        }

        /// <summary>Tip over onto one side and stay down.</summary>
        public void Fall()
        {
            if (HasFallen) return;
            _fallAge = 0f;
            _fallSide = (GetInstanceID() & 1) == 0 ? 1f : -1f;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            Vector3 position = _walker.position;
            bool moving = (position - _lastPosition).sqrMagnitude > MovingDistanceSquared;
            _lastPosition = position;
            if (HasFallen) _fallAge += deltaTime;
            else
            {
                _moving = Mathf.MoveTowards(_moving, moving ? 1f : 0f, deltaTime * WaddleBlendRate);
                _phase += deltaTime * _look.waddle_steps_per_second * Mathf.PI;
                _hitAge += deltaTime;
            }
            Apply();
        }

        private void Apply()
        {
            if (HasFallen)
            {
                float t = Mathf.Clamp01(_fallAge / _look.fall_duration);
                float eased = t * t;
                // Rolls onto its side about the feet, then is lifted by its own radius so it rests on the board.
                transform.localRotation = Quaternion.Euler(Lean * (1f - eased), 0f, _fallSide * 90f * eased);
                transform.localPosition = new Vector3(0f, -_height * 0.5f + _width * 0.5f * eased, 0f);
                transform.localScale = Vector3.one;
                return;
            }

            float roll = Mathf.Sin(_phase) * _look.waddle_roll_degrees * _moving;
            transform.localRotation = Quaternion.Euler(Lean, 0f, roll);

            float hit = _hitAge < _look.hit_duration ? Mathf.Sin(Mathf.PI * _hitAge / _look.hit_duration) : 0f;
            float squash = _look.hit_squash * hit;
            transform.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);
            transform.localPosition = new Vector3(0f, -_height * 0.5f, -_look.hit_recoil * hit);
        }

        // A cone with its base ring at y = 0 and its apex at y = 1, one unit across.
        private static Mesh HelmetMesh
        {
            get
            {
                if (_helmetMesh != null) return _helmetMesh;
                var vertices = new Vector3[HelmetSides + 2];
                var triangles = new int[HelmetSides * 6];
                for (int side = 0; side < HelmetSides; side++)
                {
                    float angle = side * Mathf.PI * 2f / HelmetSides;
                    vertices[side] = new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
                }
                vertices[HelmetSides] = new Vector3(0f, 1f, 0f);
                vertices[HelmetSides + 1] = Vector3.zero;
                for (int side = 0; side < HelmetSides; side++)
                {
                    int next = (side + 1) % HelmetSides;
                    int at = side * 6;
                    triangles[at] = side; triangles[at + 1] = HelmetSides; triangles[at + 2] = next; // cone side
                    triangles[at + 3] = side; triangles[at + 4] = next; triangles[at + 5] = HelmetSides + 1; // base
                }
                _helmetMesh = new Mesh { name = "Walker spike helmet" };
                _helmetMesh.vertices = vertices;
                _helmetMesh.triangles = triangles;
                _helmetMesh.RecalculateNormals();
                return _helmetMesh;
            }
        }
    }
}
