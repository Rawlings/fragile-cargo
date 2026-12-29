using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Managing;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Headless acceptance probe for -smoke N. Waits for a vehicle to go live (client: its own car; server: any car),
    /// runs N seconds, prints one machine-readable line per process starting with "[NETSMOKE]", and exits with
    /// 0 = looks healthy, 1 = unhealthy, 2 = no vehicle ever appeared. Phase 0's measurement harness (P0-3) builds on this.
    /// </summary>
    public sealed class NetSmokeRun : MonoBehaviour
    {
        /// <summary>Counts the car body's contacts with static colliders (scenery, bridges, trees): the run log's collision census.</summary>
        private sealed class CollisionCensus : MonoBehaviour
        {
            public int StaticContacts, DynamicContacts, Hard, HitLogs;
            public readonly Dictionary<string, int> ByName = new Dictionary<string, int>();

            private void OnCollisionEnter(Collision c)
            {
                if (c.rigidbody != null) { DynamicContacts++; return; }
                StaticContacts++;
                if (c.impulse.magnitude > 400f) Hard++;
                if (c.impulse.magnitude > 150f && HitLogs++ < 40)
                {
                    Bounds b = c.collider.bounds;
                    Debug.Log(string.Format("[HIT] t={0:F1} impulse={1:F0} collider={2} layer={3} center=({4:F1},{5:F1},{6:F1}) size=({7:F1},{8:F1},{9:F1}) car=({10:F1},{11:F1},{12:F1})", Time.realtimeSinceStartup, c.impulse.magnitude, c.collider.name, c.gameObject.layer,
                        b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, transform.position.x, transform.position.y, transform.position.z));
                }
                string key = c.collider.name;
                ByName.TryGetValue(key, out int n);
                ByName[key] = n + 1;
            }

            public string Summary()
            {
                var list = new List<KeyValuePair<string, int>>(ByName);
                list.Sort((a, b) => b.Value.CompareTo(a.Value));
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < list.Count && i < 6; i++) sb.Append(i > 0 ? "," : "").Append(list[i].Key.Replace(' ', '_')).Append(':').Append(list[i].Value);
                return string.Format("census staticContacts={0} hard={1} dynamicContacts={2} top=[{3}]", StaticContacts, Hard, DynamicContacts, sb);
            }
        }

        private CollisionCensus _census;
        private float _verdictAt = -1f;
        private float _routeProgressLogAt;
        [SerializeField] private NetSession _session;
        [SerializeField] private float _timeoutSeconds = 90f;

        private NetworkedVehicle _watched;
        private float _statsClearAt = -1f;
        private readonly bool _slapsiteRun = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-slapsite") >= 0;
        private float _liveAt = -1f;
        private int _gcStart;
        private long _lastHeap, _allocBytes, _maxFrameAlloc;
        private float _startedAt;
        private float _maxSpeed;
        private float _distance;
        private Vector3 _lastPosition;
        private bool _done;
        private bool _began;
        private bool _lastFinite = true;
        private float _lastUpDot = 1f;
        private float _nextWaitLog;
        private float _nextRemotePoll;
        private readonly Dictionary<int, Vector3> _remoteStart = new Dictionary<int, Vector3>();
        private float _remoteMoved;
        private readonly ReconcileStats _physicsMs = new ReconcileStats();
        private readonly ReconcileStats _tickMs = new ReconcileStats();
        private int _lastGen0;
        private readonly System.Diagnostics.Stopwatch _physicsWatch = new System.Diagnostics.Stopwatch();
        private readonly System.Diagnostics.Stopwatch _tickWatch = new System.Diagnostics.Stopwatch();
        private bool _timingHooked;
        private int _hudCrates;
        private NetworkedTrailer _trailer;
        private NetworkedCrate _crate;
        private bool _crateSeen, _trailerSeen;
        private int _trailerUnmatched, _trailerCount;
        private int _crateEvents;
        private float _crateIntegrity = -1f;
        private int _impactsFired;
        private float _nextCratesSnapshot;
        private readonly System.Collections.Generic.HashSet<int> _impactSubscribed = new System.Collections.Generic.HashSet<int>();
        private readonly System.Collections.Generic.List<float> _impulses = new System.Collections.Generic.List<float>();
        private string _allCrates = "";
        private readonly Dictionary<int, string> _crateSnapshots = new Dictionary<int, string>();
        private float _nextCargoPoll;
        private NetworkedBarge _barge;
        private float _minY = float.MaxValue;
        private bool _plankRequested;
        private float _nextPlankTry;
        private RunDirector _director;
        private FragileCargo.Core.Events.RunResult? _runResult;
        private float _plankLoadMax;
        private float _restartAt = -1f, _restartCheckAt = -1f;
        private bool _restartIssued;
        private FragileCargo.Core.Events.RunResult? _capturedVerdict;
        private int _capturedPlanks = -1, _capturedPlankBroken;
        private int _restartsSeen;
        private float _restartIntegrity = -1f, _restartCarZ = float.NaN;
        private int _packagesAtVerdict = -1;
        private float _nextCreekTry;
        private static readonly float[] ImpactTimes = { 3f, 6f, 9f };

        private void Start()
        {
            _startedAt = Time.realtimeSinceStartup;
            NetworkedVehicle.LocalOwnerStarted += OnLocalOwner;
            NetworkedSupport.LocalReady += OnSupportReady;
            NetworkEvents.LocalCrateStarted += _ => _hudCrates++;
            NetworkEvents.RunFinished += r =>
            {
                _runResult = r;
                _verdictAt = Time.realtimeSinceStartup;
                if (PickupManager.Instance != null) _packagesAtVerdict = PickupManager.Instance.Count;
            };
            NetworkEvents.RunRestarted += _ => { _restartsSeen++; _restartCheckAt = Time.realtimeSinceStartup + 1.5f; };
        }

        private void OnDestroy()
        {
            NetworkedVehicle.LocalOwnerStarted -= OnLocalOwner;
            NetworkedSupport.LocalReady -= OnSupportReady;
        }

        private NetworkedSupport _support;

        private void OnSupportReady(NetworkedSupport support)
        {
            _support = support;
            if (_watched == null && support.Car != null) Begin(support.Car); // a rider watches the car it rides
        }

        private void OnLocalOwner(NetworkedVehicle v)
        {
            if (_watched == null) Begin(v);
        }

        private void Begin(NetworkedVehicle v)
        {
            _watched = v;
            _began = true;
            _liveAt = Time.realtimeSinceStartup;
            _gcStart = System.GC.CollectionCount(0);
            _lastHeap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            _lastPosition = v.Vehicle.Body.position;
            _census = v.Vehicle.Body.gameObject.AddComponent<CollisionCensus>();
            HookTiming(_session.Manager);
        }

        private void Update()
        {
            if (_done || _session == null || _session.Options.SmokeSeconds <= 0f) return;
            NetworkManager nm = _session.Manager;
            float now = Time.realtimeSinceStartup;

            // Dedicated server has no owned car: watch the first vehicle that is simulating.
            if (_watched == null && nm != null && nm.IsServerStarted && !nm.IsClientStarted)
            {
                foreach (var nob in nm.ServerManager.Objects.Spawned.Values)
                {
                    var v = nob.GetComponent<NetworkedVehicle>();
                    if (v != null && v.IsSimulating) { Begin(v); break; }
                }
            }

            // Restart test: three seconds after the verdict the host asks for a fresh run; everyone then checks the crate was repaired and the car is back at the start.
            if (_session.Options.RestartTest && nm.IsServerStarted)
            {
                if (_director == null) _director = FindFirstObjectByType<RunDirector>();
                if (!_restartIssued && _director != null && _director.Finished)
                {
                    // A restart clears the verdict and the planks, so keep what the report's run checks need.
                    if (!_capturedVerdict.HasValue)
                    {
                        if (PickupManager.Instance != null) _packagesAtVerdict = PickupManager.Instance.Count;
                        _capturedVerdict = _director.Verdict;
                        _capturedPlanks = NetworkedPlank.All.Count;
                        _capturedPlankBroken = 0;
                        foreach (NetworkedPlank plank in NetworkedPlank.All) if (plank.Plank.State.Broken) _capturedPlankBroken++;
                    }

                    if (_restartAt < 0f) _restartAt = now + 3f;
                    else if (now >= _restartAt)
                    {
                        _restartIssued = _director.ServerRestart();
                        Debug.Log("[RESTART] issued=" + _restartIssued);
                    }
                }
            }

            if (_restartCheckAt > 0f && now >= _restartCheckAt)
            {
                _restartCheckAt = -1f;
                if (_watched != null && _watched.CargoCrate != null) _restartIntegrity = _watched.CargoCrate.Crate.Integrity;
                else if (NetworkedCrate.All.Count > 0) _restartIntegrity = NetworkedCrate.All[NetworkedCrate.All.Count - 1].Crate.Integrity;
                if (_watched != null) _restartCarZ = _watched.Vehicle.Body.position.z;
                Debug.Log(string.Format("[RESTART] seen={0} integrity={1:F1} carZ={2:F1}", _restartsSeen, _restartIntegrity, _restartCarZ));
            }

            // The car vanished after being live (its owner disconnected): report what we saw instead of waiting forever.
            if (_began && _watched == null)
            {
                Report();
                return;
            }

            if (_watched == null)
            {
                if (now >= _nextWaitLog && nm != null)
                {
                    _nextWaitLog = now + 5f;
                    Debug.Log(string.Format("[NETSMOKE] waiting for a vehicle: serverStarted={0} clientStarted={1} spawnedObjects={2}",
                        nm.IsServerStarted, nm.IsClientStarted, nm.IsServerStarted ? nm.ServerManager.Objects.Spawned.Count : -1));
                }

                if (now - _startedAt > _timeoutSeconds) Finish(2, "no vehicle appeared");
                return;
            }

            PollRemoteCars(nm, now);
            PollCargo(nm, now);
            foreach (NetworkedPlank plank in NetworkedPlank.All) _plankLoadMax = Mathf.Max(_plankLoadMax, plank.Plank.LastLoad);
            // The broken creek bridge (Crossings): a boarding bot with a plank asker asks every few seconds while the car is within reach of it,
            // until a plank exists near it. (A no-op while the level has no plank anchors there.)
            if (_session.Options.PlacePlank && (_session.Options.AutoBoard || _support != null) && nm.IsClientStarted && now >= _nextCreekTry && NearBrokenCrossing(_watched.Vehicle.Body.position, 30f, out Vector2 creek)
                && !HasPlankNear(creek, 14f))
            {
                _nextCreekTry = now + 3f;
                Debug.Log(string.Format("[NETSMOKE] creek plank request at {0:F0}s near {1}", now - _liveAt, creek));
                if (_support != null) _support.RequestPlank();
                else
                {
                    var creekPlacer = _watched.GetComponent<PlankPlacer>();
                    if (creekPlacer != null) creekPlacer.RequestAhead();
                }
            }

            if (_session.Options.PlacePlank && nm.IsClientStarted && now - _liveAt >= _session.Options.PlankDelay && now >= _nextPlankTry
                && (!_plankRequested || ((_session.Options.AutoBoard || _support != null) && !HasPlankBelowZ(FragileCargo.Core.Level.AmazonLayout.HarborDockZ))))
            {
                // A boarding bot may ask before the barge has docked (no anchors in reach yet), so it keeps asking until a plank exists.
                _plankRequested = true;
                _nextPlankTry = now + 3f;
                if (_barge == null) _barge = FindFirstObjectByType<NetworkedBarge>();
                Debug.Log(string.Format("[NETSMOKE] plank request at {0:F0}s: car={1} fwd={2} barge={3}", now - _liveAt, _watched.transform.position, _watched.transform.forward, _barge != null ? _barge.transform.position.ToString() : "none"));
                if (_support != null) _support.RequestPlank(); // a rider asks the host through its own seat
                else
                {
                    var placer = _watched.GetComponent<PlankPlacer>();
                    if (placer != null) placer.RequestAhead();
                }
            }

            Vector3 p = _watched.Vehicle.Body.position;
            _minY = Mathf.Min(_minY, p.y);
            float step = Vector3.Distance(p, _lastPosition);
            _distance += step;
            _lastPosition = p;
            if (_slapsiteRun && step > 100f && _statsClearAt == -1f && now - _liveAt > 1f) _statsClearAt = now + 3f;   // GATEFIX: the harness warp is a teleport: score prediction once it has settled, not through the jump
            if (_statsClearAt >= 0f && now >= _statsClearAt)
            {
                _statsClearAt = -2f;
                _watched.Stats.Clear();
                if (_trailer != null) { _trailer.PositionStats.Clear(); _trailer.AngleStats.Clear(); }
                if (_crate != null) _crate.PositionStats.Clear();
                Debug.Log("[SMOKESTATS] prediction stats restarted after the harness warp settled");
            }

            _maxSpeed = Mathf.Max(_maxSpeed, _watched.Vehicle.Telemetry.Speed);
            _lastFinite = _watched.Vehicle.Telemetry.IsFinite;
            _lastUpDot = _watched.Vehicle.Telemetry.UpDot;

            long heap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(); // growth between frames = allocation (a collection only lowers it)
            if (heap > _lastHeap)
            {
                _allocBytes += heap - _lastHeap;
                if (heap - _lastHeap > _maxFrameAlloc) _maxFrameAlloc = heap - _lastHeap;
                if (heap - _lastHeap > 128 * 1024) Debug.Log(string.Format("[ALLOC] frame +{0:F0} KB at t={1:F1}s heap={2:F0} KB gen0={3}", (heap - _lastHeap) / 1024f, now - _liveAt, heap / 1024f, System.GC.CollectionCount(0)));
            }

            _lastHeap = heap;
            if (_watched.Vehicle.Telemetry.Speed < 0.3f && now - _liveAt > 20f && now >= _censusAt && _censusLogs < 3)
            {
                _censusAt = now + 8f;
                _censusLogs++;
                StuckCensus(_watched.Vehicle.Body.position, "car");
                if (_trailer != null) StuckCensus(_trailer.transform.position, "trailer");
            }

            if (now >= _routeProgressLogAt)
            {
                _routeProgressLogAt = now + 30f;
                Debug.Log(string.Format("[ROUTE] t={0:F0}s pos=({1:F0},{2:F0},{3:F0}) speed={4:F1} packages={5} recoveries={6} contacts={7}", now - _liveAt, p.x, p.y, p.z, _watched.Vehicle.Telemetry.Speed,
                    PickupManager.Instance != null ? PickupManager.Instance.Count : -1, NetworkedVehicle.RespawnCount, _census != null ? _census.StaticContacts : -1));
            }

            // A full run ends a few seconds after the verdict (the budget in --seconds is only an upper bound); a restart test needs the time after it.
            bool fullRunClient = nm.IsClientStarted && !nm.IsServerStarted && !_session.Options.RestartTest && _session.Options.AutoBoard;
            if (fullRunClient && _verdictAt > 0f && now - _verdictAt >= 6f) Report();
            if (now - _liveAt >= _session.Options.SmokeSeconds) Report();
        }

        private float _censusAt;
        private int _censusLogs;

        /// <summary>Logs every collider within 4 m of a stuck body (name, layer, trigger, centre, size): the root cause of a wedge.</summary>
        private static void StuckCensus(Vector3 at, string label)
        {
            Collider[] hits = Physics.OverlapSphere(at, 4f, ~0, QueryTriggerInteraction.Ignore);
            Debug.Log(string.Format("[STUCK] {0} at ({1:F1},{2:F1},{3:F1}) colliders within 4 m: {4}", label, at.x, at.y, at.z, hits.Length));
            for (int i = 0; i < hits.Length && i < 30; i++)
            {
                Bounds b = hits[i].bounds;
                Debug.Log(string.Format("[STUCK]   {0} type={1} layer={2} center=({3:F1},{4:F1},{5:F1}) size=({6:F1},{7:F1},{8:F1}) dist={9:F1}", hits[i].name, hits[i].GetType().Name, hits[i].gameObject.layer,
                    b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, Vector3.Distance(b.center, at)));
            }
        }

        private static bool NearBrokenCrossing(Vector3 p, float radius, out Vector2 center)
        {
            foreach (FragileCargo.Core.Level.TrackCrossing c in FragileCargo.Core.Level.LevelContext.Current.Crossings)
            {
                if (!c.Broken || Vector2.Distance(new Vector2(p.x, p.z), c.Center) > radius) continue;
                center = c.Center;
                return true;
            }

            center = Vector2.zero;
            return false;
        }

        private static bool HasPlankNear(Vector2 center, float radius)
        {
            foreach (NetworkedPlank plank in NetworkedPlank.All)
                if (plank != null && Vector2.Distance(new Vector2(plank.transform.position.x, plank.transform.position.z), center) <= radius) return true;
            return false;
        }

        private static bool HasPlankBelowZ(float z)
        {
            foreach (NetworkedPlank plank in NetworkedPlank.All) if (plank != null && plank.transform.position.z < z) return true;
            return false;
        }

        // Cost of one network tick: the physics step FishNet runs (Pre/PostPhysicsSimulation) and the whole tick (Pre/PostTick:
        // input, replicates, physics, reconcile creation). Reconcile replays on clients are NOT included in either figure.
        private void HookTiming(NetworkManager nm)
        {
            if (_timingHooked || nm == null) return;
            _timingHooked = true;
            nm.TimeManager.OnPrePhysicsSimulation += _ => _physicsWatch.Restart();
            nm.TimeManager.OnPostPhysicsSimulation += _ => { if (_physicsWatch.IsRunning) { _physicsMs.Record((float)_physicsWatch.Elapsed.TotalMilliseconds); _physicsWatch.Reset(); } };
            nm.TimeManager.OnPreTick += () => _tickWatch.Restart();
            nm.TimeManager.OnPostTick += () =>
            {
                if (!_tickWatch.IsRunning) return;
                float ms = (float)_tickWatch.Elapsed.TotalMilliseconds;
                _tickMs.Record(ms);
                _tickWatch.Reset();
                int gen0 = System.GC.CollectionCount(0);
                if (ms > 4f) Debug.Log(string.Format("[TICKSPIKE] {0:F1} ms at t={1:F1}s gen0 +{2} since last spike check", ms, Time.realtimeSinceStartup - _liveAt, gen0 - _lastGen0));
                _lastGen0 = gen0;
            };
        }

        // Spectator view: other players' cars on a client arrive through forwarded state; make sure they exist and move.
        private void PollRemoteCars(NetworkManager nm, float now)
        {
            if (now < _nextRemotePoll || !nm.IsClientStarted || nm.IsServerStarted) return;
            _nextRemotePoll = now + 0.5f;
            foreach (var pair in nm.ClientManager.Objects.Spawned)
            {
                var v = pair.Value.GetComponent<NetworkedVehicle>();
                if (v == null || v.IsOwner) continue;
                Vector3 pos = v.Vehicle.Body.position;
                if (!_remoteStart.TryGetValue(pair.Key, out Vector3 start)) _remoteStart[pair.Key] = pos;
                else _remoteMoved = Mathf.Max(_remoteMoved, Vector3.Distance(start, pos));
            }
        }

        // Finds this machine's copy of the trailer and crate, counts crate damage events, and (server, -crateimpacts) injects impacts.
        private void PollCargo(NetworkManager nm, float now)
        {
            if (_crate == null || _trailer == null)
            {
                if (now < _nextCargoPoll) return;
                _nextCargoPoll = now + 0.5f;
                // Several players each have their own cargo: take the trailer and crate nearest to the car being watched.
                var objects = nm.IsServerStarted ? nm.ServerManager.Objects.Spawned : nm.ClientManager.Objects.Spawned;
                Vector3 carPosition = _watched.Vehicle.Body.position;
                float bestTrailer = float.MaxValue, bestCrate = float.MaxValue;
                NetworkedTrailer trailer = null;
                NetworkedCrate crate = null;
                foreach (var pair in objects)
                {
                    float d = Vector3.Distance(pair.Value.transform.position, carPosition);
                    var t = pair.Value.GetComponent<NetworkedTrailer>();
                    if (t != null && d < bestTrailer) { bestTrailer = d; trailer = t; }
                    var c = pair.Value.GetComponent<NetworkedCrate>();
                    if (c != null && d < bestCrate) { bestCrate = d; crate = c; }
                }

                // Own cargo spawns ~5.5 m behind the car; anything further is another player's (our own may not have arrived yet).
                if (trailer == null || crate == null || bestTrailer > 9f || bestCrate > 9f) return;
                _trailer = trailer;
                _trailerSeen = true;
                _crate = crate;
                _crateSeen = true;
                _crate.Crate.Damaged.Subscribe(OnCrateDamaged);
                return;
            }

            _crateIntegrity = _crate.Crate.Integrity;
            if (_trailer != null) { _trailerCount = _trailer.PositionStats.Count; _trailerUnmatched = _trailer.PositionStats.Unmatched; }
            if (!nm.IsServerStarted) return;

            // Server: inject scripted impacts into EVERY crate (one per player) and keep a snapshot of all of them for the report,
            // because the objects are destroyed before the report prints when the clients disconnect.
            if (_session.Options.CrateImpacts && _impactsFired < ImpactTimes.Length && now - _liveAt >= ImpactTimes[_impactsFired])
            {
                _impactsFired++;
                foreach (var nob in nm.ServerManager.Objects.Spawned.Values)
                {
                    var c = nob.GetComponent<NetworkedCrate>();
                    if (c != null) c.Crate.ApplyImpact(400f);
                }
            }

            if (now >= _nextCratesSnapshot)
            {
                _nextCratesSnapshot = now + 0.25f;
                foreach (var pair in nm.ServerManager.Objects.Spawned)
                {
                    var c = pair.Value.GetComponent<NetworkedCrate>();
                    if (c != null && _impactSubscribed.Add(pair.Key)) c.Crate.ImpactSeen.Subscribe(i => { if (i > 5f) _impulses.Add(i); });
                    if (c != null) _crateSnapshots[pair.Key] = c.Crate.DamageTicks + ":" + c.Crate.Integrity.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + ";";
                }

                _allCrates = string.Concat(_crateSnapshots.Values);
            }
        }

        /// <summary>Wall clock shared by every process on this machine, so the runner can tell a missed crate hit from one that landed after a client had already reported.</summary>
        private static string UtcSeconds() => (System.DateTime.UtcNow - System.DateTime.UnixEpoch).TotalSeconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

        private void OnCrateDamaged(FragileCargo.CargoSystem.CrateDamage d)
        {
            _crateEvents++;
            Debug.Log(string.Format("[CRATE] t={0:F1}s damage={1:F1} impulse={2:F0} after={3:F1} utc={4}", Time.realtimeSinceStartup - _liveAt, d.Damage, d.Impulse, d.IntegrityAfter, UtcSeconds()));
        }

        private string CargoSummary(bool client)
        {
            string crate = !_crateSeen ? "crate=none" : string.Format("hudCrates=" + _hudCrates + " crateEvents={0} crateIntegrity={1:F1} allCrates={2}", _crateEvents, _crateIntegrity, _allCrates);
            if (!client || _trailer == null) return crate + (!_trailerSeen ? " trailer=none" : " trailer=(server)");
            ReconcileStats p = _trailer.PositionStats, a = _trailer.AngleStats;
            return string.Format("{0} hitched={1} trailerReconciles={9} unmatched={10} trailerPos p95={2:F3} p99={3:F3} max={4:F3}m trailerAngle p95={5:F2} p99={6:F2} max={7:F2}deg crateErr p99={8:F3}m",
                crate, _trailer.IsHitched, p.Percentile(0.95f), p.Percentile(0.99f), p.Max, a.Percentile(0.95f), a.Percentile(0.99f), a.Max,
                _crate != null ? _crate.PositionStats.Percentile(0.99f) : 0f, _trailerCount, _trailerUnmatched);
        }

        private string BargeSummary(bool client)
        {
            if (_barge == null) _barge = FindFirstObjectByType<NetworkedBarge>();
            if (_barge == null) return " | barge=none";
            Vector3 deck = _barge.transform.InverseTransformPoint(_watched != null ? _watched.transform.position : Vector3.zero);
            BargeConfig cfg = _barge.Barge.Config;
            bool onDeck = _watched != null && Mathf.Abs(deck.x) < cfg.Size.x * 0.5f && Mathf.Abs(deck.z) < cfg.Size.z * 0.5f && deck.y > 0f && deck.y < 3f;
            Vector3 rel = _watched != null ? _watched.Vehicle.Body.linearVelocity - _barge.Barge.Body.linearVelocity : Vector3.zero;
            string err = client ? string.Format(" bargeErr p95={0:F3} p99={1:F3} max={2:F3}m reconciles={3}", _barge.PositionStats.Percentile(0.95f), _barge.PositionStats.Percentile(0.99f), _barge.PositionStats.Max, _barge.PositionStats.Count) : "";
            return string.Format(" | barge moored={0} speed={1:F2}m/s tilt={2:F1}deg carOnDeck={3} carRelSpeed={4:F2}{5}", _barge.Barge.Moored, _barge.Barge.Body.linearVelocity.magnitude, Vector3.Angle(_barge.transform.up, Vector3.up), onDeck, rel.magnitude, err);
        }

        private void Report()
        {
            if (_done) return;
            NetworkManager nm = _session.Manager;
            bool client = nm.IsClientStarted && !nm.IsServerStarted;
            string role = client ? "client" : (nm.IsClientStarted ? "host" : "server");
            string line = string.Format(
                "role={0} cond={1} seconds={2:F0} dist={3:F0}m maxSpeed={4:F1}m/s finite={5} upDot={6:F2} rtt={7}ms remoteCars={9} remoteMoved={10:F0}m | {8} | {11} | impulses[{22}]={23} | physicsMs p50={12:F2} p95={13:F2} p99={19:F2} max={14:F2} over2ms={20} of {21} tickMs p50={15:F2} p95={16:F2} max={17:F2} bodies={18}",
                role, _session.Options.ConditionName ?? "Perfect", Time.realtimeSinceStartup - _liveAt, _distance, _maxSpeed, _lastFinite,
                _lastUpDot, nm.TimeManager.RoundTripTime, client ? _watched.Stats.ToString() : "(server: authoritative)", _remoteStart.Count, _remoteMoved, CargoSummary(client), _physicsMs.Percentile(0.5f), _physicsMs.Percentile(0.95f), _physicsMs.Max, _tickMs.Percentile(0.5f), _tickMs.Percentile(0.95f), _tickMs.Max, FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length, _physicsMs.Percentile(0.99f), _physicsMs.CountAbove(2f), _physicsMs.Count, _impulses.Count, string.Join(",", _impulses.ConvertAll(i => i.ToString("F0"))));

            line += BargeSummary(client);
            float liveSeconds = Mathf.Max(1f, Time.realtimeSinceStartup - _liveAt);
            line += string.Format(" | gc gen0={0} allocKBps={1:F0}", System.GC.CollectionCount(0) - _gcStart, _allocBytes / 1024f / liveSeconds) + string.Format(" maxFrameAllocKB={0:F1}", _maxFrameAlloc / 1024f);
            line += string.Format(" | minY={0:F1} respawns={1} (fell={2} flipped={3} stuck={4} offTrack={5})", _minY, NetworkedVehicle.RespawnCount,
                NetworkedVehicle.RecoveryCounts[1], NetworkedVehicle.RecoveryCounts[2], NetworkedVehicle.RecoveryCounts[3], NetworkedVehicle.RecoveryCounts[4]);
            if (_census != null) line += " | " + _census.Summary();
            if (_session.Options.RestartTest) line += string.Format(" | restart issued={0} seen={1} integrity={2:F1} carZ={3:F1}", _restartIssued ? 1 : 0, _restartsSeen, _restartIntegrity, _restartCarZ);
            line += _support != null ? string.Format(" | support seat={0} riding=True animated={1} flinch={2} cheer={3} seatedHits={4}", _support.Seat, _support.Animated ? 1 : 0, _support.Flinches, _support.Cheers, _support.SeatedHits) : " | support none";
            line += string.Format(" | crew brace={0} call={1} saved={2}", CrewStats.Braces, CrewStats.Calls, CrewStats.Saved);
            line += " | utc=" + UtcSeconds();
            if (_director == null) _director = FindFirstObjectByType<RunDirector>();
            FragileCargo.Core.Events.RunResult? verdict = client ? _runResult : _director != null ? _director.Verdict : null;
            if (!verdict.HasValue && _capturedVerdict.HasValue) verdict = _capturedVerdict;
            line += verdict.HasValue
                ? string.Format(" | run delivered={0} runIntegrity={1:F1} runSeconds={2:F0}", verdict.Value.Delivered, verdict.Value.Integrity, verdict.Value.Seconds)
                : " | run none";
            int plankBroken = 0;
            foreach (NetworkedPlank plank in NetworkedPlank.All) if (plank.Plank.State.Broken) plankBroken++;
            int plankCount = NetworkedPlank.All.Count;
            if (_capturedPlanks >= 0) { plankCount = _capturedPlanks; plankBroken = _capturedPlankBroken; }
            line += string.Format(" | packages={0}/{1}", _packagesAtVerdict >= 0 ? _packagesAtVerdict : (PickupManager.Instance != null ? PickupManager.Instance.Count : -1), FragileCargo.Core.Level.PickupTuning.Total);
            line += string.Format(" | planks={0} plankBroken={1} plankLoadMax={2:F0}N", plankCount, plankBroken, _plankLoadMax);
            line += string.Format(" | checkpoints={0}/{1} unstickRig={2} unstickPlayer={3} unstickSeen={4} warp={5}",
                CheckpointTracker.Instance != null ? CheckpointTracker.Instance.Reached + 1 : -1, FragileCargo.Core.Level.CheckpointRules.Count,
                UnstickService.RigCount, UnstickService.PlayerCount, UnstickService.ConfirmedLocal,
                CheckpointTracker.LastWarp >= 0 ? "ok checkpoint=" + (CheckpointTracker.LastWarp + 1) : "none");

            // A passive observer is healthy if it saw another player's car move; a driver if its own car did.
            bool rides = _support != null; // a support player is healthy if the car it rides moved
            bool drives = _session.Options.AutoDrive || _session.Options.AutoSeat >= 0 || !client || rides; // a seated passenger or parked driver (-autoseat) rides too
            bool healthy = _lastFinite && _lastUpDot > 0f && _maxSpeed < 60f && (drives ? _distance > 20f : _remoteMoved > 20f);
            if (client && !rides) healthy &= _watched.Stats.Count > 0 && _watched.Stats.Percentile(0.99f) < 2f;
            Finish(healthy ? 0 : 1, line);
        }

        private void Finish(int code, string message)
        {
            _done = true;
            Debug.Log("[NETSMOKE] " + (code == 0 ? "PASS " : "FAIL(" + code + ") ") + message);
            Application.Quit(code);
        }
    }
}
