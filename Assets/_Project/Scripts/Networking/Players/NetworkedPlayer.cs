using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// A human on foot (capsule character controller; WASD, Shift, Space, mouse). Every player has one. There is no "enter car" action: the player walks into the
    /// cabin through the open sliding door and sits in a seat (E while next to a free seat, host decides). The seat picks the role: the driver seat makes them the
    /// driver (the car's ownership moves to them), the others make them riders. E again stands them up inside the cabin.
    /// Movement is simulated by the owner for responsiveness and sent ~20 Hz; the host only accepts poses reachable at a sane speed, so a client
    /// cannot teleport. Driving is the car's own prediction: entering hands the car's ownership to the new driver.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class NetworkedPlayer : NetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            ServerAll.Clear();
            Local = default;
        }

        [Header("On foot")]
        [SerializeField] private float _walkSpeed = 3.2f;
        [SerializeField] private float _runSpeed = 6.2f;
        [SerializeField] private float _jumpSpeed = 8.2f; // apex ~1.5 m with the gravity below: enough to hop onto the car's hood (1.1 m) and from there its roof (1.6 m), or the trailer deck (0.9 m; the hood is 1.25 m)
        [SerializeField] private float _gravity = -22f;
        [SerializeField] private float _turnSharpness = 14f;

        [Header("Car (in the car's Graphics space)")]
        [SerializeField] private Vector3 _eyeLocal = new Vector3(-0.44f, 0.36f, -0.14f);
        [SerializeField] private float _seatReachArt = 0.85f; // flat ART metres (x BusScale) from the seat's hip anchor within which E sits you down

        private const float PoseInterval = 0.05f;
        private const float ExitHintMaxSpeed = 1.4f; // m/s (~5 km/h)
        private Transform _speedBodyFor;
        private Rigidbody _speedBody;
        private const float MaxCarriedSpeed = 60f;
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int SeatedId = Animator.StringToHash("Seated");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int VSpeedId = Animator.StringToHash("VSpeed");
        private static readonly int CarryingId = Animator.StringToHash("Carrying");
        private static readonly int PushingId = Animator.StringToHash("Pushing");
        private static readonly int PickupId = Animator.StringToHash("Pickup");
        private float _animVSpeed, _nextAutoJump;
        private Vector3 _animLastPos;
        private FragileCargo.Core.AirborneTracker _airTracker;
        private bool _animCarryPrev, _animPushPrev;
        private const string SitVerb = "Sit", StandVerb = "Stand up", PlankVerb = "Place plank";
        private static readonly string[] SeatNames = { "Driver seat", "Front seat", "Middle seat", "Rear seat" };
        private const float FloorBelowArt = 0.27f, FloorAboveArt = 0.6f, ReachSlackArt = 0.55f; // art metres, multiplied by BusScale
        private static readonly float[] _hipX = new float[FragileCargo.Core.BusSeatLayout.Count], _hipZ = new float[FragileCargo.Core.BusSeatLayout.Count];
        private static readonly FragileCargo.Core.SeatBook _book = new FragileCargo.Core.SeatBook(FragileCargo.Core.BusSeatLayout.Count);

        private readonly SyncVar<NetworkObject> _vehicle = new SyncVar<NetworkObject>();
        /// <summary>0 = on foot, otherwise 1 + the bus seat slot (0 = driver) the player sits in. The one replicated seat state.</summary>
        private readonly SyncVar<int> _seatCode = new SyncVar<int>();
        private CharacterController _cc;
        private Transform _graphics;
        private Renderer[] _renderers;
        private Animator _anim;
        private float _nextAnimStateLog;
        private float _nextAnimLookup; // throttle: avatars without the (git-ignored) rider art have no Animator, so do not search every frame
        private Transform _carGraphics;
        private LocalPlayerView _view;
        private SeatPrompt _seatPrompt;
        private int _hoverSeat = -1;
        private PlankPrompt _plankPrompt;
        private readonly List<PlankAnchor> _anchors = new List<PlankAnchor>();
        private PlankConfig _plankConfig;
        private float _nextPlankCheck;

        // owner simulation
        private float _yaw, _vy, _animSpeed;
        private Vector3 _horizontal;
        private Transform _platform;
        private Vector3 _platformPos;
        private Quaternion _platformRot;
        private float _nextPose;
        private float _startedAt = -1f;
        private float _nextEnterTry;
        private float _drivingSince;
        private bool _autoExitDone;
        private float _autoWalkUntil;
        private LaunchOptions _options;

        // remote smoothing / server bookkeeping
        private Vector3 _targetPos;
        private float _targetYaw, _remoteSpeed;
        private Vector3 _serverPos;
        private float _lastPoseTime, _graceUntil;

        public static readonly List<NetworkedPlayer> All = new List<NetworkedPlayer>();

        /// <summary>Every spawned player as the HOST knows it (a dedicated server has no client side, so <see cref="All"/> is empty there).</summary>
        public static readonly List<NetworkedPlayer> ServerAll = new List<NetworkedPlayer>();

        /// <summary>Host: the on-foot body of this connection (NOT <c>conn.FirstObject</c>: the first connection spawns the bus first, so FirstObject is the bus). Falls back to FirstObject.</summary>
        public static Transform ServerBodyOf(FishNet.Connection.NetworkConnection conn)
        {
            if (conn == null) return null;
            for (int i = 0; i < ServerAll.Count; i++)
            {
                NetworkedPlayer p = ServerAll[i];
                if (p != null && p.Owner == conn) return p.transform;
            }

            return conn.FirstObject != null ? conn.FirstObject.transform : null;
        }

        internal bool ServerDriving => InSeat;
        internal NetworkedVehicle ServerCar => _vehicle.Value != null ? _vehicle.Value.GetComponent<NetworkedVehicle>() : null;

        private float _unstickReadyAt;
        private int _autoUnstickStage;

        /// <summary>The player this machine controls (null on a dedicated server or before spawn).</summary>
        public static NetworkedPlayer Local { get; private set; }

        /// <summary>Sits in any bus seat (so: not on foot).</summary>
        public bool Driving => InSeat;
        public bool InSeat => _seatCode.Value > 0;
        /// <summary>Bus seat slot (0 = driver), -1 when on foot.</summary>
        public int SeatIndex => _seatCode.Value - 1;
        public bool IsDriver => _seatCode.Value == 1;
        public int Rejected { get; private set; }
        public int Entered { get; private set; }
        public int Exited { get; private set; }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            gameObject.layer = FragileCargo.Core.RigLayers.Player;   // the trailer's crate cage ignores this layer (the cage is for cargo, not for walkers)
            FragileCargo.Core.RigLayers.Ensure();
            FragileCargo.VehiclePhysics.PlayerGhost.RegisterPlayer(_cc);
            _graphics = transform.Find("Graphics");
            _options = LaunchOptions.Parse(System.Environment.GetCommandLineArgs());
            _vehicle.OnChange += (prev, next, asServer) => OnVehicleChanged();
            _seatCode.OnChange += (prev, next, asServer) => { if (!(asServer && IsClientStarted)) OnSeatChanged(prev - 1, next - 1); }; // a host gets both callbacks: run once, or you are re-placed and the camera re-switched
            RagdollAwake();
        }

        /// <summary>Host only: tells this player which car it can drive.</summary>
        public void ServerSetVehicle(NetworkObject car)
        {
            _vehicle.Value = car;
            OnVehicleChanged();
        }

        private void OnDestroy() => ServerAll.Remove(this);

        public override void OnStartServer()
        {
            if (!ServerAll.Contains(this)) ServerAll.Add(this);
            _serverPos = transform.position;
            _lastPoseTime = Time.time;
            _graceUntil = Time.time + 2f;
            if (!IsClientStarted) SetCapsule(false); // dedicated server: no simulation, positions come from the owner
        }

        public override void OnStartClient()
        {
            if (!All.Contains(this)) All.Add(this);
            _targetPos = transform.position;
            _yaw = _targetYaw = transform.eulerAngles.y;
            SetCapsule(IsOwner && !InSeat);
            OnVehicleChanged();
            if (!IsOwner) return;
            Local = this;
            RegisterFxProbe();
            _startedAt = Time.realtimeSinceStartup;
            PlayerBridge.PlayerMode = true;
            _view = new LocalPlayerView { Root = transform, CockpitLocal = _eyeLocal, SetVisible = SetVisible, CarGraphics = _carGraphics };
            PlayerBridge.Local = _view;
            _seatPrompt = new SeatPrompt(this);
            _plankPrompt = new PlankPrompt();
            InteractionPrompts.Register(_seatPrompt);
            InteractionPrompts.Register(_plankPrompt);
            CarryStartClient();
            OarStartClient();
            HudEvents.Mode.Raise(ControlMode.OnFoot);
            PlayerBridge.RaiseStarted(_view);
        }

        public override void OnStopClient()
        {
            All.Remove(this);
            if (Local != this) return;
            Local = null;
            InteractionPrompts.Unregister(_seatPrompt);
            InteractionPrompts.Unregister(_plankPrompt);
            CarryStopClient();
            OarStopClient();
            PlayerBridge.PlayerMode = false;
            PlayerBridge.LocalDriving = false;
            PlayerBridge.LocalIsDriver = false;
            PlayerBridge.Local = null;
        }

        private void OnVehicleChanged()
        {
            _carGraphics = null;
            if (_vehicle.Value != null) _carGraphics = _vehicle.Value.transform.Find("Graphics");
            if (_view != null) _view.CarGraphics = _carGraphics;
            if (_vehicle.Value != null && _plankConfig == null)
            {
                var placer = _vehicle.Value.GetComponent<PlankPlacer>();
                if (placer != null) _plankConfig = placer.Config;
            }
        }

        private void OnSeatChanged(int prevSeat, int seat)
        {
            bool seated = seat >= 0;
            if (seated) _drivingSince = Time.realtimeSinceStartup;
            if (!IsClientStarted) return;
            if (IsOwner)
            {
                SetCapsule(!seated);
                PlayerBridge.LocalDriving = seated;
                PlayerBridge.LocalIsDriver = seat == 0;
                if (seated) { Entered++; Debug.Log("[SEAT] local player sat in seat " + seat + (seat == 0 ? " (driver)" : " (rider)") + " at t=" + Time.realtimeSinceStartup.ToString("F1")); }
                else
                {
                    Exited++;
                    Vector3 exit = StandPoint(prevSeat);
                    PlaceOwner(exit);
                    _vy = 0f;
                    _horizontal = Vector3.zero;
                    _graceUntil = Time.time + 1f;
                    Debug.Log("[SEAT] local player stood up from seat " + prevSeat + " at " + exit + " (on foot in the cabin)");
                }

                HudEvents.Mode.Raise(seat == 0 ? ControlMode.Driving : seated ? ControlMode.Rider : ControlMode.OnFoot);
                if (_view != null)
                {
                    _view.CharacterYaw = _yaw;
                    if (seated)
                    {
                        // the cockpit eye is the driver's; a rider sees from their own seat (same offset from the hip anchor)
                        Vector3 hip0 = FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.HipArt(0), CabinScale);
                        Vector3 hipN = FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.HipArt(seat), CabinScale);
                        _view.CockpitLocal = _eyeLocal + (hipN - hip0);
                    }

                    _view.RaiseDriving(seated);
                }
            }
            else if (!seated) _targetPos = transform.position;
        }

        private void SetVisible(bool visible)
        {
            if (_renderers == null) _renderers = _graphics != null ? _graphics.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            foreach (Renderer r in _renderers) if (r != null) r.enabled = visible;
        }

        /// <summary>The only way to switch the capsule: Unity forgets the contact filter whenever it is re-enabled, and the bus then slams into the player.</summary>
        private void SetCapsule(bool on)
        {
            _cc.enabled = on;
            if (on) FragileCargo.VehiclePhysics.PlayerGhost.RegisterPlayer(_cc);
        }

        private void PlaceOwner(Vector3 position)
        {
            bool was = _cc.enabled;
            SetCapsule(false);
            transform.position = position;
            SetCapsule(was || !InSeat);
            _platform = null;
        }

        private float SeatReach => _seatReachArt * CabinScale;
        private float CabinScale => FragileCargo.Core.BusArtConfig.Active.BusScale;

        /// <summary>Graphics-local y of the cabin floor.</summary>
        private float FloorLocalY => FragileCargo.Core.BusSeatLayout.FloorY * CabinScale - FragileCargo.Core.BusSeatLayout.Ground;

        private void FillHipTable()
        {
            for (int i = 0; i < _hipX.Length; i++)
            {
                Vector3 hip = FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.HipArt(i), CabinScale);
                _hipX[i] = hip.x;
                _hipZ[i] = hip.z;
            }
        }

        /// <summary>World position of a seat's hip anchor (where the prompt is drawn).</summary>
        private Vector3 SeatWorld(int slot)
        {
            Transform g = _carGraphics != null ? _carGraphics : (_vehicle.Value != null ? _vehicle.Value.transform : null);
            return g == null ? transform.position : g.TransformPoint(FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.HipArt(slot), CabinScale));
        }

        /// <summary>Where somebody lands when they stand up from <paramref name="slot"/>: the cabin aisle on the floor, just above it so the capsule settles.</summary>
        private Vector3 StandPoint(int slot)
        {
            Transform g = _carGraphics != null ? _carGraphics : (_vehicle.Value != null ? _vehicle.Value.transform : null);
            if (g == null) return transform.position;
            return g.TransformPoint(FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.StandArt(Mathf.Max(0, slot)), CabinScale) + Vector3.up * 0.06f);
        }

        /// <summary>Rebuilds who sits where on this player's car from the replicated seat state.</summary>
        private void FillBook()
        {
            _book.Clear();
            foreach (NetworkedPlayer other in IsServerStarted ? ServerAll : All)
            {
                if (other != null && other != this && other.InSeat && other._vehicle.Value == _vehicle.Value) _book.Restore(other.ObjectId, other.SeatIndex);
            }
        }

        /// <summary>The nearest free seat <paramref name="worldPos"/> can sit in (-1 none); <paramref name="slack"/> widens the reach (the host is lenient).</summary>
        private int PickSeat(Vector3 worldPos, float slack)
        {
            if (_vehicle.Value == null) return -1;
            Transform g = _carGraphics != null ? _carGraphics : _vehicle.Value.transform;
            Vector3 l = g.InverseTransformPoint(worldPos);
            FillHipTable();
            FillBook();
            return _book.PickSeat(_hipX, _hipZ, l.x, l.y, l.z, FloorLocalY, SeatReach + slack, FloorBelowArt * CabinScale, FloorAboveArt * CabinScale);
        }

        // ---------------------------------------------------------------- HUD prompts

        /// <summary>World-space highlight on the free seat the local player stands next to: [E] Sit · Driver seat.</summary>
        private sealed class SeatPrompt : IInteractionPrompt
        {
            private readonly NetworkedPlayer _p;
            public SeatPrompt(NetworkedPlayer p) { _p = p; }
            public bool PromptActive => !_p.InSeat && !_p._carrying.Value && _p._hoverSeat >= 0;
            public Vector3 PromptPosition => _p.SeatWorld(Mathf.Max(0, _p._hoverSeat)) + Vector3.up * 0.55f;
            public string PromptKey => PlayerBridge.InteractLabel;
            public string PromptVerb => SitVerb;
            public string PromptTarget => SeatNames[Mathf.Clamp(_p._hoverSeat, 0, SeatNames.Length - 1)];
        }

        private sealed class PlankPrompt : IInteractionPrompt
        {
            public bool Active;
            public Vector3 Position;
            public bool PromptActive => Active;
            public Vector3 PromptPosition => Position;
            public string PromptKey => PlayerBridge.PlankLabel;
            public string PromptVerb => PlankVerb;
            public string PromptTarget => null;
        }

        private void RefreshPlankPrompt(float now)
        {
            if (now < _nextPlankCheck || _plankPrompt == null) return;
            _nextPlankCheck = now + 0.25f;
            _plankPrompt.Active = false;
            if (_plankConfig == null || InSeat) return;
            PlankAnchorPoint.Collect(_anchors);
            if (PlankMath.TrySnap(transform.position, _anchors, _plankConfig, out PlankPose pose))
            {
                _plankPrompt.Active = true;
                _plankPrompt.Position = pose.Position + Vector3.up * 1.2f;
            }
        }

        // ---------------------------------------------------------------- owner / remote update

        private float _pyrCutOffFor;

        /// <summary>Host: a player on foot who is cut off from the rig on the pyramid (walked or was flung off an edge to another terrace) is carried to it once any ragdoll is over. No walking back up.</summary>
        private void ServerPyramidWatch()
        {
            NetworkedVehicle car = ServerCar;
            if (car == null || car.Vehicle == null || car.Vehicle.Body == null) return;
            bool cut = !InSeat && FragileCargo.Core.Level.PyramidRecoveryRules.IsCutOffOnFoot(_serverPos, car.Vehicle.Body.position);
            if (!FragileCargo.Core.Level.PyramidRecoveryRules.Tick(ref _pyrCutOffFor, Time.deltaTime, cut, Ragdolled)) return;
            Debug.Log("[PYRAMID] on-foot rescue: connection " + Owner.ClientId + " at " + _serverPos.ToString("F1") + " carried to the rig");
            ServerPlaceBesideCar();
        }

        private void Update()
        {
            if (IsServerStarted) ServerPyramidWatch();
            if (!IsClientStarted) return;
            if (IsOwner) OwnerUpdate(Time.deltaTime);
            else RemoteUpdate(Time.deltaTime);
        }

        private void OwnerUpdate(float dt)
        {
            PlayerIntent intent = PlayerBridge.Intent;
            if (BuildBridge.Active) intent.Interact = false; // hold-E deconstructs while building, it must not enter the car
            float now = Time.realtimeSinceStartup;
            bool driving = InSeat;
            Transform car = _vehicle.Value != null ? _vehicle.Value.transform : null;
            if (RagdollOwnerTick(now)) return; // limp: the ragdoll owns the body (no walking, sitting, planks)

            if ((_options.AutoSeat >= 0 || _options.AutoDrive) && car != null && now >= _nextSeatLog)
            {
                _nextSeatLog = now + 2f;
                var rb = car.GetComponent<Rigidbody>();
                Debug.Log("[SEATLOG] t=" + now.ToString("F1") + " me=" + OwnerId + " seat=" + SeatIndex + " hover=" + _hoverSeat + " carOwner=" + _vehicle.Value.OwnerId + " carIsMine=" + _vehicle.Value.IsOwner
                    + " car=" + car.position.ToString("F1") + " speed=" + (rb != null ? rb.linearVelocity.magnitude.ToString("F1") : "?") + " me@=" + transform.position.ToString("F1")
                    + " local=" + (_carGraphics != null ? _carGraphics : car).InverseTransformPoint(transform.position).ToString("F2"));
            }

            // Scripted smoke players (-autodrive = the driver seat, -autoseat N = seat N): walk round to the sliding door, hop up the steps, cross the cabin, sit with E.
            int autoSeat = _options.AutoSeat >= 0 ? _options.AutoSeat : _options.AutoDrive ? 0 : -1;
            if (autoSeat >= 0 && !driving && !_autoExitDone && !_autoOarWorking && car != null && !_carrying.Value && now - _startedAt > 1.5f) AutoWalkToSeat(ref intent, now, autoSeat);

            if (_options.AutoExitSeconds > 0f && driving && !_autoExitDone && now - _drivingSince > _options.AutoExitSeconds)
            {
                _autoExitDone = true;
                _autoWalkUntil = now + 4.5f;
                intent.Interact = true;
            }

            if (!driving && _autoExitDone && now < _autoWalkUntil && now > _autoWalkUntil - 3f) { intent.Move = new Vector2(0f, 1f); intent.CameraYaw = _yaw; }

            if (OarOwnerTick(ref intent, now)) return; // on a sweep oar: rooted to the station, WASD poles

            bool carryTookInteract = CarryOwnerUpdate(ref intent, now, driving);
            _hoverSeat = !driving && !_carrying.Value && _cc.enabled ? PickSeat(transform.position, 0f) : -1; // proximity highlight: SeatPrompt draws it
            if (driving)
            {
                if (car != _speedBodyFor) { _speedBodyFor = car; _speedBody = car != null ? car.GetComponent<Rigidbody>() : null; }
                float carSpeed = _speedBody != null ? _speedBody.linearVelocity.magnitude : 0f;
                if (FragileCargo.Core.UI.PromptRules.StandUpHint(true, carSpeed, false))
                {
                    // on its side or roof: the useful key is "right the car", not "stand up"
                    if (car != null && car.up.y < 0.55f && IsDriver) ContextHints.Offer(PlayerBridge.RightCarLabel, "Right the car", PromptPriority.Safety, PromptGroup.Safety);
                    else ContextHints.Offer(PlayerBridge.InteractLabel, StandVerb);
                }
            }
            // sit is the world prompt at the seat only (no duplicate in the bottom bar)

            // Scripted smoke: unstick as the driver, then once more on foot after the scripted exit.
            if (_options.AutoUnstickSeconds > 0f)
            {
                if (_autoUnstickStage == 0 && driving && now - _drivingSince > _options.AutoUnstickSeconds) { _autoUnstickStage = 1; intent.Unstick = true; }
                else if (_autoUnstickStage == 1 && !driving && _autoExitDone && now > _autoWalkUntil + 0.5f) { _autoUnstickStage = 2; intent.Unstick = true; }
            }

            if (intent.Unstick) ServerUnstick();
            else if (intent.RightCar && IsDriver) ServerRightCar();
            if (intent.DebugWarp != 0 && CheckpointTracker.DevEnabled) ServerDebugWarp(intent.DebugWarp);

            if (intent.Interact)
            {
                if (driving) ServerStand();
                else if (_hoverSeat >= 0) ServerSit(_hoverSeat);
            }

            // no 'place plank' key any more: planks are carried and put down by hand (build mode)

            CrewOwnerTick(intent, now);
            if (driving) { _animSpeed = 0f; return; }
            if (!_cc.enabled) return;

            // Zipline: hanging from a rope replaces walking; the release hands its velocity back to the walker.
            if (BuildBridge.Local != null && !_carrying.Value)
            {
                bool hanging = BuildBridge.Local.RopeTick(ref intent, transform.position, BuildBridge.Active, dt, out Vector3 rideTo, out Vector3 rideExit, out bool rideExited);
                if (rideExited) { _horizontal = new Vector3(rideExit.x, 0f, rideExit.z); _vy = rideExit.y; _platform = null; }
                if (hanging)
                {
                    Vector3 before = transform.position;
                    _cc.Move(rideTo - before);
                    Vector3 along = rideTo - before;
                    if (along.x * along.x + along.z * along.z > 0.0004f) _yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                    _vy = 0f;
                    _horizontal = Vector3.zero;
                    _platform = null;
                    _animSpeed = 0f;
                    if (now >= _nextPose) { _nextPose = now + PoseInterval; ServerPose(transform.position, _yaw, 0f); }
                    return;
                }
            }

            if (_options.AutoJump && now >= _nextAutoJump && _cc.isGrounded) { _nextAutoJump = now + 2.2f; intent.Jump = true; }
            if (_options.AutoPush && car != null && HullPoint(car, transform.position, out Vector3 pushAt))
            {
                Vector3 toHull = AutoPushTarget(car, pushAt) - transform.position; toHull.y = 0f;
                intent.Move = new Vector2(0f, 1f);
                intent.Sprint = true; // a shove is Shift + walk
                intent.CameraYaw = Mathf.Atan2(toHull.x, toHull.z) * Mathf.Rad2Deg;
            }

            if (_options.AutoClimb) AutoClimb(now, car);

            SimulateOnFoot(intent, dt);
            PushOwnerTick(intent, now);
            if (now >= _nextPose) { _nextPose = now + PoseInterval; ServerPose(transform.position, _yaw, _animSpeed); }
        }

        private int _walkStage;
        private float _nextSeatLog;
        private float _nextHop;

        /// <summary>
        /// Smoke only (-autodrive = driver seat, -autoseat N): a scripted human that walks the way a player would. Waypoints are car-local metres: round the nose to the
        /// right-hand sliding door, in through it (hopping the steps), then to the aisle beside the wanted seat; once the host-side seat check would accept it, E.
        /// </summary>
        private void AutoWalkToSeat(ref PlayerIntent intent, float now, int seat)
        {
            Transform g = _carGraphics != null ? _carGraphics : _vehicle.Value.transform;
            float k = CabinScale;
            Vector3 local = g.InverseTransformPoint(transform.position);
            Vector3 aisle = FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.StandArt(seat), k);
            Vector2[] route =
            {
                local.x < 0f && local.z < 2.4f * k ? new Vector2(-2.1f * k, local.z < -0.6f * k ? 3.9f * k : local.z + 1.2f * k) : new Vector2(local.x, local.z), // left of the bus: up the side
                new Vector2(2.2f * k, 3.9f * k),                // round the nose
                new Vector2(2.2f * k, -0.06f * k),               // beside the sliding door
                new Vector2(0.9f * k, -0.06f * k),               // up the steps, through the doorway
                new Vector2(0.18f * k, -0.06f * k),               // inside, in the aisle
                new Vector2(aisle.x, aisle.z),          // beside the seat
            };
            if (_hoverSeat == seat && _cc.enabled) { intent.Interact = true; return; }
            if (_walkStage >= route.Length) _walkStage = route.Length - 1;
            if (_walkStage == 0 && local.x > 0.9f * k) _walkStage = 2; // spawned on the door side already
            Vector2 target = route[_walkStage];
            Vector2 flat = new Vector2(target.x - local.x, target.y - local.z);
            if (flat.magnitude < 0.45f && _walkStage < route.Length - 1) _walkStage++;
            Vector3 toWorld = g.TransformDirection(new Vector3(flat.x, 0f, flat.y));
            intent.CameraYaw = Mathf.Atan2(toWorld.x, toWorld.z) * Mathf.Rad2Deg;
            intent.Move = flat.magnitude > 0.2f ? new Vector2(0f, 1f) : Vector2.zero;
            if (_walkStage >= 3 && now >= _nextHop && _cc.isGrounded && local.y < FloorLocalY - 0.1f) { _nextHop = now + 0.7f; intent.Jump = true; } // up the stairs
        }

        private int _climbStage;

        /// <summary>
        /// Smoke only (-autoclimb): inside the host's spawn grace window (it accepts a 12 m jump) drop this player onto the parked rig: players with an odd owner id on the
        /// trailer deck, even ones on the car roof. The driver bot then drives off with them aboard, proving both can be stood on and carried.
        /// </summary>
        private void AutoClimb(float now, Transform car)
        {
            if (car == null || _climbStage != 0 || now - _startedAt < 0.8f) return;
            bool deck = OwnerId % 2 == 1;
            Vector3 p;
            if (deck)
            {
                NetworkedTrailer trailer = FindFirstObjectByType<NetworkedTrailer>(); // smoke only, once
                if (trailer == null || trailer.LoadDeck == null) return;
                p = trailer.LoadDeck.position + Vector3.up * 0.5f;
            }
            else p = car.TransformPoint(new Vector3(0.15f, 0.07f + 0.3f, -0.45f)); // inside the bus cabin, a little above its floor
            _climbStage = 1;
            Debug.Log("[PLAYER] autoclimb: onto the " + (deck ? "trailer deck" : "bus cabin") + " at " + p);
            PlaceOwner(p);
            _vy = 0f;
        }

        private void SimulateOnFoot(PlayerIntent intent, float dt)
        {
            // Carry with whatever we stand on (the trailer deck, the barge).
            if (_platform != null)
            {
                Quaternion d = _platform.rotation * Quaternion.Inverse(_platformRot);
                Vector3 carried = _platform.position + d * (transform.position - _platformPos);
                _cc.Move(carried - transform.position);
                _yaw += d.eulerAngles.y;
                _platformPos = _platform.position;
                _platformRot = _platform.rotation;
            }

            // No swimming: anyone who ends up in the river is put back aboard the car (standing in its cabin) with a splash.
            if (_vehicle.Value != null && FragileCargo.Core.Level.LevelContext.Current.InWaterZone(transform.position) && transform.position.y < FragileCargo.Core.Level.LevelContext.Current.WaterY - 0.5f)
            {
                FragileCargo.Core.Events.RiverEvents.RaftBumped.Raise(new FragileCargo.Core.Events.RaftBump(new Vector3(transform.position.x, FragileCargo.Core.Level.LevelContext.Current.WaterY, transform.position.z), 5f));
                PlaceOwner(StandPoint(0));
                _vy = 0f;
                _horizontal = Vector3.zero;
                return;
            }

            Vector3 wish = Quaternion.Euler(0f, intent.CameraYaw, 0f) * new Vector3(intent.Move.x, 0f, intent.Move.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            float speed = (intent.Sprint ? _runSpeed : _walkSpeed) * CarrySpeedScale;
            _horizontal = Vector3.MoveTowards(_horizontal, wish * speed, 30f * dt);

            bool grounded = _cc.isGrounded;
            if (grounded && _vy < 0f) _vy = -2f;
            if (grounded && intent.Jump) _vy = _jumpSpeed;
            _vy += _gravity * dt;
            _cc.Move((_horizontal + Vector3.up * _vy) * dt);

            if (_horizontal.sqrMagnitude > 0.25f)
            {
                float heading = Mathf.Atan2(_horizontal.x, _horizontal.z) * Mathf.Rad2Deg;
                _yaw = Mathf.LerpAngle(_yaw, heading, 1f - Mathf.Exp(-_turnSharpness * dt));
            }

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _animSpeed = _horizontal.magnitude;

            Transform standing = null;
            if (_cc.isGrounded && Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.7f, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody != null && !hit.collider.transform.IsChildOf(transform)) standing = hit.rigidbody.transform;
            if (standing != _platform && standing != null)
            {
                _platformPos = standing.position;
                _platformRot = standing.rotation;
                Debug.Log("[PLAYER] standing on " + standing.name + " (height above the platform origin " + (transform.position.y - standing.position.y).ToString("F2") + " m)");
            }

            _platform = standing;
            bool onRaft = standing != null && standing.GetComponentInParent<NetworkedBarge>() != null; // HUD: a rider on the raft is not on foot (no walk/sprint/jump hints)
            if (onRaft != _onRaft) { _onRaft = onRaft; HudEvents.Mode.Raise(onRaft ? ControlMode.Rider : ControlMode.OnFoot); }
            if (grounded && _horizontal.sqrMagnitude > 0.16f)
            {
                if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit fh, 0.8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (fh.collider != _footCollider || fh.collider is TerrainCollider) { _footCollider = fh.collider; _footSurface = FragileCargo.Core.Audio.SurfaceProbe.At(fh); }
                    FragileCargo.Core.Audio.AudioEvents.Foot.Raise(new FragileCargo.Core.Audio.FootState(_horizontal.magnitude, true, _footSurface));
                }
            }
        }

        private bool _onRaft;
        private Collider _footCollider;
        private FragileCargo.Core.Audio.SurfaceKind _footSurface;

        private void RemoteUpdate(float dt)
        {
            if (ManningOar && OarPose(out Vector3 at, out float oarYaw)) { transform.SetPositionAndRotation(at, Quaternion.Euler(0f, oarYaw, 0f)); _targetPos = at; _animSpeed = 0f; return; }
            if (InSeat || Ragdolled) return; // LateUpdate seats it / the ragdoll moves it
            float k = 1f - Mathf.Exp(-14f * dt);
            if ((transform.position - _targetPos).sqrMagnitude > 25f) transform.position = _targetPos;
            else transform.position = Vector3.Lerp(transform.position, _targetPos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _targetYaw, 0f), k);
            _animSpeed = Mathf.Lerp(_animSpeed, _remoteSpeed, k);
        }

        private void LateUpdate()
        {
            if (IsServerStarted) SyncPushing();
            if (InSeat && _carGraphics != null)
            {
                // root = the seat's hip anchor (BusSeatLayout, the same point the seat art and DriverPoseIK use) minus the sit pose's hip height; DriverPoseIK then settles the hip bone exactly onto the cushion
                int slot = SeatIndex;
                Vector3 seat = FragileCargo.Core.BusSeatLayout.ToGraphicsLocal(FragileCargo.Core.BusSeatLayout.HipArt(slot), FragileCargo.Core.BusArtConfig.Active.BusScale) + Vector3.down * 0.57f;
                transform.SetPositionAndRotation(_carGraphics.TransformPoint(seat), _carGraphics.rotation * FragileCargo.Core.BusSeatLayout.Rotation(slot));
                if (IsOwner) _yaw = transform.eulerAngles.y;
            }

            if ((_anim == null || !_anim.gameObject.activeInHierarchy) && Time.unscaledTime >= _nextAnimLookup)
            {
                _nextAnimLookup = Time.unscaledTime + 1f;
                _anim = _graphics != null ? _graphics.GetComponentInChildren<Animator>(false) : null;
                // CullUpdateTransforms freezes the bones while the rider is off-screen (a teleport, a camera swing): on the first visible frame the skeleton shows its bind pose (a T-pose) before the animator catches up.
                if (_anim != null) _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if (_anim == null || _anim.runtimeAnimatorController == null) return;
            _anim.SetFloat(SpeedId, _animSpeed);
            _anim.SetBool(SeatedId, InSeat);

            // jump / fall / carry / push parameters. The owner uses its real controller state (ground contact + vertical velocity); remote players only have positions, so vertical speed is measured. Both go through AirborneTracker so a bump, a platform move or a teleport cannot put the fall pose on a standing rider.
            float dtAnim = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 animPos = transform.position;
            bool teleported = (animPos - _animLastPos).sqrMagnitude > FragileCargo.Core.AirborneTracker.TeleportMeters * FragileCargo.Core.AirborneTracker.TeleportMeters;
            float measured = teleported ? 0f : Mathf.Clamp((animPos.y - _animLastPos.y) / dtAnim, -30f, 30f);
            _animVSpeed = teleported ? 0f : Mathf.Lerp(_animVSpeed, measured, 1f - Mathf.Exp(-30f * dtAnim));
            _animLastPos = animPos;
            bool ownerPhysics = IsOwner && _cc != null;
            bool rawAir = ownerPhysics ? !_cc.isGrounded : Mathf.Abs(_animVSpeed) > 4.5f;
            bool airborne = _airTracker.Step(rawAir && !InSeat, animPos, dtAnim);
            _anim.SetBool(GroundedId, !airborne);
            _anim.SetFloat(VSpeedId, ownerPhysics ? _vy : _animVSpeed);
            bool carrying = Carrying;
            if (IsOwner && PlayerBridge.Local != null) PlayerBridge.Local.Carrying = carrying;
            if (carrying && !_animCarryPrev) _anim.SetTrigger(PickupId);
            _animCarryPrev = carrying;
            _anim.SetBool(CarryingId, carrying);
            bool pushingNow = (Pushing || ManningOar) && !carrying;
            if (pushingNow != _animPushPrev) { _animPushPrev = pushingNow; if (_options.SmokeSeconds > 0f) Debug.Log("[ANIM] " + (IsOwner ? "own" : "remote") + " player pushing=" + pushingNow); }
            _anim.SetBool(PushingId, pushingNow);
            if (_options.SmokeSeconds > 0f && Time.unscaledTime >= _nextAnimStateLog)
            {
                _nextAnimStateLog = Time.unscaledTime + 1f; // smoke diagnostics only: which clip is really playing (matches the shot timestamps)
                var infos = _anim.GetCurrentAnimatorClipInfo(0);
                Debug.Log("[ANIM] " + (IsOwner ? "own" : "remote") + " state=" + SmokeStateName(_anim.GetCurrentAnimatorStateInfo(0)) + " clip=" + (infos.Length > 0 ? infos[0].clip.name : "none") + " airborne=" + airborne + " autojump=" + _options.AutoJump + " seated=" + InSeat + " t=" + Time.unscaledTime.ToString("F1"));
            }
        }


        private static readonly string[] SmokeStates = { "Idle", "Locomotion", "CarryLocomotion", "JumpUp", "Fall", "Land", "Push", "Pickup", "Stumble", "Cheer", "Point", "Flinch", "Sit" };

        private static string SmokeStateName(AnimatorStateInfo info)
        {
            for (int i = 0; i < SmokeStates.Length; i++) if (info.IsName(SmokeStates[i])) return SmokeStates[i];
            return "other";
        }

        // ---------------------------------------------------------------- network

        [ServerRpc]
        private void ServerPose(Vector3 position, float yaw, float speed, Channel channel = Channel.Unreliable)
        {
            if (InSeat) return;
            if (float.IsNaN(position.x + position.y + position.z + yaw + speed) || float.IsInfinity(position.x + position.y + position.z)) return;
            float dt = Mathf.Clamp(Time.time - _lastPoseTime, 0.02f, 1f);
            float allowed = Time.time < _graceUntil ? 12f : dt * MaxCarriedSpeed + 1f;
            if ((position - _serverPos).magnitude > allowed || position.y < -200f)
            {
                Rejected++;
                if (Rejected <= 5) Debug.Log("[PLAYER] pose rejected: moved " + (position - _serverPos).magnitude.ToString("F1") + " m in " + dt.ToString("F2") + " s");
                TargetCorrect(Owner, _serverPos);
                return;
            }

            _lastPoseTime = Time.time;
            _serverPos = position;
            if (!IsClientStarted) transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            ObserversPose(position, yaw, speed);
        }

        [ObserversRpc(ExcludeOwner = true)]
        private void ObserversPose(Vector3 position, float yaw, float speed, Channel channel = Channel.Unreliable)
        {
            _targetPos = position;
            _targetYaw = yaw;
            _remoteSpeed = speed;
        }

        [TargetRpc]
        private void TargetCorrect(NetworkConnection conn, Vector3 position)
        {
            PlaceOwner(position);
            _vy = 0f;
        }

        /// <summary>Owner asks to sit in <paramref name="seat"/>; the host checks reach and occupancy (<see cref="FragileCargo.Core.SeatBook"/>) and replicates the seat. Seat 0 makes them the driver.</summary>
        [ServerRpc]
        private void ServerSit(int seat)
        {
            if (InSeat) return; // the owner may repeat the request before the replicated seat arrives
            if (!ServerTrySit(seat, true)) TargetSitRefused(Owner, seat);
        }

        /// <summary>Harness (host only, dev builds): seats this player without walking round the bus (the desert scripted walk-to-seat never gets out of spawn).</summary>
        public bool DevSeat(int seat) => IsServerStarted && ServerTrySit(seat, false);

        private bool ServerTrySit(int seat, bool requireReach)
        {
            Transform car = _vehicle.Value != null ? _vehicle.Value.transform : null;
            if (InSeat || car == null || Ragdolled) return false;
            if (requireReach && !SeatInReach(_serverPos, seat))
            {
                Debug.Log("[SEAT] refused: connection " + Owner.ClientId + " is not next to seat " + seat + " (server pos local " + (_carGraphics != null ? _carGraphics : _vehicle.Value.transform).InverseTransformPoint(_serverPos).ToString("F2") + ", floor y " + FloorLocalY.ToString("F2") + ")");
                return false;
            }

            FillBook();
            FragileCargo.Core.SitResult result = _book.TrySit(ObjectId, seat);
            if (result != FragileCargo.Core.SitResult.Ok)
            {
                Debug.Log("[SEAT] refused: connection " + Owner.ClientId + " seat " + seat + " -> " + result);
                return false;
            }

            if (seat == FragileCargo.Core.SeatBook.DriverSeat && _vehicle.Value.Owner != Owner) _vehicle.Value.GiveOwnership(Owner); // the driver seat hands the car's prediction/input authority over
            _seatCode.Value = seat + 1;
            Debug.Log("[SEAT] server: connection " + Owner.ClientId + " sits in seat " + seat + (seat == 0 ? " and is now the driver (car owner=" + _vehicle.Value.OwnerId + ")" : " as a rider"));
            return true;
        }

        private bool SeatInReach(Vector3 worldPos, int seat)
        {
            if (_vehicle.Value == null) return false;
            Transform g = _carGraphics != null ? _carGraphics : _vehicle.Value.transform;
            Vector3 l = g.InverseTransformPoint(worldPos);
            FillHipTable();
            if (seat < 0 || seat >= _hipX.Length) return false;
            float dx = _hipX[seat] - l.x, dz = _hipZ[seat] - l.z;
            return dx * dx + dz * dz <= (SeatReach + ReachSlackArt * CabinScale) * (SeatReach + ReachSlackArt * CabinScale) && l.y >= FloorLocalY - FloorBelowArt * CabinScale && l.y <= FloorLocalY + FloorAboveArt * CabinScale;
        }

        [TargetRpc]
        private void TargetSitRefused(NetworkConnection conn, int seat)
        {
            Debug.Log("[SEAT] the host refused seat " + seat + " (taken or out of reach)");
        }

        [ServerRpc]
        private void ServerStand()
        {
            if (!InSeat) return;
            int seat = SeatIndex;
            _serverPos = StandPoint(seat);
            _lastPoseTime = Time.time;
            _graceUntil = Time.time + 1.5f;
            if (!IsClientStarted) transform.position = _serverPos;
            _seatCode.Value = 0;
            Debug.Log("[SEAT] server: connection " + Owner.ClientId + " stood up from seat " + seat + (seat == 0 ? " (the bus is driverless: brakes on)" : ""));
        }

        /// <summary>Host only: put this player on the ground beside the car (a free spot), as if it had walked there.</summary>
        internal void ServerPlaceBesideCar()
        {
            Transform car = _vehicle.Value != null ? _vehicle.Value.transform : null;
            if (car == null) return;
            UnstickService.FindSpotBesideCar(car, _carGraphics, this, out Vector3 spot);
            ServerRelocate(spot);
        }

        private void ServerRelocate(Vector3 position)
        {
            _serverPos = position;
            _lastPoseTime = Time.time;
            _graceUntil = Time.time + 1.5f;
            if (!IsClientStarted) transform.position = position;
            TargetCorrect(Owner, position);
        }

        /// <summary>Tap of the unstick key as the driver: the host rights the car where it stands (cooldown-free, no crate penalty).</summary>
        [ServerRpc]
        private void ServerRightCar()
        {
            NetworkedVehicle car = ServerCar;
            if (car != null && IsDriver) car.ServerRightNow();
        }

        /// <summary>The unstick command: a driver puts the rig back at the last checkpoint, anybody else is teleported into the car (host decides; cooldowns apply).</summary>
        [ServerRpc]
        private void ServerUnstick()
        {
            NetworkedVehicle car = ServerCar;
            if (car == null) return;
            if (IsDriver)
            {
                if (car.ServerUnstick(out float left))
                {
                    UnstickService.CountRig();
                    Debug.Log("[UNSTICK] rig ok: connection " + Owner.ClientId + " put the car + trailer back at checkpoint " + (CheckpointTracker.Instance != null ? CheckpointTracker.Instance.Reached : -1));
                    TargetUnstickResult(Owner, (byte)UnstickKind.Rig);
                }
                else
                {
                    UnstickService.CountRefused();
                    Debug.Log("[UNSTICK] rig refused: cooldown " + left.ToString("F1") + " s");
                    TargetUnstickResult(Owner, (byte)UnstickKind.Cooldown);
                }

                return;
            }

            if (Time.time < _unstickReadyAt)
            {
                UnstickService.CountRefused();
                TargetUnstickResult(Owner, (byte)UnstickKind.Cooldown);
                return;
            }

            _unstickReadyAt = Time.time + UnstickService.PlayerCooldownSeconds;
            string where;
            if (!InSeat && ServerTrySit(FragileCargo.Core.SeatBook.DriverSeat, false))
            {
                // Driver seat is free: go straight into it (the car's owner changes hands exactly as when sitting down by walking).
                where = "driver seat";
            }
            else
            {
                if (InSeat) _seatCode.Value = 0;
                ServerPlaceBesideCar();
                where = "beside the car";
            }

            UnstickService.CountPlayer();
            Debug.Log("[UNSTICK] player ok: connection " + Owner.ClientId + " -> " + where);
            TargetUnstickResult(Owner, (byte)UnstickKind.Player);
        }

        /// <summary>Dev playtest key (F8 / Shift+F8): host validates dev mode, then warps the whole rig to the next / previous checkpoint.</summary>
        [ServerRpc]
        private void ServerDebugWarp(int direction)
        {
            if (!CheckpointTracker.DevEnabled || CheckpointTracker.Instance == null) return;
            NetworkedVehicle car = ServerCar;
            if (car == null) return;
            CheckpointTracker.Instance.ServerWarpRelative(car, direction > 0 ? 1 : -1);
        }

        [TargetRpc]
        private void TargetUnstickResult(NetworkConnection conn, byte kind)
        {
            UnstickService.CountConfirmed((UnstickKind)kind);
            UnstickEvents.Result.Raise((UnstickKind)kind);
        }

        [ServerRpc]
        private void ServerPlank()
        {
            if (_vehicle.Value == null) return;
            var placer = _vehicle.Value.GetComponent<PlankPlacer>();
            if (placer == null) return;
            if (InSeat) placer.PlaceAheadOnServer();
            else placer.PlaceNearOnServer(_serverPos);
            ObserversPoint();
        }

        [ObserversRpc]
        private void ObserversPoint()
        {
            var support = GetComponent<NetworkedSupport>();
            if (support != null) support.Gesture("Point");
        }
    }
}
