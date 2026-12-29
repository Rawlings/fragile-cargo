using FishNet.Component.Prediction;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using FragileCargo.CargoSystem;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// The cargo ledger (owner 2026-12-13: the trailer starts EMPTY, there is no big starter crate). It keeps the old crate's job, the integrity / damage-tick
    /// bookkeeping that the HUD, payout and run director read, but it has no collider and no art: a kinematic marker that rides the trailer's load deck.
    /// Damage comes from the packages (<see cref="NetworkedPackage"/> forwards the impacts of boxes resting on the deck).
    /// Formerly: the fragile crate as a server-spawned, client-predicted body. Physics is shared with the trailer/car (one FishNet physics step);
    /// only the server applies damage, and clients mirror integrity and damage-tick count through the reconcile so every machine
    /// raises the same sequence of <see cref="Crate.Damaged"/> events.
    /// </summary>
    [RequireComponent(typeof(Crate))]
    public sealed class NetworkedCrate : TickNetworkBehaviour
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
            public float Integrity;
            public ushort DamageTicks;
            public Vector2 SloshOffset;
            public Vector2 SloshVelocity;
            public Vector3 PreviousVelocity;
            private uint _tick;
            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        [SerializeField] private CrateConfig _config;

        private readonly ReconcileHistory _history = new ReconcileHistory();
        private readonly SyncVar<NetworkObject> _car = new SyncVar<NetworkObject>();
        private bool _announced;

        /// <summary>Reliable, change-only copy of the damage state: the unreliable reconcile can be lost (or stop flowing once the body rests), and a client must never miss a hit.</summary>
        public struct Health
        {
            public float Integrity;
            public ushort DamageTicks;
        }

        private readonly SyncVar<Health> _health = new SyncVar<Health>();

        /// <summary>Every live crate on this machine (the run director and smoke report iterate it instead of searching the scene).</summary>
        public static readonly System.Collections.Generic.List<NetworkedCrate> All = new System.Collections.Generic.List<NetworkedCrate>();

        public Crate Crate { get; private set; }
        public ReconcileStats PositionStats { get; } = new ReconcileStats();

        private void OnEnable() => All.Add(this);

        private void OnDisable() => All.Remove(this);

        private void Awake()
        {
            Crate = GetComponent<Crate>();
            if (LaunchOptions.Parse(System.Environment.GetCommandLineArgs()).NoSlosh) _config.SloshMaxOffset = 0f; // in-memory only
            Crate.Configure(_config);
            Crate.DamageEnabled = false; // until we know we are the server
            MakeLedger();
            _car.OnChange += (prev, next, asServer) => TryAnnounce();
            _health.OnChange += (prev, next, asServer) => { if (!asServer && !IsServerStarted) Crate.MirrorState(next.Integrity, next.DamageTicks); };
        }

        private NetworkedTrailer _deckTrailer;

        /// <summary>No collider, no art, kinematic: a crate-shaped record only. Safe to run again.</summary>
        private void MakeLedger()
        {
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            Crate.Body.isKinematic = true;
            Crate.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        }

        /// <summary>Speed (m/s) of the trailer the cargo rides on: the delivery rule asks for the cargo to be nearly still.</summary>
        public float CargoSpeed => _deckTrailer != null ? _deckTrailer.Vehicle.Body.linearVelocity.magnitude : 0f;

        /// <summary>The trailer closest to this crate's car (cached; a restart replaces the rig and the crate with it).</summary>
        private void FindDeck()
        {
            if (_deckTrailer != null || _car.Value == null) return;
            Vector3 at = _car.Value.transform.position;
            float best = 12f;
            var all = NetworkedTrailer.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                float d = Vector3.Distance(all[i].transform.position, at);
                if (d < best) { best = d; _deckTrailer = all[i]; }
            }
        }

        /// <summary>Is this world point over this ledger's trailer deck (so a package there is this cargo's)?</summary>
        public bool OwnsDeckAt(Vector3 world)
        {
            FindDeck();
            if (_deckTrailer == null || _deckTrailer.LoadDeck == null) return false;
            Vector3 local = _deckTrailer.LoadDeck.InverseTransformPoint(world);
            return FragileCargo.Core.Level.DeckMath.OnDeck(local, 0.4f);
        }

        private void RideDeck()
        {
            FindDeck();
            if (_deckTrailer == null || _deckTrailer.LoadDeck == null) return;
            Rigidbody body = Crate.Body;
            body.position = _deckTrailer.LoadDeck.position;
            body.rotation = _deckTrailer.LoadDeck.rotation;
        }

        /// <summary>Server only: which car this crate belongs to (so its owner's HUD can follow it).</summary>
        public void ServerSetCar(NetworkObject car) => _car.Value = car;

        public override void OnStartClient() => TryAnnounce();

        /// <summary>Called when a support player starts riding this crate's car, so their HUD announces it too.</summary>
        public void RecheckAnnounce() => TryAnnounce();

        public NetworkObject Car => _car.Value;

        private void TryAnnounce()
        {
            if (_announced || !IsClientStarted || _car.Value == null || !(_car.Value.IsOwner || NetworkedSupport.RidesLocally(_car.Value))) return;
            _announced = true;
            NetworkEvents.RaiseLocalCrateStarted(Crate);
        }

        public override void OnStartNetwork()
        {
            SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);
            Transform graphics = transform.Find("Graphics"); // art built by an older prefab's CrateArt in its own Awake: gone now, the cargo is only what the players load
            if (graphics != null) for (int i = graphics.childCount - 1; i >= 0; i--) Destroy(graphics.GetChild(i).gameObject);
            MakeLedger();
        }

        public override void OnStartServer()
        {
            Crate.DamageEnabled = true;
            _health.Value = new Health { Integrity = Crate.Integrity, DamageTicks = (ushort)Crate.DamageTicks }; // a client's first snapshot must be full health, not the 0 default (HUD read 0%)
            Crate.Damaged.Subscribe(OnServerDamaged);
            Crate.BraceSaved.Subscribe(OnBraceSaved);
        }

        public override void OnStopServer()
        {
            Crate.Damaged.Unsubscribe(OnServerDamaged);
            Crate.BraceSaved.Unsubscribe(OnBraceSaved);
        }

        private void OnBraceSaved(float saved)
        {
            Debug.Log("[BRACE] host: brace saved " + saved.ToString("F1") + " integrity");
            ObserversBraceSaved();
        }

        [ObserversRpc]
        private void ObserversBraceSaved()
        {
            CrewStats.Saved++;
            FragileCargo.Core.Events.CrewEvents.Cue.Raise(new FragileCargo.Core.Events.CrewCue(FragileCargo.Core.Events.CrewCueKind.Saved, transform.position));
        }

        /// <summary>Host only (campaign load): restores the saved crate integrity and replicates it.</summary>
        public void ServerSetIntegrity(float integrity)
        {
            if (!IsServerStarted) return;
            Crate.SetIntegrity(integrity);
            _health.Value = new Health { Integrity = Crate.Integrity, DamageTicks = (ushort)Crate.DamageTicks };
        }

        private void OnServerDamaged(CrateDamage damage) => _health.Value = new Health { Integrity = Crate.Integrity, DamageTicks = (ushort)Crate.DamageTicks };

        protected override void TimeManager_OnTick() => PerformReplicate(default);

        protected override void TimeManager_OnPostTick() => CreateReconcile();

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // No input. The only thing that happens before the physics step is the shifting load moving the centre of mass.
            RideDeck();
        }

        public override void CreateReconcile()
        {
            Rigidbody body = Crate.Body;
            var rd = new ReconcileData { Body = body.GetState(), Integrity = Crate.Integrity, DamageTicks = (ushort)Crate.DamageTicks,
                SloshOffset = Crate.Slosh.Offset, SloshVelocity = Crate.Slosh.Velocity, PreviousVelocity = Crate.PreviousVelocity };
            if (IsClientStarted && !IsServerStarted) _history.Record(TimeManager.LocalTick, body.position, body.rotation);
            PerformReconcile(rd);
        }

        [Reconcile]
        private void PerformReconcile(ReconcileData rd, Channel channel = Channel.Unreliable)
        {
            if (IsClientStarted && !IsServerStarted)
            {
                if (_history.TryScore(PredictionManager.GetReconcileStateTick(true), rd.Body.Position, rd.Body.Rotation, out float pos, out _, out bool slipped))
                {
                    PositionStats.Record(pos);
                    if (slipped) PositionStats.RecordSlip();
                }
                else
                {
                    PositionStats.RecordUnmatched();
                }

                Crate.MirrorState(rd.Integrity, rd.DamageTicks);
            }

            Crate.Body.SetState(rd.Body);
            RideDeck();
        }
    }
}
