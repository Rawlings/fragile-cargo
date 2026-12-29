using System.Collections;
using System.Collections.Generic;
using System.IO;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using FragileCargo.CargoSystem;
using FragileCargo.Core.Campaign;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FragileCargo.Networking
{
    /// <summary>Client to host right after connecting: who I am, stably across reconnects (GUID, or the Steam id over Steam).</summary>
    public struct IdentityBroadcast : IBroadcast
    {
        public string Id;
        /// <summary>The level scene this client has loaded: a joiner whose scene differs from the host's is sent to the host's level.</summary>
        public string Scene;
    }

    /// <summary>Host to everybody: load this scene now (next campaign level or a loaded save) and reconnect.</summary>
    public struct LevelChangeBroadcast : IBroadcast
    {
        public string Scene;
        /// <summary>JSON of the <see cref="LevelRecord"/> just delivered (empty for a loaded save): shown as one line on the loading curtain.</summary>
        public string Summary;
    }

    /// <summary>Host to everybody (and to a late joiner): the campaign is over. Carries the run stats as JSON so every machine shows the same end screen.</summary>
    public struct CampaignEndBroadcast : IBroadcast
    {
        public string StatsJson;
    }

    /// <summary>
    /// Host-authoritative campaign flow, attached to the NetworkManager object of every level scene at load (no scene wiring needed).
    /// (1) Identity: each client reports a stable id; the host maps it to a slot in <see cref="CampaignModel"/> so a reconnect gets the same slot back.
    /// (2) Level change: when the host's run ends delivered, after a short results pause the host autosaves, tells everybody the next scene, and everybody
    /// reloads it and reconnects (the networking stack lives inside each level scene, so this is a scene reload plus an automatic rejoin; see NetSession handoff).
    /// (3) Save / load: JSON under persistentDataPath. Only the host can load; clients simply follow the broadcast.
    /// </summary>
    public sealed class CampaignSession : MonoBehaviour
    {
        public const string SaveFile = CampaignSavePath.FileName;

        public static CampaignSession Instance { get; private set; }

        /// <summary>Seconds the results screen stays before the next level loads. <c>-campaigndelay N</c> overrides (smoke tests).</summary>
        public static float AdvanceDelay = 10f;

        private NetworkManager _nm;
        private readonly Dictionary<int, string> _ids = new Dictionary<int, string>();
        private bool _changing;

        /// <summary>persistentDataPath, or <c>-savedir DIR</c> (harness runs never touch the real save).</summary>
        public static string SavePath => CampaignSavePath.Current();
        public static bool HasSave => File.Exists(SavePath);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Attach();

        private static void Attach()
        {
            NetworkManager nm = FindFirstObjectByType<NetworkManager>();
            if (nm != null && nm.GetComponent<CampaignSession>() == null) nm.gameObject.AddComponent<CampaignSession>();
        }

        /// <summary>The stable id of this machine's player: Steam id when Steam is up (UNVERIFIED), else a GUID persisted next to the save.</summary>
        public static string LocalPlayerId()
        {
            try { if (Steamworks.SteamClient.IsValid) return "steam:" + Steamworks.SteamClient.SteamId.Value; }
            catch (System.Exception) { }
            string path = Path.Combine(Application.persistentDataPath, "player_id.txt");
            try
            {
                if (File.Exists(path)) { string id = File.ReadAllText(path).Trim(); if (id.Length > 0) return id; }
                string fresh = System.Guid.NewGuid().ToString("N");
                File.WriteAllText(path, fresh);
                return fresh;
            }
            catch (System.Exception) { return "guid:" + SystemInfo.deviceUniqueIdentifier; }
        }

        private void Awake()
        {
            Instance = this;
            _nm = GetComponent<NetworkManager>();
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-campaigndelay" && float.TryParse(args[i + 1], out float d)) AdvanceDelay = d;
            for (int i = 0; i < args.Length; i++) if (args[i] == "-loadgame") _loadOnStart = true;
            // dev hook: -levelchangeafter S advances the campaign S seconds after the server is up (once per process), as if the run had been delivered
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-levelchangeafter" && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float lc)) _levelChangeAfter = lc;
            // a smoke run can pass -campaignid X to be a distinct player on one machine
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-campaignid") _overrideId = args[i + 1];
            if (CampaignState.Transitioning) StartCoroutine(SettleRoutine());
        }

        /// <summary>
        /// The new level is up behind the curtain: wait until the local rig exists (a dedicated server has none and just waits a moment), then a beat so the
        /// props and the car finish dropping onto their colliders, then clear the transition flag and fade the curtain away. 25 s watchdog.
        /// </summary>
        private IEnumerator SettleRoutine()
        {
            bool vehicle = false, crate = false;
            void OnCar(LocalVehicle v) { if (v != null) vehicle = true; }
            void OnCrate(FragileCargo.CargoSystem.Crate c) { if (c != null) crate = true; }
            NetworkEvents.LocalVehicleStarted += OnCar;
            NetworkEvents.LocalCrateStarted += OnCrate;
            float t = 0f;
            bool headless = Application.isBatchMode && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            // both the local car AND its crate (the HUD binds to the crate; lifting before it left a 0% card and a half-built scene), never earlier than MinHold
            // a support player never owns the car (no LocalVehicleStarted) and the crate only announces to riders: its body being up beside somebody else's car is its "rig up"
            while (!(vehicle && crate) && !SupportBodyUp() && t < (headless ? 3f : 25f)) { t += Time.unscaledDeltaTime; yield return null; }
            vehicle |= SupportBodyUp();
            NetworkEvents.LocalVehicleStarted -= OnCar;
            NetworkEvents.LocalCrateStarted -= OnCrate;
            if (vehicle) yield return new WaitForSecondsRealtime(SettleSeconds);
            if (!headless) while (t < MinHold) { t += Time.unscaledDeltaTime; yield return null; }
            CampaignState.Transitioning = false;
            HudEvents.LevelLoading.Raise(false);
            Debug.Log("[CAMPAIGN] level settled after " + t.ToString("0.0") + " s (rig " + (vehicle ? "up" : "none") + "); curtain lifted");
        }

        private static bool SupportBodyUp() => NetworkedPlayer.Local != null && NetworkedVehicle.Rig != null && !NetworkedVehicle.Rig.IsOwner;

        /// <summary>Seconds the curtain stays down after the local rig appears, so props/car finish settling before anybody sees them.</summary>
        public const float SettleSeconds = 1.5f;

        /// <summary>The curtain never lifts sooner than this after the new scene starts (its own fade-in and the first physics settle happen under it).</summary>
        public const float MinHold = 3f;

        private static void BeginTransition()
        {
            CampaignState.Transitioning = true;
            HudEvents.LevelLoading.Raise(true);
        }

        private static bool _devChangeFired;
        private float _levelChangeAfter = -1f;
        private string _overrideId;
        private bool _loadOnStart;

        /// <summary>-loadgame: the host continues from the save file instead of starting a new campaign in Amazonas.</summary>
        private IEnumerator LoadAtStart()
        {
            yield return null;
            LoadGame(out string message);
            Debug.Log("[CAMPAIGN] -loadgame: " + message);
        }

        private void OnEnable()
        {
            if (_nm == null) return;
            _nm.ClientManager.OnClientConnectionState += OnClientState;
            _nm.ClientManager.RegisterBroadcast<LevelChangeBroadcast>(OnLevelChange);
            _nm.ClientManager.RegisterBroadcast<CampaignEndBroadcast>(OnCampaignEnd);
            CampaignEvents.EndChosen.Subscribe(OnEndChosen);
            NetworkEvents.ServerRecovered += OnServerRecovered;
            _nm.ServerManager.RegisterBroadcast<IdentityBroadcast>(OnIdentity);
            _nm.ServerManager.OnRemoteConnectionState += OnRemoteState;
            _nm.ServerManager.OnServerConnectionState += OnServerState;
            NetworkEvents.RunFinished += OnRunFinished;
        }

        private void OnDisable()
        {
            NetworkEvents.RunFinished -= OnRunFinished;
            NetworkEvents.ServerRecovered -= OnServerRecovered;
            CampaignEvents.EndChosen.Unsubscribe(OnEndChosen);
            if (_nm == null) return;
            _nm.ClientManager.OnClientConnectionState -= OnClientState;
            _nm.ClientManager.UnregisterBroadcast<LevelChangeBroadcast>(OnLevelChange);
            _nm.ClientManager.UnregisterBroadcast<CampaignEndBroadcast>(OnCampaignEnd);
            _nm.ServerManager.UnregisterBroadcast<IdentityBroadcast>(OnIdentity);
            _nm.ServerManager.OnRemoteConnectionState -= OnRemoteState;
            _nm.ServerManager.OnServerConnectionState -= OnServerState;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        // ---- identity / slots ------------------------------------------------------------------------------------------------------------

        private void OnClientState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started) return;
            _nm.ClientManager.Broadcast(new IdentityBroadcast { Id = string.IsNullOrEmpty(_overrideId) ? LocalPlayerId() : _overrideId, Scene = SceneManager.GetActiveScene().name });
        }

        private void OnIdentity(NetworkConnection conn, IdentityBroadcast msg, Channel channel)
        {
            if (string.IsNullOrEmpty(msg.Id) || msg.Id.Length > 64) return;
            _ids[conn.ClientId] = msg.Id;
            CampaignPlayer p = CampaignState.Model.Join(msg.Id);
            Debug.Log(string.Format("[CAMPAIGN] connection {0} = {1} -> slot {2}", conn.ClientId, msg.Id, p.Slot));
            string here = SceneManager.GetActiveScene().name;
            // the campaign is already over: a late joiner (or a reconnect) sees the end screen instead of a level nobody is playing
            if (CampaignState.Model.Complete && _ended) _nm.ServerManager.Broadcast(conn, new CampaignEndBroadcast { StatsJson = JsonUtility.ToJson(CampaignState.Model.Stats) }, true);
            if (!string.IsNullOrEmpty(msg.Scene) && msg.Scene != here)
            {
                // joined (or reconnected after a load) while sitting in another level: send it where the host is
                Debug.Log("[CAMPAIGN] connection " + conn.ClientId + " is in " + msg.Scene + " but the host is in " + here + ": sending it to " + here);
                _elsewhere.Add(conn.ClientId);
                _nm.ServerManager.Broadcast(conn, new LevelChangeBroadcast { Scene = here, Summary = "" }, true);
            }
        }

        private void OnRemoteState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped) return;
            _elsewhere.Remove(conn.ClientId); // ids are recycled: the next joiner with this id is not "redirected"
            if (_ids.TryGetValue(conn.ClientId, out string id))
            {
                _ids.Remove(conn.ClientId);
                if (!_changing) CampaignState.Model.Leave(id);
                Debug.Log("[CAMPAIGN] " + id + " left; slot reserved");
            }
        }

        private readonly HashSet<int> _elsewhere = new HashSet<int>();

        /// <summary>True for a connection that reported a different level scene and was sent to this one: it gets no body here (it reconnects and gets one then).</summary>
        public bool IsRedirected(NetworkConnection conn) => _elsewhere.Contains(conn.ClientId);

        public bool HasIdentity(NetworkConnection conn) => _ids.ContainsKey(conn.ClientId);

        /// <summary>The campaign slot of this connection, or -1 when its identity has not arrived.</summary>
        public int SlotOf(NetworkConnection conn)
        {
            if (!_ids.TryGetValue(conn.ClientId, out string id)) return -1;
            CampaignPlayer p = CampaignState.Model.Find(id);
            return p != null ? p.Slot : -1;
        }

        public void NoteRole(NetworkConnection conn, bool driver)
        {
            if (_ids.TryGetValue(conn.ClientId, out string id)) { CampaignPlayer p = CampaignState.Model.Find(id); if (p != null) p.Driver = driver; }
        }

        // ---- session start: reset or restore ---------------------------------------------------------------------------------------------

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started) return;
            _ids.Clear();
            _elsewhere.Clear();
            _changing = false;
            _ended = false;
            if (_levelChangeAfter >= 0f && !_devChangeFired) { _devChangeFired = true; StartCoroutine(DevChangeAfter(_levelChangeAfter)); }
            if (CampaignState.RestoreSaved) { StartCoroutine(ApplyRestore()); return; }
            if ((_loadOnStart || CampaignState.ContinueRequested) && HasSave) { _loadOnStart = false; CampaignState.ContinueRequested = false; StartCoroutine(LoadAtStart()); return; }
            if (CampaignState.Handoff == CampaignState.Role.None || CampaignState.Handoff == CampaignState.Role.Host)
            {
                // a fresh host from the title (or a dev launch straight into a level): the campaign follows the scene that is loaded, Amazonas by default
                string scene = SceneManager.GetActiveScene().name;
                bool carried = CampaignState.Model.Current.Scene == scene && (CampaignState.Model.LevelIndex > 0 || CampaignState.Model.RunsCompleted > 0 || CampaignState.Model.Players.Count > 0);
                if (!carried)
                {
                    CampaignState.Reset();
                    for (int i = 0; i < CampaignState.Model.LevelCount; i++)
                        if (CampaignState.Model.LevelAt(i).Scene == scene) { CampaignState.Model = new CampaignModel(); AdvanceTo(CampaignState.Model, i); break; }
                }
            }

            StartCoroutine(ApplyBalance());
        }

        private IEnumerator DevChangeAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Debug.Log("[CAMPAIGN] -levelchangeafter " + seconds + " fired");
            DevAdvance();
        }

        private static void AdvanceTo(CampaignModel m, int index) { while (m.LevelIndex < index && m.CompleteLevel()) { } m.ResetRuns(); }

        private IEnumerator ApplyBalance()
        {
            yield return null;
            RunDirector director = FindFirstObjectByType<RunDirector>();
            if (director != null && CampaignState.Model.Balance > 0) director.ServerSetBalance(CampaignState.Model.Balance);
        }

        private IEnumerator ApplyRestore()
        {
            CampaignModel model = CampaignState.Model;
            yield return null;
            yield return null;
            RunDirector director = FindFirstObjectByType<RunDirector>();
            if (director != null) director.ServerSetBalance(model.Balance);
            if (CheckpointTracker.Instance != null && model.Checkpoint >= 0) CheckpointTracker.Instance.ServerRestore(model.Checkpoint);
            for (float t = 0f; t < 30f; t += Time.unscaledDeltaTime)
            {
                if (NetworkedCrate.All.Count > 0 && NetworkedCrate.All[0] != null && NetworkedCrate.All[0].IsSpawned)
                {
                    if (model.CrateIntegrity >= 0f) NetworkedCrate.All[0].ServerSetIntegrity(model.CrateIntegrity);
                    Debug.Log(string.Format("[CAMPAIGN] restored level={0} checkpoint={1} integrity={2:0.#} balance={3}", model.Current.Id, model.Checkpoint, model.CrateIntegrity, model.Balance));
                    break;
                }

                yield return null;
            }

            CampaignState.RestoreSaved = false;
        }

        // ---- level change -----------------------------------------------------------------------------------------------------------------

        private void OnRunFinished(RunResult result)
        {
            if (_nm == null || !_nm.IsServerStarted || !result.Delivered || _changing) return;
            StartCoroutine(AdvanceRoutine());
        }

        private IEnumerator AdvanceRoutine()
        {
            _changing = true;
            yield return new WaitForSecondsRealtime(AdvanceDelay);
            CampaignModel model = CampaignState.Model;
            RunDirector director = FindFirstObjectByType<RunDirector>();
            model.Balance = director != null ? director.Balance : model.Balance;
            RunResult verdict = director != null && director.Verdict.HasValue ? director.Verdict.Value : default;
            float fraction = verdict.MaxIntegrity > 0f ? verdict.Integrity / verdict.MaxIntegrity : 1f;
            if (!model.CompleteLevel(fraction, verdict.Seconds, verdict.Payout, out LevelRecord record))
            {
                Debug.Log("[CAMPAIGN] final level delivered: campaign complete (" + model.Stats.LevelsDelivered + " levels, " + model.Stats.TotalFalls + " falls)");
                WriteSave(); // marks the campaign complete; Continue after this starts a new campaign
                _ended = true;
                _nm.ServerManager.Broadcast(new CampaignEndBroadcast { StatsJson = JsonUtility.ToJson(model.Stats) }, true);
                CampaignEvents.Completed.Raise(new CampaignSummary(model.Stats.Clone(), true)); // the host's own client (a dedicated server has no UI)
                _changing = false;
                yield break;
            }

            Debug.Log("[CAMPAIGN] level change -> " + model.Current.Id + " (" + model.Current.Scene + ")");
            WriteSave();
            yield return Transition(model.Current.Scene, false, record);
        }

        private IEnumerator Transition(string scene, bool restore, LevelRecord delivered = null)
        {
            _changing = true;
            string summary = delivered != null ? JsonUtility.ToJson(delivered) : "";
            if (delivered != null) CampaignEvents.LevelDelivered.Raise(delivered);
            BeginTransition();
            HudEvents.Toast.Raise(new HudToast("Next level loading...", ToastTone.Info));
            CampaignModel model = CampaignState.Model;
            model.DisconnectAll();
            _nm.ServerManager.Broadcast(new LevelChangeBroadcast { Scene = scene, Summary = summary }, true);
            yield return new WaitForSecondsRealtime(1.5f); // let the reliable broadcast reach everybody
            // a dedicated server comes back as a server (no local client), a host as a host
            CampaignState.Handoff = _nm.IsClientStarted ? CampaignState.Role.Host : CampaignState.Role.Server;
            CampaignState.RestoreSaved = restore;
            // release the port explicitly before the next scene's NetworkManager binds it
            _nm.ClientManager.StopConnection();
            _nm.ServerManager.StopConnection(true);
            for (int i = 0; i < 100 && _nm.IsServerStarted; i++) yield return null;
            yield return null;
            Debug.Log("[CAMPAIGN] server stopped, port released; loading " + scene + " as " + CampaignState.Handoff);
            LoadSceneReplacingNetworkManager(scene);
        }

        private void OnLevelChange(LevelChangeBroadcast msg, Channel channel)
        {
            if (_nm.IsServerStarted || string.IsNullOrEmpty(msg.Scene)) return; // the host's own client follows the host's coroutine
            CampaignState.Handoff = CampaignState.Role.Client;
            CampaignState.HandoffAddress = NetSession.LastClientAddress;
            if (!string.IsNullOrEmpty(msg.Summary))
            {
                LevelRecord rec = null;
                try { rec = JsonUtility.FromJson<LevelRecord>(msg.Summary); } catch (System.Exception) { }
                if (rec != null) CampaignEvents.LevelDelivered.Raise(rec);
            }

            BeginTransition();
            HudEvents.Toast.Raise(new HudToast("Next level loading...", ToastTone.Info));
            StartCoroutine(ClientLoad(msg.Scene));
        }

        private IEnumerator ClientLoad(string scene)
        {
            // wait until the host's server has certainly stopped (it stops ~1.5 s after the broadcast): an earlier reload would reconnect to the OLD level's server
            yield return new WaitForSecondsRealtime(2.5f);
            LoadSceneReplacingNetworkManager(scene);
        }

        /// <summary>
        /// FishNet keeps the first NetworkManager alive across scene loads and destroys the NEWEST one ("DestroyNewest"): the next level's own NetworkManager would be
        /// thrown away and the new scene would have no networking at all. So the old manager is destroyed right after the load is queued; that also releases its transport.
        /// </summary>
        private void LoadSceneReplacingNetworkManager(string scene)
        {
            GameObject old = _nm != null ? _nm.gameObject : null;
            SceneManager.LoadScene(scene, LoadSceneMode.Single);
            if (old != null) DestroyImmediate(old);
            ResetFishNetManualPhysicsCount();
        }

        /// <summary>
        /// FishNet's TimeManager counts live manual-physics managers in a static that is only decremented in OnDisable under UNITY_EDITOR, so in a player the next
        /// level's TimeManager sees the destroyed one and logs "multiple TimeManagers ... manual physics". The old manager is gone, so the count is truly 0 again.
        /// </summary>
        private static void ResetFishNetManualPhysicsCount()
        {
            System.Reflection.FieldInfo f = typeof(FishNet.Managing.Timing.TimeManager).GetField("_manualPhysics", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (f != null && f.FieldType == typeof(uint)) f.SetValue(null, 0u);
            else Debug.LogWarning("[CAMPAIGN] FishNet TimeManager._manualPhysics not found; the 'multiple TimeManagers' error may appear");
        }

        private bool _ended;

        private void OnServerRecovered(bool fell)
        {
            if (_nm != null && _nm.IsServerStarted && !_ended) CampaignState.Model.NoteRecovery(fell);
        }

        /// <summary>Client side: the host says the campaign is over. The host's own client already raised it in <see cref="AdvanceRoutine"/>.</summary>
        private void OnCampaignEnd(CampaignEndBroadcast msg, Channel channel)
        {
            if (_nm.IsServerStarted) return;
            CampaignStats stats = null;
            try { stats = JsonUtility.FromJson<CampaignStats>(msg.StatsJson); } catch (System.Exception) { }
            CampaignEvents.Completed.Raise(new CampaignSummary((stats ?? new CampaignStats()).Sanitized(64), false));
        }

        /// <summary>The end screen's pick. Play again is host-only: the campaign restarts at Amazonas through the normal level change. Back to title leaves the session on this machine.</summary>
        private void OnEndChosen(EndChoice choice)
        {
            if (choice == EndChoice.PlayAgain)
            {
                if (!_nm.IsServerStarted || _changing) return;
                NewCampaign();
            }
            else ReturnToTitle();
        }

        /// <summary>Host: a brand-new campaign (same seats, stats and money cleared), everybody reloads Amazonas. Overwrites the save so Continue does not offer the finished one.</summary>
        private void NewCampaign()
        {
            CampaignModel model = CampaignState.Model;
            model.Restart();
            _ended = false;
            Debug.Log("[CAMPAIGN] play again: new campaign -> " + model.Current.Id);
            WriteSave();
            StartCoroutine(Transition(model.Current.Scene, false));
        }

        /// <summary>This machine drops its session and reloads the current scene with a clean campaign state, which comes up as the title screen (a client's host sees it leave).</summary>
        private void ReturnToTitle()
        {
            if (_changing && !_ended) return;
            Debug.Log("[CAMPAIGN] back to title");
            CampaignState.Reset();
            _nm.ClientManager.StopConnection();
            if (_nm.IsServerStarted) _nm.ServerManager.StopConnection(true);
            LoadSceneReplacingNetworkManager(SceneManager.GetActiveScene().name);
        }

        // ---- save / load ------------------------------------------------------------------------------------------------------------------

        /// <summary>Host only: writes progress to <see cref="SavePath"/>. Returns false with a reason when it cannot.</summary>
        public bool SaveGame(out string message)
        {
            if (_nm == null || !_nm.IsServerStarted) { message = "Only the host can save"; return false; }
            bool ok = WriteSave();
            message = ok ? "Game saved" : "Could not write the save file";
            return ok;
        }

        private bool WriteSave()
        {
            CampaignModel model = CampaignState.Model;
            if (CheckpointTracker.Instance != null) model.Checkpoint = CheckpointTracker.Instance.Reached;
            RunDirector director = FindFirstObjectByType<RunDirector>();
            if (director != null) model.Balance = director.Balance;
            if (NetworkedCrate.All.Count > 0 && NetworkedCrate.All[0] != null && NetworkedCrate.All[0].IsSpawned) model.CrateIntegrity = NetworkedCrate.All[0].Crate.Integrity;
            try
            {
                // temp file + move: a crash or a full disk halfway through must never leave the only save truncated (Continue would then offer a broken file)
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(model.ToSave(), true));
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
                Debug.Log("[CAMPAIGN] saved " + SavePath + " level=" + model.Current.Id + " checkpoint=" + model.Checkpoint + " integrity=" + model.CrateIntegrity.ToString("0.#"));
                return true;
            }
            catch (System.Exception e) { Debug.LogWarning("[CAMPAIGN] save failed: " + e.Message); return false; }
        }

        /// <summary>Host only: replaces the campaign with the save and reloads the level for everybody (players keep their slots through their stable ids).</summary>
        public bool LoadGame(out string message)
        {
            if (_nm == null || !_nm.IsServerStarted) { message = "Only the host can load a game"; return false; }
            if (_changing) { message = "Busy"; return false; }
            CampaignSave save;
            string json;
            try { json = File.ReadAllText(SavePath); }
            catch (System.Exception) { message = "No save found"; return false; }
            if (!CampaignSavePath.LooksComplete(json)) { message = "Save is unreadable"; return false; }
            try { save = JsonUtility.FromJson<CampaignSave>(json); }
            catch (System.Exception) { message = "Save is unreadable"; return false; }
            if (save == null) { message = "Save is unreadable"; return false; }
            CampaignState.Model = CampaignModel.FromSave(save);
            if (CampaignState.Model.Complete)
            {
                // the saved campaign was finished: Continue starts a new one (the finished one was shown at the end screen)
                CampaignState.Model.Restart();
                message = "Campaign finished; starting a new one";
                StartCoroutine(Transition(CampaignState.Model.Current.Scene, false));
                return true;
            }

            message = "Loading " + CampaignState.Model.Current.Id + "...";
            StartCoroutine(Transition(CampaignState.Model.Current.Scene, true));
            return true;
        }

        /// <summary>Dev/harness: ends the campaign step as if the run was delivered (no results wait).</summary>
        public void DevAdvance()
        {
            if (_nm != null && _nm.IsServerStarted && !_changing) { AdvanceDelay = 0f; StartCoroutine(AdvanceRoutine()); }
        }
    }
}
