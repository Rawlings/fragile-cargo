using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// One pile of building material lying on the ground (server-spawned, static: no rigidbody, no collider). The prefab carries the item type and three
    /// visual tiers (small / medium / big pile, picked from the replicated count) plus a small pulsing ground glow.
    /// A player standing within reach presses E: the host decides where it goes (the vehicle inventory when the car is near, else the player's hands).
    /// </summary>
    public sealed class WorldItem : NetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
        }

        [SerializeField] private byte _itemIndex;
        [SerializeField] private GameObject[] _tiers;
        [SerializeField] private Transform _glow;

        private readonly SyncVar<ushort> _count = new SyncVar<ushort>();
        private int _shownTier = -1;
        private string _label;
        private Vector3 _glowScale = Vector3.one;
        private float _phase;

        /// <summary>Every pile this machine currently has spawned.</summary>
        public static readonly List<WorldItem> All = new List<WorldItem>();

        /// <summary>Server only: index into the LootPlan this pile came from.</summary>
        public int SpecIndex { get; private set; } = -1;

        public int ItemIndex => _itemIndex;
        public int Count => _count.Value;
        public int Tier => LootCatalog.Tier(_count.Value);
        public float Reach => LootCatalog.TakeRange + LootCatalog.TakeRangePerTier * Tier;

        /// <summary>"12 Planks" (cached, rebuilt only when the count changes).</summary>
        public string Label => _label ?? (_label = LootCatalog.Describe(_itemIndex, _count.Value));

        private void Awake()
        {
            _count.OnChange += OnCountChanged;
            if (_glow != null) _glowScale = _glow.localScale;
            _phase = (GetInstanceID() & 255) / 40f;
            QuietBeam();
        }

        // Loot is a side pickup: the one prominent light shaft in the world is the package objective, so a pile's shaft is only a short faint wisp.
        private const float BeamHeight = 2.4f, BeamWidth = 0.9f, BeamIntensity = 0.22f;
        private static Material _quiet; // one shared material (a property block would break SRP-batching of every beam)

        private void QuietBeam()
        {
            Transform beam = transform.Find("Beam");
            if (beam == null) return;
            beam.localScale = new Vector3(BeamWidth, BeamHeight, 1f);
            var r = beam.GetComponent<Renderer>();
            if (r == null) return;
            if (_quiet == null && r.sharedMaterial != null) { _quiet = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + " (quiet)" }; _quiet.SetFloat("_Intensity", BeamIntensity); }
            if (_quiet != null) r.sharedMaterial = _quiet;
        }

        /// <summary>Host: set up before <c>ServerManager.Spawn</c>.</summary>
        public void ServerInit(int specIndex, int count)
        {
            SpecIndex = specIndex;
            _count.Value = (ushort)Mathf.Clamp(count, 1, ushort.MaxValue);
            _label = null;
            ShowTier();
        }

        public override void OnStartClient()
        {
            if (!All.Contains(this)) All.Add(this);
            _label = null;
            ShowTier();
        }

        public override void OnStopClient() => All.Remove(this);

        public override void OnStartServer() => ShowTier();

        private void OnCountChanged(ushort prev, ushort next, bool asServer)
        {
            _label = null;
            ShowTier();
        }

        private void ShowTier()
        {
            int tier = Mathf.Min(Tier, _tiers != null ? _tiers.Length - 1 : 0);
            if (tier == _shownTier || _tiers == null) return;
            _shownTier = tier;
            for (int i = 0; i < _tiers.Length; i++) if (_tiers[i] != null) _tiers[i].SetActive(i == tier);
        }

        private void Update()
        {
            if (_glow == null) return;
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 2.4f + _phase);
            _glow.localScale = _glowScale * pulse;
        }

        /// <summary>Host: part of the pile was taken (the vehicle had room for only some).</summary>
        public void ServerSetCount(int count)
        {
            _count.Value = (ushort)Mathf.Clamp(count, 1, ushort.MaxValue);
            _label = null;
            ShowTier();
        }

        /// <summary>A client asks to take the pile; the host re-checks reach and decides the destination.</summary>
        [ServerRpc(RequireOwnership = false)]
        public void ServerTake(NetworkConnection sender = null)
        {
            LootSpawner.Instance?.ServerTake(this, sender);
        }
    }
}
