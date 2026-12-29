using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using FragileCargo.Core.Items;
using FragileCargo.Core.Level;
using FragileCargo.Core.Mounts;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Host to one client: what they just took (Count 0 = nothing fitted).</summary>
    public struct LootTookBroadcast : IBroadcast
    {
        public byte Item;
        public ushort Count;
        public bool ToVehicle;
    }

    /// <summary>
    /// Where taken loot goes. The defaults are a plain ledger (so the loop works before the inventory exists); the inventory module replaces the
    /// delegate (set it on the host at startup). Everything goes to the shared vehicle stash; it returns how many items were accepted (0 = full / refused).
    /// </summary>
    public static class LootSink
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            StashInVehicle = default;
            System.Array.Clear(VehicleTotals, 0, VehicleTotals.Length);
        }

        /// <summary>Host: put <c>count</c> of item <c>index</c> into the vehicle inventory.</summary>
        public static Func<int, int, int> StashInVehicle;

        /// <summary>Default ledger: totals per item in the vehicle.</summary>
        public static readonly int[] VehicleTotals = new int[LootCatalog.Ids.Length];

        /// <summary>Loot item index -> inventory id (the catalogs are in the same order; ItemId starts at 1).</summary>
        public static ItemId ToItemId(int item) => (ItemId)(item + 1);

        internal static int Stash(int item, int count)
        {
            if (StashInVehicle != null) return StashInVehicle(item, count);
            VehicleInventory vi = VehicleInventory.Instance;
            if (vi != null && vi.Stash != null)
            {
                ItemId id = ToItemId(item);
                int n = Mathf.Min(count, vi.Stash.Space(id));
                return n > 0 && vi.ServerAddToVehicle(id, n) ? n : 0;
            }

            VehicleTotals[item] += count;
            return count;
        }
    }

    /// <summary>
    /// Host-side loot streamer. Reads the baked <see cref="LootPlan"/> (written by the level builder) and keeps one <see cref="WorldItem"/> alive for every
    /// pile within <see cref="LootCatalog.StreamIn"/> of any player or vehicle, despawning piles beyond <see cref="LootCatalog.StreamOut"/>; a taken pile
    /// comes back after <see cref="LootCatalog.RespawnSeconds"/> once nobody is standing near it. A plain MonoBehaviour (no scene NetworkObject needed).
    /// </summary>
    public sealed class LootSpawner : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = default;
        }

        [SerializeField] private LootPlan _plan;
        [SerializeField] private NetworkObject[] _prefabs;
        [Tooltip("One MountPickup prefab per MountId (index = id); LootSpec.Kind == Mount spawns from here.")]
        [SerializeField] private NetworkObject[] _mountPrefabs;

        private sealed class Slot
        {
            public NetworkObject Live;
            public WorldItem Item;
            public float TakenAt = -1000f;
            public bool Taken;
        }

        private NetworkManager _nm;
        private readonly List<NetworkObject> _drops = new List<NetworkObject>();
        private Slot[] _slots = new Slot[0];
        private readonly List<Vector3> _anchors = new List<Vector3>(8);
        private float _nextTick;
        private int _lastLive = -1;
        private bool _hooked, _logged;

        public static LootSpawner Instance { get; private set; }

        public int PileCount => _slots.Length;

        private void OnEnable()
        {
            Instance = this;
            VehicleInventory.ServerDropHandler = ServerDrop;
        }

        private void OnDisable()
        {
            if (Instance == this) { Instance = null; if (VehicleInventory.ServerDropHandler == (Func<ItemId, int, Vector3, Vector3, bool>)ServerDrop) VehicleInventory.ServerDropHandler = null; }
            Unhook();
        }

        private void Unhook()
        {
            if (!_hooked || _nm == null) return;
            _nm.ClientManager.UnregisterBroadcast<LootTookBroadcast>(OnTook);
            _nm.ClientManager.UnregisterBroadcast<MountFitBroadcast>(OnMountFit);
            _nm.ServerManager.OnServerConnectionState -= OnServerState;
            _hooked = false;
        }

        private void TryHook()
        {
            if (_hooked) return;
            _nm = InstanceFinder.NetworkManager;
            if (_nm == null) return;
            _nm.ClientManager.RegisterBroadcast<LootTookBroadcast>(OnTook);
            _nm.ClientManager.RegisterBroadcast<MountFitBroadcast>(OnMountFit);
            _nm.ServerManager.OnServerConnectionState += OnServerState;
            _hooked = true;
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started) Rebuild();
            else if (args.ConnectionState == LocalConnectionState.Stopped) { _slots = new Slot[0]; _logged = false; }
        }

        private void Rebuild()
        {
            int n = _plan != null && _plan.Specs != null ? _plan.Specs.Length : 0;
            _slots = new Slot[n];
            for (int i = 0; i < n; i++) _slots[i] = new Slot();
            _lastLive = -1;
            _logged = false;
            Debug.Log("[LOOT] piles=" + n);
        }

        private void Update()
        {
            if (!_hooked) { TryHook(); if (!_hooked) return; }
            if (!_nm.IsServerStarted) return;
            if (_slots.Length == 0 && !_logged) { _logged = true; Rebuild(); }
            if (Time.time < _nextTick) return;
            _nextTick = Time.time + 0.4f;
            Tick();
        }

        private void Tick()
        {
            _anchors.Clear();
            var cars = NetworkedVehicle.All;
            for (int i = 0; i < cars.Count; i++)
            {
                NetworkedVehicle car = cars[i];
                if (car != null && car.IsSpawned && car.Vehicle != null) _anchors.Add(car.Vehicle.Body.position);
            }

            foreach (NetworkConnection conn in _nm.ServerManager.Clients.Values)
            {
                { Transform b = NetworkedPlayer.ServerBodyOf(conn); if (b != null) _anchors.Add(b.position); }
            }

            if (_anchors.Count == 0) return;
            float inSq = LootCatalog.StreamIn * LootCatalog.StreamIn, outSq = LootCatalog.StreamOut * LootCatalog.StreamOut, clearSq = LootCatalog.RespawnClear * LootCatalog.RespawnClear;
            LootSpec[] specs = _plan.Specs;
            int live = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                Vector3 p = specs[i].Position;
                float best = float.MaxValue;
                for (int a = 0; a < _anchors.Count; a++)
                {
                    float dx = _anchors[a].x - p.x, dz = _anchors[a].z - p.z;
                    float d = dx * dx + dz * dz;
                    if (d < best) best = d;
                }

                if (slot.Live != null)
                {
                    if (best > outSq) { Despawn(slot); continue; }
                    live++;
                    continue;
                }

                slot.Live = null;
                if (specs[i].Kind == LootKind.Mount && AnyCarHas((MountId)specs[i].Item)) continue; // already fitted (or picked): no second copy this run
                if (slot.Taken)
                {
                    float wait = _plan.Specs[i].Kind == LootKind.Bridge ? LootCatalog.GapRespawnSeconds : LootCatalog.RespawnSeconds;
                    if (Time.time - slot.TakenAt < wait || best < clearSq) continue;
                }

                if (best > inSq) continue;
                if (Spawn(i, slot)) live++;
            }

            if (live != _lastLive)
            {
                _lastLive = live;
                Debug.Log("[LOOT] piles=" + _slots.Length + " live=" + live);
            }
        }

        private bool Spawn(int index, Slot slot)
        {
            LootSpec spec = _plan.Specs[index];
            if (spec.Kind == LootKind.Mount) return SpawnMount(index, slot, spec);
            if (_prefabs == null || spec.Item >= _prefabs.Length || _prefabs[spec.Item] == null) return false;
            NetworkObject nob = Instantiate(_prefabs[spec.Item], spec.Position, Quaternion.Euler(0f, spec.Yaw, 0f));
            var item = nob.GetComponent<WorldItem>();
            item.ServerInit(index, spec.Count);
            _nm.ServerManager.Spawn(nob);
            slot.Live = nob;
            slot.Item = item;
            slot.Taken = false;
            return true;
        }

        private bool SpawnMount(int index, Slot slot, LootSpec spec)
        {
            if (_mountPrefabs == null || spec.Item >= _mountPrefabs.Length || _mountPrefabs[spec.Item] == null) return false;
            NetworkObject nob = Instantiate(_mountPrefabs[spec.Item], spec.Position, Quaternion.Euler(0f, spec.Yaw, 0f));
            nob.GetComponent<MountPickup>().ServerInit(index);
            _nm.ServerManager.Spawn(nob);
            slot.Live = nob;
            slot.Item = null;
            slot.Taken = false;
            return true;
        }

        private static bool AnyCarHas(MountId id)
        {
            var cars = NetworkedVehicle.All;
            for (int i = 0; i < cars.Count; i++) if (cars[i] != null && cars[i].IsSpawned && cars[i].HasMount(id)) return true;
            return false;
        }

        /// <summary>Host: a client asked to fit this mount pickup. The nearest bus within <see cref="MountConfig.BusRange"/> gets it.</summary>
        public void ServerTakeMount(MountPickup pickup, NetworkConnection sender)
        {
            if (pickup == null || sender == null || !pickup.IsSpawned || !_nm.IsServerStarted) return;
            int index = pickup.SpecIndex;
            if (index < 0 || index >= _slots.Length || _slots[index].Live != pickup.NetworkObject) return;
            Transform body = NetworkedPlayer.ServerBodyOf(sender);
            if (body == null) return;
            Vector3 pile = pickup.transform.position, d = body.position - pile;
            if (!LootCatalog.InReach(body.position, pile, pickup.Reach)) return;

            MountConfig cfg = MountConfig.Active;
            NetworkedVehicle bus = null;
            float best = cfg.BusRange * cfg.BusRange;
            var cars = NetworkedVehicle.All;
            for (int i = 0; i < cars.Count; i++)
            {
                NetworkedVehicle car = cars[i];
                if (car == null || !car.IsSpawned || car.Vehicle == null) continue;
                float sq = (car.Vehicle.Body.position - pile).sqrMagnitude;
                if (sq < best) { best = sq; bus = car; }
            }

            byte mount = (byte)pickup.Mount;
            if (bus == null) { _nm.ServerManager.Broadcast(sender, new MountFitBroadcast { Mount = mount, Result = 2 }, true); return; }
            if (!bus.ServerInstallMount(pickup.Mount)) { _nm.ServerManager.Broadcast(sender, new MountFitBroadcast { Mount = mount, Result = 1 }, true); return; }
            Debug.Log("[MOUNT] fitted " + MountMask.Name(pickup.Mount) + " (client " + sender.ClientId + ")");
            _nm.ServerManager.Broadcast(new MountFitBroadcast { Mount = mount, Result = 0 }, true);
            Slot slot = _slots[index];
            Despawn(slot);
            slot.Taken = true;
            slot.TakenAt = Time.time;
        }

        private static void OnMountFit(MountFitBroadcast m, Channel channel)
        {
            var id = (MountId)m.Mount;
            if (m.Result == 0) HudEvents.Toast.Raise(new HudToast("Fitted " + MountMask.Name(id) + ": " + MountMask.Blurb(id), ToastTone.Good));
            else if (m.Result == 1) HudEvents.Toast.Raise(new HudToast(MountMask.Name(id) + " is already on the bus", ToastTone.Warn));
            else HudEvents.Toast.Raise(new HudToast("Bring the bus closer to fit the " + MountMask.Name(id), ToastTone.Warn));
        }

        /// <summary>Host, run restart: every taken pile is available again.</summary>
        public void ServerReset()
        {
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].Live == null) { _slots[i].Taken = false; _slots[i].TakenAt = -1000f; }
            foreach (NetworkObject drop in _drops) if (drop != null && drop.IsSpawned) _nm.ServerManager.Despawn(drop); // piles dropped by the last run
            _drops.Clear();
        }

        private void Despawn(Slot slot)
        {
            if (slot.Live != null) _nm.ServerManager.Despawn(slot.Live);
            slot.Live = null;
            slot.Item = null;
        }

        /// <summary>Host (inventory Q-drop): spawn a loose pile of <paramref name="id"/> at <paramref name="position"/>. Dropped piles do not respawn; the oldest go when there are too many.</summary>
        public bool ServerDrop(ItemId id, int count, Vector3 position, Vector3 velocity)
        {
            int item = (int)id - 1;
            if (_nm == null || !_nm.IsServerStarted || item < 0 || item >= LootCatalog.Count || _prefabs == null || item >= _prefabs.Length || _prefabs[item] == null || count <= 0) return false;
            Vector3 p = position + new Vector3(velocity.x, 0f, velocity.z) * 0.3f;
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * 0.03f;
            NetworkObject nob = Instantiate(_prefabs[item], p, Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f));
            nob.GetComponent<WorldItem>().ServerInit(-1, count);
            _nm.ServerManager.Spawn(nob);
            _drops.Add(nob);
            while (_drops.Count > 40)
            {
                if (_drops[0] != null) _nm.ServerManager.Despawn(_drops[0]);
                _drops.RemoveAt(0);
            }

            return true;
        }

        /// <summary>Host: a client asked to take this pile.</summary>
        public void ServerTake(WorldItem item, NetworkConnection sender)
        {
            if (item == null || sender == null || !item.IsSpawned || !_nm.IsServerStarted) return;
            int index = item.SpecIndex;
            if (index >= _slots.Length || (index >= 0 && _slots[index].Live != item.NetworkObject)) return;
            Transform body = NetworkedPlayer.ServerBodyOf(sender);
            if (body == null) return;
            Vector3 pile = item.transform.position;
            Vector3 d = body.position - pile;
            if (!LootCatalog.InReach(body.position, pile, item.Reach)) { Debug.Log("[LOOT] refused " + item.Label + ": player " + new Vector2(d.x, d.z).magnitude.ToString("F1") + " m away (reach " + item.Reach.ToString("F1") + ")"); return; } // reach re-check with latency slack

            int count = item.Count, item_ = item.ItemIndex;
            int accepted = LootSink.Stash(item_, count);
            _nm.ServerManager.Broadcast(sender, new LootTookBroadcast { Item = (byte)item_, Count = (ushort)Mathf.Max(0, accepted), ToVehicle = true }, true);
            if (accepted <= 0) return;
            Debug.Log("[LOOT] took " + LootCatalog.Describe(item_, accepted) + " -> " + "stash" + " (client " + sender.ClientId + ")");
            if (accepted < count) { item.ServerSetCount(count - accepted); return; }
            if (index < 0) { _drops.Remove(item.NetworkObject); _nm.ServerManager.Despawn(item.NetworkObject); return; }
            Slot slot = _slots[index];
            Despawn(slot);
            slot.Taken = true;
            slot.TakenAt = Time.time;
        }

        private static void OnTook(LootTookBroadcast m, Channel channel)
        {
            if (m.Count == 0) { HudEvents.Toast.Raise(new HudToast("Vehicle storage is full", ToastTone.Warn)); return; }
            string what = LootCatalog.Describe(m.Item, m.Count);
            HudEvents.Toast.Raise(new HudToast("+" + what + " stored in the vehicle", ToastTone.Good));
        }
    }
}
