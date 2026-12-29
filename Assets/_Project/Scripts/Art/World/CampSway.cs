using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>Gentle wind sway for hanging things (lanterns, laundry, tarps): a slow sine roll/pitch around the pivot. Cached transform, no allocation.</summary>
    [DisallowMultipleComponent]
    public sealed class CampSway : MonoBehaviour
    {
        [SerializeField] private float _degrees = 3f;
        [SerializeField] private float _speed = 0.9f;
        [SerializeField] private float _activeRange = 70f;

        private Transform _t;
        private Quaternion _rest;
        private float _phase;
        private Camera _cam;

        private void Awake()
        {
            _t = transform;
            _rest = _t.localRotation;
            _phase = Mathf.Abs(_t.position.x * 0.73f + _t.position.z * 1.37f);
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam != null && (_cam.transform.position - _t.position).sqrMagnitude > _activeRange * _activeRange) return;
            float a = Time.time * _speed + _phase;
            float roll = Mathf.Sin(a) * _degrees + Mathf.Sin(a * 2.3f + 1.1f) * _degrees * 0.35f;
            float pitch = Mathf.Sin(a * 0.8f + 2f) * _degrees * 0.6f;
            _t.localRotation = _rest * Quaternion.Euler(pitch, 0f, roll);
        }
    }
}
