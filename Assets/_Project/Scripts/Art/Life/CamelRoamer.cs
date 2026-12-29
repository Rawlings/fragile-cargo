using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Ambient dromedary: purely visual, no colliders, no NetworkObject. The wander is a STATELESS function of wall-clock UTC time and a seed baked by the scene builder
    /// (waypoints are validated there: slope, water, >= 25 m from the track), so host and every client see the camel at the same place without any message. One cycle =
    /// for each waypoint: turn on the spot, walk at the animation's own foot speed, then idle or graze. Ground height comes from the baked terrain (no physics, no allocation).
    /// Far from every camera the animator is switched off and the transform is not touched.
    /// </summary>
    [DisallowMultipleComponent]
    [FragileCargo.Core.AllowStatic("ClockOverride is an editor screenshot harness value; -1 (wall clock) in play.")]
    public sealed class CamelRoamer : MonoBehaviour
    {
        public enum Mode { Roam, Kneel, Stand }
        public enum Phase { Turn, Walk, Idle, Eat, Kneel }

        public const float WalkSpeed = 1.512f;     // m/s the Walk clip's feet travel at scale 1 (printed by Tools/blender/make_camel.py)
        private const float TurnTime = 1.4f, EatBase = 5.0f;
        private static readonly int SpeedId = Animator.StringToHash("Speed"), EatId = Animator.StringToHash("Eat");

        [SerializeField] private Mode _mode;
        [SerializeField] private Vector2[] _waypoints;       // world xz, cycle (last connects back to first)
        [SerializeField] private float[] _pauses;            // seconds standing at each waypoint
        [SerializeField] private bool[] _graze;              // graze (or drink) instead of idling at each waypoint
        [SerializeField] private Vector2 _facePoint;         // when hasFace: camels pausing here face this point (water)
        [SerializeField] private bool _hasFace;
        [SerializeField] private float _timeOffset;
        [SerializeField] private float _yawOffset;           // model forward vs +Z
        [SerializeField] private float _yaw0;                // fixed heading for Kneel/Stand
        [SerializeField] private float _speedScale = 1f;
        [SerializeField] private Animator _animator;

        private float[] _start, _dur; private Phase[] _phase; private int[] _wp;
        private float _period;
        private int _seg;
        private Terrain _terrain; private Vector3 _terrainOrigin;
        private Phase _shown = (Phase)(-1);
        private float _checkTimer, _cullDist = 170f;
        private bool _awake = true;
        private Transform _tr;
        private float _clip = 1f;     // per-camel clip speed 0.92..1.08 (derived from the time offset) so herds never walk in lock-step

        /// <summary>Editor harness: when >= 0, replaces the wall clock (seconds).</summary>
        public static double ClockOverride = -1.0;
        private static double Clock => ClockOverride >= 0.0 ? ClockOverride : System.DateTime.UtcNow.Ticks * 1e-7;

        public Phase Current => _shown;
        public Mode Kind => _mode;

        public void Configure(Mode mode, Vector2[] waypoints, float[] pauses, bool[] graze, bool hasFace, Vector2 face, float timeOffset, float yawOffset, float yaw0, float speedScale, Animator animator)
        {
            _mode = mode; _waypoints = waypoints; _pauses = pauses; _graze = graze; _hasFace = hasFace; _facePoint = face; _timeOffset = timeOffset; _yawOffset = yawOffset; _yaw0 = yaw0;
            _speedScale = speedScale; _animator = animator;
        }

        private void Awake()
        {
            _tr = transform;
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            BuildTimeline();
            if (_animator != null) _animator.speed = _clip;
            _terrain = Terrain.activeTerrain;
            if (_terrain != null) _terrainOrigin = _terrain.transform.position;
        }

        private void OnEnable()
        {
            if (_start == null) BuildTimeline();
            if (_terrain == null) { _terrain = Terrain.activeTerrain; if (_terrain != null) _terrainOrigin = _terrain.transform.position; }
            Tick(Clock);
            if (_animator != null && Application.isPlaying) _animator.Play(_mode == Mode.Kneel ? "KneelIdle" : "Idle", 0, Mathf.Abs(_timeOffset * 0.37f) % 1f);
        }

        /// <summary>Editor placement: shifts this camel in time (and so its clip speed) without touching its route.</summary>
        public void Retime(float timeOffset) { _timeOffset = timeOffset; BuildTimeline(); if (_animator != null) _animator.speed = _clip; }

        private void BuildTimeline()
        {
            _clip = 0.92f + 0.16f * Mathf.Repeat(Mathf.Abs(_timeOffset) * 0.6180339f, 1f);
            float EatTime = EatBase / _clip;
            int n = _mode == Mode.Roam && _waypoints != null ? _waypoints.Length : 0;
            _start = new float[n * 3 + 1]; _dur = new float[n * 3 + 1]; _phase = new Phase[n * 3 + 1]; _wp = new int[n * 3 + 1];
            float t = 0f; int k = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = _waypoints[i], b = _waypoints[(i + 1) % n];
                float walk = Vector2.Distance(a, b) / (WalkSpeed * _speedScale * _clip);
                float pause = _pauses != null && i < _pauses.Length ? _pauses[i] : 4f;
                bool graze = _graze != null && i < _graze.Length && _graze[i];
                // pause at waypoint i (graze or idle) -> turn toward the next -> walk
                _start[k] = t; _dur[k] = graze ? EatTime : pause; _phase[k] = graze ? Phase.Eat : Phase.Idle; _wp[k] = i; t += _dur[k]; k++;
                _start[k] = t; _dur[k] = TurnTime; _phase[k] = Phase.Turn; _wp[k] = i; t += _dur[k]; k++;
                _start[k] = t; _dur[k] = Mathf.Max(0.1f, walk); _phase[k] = Phase.Walk; _wp[k] = i; t += _dur[k]; k++;
            }
            _period = Mathf.Max(1f, t); _seg = 0;
        }

        private static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        private void Update()
        {
            _checkTimer -= Time.deltaTime;
            if (_checkTimer <= 0f)
            {
                _checkTimer = 0.5f;
                Camera cam = Camera.main;
                bool near = cam == null || (cam.transform.position - _tr.position).sqrMagnitude < _cullDist * _cullDist;
                if (near != _awake) { _awake = near; if (_animator != null) _animator.enabled = near; }
            }
            if (!_awake) return;
            Tick(Clock);
        }

        /// <summary>Places the camel for clock time <paramref name="clock"/> (seconds) and drives the animator parameters.</summary>
        public void Tick(double clock)
        {
            if (_tr == null) _tr = transform;
            if (_start == null) BuildTimeline();
            if (_terrain == null) { _terrain = Terrain.activeTerrain; if (_terrain != null) _terrainOrigin = _terrain.transform.position; }
            Vector2 p; float yaw; Phase ph;
            if (_mode != Mode.Roam || _waypoints == null || _waypoints.Length < 2 || _start == null || _start.Length < 4)
            {
                p = new Vector2(_tr.position.x, _tr.position.z); yaw = _yaw0; ph = _mode == Mode.Kneel ? Phase.Kneel : Phase.Idle;
            }
            else
            {
                float t = (float)((clock + _timeOffset) % _period); if (t < 0f) t += _period;
                int s = _seg; if (s >= _start.Length - 1 || t < _start[s] || t >= _start[s] + _dur[s]) { s = 0; while (s < _start.Length - 2 && t >= _start[s] + _dur[s]) s++; _seg = s; }
                int n = _waypoints.Length; int i = _wp[s];
                Vector2 a = _waypoints[i], b = _waypoints[(i + 1) % n], prev = _waypoints[(i + n - 1) % n];
                float u = Mathf.Clamp01((t - _start[s]) / _dur[s]);
                ph = _phase[s];
                Vector2 dirOut = (b - a); dirOut = dirOut.sqrMagnitude > 1e-4f ? dirOut.normalized : Vector2.up;
                Vector2 dirIn = (a - prev); dirIn = dirIn.sqrMagnitude > 1e-4f ? dirIn.normalized : dirOut;
                float yIn = Yaw(dirIn), yOut = Yaw(dirOut);
                if (_hasFace && (ph == Phase.Eat || ph == Phase.Idle)) { Vector2 f = _facePoint - a; if (f.sqrMagnitude > 1f) yIn = Yaw(f.normalized); }
                switch (ph)
                {
                    case Phase.Walk: p = Vector2.Lerp(a, b, u); yaw = yOut; break;
                    case Phase.Turn: p = a; yaw = Mathf.LerpAngle(yIn, yOut, Mathf.SmoothStep(0f, 1f, u)); break;
                    default: p = a; yaw = yIn; break;
                }
            }
            float y = GroundY(p.x, p.y);
            _tr.SetPositionAndRotation(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, yaw + _yawOffset, 0f));
            Drive(ph);
        }

        private float GroundY(float x, float z)
        {
            if (_terrain == null) return _tr.position.y;
            return _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrainOrigin.y;
        }

        private void Drive(Phase ph)
        {
            if (ph == _shown) return;
            _shown = ph;
            if (_animator == null || !_animator.enabled || !Application.isPlaying) return;
            _animator.SetFloat(SpeedId, ph == Phase.Walk || ph == Phase.Turn ? 1f : 0f);
            if (ph == Phase.Eat) _animator.SetTrigger(EatId);
        }
    }
}
