using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FragileCargo.Core.Items;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// The car's and trailer's shared inventory, server-authoritative. The host owns the 60-slot stash (everything is shared: there are no
    /// personal pockets and no distance limit); clients get small deltas (changed slots only) and make requests through <see cref="InventoryHub"/>.
    /// Sits on the car prefab next to NetworkedVehicle (the trailer is reached through it), added by <c>AmazonInventorySetup.Build</c>.
    /// Other systems on the host use the <c>Server*</c> methods (see Docs/reference/INVENTORY_API.md).
    /// </summary>
    public sealed class VehicleInventory : NetworkBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = default;
            ServerDropHandler = default;
        }

        [SerializeField] private bool _starterStash = true;

        private readonly Inventory _stash = new Inventory(InventoryHub.VehicleSlots);
        private bool[] _slotDirty = new bool[InventoryHub.VehicleSlots];
        private bool _stashDirty;
        private NetworkedVehicle _car;
        private bool _smoke;
        private float _smokeAt = -1f;
        private int _smokeStep;

        /// <summary>The live vehicle inventory on this machine (null before the car spawns).</summary>
        public static VehicleInventory Instance { get; private set; }

        /// <summary>Host hook: LOOT sets this to spawn a physical world item (id, count, position, velocity). Return false when it cannot.</summary>
        public static Func<ItemId, int, Vector3, Vector3, bool> ServerDropHandler;

        // ---- host API -------------------------------------------------------------------------------------------------

        /// <summary>Host's own truth (null on a pure client).</summary>
        public Inventory Stash => IsServerStarted ? _stash : null;

        public bool ServerAddToVehicle(ItemId id, int count) => IsServerStarted && _stash.TryAdd(id, count);

        public bool ServerRemoveFromVehicle(ItemId id, int count) => IsServerStarted && _stash.TryRemove(id, count);

        public int ServerCountInVehicle(ItemId id) => IsServerStarted ? _stash.Count(id) : 0;

        /// <summary>Host: the stash is the base 60 slots plus <paramref name="extra"/> (the roof box). Shrinking only drops empty slots' worth, so call it after the stash is cleared.</summary>
        public void ServerSetBonusSlots(int extra)
        {
            if (!IsServerStarted) return;
            int slots = InventoryHub.VehicleSlots + Mathf.Max(0, extra);
            if (slots == _stash.SlotCount) return;
            _stash.Resize(slots);
            Array.Resize(ref _slotDirty, slots);
            _stashDirty = true;
        }

        /// <summary>A fresh run: starter stash again.</summary>
        public void ServerReset()
        {
            if (!IsServerStarted) return;
            _stash.Clear();
            FillStarter();
        }

        private void FillStarter()
        {
            if (!_starterStash) return;
            for (int i = 0; i < InventoryHub.StarterStash.Length; i++) _stash.Add(InventoryHub.StarterStash[i].Id, InventoryHub.StarterStash[i].Count);
        }

        // ---- lifecycle ------------------------------------------------------------------------------------------------

        private void Awake()
        {
            _car = GetComponent<NetworkedVehicle>();
            _stash.SlotChanged += s => { if (s < _slotDirty.Length) _slotDirty[s] = true; _stashDirty = true; };
            _smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-invsmoke") >= 0;
        }

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        public override void OnStartServer()
        {
            if (_stash.UsedSlots == 0) FillStarter();
            if (_car != null && _car.HasMount(FragileCargo.Core.Mounts.MountId.RoofBox)) ServerSetBonusSlots(FragileCargo.Core.Mounts.MountConfig.Active.RoofBoxSlots);
            _stashDirty = false;
            Array.Clear(_slotDirty, 0, _slotDirty.Length);
        }

        public override void OnStartClient()
        {
            Instance = this;
            InventoryHub.Vehicle.Clear();
            InventoryHub.RequestHandler = SendRequest;
            RequestSyncRpc();
            if (_smoke) _smokeAt = Time.realtimeSinceStartup + 8f;
        }

        public override void OnStopClient()
        {
            if (InventoryHub.RequestHandler != null) InventoryHub.RequestHandler = null;
        }

        private void Update()
        {
            if (IsClientStarted && _smokeAt > 0f && Time.realtimeSinceStartup >= _smokeAt) RunSmokeStep();

            if (IsServerStarted) FlushDirty();
        }

        // ---- server -> clients ----------------------------------------------------------------------------------------

        private void FlushDirty()
        {
            if (_stashDirty)
            {
                int n = 0;
                for (int i = 0; i < _slotDirty.Length; i++) if (_slotDirty[i]) n++;
                var slots = new byte[n];
                var ids = new ushort[n];
                var counts = new ushort[n];
                int k = 0;
                for (int i = 0; i < _slotDirty.Length; i++)
                {
                    if (!_slotDirty[i]) continue;
                    _slotDirty[i] = false;
                    ItemStack s = _stash.Get(i);
                    slots[k] = (byte)i;
                    ids[k] = (ushort)s.Id;
                    counts[k] = (ushort)s.Count;
                    k++;
                }

                _stashDirty = false;
                VehicleDeltaRpc(slots, ids, counts);
            }
        }

        [ObserversRpc]
        private void VehicleDeltaRpc(byte[] slots, ushort[] ids, ushort[] counts)
        {
            for (int i = 0; i < slots.Length; i++) { InventoryHub.Vehicle.EnsureSlots(slots[i] + 1); InventoryHub.Vehicle.SetSlot(slots[i], (ItemId)ids[i], counts[i]); }
        }

        [TargetRpc]
        private void VehicleFullRpc(NetworkConnection conn, ushort[] ids, ushort[] counts)
        {
            InventoryHub.Vehicle.EnsureSlots(ids.Length);
            for (int i = 0; i < ids.Length; i++) InventoryHub.Vehicle.SetSlot(i, (ItemId)ids[i], counts[i]);
        }

        [TargetRpc]
        private void MessageRpc(NetworkConnection conn, string text) => InventoryHub.Message.Raise(text);

        // ---- clients -> server ----------------------------------------------------------------------------------------

        private void SendRequest(InventoryOp op, int slot, int count) => RequestRpc((byte)op, (byte)Mathf.Clamp(slot, 0, 255), (ushort)Mathf.Clamp(count, 0, 65535));

        [ServerRpc(RequireOwnership = false)]
        private void RequestSyncRpc(NetworkConnection sender = null)
        {
            if (sender == null) return;
            var ids = new ushort[_stash.SlotCount];
            var counts = new ushort[_stash.SlotCount];
            for (int i = 0; i < ids.Length; i++) { ItemStack s = _stash.Get(i); ids[i] = (ushort)s.Id; counts[i] = (ushort)s.Count; }
            VehicleFullRpc(sender, ids, counts);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestRpc(byte op, byte slot, ushort count, NetworkConnection sender = null)
        {
            if (sender == null) return;
            NetworkedPlayer player = FindPlayer(sender);
            switch ((InventoryOp)op)
            {
                case InventoryOp.Drop:
                {
                    if (player == null || slot >= _stash.SlotCount) return;
                    ItemStack s = _stash.Get(slot);
                    if (s.IsEmpty) return;
                    int n = count <= 0 ? s.Count : Mathf.Min(count, s.Count);
                    Vector3 fwd = player.transform.forward;
                    Vector3 pos = player.transform.position + fwd * 1.1f + Vector3.up * 1.2f;
                    if (ServerDropHandler == null || !ServerDropHandler(s.Id, n, pos, fwd * 2.5f + Vector3.up)) { MessageRpc(sender, "Cannot drop that here"); return; }
                    _stash.Take(slot, n);
                    Debug.Log("[INV] drop client " + sender.ClientId + ": " + n + " x " + s.Id);
                    break;
                }
            }
        }

        private static NetworkedPlayer FindPlayer(NetworkConnection conn)
        {
            // NetworkedPlayer.All is client-side only; on the host/dedicated server walk the connection's own objects.
            foreach (NetworkObject o in conn.Objects)
            {
                if (o == null) continue;
                var p = o.GetComponent<NetworkedPlayer>();
                if (p != null) return p;
            }

            return null;
        }

        // ---- scripted round trip for net_smoke (-invsmoke): a client drops planks out of the stash, the host's count must follow ----------

        private void RunSmokeStep()
        {
            _smokeAt = Time.realtimeSinceStartup + 2f;
            switch (_smokeStep++)
            {
                case 0:
                    Debug.Log("[INVSMOKE] client sees vehicle: planks " + InventoryHub.Vehicle.Count(ItemId.Plank) + ", logs " + InventoryHub.Vehicle.Count(ItemId.Log) + ", rope " + InventoryHub.Vehicle.Count(ItemId.Rope));
                    InventoryHub.Request(InventoryOp.Drop, FindSlot(InventoryHub.Vehicle, ItemId.Plank), 5);
                    break;
                case 1:
                    Debug.Log("[INVSMOKE] after drop 5: vehicle planks " + InventoryHub.Vehicle.Count(ItemId.Plank));
                    InventoryHub.Request(InventoryOp.Drop, FindSlot(InventoryHub.Vehicle, ItemId.Rope), 8);
                    break;
                case 2:
                    Debug.Log("[INVSMOKE] after drop 2: vehicle planks " + InventoryHub.Vehicle.Count(ItemId.Plank) + ", rope " + InventoryHub.Vehicle.Count(ItemId.Rope)
                        + (InventoryHub.Vehicle.Count(ItemId.Plank) == 15 && InventoryHub.Vehicle.Count(ItemId.Rope) == 12 ? " PASS" : " FAIL (expected 15 planks and 12 rope left in the shared stash)"));
                    _smokeAt = -1f;
                    break;
            }
        }

        private static int FindSlot(Inventory inv, ItemId id)
        {
            for (int i = 0; i < inv.SlotCount; i++) if (inv.Get(i).Id == id) return i;
            return 0;
        }
    }
}
