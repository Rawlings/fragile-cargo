using FragileCargo.Core;
using System;
using FishNet.Component.Prediction;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using FragileCargo.Core.Events;
using FragileCargo.Core.Items;
using FragileCargo.Core.Level;
using FragileCargo.Core.Mounts;
using FragileCargo.Core.UI;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Client-predicted, server-authoritative wrapper around a <see cref="RaycastVehicle"/>.
    ///
    /// Every network tick: the owner samples its input source and sends quantised input (Replicate); the server and
    /// the owner both run the SAME vehicle step with that input; the server sends back its state (Reconcile) and the owner
    /// rolls back + replays if it disagrees. Physics is stepped by FishNet's TimeManager (PhysicsMode.TimeManager),
    /// so the vehicle never steps itself here (AutoStep must be false).
    ///
    /// Reconciled state: Rigidbody state, steer angle, per-wheel previous spring length, last held input. See
    /// the "Hidden state" note on <see cref="RaycastVehicle"/>.
    /// </summary>
    [RequireComponent(typeof(RaycastVehicle))]
    public sealed class NetworkedVehicle : TickNetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LocalOwnerStarted = null;
            RespawnCount = default;
            All.Clear();
        }

        public struct ReplicateData : IReplicateData
        {
            public QuantizedVehicleInput Input;
            private uint _tick;

            public ReplicateData(QuantizedVehicleInput input)
            {
                Input = input;
                _tick = 0;
            }

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        public struct ReconcileData : IReconcileData
        {
            public RigidbodyState Body;
            public float SteerAngle;
            public float PreviousLength0;
            public float PreviousLength1;
            public float PreviousLength2;
            public float PreviousLength3;
            public QuantizedVehicleInput HeldInput;
            /// <summary>Assist timers in whole milliseconds (see RaycastVehicle hidden state): flipped, stuck, hop cooldown.</summary>
            public ushort FlippedMs, StuckMs, CooldownMs;
            private uint _tick;

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        private const int HistorySize = 512; // ticks of local state kept for measuring reconcile error (>10 s at 50 Hz)

        /// <summary>Same moment as <see cref="NetworkEvents.LocalVehicleStarted"/> but with the full component (internal: FishNet types stay inside this assembly).</summary>
        internal static event Action<NetworkedVehicle> LocalOwnerStarted;

        public RaycastVehicle Vehicle { get; private set; }
        public ReconcileStats Stats { get; } = new ReconcileStats();
        public bool IsSimulating { get; private set; }

        private IVehicleInputSource _inputSource;
        private QuantizedVehicleInput _heldInput;
        private readonly uint[] _historyTick = new uint[HistorySize];
        private readonly Vector3[] _historyPosition = new Vector3[HistorySize];
        private const float SlipCheckMetres = 0.05f;
        private bool _historyReady;
        private int _largeLogged;

        // ---- car mounts (roof box, lamp bar, chains, mud kit): one replicated bitmask, effects applied identically on host and clients ----
        private readonly SyncVar<byte> _mounts = new SyncVar<byte>();

        /// <summary>Installed mounts (bit per <see cref="MountId"/>). Replicated; persists until the run restarts.</summary>
        public byte Mounts => _mounts.Value;

        /// <summary>Raised on every machine when the installed mounts change (visuals, lights, inventory size listen).</summary>
        public event Action<byte> MountsChanged;

        public bool HasMount(MountId id) => Mounts.Has(id);

        /// <summary>Host: fits a mount (false if it is already on).</summary>
        public bool ServerInstallMount(MountId id)
        {
            if (!IsServerStarted || Mounts.Has(id)) return false;
            _mounts.Value = Mounts.With(id);
            return true;
        }

        /// <summary>Host: a fresh run strips every mount (the pickups respawn along the route).</summary>
        public void ServerClearMounts()
        {
            if (IsServerStarted) { _mounts.Value = 0; _winchOn.Value = false; }
        }

        private void OnMountsChanged(byte previous, byte next, bool asServer)
        {
            ApplyMounts(next, asServer);
        }

        private void ApplyMounts(byte mask, bool asServer)
        {
            MountConfig cfg = MountConfig.Active;
            Vehicle.WadeLimit = MountMath.WadeLimit(mask.Has(MountId.BullBar), cfg.Tuning);
            if (!mask.Has(MountId.Winch) && asServer && IsServerStarted) { _winchOn.Value = false; }
            Vehicle.MudGripRelief = mask.Has(MountId.TyreChains) ? cfg.ChainsMudGrip : 0f;
            Vehicle.MudDragRelief = Mathf.Max(mask.Has(MountId.TyreChains) ? cfg.ChainsMudDrag : 0f, mask.Has(MountId.MudKit) ? cfg.MudKitMudDrag : 0f);
            int extra = mask.Has(MountId.RoofBox) ? cfg.RoofBoxSlots : 0;
            if (asServer) { if (VehicleInventory.Instance != null) VehicleInventory.Instance.ServerSetBonusSlots(extra); }
            else InventoryHub.Vehicle.Resize(InventoryHub.VehicleSlots + extra);
            if (_mountState != null) _mountState.Set(mask);
            MountsChanged?.Invoke(mask);
        }

        private VehicleMounts _mountState;

        // ---- winch: host picks a tree/post, the cable state is replicated, both sides pull the bus in the predicted step ----
        private readonly SyncVar<bool> _winchOn = new SyncVar<bool>();
        private readonly SyncVar<Vector3> _winchAnchor = new SyncVar<Vector3>();
        private static readonly Collider[] WinchHits = new Collider[96];
        private static readonly System.Collections.Generic.List<Vector3> WinchCandidates = new System.Collections.Generic.List<Vector3>(96);
        private static readonly System.Collections.Generic.List<float> WinchRadii = new System.Collections.Generic.List<float>(96);
        private bool _winchHeldSent;

        /// <summary>Where the cable leaves the bus (world), a little ahead of the bumper at fairlead height.</summary>
        public Vector3 WinchFairlead => Vehicle.Body.position + Vehicle.Body.rotation * new Vector3(0f, 0.45f, 2.75f);

        public bool WinchActive => _winchOn.Value;

        // ---- crew push: the host sums the pushers, force + crew size are replicated, every machine applies them inside the predicted step ----
        private readonly SyncVar<Vector3> _pushForce = new SyncVar<Vector3>();
        private readonly SyncVar<byte> _pushCrew = new SyncVar<byte>();
        private float _pushExpires;

        /// <summary>Host: the live pushers on this bus (refreshed every fixed step; lapses on its own when they stop).</summary>
        public void ServerSetPush(Vector3 force, int pushers)
        {
            if (!IsServerStarted) return;
            _pushForce.Value = force;
            _pushCrew.Value = (byte)pushers;
            _pushExpires = Time.time + 0.1f;
        }

        // ---- bogged in deep sand: host-only (it alone knows the driver's throttle); riders read the one-bit SyncVar to show the "push" hint ----
        private readonly SyncVar<bool> _bogged = new SyncVar<bool>();
        private float _bogHeld;
        private Rigidbody _bogRb;

        /// <summary>True while the bus is crawling in deep sand with the driver on the throttle (a parked bus is never bogged).</summary>
        public bool Bogged => _bogged.Value;

        private void ServerBogTick(float dt, Vector3 p)
        {
            bool desert = FragileCargo.Core.Level.LevelContext.IsDesert;
            PushConfig pc = PushConfig.Active;
            if (_bogRb == null) _bogRb = GetComponent<Rigidbody>();
            float speed = _bogRb != null ? _bogRb.linearVelocity.magnitude : 0f;
            _bogHeld = PushRules.BogTimer(_bogHeld, desert ? FragileCargo.Core.Level.DesertSoftness.At(p.x, p.z) : Vehicle.MudSoftness, speed, InputQuantizer.Dequantize(_heldInput).Throttle, dt, pc.BogSoftness, pc.BogSpeed);
            bool on = _bogHeld >= pc.BogHoldSeconds;
            if (_bogged.Value != on) _bogged.Value = on;
        }

        private PushAssist CurrentPush()
        {
            if (_pushCrew.Value == 0) return default;
            PushConfig cfg = PushConfig.Active;
            return new PushAssist
            {
                Force = _pushForce.Value,
                Lift = cfg.LiftPerExtraPusher * (_pushCrew.Value - 1),
                TargetSpeed = PushRules.TargetSpeed(_pushCrew.Value, cfg.TargetSpeedOne, cfg.TargetSpeedTwo, cfg.TargetSpeedThree),
                SandRelief = PushRules.SandRelief(_pushCrew.Value, cfg.SandReliefPerPusher, cfg.MaxSandRelief),
                LateralGrip = cfg.LateralGripWhilePushed,
            };
        }

        private void OnWinchChanged(bool prevOn, bool nextOn, bool asServer) => PushWinchState();

        private void OnWinchAnchorChanged(Vector3 prev, Vector3 next, bool asServer) => PushWinchState();

        private void PushWinchState()
        {
            if (_mountState != null) _mountState.SetWinch(_winchOn.Value, _winchAnchor.Value);
        }

        /// <summary>Local rider holds/releases the winch key (called by <see cref="WinchUse"/>): sends the edge to the host.</summary>
        internal void ClientWinchHeld(bool held)
        {
            if (held == _winchHeldSent) return;
            _winchHeldSent = held;
            ServerWinch(held);
        }

        /// <summary>Dev harness (host): the winch key pressed by a rider in reach (hooks the best tree in front).</summary>
        internal bool DevStartWinch() => IsServerStarted && HasMount(MountId.Winch) && ServerStartWinch(MountConfig.Active.Tuning.WinchCone);

        [ServerRpc(RequireOwnership = false)]
        private void ServerWinch(bool on, NetworkConnection sender = null)
        {
            if (!on) { _winchOn.Value = false; return; }
            if (!HasMount(MountId.Winch)) return;
            MountTuning t = MountConfig.Active.Tuning;
            Transform rider = NetworkedPlayer.ServerBodyOf(sender);
            if (rider != null && (rider.position - Vehicle.Body.position).sqrMagnitude > t.WinchRiderReach * t.WinchRiderReach) return;
            ServerStartWinch(t.WinchCone);
        }

        /// <summary>Host: hooks the winch to the best tree/post in front (nearest inside the cone and range); false if there is none.</summary>
        private bool ServerStartWinch(float cone)
        {
            MountTuning t = MountConfig.Active.Tuning;
            Vector3 fairlead = WinchFairlead;
            Vector3 fwd = Vehicle.Body.rotation * Vector3.forward;
            int n = Physics.OverlapSphereNonAlloc(fairlead + fwd * (t.WinchRange * 0.5f), t.WinchRange, WinchHits, ~0, QueryTriggerInteraction.Ignore);
            WinchCandidates.Clear();
            WinchRadii.Clear();
            for (int i = 0; i < n; i++)
            {
                Collider c = WinchHits[i];
                if (!(c is CapsuleCollider) || c.attachedRigidbody != null) continue;
                Bounds b = c.bounds;
                if (b.size.y < 2.5f || b.size.x > 4f || b.size.z > 4f) continue;
                WinchCandidates.Add(new Vector3(b.center.x, fairlead.y, b.center.z));
                WinchRadii.Add(Mathf.Max(b.extents.x, b.extents.z));
            }

            int pick = MountMath.PickWinchAnchor(fairlead, fwd, WinchCandidates, t, cone);
            if (pick < 0) return false;
            Vector3 centre = WinchCandidates[pick];
            Vector3 toBus = fairlead - centre;
            toBus.y = 0f;
            _winchAnchor.Value = centre + toBus.normalized * WinchRadii[pick];
            _winchOn.Value = true;
            return true;
        }

        private void ApplyWinch()
        {
            if (!_winchOn.Value) return;
            MountTuning t = MountConfig.Active.Tuning;
            Vector3 fairlead = WinchFairlead;
            if (MountMath.WinchDone(fairlead, _winchAnchor.Value, t)) { if (IsServerStarted) _winchOn.Value = false; return; }
            float share = MountMath.WinchSpeedFactor(Vehicle.Body.linearVelocity, fairlead, _winchAnchor.Value, t);
            Vehicle.Body.AddForceAtPosition(MountMath.WinchPull(fairlead, _winchAnchor.Value, (float)TimeManager.TickDelta * TimeManager.Tick, t) * share, fairlead, ForceMode.Force);
        }

        // ---- bull bar: a slow frontal bump costs the crate a fraction of its damage ----
        /// <summary>Collision impulse as the crash ledger bills it: the kinematic swinging log declares a scale (SlapstickConfig.SwingCrashScale) so a clip costs a few percent, not the 30 % cap.</summary>
        private static float SoftenedImpulse(Collision collision)
        {
            float imp = collision.impulse.magnitude;
            var gate = collision.collider != null ? collision.collider.GetComponentInParent<FragileCargo.FieldBuilding.SlapstickDevice>() : null;
            return gate != null ? CrashRules.Soften(imp, gate.CrashImpulseScale) : imp;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServerStarted || collision.contactCount == 0) return;
            // The strapped crate on the trailer feels a hard bus crash too (not only boxes knocked about on the deck): the visible integrity bar drops from a real bump.
            // Trailer / own-body contacts are not crashes; everything else is summed per window and applied once (ServerApplyCrash).
            Rigidbody other = collision.rigidbody;
            bool self = other != null && (other == Vehicle.Body || (Trailer != null && other.gameObject == Trailer.gameObject));
            bool pyrQuiet = _pyrAir || Time.fixedTime < _pyrQuietUntil; // a pyramid drop is charged once, by PyramidCrashRules at touchdown (capped); the same landing must not also be billed as a crash
            bool riderStep = collision.GetContact(0).thisCollider != null && collision.GetContact(0).thisCollider.name.StartsWith("StandStep"); // the riders' step kerbs stick out past the body: catching a plank edge with one is a scrape, not a crash (gorge plank crossing cost 17.9 % at 5 m/s)
            bool parapet = collision.collider != null && collision.collider.GetComponentInParent<FragileCargo.FieldBuilding.ParapetBlock>() != null; // scraping the wall is free; only the fall costs (PyramidCrashRules)
            if (!self && !parapet && !riderStep && !pyrQuiet && ContactRules.CanDamage(collision.relativeVelocity.magnitude, collision.impulse.magnitude) && collision.impulse.magnitude > 1500f) Debug.Log("[CRASH-PAIR] " + (collision.collider != null ? collision.collider.transform.root.name + "/" + collision.collider.name : "?") + " mine=" + (collision.GetContact(0).thisCollider != null ? collision.GetContact(0).thisCollider.name : "?") + " imp=" + collision.impulse.magnitude.ToString("F0") + " relV=" + collision.relativeVelocity.magnitude.ToString("F1") + " at " + collision.GetContact(0).point.ToString("F2"));
            if (!self && !parapet && !riderStep && !pyrQuiet && ContactRules.CanDamage(collision.relativeVelocity.magnitude, collision.impulse.magnitude)) _crashWindow.Add(SoftenedImpulse(collision), Time.fixedTime, CrashTuning.Default, collision.relativeVelocity.magnitude);
            if (!HasMount(MountId.BullBar)) return;
            MountTuning t = MountConfig.Active.Tuning;
            Vector3 fwd = Vehicle.Body.rotation * Vector3.forward;
            float frontal = Vector3.Dot(collision.GetContact(0).normal, -fwd);
            float scale = MountMath.BullBarDamageScale(true, collision.relativeVelocity.magnitude, frontal, t);
            NetworkedCrate crate = CargoCrate;
            if (scale < 1f && crate != null && crate.Crate != null) crate.Crate.GrantDamageScale(scale, t.BullBarWindow);
        }

        private void Awake()
        {
            _mounts.OnChange += OnMountsChanged;
            _winchOn.OnChange += OnWinchChanged;
            _winchAnchor.OnChange += OnWinchAnchorChanged;
            _mountState = gameObject.AddComponent<VehicleMounts>(); // plain state for art/lights (Game does not reference FishNet)
            Vehicle = GetComponent<RaycastVehicle>();
            PlayerGhost.RegisterRig(GetComponent<Rigidbody>());
            Vehicle.WadeTuning = MountConfig.Active.Tuning;
            Vehicle.WadeLimit = MountMath.WadeLimit(false, Vehicle.WadeTuning);
            if (GetComponent<WinchUse>() == null) gameObject.AddComponent<WinchUse>();
            _inputSource = GetComponent<IVehicleInputSource>();
        }

        public override void OnStartNetwork()
        {
            float levelWater = FragileCargo.Core.Level.LevelContext.Current.WaterY; Vehicle.WaterY = float.IsNegativeInfinity(levelWater) ? -1000f : levelWater; // a level without water: dips are not water
            // Rigidbody prediction needs the pre-physics tick (replicate) and the post-physics tick (reconcile creation).
            SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);
            Vehicle.AutoStep = false;
            IsSimulating = true;
        }

        [Header("Cargo rig (server spawns these behind the car)")]
        [SerializeField] private NetworkObject _trailerPrefab;
        [SerializeField] private NetworkObject _cratePrefab;

        [Header("Falling out of the world")]
        [SerializeField] private RespawnConfig _respawn;

        private NetworkObject _trailer, _crate;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        /// <summary>Times the host has recovered a rig on this machine (smoke report).</summary>
        public static int RespawnCount { get; private set; }

        /// <summary>Recoveries by <see cref="RecoveryReason"/> (index = reason) on this machine (smoke report).</summary>
        public static readonly int[] RecoveryCounts = new int[6];

        private Vector3 _lastRecoverPos = new Vector3(1e6f, 0f, 0f);
        private int _sameRecoverCount;
        private int _safeIndex = -1;          // last safe grounded track point (server)
        private float _safeY = float.NaN;
        private float _watchTimer;
        private StuckDetector _stuck;

        /// <summary>Server-side registry of live cars, so the run director can put every rig back at the start for a new run.</summary>
        public static readonly System.Collections.Generic.List<NetworkedVehicle> All = new System.Collections.Generic.List<NetworkedVehicle>();

        public NetworkedCrate CargoCrate => _crate != null ? _crate.GetComponent<NetworkedCrate>() : null;

        public NetworkedTrailer Trailer => _trailer != null ? _trailer.GetComponent<NetworkedTrailer>() : null;

        public override void OnStartServer()
        {
            if (Rig == null) Rig = this;
            if (!All.Contains(this)) All.Add(this);
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            ServerSpawnRig();
            ServerDevMounts();
        }

        /// <summary>Dev/test: <c>-mounts all</c> (or a number = the bit mask) fits mounts at session start so look tours and smoke runs show them.</summary>
        private void ServerDevMounts()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-mounts");
            if (i < 0 || i + 1 >= args.Length) return;
            int mask = args[i + 1] == "all" ? MountMask.All : int.TryParse(args[i + 1], out int m) ? m : 0;
            for (int b = 0; b < MountMask.Count; b++) if ((mask & (1 << b)) != 0) ServerInstallMount((MountId)b);
            if (Array.IndexOf(args, "-winchtest") >= 0) StartCoroutine(DevWinchTest());
        }

        /// <summary>Dev stills only (<c>-winchtest</c>): hooks the winch to the nearest tree in any direction after the rig settles.</summary>
        private System.Collections.IEnumerator DevWinchTest()
        {
            yield return new WaitForSeconds(0.4f);
            ServerInstallMount(MountId.Winch);
            for (float cone = 70f; cone <= 180f; cone += 55f) if (ServerStartWinch(cone)) { Debug.Log("[WINCH] test hook at " + _winchAnchor.Value + " cone " + cone); yield break; }
            Debug.Log("[WINCH] test: no tree in range (" + WinchCandidates.Count + " candidates); hooking a point 14 m ahead");
            _winchAnchor.Value = WinchFairlead + Vehicle.Body.rotation * Vector3.forward * 14f + Vector3.up * 0.2f;
            _winchOn.Value = true;
        }

        /// <summary>Host only: spawns a fresh trailer and crate hitched behind the car where it stands now.</summary>
        private void ServerSpawnRig()
        {
            if (_trailerPrefab == null) return;
            var template = _trailerPrefab.GetComponent<NetworkedTrailer>();
            // The rigidbody's pose, not the transform's: after a teleport the transform only catches up at the next physics step, and a trailer spawned
            // from the stale transform would be joined to the car across the whole map (which flung the car).
            Rigidbody body = Vehicle.Body;
            Quaternion rotation = body.rotation;
            Vector3 trailerPosition = body.position + rotation * template.Hitch.AnchorOnTow - rotation * template.Hitch.AnchorOnTrailer;
            _trailer = Instantiate(_trailerPrefab, trailerPosition, rotation);
            ServerManager.Spawn(_trailer);
            _trailer.GetComponent<NetworkedTrailer>().ServerSetTowing(NetworkObject);

            if (_cratePrefab != null)
            {
                Vector3 cratePosition = trailerPosition + rotation * template.CrateMount;
                _crate = Instantiate(_cratePrefab, cratePosition, rotation);
                ServerManager.Spawn(_crate);
                _crate.GetComponent<NetworkedCrate>().ServerSetCar(NetworkObject);
                _crate.GetComponent<NetworkedCrate>().Crate.GrantImmunity(Mathf.Max(_respawn != null ? _respawn.ImmunitySeconds : 0f, 5f)); // the fresh rig settles on its springs: no damage for the first seconds
            }
        }

        public override void OnStopServer()
        {
            All.Remove(this);
            // The rig lives and dies with its car (a disconnecting driver must not leave a trailer joined to a destroyed body).
            if (_crate != null && _crate.IsSpawned) ServerManager.Despawn(_crate);
            if (_trailer != null && _trailer.IsSpawned) ServerManager.Despawn(_trailer);
        }

        /// <summary>The bus as this peer sees it (set on server and client starts; <see cref="All"/> is server-only).</summary>
        public static NetworkedVehicle Rig { get; private set; }

        private bool _gotFirstState;
        private Transform _lateGraphics;

        public override void OnStartClient()
        {
            Rig = this;
            // A late joiner spawns the body at the prefab origin until the host's first state lands (a ~1 km, 180 degree pop for one frame): keep it unseen and unscored until then.
            if (IsServerStarted) _gotFirstState = true;
            else if (!IsOwner) { _lateGraphics = transform.Find("Graphics"); if (_lateGraphics != null) _lateGraphics.gameObject.SetActive(false); }
            ApplyMounts(Mounts, false);
            if (IsOwner)
            {
                LocalOwnerStarted?.Invoke(this);
                NetworkEvents.RaiseLocalVehicleStarted(new LocalVehicle
                {
                    Root = transform,
                    Graphics = transform.Find("Graphics"),
                    Vehicle = Vehicle,
                    Stats = Stats,
                    RequestPlank = GetComponent<PlankPlacer>() is PlankPlacer placer ? (System.Action)placer.RequestAhead : null,
                });
            }
            else if (_inputSource is Behaviour b)
            {
                b.enabled = false; // remote cars must not read this machine's keyboard
            }
        }

        private readonly CrashWindow _crashWindow = new CrashWindow();
        private readonly PyramidLandingGate _landingGate = new PyramidLandingGate();
        private bool _pyrAir;
        private float _pyrQuietUntil = -1f;
        private float _pyrTopY, _pyrMaxDown;

        /// <summary>Host only: a rig leaving a pyramid terrace edge and touching down on the one below pays the crate a capped, speed-scaled price (PyramidCrashRules) and everyone sees dust and a jolt.</summary>
        private void ServerWatchPyramidLanding()
        {
            VehicleTelemetry tel = Vehicle.Telemetry;
            Vector3 p = tel.Position;
            if (Mathf.Abs(p.x - PyramidLayout.Center.x) > PyramidLayout.OuterR + 30f || Mathf.Abs(p.z - PyramidLayout.Center.y) > PyramidLayout.OuterR + 30f) { _pyrAir = false; return; }
            Vector3 v = Vehicle.Body.linearVelocity;
            if (tel.GroundedWheels < 2)
            {
                if (!_pyrAir) { _pyrAir = true; _pyrTopY = p.y; _pyrMaxDown = 0f; }
                _pyrTopY = Mathf.Max(_pyrTopY, p.y);
                _pyrMaxDown = Mathf.Max(_pyrMaxDown, -v.y);
                return;
            }

            if (!_pyrAir) return;
            _pyrAir = false;
            PyramidCrashTuning t = PyramidCrashTuning.Default;
            if (_pyrTopY - p.y >= t.MinDropHeight) _pyrQuietUntil = Time.fixedTime + 1.2f; // touchdown bounce / trailer slap
            float loss = _landingGate.Land(Time.fixedTime, _pyrTopY - p.y, _pyrMaxDown, new Vector2(v.x, v.z).magnitude, t);
            if (loss <= 0f) return;
            NetworkedCrate hurt = CargoCrate;
            if (hurt != null && hurt.Crate != null) hurt.Crate.ApplyCrashLoss(loss, loss * 40f);
            Debug.Log(string.Format("[PYRAMID] landing drop={0:F1} m vy={1:F1} loss={2:F1}", _pyrTopY - p.y, _pyrMaxDown, loss));
            ObserversPyramidLanding(Mathf.Clamp01(loss / t.MaxLossPerLanding), p);
        }

        [ObserversRpc]
        private void ObserversPyramidLanding(float strength, Vector3 at)
        {
            FragileCargo.FieldBuilding.ParapetField.LandingDust(at, strength);
            if (IsOwner) PyramidEvents.LocalLanding.Raise(strength);
        }

        private void ServerApplyCrash()
        {
            if (!_crashWindow.TryClose(Time.fixedTime, CrashTuning.Default, out float imp, out float crashSpeed)) return;
            NetworkedCrate hurt = CargoCrate;
            if (hurt == null || hurt.Crate == null) return;
            float loss = CrashRules.IntegrityLoss(imp, crashSpeed, CrashTuning.Default);
            float dealt = hurt.Crate.ApplyCrashLoss(loss, imp);
            Debug.Log(string.Format("[CRASH] impulse={0:F0} loss={1:F1} dealt={2:F1} integrity={3:F1}", imp, loss, dealt, hurt.Crate.Integrity));
        }

        protected override void TimeManager_OnTick()
        {
            if (IsServerStarted) { ServerApplyCrash(); ServerWatchPyramidLanding(); }
            if (IsServerStarted && _pushCrew.Value != 0 && Time.time > _pushExpires) { _pushCrew.Value = 0; _pushForce.Value = Vector3.zero; }
            PerformReplicate(BuildInput());
        }

        protected override void TimeManager_OnPostTick()
        {
            if (IsServerStarted && _respawn != null) ServerWatch();
            CreateReconcile();
        }

        /// <summary>
        /// Host only, every tick: remembers the last safe grounded spot on the track and recovers a rig that fell (relative to that spot / the terrain, not an
        /// absolute height: the route is 0..90 m up), wandered far off the track, is flipped, or has not moved while the driver held the throttle.
        /// </summary>
        private void ServerWatch()
        {
            FragileCargo.Core.Level.ILevel level = FragileCargo.Core.Level.LevelContext.Current;
            float dt = (float)TimeManager.TickDelta;
            Vector3 p = Vehicle.Body.position;
            VehicleTelemetry tel = Vehicle.Telemetry;
            if (RecoveryRules.HasFallen(p, _respawn.KillHeight, float.NaN, float.NaN)) { ServerRecover(RecoveryReason.Fell); return; }

            // The pyramid footprint is the legit descent (railings removed: drop off any edge, five terraces in a row is fine): the fall baseline follows the rig down every tick.
            if (_safeIndex >= 0) _safeY = PyramidRecoveryRules.SafeY(p, _safeY);
            _watchTimer += dt;
            if (_watchTimer >= 0.25f)
            {
                _watchTimer = 0f;
                if (RecoveryRules.IsSafeSpot(p, tel.UpDot, tel.GroundedWheels, out int index))
                {
                    _safeIndex = index;
                    _safeY = p.y;
                }

                if (RecoveryRules.HasFallen(p, _respawn.KillHeight, _safeIndex >= 0 ? _safeY : float.NaN, level.HeightAt(p.x, p.z)))
                {
                    ServerRecover(RecoveryReason.Fell);
                    return;
                }

                if (!level.InWaterZone(p) && !PyramidRecoveryRules.InDescent(p) && !level.NearestTrack(new Vector2(p.x, p.z), p.y, RecoveryTuning.OffTrackMetres, out _, out _))
                {
                    ServerRecover(RecoveryReason.OffTrack);
                    return;
                }
            }

            ServerBogTick(dt, p);
            // waiting at a solo-fallback gate (or the few seconds while it lifts) is not being stuck: keep the watch cleared the whole time, never just at the moment it would fire
            if (Time.time < FragileCargo.FieldBuilding.SlapstickWorld.StuckHoldUntil) { _stuck.Reset(); return; }
            RecoveryReason stuck = _stuck.Step(dt, tel.UpDot, InputQuantizer.Dequantize(_heldInput).Throttle, p);
            if (stuck != RecoveryReason.None) ServerRecover(stuck);
        }

        /// <summary>
        /// Host only: puts the whole rig back on the track at the last safe point (the spawn pose before any), stopped, charging the crate a flat penalty.
        /// Clients see it as one large reconcile correction (the host is the truth), which is why this lives on the host and nothing is predicted about it.
        /// </summary>
        private void ServerRecover(RecoveryReason reason, CheckpointPose? overridePose = null, bool free = false)
        {
            FragileCargo.Core.Level.ILevel level = FragileCargo.Core.Level.LevelContext.Current;
            RespawnCount++;
            RecoveryCounts[(int)reason]++;
            _stuck.Reset();
            Quaternion rotation;
            Vector3 position;
            bool toTrack = _safeIndex >= 0;
            float poseArc = toTrack ? level.TrackArc[_safeIndex] : 0f;
            // The last invisible checkpoint reached is where recovery puts the rig (the safe-spot watch above still decides WHEN to recover).
            CheckpointPose checkpoint = default;
            bool inZone = false;
            ChallengeZone zone = default;
            float carArc = 0f;
            // A car in (or just beside) a challenge / bridge zone goes back to before it, so it has to redo it (jumping a gap must not skip it).
            if (!overridePose.HasValue && RecoveryRules.TryArcOf(Vehicle.Body.position, out carArc)) inZone = RecoveryRules.PoseBeforeZone(carArc, out zone, out checkpoint);
            // Stuck / flipped / fallen on a lower pyramid terrace: put the rig on THAT terrace's road, not back at a checkpoint terraces above (the footprint is the descent).
            Vector3 bodyPos = Vehicle.Body.position;
            int descentIdx = -1;
            bool descent = !overridePose.HasValue && PyramidRecoveryRules.InDescent(bodyPos) && level.NearestTrack(new Vector2(bodyPos.x, bodyPos.z), bodyPos.y, 40f, out _, out descentIdx);
            if (descent)
            {
                RecoveryRules.RecoverPose(descentIdx + 2, out position, out rotation);
                toTrack = true;
                _safeIndex = descentIdx;
                _safeY = position.y;
                poseArc = level.TrackArc[descentIdx];
            }
            else if (inZone || overridePose.HasValue || CheckpointTracker.TryGetLastPose(out checkpoint))
            {
                if (overridePose.HasValue) checkpoint = overridePose.Value;
                position = checkpoint.Position;
                rotation = checkpoint.Rotation;
                toTrack = true;
                poseArc = checkpoint.Arc;
                // The fall watch measures against the last safe spot: re-seat it on the pose we put the rig at (an earlier, lower checkpoint must not look like a fall).
                if (level.NearestTrack(new Vector2(position.x, position.z), position.y, 20f, out _, out int poseIndex)) _safeIndex = poseIndex;
                _safeY = position.y;
            }
            else if (!overridePose.HasValue && FragileCargo.Core.Level.RiverRide.InRiverZone(bodyPos))
            {
                // On the river ride with no checkpoint reached: Backspace puts the rig back on the harbour quay, facing the raft, so the crossing can be tried again (never back to the level start).
                float qx = FragileCargo.Core.Level.RiverRide.RaftMoorX, qz = FragileCargo.Core.Level.AmazonLayout.HarborDockZ + 24f, qy = bodyPos.y + 2f;
                if (Physics.Raycast(new Vector3(qx, 40f, qz), Vector3.down, out RaycastHit qh, 80f, ~0, QueryTriggerInteraction.Ignore)) qy = qh.point.y + 1.2f;
                position = new Vector3(qx, qy, qz);
                rotation = Quaternion.Euler(0f, 180f, 0f);
                toTrack = false;
            }
            else if (toTrack) RecoveryRules.RecoverPose(_safeIndex, out position, out rotation);
            else
            {
                rotation = _spawnRotation;
                position = _spawnPosition + Vector3.up * _respawn.Lift;
            }

            // Recovered to the same pose again and again (a wedge the pose itself leads back into): hop the pose forward along the track so the run cannot loop forever.
            if (reason == RecoveryReason.Stuck && toTrack)
            {
                _sameRecoverCount = (position - _lastRecoverPos).sqrMagnitude < 9f ? _sameRecoverCount + 1 : 0;
                _lastRecoverPos = position;
                if (_sameRecoverCount >= 2)
                {
                    int idx = _safeIndex >= 0 ? _safeIndex : 0;
                    while (idx < level.Track.Length - 1 && (level.TrackArc[idx] < poseArc + 12f * _sameRecoverCount || CheckpointRules.IsObstructed(level, level.TrackArc[Mathf.Max(idx - RecoveryTuning.RecoverBackPoints, 0)]))) idx++;
                    RecoveryRules.RecoverPose(idx + RecoveryTuning.RecoverBackPoints, out position, out rotation);
                    _safeIndex = idx;
                    _safeY = position.y;
                    poseArc = level.TrackArc[idx];
                    Debug.Log("[RECOVER] same pose " + _sameRecoverCount + " times: skipping ahead to arc " + poseArc.ToString("F0"));
                }
            }

            float penalty = free ? 0f : reason == RecoveryReason.Fell ? _respawn.CratePenalty : reason == RecoveryReason.Manual ? _respawn.UnstickPenalty : _respawn.AutoRecoveryPenalty;
            NetworkEvents.RaiseServerRecovered(reason == RecoveryReason.Fell);
            Debug.Log(string.Format("[RECOVER] {0} at {1} -> {2} (checkpoint={3}, safeIndex={4}, penalty {5})", reason, Vehicle.Body.position, position, CheckpointTracker.Instance != null ? CheckpointTracker.Instance.Reached : -2, _safeIndex, penalty));
            if (inZone)
            {
                Debug.Log(string.Format("[RECOVER] {0} zone={1} pose=arc {2:F0} (before zone start {3:F0}) car arc {4:F0}", reason, zone.Name, poseArc, zone.Start, carArc));
                ZoneRecoveredRpc(zone.Bridge);
                if (RecoveryRules.IsGorgeZone(zone)) BuildAgent.ServerResetGorge(true); // redo the gorge from its initial state: intact bridge back, player-built crossings there cleared
            }

            Vector3 from = Vehicle.Body.position;
            NetworkedTrailer trailer = Trailer;
            // Packages resting on the deck ride through the warp (re-seated below); a crate penalty, not a lost count, is the price of a mishap.
            if (PickupManager.Instance != null) PickupManager.Instance.ServerBeginWarp(trailer);
            Place(Vehicle, position, rotation);

            if (trailer != null)
            {
                Vector3 trailerPosition = position + rotation * (trailer.Hitch.AnchorOnTow - trailer.Hitch.AnchorOnTrailer);
                Place(trailer.Vehicle, trailerPosition, rotation);
                Physics.SyncTransforms(); // car and trailer are settled in the physics scene before the crate is seated on its mount
                if (_crate != null)
                {
                    var crate = _crate.GetComponent<NetworkedCrate>().Crate;
                    Vector3 cratePosition = trailerPosition + rotation * trailer.CrateMount;
                    crate.Body.position = cratePosition;
                    crate.Body.rotation = rotation;
                    crate.Body.linearVelocity = Vector3.zero;
                    crate.Body.angularVelocity = Vector3.zero;
                    crate.RestoreLoad(default, Vector3.zero);
                    crate.ApplyFlatDamage(penalty);
                    crate.GrantImmunity(_respawn.ImmunitySeconds);
                    Physics.SyncTransforms();
                    // Same frame: everything starts at rest, so nothing hits anything at speed on the first step (the crate used to fall off at ~8 m/s relative speed).
                    Vehicle.Body.linearVelocity = Vector3.zero; Vehicle.Body.angularVelocity = Vector3.zero;
                    trailer.Vehicle.Body.linearVelocity = Vector3.zero; trailer.Vehicle.Body.angularVelocity = Vector3.zero;
                    crate.Body.linearVelocity = Vector3.zero; crate.Body.angularVelocity = Vector3.zero;
                }
            }

            if (PickupManager.Instance != null) PickupManager.Instance.ServerEndWarp(trailer);

            // A recovery at the harbour starts the crossing over, so the barge must be there to start it with (a recovery up the route leaves it alone).
            // A barge that has cast off, drifted or docked is always put back too: otherwise a Backspace mid-river leaves the only boat adrift and the retry soft-locks.
            bool atHarbour = !toTrack || poseArc > level.TrackLength - 80f;
            for (int i = 0; i < NetworkedBarge.All.Count; i++)
            {
                NetworkedBarge barge = NetworkedBarge.All[i];
                if (atHarbour || (barge != null && barge.Barge != null && (!barge.Barge.Moored || barge.Barge.Docked))) barge.ServerReturnToMooring();
            }

            Physics.SyncTransforms();
            if (reason == RecoveryReason.Manual) UnstickService.MoveBystanders(this, from);
            RecoveredRpc((byte)reason, penalty);
        }

        private float _unstickReadyAt;

        /// <summary>Host only, smoke tooling (<c>-cpwarp</c>): puts the rig at a checkpoint pose as a manual recovery.</summary>
        internal void ServerWarpTo(CheckpointPose pose) => ServerRecover(RecoveryReason.Manual, pose);

        /// <summary>Host only, smoke tooling (<c>-flipat ARC</c>): recovers as if the car had flipped right where it stands.</summary>
        internal void ServerDebugFlipRecover() => ServerRecover(RecoveryReason.Flipped);

        /// <summary>Host only, dev playtest warp: like <see cref="ServerWarpTo"/> (velocities zeroed in the same frame, crate re-seated, bystanders moved) but with no crate penalty.</summary>
        /// <summary>Test hook only (<c>-looptest</c>): warp car + trailer to a world point.</summary>
        internal void DevWarpTo(Vector3 position, float yaw) => ServerDebugWarpTo(new CheckpointPose(position, Quaternion.Euler(0f, yaw, 0f), 0f, true));

        internal void DevWarpUpsideDown(Vector3 position, float yaw) => ServerDebugWarpTo(new CheckpointPose(position, Quaternion.Euler(0f, yaw, 180f), 0f, true));

        internal void DevRecover() => ServerRecover(RecoveryReason.Manual);

        internal void ServerDebugWarpTo(CheckpointPose pose) => ServerRecover(RecoveryReason.Manual, pose, true);

        /// <summary>Host only: sets the car upright in place (the Backspace tap). The next reconcile snaps the owner's prediction to it.</summary>
        public void ServerRightNow()
        {
            if (!IsServerStarted || Vehicle == null) return;
            Vehicle.RightNow(true);
            Physics.SyncTransforms();
        }

        /// <summary>Host only: the driver's unstick. Puts car + trailer + crate back at the last checkpoint (small crate penalty, crate immunity); refused during the cooldown.</summary>
        public bool ServerUnstick(out float secondsLeft)
        {
            secondsLeft = Mathf.Max(0f, _unstickReadyAt - Time.time);
            if (!IsServerStarted || _respawn == null || secondsLeft > 0f) return false;
            _unstickReadyAt = Time.time + _respawn.UnstickCooldownSeconds;
            ServerRecover(RecoveryReason.Manual);
            return true;
        }

        [ObserversRpc]
        private void ZoneRecoveredRpc(bool bridge) => HudEvents.Toast.Raise(new HudToast(bridge ? "Back to before the bridge" : "Back to before the challenge", ToastTone.Info));

        [ObserversRpc]
        private void RecoveredRpc(byte reason, float penalty) => RecoveryEvents.Recovered.Raise(new RecoveryInfo((RecoveryReason)reason, penalty));

        /// <summary>
        /// Host only: a fresh run. The old trailer and crate are removed first, and only once they are really gone (so their hitch joint can no longer yank
        /// the car) is the car put back at the start with a brand-new trailer and crate spawned exactly as at session start. Teleporting the old rig
        /// across the map instead flung it skyward in the networked scene.
        /// </summary>
        public void ServerRestartRig()
        {
            if (!IsServerStarted || _respawn == null) return;
            ServerClearMounts();
            StartCoroutine(RestartRoutine());
        }

        private System.Collections.IEnumerator RestartRoutine()
        {
            if (_crate != null && _crate.IsSpawned) ServerManager.Despawn(_crate);
            if (_trailer != null && _trailer.IsSpawned) ServerManager.Despawn(_trailer);
            for (int frame = 0; frame < 120 && (_crate != null || _trailer != null); frame++) yield return null;

            _safeIndex = -1;
            _safeY = float.NaN;
            _stuck.Reset();
            Place(Vehicle, _spawnPosition, _spawnRotation); // exactly the session-start pose: no lift, the fresh rig has nothing to settle from
            Physics.SyncTransforms();
            ServerSpawnRig();
            if (_crate != null) _crate.GetComponent<NetworkedCrate>().Crate.GrantImmunity(_respawn.ImmunitySeconds);
            Physics.SyncTransforms();
            // Players left on foot at the harbour walk out of the results screen into the start camp, beside their car (the drivers went with it).
            for (int i = 0; i < NetworkedPlayer.ServerAll.Count; i++)
            {
                NetworkedPlayer player = NetworkedPlayer.ServerAll[i];
                if (player != null && player.ServerCar == this && !player.ServerDriving) player.ServerPlaceBesideCar();
            }
        }

        private static void Place(RaycastVehicle vehicle, Vector3 position, Quaternion rotation)
        {
            Rigidbody body = vehicle.Body;
            // Move the transform as well as the body: setting only Rigidbody.position leaves the wheel mounts (children) at the old place until the next
            // physics step, so the first suspension raycasts fired from wherever the car used to be (an 80 m teleport spun and launched it).
            body.transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            vehicle.ResetHiddenState(); // steer angle and spring history must not survive a teleport
            Physics.SyncTransforms();
        }

        private ReplicateData BuildInput()
        {
            // Only the controller builds real input: the owning client, or the server for an unowned object.
            if (!IsOwner || _inputSource == null) return default;
            VehicleInput raw = _inputSource.Sample(Vehicle.Telemetry.ForwardSpeed, (float)TimeManager.TickDelta);
            return new ReplicateData(InputQuantizer.Quantize(raw));
        }

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // When no real input exists for this tick (dropped packet, or predicting ahead) keep driving with the last real one:
            // a car's momentum makes holding input the least-wrong guess.
            if (state.ContainsCreated()) _heldInput = rd.Input;

            Vehicle.SetInput(InputQuantizer.Dequantize(_heldInput));
            Vehicle.Push = CurrentPush();
            Vehicle.Step((float)TimeManager.TickDelta);
            ApplyWinch();
            BuildAgent.ApplyTow(Vehicle.Body); // tow lines: replicated rope state, force inside the predicted step like the winch
        }

        public override void CreateReconcile()
        {
            Rigidbody body = Vehicle.Body;
            var rd = new ReconcileData
            {
                Body = body.GetState(),
                SteerAngle = Vehicle.SteerAngle,
                PreviousLength0 = Vehicle.GetPreviousSpringLength(0),
                PreviousLength1 = Vehicle.GetPreviousSpringLength(1),
                PreviousLength2 = Vehicle.GetPreviousSpringLength(2),
                PreviousLength3 = Vehicle.GetPreviousSpringLength(3),
                HeldInput = _heldInput,
                FlippedMs = ToMs(Vehicle.FlippedTime),
                StuckMs = ToMs(Vehicle.StuckTime),
                CooldownMs = ToMs(Vehicle.UnstickCooldown),
            };

            if (IsClientStarted && !IsServerStarted && _gotFirstState)
            {
                uint slot = TimeManager.LocalTick % HistorySize;
                _historyTick[slot] = TimeManager.LocalTick;
                _historyPosition[slot] = body.position;
                _historyReady = true;
            }

            PerformReconcile(rd);
        }

        // Diagnostic: error against the client's recorded position at a neighbouring tick (NaN if not recorded).
        private float ErrorAtTick(uint tick, Vector3 serverPosition)
        {
            uint slot = tick % HistorySize;
            return tick != 0 && _historyTick[slot] == tick ? Vector3.Distance(_historyPosition[slot], serverPosition) : float.NaN;
        }

        [Reconcile]
        private void PerformReconcile(ReconcileData rd, Channel channel = Channel.Unreliable)
        {
            // Measure how wrong our prediction was before overwriting it (owner client only; the server never disagrees with itself).
            if (!_gotFirstState)
            {
                _gotFirstState = true; // first host state for a late observer: a snap from the spawn origin, not a prediction error
                if (_lateGraphics != null) _lateGraphics.gameObject.SetActive(true);
            }
            else if (_historyReady && IsClientStarted && !IsServerStarted)
            {
                uint tick = PredictionManager.GetReconcileStateTick(true);
                uint slot = tick % HistorySize;
                if (tick != 0 && _historyTick[slot] == tick)
                {
                    float error = Vector3.Distance(_historyPosition[slot], rd.Body.Position);
                    // The reconcile's tick label can slip by one against our local-tick history (observed: a run of reconciles whose error is
                    // exactly one tick of travel at tick N but 0.000 at N+/-1). That is a measurement alignment slip, not a desync, so score
                    // such a reconcile against the neighbouring tick that matches and count the slip separately.
                    if (error > SlipCheckMetres)
                    {
                        float neighbour = Mathf.Min(ErrorAtTick(tick - 1, rd.Body.Position), ErrorAtTick(tick + 1, rd.Body.Position));
                        if (neighbour <= SlipCheckMetres)
                        {
                            Stats.RecordSlip();
                            error = neighbour;
                        }
                    }

                    Stats.Record(error, Time.time);
                    // Diagnostics for the Phase 0 desync investigation: log the first few big corrections with their context.
                    if (error > 0.25f && _largeLogged < 30)
                    {
                        _largeLogged++;
                        Debug.Log(string.Format("[NETDIAG] correction {0:F3}m tick={1} speed={2:F1} rtt={3}ms errIfTickMinus1={4:F3} errIfTickPlus1={9:F3} server-speed={5:F1} dPos=({6:F2},{7:F2},{8:F2})",
                            error, tick, Vehicle.Body.linearVelocity.magnitude, TimeManager.RoundTripTime, ErrorAtTick(tick - 1, rd.Body.Position),
                            rd.Body.Velocity.magnitude,
                            rd.Body.Position.x - _historyPosition[slot].x, rd.Body.Position.y - _historyPosition[slot].y, rd.Body.Position.z - _historyPosition[slot].z, ErrorAtTick(tick + 1, rd.Body.Position)));
                    }
                }
                else Stats.RecordUnmatched();
            }

            Vehicle.Body.SetState(rd.Body);
            // The wheel mounts hang off the transform; without this they stay where the body used to be until the next step, so a big correction (a restart teleport)
            // fires the replayed suspension raycasts from the wrong place.
            Vehicle.Body.transform.SetPositionAndRotation(rd.Body.Position, rd.Body.Rotation);
            Vehicle.SteerAngle = rd.SteerAngle;
            Vehicle.SetPreviousSpringLength(0, rd.PreviousLength0);
            Vehicle.SetPreviousSpringLength(1, rd.PreviousLength1);
            Vehicle.SetPreviousSpringLength(2, rd.PreviousLength2);
            Vehicle.SetPreviousSpringLength(3, rd.PreviousLength3);
            _heldInput = rd.HeldInput;
            // Assist timers: without these a replay starts every reconcile with the client's own (drifting) timers, so the auto-right / hop could fire on
            // different ticks on host and client. Quantised to 1 ms in the reconcile payload (error < one tick; the server keeps its exact value, so it never accumulates).
            Vehicle.FlippedTime = rd.FlippedMs * 0.001f;
            Vehicle.StuckTime = rd.StuckMs * 0.001f;
            Vehicle.UnstickCooldown = rd.CooldownMs * 0.001f;
        }

        private static ushort ToMs(float seconds) => (ushort)Mathf.Clamp(Mathf.RoundToInt(seconds * 1000f), 0, ushort.MaxValue);
    }
}
