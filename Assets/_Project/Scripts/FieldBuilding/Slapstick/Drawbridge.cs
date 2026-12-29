using System.Collections.Generic;
using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// Winch drawbridge. The deck hangs raised (a wall across the gap). A rider on foot holds the crank at the winch tower to lower it; let go and the counterweight hauls it back up. Fully down, a pawl clicks
    /// and holds it for <c>WinchLockSeconds</c>, then slips and the deck whips up (flinging whatever is still on it) unless the bus is on it. The driver waits; the cranker cannot ride along: a team job.
    /// Local axes: the hinge is the origin of <see cref="_deck"/>, the deck extends along +Z, raised = rotated about X so the +Z end goes up.
    /// </summary>
    public sealed class Drawbridge : SlapstickDevice, ISlapHold
    {
        [SerializeField] private Transform _deck;
        [SerializeField] private Rigidbody _deckBody;
        [SerializeField] private Transform _crankWheel;
        [SerializeField] private Transform _crankPoint;
        [SerializeField] private Vector3 _loadCentre = new Vector3(0f, 0.9f, 5f), _loadHalf = new Vector3(2.2f, 0.9f, 5f);

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<Transform> _riders = new List<Transform>();
        private SlapstickRules.Winch _w;
        // the deck is usually the device's own transform and turns every tick: the overlap boxes and the swing must use the orientation it had at build time (serialized: Setup only runs in the editor)
        [SerializeField] private Quaternion _baseRot = Quaternion.identity;
        private float _shownAngle = 80f, _targetProgress;
        protected override Quaternion FrameRotation => _baseRot;
        private Vector3 W(Vector3 local) => transform.position + _baseRot * local;
        // SOLO FALLBACK: a rig that waits in front of the raised deck makes the counterweight let it down by itself
        [SerializeField] private float _autoSeconds;
        private float _waitT, _waitFrac;
        [SerializeField] private Vector3 _waitCentre, _waitHalf;
        public int AutoLowers { get; private set; }
        public float WaitFraction => _waitFrac;

        /// <summary>Set by tests, or by the network host while a client's hold is fresh (<see cref="HoldUntil"/>).</summary>
        public bool CrankInput;
        public float HoldUntil;
        public float Progress => _w.Progress;
        public SlapstickRules.WinchPhase Phase => _w.Phase;
        public bool Passable => _w.Passable;
        public Vector3 CrankPosition => _crankPoint != null ? _crankPoint.position : transform.position;
        public Vector3 HoldPoint => CrankPosition;
        public float HoldReach => Cfg != null ? Cfg.WinchReach : 2.6f;
        public string HoldVerb => "Hold: crank the drawbridge";
        public string HoldingVerb => "Cranking the drawbridge";
        public bool HoldAvailable => true;
        public void Hold(int who) => HoldUntil = Now + 0.4f;
        public float Now => Clock;
        public override float CrashImpulseScale => Config != null ? Config.DrawbridgeCrashScale : 1f;

        public void Setup(Transform deck, Rigidbody deckBody, Transform wheel, Transform crankPoint) { _baseRot = transform.rotation; _deck = deck; _deckBody = deckBody; _crankWheel = wheel; _crankPoint = crankPoint; Show(10f, true); }

        /// <summary>Enables the solo fallback; the waiting box is in this device's local space (in front of the raised deck).</summary>
        public void SetupAuto(float seconds, Vector3 waitCentreLocal, Vector3 waitHalf) { _autoSeconds = seconds; _waitCentre = waitCentreLocal; _waitHalf = waitHalf; }

        private bool AutoStep(float dt)
        {
            if (_autoSeconds <= 0f) return false;
            float secs = _autoSeconds * SlapstickWorld.FallbackScale;
            bool waiting = false;
            if (_w.Phase == SlapstickRules.WinchPhase.Raised || _w.Phase == SlapstickRules.WinchPhase.Cranking)
            {
                Bodies(W(_waitCentre), _waitHalf, _baseRot, Config.WaitMinMass, _bodies);
                waiting = _bodies.Count > 0;
            }

            if (waiting) SlapstickWorld.HoldStuck();
            _waitT = SlapstickRules.WaitStep(_waitT, waiting, dt, secs);
            _waitFrac = SlapstickRules.WaitFraction(_waitT, secs);
            bool auto = waiting && _waitT >= secs;
            if (auto && !_autoLowering) { _autoLowering = true; AutoLowers++; }
            if (_autoLowering) SlapstickWorld.HoldStuck(2f);
            if (_w.Phase == SlapstickRules.WinchPhase.Locked || _w.Phase == SlapstickRules.WinchPhase.Snapping) { _autoLowering = false; _waitT = 0f; _waitFrac = 0f; }
            return _autoLowering;
        }

        private bool _autoLowering;

        protected override void HostStep(float dt)
        {
            bool cranking = CrankInput || Clock < HoldUntil || AutoStep(dt);
            Bodies(W(_loadCentre), _loadHalf, _baseRot, 150f, _bodies);
            Riders(_loadCentre, _loadHalf, _riders);
            bool loaded = _bodies.Count > 0 || _riders.Count > 0;
            SlapstickRules.WinchPhase before = _w.Phase;
            _w = SlapstickRules.WinchStep(_w, cranking, loaded, dt, Config);
            if (_w.Phase != before) Debug.Log("[WINCH] " + before + " -> " + _w.Phase + " t=" + Clock.ToString("F1") + " progress=" + _w.Progress.ToString("F2") + " loaded=" + loaded + " auto=" + _autoLowering);
            Show(dt, false);
        }

        protected override void Follow(float dt) { _w.Progress = Mathf.MoveTowards(_w.Progress, _targetProgress, 2f * dt); Show(dt, false); }

        private void Show(float dt, bool snap)
        {
            float target = SlapstickRules.DeckAngle(_w.Progress) - (_waitFrac > 0f && _w.Progress < 0.05f ? Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 3.5f * _waitFrac : 0f);
            float rate = _w.Phase == SlapstickRules.WinchPhase.Snapping ? 320f : 150f;   // snaps fast, lowers at a crawl
            _shownAngle = snap ? target : Mathf.MoveTowards(_shownAngle, target, rate * dt);
            if (_deck != null)
            {
                Quaternion q = _baseRot * Quaternion.Euler(-_shownAngle, 0f, 0f);
                if (_deckBody != null && !snap) _deckBody.MoveRotation(q); else _deck.rotation = q;
            }

            if (_crankWheel != null) _crankWheel.localRotation = Quaternion.Euler(_w.Progress * 900f, 0f, 0f);
        }

        public override SlapState Capture() => new SlapState { A = _w.Progress, B = _waitFrac, Flags = (byte)_w.Phase, Rot = Quaternion.identity };
        public override void Apply(in SlapState s) { _targetProgress = s.A; _waitFrac = s.B; _w.Phase = (SlapstickRules.WinchPhase)s.Flags; }

        private void OnDrawGizmosSelected() => DrawBox(_loadCentre, _loadHalf, Color.yellow);
    }
}
