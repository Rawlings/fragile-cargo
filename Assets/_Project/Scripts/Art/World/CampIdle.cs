using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>Cheap idle life for a camp villager: breathing and looking about, a wave now and then, or sawing. Visual only, no allocation, sleeps when far away.</summary>
    [DisallowMultipleComponent]
    public sealed class CampIdle : MonoBehaviour
    {
        public enum Kind { Wave, Saw, Sit, Carry }

        [SerializeField] private Kind _kind;
        [SerializeField] private Transform _rig;
        [SerializeField] private Transform _arm;
        [SerializeField] private Vector3 _front = Vector3.forward; // world space: the way the figure faces
        [SerializeField] private float _activeRange = 70f;

        private Vector3 _up, _forward, _armRest;
        private float _phase;
        private Camera _cam;

        public void Configure(Kind kind, Transform rig, Transform arm, Vector3 front)
        {
            _kind = kind;
            _rig = rig;
            _arm = arm;
            _front = front;
        }

        private void Awake()
        {
            // axes in the root's own space, whatever import rotation or scale the model carries
            _up = transform.InverseTransformDirection(Vector3.up).normalized;
            _forward = transform.InverseTransformVector(_front.normalized);
            if (_arm != null) _armRest = _arm.localPosition;
            _phase = Mathf.Abs(transform.position.x * 1.91f + transform.position.z * 0.83f);
        }

        private void Update()
        {
            if (_rig == null) return;
            if (_cam == null) _cam = Camera.main;
            if (_cam != null && (_cam.transform.position - transform.position).sqrMagnitude > _activeRange * _activeRange) return;
            float t = Time.time + _phase;
            float turn = _kind == Kind.Saw ? 0f : Mathf.Sin(t * 0.45f) * (_kind == Kind.Sit ? 4f : _kind == Kind.Carry ? 22f : 9f);
            _rig.localRotation = Quaternion.AngleAxis(turn, _up);
            float breathe = Mathf.Sin(t * (_kind == Kind.Carry ? 4.2f : 2.1f));
            Vector3 lift = _kind == Kind.Carry ? _up * (Mathf.Abs(breathe) * 0.035f / Mathf.Max(0.0001f, transform.lossyScale.y)) : Vector3.zero;
            _rig.localPosition = lift;
            float s = 1f + breathe * 0.012f;
            _rig.localScale = Vector3.one + new Vector3(Mathf.Abs(_up.x), Mathf.Abs(_up.y), Mathf.Abs(_up.z)) * (s - 1f);

            if (_arm == null) return;
            if (_kind == Kind.Wave)
            {
                // waves for a few seconds, then rests the hand
                float gate = Mathf.Clamp01(Mathf.Sin(t * 0.9f) * 3f);
                _arm.localRotation = Quaternion.AngleAxis(Mathf.Sin(t * 8f) * 24f * gate, _forward.normalized);
            }
            else if (_kind == Kind.Saw)
            {
                float stroke = Mathf.Sin(t * 5.5f) * Mathf.Clamp01(Mathf.Sin(t * 0.6f) * 3f + 2f);
                _arm.localPosition = _armRest + _forward * (stroke * 0.13f);
            }
        }
    }
}
