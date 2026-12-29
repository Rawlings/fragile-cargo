using FragileCargo.Core;
using FragileCargo.Core.Events;
using FragileCargo.Networking;
using FragileCargo.Game.Art;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Camera + input glue for the on-foot player. Installs itself at scene load (no scene wiring) and does nothing until this machine owns a
    /// <see cref="NetworkedPlayer"/>. Modes: third-person behind the character (on foot), first-person cockpit (driving; C cycles to the chase camera),
    /// chase. Mode changes blend the camera pose over a fraction of a second. Also feeds <see cref="PlayerBridge.Intent"/> from <see cref="GameInput"/>.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _occluderMin = 3.5f;
        }

        public enum Mode { OnFoot, Cockpit, Chase }

        [Header("Third person")]
        [SerializeField] private float _distance = 3.6f;
        [SerializeField] private Vector3 _pivotOffset = new Vector3(0.45f, 1.55f, 0f);
        [SerializeField] private float _lookSensitivity = 0.12f;
        [SerializeField] private float _fovOnFoot = 62f;
        [Header("Cockpit")]
        [SerializeField] private float _cockpitYawLimit = 100f;
        [SerializeField] private Vector2 _cockpitPitchLimits = new Vector2(-35f, 28f);
        [SerializeField] private float _fovCockpit = 82f;
        [Tooltip("Eye offset from the car art's DriverEye anchor (anchor is the driver's head in the wagon; the roof liner is just above it).")]
        [SerializeField] private Vector3 _cockpitEyeOffset = new Vector3(0.12f, 0.04f, -0.22f);
        [SerializeField] private float _cockpitBasePitch = -5f;
        [Header("Occlusion")]
        [Tooltip("Foliage instances closer than this to the camera dither out (VegLit near-fade).")]
        [SerializeField] private float _foliageFadeDistance = 2.6f;
        [Tooltip("Smallest collider (bounds diagonal, m) the camera is pushed in by: terrain, rock faces, buildings, bridge decks. Trunks and thin things are passed through.")]
        [SerializeField] private float _occluderMinSize = 3.5f;

        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private Camera _camera;
        private ChaseCamera _chase;
        private LocalPlayerView _view;
        private Mode _mode = Mode.OnFoot;
        private Mode _driveMode = Mode.Cockpit;
        private float _yaw, _pitch = 12f;
        private float _cockYaw, _cockPitch;
        private float _zoom = 0f, _lastChaseZoom = 1f; // driving: 0 = cockpit eye, 1 = full chase; the wheel moves it continuously
        private float _blend = 1f;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private float _fromFov, _chaseFov, _nearClip;
        // Intro sweep, transition length, camera feel state.
        private bool _introPending, _introEnabled;
        private float _introT = -1f, _blendDur = 0.5f;
        private Transform _carFor;
        private Vector3 _lastCarPos;
        private float _carSpeed, _lastCarYaw, _lastCarVy, _kick, _leanRoll, _leanShift, _bob;
        private CarBodyArt _carArt;
        private Transform _carArtFor;
        private static readonly int VegNearFadeId = Shader.PropertyToID("_VegNearFade");
        private static readonly RaycastHit[] CastHits = new RaycastHit[16];
        private static float _occluderMin = 3.5f;
        /// <summary>Fraction of the spring arm (from the aim point) inside which a kinematic hazard (the swinging log) does not pull the lens in.</summary>
        private const float HazardMinArm = 0.45f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindFirstObjectByType<PlayerCameraRig>() != null) return;
            new GameObject("PlayerCameraRig").AddComponent<PlayerCameraRig>();
        }

        private void OnEnable()
        {
            PlayerBridge.InteractLabel = GameInput.Label(GameAction.Interact);
            PlayerBridge.WinchLabel = GameInput.Label(GameAction.Winch);
            PlayerBridge.PlankLabel = GameInput.Label(GameAction.PlacePlank);
            PlayerBridge.RightCarLabel = GameInput.Label(GameAction.ResetVehicle);
            PlayerBridge.LocalPlayerStarted += OnPlayer;
        }

        private void OnDisable()
        {
            PlayerBridge.LocalPlayerStarted -= OnPlayer;
            Shader.SetGlobalFloat(VegNearFadeId, 0f);
        }

        /// <summary>
        /// Spring-arm clearance: how far a sphere of <paramref name="radius"/> can travel from <paramref name="origin"/> along <paramref name="dir"/> (up to
        /// <paramref name="distance"/>) before a solid occluder: terrain or any big static collider. Rigidbodies (cars, props), triggers, anything under
        /// <paramref name="ignore"/> and small colliders are ignored; vegetation trunks/boulders (<c>VegColliders</c>) are passed through (the shader fades them).
        /// </summary>
        // The kinematic swinging log must occlude the lens like a wall (a dynamic prop does not): looked up once per body, never per frame (no GetComponent in Update).
        private static readonly System.Collections.Generic.Dictionary<int, bool> KinematicHazard = new System.Collections.Generic.Dictionary<int, bool>();

        private static bool IsKinematicHazard(Rigidbody body)
        {
            if (!body.isKinematic) return false;
            int id = body.GetInstanceID();
            if (!KinematicHazard.TryGetValue(id, out bool hazard))
            {
                hazard = body.GetComponentInParent<FragileCargo.FieldBuilding.SwingingLogGate>() != null;
                KinematicHazard[id] = hazard;
            }

            return hazard;
        }

        public static float ClearDistance(Vector3 origin, Vector3 dir, float distance, float radius, Transform ignore)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, dir, CastHits, distance, ~0, QueryTriggerInteraction.Ignore);
            float best = distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = CastHits[i];
                if (hit.distance <= 0f || hit.distance >= best) continue; // distance 0: the sphere starts inside it, so it cannot be a wall in front of us
                Collider c = hit.collider;
                if (c.attachedRigidbody != null && !IsKinematicHazard(c.attachedRigidbody) || (ignore != null && c.transform.IsChildOf(ignore))) continue;
                // A swinging log close to the aim point (the rig under the beam) must not snap the lens up to the car's nose (desert walk seg 95: the frame showed the empty road ahead, no car, log filling the bottom):
                // only a log in the far part of the arm pulls the lens in; one near the car just passes between lens and rig.
                if (c.attachedRigidbody != null && hit.distance < HazardMinArm * distance) continue;
                if (!(c is TerrainCollider) && (c.bounds.size.magnitude < _occluderMin || c.transform.parent != null && c.transform.parent.name.StartsWith("VegCol"))) continue;
                best = hit.distance;
            }

            return best;
        }

        private void OnPlayer(LocalPlayerView view)
        {
            if (_view != null) _view.DrivingChanged -= OnDriving;
            _view = view;
            _view.DrivingChanged += OnDriving;
            _camera = Camera.main;
            if (_camera == null) return;
            _chase = _camera.GetComponent<ChaseCamera>();
            if (_chase == null) _chase = _camera.gameObject.AddComponent<ChaseCamera>();
            _chase.External = true; // this rig owns the camera from now on
            _chaseFov = Mathf.Max(_camera.fieldOfView, BusArtConfig.Active.ChaseFov);
            _occluderMin = _occluderMinSize;
            Shader.SetGlobalFloat(VegNearFadeId, _foliageFadeDistance);
            _nearClip = _camera.nearClipPlane;
            if (System.Environment.GetEnvironmentVariable("FC_CAMERA") == "chase") { _driveMode = Mode.Chase; _zoom = 1f; } // test hook for screenshot runs
            _yaw = view.Root.eulerAngles.y;
            _introEnabled = !Application.isBatchMode || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-introseq") >= 0;
            _introPending = _introEnabled && !view.Driving && System.Environment.GetEnvironmentVariable("FC_NOINTRO") == null;
            SetMode(view.Driving ? _driveMode : Mode.OnFoot, true);
            if (!Application.isBatchMode) Cursor.lockState = CursorLockMode.Locked;
        }

        private bool _riderCam;
        // On-foot camera cycle (C): 0 = third person (default), 1 = over-the-shoulder. Values ease toward the style's rig so the switch is smooth.
        private int _footStyle;
        /// <summary>Shortest on-foot spring arm (m). A field only so the -fxprobe slope check can show the old 0.4 m behaviour next to the real 1.35.</summary>
        public static float DebugFootArmMin = 1.35f;
        private float _footArm;
        private float _loadK;
        private float _footDist = 3.6f, _footSide = 0.45f, _footHeight = 1.55f, _footFov = 62f;

        private void OnDriving(bool driving)
        {
            if (!driving) _yaw = _view.CharacterYaw;
            if (driving && !FragileCargo.Networking.PlayerBridge.LocalIsDriver) { _driveMode = Mode.Chase; _zoom = 1f; _riderCam = true; } // the cockpit eye is the driver's: riders watch from outside
            else if (driving && _riderCam) { _driveMode = Mode.Cockpit; _zoom = 0f; _riderCam = false; }
            SetMode(driving ? _driveMode : Mode.OnFoot, false);
        }

        private void ApplyZoomMode(bool snap)
        {
            bool cockpit = _zoom <= BusArtConfig.Active.CockpitThreshold;
            if (!cockpit) _lastChaseZoom = _zoom;
            Mode want = cockpit ? Mode.Cockpit : Mode.Chase;
            _driveMode = want;
            if (_mode != want) SetMode(want, snap);
        }

        private void SetMode(Mode mode, bool snap)
        {
            if (_camera != null)
            {
                _fromPos = _camera.transform.position;
                _fromRot = _camera.transform.rotation;
                _fromFov = _camera.fieldOfView;
            }

            BusArtConfig bc = BusArtConfig.Active;
            _blendDur = (_mode == Mode.OnFoot) != (mode == Mode.OnFoot) ? bc.SeatBlendSeconds : bc.ModeBlendSeconds; // seat entry/exit is the longer, eased move
            _mode = mode;
            _blend = snap ? 1f : 0f;
            _cockYaw = _cockPitch = 0f;
            if (mode == Mode.Chase && _view != null && _view.CarGraphics != null) { _chase.Zoom = Mathf.InverseLerp(BusArtConfig.Active.CockpitThreshold, 1f, _zoom); _chase.SetTarget(_view.CarGraphics); }
            if (_view != null && _view.SetVisible != null) _view.SetVisible(mode != Mode.Cockpit); // no head in your own windscreen
            if (_camera != null) _camera.nearClipPlane = mode == Mode.Cockpit ? 0.05f : _nearClip;
        }

        /// <summary>How long the unstick key must be held (s).</summary>
        public const float UnstickHoldSeconds = 1f;

        /// <summary>A release inside this many seconds counts as a tap (right the car in place).</summary>
        public const float TapSeconds = 0.33f;

        private float _unstickHold;
        private bool _rightTap;

        /// <summary>Hold-to-confirm for the unstick key: raises the ring progress while held, returns true once when the hold completes (then waits for release).</summary>
        private bool MeasureUnstick()
        {
            if (GameInput.Held(GameAction.ResetVehicle))
            {
                if (_unstickHold < 0f) return false;
                _unstickHold += Time.unscaledDeltaTime;
                if (_unstickHold >= UnstickHoldSeconds)
                {
                    _unstickHold = -1f;
                    UnstickEvents.Progress.Raise(0f);
                    return true;
                }

                UnstickEvents.Progress.Raise(_unstickHold / UnstickHoldSeconds);
                return false;
            }

            if (_unstickHold != 0f)
            {
                if (_unstickHold > 0f && _unstickHold < TapSeconds) _rightTap = true;
                _unstickHold = 0f;
                UnstickEvents.Progress.Raise(0f);
            }

            return false;
        }

        private bool ConsumeRightTap()
        {
            bool tap = _rightTap;
            _rightTap = false;
            return tap;
        }

        private void Update()
        {
            // Feed the player's intent (the Game layer owns the keymap; Networking never sees keys).
            PlayerBridge.Intent = new PlayerIntent
            {
                Move = GameInput.Move,
                CameraYaw = _yaw,
                Sprint = GameInput.Held(GameAction.Sprint),
                Jump = GameInput.Pressed(GameAction.Jump),
                Interact = GameInput.Pressed(GameAction.Interact),
                Plank = GameInput.Pressed(GameAction.PlacePlank),
                Flop = GameInput.Pressed(GameAction.Flop),
                Call = GameInput.Pressed(GameAction.Horn),
                Winch = GameInput.Held(GameAction.Winch),
                Unstick = MeasureUnstick(),
                RightCar = ConsumeRightTap(),
                DebugWarp = GameInput.Pressed(GameAction.DebugWarp) ? (GameInput.Held(GameAction.Sprint) ? -1 : 1) : 0,
            };

            if (_view == null) return;
            if (!Application.isBatchMode)
            {
                if (GameInput.Pressed(GameAction.Pause)) Cursor.lockState = CursorLockMode.None;
                else if (!GameInput.Paused && !GameInput.UiOpen && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            }

            if (_introT > 0.3f && (GameInput.Move.sqrMagnitude > 0.01f || GameInput.Look.sqrMagnitude > 9f || GameInput.Pressed(GameAction.Interact) || GameInput.Pressed(GameAction.Jump) || GameInput.Pressed(GameAction.Pause)))
                EndIntro(true);
            if (_view.Driving && _introT >= 0f) EndIntro(true);
            if (!_view.Driving && _mode == Mode.OnFoot && GameInput.Pressed(GameAction.CycleCamera)) _footStyle = 1 - _footStyle;
            if (_mode == Mode.OnFoot)
            {
                float fk = 1f - Mathf.Exp(-9f * Time.deltaTime);
                bool sh = _footStyle == 1;
                _footDist = Mathf.Lerp(_footDist, sh ? 1.9f : _distance, fk);
                bool cr = _view.Carrying;
                _loadK = Mathf.MoveTowards(_loadK, PlayerBridge.LoadCue && cr ? 1f : 0f, Time.deltaTime * 2.2f); // stepping to the trailer with a box: the view widens and leans over the deck
                _footSide = Mathf.Lerp(_footSide, (sh ? 0.7f : _pivotOffset.x) + (cr ? 0.5f : 0f), fk);
                _footHeight = Mathf.Lerp(_footHeight, (sh ? 1.6f : _pivotOffset.y) + (cr ? 0.35f : 0f), fk);
                _footFov = Mathf.Lerp(_footFov, sh ? 55f : _fovOnFoot, fk);
            }
            if (_view.Driving && GameInput.Pressed(GameAction.CycleCamera))
            {
                if (_mode == Mode.Cockpit) _zoom = Mathf.Max(_lastChaseZoom, BusArtConfig.Active.CockpitThreshold + 0.05f);
                else { _lastChaseZoom = _zoom; _zoom = 0f; }
                ApplyZoomMode(false);
            }
            else if (_view.Driving)
            {
                float notches = GameInput.ScrollNotches;
                if (Mathf.Abs(notches) > 0.001f)
                {
                    BusArtConfig cfg = BusArtConfig.Active;
                    // Wheel away from you = zoom in; scrolling out of the cockpit jumps straight to the close outside arm.
                    float z = _zoom - notches * cfg.ZoomPerNotch;
                    if (_zoom <= cfg.CockpitThreshold && z > _zoom) z = cfg.CockpitThreshold + cfg.ZoomPerNotch * 0.5f;
                    _zoom = Mathf.Clamp01(z);
                    ApplyZoomMode(false);
                }
            }
            if (_view.Driving && _mode == Mode.Chase) _chase.Zoom = Mathf.InverseLerp(BusArtConfig.Active.CockpitThreshold, 1f, _zoom);

            Vector2 look = Cursor.lockState == CursorLockMode.Locked ? GameInput.Look * _lookSensitivity : Vector2.zero;
            if (_mode == Mode.OnFoot)
            {
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, -30f, 70f);
            }
            else if (_mode == Mode.Cockpit)
            {
                _cockYaw = Mathf.Clamp(_cockYaw + look.x, -_cockpitYawLimit, _cockpitYawLimit);
                _cockPitch = Mathf.Clamp(_cockPitch - look.y, _cockpitPitchLimits.x, _cockpitPitchLimits.y);
            }
        }

        private void LateUpdate()
        {
            if (_view == null || _camera == null || _view.Root == null) return;
            MeasureCar();
            if (_introPending && _view.CarGraphics != null) BeginIntro();
            if (!Evaluate(out Vector3 position, out Quaternion rotation, out float fov)) return;
            if (_introT >= 0f) ApplyIntro(ref position, ref rotation, ref fov);

            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + Time.deltaTime / Mathf.Max(0.05f, _blendDur));
                float t = _blend * _blend * (3f - 2f * _blend);
                position = Vector3.Lerp(_fromPos, position, t);
                rotation = Quaternion.Slerp(_fromRot, rotation, t);
                fov = Mathf.Lerp(_fromFov, fov, t);
            }

            if (_mode != Mode.Cockpit && Terrain.activeTerrain != null)
            {
                // Never below the ground: hillcrests and the pull-in at the arm's end can leave the lens a hair under the terrain.
                Terrain t = Terrain.activeTerrain;
                float floor = t.SampleHeight(position) + t.transform.position.y + 0.55f;
                if (position.y < floor) position.y = floor;
            }

            _camera.transform.SetPositionAndRotation(position, rotation);
            _camera.fieldOfView = fov;
        }

        /// <summary>Car speed (m/s), the speed FOV kick, sideways-acceleration lean and bump bob for the cockpit; all smoothed visual-only values read off the car's rendered pose.</summary>
        private void MeasureCar()
        {
            Transform car = _view.CarGraphics;
            float dt = Time.deltaTime;
            if (car == null || dt < 1e-4f) return;
            BusArtConfig cfg = BusArtConfig.Active;
            Vector3 p = car.position;
            float yaw = car.eulerAngles.y;
            if (_carFor != car)
            {
                _carFor = car; _lastCarPos = p; _lastCarYaw = yaw; _carSpeed = 0f; _lastCarVy = 0f;
                return;
            }

            Vector3 v = (p - _lastCarPos) / dt;
            _lastCarPos = p;
            float flat = Mathf.Min(60f, new Vector2(v.x, v.z).magnitude);
            _carSpeed = Mathf.Lerp(_carSpeed, flat, 1f - Mathf.Exp(-4f * dt));
            float rate = Mathf.DeltaAngle(_lastCarYaw, yaw) * Mathf.Deg2Rad / dt;
            _lastCarYaw = yaw;
            float lat = Mathf.Clamp(rate * flat, -12f, 12f); // m/s2, + when turning right
            float vyAccel = Mathf.Clamp((v.y - _lastCarVy) / dt, -80f, 80f);
            _lastCarVy = v.y;
            float k = 1f - Mathf.Exp(-6f * dt);
            _leanRoll = Mathf.Lerp(_leanRoll, Mathf.Clamp(lat * cfg.CockpitLeanRollPerAccel, -cfg.CockpitLeanMaxRoll, cfg.CockpitLeanMaxRoll), k);
            _leanShift = Mathf.Lerp(_leanShift, Mathf.Clamp(-lat / 12f, -1f, 1f) * cfg.CockpitLeanShift, k);
            _bob = Mathf.Lerp(_bob, Mathf.Clamp(-vyAccel / 60f, -1f, 1f) * cfg.CockpitBobMetres, 1f - Mathf.Exp(-14f * dt));
            _kick = Mathf.Lerp(_kick, cfg.FovKick * Mathf.Clamp01(_carSpeed / Mathf.Max(1f, cfg.FovKickSpeed)), 1f - Mathf.Exp(-2.5f * dt));
        }

        private void BeginIntro()
        {
            _introPending = false;
            Transform car = _view.CarGraphics;
            Vector3 to = car.position - _view.Root.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1f) _yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; // spawn facing the rig, not the scenery
            _pitch = 8f;
            _introT = 0f;
        }

        private void EndIntro(bool blendFromCurrent)
        {
            _introT = -1f;
            _introPending = false;
            if (!blendFromCurrent || _camera == null) return;
            _fromPos = _camera.transform.position;
            _fromRot = _camera.transform.rotation;
            _fromFov = _camera.fieldOfView;
            _blend = 0f;
            _blendDur = 0.6f;
        }

        private void IntroKey(Transform car, float t, out Vector3 pos, out Quaternion rot, out float fov)
        {
            const float G = GreyboxGround;
            // Key 0: just ahead of the bus nose, low, looking down the track (the first thing to cross). Key 1: out to the side, taking in bus + trailer + crate.
            Vector3 p0 = car.TransformPoint(new Vector3(1.8f, 1.9f - G, 5.2f)), a0 = car.TransformPoint(new Vector3(-0.5f, 1.3f - G, 40f));
            Vector3 p1 = car.TransformPoint(new Vector3(-9.5f, 3.3f - G, -3.5f)), a1 = car.TransformPoint(new Vector3(0f, 1.2f - G, -3.5f));
            Vector3 p = Vector3.Lerp(p0, p1, t), a = Vector3.Lerp(a0, a1, t);
            pos = p;
            rot = Quaternion.LookRotation(a - p, Vector3.up);
            fov = Mathf.Lerp(54f, 60f, t);
        }

        private void ApplyIntro(ref Vector3 position, ref Quaternion rotation, ref float fov)
        {
            BusArtConfig cfg = BusArtConfig.Active;
            Transform car = _view.CarGraphics;
            float sweep = Mathf.Max(0.5f, cfg.IntroSweepSeconds), settle = Mathf.Max(0.3f, cfg.IntroSettleSeconds);
            if (car == null || _mode != Mode.OnFoot || _introT >= sweep + settle) { _introT = -1f; return; }
            Vector3 toCar = car.position - _view.Root.position;
            toCar.y = 0f;
            if (_introT < sweep && toCar.sqrMagnitude > 1f) _yaw = Mathf.Atan2(toCar.x, toCar.z) * Mathf.Rad2Deg; // keep facing the rig while the sweep runs (spawn code may reset yaw)
            if (_introT < sweep)
            {
                float u = _introT / sweep;
                IntroKey(car, u * u * (3f - 2f * u), out position, out rotation, out fov);
            }
            else
            {
                float u = (_introT - sweep) / settle;
                u = u * u * (3f - 2f * u);
                IntroKey(car, 1f, out Vector3 p1, out Quaternion r1, out float f1);
                position = Vector3.Lerp(p1, position, u);
                rotation = Quaternion.Slerp(r1, rotation, u);
                fov = Mathf.Lerp(f1, fov, u);
            }

            _introT += Time.deltaTime;
        }

        private const float GreyboxGround = FragileCargo.VehiclePhysics.Greybox.GreyboxVehicleBuilder.BusGround;


        /// <summary>Test hook for screenshot runs: set the on-foot look direction.</summary>
        public void DebugLook(float yaw, float pitch) { _yaw = yaw; _pitch = pitch; }

        private bool _wasInside, _hidden;
        private Transform _insideCar;
        private const float DoorSlack = 0.3f, DoorGlideRate = 9f;
        private Vector3 _footOffset, _doorGlide;
        private int _footFrame = -10;
        private float _insideYaw, _insideArm = 3.6f;
        private const float CabinHalfX = 1.08f, CabinHalfZ = 2.55f, CabinFloor = 0.72f, CabinRoof = 2.60f, CabinMargin = 0.16f;

        private bool InsideCar(out Transform car)
        {
            car = _view.CarGraphics;
            if (car == null || _view.Driving) return false;
            Vector3 l = car.InverseTransformPoint(_view.Root.position);
            l.y += GreyboxGround; // car-art space (origin on the ground)
            float slack = _wasInside ? DoorSlack : 0f; // standing on the threshold must not flip the camera back and forth
            return Mathf.Abs(l.x) < CabinHalfX + slack && Mathf.Abs(l.z) < CabinHalfZ + slack && l.y > CabinFloor - 0.35f - slack && l.y < CabinRoof - 0.8f + slack;
        }

        /// <summary>Longest arm (m) from <paramref name="pivot"/> along <paramref name="dir"/> that stays inside the cabin box shrunk by a margin.</summary>
        private static float CabinArm(Transform car, Vector3 pivot, Vector3 dir)
        {
            Vector3 p = car.InverseTransformPoint(pivot); p.y += GreyboxGround;
            Vector3 d = car.InverseTransformDirection(dir);
            Vector3 lo = new Vector3(-CabinHalfX + CabinMargin, CabinFloor + 0.1f, -CabinHalfZ + CabinMargin);
            Vector3 hi = new Vector3(CabinHalfX - CabinMargin, CabinRoof - CabinMargin, CabinHalfZ - CabinMargin);
            p = new Vector3(Mathf.Clamp(p.x, lo.x, hi.x), Mathf.Clamp(p.y, lo.y, hi.y), Mathf.Clamp(p.z, lo.z, hi.z));
            float t = 10f;
            for (int a = 0; a < 3; a++)
            {
                if (d[a] > 1e-4f) t = Mathf.Min(t, (hi[a] - p[a]) / d[a]);
                else if (d[a] < -1e-4f) t = Mathf.Min(t, (lo[a] - p[a]) / d[a]);
            }
            return Mathf.Max(0.05f, t);
        }

        private bool Evaluate(out Vector3 position, out Quaternion rotation, out float fov)
        {
            position = _camera.transform.position;
            rotation = _camera.transform.rotation;
            fov = _fovOnFoot;
            switch (_mode)
            {
                case Mode.Cockpit:
                {
                    Transform car = _view.CarGraphics;
                    if (car == null) return false;
                    if (_carArtFor != car) { _carArtFor = car; _carArt = car.GetComponent<CarBodyArt>(); }
                    Transform eye = _carArt != null ? _carArt.DriverEye : null;
                    position = eye != null ? eye.TransformPoint(_cockpitEyeOffset) : car.TransformPoint(_view.CockpitLocal);
                    position += car.right * _leanShift + car.up * _bob;
                    rotation = car.rotation * Quaternion.Euler(_cockpitBasePitch + _cockPitch, _cockYaw, _leanRoll);
                    fov = _fovCockpit + _kick * 0.5f;
                    return true;
                }
                case Mode.Chase:
                    fov = _chaseFov + _kick;
                    return _chase.Step(Time.deltaTime, out position, out rotation);
                default:
                {
                    Quaternion look = Quaternion.Euler(_pitch, _yaw, 0f);
                    Vector3 pivot = _view.Root.position + Quaternion.Euler(0f, _yaw, 0f) * new Vector3(_footSide, _footHeight, 0f);
                    Vector3 back = look * Vector3.back;
                    bool inside = InsideCar(out Transform carT);
                    float yawDelta = 0f;
                    if (inside)
                    {
                        float cy = carT.eulerAngles.y;
                        if (_wasInside && _insideCar == carT) yawDelta = Mathf.DeltaAngle(_insideYaw, cy);
                        _insideYaw = cy;
                        _insideCar = carT;
                        _yaw += yawDelta; // ride along: the view turns with the car
                    }
                    bool crossedDoor = inside != _wasInside;
                    _wasInside = inside;
                    float distance;
                    if (inside)
                    {
                        // Interior mode: the arm is clipped to the cabin box (walls, floor, ceiling) so the lens never leaves the car or cuts through a wall.
                        distance = Mathf.Min(_footDist, CabinArm(carT, pivot, back));
                        _insideArm = Mathf.Lerp(_insideArm, distance, 1f - Mathf.Exp(-14f * Time.deltaTime));
                        distance = Mathf.Min(distance, _insideArm + 0.0001f) ;
                        if (_view.SetVisible != null && _hidden != (distance < 0.7f)) { _hidden = distance < 0.7f; _view.SetVisible(!_hidden); }
                        _camera.nearClipPlane = 0.05f;
                    }
                    else
                    {
                        _insideArm = _footDist;
                        if (_hidden && _view.SetVisible != null) { _hidden = false; _view.SetVisible(true); }
                        if (_camera.nearClipPlane < _nearClip) _camera.nearClipPlane = _nearClip;
                        distance = ClearDistance(pivot, back, _footDist, 0.25f, _view.Root);
                    }
                    float arm = Mathf.Max(inside ? 0.05f : 0.4f, distance - (inside ? 0f : 0.1f));
                    float lift = 0f;
                    if (!inside)
                    {
                        // Blocked behind (a slope or wall): ease the arm in and rise over the obstruction rather than collapsing onto the character's shoulder.
                        arm = Mathf.Max(arm, DebugFootArmMin);
                        _footArm = _footArm <= 0f ? arm : Mathf.Lerp(_footArm, arm, 1f - Mathf.Exp(-(arm < _footArm ? 16f : 4f) * Time.deltaTime));
                        arm = _footArm;
                        lift = Mathf.Clamp01((_footDist - arm) / Mathf.Max(0.1f, _footDist - DebugFootArmMin)) * 0.9f;
                    }
                    else _footArm = 0f;
                    float lk = _loadK * _loadK * (3f - 2f * _loadK);
                    if (lk > 0.001f && !inside)
                    {
                        // loading lean: pivot slides toward the free deck slot, the arm lengthens and the lens rises so player, box and slot share the frame
                        Vector3 slot = PlayerBridge.LoadCueSlot;
                        pivot = Vector3.Lerp(pivot, Vector3.Lerp(_view.Root.position, slot, 0.5f) + Vector3.up * (_footHeight + 0.25f), 0.7f * lk);
                        arm += 1.5f * lk;
                        lift += 0.5f * lk;
                    }
                    position = pivot + back * arm + Vector3.up * lift;
                    // In and out of the door the arm changes by metres: glide there instead of cutting.
                    bool continuing = Time.frameCount - _footFrame <= 1;
                    if (!continuing) _doorGlide = Vector3.zero;
                    else if (crossedDoor) _doorGlide = _footOffset - (position - pivot);
                    _doorGlide *= Mathf.Exp(-DoorGlideRate * Time.deltaTime);
                    position += _doorGlide;
                    _footOffset = position - pivot;
                    _footFrame = Time.frameCount;
                    Vector3 aim = pivot + look * Vector3.forward * 6f;
                    if (lk > 0.001f && !inside) aim = Vector3.Lerp(aim, PlayerBridge.LoadCueSlot, 0.45f * lk);
                    rotation = Quaternion.LookRotation(aim - position, Vector3.up);
                    fov = _footFov + 7f * lk;
                    return true;
                }
            }
        }
    }
}
