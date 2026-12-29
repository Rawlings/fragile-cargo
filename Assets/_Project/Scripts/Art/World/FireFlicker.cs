using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>Campfire light flicker (two octaves of Perlin noise, warm colour drift). Visual only; sleeps when the camera is far away.</summary>
    [DisallowMultipleComponent]
    public sealed class FireFlicker : MonoBehaviour
    {
        [SerializeField] private Light _light;
        [SerializeField] private float _baseIntensity = 2.2f;
        [SerializeField] private float _amount = 0.35f;
        [SerializeField] private float _speed = 6f;
        [SerializeField] private float _activeRange = 90f;

        private float _seed;
        private Camera _cam;
        private Color _baseColour;

        /// <summary>Scales the flicker (dusk and distance budget, set by the day cycle); at 0 the light is off.</summary>
        public float Weight { get; set; } = 1f;
        public Light Light => _light;

        private void Awake()
        {
            if (_light == null) _light = GetComponent<Light>();
            _seed = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.61f);
            if (_light != null) _baseColour = _light.color;
        }

        private void Update()
        {
            if (_light == null) return;
            if (_cam == null) _cam = Camera.main;
            bool on = Weight > 0f && (_cam == null || (_cam.transform.position - transform.position).sqrMagnitude < _activeRange * _activeRange);
            if (_light.enabled != on) _light.enabled = on;
            if (!on) return;

            float t = Time.time * _speed;
            float n = Mathf.PerlinNoise(t, _seed) * 0.65f + Mathf.PerlinNoise(t * 2.9f, _seed + 17f) * 0.35f;
            float k = 1f - _amount + _amount * 2f * n;
            _light.intensity = _baseIntensity * k * Weight;
            _light.color = Color.Lerp(_baseColour * 0.85f, _baseColour, n);
        }
    }
}
