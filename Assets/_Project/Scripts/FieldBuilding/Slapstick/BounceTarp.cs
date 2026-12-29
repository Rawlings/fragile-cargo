using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Trampoline tarp: anything dynamic (a prop, the bus, the crate) or on foot (a rider, who tumbles) that lands on or rolls over the canvas is flung up. Sits flush with its box collider (the canvas), the
    /// launch zone is a thin box on top. Host-only effect; the canvas dip (<see cref="Capture"/>.A) is the visual feedback every machine plays.
    /// </summary>
    public sealed class BounceTarp : SlapstickDevice
    {
        [SerializeField] private Vector3 _half = new Vector3(2.4f, 0.35f, 2.4f);
        [SerializeField] private float _surfaceY = 0.4f;
        [SerializeField] private Transform _canvas;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>();
        private readonly Dictionary<int, float> _until = new Dictionary<int, float>();
        private float _dip, _shown;
        private Vector3 _canvasScale = Vector3.one;

        protected override void OnEnable() { base.OnEnable(); if (_canvas != null) _canvasScale = _canvas.localScale; }

        public int Launches { get; private set; }
        public void Setup(Vector3 half, float surfaceY, Transform canvas) { _half = half; _surfaceY = surfaceY; _canvas = canvas; if (canvas != null) _canvasScale = canvas.localScale; }

        protected override void HostStep(float dt)
        {
            _dip = Mathf.MoveTowards(_dip, 0f, dt * 3.5f);
            Vector3 lc = new Vector3(0f, _surfaceY + _half.y, 0f), h = new Vector3(_half.x, _half.y, _half.z);
            Bodies(transform.TransformPoint(lc), h, transform.rotation, Config.TarpMinMass, _bodies);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody rb = _bodies[i];
                int key = rb.GetInstanceID();
                if (_until.TryGetValue(key, out float t) && Clock < t) continue;
                Vector3 v = rb.linearVelocity;
                if (v.y > 2f) continue;   // already on the way up
                float up = SlapstickRules.TarpLaunch(-v.y, Config);
                rb.linearVelocity = new Vector3(v.x, up, v.z);
                rb.angularVelocity += new Vector3(Mathf.Sin(key), 0f, Mathf.Cos(key)) * 0.8f;   // a lazy tumble
                _until[key] = Clock + Config.TarpCooldown; _dip = 1f; Launches++;
            }

            Riders(lc, h + Vector3.up * 0.3f, _riders);
            for (int i = 0; i < _riders.Count; i++)
            {
                int key = _riders[i].GetInstanceID();
                if (_until.TryGetValue(key, out float t) && Clock < t) continue;
                if (LaunchRider(_riders[i], Vector3.up * Config.TarpKick)) { _until[key] = Clock + Config.TarpCooldown; _dip = 1f; Launches++; }
            }

            Show(dt);
        }

        protected override void Follow(float dt) => Show(dt);

        private void Show(float dt)
        {
            _shown = Mathf.MoveTowards(_shown, _dip, dt * 9f);
            if (_canvas != null) _canvas.localScale = new Vector3(_canvasScale.x, _canvasScale.y * (1f - 0.55f * _shown), _canvasScale.z);
        }

        public override SlapState Capture() => new SlapState { A = _dip, Rot = Quaternion.identity };
        public override void Apply(in SlapState s) { if (s.A > _dip) _dip = s.A; }

        private void OnDrawGizmosSelected() => DrawBox(new Vector3(0f, _surfaceY + _half.y, 0f), _half, Color.cyan);
    }
}
