using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.View
{
    /// <summary>Mouse orbit view; hold the middle button to rotate and scroll to zoom.</summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private Vector3 _targetOffset = Vector3.zero;
        [SerializeField] private float _yaw = 30f;
        [Range(10f, 89f)] [SerializeField] private float _pitch = 55f;
        [Min(1f)] [SerializeField] private float _distance = 26f;
        [Min(0.01f)] [SerializeField] private float _orbitSensitivity = 0.16f;
        [Min(0.01f)] [SerializeField] private float _zoomSensitivity = 0.05f;
        [Min(1f)] [SerializeField] private float _minimumDistance = 8f;
        [Min(1f)] [SerializeField] private float _maximumDistance = 50f;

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
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.middleButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yaw += delta.x * _orbitSensitivity;
                    _pitch = Mathf.Clamp(_pitch - delta.y * _orbitSensitivity, 10f, 89f);
                }
                _distance = Mathf.Clamp(_distance - mouse.scroll.ReadValue().y * _zoomSensitivity,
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
