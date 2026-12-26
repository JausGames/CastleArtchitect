using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.View
{
    /// <summary>
    /// Mouse orbit view; hold the middle button to rotate and scroll to zoom. Story 061 adds the Title's slow turntable
    /// (<see cref="StartTurntable"/>), an input lock while the front end is up, and <see cref="EaseTo"/>, which eases the
    /// view to a target (the Title's hand-off to the play view). Turntable and ease run on unscaled time.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private Vector3 _targetOffset = Vector3.zero;
        [SerializeField] private float _yaw = 30f;
        [Range(10f, 89f)] [SerializeField] private float _pitch = 55f;
        [Min(1f)] [SerializeField] private float _distance = 26f;
        [Min(0.01f)] [SerializeField] private float _orbitSensitivity = 0.16f;
        [Min(0.01f)] [SerializeField] private float _zoomSensitivity = 0.2f;
        [Min(1f)] [SerializeField] private float _minimumDistance = 4f;
        [Min(1f)] [SerializeField] private float _maximumDistance = 20f;

        private int _orbitSpeedPercent = 100;
        private int _zoomSpeedPercent = 100;
        private bool _inputLocked;
        private float _turntableSpeed;
        private bool _easing;
        private float _easeStart;
        private float _easeSeconds;
        private Vector3 _easeFrom;
        private Vector3 _easeTo;

        /// <summary>The current view as (yaw, pitch, distance), in degrees and world units.</summary>
        public Vector3 View => new Vector3(_yaw, _pitch, _distance);

        /// <summary>Whether mouse orbit and zoom are ignored (the front end is up).</summary>
        public bool InputLocked => _inputLocked;

        /// <summary>Whether the turntable is turning.</summary>
        public bool TurntableOn => _turntableSpeed != 0f;

        /// <summary>Whether an <see cref="EaseTo"/> is running.</summary>
        public bool Easing => _easing;

        /// <summary>Ignore (true) or read (false) the mouse. The turntable and an ease still move the view.</summary>
        public void SetInputLocked(bool locked) => _inputLocked = locked;

        /// <summary>Turn the view around the board at <paramref name="degreesPerSecond"/> (the Title turntable).</summary>
        public void StartTurntable(float degreesPerSecond) => _turntableSpeed = degreesPerSecond;

        /// <summary>Stop the turntable where it is.</summary>
        public void StopTurntable() => _turntableSpeed = 0f;

        /// <summary>
        /// Ease from the current view to (<paramref name="yaw"/>, <paramref name="pitch"/>, <paramref name="distance"/>) over
        /// <paramref name="seconds"/> of unscaled time, the yaw by the shorter way round; 0 or less cuts at once. Mouse input
        /// waits until it ends. Stops the turntable.
        /// </summary>
        public void EaseTo(float yaw, float pitch, float distance, float seconds)
        {
            _turntableSpeed = 0f;
            var to = new Vector3(_yaw + Mathf.DeltaAngle(_yaw, yaw), Mathf.Clamp(pitch, 10f, 89f),
                Mathf.Clamp(distance, _minimumDistance, _maximumDistance));
            if (seconds <= 0f)
            {
                _easing = false;
                SetView(to.x, to.y, to.z);
                return;
            }
            _easeFrom = View;
            _easeTo = to;
            _easeStart = Time.unscaledTime;
            _easeSeconds = seconds;
            _easing = true;
        }

        /// <summary>The smoothstep ease of <see cref="EaseTo"/>: 0 at the start, 1 at the end, flat at both ends.</summary>
        public static float EaseCurve(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Degrees of orbit per pixel of mouse drag: the serialized base times the player's orbit speed.</summary>
        public float OrbitSensitivity => _orbitSensitivity * _orbitSpeedPercent / 100f;

        /// <summary>Distance zoomed per scroll unit: the serialized base times the player's zoom speed.</summary>
        public float ZoomSensitivity => _zoomSensitivity * _zoomSpeedPercent / 100f;

        /// <summary>
        /// The player's orbit speed in percent of the serialized base (story 059; Settings allows 50 to 200). Values
        /// below 1 are held at 1.
        /// </summary>
        public void SetOrbitSpeedPercent(int percent) => _orbitSpeedPercent = Mathf.Max(1, percent);

        /// <summary>The player's zoom speed in percent of the serialized base (story 059). Values below 1 are held at 1.</summary>
        public void SetZoomSpeedPercent(int percent) => _zoomSpeedPercent = Mathf.Max(1, percent);

        /// <summary>Set the scene object around which the view rotates.</summary>
        public void SetTarget(Transform target) => _target = target;

        /// <summary>Allow a focused preview to approach small architectural forms.</summary>
        public void SetMinimumDistance(float distance) =>
            _minimumDistance = Mathf.Clamp(distance, 1f, _maximumDistance);

        /// <summary>Set the initial orbit angles and radius for a preview or camera preset.</summary>
        public void SetView(float yaw, float pitch, float distance)
        {
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, 10f, 89f);
            _distance = Mathf.Clamp(distance, _minimumDistance, _maximumDistance);
            UpdateTransform();
        }

        private void LateUpdate()
        {
            if (_easing)
            {
                float t = (Time.unscaledTime - _easeStart) / _easeSeconds;
                Vector3 view = Vector3.LerpUnclamped(_easeFrom, _easeTo, EaseCurve(t));
                _yaw = view.x;
                _pitch = view.y;
                _distance = view.z;
                if (t >= 1f) _easing = false;
                UpdateTransform();
                return;
            }
            if (_turntableSpeed != 0f) _yaw = Mathf.Repeat(_yaw + _turntableSpeed * Time.unscaledDeltaTime, 360f);
            Mouse mouse = _inputLocked ? null : Mouse.current;
            if (mouse != null)
            {
                if (mouse.middleButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yaw += delta.x * OrbitSensitivity;
                    _pitch = Mathf.Clamp(_pitch - delta.y * OrbitSensitivity, 10f, 89f);
                }
                _distance = Mathf.Clamp(_distance - mouse.scroll.ReadValue().y * ZoomSensitivity,
                    _minimumDistance, _maximumDistance);
            }
            UpdateTransform();
        }

        private void UpdateTransform()
        {
            if (_target == null) return;
            Vector3 focus = _target.position + _targetOffset;
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = focus + rotation * (Vector3.back * _distance);
            transform.LookAt(focus);
        }
    }
}
