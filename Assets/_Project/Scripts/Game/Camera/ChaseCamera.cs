using FragileCargo.Core;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Simple smoothed chase camera for the greybox spike. (Cinemachine arrives with the real camera rig.)
    /// With <see cref="External"/> set the <see cref="PlayerCameraRig"/> pulls poses via <see cref="Step"/> and applies/blends them itself.
    /// </summary>
    public sealed class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private float _distance = 15.5f;
        [SerializeField] private float _height = 5.8f;
        [SerializeField] private float _positionSharpness = 6f;
        [SerializeField] private float _headingSharpness = 3f;
        [Tooltip("The camera looks at a point this far ahead of the car, so the road ahead and the trailer behind both fit.")]
        [SerializeField] private float _lookAhead = 1.5f;

        /// <summary>When true this component does not move the camera; its owner calls <see cref="Step"/>.</summary>
        public bool External { get; set; }

        /// <summary>0..1: 0 = the close arm just outside the cockpit, 1 = the full chase arm (BusArtConfig). Smoothed so the wheel zooms continuously.</summary>
        public float Zoom { get; set; } = 1f;
        private float _zoomSmooth = 1f;

        public Transform Target => _target;

        private void Awake()
        {
        }

        public void SetTarget(Transform target)
        {
            _target = target;
            _initialised = false;
            _zoomSmooth = Zoom;
        }

        private float _heading, _speed;
        private Vector3 _lastTargetPos;
        private float _turn, _lastTargetHeading; // 0..1 smoothed "how hard is the car turning"
        private bool _initialised;
        private Vector3 _position;
        private float _lastVy, _shake, _shakeSeed;
        private float _arm = 1f; // spring-arm fraction of the way to the desired position that is clear of walls

        private void LateUpdate()
        {
            if (External) return;
            if (Step(Time.deltaTime, out Vector3 position, out Quaternion rotation)) transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Advances the smoothing by <paramref name="dt"/> and returns the pose a chase camera would have; false without a target.</summary>
        public bool Step(float dt, out Vector3 position, out Quaternion rotation)
        {
            position = transform.position;
            rotation = transform.rotation;
            if (_target == null) return false;
            Vector3 forward = _target.forward;
            forward.y = 0f;
            float targetHeading = forward.sqrMagnitude > 1e-4f ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : _heading;

            if (!_initialised) { _heading = targetHeading; _position = transform.position; _initialised = true; _lastTargetPos = _target.position; _speed = 0f; _turn = 0f; _lastTargetHeading = targetHeading; }
            if (dt > 1e-4f)
            {
                Vector3 moved = _target.position - _lastTargetPos;
                moved.y = 0f;
                _speed = Mathf.Lerp(_speed, Mathf.Min(moved.magnitude / dt, 60f), 1f - Mathf.Exp(-1.5f * dt)); // smoothed so bumps do not jerk the aim
            }
            if (dt > 1e-4f)
            {
                // Bump shake: sudden vertical acceleration of the car (kerbs, landings, log hops) jolts the camera, decaying fast.
                float vy = (_target.position.y - _lastTargetPos.y) / dt;
                float accel = Mathf.Abs(vy - _lastVy) / dt;
                _lastVy = vy;
                BusArtConfig sc = BusArtConfig.Active;
                float hit = Mathf.Clamp01((accel - sc.BumpShakeDeadZone) / Mathf.Max(1f, sc.BumpShakeMaxAccel - sc.BumpShakeDeadZone));
                _shake = Mathf.Max(_shake * Mathf.Exp(-7f * dt), hit);
            }
            _lastTargetPos = _target.position;
            if (dt > 1e-4f)
            {
                // Only while moving: nudging the wheel at a standstill must not shift the frame.
                float rate = _speed > 1f ? Mathf.Abs(Mathf.DeltaAngle(_lastTargetHeading, targetHeading)) / dt : 0f;
                _lastTargetHeading = targetHeading;
                _turn = Mathf.Lerp(_turn, Mathf.Clamp01(rate / Mathf.Max(1f, BusArtConfig.Active.ChaseTurnFullRate)), 1f - Mathf.Exp(-1.5f * dt));
            }
            _heading = Mathf.LerpAngle(_heading, targetHeading, 1f - Mathf.Exp(-_headingSharpness * dt));

            _zoomSmooth = Mathf.Lerp(_zoomSmooth, Zoom, 1f - Mathf.Exp(-10f * dt));
            BusArtConfig cfg = BusArtConfig.Active;
            float distance = Mathf.Lerp(cfg.ChaseMinDistance, cfg.ChaseDistance, _zoomSmooth);
            float height = Mathf.Lerp(cfg.ChaseMinHeight, cfg.ChaseHeight, _zoomSmooth);
            float lookAhead = Mathf.Lerp(cfg.ChaseMinLookAhead, cfg.ChaseLookAhead, _zoomSmooth);
            Quaternion yaw = Quaternion.Euler(0f, _heading, 0f);
            float side = cfg.ChaseSideOffset * Mathf.Clamp01(_zoomSmooth);
            float fast = Mathf.Clamp01(_speed / Mathf.Max(1f, cfg.ChaseLookAheadSpeed)) * _zoomSmooth;
            distance += cfg.ChaseSpeedPullBack * fast;
            height += cfg.ChaseSpeedPullBack * 0.4f * fast;
            float turning = _turn * _zoomSmooth;
            distance += cfg.ChaseTurnPullBack * turning;
            lookAhead -= cfg.ChaseTurnAimCut * turning;
            Vector3 desired = _target.position - yaw * Vector3.forward * distance + yaw * Vector3.right * side + Vector3.up * height;
            lookAhead += cfg.ChaseSpeedLookAhead * Mathf.Clamp01(_speed / Mathf.Max(1f, cfg.ChaseLookAheadSpeed)) * _zoomSmooth;
            _position = Vector3.Lerp(_position, desired, 1f - Mathf.Exp(-_positionSharpness * dt));
            Vector3 aim = _target.position + yaw * Vector3.forward * lookAhead + Vector3.up * Mathf.Lerp(0.9f, cfg.ChaseAimHeight, _zoomSmooth);
            // Spring arm from the aim point to the smoothed position: pull in at once when terrain/walls are in the way, ease back out.
            Vector3 arm = _position - aim;
            float len = arm.magnitude;
            if (len > 0.1f)
            {
                float clear = PlayerCameraRig.ClearDistance(aim, arm / len, len, 0.4f, null) / len;
                _arm = clear < _arm ? clear : Mathf.Lerp(_arm, clear, 1f - Mathf.Exp(-2.5f * dt));
                position = aim + arm * Mathf.Max(_arm, 0.08f);
            }
            else position = _position;
            rotation = Quaternion.LookRotation(aim - position, Vector3.up);
            if (_shake > 0.01f)
            {
                BusArtConfig sc = BusArtConfig.Active;
                _shakeSeed += dt * 38f;
                float a = _shake * _shake;
                float n1 = Mathf.PerlinNoise(_shakeSeed, 0.7f) - 0.5f, n2 = Mathf.PerlinNoise(3.1f, _shakeSeed) - 0.5f, n3 = Mathf.PerlinNoise(_shakeSeed, 9.3f) - 0.5f;
                rotation *= Quaternion.Euler(n1 * 2f * sc.BumpShakeMaxDegrees * a, 0f, n3 * 2f * sc.BumpShakeMaxDegrees * a);
                position += Vector3.up * (n2 * 2f * sc.BumpShakeMaxOffset * a);
            }
            return true;
        }
    }
}
