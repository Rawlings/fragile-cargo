using System.Collections.Generic;
using FishNet.Component.Prediction;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using FishNet.Utility.Template;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// One physical package box: a server-spawned, client-predicted rigidbody like <see cref="NetworkedProp"/> (it can be shoved, rests on the trailer deck
    /// with friction and may tumble off). A player on foot can carry it: while a carrier is set the body is kinematic with its collider off and simply
    /// follows the carrier's hands on every machine. The host decides who carries it and where it is put down; everything else is physics.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NetworkedPackage : TickNetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            Settled = null;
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
            private uint _tick;
            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        /// <summary>Where the carried box sits, in the carrier's local space (in front of the chest): <see cref="PickupTuning.CarryOffset"/>.</summary>
        public static Vector3 CarryOffset => PickupTuning.CarryOffset;

        public static readonly List<NetworkedPackage> All = new List<NetworkedPackage>();

        private readonly SyncVar<byte> _index = new SyncVar<byte>();
        private readonly SyncVar<NetworkObject> _carrier = new SyncVar<NetworkObject>();
        private Rigidbody _body;
        private Collider _collider;
        private Transform _graphics;
        private bool _artBuilt;
        private bool _carried;
        private Transform _carrierTransform;
        private int _idleTicks;

        /// <summary>Package number 0..<see cref="PickupTuning.Total"/>-1; its camp is <see cref="PickupTuning.CampOf"/>.</summary>
        public int Index => _index.Value;

        public int Camp => PickupTuning.CampOf(_index.Value);

        public Rigidbody Body => _body;

        public bool IsCarried => _carrier.Value != null;

        /// <summary>The player object carrying it (null when loose).</summary>
        public NetworkObject Carrier => _carrier.Value;

        /// <summary>Host only: when it was last put down / loaded (Time.time), so it is not counted as on the deck at the very instant.</summary>
        public float ReleasedAt { get; private set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.interpolation = RigidbodyInterpolation.None;
            _collider = GetComponent<Collider>();
            _graphics = transform.Find("Graphics");
            _carrier.OnChange += OnCarrierChanged;
            _index.OnChange += OnIndexChanged;
        }

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable() => All.Remove(this);

        private void OnDestroy()
        {
            if (_graphics != null) PackageVisuals.DestroyMeshes?.Invoke(_graphics);
        }

        public override void OnStartNetwork() => SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);

        public override void OnStartClient()
        {
            ApplyCarrier();
            BuildArt();
        }

        /// <summary>Host only: names the package (before or right after spawning).</summary>
        public void ServerSetIndex(int index) => _index.Value = (byte)index;

        private void OnIndexChanged(byte previous, byte next, bool asServer) => BuildArt();

        private void BuildArt()
        {
            if (_artBuilt || _graphics == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (!IsClientStarted) return;
            _artBuilt = true;
            PackageVisuals.BuildBox?.Invoke(_graphics, Camp);
        }

        // A box resting on the deck that gets knocked (cage wall, other boxes, a crash) costs the cargo ledger integrity; a box on the ground or in a player's hands costs nothing.
        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServerStarted || IsCarried || PickupManager.Instance == null || !PickupManager.Instance.IsOnDeck(Index)) return;
            if (Time.time - ReleasedAt < PickupTuning.DeckSettleSeconds) return; // being placed on its slot is not an impact
            if (!FragileCargo.Core.Level.ContactRules.CanDamage(collision.relativeVelocity.magnitude, collision.impulse.magnitude)) return; // resting / pushed contact is not an impact
            float impulse = collision.impulse.magnitude * PickupTuning.LedgerImpulseScale;
            for (int i = 0; i < NetworkedCrate.All.Count; i++)
            {
                NetworkedCrate ledger = NetworkedCrate.All[i];
                if (ledger != null && ledger.IsSpawned && ledger.Crate != null && ledger.OwnsDeckAt(Body.position)) { ledger.Crate.ApplyImpact(impulse); return; }
            }
        }

        private void OnCarrierChanged(NetworkObject previous, NetworkObject next, bool asServer) => ApplyCarrier();

        private void ApplyCarrier()
        {
            NetworkObject carrier = _carrier.Value;
            _carrierTransform = carrier != null ? carrier.transform : null;
            bool carried = carrier != null;
            if (carried == _carried && _body.isKinematic == carried) return;
            if (_carried && !carried) _settleAt = Time.time + 0.12f;
            _carried = carried;
            if (carried)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }

            _body.isKinematic = carried;
            _collider.enabled = !carried;
            if (!carried) _body.WakeUp();
        }

        /// <summary>Raised on every machine a moment after a package is put down: world position, whether it rests on a trailer deck, and the impact strength 0..1. Presentation (dust, sound) hangs off this.</summary>
        public static event System.Action<Vector3, bool, float> Settled;

        private float _settleAt = -1f, _punchT = -1f;
        private Vector3 _graphicsScale = Vector3.one;
        private bool _scaleKnown;

        private void SettleStep()
        {
            if (_settleAt >= 0f && Time.time >= _settleAt)
            {
                _settleAt = -1f;
                bool deck = false;
                if (Physics.Raycast(_body.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 1.0f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.attachedRigidbody != null)
                    deck = hit.collider.GetComponentInParent<NetworkedTrailer>() != null;
                float strength = Mathf.Clamp01(_body.linearVelocity.magnitude / 4f + 0.45f);
                _punchT = 0f;
                Settled?.Invoke(_body.position, deck, strength);
            }

            if (_punchT >= 0f && _graphics != null)
            {
                if (!_scaleKnown) { _graphicsScale = _graphics.localScale; _scaleKnown = true; }
                _punchT += Time.deltaTime;
                if (_punchT > 0.55f) { _graphics.localScale = _graphicsScale; _punchT = -1f; }
                else
                {
                    float s = Mathf.Exp(-_punchT * 6.5f) * Mathf.Sin(_punchT * 28f); // a small squash and rebound
                    _graphics.localScale = new Vector3(_graphicsScale.x * (1f + 0.07f * s), _graphicsScale.y * (1f - 0.15f * s), _graphicsScale.z * (1f + 0.07f * s));
                }
            }
        }

        private void LateUpdate()
        {
            SettleStep();
            if (!_carried || _carrierTransform == null) return;
            Vector3 p = _carrierTransform.TransformPoint(CarryOffset);
            Quaternion r = _carrierTransform.rotation;
            transform.SetPositionAndRotation(p, r);
            _body.position = p;
            _body.rotation = r;
        }

        /// <summary>Host only: a player takes the package into its hands.</summary>
        public void ServerPickUp(NetworkObject carrier)
        {
            if (carrier == null) return;
            _carrier.Value = carrier;
            ApplyCarrier();
        }

        /// <summary>Host only: puts the package down (dropped, loaded or respawned) at a pose, moving with a velocity. Clients snap to it through the next reconcile.</summary>
        public void ServerPlace(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (_carried) _settleAt = Time.time + 0.12f;
            _carrier.Value = null;
            _carrierTransform = null;
            _carried = false;
            _body.isKinematic = false;
            _collider.enabled = true;
            transform.SetPositionAndRotation(position, rotation);
            _body.position = position;
            _body.rotation = rotation;
            _body.linearVelocity = velocity;
            _body.angularVelocity = Vector3.zero;
            _body.WakeUp();
            _idleTicks = 0;
            ReleasedAt = Time.time;
            Physics.SyncTransforms();
        }

        protected override void TimeManager_OnTick() => PerformReplicate(default);

        protected override void TimeManager_OnPostTick() => CreateReconcile();

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // Moved by physics alone.
        }

        public override void CreateReconcile()
        {
            // Network-small: a package at rest (not carried) stops sending after a short while; the server wakes it by moving it.
            if (IsServerStarted)
            {
                _idleTicks = _body.IsSleeping() || _carried ? _idleTicks + 1 : 0;
                if (_idleTicks > 25 && _idleTicks % 25 != 0) return;
            }

            PerformReconcile(new ReconcileData { Body = _body.GetState() });
        }

        [Reconcile]
        private void PerformReconcile(ReconcileData rd, Channel channel = Channel.Unreliable)
        {
            if (_carried) return; // the hands decide where it is
            _body.SetState(rd.Body);
        }
    }
}
