using System.Collections.Generic;
using System.Text;
using FishNet;
using FragileCargo.Core.Build;
using FragileCargo.Core.Items;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Smoke only (command line, no effect otherwise), host/client parity for the free-carry planks and the loose logs. Every second each process prints one
    /// <c>[FREETEST]</c> line (hand-placed pieces, the vehicle's plank stock, every loose log); <c>Tools/net_smoke.py --freetest/--logtest</c> compares the last
    /// line of the server with the client's.
    /// <c>-freetest</c> (on the driving client): puts one plank down, a second one, then takes the second apart again (stock refund) while the rig stands still.
    /// <c>-logtest</c> (on the server): puts the rig on the road just before the first loose log so the autodriving client shoves it.
    /// </summary>
    public sealed class NetSmokeFreeTest : MonoBehaviour
    {
        private bool _free, _log, _build, _mounts, _raft;
        private float _nextPrint, _nextStep, _liveAt = -1f;
        private int _step;
        private Vector3 _secondPos;
        private int _attempts;
        private bool _warped;
        private float _resetAt, _checkAt, _reboardAt;
        private bool _oar;
        private readonly StringBuilder _sb = new StringBuilder();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            bool free = false, log = false, build = false, mounts = false, raft = false, oar = false;
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a == "-freetest") free = true;
                else if (a == "-logtest") log = true;
                else if (a == "-buildtest") build = true;
                else if (a == "-mountstest") mounts = true;
                else if (a == "-raftnet") raft = true;
                else if (a == "-oarnet") oar = true;
            }

            if (!free && !log && !build && !mounts && !raft && !oar) return;
            var go = new GameObject("NetSmokeFreeTest");
            var t = go.AddComponent<NetSmokeFreeTest>();
            t._free = free;
            t._log = log;
            t._build = build;
            t._mounts = mounts;
            t._raft = raft;
            t._oar = oar;
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            if (!InstanceFinder.IsClientStarted && !InstanceFinder.IsServerStarted) return;
            bool server = InstanceFinder.IsServerStarted;
            if (_liveAt < 0f)
            {
                bool ready = server ? NetworkedVehicle.All.Count > 0 : BuildBridge.Ready && PlayerBridge.Local != null && PlayerBridge.Local.Root != null;
                if (!ready) return;
                _liveAt = Time.realtimeSinceStartup;
                _nextStep = _liveAt + 6f;
            }

            if (_log && server && !_warped && Time.realtimeSinceStartup >= _nextStep) WarpBeforeLog();
            // FC_RAFTRESET=1: the owner's "boat in the river, Backspace, try again": raft cast off with the rig aboard, 8 s of drifting, then the player's Backspace path; the raft must be back at its mooring.
            if (_raft && server && System.Environment.GetEnvironmentVariable("FC_RAFTRESET") == "1")
            {
                if (!_warped && Time.realtimeSinceStartup >= _nextStep) { _warped = true; _resetAt = Time.realtimeSinceStartup + 8f; DevRig.WarpToRide(2f, true); Debug.Log("[RAFTRESET] rig + raft warped onto the ride, drifting 8 s"); }
                else if (_warped && _resetAt > 0f && Time.realtimeSinceStartup >= _resetAt)
                {
                    _resetAt = -1f;
                    Debug.Log("[RAFTRESET] before Backspace: moored=" + DevRig.RaftMoored + " rig=" + NetworkedVehicle.All[0].transform.position);
                    bool ok = NetworkedVehicle.All[0].ServerUnstick(out float left);
                    Debug.Log("[RAFTRESET] Backspace accepted=" + ok + " cooldownLeft=" + left);
                    _checkAt = Time.realtimeSinceStartup + 2f;
                }
                else if (_reboardAt > 0f && Time.realtimeSinceStartup >= _reboardAt)
                {
                    _reboardAt = -1f;
                    Vector3 rp = NetworkedVehicle.All[0].transform.position;
                    Debug.Log("[RAFTRESET] reboard check 14 s later: moored=" + DevRig.RaftMoored + " rig=" + rp + " raft=" + NetworkedBarge.All[0].transform.position + " => " + (!DevRig.RaftMoored && Vector3.Distance(rp, NetworkedBarge.All[0].transform.position) < 12f && rp.y > NetworkedBarge.All[0].transform.position.y - 0.5f ? "PASS reboarded and cast off, rig on the raft" : "FAIL rig not on the raft"));
                }
                else if (_checkAt > 0f && Time.realtimeSinceStartup >= _checkAt)
                {
                    _checkAt = -1f; _reboardAt = Time.realtimeSinceStartup + 14f;
                    Debug.Log("[RAFTRESET] after Backspace: moored=" + DevRig.RaftMoored + " rig=" + NetworkedVehicle.All[0].transform.position + " => " + (DevRig.RaftMoored && NetworkedVehicle.All[0].transform.position.z > -60f && NetworkedVehicle.All[0].transform.position.z < 0f ? "PASS(mooring reset + rig on harbour quay; reboard not covered)" : "FAIL"));
                }
            }
            else if (_raft && server && !_warped && Time.realtimeSinceStartup >= _nextStep) { _warped = true; DevRig.WarpToQuayAt(0f, AmazonLayout.HarborDockZ + 24f); Debug.Log("[FREETEST] warped the rig to the quay"); }
            // D-raft-7 parity: once the driver and a rider are seated, the host casts the raft off with the rig on it; the rider takes an oar (-autooar)
            if (_oar && server && !_warped && Seated() >= 2) { _warped = true; DevRig.WarpToRide(2f, true); Debug.Log("[FREETEST] rig and raft warped onto the river ride"); }
            if (_build && !server && Time.realtimeSinceStartup >= _nextStep) BuildStep();
            if (_free && !server && Time.realtimeSinceStartup >= _nextStep) FreeStep();
            if (Time.realtimeSinceStartup >= _nextPrint)
            {
                _nextPrint = Time.realtimeSinceStartup + 1f;
                Print(server);
            }
        }

        private static int Seated()
        {
            int n = 0;
            foreach (NetworkedPlayer p in NetworkedPlayer.ServerAll) if (p != null && p.InSeat) n++;
            return n;
        }

        private void WarpBeforeLog()
        {
            NetworkedProp log = FindLog(0);
            if (log == null) { _nextStep += 1f; return; }
            Vector3 p = log.transform.position;
            if (!LevelContext.Current.NearestTrack(new Vector2(p.x, p.z), 40f, out _, out int i) || i + 1 >= LevelContext.Current.Track.Length) { _warped = true; Debug.Log("[FREETEST] no track near the log"); return; }
            Vector2 d2 = (LevelContext.Current.Track[i + 1] - LevelContext.Current.Track[i]).normalized;
            var dir = new Vector3(d2.x, 0f, d2.y);
            Vector3 at = p - dir * 16f;
            at.y = p.y + 3f;
            if (Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)) at.y = hit.point.y + 0.8f;
            _warped = true;
            NetworkedVehicle.All[0].ServerWarpTo(new CheckpointPose(at, Quaternion.LookRotation(dir, Vector3.up), 0f, false));
            Debug.Log("[FREETEST] warped the rig to " + at + " heading " + dir + " (log at " + p + ")");
        }

        private void FreeStep()
        {
            BuildBridge.DevIgnoreRange = true;
            Transform me = PlayerBridge.Local.Root;
            var offsets = new[] { new Vector3(4f, 0f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, -5f) };
            if (_step == 0 || _step == 1)
            {
                int before = FreeCount();
                if (_attempts > 0 && FreeCount() > _step) { _step++; _attempts = 0; return; }
                Vector3 pos = me.position + offsets[_attempts % offsets.Length] * (_step == 0 ? 1f : 1.6f) + Vector3.up * 1.2f;
                if (_attempts > 0 && _attempts % offsets.Length == 0) pos += Vector3.up * 2f;
                Quaternion rot = Quaternion.Euler(0f, 30f * (_step + 1), 0f);
                BuildBridge.RequestPlaceFree(BuildKind.FreePlank, pos, rot);
                if (_step == 1) _secondPos = pos;
                _attempts++;
                _nextStep = Time.realtimeSinceStartup + 2.5f;
                Debug.Log("[FREETEST] client asks to put plank " + (_step + 1) + " down at " + pos + " (attempt " + _attempts + ", pieces " + before + ")");
                if (_attempts > 8) _step = 99;
            }
            else if (_step == 2)
            {
                _nextStep = Time.realtimeSinceStartup + 4f;
                _step = 3;
            }
            else if (_step == 3)
            {
                // take the second plank apart: the nearest piece to where it was dropped (it has settled a little way down)
                NetworkedBuildPiece best = null;
                float bestD = float.MaxValue;
                foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All)
                {
                    if (p == null || !p.IsFree) continue;
                    float d = (p.transform.position - _secondPos).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = p; }
                }

                if (best != null)
                {
                    Debug.Log("[FREETEST] client picks up the plank at " + best.transform.position + " (stock " + StockCount(false) + ")");
                    BuildBridge.RequestDeconstruct(best.ObjectId);
                }

                _step = 4;
                _nextStep = float.MaxValue;
            }
        }

        private NetworkedBuildPiece _barrel;
        private int _wantCount;
        private bool _asked;

        /// <summary>-buildtest (driving client): barrel, a plank over it (emergent seesaw hinge), a spring pad and a ramp, all asked of the host; refused spots are retried elsewhere.</summary>
        private void BuildStep()
        {
            BuildBridge.DevIgnoreRange = true;
            if (_asked) { if (FreeCount() >= _wantCount) { _step++; _attempts = 0; } else _attempts++; _asked = false; }
            if (_attempts > 10 || _step > 3) { _nextStep = float.MaxValue; return; }
            Vector3 me = PlayerBridge.Local.Root.position;
            float r = 7f + 2.5f * _attempts;
            float ang = (_step * 90f + _attempts * 55f) * Mathf.Deg2Rad;
            Vector3 off = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
            Vector3 at = me + off + Vector3.up * 1.5f;
            if (!Physics.Raycast(at + Vector3.up * 20f, Vector3.down, out RaycastHit gh, 40f, ~0, QueryTriggerInteraction.Ignore) || gh.collider.GetComponentInParent<NetworkedBuildPiece>() != null)
            {
                _attempts++; _nextStep = Time.realtimeSinceStartup + 0.2f; return; // no solid ground here (a barrel would fall out of the world)
            }

            at.y = gh.point.y + 0.9f;
            _nextStep = Time.realtimeSinceStartup + 3.5f;
            _wantCount = FreeCount() + 1;
            switch (_step)
            {
                case 0: BuildBridge.RequestPlaceFree(BuildKind.FreeBarrel, at, Quaternion.identity); break;
                case 1:
                    _barrel = null;
                    foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All) if (p != null && p.IsFree && p.Kind == BuildKind.FreeBarrel && p.transform.position.y > -5f) _barrel = p;
                    BuildBridge.RequestPlaceFree(BuildKind.FreePlank, _barrel != null ? _barrel.transform.position + Vector3.up * 0.9f : at, Quaternion.Euler(0f, 90f, 0f));
                    break;
                case 2: BuildBridge.RequestPlaceFree(BuildKind.FreeSpring, at, Quaternion.identity); break;
                case 3: BuildBridge.RequestPlaceFree(BuildKind.FreeRamp, at, Quaternion.identity); break;
            }

            _asked = true;
            Debug.Log("[FREETEST] client build step " + _step + " attempt " + _attempts + " at " + at);
        }

        private static int FreeCount()
        {
            int n = 0;
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All) if (p != null && p.IsFree && p.IsSpawned) n++;
            return n;
        }

        private static int StockCount(bool server) => server && VehicleInventory.Instance != null ? VehicleInventory.Instance.ServerCountInVehicle(ItemId.Plank) : InventoryHub.Vehicle.Count(ItemId.Plank);

        private static NetworkedProp FindLog(int index)
        {
            var logs = new List<NetworkedProp>();
            foreach (NetworkedProp p in FindObjectsByType<NetworkedProp>(FindObjectsSortMode.None)) if (p != null && p.name.StartsWith("NetworkedLog")) logs.Add(p);
            logs.Sort((a, b) => a.transform.position.z.CompareTo(b.transform.position.z) != 0 ? a.transform.position.z.CompareTo(b.transform.position.z) : a.transform.position.x.CompareTo(b.transform.position.x));
            return index < logs.Count ? logs[index] : null;
        }

        private void Print(bool server)
        {
            _sb.Clear();
            _sb.Append("[FREETEST] role=").Append(server ? "server" : "client");
            var frees = new List<NetworkedBuildPiece>();
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All) if (p != null && p.IsFree && p.IsSpawned) frees.Add(p);
            frees.Sort((a, b) => a.NetworkObject.ObjectId.CompareTo(b.NetworkObject.ObjectId));
            _sb.Append(" free=").Append(frees.Count).Append(" stock=").Append(StockCount(server));
            foreach (NetworkedBuildPiece p in frees) _sb.Append(" piece").Append(p.NetworkObject.ObjectId).Append("=").Append(Fmt(p.transform.position)).Append("/").Append(p.transform.rotation.eulerAngles.y.ToString("F0"));
            var logs = new List<NetworkedProp>();
            foreach (NetworkedProp p in FindObjectsByType<NetworkedProp>(FindObjectsSortMode.None)) if (p != null && p.name.StartsWith("NetworkedLog")) logs.Add(p);
            logs.Sort((a, b) => a.NetworkObject.ObjectId.CompareTo(b.NetworkObject.ObjectId));
            int props = 0;
            foreach (NetworkedProp p in FindObjectsByType<NetworkedProp>(FindObjectsSortMode.None)) if (p != null && !p.name.StartsWith("NetworkedLog")) props++;
            _sb.Append(" otherProps=").Append(props).Append(" logs=").Append(logs.Count);
            foreach (NetworkedProp p in logs) _sb.Append(" log").Append(p.NetworkObject.ObjectId).Append("=").Append(Fmt(p.transform.position)).Append("/").Append(p.transform.rotation.eulerAngles.y.ToString("F0"));
            if (NetworkedBarge.All.Count > 0 && NetworkedBarge.All[0] != null)
            {
                NetworkedBarge nb = NetworkedBarge.All[0];
                _sb.Append(" raft=").Append(Fmt(nb.transform.position)).Append("/").Append(nb.transform.rotation.eulerAngles.y.ToString("F0")).Append(" moored=").Append(nb.Barge.Moored).Append(" docked=").Append(nb.Barge.Docked);
            }

            NetworkedVehicle mv = FindFirstObjectByType<NetworkedVehicle>();
            if (mv != null) _sb.Append(" mounts=").Append(mv.Mounts);
            if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null) _sb.Append(" car=").Append(Fmt(NetworkedVehicle.All[0].transform.position));
            Debug.Log(_sb.ToString());
        }

        private static string Fmt(Vector3 v) => "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2") + ")";
    }
}
