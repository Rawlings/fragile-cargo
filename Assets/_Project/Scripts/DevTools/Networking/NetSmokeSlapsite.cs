using System.Text;
using FishNet;
using FragileCargo.Core.Level;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Smoke only (command line, no effect otherwise): one scripted slapstick site. <c>-slapsite SaltLedge|CrankGap|Flinger|Millstone|BigJump</c> (host + clients): the host puts the rig
    /// <c>back</c> m before the site and the autodriving client (a bot DRIVER ALONE, no helper) tries to get through. <c>-slapfast</c> divides the solo-fallback countdowns by 5 so a run fits the one-minute rule.
    /// Every second every process prints one <c>[SLAPSITE]</c> line (device states near the site, rig position in the site frame, event counts); <c>Tools/net_smoke.py --slapsite</c> compares host with client.
    /// </summary>
    public sealed class NetSmokeSlapsite : MonoBehaviour
    {
        private SlapstickTerrain.SiteId _id;
        private float _liveAt = -1f, _nextPrint;
        private bool _warped;
        private static bool s_rider;   // -slaprider: the (unseated) host player plays the rider of the site: Flinger = stand on the cradle and get slammed, Millstone = stand on the plate
        private float _riderT = -1f; private bool _slammed;
        private NetworkedVehicle _rig;   // cached once (smoke diagnostics, never per frame)
        private int _events;
        private float _maxS = -999f;
        private readonly System.Collections.Generic.Dictionary<int, int> _lastFlags = new System.Collections.Generic.Dictionary<int, int>();
        private readonly System.Collections.Generic.Dictionary<int, float> _maxA = new System.Collections.Generic.Dictionary<int, float>();
        private readonly System.Collections.Generic.Dictionary<int, bool> _hi = new System.Collections.Generic.Dictionary<int, bool>();
        private readonly StringBuilder _sb = new StringBuilder();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            int id = -1;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == "-slapfast") SlapstickWorld.FallbackScale = 0.2f;
                else if (a[i] == "-slaprider") s_rider = true;
                else if (a[i] == "-slapsite" && i + 1 < a.Length && System.Enum.TryParse(a[i + 1], true, out SlapstickTerrain.SiteId sid)) id = (int)sid;
            }

            if (id < 0) return;
            var go = new GameObject("NetSmokeSlapsite");
            go.AddComponent<NetSmokeSlapsite>()._id = (SlapstickTerrain.SiteId)id;
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            if (!InstanceFinder.IsClientStarted && !InstanceFinder.IsServerStarted) return;
            bool server = InstanceFinder.IsServerStarted;
            if (_rig == null) { _rig = server ? (NetworkedVehicle.All.Count > 0 ? NetworkedVehicle.All[0] : null) : FindFirstObjectByType<NetworkedVehicle>(); if (_rig == null) return; }
            if (_liveAt < 0f) _liveAt = Time.realtimeSinceStartup;
            SlapstickTerrain.Site st = SlapstickTerrain.Get(_id);
            // the bot driver only drives from the driver's seat: a warp made while the walker is still on foot (BigJump's 1.5 km hop, 2026-12-18) leaves the rig driverless and parked, so seat the player first (D-solo-1 smoke)
            bool seated = false;
            if (server) foreach (NetworkedPlayer pl in NetworkedPlayer.ServerAll) if (pl != null && pl.InSeat) seated = true;
            if (server && s_rider) seated = true;
            if (server && !_warped && !seated && Time.realtimeSinceStartup - _liveAt > 1.5f && NetworkedPlayer.ServerAll.Count > 0 && NetworkedPlayer.ServerAll[0] != null) { NetworkedPlayer.ServerAll[0].DevSeat(FragileCargo.Core.SeatBook.DriverSeat); seated = NetworkedPlayer.ServerAll[0].InSeat; Debug.Log("[SLAPSITE] DevSeat driver: " + seated); }
            if (server && !_warped && Time.realtimeSinceStartup - _liveAt > 2f && (seated || Time.realtimeSinceStartup - _liveAt > 6f))
            {
                _warped = true;
                float back = _id == SlapstickTerrain.SiteId.BigJump ? 70f : 34f;
                Vector2 w = SlapstickTerrain.World(st, -back, 0f);
                var at = new Vector3(w.x, 400f, w.y);
                float hm = FragileCargo.Core.Level.DesertHeight.Height(w.x, w.y);
                if (Physics.Raycast(at, Vector3.down, out RaycastHit hit, 800f, ~0, QueryTriggerInteraction.Ignore)) { Debug.Log("[SLAPSITE] warp ray hit " + hit.collider.name + " at y=" + hit.point.y.ToString("F1") + " (heightmap " + hm.ToString("F1") + ")"); at.y = hit.point.y + 1.0f; }
                var dir = new Vector3(st.F.D.x, 0f, st.F.D.y);
                CheckpointPose pose = new CheckpointPose(at, Quaternion.LookRotation(dir, Vector3.up), 0f, false);
                // a FollowRoad site's real road swings away from the site frame's straight line: the straight point 130 m back is the vista canyon floor (y=-20), so put the rig ON the road at the same arc distance
                if (st.FollowRoad) { pose = CheckpointRules.PoseAtArc(st.Arc - back, false); at = pose.Position; Debug.Log("[SLAPSITE] FollowRoad site: warping onto the road at arc " + (st.Arc - back).ToString("F0")); }
                _rig.ServerWarpTo(pose);
                Debug.Log("[SLAPSITE] warped the rig " + back + " m before " + _id + " at " + at);
            }

            if (server && s_rider && _warped) RiderStep(st);

            if (Time.realtimeSinceStartup >= _nextPrint) { _nextPrint = Time.realtimeSinceStartup + 1f; Print(server, st); }
        }

        /// <summary>Scripted rider (smoke): 2 s after the warp put the player on the cradle / plate; the Flinger run then drops a 250 kg slam body on the stomp end 3 s later. Logs [SLAPRIDER] every 0.25 s: player and stone in the site frame.</summary>
        private void RiderStep(SlapstickTerrain.Site st)
        {
            if (NetworkedPlayer.ServerAll.Count == 0 || NetworkedPlayer.ServerAll[0] == null) return;
            NetworkedPlayer pl = NetworkedPlayer.ServerAll[0];
            if (_riderT < 0f) _riderT = Time.realtimeSinceStartup;
            float t = Time.realtimeSinceStartup - _riderT;
            bool fl = _id == SlapstickTerrain.SiteId.Flinger;
            float lat = fl ? FragileCargo.Core.Level.SlapGateGeometry.FlingerLat : 0f;
            Vector2 spot = fl ? SlapstickTerrain.World(st, FragileCargo.Core.Level.SlapGateGeometry.CradleS, lat) : SlapstickTerrain.World(st, -9.5f, -4.9f);
            if (!_riderMoved && t > 2f)
            {
                _riderMoved = true;
                float gy = Physics.Raycast(new Vector3(spot.x, 400f, spot.y), Vector3.down, out RaycastHit h, 800f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : 0f;
                pl.DevMoveTo(new Vector3(spot.x, gy + 0.6f, spot.y));
                Debug.Log("[SLAPRIDER] player moved to " + spot + " ground " + gy.ToString("F2") + " fxprobe=" + FragileCargo.Networking.FxProbeHooks.Enabled);
            }

            if (fl && !_slammed && t > 5f)
            {
                _slammed = true;
                Vector2 stomp = SlapstickTerrain.World(st, FragileCargo.Core.Level.SlapGateGeometry.FlingerBoardS - FragileCargo.Core.Level.SlapGateGeometry.CradleOffset, lat);
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.name = "SlamProbe"; c.transform.position = new Vector3(stomp.x, DesertGroundY(stomp) + 4.5f, stomp.y); c.transform.localScale = Vector3.one * 0.9f;
                var rb = c.AddComponent<Rigidbody>(); rb.mass = 250f;
                Debug.Log("[SLAPRIDER] slam body dropped");
            }

            if (t - _riderLog >= 0.25f)
            {
                _riderLog = t;
                Vector3 p = pl.ServerPosition; Vector2 c0 = SlapstickTerrain.World(st, 0f, 0f), d = new Vector2(p.x, p.z) - c0;
                var sb = new StringBuilder("[SLAPRIDER] t=").Append(t.ToString("F2")).Append(" player s=").Append(Vector2.Dot(d, st.F.D).ToString("F1")).Append(" l=").Append(Vector2.Dot(d, st.F.R).ToString("F1")).Append(" y=").Append(p.y.ToString("F2"));
                for (int i = 0; i < SlapstickWorld.Devices.Count; i++)
                    if (SlapstickWorld.Devices[i] is MillstoneTrap mt && mt.Stone != null)
                    {
                        Vector3 q = mt.Stone.position; Vector2 e = new Vector2(q.x, q.z) - c0;
                        sb.Append(" stone s=").Append(Vector2.Dot(e, st.F.D).ToString("F1")).Append(" l=").Append(Vector2.Dot(e, st.F.R).ToString("F1")).Append(" y=").Append(q.y.ToString("F2")).Append(" phase=").Append(mt.Phase).Append(" roadOpen=").Append(mt.RoadOpen.ToString("F2"));
                    }
                    else if (SlapstickWorld.Devices[i] is GateLatch gl) sb.Append(" gate open=").Append(gl.Open.ToString("F2")).Append(" presses=").Append(gl.Presses);
                    else if (SlapstickWorld.Devices[i] is PlankFlinger pf) sb.Append(" flings=").Append(pf.Flings).Append(" launch=").Append(pf.LastLaunchSpeed.ToString("F1"));
                Debug.Log(sb.ToString());
            }
        }

        private static float DesertGroundY(Vector2 p) => Physics.Raycast(new Vector3(p.x, 400f, p.y), Vector3.down, out RaycastHit h, 800f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : 0f;
        private bool _riderMoved; private float _riderLog;

        private void Print(bool server, SlapstickTerrain.Site st)
        {
            Vector3 rig = _rig.transform.position;
            Vector2 d = new Vector2(rig.x, rig.z) - SlapstickTerrain.World(st, 0f, 0f);
            float s = Vector2.Dot(d, st.F.D), l = Vector2.Dot(d, st.F.R);
            _maxS = Mathf.Max(_maxS, s);
            float far = st.Trench ? st.G1 + 2f : st.Flat ? 90f : 8.5f;   // past the far deck's start / through the gate and its pylons
            _sb.Clear();
            _sb.Append("[SLAPSITE] ").Append(server ? "server" : "client").Append(' ').Append(_id).Append(" rigS=").Append(s.ToString("F1")).Append(" rigL=").Append(l.ToString("F1")).Append(" y=").Append(rig.y.ToString("F1"))
               .Append(" maxS=").Append(_maxS.ToString("F1")).Append(" crossed=").Append(_maxS > far ? 1 : 0).Append(" warped=").Append(s > -90f && s < 120f ? 1 : 0);
            Vector2 c = SlapstickTerrain.World(st, 0f, 0f);
            for (int i = 0; i < SlapstickWorld.Devices.Count; i++)
            {
                SlapstickDevice dev = SlapstickWorld.Devices[i];
                if (dev == null || (new Vector2(dev.transform.position.x, dev.transform.position.z) - c).sqrMagnitude > 70f * 70f) continue;
                SlapState sp = dev.Capture();
                float open = dev is MillstoneTrap ? (sp.Flags >> 2) / 63f : sp.A;   // the millstone's road gate is packed into the flags
                int key = dev.Id;
                bool hi = sp.A > 0.9f || (sp.Flags != 0 && !(dev is BounceTarp));
                int fl = dev is MillstoneTrap ? (sp.Flags & 3) : sp.Flags;
                if (_lastFlags.TryGetValue(key, out int lf) && lf != fl) _events++;
                _lastFlags[key] = fl;
                _maxA[key] = Mathf.Max(_maxA.TryGetValue(key, out float m) ? m : 0f, open);
                if (open > 0.5f && (!_hi.TryGetValue(key, out bool was) || !was)) { _events++; }
                _hi[key] = open > 0.5f;
                _sb.Append(" dev").Append(key).Append('=').Append(dev.GetType().Name).Append(':').Append(sp.Flags).Append(':').Append(open.ToString("F2")).Append(':').Append(sp.B.ToString("F2")).Append(":max").Append(_maxA[key].ToString("F2"));
                if (dev is RunawayWheel rw) _sb.Append(" bowls=").Append(rw.RigBowls);
                else if (dev is SaltGust sg) _sb.Append(" pushes=").Append(sg.RigPushes).Append(" sails=").Append(sp.Pos.x.ToString("F2")).Append(':').Append(sp.Pos.y.ToString("F2")).Append(':').Append(sp.Pos.z.ToString("F2"));
                else if (dev is CrumblingCauseway cw) _sb.Append(" cwPushes=").Append(cw.RigPushes).Append(" sag=").Append(sp.Pos.x.ToString("F2")).Append(':').Append(sp.Pos.y.ToString("F2")).Append(':').Append(sp.Pos.z.ToString("F2"));
                if (hi) { }
            }

            if (NetworkedCrate.All.Count > 0 && NetworkedCrate.All[0] != null && NetworkedCrate.All[0].Crate != null && NetworkedTrailer.All.Count > 0 && NetworkedTrailer.All[0] != null && NetworkedTrailer.All[0].LoadDeck != null)
                _sb.Append(" crateD=").Append(Vector3.Distance(NetworkedCrate.All[0].Crate.Body.position, NetworkedTrailer.All[0].LoadDeck.position).ToString("F2")).Append(" crateInt=").Append(NetworkedCrate.All[0].Crate.Integrity.ToString("F1"));
            _sb.Append(" events=").Append(_events);
            Debug.Log(_sb.ToString());
        }
    }
}
