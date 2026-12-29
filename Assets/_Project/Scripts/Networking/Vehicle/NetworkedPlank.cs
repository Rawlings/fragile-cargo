using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Utility.Template;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// A server-spawned plank. It is static until it breaks, so it needs no prediction: the host runs the load rule after each physics tick
    /// and publishes the result in a SyncVar; clients mirror it (their local halves fall on their own, which is cosmetic). Wheels on every
    /// machine rest on the same kinematic plank, so a predicted car stands on it identically until the host says it broke.
    /// </summary>
    [RequireComponent(typeof(Plank))]
    public sealed class NetworkedPlank : TickNetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
        }

        /// <summary>Every live plank on this machine (for the smoke report and placement bookkeeping).</summary>
        public static readonly List<NetworkedPlank> All = new List<NetworkedPlank>();

        [SerializeField] private PlankConfig _config;

        private readonly SyncVar<bool> _broken = new SyncVar<bool>();

        public Plank Plank { get; private set; }
        public PlankConfig Config => _config;

        private void Awake()
        {
            Plank = GetComponent<Plank>();
            if (LaunchOptions.Parse(System.Environment.GetCommandLineArgs()).WeakPlank) _config.LoadLimit = 4000f; // in-memory only
            Plank.Configure(_config);
            _broken.OnChange += OnBrokenChanged;
        }

        private void OnEnable() => All.Add(this);

        private void OnDisable() => All.Remove(this);

        public override void OnStartNetwork()
        {
            SetTickCallbacks(TickCallback.PostTick);
            Plank.ApplyWidthScale(PlankAnchorPoint.WidthScaleNear(transform.position, _config.Length * 0.5f));   // scene-derived: identical on host and clients
        }

        public override void OnStartServer()
        {
            Plank.Authoritative = true;
            Plank.Broke.Subscribe(_ => { _broken.Value = true; FragileCargo.Core.Audio.AudioEvents.Impact.Raise(new FragileCargo.Core.Audio.ImpactEvent(FragileCargo.Core.Audio.ImpactKind.PlankSnap, 12f)); });
        }

        public override void OnStartClient()
        {
            if (!IsServerStarted) Plank.Authoritative = false;
            FragileCargo.Core.Audio.AudioEvents.Impact.Raise(new FragileCargo.Core.Audio.ImpactEvent(FragileCargo.Core.Audio.ImpactKind.PlankCreak, 5f)); // placed
            if (_broken.Value) Plank.ForceBroken(); // joined after it snapped
        }

        protected override void TimeManager_OnPostTick() => Plank.Step((float)TimeManager.TickDelta);

        private void OnBrokenChanged(bool previous, bool next, bool asServer)
        {
            if (next && !asServer) { Plank.ForceBroken(); FragileCargo.Core.Audio.AudioEvents.Impact.Raise(new FragileCargo.Core.Audio.ImpactEvent(FragileCargo.Core.Audio.ImpactKind.PlankSnap, 12f)); }
        }
    }
}
