using FishNet.Component.Prediction;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>A loose, server-spawned, client-predicted physics prop (barrel, box…). No input and no game logic: it exists so cars can shove it and so we can measure the cost of extra predicted bodies.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NetworkedProp : TickNetworkBehaviour
    {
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

        private Rigidbody _body;
        private readonly ReconcileHistory _history = new ReconcileHistory();

        public ReconcileStats PositionStats { get; } = new ReconcileStats();

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.interpolation = RigidbodyInterpolation.None;
        }

        public override void OnStartNetwork() => SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);

        protected override void TimeManager_OnTick() => PerformReplicate(default);

        protected override void TimeManager_OnPostTick() => CreateReconcile();

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // Moved by physics alone.
        }

        public override void CreateReconcile()
        {
            if (IsClientStarted && !IsServerStarted) _history.Record(TimeManager.LocalTick, _body.position, _body.rotation);
            PerformReconcile(new ReconcileData { Body = _body.GetState() });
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
        }
    }
}
