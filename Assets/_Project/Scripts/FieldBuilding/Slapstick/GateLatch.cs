using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// A portcullis across the road, opened by a pressure plate somewhere only the team can reach (a ledge the tarp bounces you onto, a wall top the plank flinger throws you over). Stepping on the plate lifts
    /// the gate and holds it up for <see cref="HoldSeconds"/>; the gate never drops while anything (the rig, a prop, a rider on foot) is in the gate corridor and a gate already closing onto someone stops and rises again, so it cannot crush or trap anyone. Host simulates; clients follow the
    /// replicated open fraction. This object's transform is the PLATE; the gate is a separate kinematic transform.
    /// </summary>
    public sealed class GateLatch : SlapstickDevice, IInteractionPrompt
    {
        public enum State : byte { Closed, Open }

        [SerializeField] private Transform _gate;
        [SerializeField] private Transform _plateVisual;
        [SerializeField] private Vector3 _plateHalf = new Vector3(1.4f, 0.5f, 1.4f);
        [SerializeField] private Vector3 _lift = new Vector3(0f, 5f, 0f);
        [SerializeField] private Vector3 _corridorCentre, _corridorHalf = new Vector3(7.5f, 3f, 3f);   // world-space box round the gate (the rig must clear it before the gate may drop)
        [SerializeField] private float _holdSeconds = 22f;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>();
        // set by Setup at BUILD time in the editor, so they must serialize (a private field without the attribute reads (0,0,0) in the player: the gate teleported to the world origin)
        [SerializeField] private Vector3 _gateHome, _plateHome;
        [SerializeField] private Quaternion _corridorRot = Quaternion.identity;
        private float _open, _timer, _press;
        private State _state;

        // SOLO FALLBACK: a rig that waits in front of the gate long enough lifts it by itself (no plate needed)
        [SerializeField] private float _autoSeconds;
        private float _waitT, _waitFrac;
        [SerializeField] private Vector3 _waitCentre, _waitHalf; [SerializeField] private Quaternion _waitRot = Quaternion.identity;
        public int AutoOpens { get; private set; }
        public float WaitFraction => _waitFrac;

        // WORLD CUE: while a rig waits in front of the shut gate a pill over the gate counts the seconds down ("Gate opening · 14 s"), so a solo player knows to hold still
        private int _promptSecs = -1; private string _promptTarget;
        public bool PromptActive => _state == State.Closed && _autoSeconds > 0f && _waitFrac > 0.02f;
        public Vector3 PromptPosition => _gateHome + Vector3.up * 4.2f;
        public string PromptKey => null;
        public string PromptVerb => "Gate opening";
        public string PromptTarget
        {
            get
            {
                int secs = Mathf.CeilToInt((1f - _waitFrac) * _autoSeconds * SlapstickWorld.FallbackScale);
                if (secs != _promptSecs) { _promptSecs = secs; _promptTarget = secs + " s"; }
                return _promptTarget;
            }
        }

        protected override void OnEnable() { base.OnEnable(); InteractionPrompts.Register(this); }
        protected override void OnDisable() { InteractionPrompts.Unregister(this); base.OnDisable(); }

        public State Phase => _state;
        public float Open => _open;
        public int Presses { get; private set; }
        public float HoldSeconds => _holdSeconds;

        public void Setup(Transform gate, Transform plateVisual, Vector3 plateHalf, Vector3 lift, Vector3 corridorCentre, Vector3 corridorHalf, Quaternion corridorRot, float holdSeconds)
        {
            _gate = gate; _plateVisual = plateVisual; _plateHalf = plateHalf; _lift = lift; _corridorCentre = corridorCentre; _corridorHalf = corridorHalf; _corridorRot = corridorRot; _holdSeconds = holdSeconds;
            _gateHome = gate.position; _plateHome = plateVisual != null ? plateVisual.localPosition : Vector3.zero;
        }

        /// <summary>Enables the solo fallback: after <paramref name="seconds"/> (x <see cref="SlapstickWorld.FallbackScale"/>) of a rig standing in the world-space waiting box the gate opens by itself. 0 disables.</summary>
        public void SetupAuto(float seconds, Vector3 waitCentre, Vector3 waitHalf, Quaternion waitRot) { _autoSeconds = seconds; _waitCentre = waitCentre; _waitHalf = waitHalf; _waitRot = waitRot; }

        private void AutoStep(float dt)
        {
            if (_autoSeconds <= 0f) return;
            float secs = _autoSeconds * SlapstickWorld.FallbackScale;
            bool waiting = false;
            if (_state == State.Closed)
            {
                Bodies(_waitCentre, _waitHalf, _waitRot, Config.WaitMinMass, _bodies);
                waiting = _bodies.Count > 0;
            }

            if (waiting) SlapstickWorld.HoldStuck();
            _waitT = SlapstickRules.WaitStep(_waitT, waiting, dt, secs);
            _waitFrac = SlapstickRules.WaitFraction(_waitT, secs);
            if (waiting && _waitT >= secs) { _state = State.Open; _timer = _holdSeconds; AutoOpens++; _waitT = 0f; _waitFrac = 0f; SlapstickWorld.HoldStuck(6f); }
        }

        private readonly List<Transform> _corridorRiders = new List<Transform>();

        /// <summary>Any dynamic body of at least <see cref="SlapstickConfig.GateOccupantMinMass"/> or any on-foot rider inside the oriented gate corridor.</summary>
        private bool CorridorOccupied()
        {
            Bodies(_corridorCentre, _corridorHalf, _corridorRot, Config.GateOccupantMinMass, _bodies);
            _corridorRiders.Clear();
            if (SlapstickWorld.FillRiders != null)
            {
                SlapstickWorld.FillRiders(_corridorRiders);
                Quaternion inv = Quaternion.Inverse(_corridorRot);
                for (int i = _corridorRiders.Count - 1; i >= 0; i--)
                {
                    Transform r = _corridorRiders[i];
                    Vector3 l = r == null ? new Vector3(1e9f, 0f, 0f) : inv * (r.position - _corridorCentre);
                    if (Mathf.Abs(l.x) > _corridorHalf.x || Mathf.Abs(l.y) > _corridorHalf.y || Mathf.Abs(l.z) > _corridorHalf.z) _corridorRiders.RemoveAt(i);
                }
            }
            return SlapstickRules.GateOccupied(_bodies.Count, _corridorRiders.Count);
        }

        protected override void HostStep(float dt)
        {
            Bodies(transform.TransformPoint(Vector3.up * _plateHalf.y), _plateHalf, transform.rotation, 10f, _bodies);
            Riders(Vector3.up * _plateHalf.y, _plateHalf, _riders);
            float mass = SlapstickWorld.RiderMass * _riders.Count;
            for (int i = 0; i < _bodies.Count; i++) mass += _bodies[i].mass;
            bool pressed = SlapstickRules.PlatePressed(mass, Config);
            _press = Mathf.MoveTowards(_press, pressed ? 1f : 0f, dt * 5f);
            if (pressed) { if (_state == State.Closed) Presses++; _state = State.Open; _timer = _holdSeconds; }
            else if (_state == State.Open)
            {
                _timer -= dt;
                if (_timer <= 0f)
                {
                    if (CorridorOccupied()) _timer = Config.GateClearDelay; else _state = State.Closed;   // a rig, a prop or a rider still in the gateway holds it open
                }
            }
            else if (_open > 0.02f && SlapstickRules.GateMustReopen(_open, CorridorOccupied())) { _state = State.Open; _timer = Config.GateClearDelay; }   // closing onto someone: stop and go back up

            AutoStep(dt);
            _open = Mathf.MoveTowards(_open, _state == State.Open ? 1f : 0f, dt * (_state == State.Open ? Config.GateRiseSpeed : Config.GateFallSpeed));
            Show();
        }

        protected override void Follow(float dt) => Show();

        private void Show()
        {
            if (_gate != null)
            {
                // countdown cue: the portcullis creeps up and rattles as the wait runs out
                float creep = _waitFrac * (1f - _open) * Config.AutoCreep, rattle = _waitFrac > 0f ? Mathf.Sin(Time.time * 45f) * 0.03f * _waitFrac : 0f;
                _gate.position = _gateHome + _lift * _open + Vector3.up * (creep + rattle);
            }
            if (_plateVisual != null) _plateVisual.localPosition = _plateHome + Vector3.down * 0.12f * _press;
        }

        public override SlapState Capture() => new SlapState { Pos = Vector3.zero, Rot = Quaternion.identity, A = _open, B = _waitFrac, Flags = (byte)_state };

        public override void Apply(in SlapState s) { _state = (State)s.Flags; _open = s.A; _waitFrac = s.B; _press = _state == State.Open ? 1f : 0f; Show(); }

        private void OnDrawGizmosSelected() { DrawBox(Vector3.up * _plateHalf.y, _plateHalf, Color.magenta); }
    }
}
