using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using FragileCargo.CargoSystem;
using FragileCargo.Core.Economy;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>The host's verdict on a run, sent to every client.</summary>
    public struct RunFinishedBroadcast : IBroadcast
    {
        public bool Delivered;
        public float Integrity;
        public float MaxIntegrity;
        public float Seconds;
        public int Payout;
        public int Balance;
    }

    /// <summary>The host's current team balance (sent when it changes outside a delivery, e.g. spending).</summary>
    public struct MoneyBroadcast : IBroadcast
    {
        public int Balance;
    }

    /// <summary>A client asking the host for a fresh run (honoured only once the current run has finished).</summary>
    public struct RunRestartRequestBroadcast : IBroadcast
    {
    }

    /// <summary>The host's announcement that a fresh run has begun.</summary>
    public struct RunRestartedBroadcast : IBroadcast
    {
        public int RunNumber;
    }

    /// <summary>
    /// Host-side run referee. Starts the clock when the first crate exists, watches each crate against the scene's delivery zone, and ends
    /// the run once: delivered when a crate settles in the zone. The run cannot be lost: a damaged crate is just worth less (CargoValueMath), and the payout goes to the host-owned balance. The verdict is a reliable
    /// broadcast, so a client can never claim a delivery. Plain MonoBehaviour (scene NetworkObjects need an editor scene-id pass).
    /// </summary>
    public sealed class RunDirector : MonoBehaviour
    {
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private DeliveryZone _zone;

        private DeliveryRule _rule;
        private float _startedAt = -1f;
        private bool _finished;
        private int _runNumber = 1;
        private int _balance;
        private readonly System.Collections.Generic.HashSet<NetworkedCrate> _stale = new System.Collections.Generic.HashSet<NetworkedCrate>();

        public bool Finished => _finished;

        /// <summary>Team money (host-authoritative; clients see it through MoneyEvents.Balance).</summary>
        public int Balance => _balance;

        /// <summary>Host only (campaign load / level change): the carried-over team balance.</summary>
        public void ServerSetBalance(int balance)
        {
            if (_networkManager == null || !_networkManager.IsServerStarted) return;
            _balance = System.Math.Max(0, balance);
            _networkManager.ServerManager.Broadcast(new MoneyBroadcast { Balance = _balance }, false);
            MoneyEvents.Balance.Raise(_balance);
        }

        /// <summary>Host only: spends money if the team can afford it. Returns false (and changes nothing) otherwise.</summary>
        public bool ServerTrySpend(int amount)
        {
            if (_networkManager == null || !_networkManager.IsServerStarted || amount < 0 || amount > _balance) return false;
            _balance -= amount;
            _networkManager.ServerManager.Broadcast(new MoneyBroadcast { Balance = _balance }, false);
            MoneyEvents.Balance.Raise(_balance);
            return true;
        }

        /// <summary>1 for the first run, +1 for every restart (host).</summary>
        public int RunNumber => _runNumber;

        /// <summary>The verdict this director reached (host only), for logs and the smoke report.</summary>
        public RunResult? Verdict { get; private set; }

        private void OnEnable()
        {
            if (_networkManager == null) return;
            _networkManager.ServerManager.OnServerConnectionState += OnServerState;
            _networkManager.ClientManager.RegisterBroadcast<RunFinishedBroadcast>(OnBroadcast);
            _networkManager.ClientManager.RegisterBroadcast<RunRestartedBroadcast>(OnRestartedBroadcast);
            _networkManager.ClientManager.RegisterBroadcast<MoneyBroadcast>(OnMoneyBroadcast);
            _networkManager.ServerManager.RegisterBroadcast<RunRestartRequestBroadcast>(OnRestartRequest);
            NetworkEvents.RestartRequester = RequestRestart;
            _networkManager.TimeManager.OnPostTick += OnPostTick;
        }

        private void OnDisable()
        {
            if (_networkManager == null) return;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerState;
            _networkManager.ClientManager.UnregisterBroadcast<RunFinishedBroadcast>(OnBroadcast);
            _networkManager.ClientManager.UnregisterBroadcast<RunRestartedBroadcast>(OnRestartedBroadcast);
            _networkManager.ClientManager.UnregisterBroadcast<MoneyBroadcast>(OnMoneyBroadcast);
            _networkManager.ServerManager.UnregisterBroadcast<RunRestartRequestBroadcast>(OnRestartRequest);
            if (NetworkEvents.RestartRequester == (System.Action)RequestRestart) NetworkEvents.RestartRequester = null;
            _networkManager.TimeManager.OnPostTick -= OnPostTick;
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started) return;
            _rule = default;
            _startedAt = -1f;
            _finished = false;
            _runNumber = 1;
            _balance = 0;
            Verdict = null;
        }

        private void OnPostTick()
        {
            if (!_networkManager.IsServerStarted || _finished || _zone == null) return;
            if (NetworkedCrate.All.Count == 0) return;
            if (_startedAt < 0f) _startedAt = Time.time;

            float dt = (float)_networkManager.TimeManager.TickDelta;
            foreach (NetworkedCrate crate in NetworkedCrate.All)
            {
                if (!crate.IsSpawned || _stale.Contains(crate)) continue; // crates replaced by a restart can linger for a frame or two
                Crate c = crate.Crate;
                bool inside = _zone.Contains(c.Body.position) || (AnyBargeDocked() && FragileCargo.Core.Level.RiverRide.InFinishArea(c.Body.position));
                if (_rule.Step(inside, crate.CargoSpeed, dt, _zone.SettleSeconds, _zone.MaxSpeed))
                {
                    PickupManager packages = PickupManager.Instance;
                    if (packages != null && !packages.CanDeliver)
                    {
                        // The goal only accepts the delivery with every package aboard: tell everyone, keep the run going, arm the rule again.
                        packages.ServerReportBlocked();
                        _rule = default;
                        continue;
                    }

                    Finish(true, c);
                    return;
                }
            }
        }

        private static bool AnyBargeDocked()
        {
            for (int i = 0; i < NetworkedBarge.All.Count; i++) if (NetworkedBarge.All[i] != null && NetworkedBarge.All[i].Barge.Docked) return true;
            return false;
        }

        private void Finish(bool delivered, Crate crate)
        {
            _finished = true;
            int aboard = PickupManager.Instance != null ? PickupManager.Instance.Count : 0;
            int payout = delivered ? CargoValueMath.Cargo(aboard, crate.Integrity, crate.Config.MaxIntegrity) : 0;
            _balance += payout;
            if (PickupManager.Instance != null) PickupManager.Instance.ServerSetActive(false);
            var message = new RunFinishedBroadcast
            {
                Delivered = delivered,
                Integrity = crate.Integrity,
                MaxIntegrity = crate.Config.MaxIntegrity,
                Seconds = Time.time - _startedAt,
                Payout = payout,
                Balance = _balance,
            };
            Verdict = new RunResult(message.Delivered, message.Integrity, message.MaxIntegrity, message.Seconds, payout);
            _networkManager.ServerManager.Broadcast(message, false);
            Debug.Log(string.Format("[DELIVERY] host finish: packages={0} integrity={1:0.#}/{2:0.#} payout=${3} balance=${4} seconds={5:0}", aboard, message.Integrity, message.MaxIntegrity, payout, _balance, message.Seconds));
        }

        // -looptest only: after the verdict, a client asks for Play again (the host does it itself if nobody asks), then both sides log what the fresh run looks like.
        private float _verdictAt = -1f;
        private bool _loopRequested;
        private float _loopReportAt = -1f;

        private void Update()
        {
            if (!NetworkedPackageTestHooks.LoopTest || _networkManager == null) return;
            if (_loopReportAt > 0f && Time.time >= _loopReportAt) { _loopReportAt = -1f; LogState("after restart"); }
            if (_networkManager.IsServerStarted)
            {
                if (_finished && _verdictAt < 0f) _verdictAt = Time.time;
                if (_finished && _verdictAt > 0f && Time.time - _verdictAt > 7f) ServerRestart();
            }
            else if (_networkManager.IsClientStarted && _clientFinishedAt > 0f && !_loopRequested && Time.time - _clientFinishedAt > 3f)
            {
                _loopRequested = true;
                Debug.Log("[DELIVERY] client presses Play again");
                RequestRestart();
            }
        }

        private float _clientFinishedAt = -1f;

        private void LogState(string what)
        {
            PickupManager pm = PickupManager.Instance;
            CheckpointTracker cp = CheckpointTracker.Instance;
            Debug.Log(string.Format("[DELIVERY] {0} ({1}): run={2} packagesOnDeck={3} checkpoint={4} balance=${5} planks={6}", what,
                _networkManager.IsServerStarted ? "host" : "client", _runNumber, pm != null ? pm.Count : -1, cp != null ? cp.Reached : -1,
                _networkManager.IsServerStarted ? _balance : _clientBalance, NetworkedPlank.All.Count));
        }

        private int _clientBalance;

        /// <summary>Asks for a fresh run: the host does it directly, a client asks the host. Ignored unless the current run has finished.</summary>
        public void RequestRestart()
        {
            if (_networkManager == null) return;
            if (_networkManager.IsServerStarted) ServerRestart();
            else if (_networkManager.IsClientStarted) _networkManager.ClientManager.Broadcast(new RunRestartRequestBroadcast());
        }

        private void OnRestartRequest(NetworkConnection connection, RunRestartRequestBroadcast message, Channel channel) => ServerRestart();

        /// <summary>Host only: puts every rig back at the start with a repaired crate, clears the planks, resets the clock and tells everyone.</summary>
        public bool ServerRestart()
        {
            if (!_networkManager.IsServerStarted || !_finished) return false;
            if (VehicleInventory.Instance != null) VehicleInventory.Instance.ServerReset();
            for (int i = NetworkedPlank.All.Count - 1; i >= 0; i--)
            {
                NetworkedPlank plank = NetworkedPlank.All[i];
                if (plank != null && plank.IsSpawned) _networkManager.ServerManager.Despawn(plank.NetworkObject);
            }

            _stale.Clear();
            foreach (NetworkedCrate crate in NetworkedCrate.All) _stale.Add(crate); // the rig is about to be replaced; none of these can end the new run
            var cars = new System.Collections.Generic.List<NetworkedVehicle>(NetworkedVehicle.All);
            foreach (NetworkedVehicle car in cars) car.ServerRestartRig();
            for (int i = 0; i < NetworkedBarge.All.Count; i++) NetworkedBarge.All[i].ServerReturnToMooring();

            if (PickupManager.Instance != null) PickupManager.Instance.ServerReset();
            if (CheckpointTracker.Instance != null) CheckpointTracker.Instance.ServerReset();
            BuildAgent.ServerResetGorge();
            PropSpawner props = FindFirstObjectByType<PropSpawner>();
            if (props != null) props.ServerRespawn();
            if (LootSpawner.Instance != null) LootSpawner.Instance.ServerReset();
            _rule = default;
            _startedAt = -1f;
            _finished = false;
            Verdict = null;
            _runNumber++;
            _networkManager.ServerManager.Broadcast(new RunRestartedBroadcast { RunNumber = _runNumber }, false);
            _verdictAt = -1f;
            _loopReportAt = Time.time + 2f;
            return true;
        }

        private void OnRestartedBroadcast(RunRestartedBroadcast message, Channel channel)
        {
            _runNumber = message.RunNumber;
            _clientFinishedAt = -1f;
            _loopRequested = false;
            NetworkEvents.RaiseRunRestarted(message.RunNumber);
            if (NetworkedPackageTestHooks.LoopTest && !_networkManager.IsServerStarted) _loopReportAt = Time.time + 2f;
        }

        private void OnMoneyBroadcast(MoneyBroadcast message, Channel channel) { _clientBalance = message.Balance; MoneyEvents.Balance.Raise(message.Balance); }

        private void OnBroadcast(RunFinishedBroadcast message, Channel channel)
        {
            _clientBalance = message.Balance;
            _clientFinishedAt = Time.time;
            Debug.Log(string.Format("[DELIVERY] {0} got verdict: delivered={1} payout=${2} balance=${3} integrity={4:0.#}/{5:0.#} packagesOnDeck={6}", _networkManager.IsServerStarted ? "host-client" : "client",
                message.Delivered, message.Payout, message.Balance, message.Integrity, message.MaxIntegrity, PickupManager.Instance != null ? PickupManager.Instance.Count : -1));
            MoneyEvents.Awarded.Raise(message.Payout);
            MoneyEvents.Balance.Raise(message.Balance);
            NetworkEvents.RaiseRunFinished(new RunResult(message.Delivered, message.Integrity, message.MaxIntegrity, message.Seconds, message.Payout));
        }

        /// <summary>Dev/harness only (-stranger tour): ends the run as delivered right now so the results and Play again path can be exercised without driving.</summary>
        public void DevForceFinish()
        {
            if (_networkManager == null || !_networkManager.IsServerStarted || _finished || NetworkedCrate.All.Count == 0) return;
            Finish(true, NetworkedCrate.All[0].Crate);
        }
    }
}
