using FragileCargo.VehiclePhysics;
using FragileCargo.VehiclePhysics.Soak;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Feeds a <see cref="RaycastVehicle"/> from keyboard/gamepad (or the scripted soak bot) once per physics step.
    /// Keys come from <see cref="GameInput"/> (drive/steer/handbrake, ToggleBot, ResetVehicle).
    /// </summary>
    [DefaultExecutionOrder(-10)] // sample input before the vehicle's own FixedUpdate
    public sealed class PlayerVehicleInput : MonoBehaviour, IVehicleInputSource
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ScriptedRoute = default;
            ScriptedCruise = 6f;
        }

        [Tooltip("Offline spike: push input straight into this vehicle every FixedUpdate. Leave empty for networked cars, whose NetworkedVehicle pulls input via Sample().")]
        [SerializeField] private RaycastVehicle _vehicle;
        [SerializeField] private bool _useBot;

        /// <summary>Smoke hook (-gorgetest): while set, the driver follows these ground-plane waypoints (stopping at the last) instead of any other bot or the keyboard. Assign a NEW array to change course.</summary>
        public static Vector3[] ScriptedRoute;
        public static float ScriptedCruise = 6f;

        private PursuitDriver _scripted;
        private Vector3[] _scriptedFor;
        private readonly ScriptedDriver _bot = new ScriptedDriver();
        private PursuitDriver _pursuit; // set when the smoke run asks the bot to board the barge
        private bool _resetRequested;
        private float _botTime;

        public bool UseBot => _useBot;

        private bool _inited;
        private bool _wild; // -wilddrive: flat out, sawing at the wheel, straight off the road into whatever is there

        private void Start() => EnsureInit();

        /// <summary>ENGINE8 smoke: <c>-autodrive -slapsite AvenueWheel|SaltGust</c> follows the REAL road through the site (the timed ScriptedDriver wanders off a straight road), at <c>-slapspeed</c> m/s (default 10.5);
        /// <c>-slapstall S</c> parks the driver S seconds inside the wheel's run (s = +14) to prove the bowl-onward path.</summary>
        private bool _slapLog; private float _slapNext;
        private void TrySlapsitePursuit(string[] a, FragileCargo.Networking.LaunchOptions options)
        {
            int si = System.Array.IndexOf(a, "-slapsite");
            if (si < 0 || si + 1 >= a.Length || !options.AutoDrive) return;
            if (!System.Enum.TryParse(a[si + 1], true, out FragileCargo.Core.Level.SlapstickTerrain.SiteId id)) return;
            bool gateSite = id == FragileCargo.Core.Level.SlapstickTerrain.SiteId.SaltLedge || id == FragileCargo.Core.Level.SlapstickTerrain.SiteId.CrankGap || id == FragileCargo.Core.Level.SlapstickTerrain.SiteId.Flinger
                || id == FragileCargo.Core.Level.SlapstickTerrain.SiteId.Millstone || id == FragileCargo.Core.Level.SlapstickTerrain.SiteId.BigJump;   // solo-fallback proofs: drive up, WAIT at the gate (the -slapfast timers), drive through
            FragileCargo.Core.Level.SlapstickTerrain.Site st = FragileCargo.Core.Level.SlapstickTerrain.Get(id);
            float speed = 10.5f, stall = 0f;
            int k = System.Array.IndexOf(a, "-slapspeed"); if (k >= 0 && k + 1 < a.Length) float.TryParse(a[k + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out speed);
            k = System.Array.IndexOf(a, "-slapstall"); if (k >= 0 && k + 1 < a.Length) float.TryParse(a[k + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out stall);
            var pts = new System.Collections.Generic.List<Vector3>(); var hold = new System.Collections.Generic.List<float>();
            float[] ta = FragileCargo.Core.Level.DesertLayout.TrackArc; Vector2[] tr = FragileCargo.Core.Level.DesertLayout.Track; float nextArc = st.Arc - (id == FragileCargo.Core.Level.SlapstickTerrain.SiteId.BigJump ? 70f : 28f); bool stalled = false; bool waited = false;
            for (int i = 0; i < tr.Length; i++)
            {
                if (ta[i] < nextArc || ta[i] > st.Arc + 200f) continue;
                nextArc = ta[i] + 6f;
                // the Sunken City gate's fallen blocks fill the road line at s -22..-15 of the wheel site (measured with E8Probe): the bot slips by 4 m to the clear side, like a driver would
                float dodge = id == FragileCargo.Core.Level.SlapstickTerrain.SiteId.AvenueWheel ? -4f * Mathf.Clamp01(Mathf.Min(ta[i] - (st.Arc - 28f), st.Arc - 6f - ta[i]) / 6f) : 0f;
                Vector2 q = tr[i] + st.F.R * dodge;
                pts.Add(new Vector3(q.x, 0f, q.y));
                bool here = !stalled && stall > 0f && ta[i] >= st.Arc + 14f;
                bool wait = gateSite && !waited && ta[i] >= st.Arc - 11f;   // the portcullis / deck is closed: a rig that stops here for the fallback time gets let through
                hold.Add(wait ? 14f : here ? stall : ta[i] >= st.Arc + 98f ? -3.5f : 0f); stalled |= here; waited |= wait;   // past the site the road climbs to the temple-steps ledge: a driver slows for it (10 m/s into it cost the crate 20 %)
            }

            if (pts.Count < 2) return;
            _slapLog = true; Debug.Log("[PURSUIT] slapsite route " + pts.Count + " pts, first " + pts[0] + " last " + pts[pts.Count - 1] + " site F.P " + st.F.P + " D " + st.F.D);
            _pursuit = new PursuitDriver(pts.ToArray(), holdSeconds: hold.ToArray(), cruiseSpeed: speed);
            _useBot = true;
        }

        // A car this machine only takes over after spawn (sat down in the driver seat) has this component disabled, so Start never ran there.
        private void EnsureInit()
        {
            if (_inited) return;
            _inited = true;
            FragileCargo.Networking.LaunchOptions options = FragileCargo.Networking.LaunchOptions.Parse(System.Environment.GetCommandLineArgs());
            if (options.AutoDrive) _useBot = true;
            _wild = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wilddrive") >= 0;
            TrySlapsitePursuit(System.Environment.GetCommandLineArgs(), options);
            string[] argv = System.Environment.GetCommandLineArgs();
            _crashProbe = options.AutoDrive && System.Array.IndexOf(argv, "-smokecrash") >= 0;
            // Smoke bot is CLOSED-LOOP by default: it follows the scene's route centreline (BoardingRoute) so a prediction/plank check is not decided by the
            // open-loop slalom ploughing into a trunk (D-reconcile). -botopen keeps the old time-only slalom.
            bool closedLoop = options.AutoDrive && !_crashProbe && System.Array.IndexOf(argv, "-botopen") < 0;
            if (_pursuit == null && (options.AutoBoard || closedLoop))
            {
                var route = FindFirstObjectByType<BoardingRoute>();
                if (route != null)
                {
                    _pursuit = new PursuitDriver(route.Positions(), holdSeconds: route.HoldSeconds, cruiseSpeed: route.CruiseSpeed);
                    _useBot = true;
                }
            }
        }

        private bool _crashProbe;
        private bool _crashPicked;

        /// <summary>-smokecrash: aim a straight pursuit at a trunk collider (VegCol_*) roughly ahead of the spawn and hit it at ~14 m/s; same trunk every run (the nearest one in a narrow cone, lowest name wins ties).</summary>
        private void PickCrashTarget()
        {
            _crashPicked = true;
            Vector3 p = transform.position, f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Collider best = null; float bestD = float.MaxValue;
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (!c.name.StartsWith("VegCol_") || c.isTrigger) continue;
                Vector3 d = Vector3.ProjectOnPlane(c.bounds.center - p, Vector3.up);
                float dist = d.magnitude;
                if (dist < 110f || dist > 260f || Vector3.Angle(f, d) > 6f) continue;
                if (dist < bestD - 0.01f || (Mathf.Abs(dist - bestD) <= 0.01f && best != null && string.CompareOrdinal(c.name, best.name) < 0)) { best = c; bestD = dist; }
            }

            if (best == null) { Debug.Log("[CRASHPROBE] no trunk ahead of " + p + " heading " + f); return; }
            Vector3 t = best.bounds.center; t.y = 0f;
            Vector3 dir = Vector3.ProjectOnPlane(t - p, Vector3.up).normalized;
            Vector3 start = p; start.y = 0f;
            _pursuit = new PursuitDriver(new[] { start + dir * 5f, t + dir * 40f }, 4f, 1.5f, null, 14f);
            Debug.Log("[CRASHPROBE] target " + best.name + " at " + best.bounds.center + " dist " + bestD.ToString("F1") + " from " + p);
        }

        /// <summary>One simulation step of driver intent (bot or the current keyboard/gamepad state).</summary>
        public VehicleInput Sample(float forwardSpeed, float deltaTime)
        {
            EnsureInit();
            // With on-foot players the car obeys only a player sitting in its driver's seat; otherwise it is parked.
            if (FragileCargo.Networking.PlayerBridge.PlayerMode && !FragileCargo.Networking.PlayerBridge.LocalIsDriver)
                return VehicleInput.FromDriveAxis(FragileCargo.Core.DriverlessBrake.Axis(forwardSpeed), 0f, forwardSpeed, FragileCargo.Core.DriverlessBrake.Park(forwardSpeed)); // nobody in the driver seat: brake gently, park once stopped
            if (ScriptedRoute != null)
            {
                if (_scriptedFor != ScriptedRoute)
                {
                    _scriptedFor = ScriptedRoute;
                    _scripted = new PursuitDriver(ScriptedRoute, 3f, 1.5f, null, ScriptedCruise);
                }

                return _scripted.Sample(transform.position, transform.forward, forwardSpeed, deltaTime);
            }

            // GameInput is state-based, so this works at tick time (and on a machine that took over the car after spawn, where Update is off).
            if (!_useBot) return VehicleInput.FromDriveAxis(GameInput.Drive, GameInput.Steer, forwardSpeed, GameInput.HandbrakeHeld);
            if (_wild)
            {
                _botTime += deltaTime;
                float phase = Mathf.Repeat(_botTime, 14f);
                if (phase > 11f) return VehicleInput.FromDriveAxis(-1f, 1f, forwardSpeed, false); // back out of whatever we hit
                return VehicleInput.FromDriveAxis(1f, Mathf.Sin(_botTime * 1.7f) * (Mathf.Repeat(_botTime, 28f) < 14f ? 0.45f : 1f), forwardSpeed, Mathf.Repeat(_botTime, 9f) > 8.5f);
            }

            if (_crashProbe && !_crashPicked) PickCrashTarget();
            if (_pursuit != null)
            {
                VehicleInput pi = _pursuit.Sample(transform.position, transform.forward, forwardSpeed, deltaTime);
                if (_slapLog && Time.realtimeSinceStartup > _slapNext) { _slapNext = Time.realtimeSinceStartup + 1f; Debug.Log("[PURSUIT] idx=" + _pursuit.WaypointIndex + " pos=" + transform.position + " fwd=" + transform.forward + " v=" + forwardSpeed.ToString("F1") + " steer=" + pi.Steer.ToString("F2") + " thr=" + pi.Throttle.ToString("F2") + " arrived=" + _pursuit.Arrived); }
                return pi;
            }
            VehicleInput input = _bot.Sample(_botTime, forwardSpeed);
            _botTime += deltaTime;
            return input;
        }

        private void Update()
        {
            if (GameInput.Pressed(GameAction.ToggleBot)) { _useBot = !_useBot; _botTime = 0f; }
            if (GameInput.Pressed(GameAction.ResetVehicle)) _resetRequested = true;
        }

        private void FixedUpdate()
        {
            if (_vehicle == null) return; // networked: NetworkedVehicle calls Sample() at tick time

            if (_resetRequested)
            {
                _resetRequested = false;
                Rigidbody body = _vehicle.Body;
                body.position += Vector3.up * 1.5f;
                body.rotation = Quaternion.Euler(0f, body.rotation.eulerAngles.y, 0f);
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            _vehicle.SetInput(Sample(_vehicle.Telemetry.ForwardSpeed, Time.fixedDeltaTime));
        }
    }
}
