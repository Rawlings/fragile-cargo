using FishNet.Component.Prediction;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using FishNet.Utility.Template;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// A server-spawned, client-predicted barge. Cars standing on it push back on it, so every machine must simulate it in the same tick
    /// (and re-simulate it on reconcile) or the riders would be predicted against a platform that is not where the host has it.
    /// Hidden state beyond the rigid body is just <see cref="Barge.Moored"/>, reconciled with it. The host casts off once the deck has
    /// carried a load for long enough.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NetworkedBarge : TickNetworkBehaviour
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
            public bool Moored;
            public bool Docked;
            public float Steer;
            private uint _tick;
            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        [SerializeField] private BargeConfig _config;

        private Rigidbody _body;
        private readonly ReconcileHistory _history = new ReconcileHistory();
        private float _loadedSeconds;
        /// <summary>Jams broken so far (bit mask), host-owned.</summary>
        private readonly SyncVar<int> _struck = new SyncVar<int>();

        public static readonly System.Collections.Generic.List<NetworkedBarge> All = new System.Collections.Generic.List<NetworkedBarge>();

        public Barge Barge { get; private set; }
        public ReconcileStats PositionStats { get; } = new ReconcileStats();

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            Barge = GetComponent<Barge>();
            Barge.AutoStep = false;
            Barge.Configure(_config);
            Barge.Moored = true;
            _struck.OnChange += (prev, next, asServer) => RiverEvents.JamsStruck.Raise(next);
        }

        private void OnEnable() { All.Add(this); if (Barge != null) Barge.Bumped += OnBumped; }

        private void OnDisable() { All.Remove(this); if (Barge != null) Barge.Bumped -= OnBumped; }

        /// <summary>Host only: a rock/snag/bank knock rattles the crate (existing damage feedback follows) and splashes.</summary>
        private void OnBumped(RaftBump bump)
        {
            if (!IsServerStarted) return;
            float impulse = bump.Speed * Barge.Config.BumpImpulsePerSpeed;
            for (int i = 0; i < NetworkedCrate.All.Count; i++)
                if (NetworkedCrate.All[i] != null) NetworkedCrate.All[i].Crate.ApplyImpact(impulse);
            ObserversBump(bump.Point, bump.Speed * Barge.Config.BumpSplash);
        }

        [ObserversRpc]
        private void ObserversBump(Vector3 point, float speed) => RiverEvents.RaftBumped.Raise(new RaftBump(point, speed));

        /// <summary>Host: the crew's push this tick, and any jam the deck has just run into (a little crate damage, never a stop).</summary>
        private void ServerRiverPlay(float dt)
        {
            BargeConfig cfg = Barge.Config;
            float target = 0f;
            if (!Barge.Docked)
            {
                float sum = NetworkedPlayer.ServerOarInput(out int pushers);
                target = RaftHazards.Combine(sum, pushers, cfg.SteerSoloShare);
            }

            Barge.Steer = Mathf.MoveTowards(Barge.Steer, target, cfg.SteerSlew * dt);
            if (Barge.Moored || Barge.Docked) return;
            for (int i = 0; i < RaftHazards.Count; i++)
            {
                if ((_struck.Value & (1 << i)) != 0 || !RaftHazards.Hits(i, _body.position, _body.rotation.eulerAngles.y, cfg.Size.x * 0.5f, cfg.Size.z * 0.5f)) continue;
                _struck.Value |= 1 << i;
                for (int c = 0; c < NetworkedCrate.All.Count; c++)
                    if (NetworkedCrate.All[c] != null) NetworkedCrate.All[c].Crate.ApplyCrashLoss(cfg.JamCrateLoss, cfg.JamCrateLoss * 40f);
                Vector3 p = RaftHazards.Position(i);
                ObserversBump(new Vector3(p.x, cfg.WaterLevel, p.z), 3f);
                Debug.Log("[OAR] jam " + i + " struck at raft=" + _body.position.ToString("F1"));
            }
        }

        /// <summary>Host only: back to the mooring, at rest and moored again (clients see one reconcile correction).</summary>
        public void ServerReturnToMooring()
        {
            Barge.ReturnToMooring();
            _loadedSeconds = 0f;
            _struck.Value = 0;
            Physics.SyncTransforms();
        }

        public override void OnStartNetwork() => SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);

        protected override void TimeManager_OnTick() => PerformReplicate(default);

        protected override void TimeManager_OnPostTick()
        {
            if (IsServerStarted && Barge.Moored)
            {
                // Greybox departure rule: a deck that has carried a car for CastOffDelay seconds casts off.
                // D-raft-4: and the whole rig (bus and trailer) must be on the deck and nearly still, so nothing is left on the ramp.
                _loadedSeconds = Barge.LastLoad >= _config.CastOffLoad && RigAboard() ? _loadedSeconds + (float)TimeManager.TickDelta : 0f;
                if (_loadedSeconds >= _config.CastOffDelay) Barge.Moored = false;
            }

            if (IsServerStarted) ServerRiverPlay((float)TimeManager.TickDelta);
            RiverEvents.OarSteer = Barge.Steer;
            CreateReconcile();
        }

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            Barge.Step((float)TimeManager.TickDelta);
        }

        public override void CreateReconcile()
        {
            if (IsClientStarted && !IsServerStarted) _history.Record(TimeManager.LocalTick, _body.position, _body.rotation);
            PerformReconcile(new ReconcileData { Body = _body.GetState(), Moored = Barge.Moored, Docked = Barge.Docked, Steer = Barge.Steer });
        }

        private bool OnDeck(Transform t)
        {
            Vector3 local = transform.InverseTransformPoint(t.position);
            return Mathf.Abs(local.x) < _config.Size.x * 0.5f && Mathf.Abs(local.z) < _config.Size.z * 0.5f - _config.AboardEndMargin;
        }

        /// <summary>Host: some rig has its car and trailer both on the deck and moving slower than <see cref="BargeConfig.CastOffMaxSpeed"/> relative to it.</summary>
        private bool RigAboard()
        {
            for (int i = 0; i < NetworkedVehicle.All.Count; i++)
            {
                NetworkedVehicle car = NetworkedVehicle.All[i];
                if (car == null || !OnDeck(car.transform)) continue;
                NetworkedTrailer trailer = car.Trailer;
                if (trailer != null && !OnDeck(trailer.transform)) continue;
                var rb = car.GetComponent<Rigidbody>();
                if (rb != null && (rb.linearVelocity - _body.linearVelocity).magnitude > _config.CastOffMaxSpeed) continue;
                return true;
            }

            return false;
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
            }

            _body.SetState(rd.Body);
            Barge.Moored = rd.Moored;
            Barge.Docked = rd.Docked;
            Barge.Steer = rd.Steer;
        }
    }
}
