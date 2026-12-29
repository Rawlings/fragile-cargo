using FishNet.Broadcast;
using FishNet.Connection;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Host to every client: which packages rest on the trailer deck (bit per package) and which one just settled there (>= 0), PackageProgress.Reset (-1) or PackageProgress.LostFromDeck (-2).</summary>
    public struct PackagesBroadcast : IBroadcast
    {
        public ushort Mask;
        public sbyte Last;
    }

    /// <summary>Host to every client: the rig reached the goal but packages are missing.</summary>
    public struct DeliveryBlockedBroadcast : IBroadcast
    {
        public byte Missing;
    }

    /// <summary>
    /// Host-side package referee (a plain MonoBehaviour, like <see cref="RunDirector"/>: no scene NetworkObject needed). It spawns the ten physical
    /// <see cref="NetworkedPackage"/> boxes in piles at the camps, counts the ones resting on a trailer deck (a few times a second: position in the
    /// trailer's space, settled for a moment) and respawns lost ones at their pile after <see cref="PickupTuning.RespawnSeconds"/>. The count goes to
    /// clients as a small reliable broadcast (also to late joiners); clients only mirror it and raise <see cref="PackageEvents"/>.
    /// Picking up, carrying and loading are decided by <see cref="NetworkedPlayer"/> (host side) which calls <see cref="ServerLoadOntoDeck"/>.
    /// <b>Test hook</b> (never needed in play): <c>-autoload</c> (or env <c>FC_PACKAGE_TEST=autoload</c>) lets the host put a camp's packages on the deck when a car idles there.
    /// </summary>
    public sealed class PickupManager : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = default;
        }

        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private NetworkObject _packagePrefab;

        private PackageCounter _server;
        private readonly NetworkedPackage[] _byIndex = new NetworkedPackage[PickupTuning.Total];
        private readonly float[] _deckSince = new float[PickupTuning.Total];
        private readonly float[] _lostSince = new float[PickupTuning.Total];
        private readonly PickupDwell[] _dwell = new PickupDwell[PickupTuning.PerCamp.Length];
        private readonly List<Vector3> _occupied = new List<Vector3>();
        private bool _active = true;
        private float _lastBlocked = -100f;
        private float _acc;
        private float _pileCheckAt = -1f;
        private readonly Vector3[] _spawnPos = new Vector3[PickupTuning.Total];
        private PackageCounter _client;

        /// <summary>The live manager on this machine (null before the scene runs).</summary>
        public static PickupManager Instance { get; private set; }

        /// <summary>Packages on the deck as this machine knows them (the host's own truth on a server, the last broadcast on a client).</summary>
        public int Count => _networkManager != null && _networkManager.IsServerStarted ? _server.Count : _client.Count;

        /// <summary>Server only: may the goal accept the delivery right now?</summary>
        public bool CanDeliver => _server.CanDeliver;

        /// <summary>Is this package counted as resting on the deck (the host's truth on a server, the last broadcast on a client)?</summary>
        public bool IsOnDeck(int package) => _networkManager != null && _networkManager.IsServerStarted ? _server.Has(package) : _client.Has(package);

        /// <summary>Facade for the HUD: where the local player stands and where the nearest trailer's load deck is (false before either exists).</summary>
        public static bool TryGetDeckAndPlayer(out Vector3 deck, out Vector3 player)
        {
            deck = player = Vector3.zero;
            NetworkedPlayer me = NetworkedPlayer.Local;
            if (me == null || NetworkedTrailer.All.Count == 0 || NetworkedTrailer.All[0] == null || NetworkedTrailer.All[0].LoadDeck == null) return false;
            player = me.transform.position;
            deck = NetworkedTrailer.All[0].LoadDeck.position;
            return true;
        }

        public void SetPackagePrefab(NetworkObject prefab) => _packagePrefab = prefab;

        private void OnEnable()
        {
            Instance = this;
            if (_networkManager == null) return;
            _networkManager.ServerManager.OnServerConnectionState += OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState += OnRemoteState;
            _networkManager.ClientManager.RegisterBroadcast<PackagesBroadcast>(OnPackages);
            _networkManager.ClientManager.RegisterBroadcast<DeliveryBlockedBroadcast>(OnBlocked);
            _networkManager.TimeManager.OnPostTick += OnPostTick;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (_networkManager == null) return;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            _networkManager.ClientManager.UnregisterBroadcast<PackagesBroadcast>(OnPackages);
            _networkManager.ClientManager.UnregisterBroadcast<DeliveryBlockedBroadcast>(OnBlocked);
            _networkManager.TimeManager.OnPostTick -= OnPostTick;
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started) return;
            ResetState();
            SpawnPiles();
        }

        private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Started) return;
            _networkManager.ServerManager.Broadcast(connection, new PackagesBroadcast { Mask = (ushort)_server.Mask, Last = PackageProgress.Reset }, false);
        }

        /// <summary>Server only: the run is over (stop counting) or running again.</summary>
        public void ServerSetActive(bool active) => _active = active;

        /// <summary>Server only: a fresh run: every package back in its pile, nothing on the deck.</summary>
        public void ServerReset()
        {
            if (_networkManager == null || !_networkManager.IsServerStarted) return;
            ResetState();
            SpawnPiles();
            Sync(PackageProgress.Reset);
        }

        private void ResetState()
        {
            _server.Reset();
            for (int i = 0; i < _dwell.Length; i++) _dwell[i] = default;
            for (int i = 0; i < PickupTuning.Total; i++) { _deckSince[i] = -1f; _lostSince[i] = -1f; }
            _active = true;
            _lastBlocked = -100f;
        }

        private void SpawnPiles()
        {
            for (int i = 0; i < _byIndex.Length; i++)
            {
                if (_byIndex[i] != null && _byIndex[i].IsSpawned) _networkManager.ServerManager.Despawn(_byIndex[i].NetworkObject);
                _byIndex[i] = null;
            }

            if (_packagePrefab == null)
            {
                Debug.LogWarning("[PACKAGE] no package prefab: no packages spawned (build the scene with AmazonGameplay.Build)");
                return;
            }

            for (int i = 0; i < PickupTuning.Total; i++) SpawnAtPile(i);
            Debug.Log("[PACKAGE] spawned " + PickupTuning.Total + " packages in piles (" + string.Join("+", System.Array.ConvertAll(PickupTuning.PerCamp, n => n.ToString())) + ")");
        }

        /// <summary>Ground height at a pile spot: the terrain surface (never a sign or banner overhead, never a bank that would swallow a ray started too low); falls back to a ray.</summary>
        private static float PileGround(Vector3 spot)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null) return terrain.SampleHeight(spot) + terrain.transform.position.y;
            return Physics.Raycast(spot + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : spot.y;
        }

        private static readonly Collider[] SpawnOverlap = new Collider[8];

        private void SpawnAtPile(int index)
        {
            Vector3 p = PilePlacement.SlotPosition(index);
            p.y = PileGround(p) + PickupTuning.BoxSize.y * 0.5f + 0.03f;
            if (!Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out RaycastHit groundHit, 3f, ~0, QueryTriggerInteraction.Ignore))
                Debug.LogWarning("[PACKAGE] pile slot " + index + " has NO collider within 3 m below " + p.ToString("F1") + " (terrain sample says " + p.y.ToString("F1") + "): the box will fall");
            else if (index == 5) Debug.Log("[PACKAGE] pile slot 5 stands on " + groundHit.collider.name + " (" + groundHit.collider.GetType().Name + ") layer " + groundHit.collider.gameObject.layer);
            if (groundHit.collider != null && Mathf.Abs(groundHit.point.y - (p.y - PickupTuning.BoxSize.y * 0.5f)) > 0.5f)
                Debug.LogWarning("[PACKAGE] pile slot " + index + " ground collider (" + groundHit.collider.name + ") at y " + groundHit.point.y.ToString("F1") + " disagrees with the terrain sample " + p.y.ToString("F1"));
            Quaternion spawnRot = Quaternion.Euler(0f, new System.Random(index * 7919 + 13).Next(-25, 25), 0f);
            int hits = Physics.OverlapBoxNonAlloc(p, PickupTuning.BoxSize * 0.5f, SpawnOverlap, spawnRot, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hits; h++)
                if (!(SpawnOverlap[h] is TerrainCollider)) Debug.LogWarning("[PACKAGE] pile slot " + index + " spawns inside " + SpawnOverlap[h].name + " (" + SpawnOverlap[h].GetType().Name + ") at " + p.ToString("F1"));
            var rng = new System.Random(index * 7919 + 13);
            NetworkObject nob = Instantiate(_packagePrefab, p, Quaternion.Euler(0f, rng.Next(-25, 25), 0f));
            var package = nob.GetComponent<NetworkedPackage>();
            package.ServerSetIndex(index);
            _networkManager.ServerManager.Spawn(nob);
            _byIndex[index] = package;
            _spawnPos[index] = p;
            _pileCheckAt = Time.time + 4f;
        }

        /// <summary>Server only: tells everyone the goal refused the delivery (rate limited so a parked rig does not spam).</summary>
        public void ServerReportBlocked()
        {
            if (Time.time - _lastBlocked < PickupTuning.BlockedMessageSeconds) return;
            _lastBlocked = Time.time;
            _networkManager.ServerManager.Broadcast(new DeliveryBlockedBroadcast { Missing = (byte)_server.Missing }, false);
        }

        /// <summary>Nearest trailer whose load deck is within <paramref name="maxDistance"/> (m, horizontal, and within 2.5 m vertically) of a world point.</summary>
        public static bool TryNearestDeck(Vector3 world, float maxDistance, out NetworkedTrailer trailer, out float distance)
        {
            trailer = null;
            distance = float.MaxValue;
            var trailers = NetworkedTrailer.All;
            for (int c = 0; c < trailers.Count; c++)
            {
                NetworkedTrailer t = trailers[c];
                if (t == null || t.LoadDeck == null) continue;
                Vector3 local = t.LoadDeck.InverseTransformPoint(world);
                if (Mathf.Abs(local.y - DeckMath.TopY) > 2.5f) continue;
                float d = DeckMath.DistanceToDeck(local);
                if (d < distance) { distance = d; trailer = t; }
            }

            return trailer != null && distance <= maxDistance;
        }

        private static readonly List<Vector3> PreviewOccupied = new List<Vector3>();

        /// <summary>Where the next carried package would sit on the deck (world point, any machine; presentation only: the highlight shown while carrying near the trailer).</summary>
        public static Vector3 PreviewSlot(NetworkedTrailer trailer, NetworkedPackage carried)
        {
            Transform t = trailer.LoadDeck;
            PreviewOccupied.Clear();
            var all = NetworkedPackage.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkedPackage other = all[i];
                if (other == null || other == carried || !other.IsSpawned || other.IsCarried) continue;
                Vector3 local = t.InverseTransformPoint(other.transform.position);
                if (DeckMath.OnDeck(local, 0.1f)) PreviewOccupied.Add(local);
            }

            int slot = DeckMath.FreeSlot(PreviewOccupied, PickupTuning.BoxSize.y);
            return t.TransformPoint(DeckMath.SlotCentre(slot, PickupTuning.BoxSize.y));
        }

        /// <summary>Server only: puts a package on the first free slot of a trailer deck, moving with the trailer. Called when a carrier loads and by the test hook.</summary>
        public void ServerLoadOntoDeck(NetworkedPackage package, NetworkedTrailer trailer)
        {
            Transform t = trailer.LoadDeck;
            _occupied.Clear();
            for (int i = 0; i < _byIndex.Length; i++)
            {
                NetworkedPackage other = _byIndex[i];
                if (other == null || other == package || other.IsCarried) continue;
                Vector3 local = t.InverseTransformPoint(other.Body.position);
                if (DeckMath.OnDeck(local, 0.1f)) _occupied.Add(local);
            }

            int slot = DeckMath.FreeSlot(_occupied, PickupTuning.BoxSize.y);
            Vector3 position = t.TransformPoint(DeckMath.SlotCentre(slot, PickupTuning.BoxSize.y));
            var rng = new System.Random(package.Index * 31 + slot);
            Quaternion rotation = t.rotation * Quaternion.Euler(0f, rng.Next(-12, 13), 0f);
            package.ServerPlace(position, rotation, trailer.Vehicle.Body.GetPointVelocity(position));
            Debug.Log(string.Format("[PACKAGE] package {0} ({1}) put on the deck, slot {2}", package.Index, LevelContext.Current.CheckpointNames[package.Camp], slot));
        }

        private struct DeckPose { public int Index; public Vector3 Local; public Quaternion Rotation; }
        private readonly List<DeckPose> _warpHeld = new List<DeckPose>();

        /// <summary>Server only: before a recovery warp, remembers where every counted package sits in the trailer's deck space.</summary>
        public void ServerBeginWarp(NetworkedTrailer trailer)
        {
            _warpHeld.Clear();
            if (_networkManager == null || !_networkManager.IsServerStarted || trailer == null || trailer.LoadDeck == null) return;
            Transform t = trailer.LoadDeck;
            for (int i = 0; i < _byIndex.Length; i++)
            {
                NetworkedPackage p = _byIndex[i];
                if (p == null || !p.IsSpawned || p.IsCarried || !_server.Has(i)) continue;
                _warpHeld.Add(new DeckPose { Index = i, Local = t.InverseTransformPoint(p.Body.position), Rotation = Quaternion.Inverse(t.rotation) * p.Body.rotation });
            }
        }

        /// <summary>Server only: after the warp, re-seats the remembered packages on the moved deck, at rest, so progress survives (the crate pays the penalty, not the package count).</summary>
        public void ServerEndWarp(NetworkedTrailer trailer)
        {
            if (trailer == null || trailer.LoadDeck == null) { _warpHeld.Clear(); return; }
            Transform t = trailer.LoadDeck;
            for (int k = 0; k < _warpHeld.Count; k++)
            {
                DeckPose d = _warpHeld[k];
                NetworkedPackage p = _byIndex[d.Index];
                if (p == null || !p.IsSpawned) continue;
                p.ServerPlace(t.TransformPoint(d.Local), t.rotation * d.Rotation, Vector3.zero);
                _deckSince[d.Index] = Time.time;
            }

            if (_warpHeld.Count > 0) Debug.Log("[PACKAGE] recovery warp: re-seated " + _warpHeld.Count + " package(s) on the deck");
            _warpHeld.Clear();
        }

        private void OnPostTick()
        {
            if (!_networkManager.IsServerStarted) return;
            _acc += (float)_networkManager.TimeManager.TickDelta;
            if (_acc < PickupTuning.CheckInterval) return;
            float dt = _acc;
            _acc = 0f;
            if (_active)
            {
                CheckDeck();
                if (NetworkedPackageTestHooks.AutoLoad) AutoLoad(dt);
            }

            CheckLost();
            if (_pileCheckAt > 0f && Time.time >= _pileCheckAt)
            {
                _pileCheckAt = -1f;
                float worst = 0f; int worstIndex = -1;
                for (int i = 0; i < _byIndex.Length; i++)
                {
                    if (_byIndex[i] == null || _byIndex[i].IsCarried) continue;
                    float drift = (_byIndex[i].Body.position - _spawnPos[i]).magnitude;
                    if (drift > worst) { worst = drift; worstIndex = i; }
                }
                Debug.Log("[PACKAGE] piles settled: worst drift from the spawn spot " + worst.ToString("F2") + " m (package " + worstIndex + (worstIndex >= 0 ? " now at " + _byIndex[worstIndex].Body.position.ToString("F1") + ", spawned at " + _spawnPos[worstIndex].ToString("F1") : string.Empty) + ")" + (worst > 0.6f ? " (WARNING: a package was pushed away; check the pile spot for static colliders)" : string.Empty));
            }
        }

        // ---- -looptest (test hook): real pick up + load of package 0, then the host fills the deck, warps the rig to the goal and lets the real delivery rule finish the run
        private int _loopStep;
        private float _loopAt;

        private int _recStep;
        private float _recAt;
        private int _recBefore;

        /// <summary><c>-recovertest</c>: loads 6 packages on the deck, unstick-warps the rig (a manual recovery with penalty), logs the deck count before/after.</summary>
        private void RecoverTest()
        {
            if (_recStep >= 5 || Time.time < _recAt || NetworkedVehicle.All.Count == 0 || NetworkedTrailer.All.Count == 0) return;
            if (_recStep == 0) { _recAt = Time.time + 8f; _recStep = 1; return; }
            NetworkedTrailer deck = NetworkedTrailer.All[0];
            if (_recStep == 1)
            {
                int n = 0;
                for (int i = 0; i < _byIndex.Length && n < 6; i++)
                {
                    NetworkedPackage p = _byIndex[i];
                    if (p != null && p.IsSpawned && !p.IsCarried && !_server.Has(i)) { ServerLoadOntoDeck(p, deck); n++; }
                }

                _recStep = 2; _recAt = Time.time + 3f;
            }
            else if (_recStep == 2)
            {
                _recBefore = _server.Count;
                Debug.Log("[PACKAGE] -recovertest: BEFORE warp " + _recBefore + " on the deck");
                NetworkedVehicle.All[0].ServerWarpTo(new CheckpointPose(LevelContext.Current.Checkpoints[1] + Vector3.up, Quaternion.identity, 0f, false));
                _recStep = 3; _recAt = Time.time + 4f;
            }
            else
            {
                Debug.Log("[PACKAGE] -recovertest: AFTER warp " + _server.Count + " on the deck (before " + _recBefore + ") " + (_server.Count == _recBefore ? "PASS" : "FAIL"));
                _recStep = 5;
            }
        }

        /// <summary>Harness (host only): every package that is not carried goes onto the first trailer's deck (a run arriving at the river with a full load).</summary>
        public void ServerLoadAllOntoDeck()
        {
            if (NetworkedTrailer.All.Count == 0) return;
            for (int i = 0; i < _byIndex.Length; i++)
            {
                NetworkedPackage p = _byIndex[i];
                if (p != null && p.IsSpawned && !p.IsCarried && !_server.Has(i)) ServerLoadOntoDeck(p, NetworkedTrailer.All[0]);
            }
        }

        private bool _shotsLoaded;

        /// <summary><c>-pkgshots</c>: loads six packages onto the deck once, 8 s in.</summary>
        private void PkgShotsLoad()
        {
            if (_shotsLoaded || Time.time < 8f || NetworkedTrailer.All.Count == 0) return;
            _shotsLoaded = true;
            int n = 0;
            for (int i = 0; i < _byIndex.Length && n < 6; i++)
            {
                NetworkedPackage p = _byIndex[i];
                if (p != null && p.IsSpawned && !p.IsCarried && !_server.Has(i)) { ServerLoadOntoDeck(p, NetworkedTrailer.All[0]); n++; }
            }
        }

        private void Update()
        {
            if (NetworkedPackageTestHooks.PkgShots && _networkManager != null && _networkManager.IsServerStarted) PkgShotsLoad();
            if (NetworkedPackageTestHooks.RecoverTest && _networkManager != null && _networkManager.IsServerStarted) RecoverTest();
            if (!NetworkedPackageTestHooks.LoopTest || _networkManager == null || !_networkManager.IsServerStarted || _loopStep >= 4) return;
            if (_loopStep == 0)
            {
                if (_server.Count < 1) return;
                NetworkedPackageTestHooks.LoopHandOver = true;
                _loopStep = 1;
                _loopAt = Time.time + 2.5f; // time for the stills of the first load
                return;
            }

            if (Time.time < _loopAt) return;
            if (_loopStep == 1)
            {
                if (NetworkedVehicle.All.Count > 0) NetworkedVehicle.All[0].DevWarpTo(LevelContext.Current.DeliveryZone + new Vector3(0f, 1f, -3.5f), 180f);
                _loopStep = 2;
                _loopAt = Time.time + 2.5f;
            }
            else if (_loopStep == 2)
            {
                NetworkedTrailer deck = NetworkedTrailer.All.Count > 0 ? NetworkedTrailer.All[0] : null;
                for (int i = 0; i < _byIndex.Length && deck != null; i++)
                {
                    NetworkedPackage package = _byIndex[i];
                    if (package != null && package.IsSpawned && !package.IsCarried && !_server.Has(i)) ServerLoadOntoDeck(package, deck);
                }

                _loopStep = 3;
                _loopAt = Time.time + 3f;
            }
            else
            {
                Debug.Log("[PACKAGE] -looptest: " + _server.Count + "/" + PickupTuning.Total + " on the deck at the goal");
                if (NetworkedPlayer.ServerAll.Count > 0 && NetworkedVehicle.All.Count > 0)
                    NetworkedPlayer.ServerAll[0].DevTeleport(NetworkedVehicle.All[0].transform.position + new Vector3(-6f, 0f, 14f));
                _loopStep = 4;
            }
        }

        private void CheckDeck()
        {
            float now = Time.time;
            int last = int.MinValue;
            for (int i = 0; i < _byIndex.Length; i++)
            {
                NetworkedPackage package = _byIndex[i];
                if (package == null || !package.IsSpawned) continue;
                bool on = false;
                if (!package.IsCarried)
                {
                    float margin = _server.Has(i) ? 0.2f : 0f; // hysteresis: a package must clearly leave the deck to be uncounted
                    var trailers = NetworkedTrailer.All;
                    for (int c = 0; c < trailers.Count && !on; c++)
                    {
                        NetworkedTrailer t = trailers[c];
                        if (t == null || t.LoadDeck == null) continue;
                        on = DeckMath.OnDeck(t.LoadDeck.InverseTransformPoint(package.Body.position), margin);
                    }
                }

                if (on)
                {
                    if (_deckSince[i] < 0f) _deckSince[i] = now;
                    if (!_server.Has(i) && now - _deckSince[i] >= PickupTuning.DeckSettleSeconds && _server.Set(i, true))
                    {
                        last = i;
                        Debug.Log(string.Format("[PACKAGE] on the deck {0}/{1}: package {2} ({3})", _server.Count, PickupTuning.Total, i, LevelContext.Current.CheckpointNames[package.Camp]));
                    }
                }
                else
                {
                    _deckSince[i] = -1f;
                    if (_server.Set(i, false))
                    {
                        last = package != null && package.IsCarried ? PackageProgress.Reset : PackageProgress.LostFromDeck;
                        Debug.Log(string.Format("[PACKAGE] package {0} left the deck ({1}/{2})", i, _server.Count, PickupTuning.Total));
                    }
                }
            }

            if (last != int.MinValue) Sync(last);
        }

        private void CheckLost()
        {
            float now = Time.time;
            for (int i = 0; i < _byIndex.Length; i++)
            {
                NetworkedPackage package = _byIndex[i];
                if (package == null || !package.IsSpawned || package.IsCarried) { _lostSince[i] = -1f; continue; }
                Vector3 p = package.Body.position;
                bool lost = float.IsNaN(p.x + p.y + p.z) || PilePlacement.IsLost(p);
                if (!lost) { _lostSince[i] = -1f; continue; }
                if (_lostSince[i] < 0f) { _lostSince[i] = now; continue; }
                if (now - _lostSince[i] < PickupTuning.RespawnSeconds) continue;
                _lostSince[i] = -1f;
                Vector3 pile = PilePlacement.SlotPosition(i);
                pile.y = PileGround(pile) + PickupTuning.BoxSize.y * 0.5f + 0.03f;
                package.ServerPlace(pile, Quaternion.identity, Vector3.zero);
                Debug.Log("[PACKAGE] package " + i + " was lost and is back at the " + LevelContext.Current.CheckpointNames[package.Camp] + " pile");
            }
        }

        /// <summary>Test hook only (<c>-autoload</c>): a car idling at a camp gets that camp's packages put on its trailer by the host.</summary>
        private void AutoLoad(float dt)
        {
            Vector3[] points = LevelContext.Current.Checkpoints;
            float radiusSq = LevelContext.Current.PickupRadius * LevelContext.Current.PickupRadius;
            for (int camp = 0; camp < points.Length; camp++)
            {
                bool inside = false;
                float speed = float.MaxValue;
                NetworkedTrailer trailer = null;
                var cars = NetworkedVehicle.All;
                for (int c = 0; c < cars.Count; c++)
                {
                    NetworkedVehicle car = cars[c];
                    if (car == null || !car.IsSpawned || car.Vehicle == null) continue;
                    Vector3 p = car.Vehicle.Body.position;
                    float dx = p.x - points[camp].x, dz = p.z - points[camp].z;
                    if (dx * dx + dz * dz > radiusSq || Mathf.Abs(p.y - points[camp].y) > PickupTuning.MaxHeightDelta) continue;
                    inside = true;
                    trailer = car.Trailer;
                    speed = Mathf.Min(speed, car.Vehicle.Body.linearVelocity.magnitude);
                }

                if (!_dwell[camp].Step(inside, speed, dt) || trailer == null) continue;
                Debug.Log("[PACKAGE] -autoload test hook: loading the " + LevelContext.Current.CheckpointNames[camp] + " packages");
                for (int k = 0; k < PickupTuning.PerCamp[camp]; k++)
                {
                    NetworkedPackage package = _byIndex[PickupTuning.FirstOfCamp(camp) + k];
                    if (package != null && package.IsSpawned && !package.IsCarried && !_server.Has(package.Index)) ServerLoadOntoDeck(package, trailer);
                }
            }
        }

        private void Sync(int last) => _networkManager.ServerManager.Broadcast(new PackagesBroadcast { Mask = (ushort)_server.Mask, Last = (sbyte)last }, false);

        private void OnPackages(PackagesBroadcast message, Channel channel)
        {
            _client.Mask = message.Mask;
            PackageEvents.Changed.Raise(new PackageProgress(_client.Count, PickupTuning.Total, _client.Mask, message.Last));
        }

        private static void OnBlocked(DeliveryBlockedBroadcast message, Channel channel) => PackageEvents.DeliveryBlocked.Raise(message.Missing);
    }
}
