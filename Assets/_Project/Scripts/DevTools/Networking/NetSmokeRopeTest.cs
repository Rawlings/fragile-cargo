using System.Text;
using FishNet;
using FragileCargo.Core.Build;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Smoke only (<c>-ropetest</c>, no effect otherwise). The client (which owns the bus) ties a zipline near itself, rides it, then ties a tow line from the bus
    /// to a point ahead and lets it pull. Both processes print one <c>[ROPETEST]</c> line a second (zip state, bus pose, bus speed); the client also prints the largest
    /// distance between the carriage it showed and the host's. <c>Tools/net_smoke.py --ropetest</c> scores them.
    /// </summary>
    public sealed class NetSmokeRopeTest : MonoBehaviour
    {
        private float _liveAt = -1f, _nextStep, _nextPrint;
        private int _stage, _attempts;
        private float _maxDiv, _maxZipS, _towStart = -1f;
        private Vector3 _busAtTow;
        private readonly StringBuilder _sb = new StringBuilder();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a != "-ropetest") continue;
                var go = new GameObject("NetSmokeRopeTest");
                go.AddComponent<NetSmokeRopeTest>();
                DontDestroyOnLoad(go);
                return;
            }
        }

        private void Update()
        {
            if (!InstanceFinder.IsClientStarted && !InstanceFinder.IsServerStarted) return;
            bool server = InstanceFinder.IsServerStarted;
            if (_liveAt < 0f)
            {
                bool ready = server ? NetworkedVehicle.Rig != null : BuildBridge.Ready && PlayerBridge.Local != null && PlayerBridge.Local.Root != null && NetworkedVehicle.Rig != null;
                if (!ready)
                {
                    if (Time.realtimeSinceStartup > _nextPrint) { _nextPrint = Time.realtimeSinceStartup + 3f; Debug.Log("[ROPETEST] waiting: server=" + server + " buildReady=" + BuildBridge.Ready + " player=" + (PlayerBridge.Local != null) + " vehicles=" + (NetworkedVehicle.Rig != null)); }
                    return;
                }

                _liveAt = Time.realtimeSinceStartup;
                _nextStep = _liveAt + 6f;
            }

            BuildAgent agent = BuildBridge.Local;
            if (!server && agent != null)
            {
                BuildBridge.DevIgnoreRange = true;
                if (agent.Riding && agent.ZipDivergence > _maxDiv) _maxDiv = agent.ZipDivergence;
                if (agent.Zip.Rope != 0 && agent.Zip.S > _maxZipS) _maxZipS = agent.Zip.S;
                if (Time.realtimeSinceStartup >= _nextStep) Step(agent);
            }
            else if (server && BuildAgent.Agents.Count > 0)
            {
                foreach (BuildAgent a in BuildAgent.Agents) if (a.Zip.S > _maxZipS) _maxZipS = a.Zip.S;
            }

            if (Time.realtimeSinceStartup >= _nextPrint) { _nextPrint = Time.realtimeSinceStartup + 1f; Print(server, agent); }
        }

        private void Step(BuildAgent agent)
        {
            Vector3 me = PlayerBridge.Local.Root.position;
            switch (_stage)
            {
                case 0: // zipline: hands-height start beside the player, sloping 4 m down over ~22 m; the host refuses a blocked chord, so try other headings
                {
                    if (agent.DevRopeCount(RopeKind.Zipline) > 0) { _stage = 1; _attempts = 0; _nextStep = Time.realtimeSinceStartup; break; }
                    // pick the first of 24 headings whose far end (2.3 m over the ground) is clearly below the start and whose chord is clear
                    Vector3 a = me, b = me;
                    bool found = false;
                    for (int h = 0; h < 72 && !found; h++)
                    {
                        float yaw = ((h % 24) * 15f + _attempts * 7f) * Mathf.Deg2Rad;
                        float lift = (h / 24) * 2.5f; // 0, 2.5, 5 m: the rider hops up to a higher start if the ground rises all around
                        Vector3 dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                        a = me + dir * 0.5f + Vector3.up * (2.4f + lift);
                        b = a + dir * 16f;
                        if (!Physics.Raycast(b + Vector3.up * 60f, Vector3.down, out RaycastHit gh, 120f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        b.y = gh.point.y + 2.3f;
                        if (b.y < a.y - 1f && RopeMath.CheckSpan(RopeKind.Zipline, a, b) == RopeVerdict.None && RopeBridge.IsClear(a, b)) found = true;
                    }

                    if (!found) Debug.Log("[ROPETEST] no clear heading from " + me);
                    RopeBridge.Place(RopeKind.Zipline, a, b, 0);
                    _nextStep = Time.realtimeSinceStartup + 1.5f;
                    _attempts++;
                    Debug.Log("[ROPETEST] client ties zipline attempt " + _attempts + " " + a + " -> " + b);
                    if (_attempts > 6) _stage = 99;
                    break;
                }
                case 1:
                    Debug.Log("[ROPETEST] client grabs the zipline: " + agent.DevStartRide());
                    _stage = 2;
                    _nextStep = Time.realtimeSinceStartup + 9f; // ~5 s ride
                    break;
                case 2: // tow line: the bus end at its nose, the fixed end ~14 m ahead of it
                {
                    NetworkedVehicle bus = NetworkedVehicle.Rig;
                    if (agent.DevRopeCount(RopeKind.TowLine) > 0) { _stage = 3; _towStart = Time.realtimeSinceStartup; _busAtTow = bus.transform.position; _nextStep = float.MaxValue; break; }
                    float yaw = _attempts * 60f;
                    Vector3 local = new Vector3(0f, 0.7f, 2.2f);
                    Vector3 dirW = Quaternion.Euler(0f, yaw, 0f) * bus.transform.forward;
                    Vector3 anchor = bus.transform.TransformPoint(local) + dirW * 14f;
                    RopeBridge.Place(RopeKind.TowLine, local, anchor, 1);
                    _attempts++;
                    _nextStep = Time.realtimeSinceStartup + 1.5f;
                    Debug.Log("[ROPETEST] client ties tow line attempt " + _attempts + " anchor " + anchor);
                    if (_attempts > 6) _stage = 99;
                    break;
                }
                default:
                    _nextStep = float.MaxValue;
                    break;
            }
        }

        private void Print(bool server, BuildAgent agent)
        {
            _sb.Clear();
            _sb.Append("[ROPETEST] role=").Append(server ? "server" : "client").Append(" stage=").Append(_stage);
            int zips = 0, tows = 0;
            Vector3 busPos = Vector3.zero;
            float busSpeed = 0f;
            foreach (BuildAgent a in BuildAgent.Agents) { zips += a.DevRopeCount(RopeKind.Zipline); tows += a.DevRopeCount(RopeKind.TowLine); }
            _sb.Append(" zips=").Append(zips).Append(" tows=").Append(tows);
            if (agent != null) _sb.Append(" zipRope=").Append(agent.Zip.Rope).Append(" zipS=").Append(agent.Zip.S.ToString("F2")).Append(" zipDone=").Append(agent.Zip.Done);
            _sb.Append(" maxZipS=").Append(_maxZipS.ToString("F2")).Append(" maxDiv=").Append(_maxDiv.ToString("F2"));
            if (NetworkedVehicle.Rig != null)
            {
                NetworkedVehicle v = NetworkedVehicle.Rig;
                busPos = v.transform.position;
                if (v.Vehicle != null && v.Vehicle.Body != null) busSpeed = v.Vehicle.Body.linearVelocity.magnitude;
                _sb.Append(" bus=(").Append(busPos.x.ToString("F2")).Append(",").Append(busPos.y.ToString("F2")).Append(",").Append(busPos.z.ToString("F2")).Append(")");
                _sb.Append(" busSpeed=").Append(busSpeed.ToString("F2"));
            }

            if (_towStart >= 0f) _sb.Append(" towMoved=").Append((busPos - _busAtTow).magnitude.ToString("F2"));
            Debug.Log(_sb.ToString());
        }
    }
}
