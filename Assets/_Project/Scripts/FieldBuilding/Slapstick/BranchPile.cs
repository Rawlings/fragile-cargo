using FragileCargo.Core.Slapstick;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>A device a rider on foot works by HOLDING a key beside it (the drawbridge crank, the branch pile). The network layer finds the nearest one for the local rider and asks the host to count the hold.</summary>
    public interface ISlapHold
    {
        int Id { get; }
        Vector3 HoldPoint { get; }
        float HoldReach { get; }
        string HoldVerb { get; }
        string HoldingVerb { get; }
        bool HoldAvailable { get; }
        /// <summary>Host: this rider (any stable key, e.g. the connection id) is working it right now; counts for a short while unless refreshed.</summary>
        void Hold(int who);
    }

    /// <summary>
    /// A storm-felled pile of branches and logs that blocks most of the road (it hugs one verge and leaves a lane the bus and trailer fit through, so a lone driver just steers round it).
    /// Riders on foot clear it by holding the work key beside it: one rider takes <see cref="SlapstickConfig.BranchClearSeconds"/>, more hands are faster; the pile visibly shrinks while worked and
    /// is gone for good when done. Host (or offline) simulates the progress; clients mirror it. Progress is kept when everybody lets go (a half-cleared pile stays half-cleared).
    /// </summary>
    public sealed class BranchPile : SlapstickDevice, ISlapHold
    {
        private const int Slots = 6;

        [SerializeField] private Transform _pile;          // visual root, shrunk while worked
        [SerializeField] private Transform _workPoint;     // where a rider stands
        [SerializeField] private Collider[] _blockers;     // switched off when cleared
        [SerializeField] private Vector3 _pileScale = Vector3.one;
        [SerializeField] private Vector3 _pileHome;

        private readonly int[] _who = new int[Slots];
        private readonly float[] _until = new float[Slots];
        private float _progress;
        private bool _cleared, _working;
        private bool _applied;

        public float Progress => _progress;
        public bool Cleared => _cleared;
        public bool Working => _working;

        public void Setup(Transform pile, Transform workPoint, Collider[] blockers)
        {
            _pile = pile; _workPoint = workPoint; _blockers = blockers;
            _pileScale = pile != null ? pile.localScale : Vector3.one;
            _pileHome = pile != null ? pile.localPosition : Vector3.zero;
        }

        public Vector3 HoldPoint => _workPoint != null ? _workPoint.position : transform.position;
        public float HoldReach => Config != null ? Config.BranchReach : 2.8f;
        public string HoldVerb => "Hold: clear the branches";
        public string HoldingVerb => "Clearing the branches";
        public bool HoldAvailable => !_cleared;

        public void Hold(int who)
        {
            if (_cleared) return;
            int free = -1;
            for (int i = 0; i < Slots; i++)
            {
                if (_until[i] > Clock && _who[i] == who) { _until[i] = Clock + 0.45f; return; }
                if (_until[i] <= Clock && free < 0) free = i;
            }

            if (free >= 0) { _who[free] = who; _until[free] = Clock + 0.45f; }
        }

        public int Holders
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Slots; i++) if (_until[i] > Clock) n++;
                return n;
            }
        }

        protected override void HostStep(float dt)
        {
            if (_cleared) return;
            int holders = Holders;
            _working = holders > 0;
            if (!_working) { Show(); return; }
            float one = Config != null ? Config.BranchClearSeconds : 3.5f, bonus = Config != null ? Config.BranchCrewBonus : 0.7f;
            _progress = BranchRules.Advance(_progress, holders, dt, one, bonus);
            if (BranchRules.PileScale(_progress) <= 0f) _cleared = true;
            Show();
        }

        public override SlapState Capture() => new SlapState { Pos = transform.position, Rot = transform.rotation, A = _progress, Flags = (byte)((_cleared ? 1 : 0) | (_working ? 2 : 0)) };

        public override void Apply(in SlapState s)
        {
            _progress = s.A; _cleared = (s.Flags & 1) != 0; _working = (s.Flags & 2) != 0;
            Show();
        }

        private void Show()
        {
            if (_pile == null) return;
            float k = _cleared ? 0f : BranchRules.PileScale(_progress);
            _pile.localScale = _pileScale * Mathf.Max(0.0001f, k);
            // a tremble while hands are on it, so the others (and the driver) can see it is being worked
            float shake = _working && !_cleared ? Mathf.Sin(Time.time * 38f) * 0.035f : 0f;
            _pile.localPosition = _pileHome + new Vector3(shake, 0f, 0f);
            if (_pile.gameObject.activeSelf == _cleared) _pile.gameObject.SetActive(!_cleared);
            if (_cleared == _applied) return;
            _applied = _cleared;
            if (_blockers != null) for (int i = 0; i < _blockers.Length; i++) if (_blockers[i] != null) _blockers[i].enabled = !_cleared;
        }

        private void OnDrawGizmosSelected() => DrawBox(Vector3.zero, new Vector3(2.6f, 1f, 2.6f), Color.green);
    }
}
