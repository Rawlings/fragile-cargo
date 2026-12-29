using FragileCargo.Core.Build;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Scripted build checks for headless / screenshot runs (command-line only, no effect otherwise):
    /// <c>-autobuild</c> the driver's player asks the host for a Plank Bridge at the broken creek bridge as its car approaches and the log shows the car crossing it;
    /// <c>-buildtour</c> an on-foot player opens build mode and places a ramp, jump, stairs, barrels and a seesaw in front of the camera one by one (screenshots), then
    /// makes the barrels collapse; <c>-gorgetest</c> the driver builds a log bridge on the shoulder beside the intact gorge bridge, drives the rig over it
    /// (<c>[BUILD] bridge carried car</c>), then is put back and tries again with a forced overload (<c>[BUILD] collapse</c>). Output lines start with <c>[BUILD]</c>.
    /// </summary>
    public sealed class BuildSmoke : MonoBehaviour
    {
        private bool _autoBuild, _tour, _gorge;
        private float _startedAt = -1f, _nextTry, _nextReport, _nextWait;
        private int _tries, _step;
        private float _stepAt;
        private bool _crossed, _requested, _placedThisStep;
        private float _peakLoad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            bool auto = false, tour = false, gorge = false;
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a == "-autobuild") auto = true;
                else if (a == "-buildtour") tour = true;
                else if (a == "-gorgetest") gorge = true;
            }

            if (!auto && !tour && !gorge) return;
            Debug.Log("[BUILD] smoke installed (autobuild=" + auto + " tour=" + tour + " gorgetest=" + gorge + ")");
            var go = new GameObject("BuildSmoke");
            var smoke = go.AddComponent<BuildSmoke>();
            smoke._autoBuild = auto;
            smoke._tour = tour;
            smoke._gorge = gorge;
        }

        private void Update()
        {
            if (_gorge && Time.realtimeSinceStartup >= _nextWait)
            {
                _nextWait = Time.realtimeSinceStartup + 5f;
                Debug.Log(string.Format("[BUILD] smoke waiting: ready={0} player={1} driving={2} vehicle={3}", BuildBridge.Ready, PlayerBridge.Local != null && PlayerBridge.Local.Root != null, PlayerBridge.LocalDriving, PlayerBridge.LocalDriving));
            }

            if (!BuildBridge.Ready || PlayerBridge.Local == null || PlayerBridge.Local.Root == null) return;
            if (_startedAt < 0f) _startedAt = Time.realtimeSinceStartup;
            float now = Time.realtimeSinceStartup - _startedAt;
            if (_autoBuild) AutoBuild(now);
            if (_tour) Tour(now);
            if (_gorge) Gorge(now);
        }

        // ---- -gorgetest ----------------------------------------------------------------------------------------------------

        private const float ShoulderOffset = 4.7f;   // m beside the track centre line: the intact bridge deck is +-2.75 m
        private int _gstep;
        private float _gAt, _gNextReport;
        private bool _gSawBuilt, _gCarried, _gCollapsed, _gRecovered;
        private float _gPeakLoad, _gBuiltSpan, _gCarryProgress;
        private float _gMinY = float.MaxValue;

        private static Vector3 ShoulderPoint(AmazonLayout.CreekCrossing c, float along, float lateral)
        {
            var dir = new Vector3(c.Dir.x, 0f, c.Dir.y).normalized;
            var right = new Vector3(dir.z, 0f, -dir.x);
            Vector3 p = new Vector3(c.Center.x, c.DeckY, c.Center.y) + dir * along + right * lateral;
            if (BuildPlacement.GroundAt(p.x, p.z, c.DeckY + 8f, out float y)) p.y = y;
            return p;
        }

        private void Gorge(float now)
        {
            BuildConfig cfg = BuildBridge.Config;
            if (cfg == null || !PlayerBridge.LocalDriving) return;
            Vector3 carPos = PlayerBridge.Local.Root.position; // the driver sits in the car: its seat is the car
            AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[0];
            var dir = new Vector3(c.Dir.x, 0f, c.Dir.y).normalized;
            Vector3 centre = new Vector3(c.Center.x, c.DeckY, c.Center.y);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float lip = AmazonHeight.CrossingLipHalf(0);
            float progress = Vector3.Dot(new Vector3(carPos.x - centre.x, 0f, carPos.z - centre.z), dir);
            if (_gstep >= 3) _gMinY = Mathf.Min(_gMinY, carPos.y);
            bool stands = NetworkedBuildPieceInfo.Describe(centre, lip + 6f);
            if (stands) _gPeakLoad = Mathf.Max(_gPeakLoad, NetworkedBuildPieceInfo.Load);
            if (_gSawBuilt && !stands && !_gCollapsed)
            {
                _gCollapsed = true;
                Debug.Log(string.Format("[BUILD] collapse: observed on this client at t={0:F1}s (peak load {1:P0}, car progress {2:F1} m past the gap centre, car y {3:F1} vs deck {4:F1})", now, _gPeakLoad, progress, carPos.y, c.DeckY));
            }

            if (_gCollapsed && !_gRecovered && carPos.y < c.DeckY - 6f) _gMinY = Mathf.Min(_gMinY, carPos.y);
            if (_gCollapsed && !_gRecovered && _gMinY < c.DeckY - 6f && carPos.y > c.DeckY - 3f && progress < 0f)
            {
                _gRecovered = true;
                Debug.Log(string.Format("[BUILD] recovered: the rig fell to y={0:F1} and was put back on the track at {1} (progress {2:F1} m)", _gMinY, carPos, progress));
            }

            if (now >= _gNextReport)
            {
                _gNextReport = now + 2f;
                BuildBridge.GorgeStanding(out float ghp, out float gload);
                Debug.Log(string.Format("[BUILD] gorge t={0:F1}s step={1} car={2} progress={3:F1} built={4} (hp {5:P0} load {6:P0}) old bridge hp {7:P0} load {8:P0}", now, _gstep, carPos, progress, stands, stands ? NetworkedBuildPieceInfo.Hp : 0f, stands ? NetworkedBuildPieceInfo.Load : 0f, ghp, gload));
            }

            if (_gAt == 0f) _gAt = now;
            float since = now - _gAt;
            Vector3 start = ShoulderPoint(c, -lip - 22f, ShoulderOffset);
            Vector3 standAt = ShoulderPoint(c, -lip - 4f, ShoulderOffset);
            switch (_gstep)
            {
                case 0: // put the rig on the shoulder approach and hold it there
                    if (since < 3f) break;
                    BuildBridge.DevIgnoreRange = true;
                    BuildBridge.DebugGorge(0, start + Vector3.up * 1.2f, yaw);
                    PlayerVehicleInput.ScriptedRoute = new[] { start };
                    Step(now);
                    break;
                case 1: // ghost preview
                    BuildInput.DebugActive = true;
                    BuildInput.DebugOriginSet = true;
                    BuildInput.DebugOrigin = standAt;
                    BuildInput.DebugYaw = yaw;
                    BuildInput.DebugPiece = (int)BuildKind.LogBridge;
                    if (since < 4f) break;
                    BuildPlacementResult r = BuildInput.LastResult;
                    _gBuiltSpan = r.Span;
                    Debug.Log(string.Format("[BUILD] gorge: ghost valid={0} span={1:F2} length={2:F2} reason={3} (relief limit {4:F1} m, car at {5})", r.Valid, r.Span, r.Length, r.Reason, cfg.MaxFootprintRelief, carPos));
                    BuildInput.DebugPlaceNow = true;
                    Step(now);
                    break;
                case 2: // wait for the host to spawn it
                    if (stands)
                    {
                        _gSawBuilt = true;
                        BuildInput.DebugActive = false;
                        BuildInput.DebugOriginSet = false;
                        Debug.Log(string.Format("[BUILD] gorge: bridge built, length={0:F2} kind={1}", NetworkedBuildPieceInfo.Length, NetworkedBuildPieceInfo.Kind));
                        Step(now);
                    }
                    else if (since > 8f)
                    {
                        Debug.Log("[BUILD] gorge: FAIL the bridge was not built (see the ghost line above)");
                        _gstep = 99;
                    }

                    break;
                case 3: // let the screenshot of the finished bridge happen, then drive over
                    if (since < 3f) break;
                    PlayerVehicleInput.ScriptedCruise = 5f;
                    PlayerVehicleInput.ScriptedRoute = new[] { ShoulderPoint(c, -lip - 6f, ShoulderOffset), ShoulderPoint(c, 0f, ShoulderOffset), ShoulderPoint(c, lip + 14f, ShoulderOffset) };
                    Step(now);
                    break;
                case 4: // cross
                    if (progress > lip + 3f)
                    {
                        _gCarried = stands && carPos.y > c.DeckY - 3f;
                        _gCarryProgress = progress;
                        Debug.Log(string.Format("[BUILD] bridge carried car: {0} (progress {1:F1} m past the gap centre, car y {2:F1}, deck {3:F1}, peak load {4:P0}, bridge hp {5:P0})", _gCarried ? "YES" : "NO", progress, carPos.y, c.DeckY, _gPeakLoad, stands ? NetworkedBuildPieceInfo.Hp : 0f));
                        PlayerVehicleInput.ScriptedRoute = new[] { carPos };
                        Step(now);
                    }
                    else if (since > 40f)
                    {
                        Debug.Log(string.Format("[BUILD] gorge: FAIL the car did not cross in 40 s (progress {0:F1} m, car {1})", progress, carPos));
                        _gstep = 99;
                    }

                    break;
                case 5: // forced overload: back to the approach, the host multiplies the weight it measures
                    if (since < 2f) break;
                    BuildBridge.DebugGorge(1, Vector3.zero, 6f);
                    BuildBridge.DebugGorge(0, start + Vector3.up * 1.2f, yaw);
                    PlayerVehicleInput.ScriptedRoute = new[] { start };
                    Step(now);
                    break;
                case 6:
                    if (since < 3f) break;
                    Debug.Log("[BUILD] gorge: forced overload (the host weighs the rig six times heavier): driving onto the bridge again");
                    PlayerVehicleInput.ScriptedCruise = 5f;
                    PlayerVehicleInput.ScriptedRoute = new[] { ShoulderPoint(c, -lip - 6f, ShoulderOffset), ShoulderPoint(c, 0f, ShoulderOffset), ShoulderPoint(c, lip + 14f, ShoulderOffset) };
                    Step(now);
                    break;
                case 7:
                    if (_gCollapsed && since > 6f)
                    {
                        BuildBridge.DebugGorge(1, Vector3.zero, 1f);
                        Step(now);
                    }
                    else if (since > 40f)
                    {
                        Debug.Log("[BUILD] gorge: FAIL no collapse within 40 s of the forced overload");
                        _gstep = 99;
                    }

                    break;
                case 8:
                    if (since < 10f && !_gRecovered) break;
                    Debug.Log(string.Format("[BUILD] gorge: SUMMARY built={0} span={1:F1} carried={2} peakLoad={3:P0} collapsed={4} recovered={5}", _gSawBuilt, _gBuiltSpan, _gCarried, _gPeakLoad, _gCollapsed, _gRecovered));
                    PlayerVehicleInput.ScriptedRoute = new[] { carPos };
                    Step(now);
                    break;
                case 9: // the old suspension bridge snaps too (slapstick debris, nothing else to see)
                    if (since < 3f) break;
                    Debug.Log("[BUILD] gorge: snapping the old suspension bridge");
                    BuildBridge.DebugGorge(2, Vector3.zero, 0f);
                    Step(now);
                    break;
                case 10:
                    if (since > 6f)
                    {
                        BuildBridge.GorgeStanding(out float hp, out float load);
                        Debug.Log(string.Format("[BUILD] gorge: old bridge standing after the snap: {0}", BuildBridge.GorgeStanding(out _, out _)));
                        PlayerVehicleInput.ScriptedRoute = null;
                        Step(now);
                    }

                    break;
            }
        }

        private void Step(float now)
        {
            _gstep++;
            _gAt = now;
        }

        // ---- -autobuild ----------------------------------------------------------------------------------------------------

        private void AutoBuild(float now)
        {
            AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[2];
            Vector3 dir = new Vector3(c.Dir.x, 0f, c.Dir.y);
            Vector3 centre = new Vector3(c.Center.x, c.DeckY, c.Center.y);
            Vector3 origin = centre - dir * 10f;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 player = PlayerBridge.Local.Root.position;

            NetworkedBuildPieceInfo.Refresh(centre, 12f);
            // The scripted bot rarely gets this far in a short run: after 20 s ask from wherever we are (development builds: the host skips the reach rules for this one request).
            bool farFallback = now > 20f;
            if (farFallback) BuildBridge.DevIgnoreRange = true;
            if (!_requested && NetworkedBuildPieceInfo.Count == 0 && now >= _nextTry && (farFallback || Vector2.Distance(new Vector2(player.x, player.z), new Vector2(origin.x, origin.z)) <= 17f) && _tries < 6)
            {
                _tries++;
                _nextTry = now + 3f;
                if (_tries > 1 && NetworkedBuildPieceInfo.Count > 0) return;
                if (BuildPlacement.GroundAt(origin.x, origin.z, centre.y + 4f, out float y)) origin.y = y;
                BuildPlacementResult local = BuildPlacement.Solve(BuildBridge.Config, BuildKind.PlankBridge, 0, origin, yaw);
                Debug.Log(string.Format("[BUILD] smoke: try {0} at t={1:F1}s origin={2} yaw={3:F0} local solve valid={4} span={5:F2} reason={6}", _tries, now, origin, yaw, local.Valid, local.Span, local.Reason));
                BuildBridge.RequestBuild(BuildKind.PlankBridge, 0, origin, yaw);
            }

            if (NetworkedBuildPieceInfo.Count > 0 && !_requested)
            {
                _requested = true;
                Debug.Log(string.Format("[BUILD] smoke: bridge exists near the broken crossing at t={0:F1}s (kind={1}, length={2:F2})", now, NetworkedBuildPieceInfo.Kind, NetworkedBuildPieceInfo.Length));
            }

            if (_requested && !_crossed)
            {
                float d = BuildBridge.ForwardProgress(centre, dir);
                if (d > 6f) { _crossed = true; Debug.Log(string.Format("[BUILD] smoke: the car crossed the built bridge at t={0:F1}s (progress {1:F1} m past the gap centre)", now, d)); }
            }

            _peakLoad = Mathf.Max(_peakLoad, NetworkedBuildPieceInfo.Load);
            if (_requested && now >= _nextReport)
            {
                _nextReport = now + 8f;
                Debug.Log(string.Format("[BUILD] smoke: bridge hp={0:P0} load={1:P0} peak={2:P0} collapsed={3} crossed={4}", NetworkedBuildPieceInfo.Hp, NetworkedBuildPieceInfo.Load, _peakLoad, NetworkedBuildPieceInfo.Count == 0, _crossed));
            }
        }

        // ---- -buildtour ----------------------------------------------------------------------------------------------------

        private void Tour(float now)
        {
            if (PlayerBridge.LocalDriving || BuildBridge.Config == null) return;
            if (now < 4f) return;
            BuildInput.DebugActive = true;
            BuildBridge.DevIgnoreRange = true;
            BuildBridge.Have = _ => 99;
            // (piece index, lateral, forward) one every 6 s; the last step collapses the barrels.
            int[] pieces = { (int)BuildKind.Ramp, (int)BuildKind.Stairs, (int)BuildKind.BarrelStack, (int)BuildKind.Seesaw, (int)BuildKind.BigJump };
            Vector2[] aims = { new Vector2(10f, 4f), new Vector2(-1f, 3f), new Vector2(4.5f, 2f), new Vector2(-6f, 10f), new Vector2(0f, 14f) };
            if (_step < pieces.Length)
            {
                if (_stepAt == 0f) _stepAt = now;
                BuildInput.DebugPiece = pieces[_step];
                BuildInput.DebugAim = aims[_step];
                if (now - _stepAt > 2.4f && !_placedThisStep) { _placedThisStep = true; BuildInput.DebugPlaceNow = true; if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-shotburst") >= 0) ScreenshotRecorder.Burst("build" + _step + "_" + (BuildKind)pieces[_step], 6, 0f); }
                if (now - _stepAt >= 4f)
                {
                    BuildPlacementResult r = BuildInput.LastResult;
                    Debug.Log(string.Format("[BUILD] tour: step {0} piece={1} valid={2} reason={3}", _step, (BuildKind)pieces[_step], r.Valid, r.Reason));
                    _step++;
                    _stepAt = now;
                    _placedThisStep = false;
                }
            }
            else if (_step == pieces.Length && now - _stepAt >= 3f)
            {
                _step++;
                BuildInput.DebugActive = false;
                Debug.Log("[BUILD] tour: collapsing the barrel stack");
                BuildBridge.DebugCollapse(BuildKind.BarrelStack);
                BuildBridge.DebugCollapse(BuildKind.Ramp);
            }
        }
    }

    /// <summary>Tiny read-only view of the nearest piece to a point, so the smoke can log without touching FishNet types.</summary>
    internal static class NetworkedBuildPieceInfo
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Count = default;
            Kind = default;
            Length = default;
            Hp = default;
            Load = default;
        }

        public static int Count;
        public static BuildKind Kind;
        public static float Length, Hp, Load;

        public static void Refresh(Vector3 point, float radius) => Count = BuildBridge.DescribeNearest(point, radius, out Kind, out Length, out Hp, out Load);

        /// <summary>Refresh and say whether a standing piece is near the point.</summary>
        public static bool Describe(Vector3 point, float radius)
        {
            Refresh(point, radius);
            return Count > 0;
        }
    }
}
