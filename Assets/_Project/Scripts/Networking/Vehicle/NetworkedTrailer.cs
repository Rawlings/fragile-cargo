using FishNet.Component.Prediction;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using FishNet.Utility.Template;
using FragileCargo.CargoSystem;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Server-spawned trailer, predicted by every client in lock-step with the car it is hitched to. It has no input: every
    /// tick it just steps its (passive) wheels, FishNet's physics step moves it through the hitch joint, and the server's state
    /// is reconciled like the car's. The joint is created locally on every machine once the towing car is known (a SyncVar).
    /// </summary>
    [RequireComponent(typeof(RaycastVehicle))]
    public sealed class NetworkedTrailer : TickNetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
        }

        public struct ReplicateData : IReplicateData
        {
            private uint _tick;
            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        public struct ReconcileData : IReconcileData
        {
            public RigidbodyState Body;
            public float PreviousLength0;
            public float PreviousLength1;
            public float PreviousLength2;
            public float PreviousLength3;
            private uint _tick;
            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        [SerializeField] private HitchConfig _hitch;
        [Tooltip("Where the crate is placed in the trailer's local space when the rig spawns.")]
        [SerializeField] private Vector3 _crateMount = new Vector3(0f, 0.905f, 1.4f);

        private readonly SyncVar<NetworkObject> _towing = new SyncVar<NetworkObject>();
        private readonly ReconcileHistory _history = new ReconcileHistory();
        private ConfigurableJoint _joint;

        /// <summary>Every trailer alive on this machine (clients do not know the server-side link from the car), used by the package deck checks.</summary>
        public static readonly System.Collections.Generic.List<NetworkedTrailer> All = new System.Collections.Generic.List<NetworkedTrailer>();

        public RaycastVehicle Vehicle { get; private set; }
        public HitchConfig Hitch => _hitch;
        public Vector3 CrateMount => _crateMount;
        public bool IsHitched => _joint != null;

        /// <summary>The free part of the deck for loading packages: centre (child 'LoadDeck', local origin on the deck surface) and footprint (x = width, y = length of the area along the trailer's z), behind the crate mount.</summary>
        public Transform LoadDeck { get; private set; }
        public static readonly Vector2 LoadDeckSize = new Vector2(2.0f, 4.0f);
        private const float DeckSurfaceY = 0.21f, LoadDeckCentreZ = 0f;

        /// <summary>Trailer position error vs the server in metres, and orientation error in degrees (client side only).</summary>
        public ReconcileStats PositionStats { get; } = new ReconcileStats();
        public ReconcileStats AngleStats { get; } = new ReconcileStats();

        private void Awake()
        {
            Vehicle = GetComponent<RaycastVehicle>();
            PlayerGhost.RegisterRig(GetComponent<Rigidbody>());
            if (!All.Contains(this)) All.Add(this);
            LoadDeck = transform.Find("LoadDeck");
            if (LoadDeck == null)
            {
                LoadDeck = new GameObject("LoadDeck").transform;
                LoadDeck.SetParent(transform, false);
                LoadDeck.localPosition = new Vector3(0f, DeckSurfaceY, LoadDeckCentreZ);
            }

            _towing.OnChange += OnTowingChanged;
        }

        private void OnDestroy() => All.Remove(this);

        public override void OnStartNetwork()
        {
            SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);
            Vehicle.AutoStep = false;
        }

        // Live tuning (dev only): re-apply the hitch config to the existing joint when a config asset changes.
        private void OnEnable() => Core.ConfigEvents.Changed += OnConfigChanged;
        private void OnDisable() => Core.ConfigEvents.Changed -= OnConfigChanged;
        private void OnConfigChanged() { if (_joint != null && _hitch != null) CargoSystem.Hitch.Apply(_joint, _hitch); }

        public override void OnStartServer() => TryHitch();
        private bool _gotFirstState;
        private Transform _lateGraphics;

        public override void OnStartClient()
        {
            // late joiner: the body sits at the prefab origin until the host's first state lands; keep it unseen and unscored until then
            if (!IsServerStarted) { _lateGraphics = transform.Find("Graphics"); if (_lateGraphics != null) _lateGraphics.gameObject.SetActive(false); }
            else _gotFirstState = true;
            TryHitch();
        }

        /// <summary>Server only: declares which car this trailer is hitched to. Must be called after the car is spawned.</summary>
        public void ServerSetTowing(NetworkObject car)
        {
            _towing.Value = car;
            TryHitch();
        }

        private void OnTowingChanged(NetworkObject previous, NetworkObject next, bool asServer) => TryHitch();

        private void TryHitch()
        {
            if (_joint != null || _towing.Value == null || _hitch == null) return;
            var towBody = _towing.Value.GetComponent<Rigidbody>();
            if (towBody == null) return;
            _joint = CargoSystem.Hitch.Attach(towBody, Vehicle.Body, _hitch);
        }

        protected override void TimeManager_OnTick() => PerformReplicate(default);

        protected override void TimeManager_OnPostTick() => CreateReconcile();

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            Vehicle.SetInput(default);
            Vehicle.Step((float)TimeManager.TickDelta);
        }

        public override void CreateReconcile()
        {
            Rigidbody body = Vehicle.Body;
            var rd = new ReconcileData
            {
                Body = body.GetState(),
                PreviousLength0 = Vehicle.GetPreviousSpringLength(0),
                PreviousLength1 = Vehicle.GetPreviousSpringLength(1),
                PreviousLength2 = Vehicle.GetPreviousSpringLength(2),
                PreviousLength3 = Vehicle.GetPreviousSpringLength(3),
            };

            if (IsClientStarted && !IsServerStarted && _gotFirstState) _history.Record(TimeManager.LocalTick, body.position, body.rotation);
            PerformReconcile(rd);
        }

        [Reconcile]
        private void PerformReconcile(ReconcileData rd, Channel channel = Channel.Unreliable)
        {
            if (!_gotFirstState)
            {
                _gotFirstState = true;
                if (_lateGraphics != null) _lateGraphics.gameObject.SetActive(true);
            }
            else if (IsClientStarted && !IsServerStarted)
            {
                if (_history.TryScore(PredictionManager.GetReconcileStateTick(true), rd.Body.Position, rd.Body.Rotation, out float pos, out float angle, out bool slipped))
                {
                    PositionStats.Record(pos);
                    AngleStats.Record(angle);
                    if (slipped) PositionStats.RecordSlip();
                }
                else
                {
                    PositionStats.RecordUnmatched();
                }
            }

            Vehicle.Body.SetState(rd.Body);
            // The wheel mounts hang off the transform; without this they stay where the body used to be until the next step, so a big correction (a restart teleport)
            // fires the replayed suspension raycasts from the wrong place.
            Vehicle.Body.transform.SetPositionAndRotation(rd.Body.Position, rd.Body.Rotation);
            Vehicle.SetPreviousSpringLength(0, rd.PreviousLength0);
            Vehicle.SetPreviousSpringLength(1, rd.PreviousLength1);
            Vehicle.SetPreviousSpringLength(2, rd.PreviousLength2);
            Vehicle.SetPreviousSpringLength(3, rd.PreviousLength3);
        }
    }
}
