using FragileCargo.Core.Build;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    // -desertseg A-B (with -host -autodrive -autoboard -dev -shots DIR): the desert twin of -routeseg. For every checkpoint k in A..B: warp to checkpoint k, pursue the desert
    // centreline (optionally on a lateral offset, -latoff) to checkpoint k+1, log one [DESERTSEG] line and write seg_KK_start/_end PNGs plus seg_KK_result.txt
    // (verdict, crate %, flips, time). CROSSED = the NEXT checkpoint was reached (arc >= its arc - 4 and within reach radius), i.e. the rig is past everything between the two;
    // STUCK = still for 3 s or the budget ran out, with the arc it stalled at. Build-to-cross pieces: -desertsolve "k:arc[:variant],..." asks the host (real build kit,
    // DevIgnoreRange) for a Jump Ramp at that track arc before segment k is driven. The scripted walk-to-seat does not leave the spawn in the desert, so DevSeat(0) seats the player.
    public sealed partial class ScreenshotRecorder
    {
        private float _segTraceLast;
        // Designed beats of the desert walk (docs/reports/desert_stall_classification.md): arc of the obstacle, the D-solo-1 auto-open seconds the lone driver must wait
        // (x SlapstickWorld.FallbackScale, -slapfast = 0.2) and a lateral offset for beats that are skill lanes (Squeeze chicane: the open outer lane is ~+5 m).
        // Squeeze chicane slalom: bends the route (world XZ) onto PyramidBeats.SqueezeLaneT around every Squeeze beat's stub (t = lateral metres outward, to the left of travel).
        private static bool SqueezeLaneRoute(System.Collections.Generic.List<Vector3> route, float arcA, float arcB, float lead, float amp)
        {
            bool any = false;
            for (int lap = 0; lap < PyramidBeats.Count; lap++)
            {
                PyramidBeat pb = PyramidBeats.For(lap); if (pb.Type != PyramidBeatType.Squeeze) continue;
                Vector3 c = PyramidBeats.Point(lap, pb.Fraction, 0f);
                {   // the walk route is a 12 m polyline: densify it to 2 m around the chicane or the 8 m lane swaps are cut to nothing
                    var dense = new System.Collections.Generic.List<Vector3>(route.Count + 64);
                    for (int i = 0; i < route.Count; i++)
                    {
                        dense.Add(route[i]); if (i + 1 >= route.Count) break;
                        Vector3 q = route[i], r = route[i + 1];
                        bool near = (new Vector2(q.x - c.x, q.z - c.z)).sqrMagnitude < 90f * 90f || (new Vector2(r.x - c.x, r.z - c.z)).sqrMagnitude < 90f * 90f;
                        int n = near ? Mathf.CeilToInt(Vector3.Distance(q, r) / 2f) : 1;
                        for (int j = 1; j < n; j++) dense.Add(Vector3.Lerp(q, r, j / (float)n));
                    }
                    route.Clear(); route.AddRange(dense);
                }
                for (int i = 0; i < route.Count; i++)
                {
                    Vector3 d = route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(i - 1, 0)]; Vector2 dir = new Vector2(d.x, d.z).normalized;
                    Vector2 off = new Vector2(route[i].x - c.x, route[i].z - c.z); if (off.sqrMagnitude > 60f * 60f) continue;
                    any = true;
                    float along = off.x * dir.x + off.y * dir.y, w = Mathf.Clamp01((60f - Mathf.Abs(along)) / 15f);
                    // outward t is to the LEFT of travel on the spiral (measured: travel -x, t grows toward -z), left = (-dir.y, dir.x)
                    route[i] += new Vector3(-dir.y, 0f, dir.x) * (PyramidBeats.SqueezeLaneT(along + lead) * amp * w);
                }
            }
            return any;
        }

        private static readonly (float arc, float wait, float lat)[] DesertBeatTable =
        {
            (1547f, 0f, 0f), (5056f, 0f, 0f),                    // pyramid Squeeze chicanes: no fixed lane; the route follows the slalom line PyramidBeats.SqueezeLaneT (SqueezeLaneRoute)
            (9700f, 0f, -3.4f),                                  // wadi gap: the plank kicker lane is 3.4 m LEFT of the road centre (DesertWadiBuild.JumpLat); at lat 0 the rig clipped the kicker's right edge with the skid (seg 95, 25800 N s at 12 m/s)
            (8575f, 0f, 4.6f), (9347f, 0f, 4.6f), (9913f, 0f, 4.6f), (12936f, 0f, 4.6f), (13320f, 0f, 4.6f),   // D-solo-3: the board strip lane of the other four deep-sand zones
                                               // drift zone 0 hairpin climb: the pre-laid board strip is a lane on the road's right edge (D-solo-2, DesertBeats.StripCentre)
            (7790f, 20f, 0f), (7891f, 70f, 0f), (9059f, 20f, 0f), (9163f, 20f, 0f), (9628f, 40f, 0f), (10136f, 45f, 0f),   // Salt Ledge, Crank Gap (winch fallback + crank), Plank Flinger, Millstone, SwingLog, Big Jump
        };

        // Checkpoint arcs whose warp lands the rig ON a structure (rig front on the far ramp / plank kicker while the trailer hangs in the gap): the walk warps this far past it
        // instead (seg 78 at 7900 = Crank Gap far ramp, seg 96 at 9700 = wadi plank kicker; both CROSS at 100 % from the shifted warp).
        private readonly float[] _peakT = new float[64], _peakV = new float[64]; private int _peakN;
        private void NotePeak(float now, float v) { _peakT[_peakN & 63] = now; _peakV[_peakN & 63] = v; _peakN++; }
        private float RecentPeak(float now, float fallback) { float m = fallback; for (int i = Mathf.Max(0, _peakN - 64); i < _peakN; i++) if (now - _peakT[i & 63] <= 0.6f) m = Mathf.Max(m, _peakV[i & 63]); return m; }
        private const float SlowDropSpeed = 5f;   // m/s: a crate drop with the rig slower than this (peak over the last 0.6 s: the hit itself slows the rig) is judged against CrashRules.SpeedCap; the walk FAILS the segment (CRATE-SLOWDROP) only when the loss exceeds what the speed-aware cap allows
        private static readonly (float arc, float shift)[] DesertWarpShift = { (7800f, 50f), (7900f, 20f), (9700f, 25f), (8600f, -80f) };   // 8600 = -80: start the hairpin seg on the centre line and blend onto the board-strip lane (a warp straight onto +4.6 m spawns the rig against the rock wall)

        /// <summary>-sitecam: stills of one slapstick site from several angles (site frame: s along the route, l to the right, up above the rig). The camera rig is switched off; looks at (s = 3, l = 0, rig height).</summary>
        private System.Collections.IEnumerator SiteOrbit(string tag, FragileCargo.Core.Level.SlapstickTerrain.SiteId id, float refY, (float s, float l, float up)[] poses)
        {
            Camera cam = Camera.main; if (cam == null) yield break;
            var rigc = FindFirstObjectByType<PlayerCameraRig>(); if (rigc != null) rigc.enabled = false;
            var chase = FindFirstObjectByType<ChaseCamera>(); if (chase != null) chase.enabled = false;
            FragileCargo.Core.Level.SlapstickTerrain.Site st = FragileCargo.Core.Level.SlapstickTerrain.Get(id);
            Vector2 t2 = FragileCargo.Core.Level.SlapstickTerrain.World(st, 3f, 0f); Vector3 target = new Vector3(t2.x, refY + 1f, t2.y);
            for (int i = 0; i < poses.Length; i++)
            {
                Vector2 q = FragileCargo.Core.Level.SlapstickTerrain.World(st, poses[i].s, poses[i].l);
                cam.transform.SetPositionAndRotation(new Vector3(q.x, refY + poses[i].up, q.y), Quaternion.LookRotation(target - new Vector3(q.x, refY + poses[i].up, q.y), Vector3.up));
                yield return null; yield return new WaitForEndOfFrame();
                cam.transform.SetPositionAndRotation(new Vector3(q.x, refY + poses[i].up, q.y), Quaternion.LookRotation(target - new Vector3(q.x, refY + poses[i].up, q.y), Vector3.up));
                yield return null; yield return new WaitForEndOfFrame();
                Capture("site_" + tag + "_" + i);
            }
        }

        private static readonly (float s, float l, float up)[] SitePoses = { (-30f, -5f, 5f), (4f, -22f, 4f), (4f, 22f, 4f), (45f, 0f, 6f), (-9f, -8f, 1.8f), (14f, 12f, 13f), (-16f, 4f, 3f) };

        private System.Collections.IEnumerator DesertSegRoutine(string range)
        {
            string[] ab = range.Split('-');
            int from = int.Parse(ab[0]), to = ab.Length > 1 ? int.Parse(ab[1]) : from;
            to = Mathf.Min(to, CheckpointRules.Count - 2);
            float sqLead = 0f, sqAmp = 1f, sqCruise = 6f; float beatCruise = 3.5f, cruise = 8f, latOff = 0f, latFrom = 0f, latTo = 0f, back = 0f, sqLat = 0f, budgetCap = 26f; string solveArg = null;
            string[] args = System.Environment.GetCommandLineArgs();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-segcruise") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out cruise);
                if (args[i] == "-beatcruise") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out beatCruise);
                if (args[i] == "-latfrom") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out latFrom);   // -latoff applies only from this arc on (ramped over 15 m): keeps the Seesaw before the pond on the plain lane
                if (args[i] == "-latto") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out latTo);   // offset back to 0 over the 12 m before this arc: a human lines up on the plank, a constant bias cannot (plank half width 1.9 - bus half width 1.1 = +-0.8 m)
                if (args[i] == "-latoff") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out latOff);
                if (args[i] == "-segbudget") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out budgetCap);
                if (args[i] == "-sqlead") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out sqLead);
                if (args[i] == "-sqcruise") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out sqCruise);
                if (args[i] == "-sqamp") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out sqAmp);
                if (args[i] == "-squeezelat") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out sqLat);
                if (args[i] == "-segback") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, ci, out back);   // warp this many metres BEFORE the checkpoint and arrive at cruise speed (a warp on a dune crest is not a real approach)
                if (args[i] == "-desertsolve") solveArg = args[i + 1];
            }

            { var cs = new System.Text.StringBuilder(); for (int c = 0; c < CheckpointRules.Count; c++) cs.Append(c + ":" + CheckpointRules.At(c).Arc.ToString("F0") + " "); Debug.Log("[DESERTSEG] checkpoint arcs " + cs); }
            yield return new WaitForSecondsRealtime(4f);
            for (int i = 0; i < 600 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[DESERTSEG] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            for (float w = Time.realtimeSinceStartup; !PlayerBridge.LocalIsDriver && Time.realtimeSinceStartup - w < 8f;) yield return null;
            if (!PlayerBridge.LocalIsDriver && NetworkedPlayer.Local != null) { Debug.Log("[DESERTSEG] scripted walk-to-seat did not seat the player in 8 s: DevSeat(0)=" + NetworkedPlayer.Local.DevSeat(0)); yield return new WaitForSecondsRealtime(1f); }
            float launchStart = Time.realtimeSinceStartup - 6f;
            car.Body.gameObject.AddComponent<RouteHitLog>();
            int recoveries = 0, fellCount = 0; RecoveryReason lastReason = RecoveryReason.None;
            System.Action<RecoveryInfo> onRecover = r => { recoveries++; lastReason = r.Reason; if (r.Reason == RecoveryReason.Fell) fellCount++; };
            RecoveryEvents.Recovered.Subscribe(onRecover);
            ILevel lv = DesertLevel.Instance; int stuckCount = 0;
            if (System.Array.IndexOf(args, "-noarch") >= 0) foreach (Collider ac in FindObjectsByType<Collider>(FindObjectsSortMode.None)) if (ac.transform.parent != null && ac.transform.parent.name.StartsWith("Own_Canyon_Arch") || ac.name.StartsWith("Own_Canyon_Arch")) { ac.enabled = false; Debug.Log("[DESERTSEG] -noarch disabled " + ac.name + " at " + ac.bounds.center.ToString("F1")); }
            for (int k = from; k <= to; k++)
            {
                if (Time.realtimeSinceStartup - launchStart > 38f) { Debug.Log("[DESERTSEG] launch budget used up before segment " + k); break; }
                CheckpointPose a = CheckpointRules.At(k), b = CheckpointRules.At(k + 1);
                float segBack = back; foreach (var ws in DesertWarpShift) if (back == 0f && Mathf.Abs(a.Arc - ws.arc) < 3f) segBack = -ws.shift;
                var route = new System.Collections.Generic.List<Vector3>();
                for (int i = 0; i < lv.Track.Length; i++)
                    if (lv.TrackArc[i] >= a.Arc - segBack + 3f && lv.TrackArc[i] <= b.Arc + 30f && (route.Count == 0 || i % 2 == 0)) route.Add(new Vector3(lv.Track[i].x, lv.TrackElev[i], lv.Track[i].y));
                float beatWait = 0f, segLat = latOff; bool walkBeat = false;
                foreach (var bt in DesertBeatTable) if (bt.arc > a.Arc - segBack && bt.arc <= b.Arc + 10f) { { beatWait = Mathf.Max(beatWait, bt.wait * FragileCargo.FieldBuilding.SlapstickWorld.FallbackScale + 6f); walkBeat |= bt.wait > 0f; } if (bt.lat != 0f) segLat = sqLat != 0f ? sqLat : bt.lat; }
                if (segLat != 0f) for (int i = 0; i < route.Count; i++) { Vector3 d = route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(i - 1, 0)]; Vector2 dir = new Vector2(d.x, d.z).normalized; { float w = 1f; if (latOff != 0f && latFrom > 0f) { float ra0 = lv.TrackArc[Mathf.Clamp(NearestDesertIndexByPos(route[i]), 0, lv.TrackArc.Length - 1)]; w = Mathf.Clamp01((ra0 - latFrom) / 15f) * (latTo > 0f ? Mathf.Clamp01((latTo - ra0) / 12f) : 1f); } if (latOff == 0f) { float ra = lv.TrackArc[Mathf.Clamp(NearestDesertIndexByPos(route[i]), 0, lv.TrackArc.Length - 1)]; w = 0f; foreach (var bt in DesertBeatTable) if (bt.lat != 0f && bt.arc > a.Arc - segBack && bt.arc <= b.Arc + 10f) w = Mathf.Max(w, Mathf.Clamp01(Mathf.Min((ra - (bt.arc - 45f)) / 20f, ((bt.arc + 70f) - ra) / 20f))); } route[i] += new Vector3(dir.y, 0f, -dir.x) * segLat * w; } }

                bool squeezeSeg = SqueezeLaneRoute(route, a.Arc - segBack, b.Arc + 30f, sqLead, sqAmp);   // the chicane is threaded at squeeze pace (a ~10 m rig cannot swap lanes in 14 m at 12 m/s; the bus steers slowly)
                PlayerVehicleInput.ScriptedCruise = 0f; PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position };
                DevRig.WarpToArc(a.Arc - segBack);
                DevRig.ClearCrateImmunity();
                yield return new WaitForSecondsRealtime(0.8f);
                PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position + car.transform.forward * 3f };
                recoveries = 0; fellCount = 0; lastReason = RecoveryReason.None;
                if (solveArg != null)
                    foreach (string part in solveArg.Split(','))
                    {
                        string[] f = part.Split(':');
                        if (f.Length < 2 || int.Parse(f[0]) != k) continue;
                        BuildBridge.DevIgnoreRange = true; BuildBridge.Have = _ => 99;
                        for (int w = 0; w < 300 && !BuildBridge.Ready; w++) yield return null;
                        float at = float.Parse(f[1], ci); int variant = f.Length > 2 ? int.Parse(f[2]) : 1;
                        int ti = NearestDesertIndex(at); Vector2 q0 = lv.Track[ti], q1 = lv.Track[Mathf.Min(ti + 2, lv.Track.Length - 1)];
                        BuildBridge.RequestBuild(BuildKind.Ramp, variant, new Vector3(q0.x, DesertHeight.Height(q0.x, q0.y), q0.y), Mathf.Atan2(q1.x - q0.x, q1.y - q0.y) * Mathf.Rad2Deg);
                        Debug.Log("[DESERTSEG] solve: ramp at arc " + at + " variant " + variant);
                        yield return new WaitForSecondsRealtime(0.8f);
                    }

                // Wadi POND (DesertWadi.PondArc): a 4.2 m pit with two islets, passable only on planks (DesertChallengeDriveTests.Pond_WithoutPlanks...). A solo player lays them with R / on foot
                // (PlankPlacer.PlaceNearOnServer); the bot does the same through that host path, then takes the span at plank pace (a 12 m/s dive into the pit cost 30 % crate and stalled in the water).
                int pondPace = 0; float pondArc = FragileCargo.Core.Level.DesertWadi.PondArc; bool pondSeg = pondArc > a.Arc - segBack && pondArc <= b.Arc + 10f && System.Array.IndexOf(args, "-nopondsolve") < 0;
                if (pondSeg && NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0].GetComponent<PlankPlacer>() is PlankPlacer pondPlacer)
                    for (int pass = 0; pass < 3 && NetworkedPlank.All.Count < 2; pass++)   // retry: a placement under load can hit the 1 s cooldown
                    {
                    foreach (float off in new[] { 0f, -7f, 7f })
                    {
                        int pi = NearestDesertIndex(pondArc + off); Vector2 pq = lv.Track[pi];
                        pondPlacer.PlaceNearOnServer(new Vector3(pq.x, lv.TrackElev[pi], pq.y));
                        yield return new WaitForSecondsRealtime(1.1f);
                    }
                    }

                if (pondSeg) foreach (var pk in NetworkedPlank.All) Debug.Log(string.Format(ci, "[PONDDBG] placed plank pos={0} yaw={1:F0} pitch={2:F1} kin={3} loadScale={4:F2}", pk.transform.position.ToString("F2"), pk.transform.eulerAngles.y, pk.transform.eulerAngles.x, pk.Plank.Body.isKinematic, pk.Plank.LoadScale));
                yield return new WaitForEndOfFrame();
                if (k == from) LogBigUi();
                if (k == from && System.Array.IndexOf(args, "-canvasdbg") >= 0)
                {
                    foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    {
                        if (!cv.isRootCanvas || cv.renderMode != RenderMode.ScreenSpaceOverlay || !cv.enabled) continue;
                        cv.enabled = false; yield return new WaitForEndOfFrame(); Capture("dbg_off_" + cv.name); cv.enabled = true;
                    }

                    GameObject atmo = GameObject.Find("AtmoRuntime");
                    if (atmo != null) { atmo.SetActive(false); yield return new WaitForEndOfFrame(); Capture("dbg_noatmo"); atmo.SetActive(true); }
                    var off = GraphicsTuning.SuspendRendererFeatures(); yield return new WaitForEndOfFrame(); Capture("dbg_nofeatures"); GraphicsTuning.ResumeRendererFeatures(off);
                    var prs = FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None);
                    foreach (var pr in prs) pr.enabled = false;
                    yield return new WaitForEndOfFrame(); Capture("dbg_noparticles");
                    foreach (var pr in prs) pr.enabled = true;
                    Debug.Log("[DESERTSEG] canvasdbg atmo=" + (atmo != null) + " particles=" + prs.Length);
                }
                if (k == from && System.Array.IndexOf(args, "-edgedbg") >= 0)   // same pose, three renders: stripes (old), isolated composite (fixed), raw world
                {
                    DbgNoLayerIsolation = true; yield return new WaitForEndOfFrame(); Capture("edg_A_before_ui_camera_sees_world"); DbgNoLayerIsolation = false;
                    yield return new WaitForEndOfFrame(); Capture("edg_B_after_layer_isolated");
                    DbgNoComposite = true; yield return new WaitForEndOfFrame(); Capture("edg_C_raw_world_no_hud"); DbgNoComposite = false;
                    EdgeRectFrames = 0;   // frame A is the deliberate old-behaviour control; do not fail the segment on it
                }
                Capture("seg_" + k.ToString("00") + "_start"); { var lp = GameObject.Find("LedgePlate"); if (lp != null) Debug.Log("[DESERTSEG] LedgePlate world " + lp.transform.position.ToString("F1") + " SaltGate " + (GameObject.Find("SaltGate") != null ? GameObject.Find("SaltGate").transform.position.ToString("F1") : "?")); foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if ((rr.bounds.center - lp.transform.position).sqrMagnitude < 144f) Debug.Log("[DESERTSEG] near plate: " + rr.name + " <- " + (rr.transform.parent != null ? rr.transform.parent.name : "") + " c=" + rr.bounds.center.ToString("F1") + " size=" + rr.bounds.size.ToString("F1")); }
                DevRig.CrateIntegrity(out float valueStart, out float baseValue);
                // Big Jump (arc 10136): a lone human parks in the approach box and waits for the girder (D-bigjump-1); driving onto the kicker at walk pace drops rig and crate into the ravine (a designed funny failure, not the answer).
                // So the bot stops 8 m short of the lip, waits for the girder to slide across, then drives the whole route.
                FragileCargo.FieldBuilding.ViaductPlank viaduct = null; Vector3[] fullRoute = route.ToArray(), holdRoute = null;
                foreach (var bt in DesertBeatTable) if (bt.arc == 10136f && bt.arc > a.Arc - segBack && bt.arc <= b.Arc + 10f)
                {
                    viaduct = FindFirstObjectByType<FragileCargo.FieldBuilding.ViaductPlank>();
                    var hr = new System.Collections.Generic.List<Vector3>();
                    for (int i = 0; i < route.Count; i++) { if (lv.TrackArc[Mathf.Clamp(NearestDesertIndexByPos(route[i]), 0, lv.TrackArc.Length - 1)] > bt.arc - 8f) break; hr.Add(route[i]); }
                    if (viaduct != null && hr.Count >= 2 && System.Array.IndexOf(args, "-nogirderwait") < 0) holdRoute = hr.ToArray(); else viaduct = null;   // -nogirderwait: drive straight onto the kicker (D-bigjump-2 probe)
                }
                // Swinging log (SlapstickTerrain SwingLog): a lone human either times the dash or waits in the approach box for the road gang to hoist the log (D-solo-1). The bot waits 19 m short of the beam,
                // then drives on at FULL cruise (the wadi plank kicker 65 m beyond needs ~9 m/s; the old walk crept at 3.5 m/s into the swinging log AND onto the kicker: seg 95 crate 0 %). -nologwait drives straight in.
                FragileCargo.FieldBuilding.SwingingLogGate logGate = null; float logArc = FragileCargo.Core.Level.SlapstickTerrain.Get(FragileCargo.Core.Level.SlapstickTerrain.SiteId.SwingLog).Arc; bool logPassShot = false;
                if (holdRoute == null && logArc > a.Arc - segBack && logArc <= b.Arc + 10f && System.Array.IndexOf(args, "-nologwait") < 0)
                {
                    logGate = FindFirstObjectByType<FragileCargo.FieldBuilding.SwingingLogGate>();
                    var lr = new System.Collections.Generic.List<Vector3>();
                    for (int i = 0; i < route.Count; i++) { if (lv.TrackArc[Mathf.Clamp(NearestDesertIndexByPos(route[i]), 0, lv.TrackArc.Length - 1)] > logArc - 19f) break; lr.Add(route[i]); }
                    if (lr.Count > 0) { Vector2 stop = FragileCargo.Core.Level.SlapstickTerrain.World(FragileCargo.Core.Level.SlapstickTerrain.Get(FragileCargo.Core.Level.SlapstickTerrain.SiteId.SwingLog), -19f, 0f); lr.Add(new Vector3(stop.x, lr[lr.Count - 1].y, stop.y)); }   // the track samples are 6 m apart: end the hold route exactly 19 m before the beam (the log swings back to -8.6 m)
                    if (logGate != null && lr.Count >= 2) holdRoute = lr.ToArray(); else logGate = null;
                }

                // Flinger / Millstone road gates (D-gates2): a lone driver stops short of a shut gate and waits for the solo fallback to winch it up; the bot used to ram it at 3.6-4.4 m/s (3-6 % crate). -nogatewait drives straight in.
                FragileCargo.FieldBuilding.SlapstickDevice gateDev = null;
                if (holdRoute == null && System.Array.IndexOf(args, "-nogatewait") < 0)
                    foreach (FragileCargo.Core.Level.SlapstickTerrain.SiteId gid in new[] { FragileCargo.Core.Level.SlapstickTerrain.SiteId.Flinger, FragileCargo.Core.Level.SlapstickTerrain.SiteId.Millstone })
                    {
                        FragileCargo.Core.Level.SlapstickTerrain.Site gs = FragileCargo.Core.Level.SlapstickTerrain.Get(gid);
                        if (!(gs.Arc > a.Arc - segBack && gs.Arc <= b.Arc + 10f)) continue;
                        Vector2 gw = FragileCargo.Core.Level.SlapstickTerrain.World(gs, 0f, 0f);
                        foreach (FragileCargo.FieldBuilding.SlapstickDevice d in FragileCargo.FieldBuilding.SlapstickWorld.Devices)
                            if ((d is FragileCargo.FieldBuilding.MillstoneTrap && gid == FragileCargo.Core.Level.SlapstickTerrain.SiteId.Millstone || d is FragileCargo.FieldBuilding.GateLatch && gid == FragileCargo.Core.Level.SlapstickTerrain.SiteId.Flinger) && (new Vector2(d.transform.position.x, d.transform.position.z) - gw).sqrMagnitude < 40f * 40f) gateDev = d;
                        if (gateDev == null) continue;
                        var gr = new System.Collections.Generic.List<Vector3>();
                        for (int i = 0; i < route.Count; i++) { if (lv.TrackArc[Mathf.Clamp(NearestDesertIndexByPos(route[i]), 0, lv.TrackArc.Length - 1)] > gs.Arc - 12f) break; gr.Add(route[i]); }
                        if (gr.Count > 0) { Vector2 stop = FragileCargo.Core.Level.SlapstickTerrain.World(gs, -9f, 0f); gr.Add(new Vector3(stop.x, gr[gr.Count - 1].y, stop.y)); }
                        if (gr.Count >= 2) holdRoute = gr.ToArray(); else gateDev = null;
                        break;
                    }
                // Crank Gap: a lone driver parks in the approach box 14 m short of the raised deck until the counterweight has let it all the way down (D-solo-1 fallback), then crosses at walk pace
                FragileCargo.FieldBuilding.Drawbridge bridgeGate = null; float crankArc = FragileCargo.Core.Level.SlapstickTerrain.Get(FragileCargo.Core.Level.SlapstickTerrain.SiteId.CrankGap).Arc;
                if (holdRoute == null && logGate == null && crankArc > a.Arc - segBack && crankArc <= b.Arc + 10f && System.Array.IndexOf(args, "-nocrankwait") < 0)
                {
                    bridgeGate = FindFirstObjectByType<FragileCargo.FieldBuilding.Drawbridge>();
                    var cr = new System.Collections.Generic.List<Vector3>();
                    for (int i = 0; i < route.Count; i++) { if (lv.TrackArc[Mathf.Clamp(NearestDesertIndexByPos(route[i]), 0, lv.TrackArc.Length - 1)] > crankArc - 14f) break; cr.Add(route[i]); }
                    if (cr.Count > 0) { Vector2 stop = FragileCargo.Core.Level.SlapstickTerrain.World(FragileCargo.Core.Level.SlapstickTerrain.Get(FragileCargo.Core.Level.SlapstickTerrain.SiteId.CrankGap), -14f, 0f); cr.Add(new Vector3(stop.x, cr[cr.Count - 1].y, stop.y)); }
                    if (bridgeGate != null && cr.Count >= 2) holdRoute = cr.ToArray(); else bridgeGate = null;
                }

                PlayerVehicleInput.ScriptedCruise = walkBeat && logGate == null ? Mathf.Min(cruise, beatCruise) : squeezeSeg ? Mathf.Min(cruise, sqCruise) : cruise; PlayerVehicleInput.ScriptedRoute = holdRoute ?? fullRoute;   // a BEAT-WAITED beat is answered at walk pace once the gate opens (ramming at 12 m/s may smash the crate)
                float len = b.Arc - a.Arc, budget = Mathf.Min((len + segBack) / 3f + 6f, budgetCap + Mathf.Max(0f, segBack) / 8f) + beatWait;
                bool gateWaitShot = false, trailerLog = false; float lastTrace = 0f, lastPondLog = 0f, poseStill = 0f; bool stallPose = false; int pondShots = 0; int dropShots = 0, slowDrops = 0; float lastValue = valueStart; float t0 = Time.realtimeSinceStartup, lastT = t0, stillFor = 0f, stillTotal = 0f, flipFor = 0f, maxDev = 0f, vmax = 0f, arcNow = a.Arc; int flips = 0; bool flipped = false, reached = false;
                while (true)
                {
                    yield return null;
                    float now = Time.realtimeSinceStartup, dt = now - lastT; lastT = now; Vector3 p = car.Body.position;
                    if (lv.NearestTrack(new Vector2(p.x, p.z), p.y, 80f, out float dist, out int idx)) { maxDev = Mathf.Max(maxDev, dist); arcNow = lv.TrackArc[idx]; }
                    float sp = new Vector2(car.Body.linearVelocity.x, car.Body.linearVelocity.z).magnitude; vmax = Mathf.Max(vmax, sp); NotePeak(now, sp);
                    if (beatWait > 0f && now - lastTrace > 1f) { lastTrace = now; Debug.Log(string.Format(ci, "[DESERTSEG] trace t={0:F1}s arc={1:F0} speed={2:F1} cruise={3:F1} pos=({4:F1},{5:F1},{6:F1})", now - t0, arcNow, sp, PlayerVehicleInput.ScriptedCruise, p.x, p.y, p.z)); }
                    if (!gateWaitShot && beatWait > 0f && stillTotal > 7f) { gateWaitShot = true; yield return new WaitForEndOfFrame(); Capture("seg_" + k.ToString("00") + "_gatewait"); }   // the solo countdown pill is on screen by now
                    if (holdRoute != null && viaduct != null && viaduct.Phase == FragileCargo.FieldBuilding.ViaductPlank.State.Across && viaduct.Open >= 0.95f) { holdRoute = null;
                        int from0 = 0; float bestD = float.MaxValue; for (int i = 0; i < fullRoute.Length; i++) { float dd = (fullRoute[i] - p).sqrMagnitude; if (dd < bestD) { bestD = dd; from0 = i; } }
                        var rest = new System.Collections.Generic.List<Vector3> { p }; for (int i = from0 + 1; i < fullRoute.Length; i++) rest.Add(fullRoute[i]);   // a fresh driver starts at waypoint 0: drop what the rig already passed
                        PlayerVehicleInput.ScriptedRoute = rest.ToArray(); Debug.Log(string.Format(ci, "[DESERTSEG] girder across at t={0:F1}s: driving over", now - t0)); for (float ps = -7f; ps <= 5f; ps += 0.5f) { var psb = new System.Text.StringBuilder(); foreach (float pl in new[] { -1.5f, 0f, 1.5f }) { Vector3 org = viaduct.transform.TransformPoint(new Vector3(pl, 30f, ps)); if (Physics.Raycast(org, Vector3.down, out RaycastHit ph, 60f, ~0, QueryTriggerInteraction.Ignore)) psb.Append(string.Format(ci, "lat{0:F1}:{1:F2}({2}) ", pl, ph.point.y, ph.collider.name)); } Debug.Log("[DESERTSEG] bjprobe s=" + ps.ToString("F1", ci) + " " + psb); } foreach (Collider gc in FindObjectsByType<Collider>(FindObjectsSortMode.None)) if (gc.name.Contains("Kicker") || gc.name.Contains("FarDeck") || (gc.transform.parent != null && gc.transform.parent.name == "ViaductGirder") || gc.name.Contains("Causeway") || gc.name == "Ramp") Debug.Log("[DESERTSEG] bjgeom " + gc.name + " parent=" + (gc.transform.parent != null ? gc.transform.parent.name : "-") + " c=" + gc.bounds.center.ToString("F1") + " size=" + gc.bounds.size.ToString("F1") + " rig=" + p.ToString("F1")); }
                    if (gateDev != null && holdRoute != null && (gateDev is FragileCargo.FieldBuilding.MillstoneTrap gmt ? gmt.RoadOpen : ((FragileCargo.FieldBuilding.GateLatch)gateDev).Open) >= 0.9f)
                    {
                        holdRoute = null; gateDev = null;
                        int from2 = 0; float bestG = float.MaxValue; for (int i = 0; i < fullRoute.Length; i++) { float dd = (fullRoute[i] - p).sqrMagnitude; if (dd < bestG) { bestG = dd; from2 = i; } }
                        var rest3 = new System.Collections.Generic.List<Vector3> { p }; for (int i = from2 + 1; i < fullRoute.Length; i++) rest3.Add(fullRoute[i]);
                        PlayerVehicleInput.ScriptedCruise = Mathf.Min(cruise, beatCruise); PlayerVehicleInput.ScriptedRoute = rest3.ToArray();
                        Debug.Log(string.Format(ci, "[DESERTSEG] gate open at t={0:F1}s arc={1:F0}: driving through", now - t0, arcNow));
                    }
                    if (bridgeGate != null && holdRoute != null && bridgeGate.Passable)
                    {
                        holdRoute = null; bridgeGate = null;
                        int from2 = 0; float bestB = float.MaxValue; for (int i = 0; i < fullRoute.Length; i++) { float dd = (fullRoute[i] - p).sqrMagnitude; if (dd < bestB) { bestB = dd; from2 = i; } }
                        var rest3 = new System.Collections.Generic.List<Vector3> { p }; for (int i = from2 + 1; i < fullRoute.Length; i++) rest3.Add(fullRoute[i]);
                        PlayerVehicleInput.ScriptedRoute = rest3.ToArray();
                        Debug.Log(string.Format(ci, "[DESERTSEG] drawbridge down at t={0:F1}s arc={1:F0}: crossing at {2:F1}", now - t0, arcNow, PlayerVehicleInput.ScriptedCruise));
                        yield return new WaitForEndOfFrame(); Capture("seg_" + k.ToString("00") + "_bridgedown");
                        if (System.Array.IndexOf(args, "-sitecam") >= 0) yield return StartCoroutine(SiteOrbit("crank", FragileCargo.Core.Level.SlapstickTerrain.SiteId.CrankGap, p.y, SitePoses));
                    }
                    if (logGate != null && holdRoute != null && logGate.Hoisted)
                    {
                        holdRoute = null; logGate = null;
                        int from1 = 0; float bestL = float.MaxValue; for (int i = 0; i < fullRoute.Length; i++) { float dd = (fullRoute[i] - p).sqrMagnitude; if (dd < bestL) { bestL = dd; from1 = i; } }
                        var rest2 = new System.Collections.Generic.List<Vector3> { p }; for (int i = from1 + 1; i < fullRoute.Length; i++) rest2.Add(fullRoute[i]);
                        PlayerVehicleInput.ScriptedCruise = cruise; PlayerVehicleInput.ScriptedRoute = rest2.ToArray();
                        Debug.Log(string.Format(ci, "[DESERTSEG] log hoisted at t={0:F1}s arc={1:F0}: driving through at cruise {2:F1}", now - t0, arcNow, cruise));
                        yield return new WaitForEndOfFrame(); Capture("seg_" + k.ToString("00") + "_logwait");
                        if (System.Array.IndexOf(args, "-sitecam") >= 0) yield return StartCoroutine(SiteOrbit("log", FragileCargo.Core.Level.SlapstickTerrain.SiteId.SwingLog, p.y, SitePoses));
                    }

                    if (!logPassShot && arcNow >= logArc - 2f && holdRoute == null && logArc > a.Arc - segBack) { logPassShot = true; yield return new WaitForEndOfFrame(); Capture("seg_" + k.ToString("00") + "_logpass"); }
                    if (!trailerLog && NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0].Trailer != null) { Rigidbody trb0 = NetworkedVehicle.All[0].Trailer.GetComponentInChildren<Rigidbody>() ?? NetworkedVehicle.All[0].Trailer.GetComponentInParent<Rigidbody>(); if (trb0 != null) { trb0.gameObject.AddComponent<RouteHitLog>(); trailerLog = true; } }   // BIGJUMP2: contacts of the trailer too
                    if (pondSeg && holdRoute == null && !walkBeat)
                    {   // the PursuitDriver reads ScriptedCruise only when it is built: hand it a fresh route copy to change pace (plank pace across the pond, cruise again after it)
                        int want = arcNow > pondArc - 46f && arcNow < pondArc + 14f ? 1 : 0;
                        if (want != pondPace && (want == 1 || arcNow >= pondArc + 14f))
                        {
                            pondPace = want; int fi = 0; float fb = float.MaxValue; for (int i = 0; i < fullRoute.Length; i++) { float dd = (fullRoute[i] - p).sqrMagnitude; if (dd < fb) { fb = dd; fi = i; } }
                            var rp = new System.Collections.Generic.List<Vector3> { p }; for (int i = fi + 1; i < fullRoute.Length; i++) rp.Add(fullRoute[i]);
                            PlayerVehicleInput.ScriptedCruise = want == 1 ? Mathf.Min(cruise, beatCruise) : cruise; PlayerVehicleInput.ScriptedRoute = rp.ToArray();
                            Debug.Log(string.Format(ci, "[DESERTSEG] pond pace {0} at arc={1:F0} speed={2:F1}", want, arcNow, sp));
                        }
                    }
                    if (pondSeg && pondShots < 3 && arcNow >= pondArc - 12f + pondShots * 6f) { pondShots++; yield return new WaitForEndOfFrame(); Capture("seg_" + k.ToString("00") + "_pond" + pondShots); }
                    if (pondSeg && arcNow > pondArc - 30f && arcNow < pondArc + 22f && now - lastPondLog > 0.4f)
                    {
                        lastPondLog = now; var psb2 = new System.Text.StringBuilder();
                        foreach (var pk in NetworkedPlank.All) psb2.Append(string.Format(ci, " [pl {0} broke={1} load={2:F0}]", pk.transform.position.ToString("F1"), pk.Plank.State.Broken, pk.Plank.LastLoad));
                        Rigidbody ptb = NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0].Trailer != null ? NetworkedVehicle.All[0].Trailer.GetComponentInChildren<Rigidbody>() : null;
                        Debug.Log(string.Format(ci, "[PONDDBG] t={0:F1} arc={1:F0} sp={2:F1} pos={3} pitch={4:F0} roll={5:F0} lat={6:F1} trailer={7}{8}", now - t0, arcNow, sp, p.ToString("F1"), car.transform.eulerAngles.x > 180 ? car.transform.eulerAngles.x - 360 : car.transform.eulerAngles.x, car.transform.eulerAngles.z > 180 ? car.transform.eulerAngles.z - 360 : car.transform.eulerAngles.z, 0f, ptb != null ? ptb.position.ToString("F1") : "-", psb2));
                    }
                    if (System.Array.IndexOf(args, "-segtrace") >= 0 && now - _segTraceLast > 0.12f && NetworkedVehicle.All.Count > 0)
                    {   // -segtrace: car and trailer pose every 0.12 s (landing / wedge diagnosis)
                        _segTraceLast = now; Rigidbody trT = NetworkedVehicle.All[0].Trailer != null ? NetworkedVehicle.All[0].Trailer.GetComponentInChildren<Rigidbody>() : null;
                        Debug.Log(string.Format(ci, "[SEGTRACE] t={0:F2} arc={1:F0} sp={2:F1} car={3} pitch={4:F0} roll={5:F0} trailer={6} tpitch={7:F0}", now - t0, arcNow, sp, p.ToString("F2"), car.transform.eulerAngles.x > 180 ? car.transform.eulerAngles.x - 360 : car.transform.eulerAngles.x, car.transform.eulerAngles.z > 180 ? car.transform.eulerAngles.z - 360 : car.transform.eulerAngles.z, trT != null ? trT.position.ToString("F2") : "-", trT != null ? (trT.transform.eulerAngles.x > 180 ? trT.transform.eulerAngles.x - 360 : trT.transform.eulerAngles.x) : 0f));
                    }
                    DevRig.CrateIntegrity(out float vNow, out float bNow);
                    if (vNow < lastValue - 0.5f) { float dropPeak = RecentPeak(now, sp); if (FragileCargo.Core.Level.CrashRules.IsUnfairLowSpeedLoss(lastValue - vNow, dropPeak, SlowDropSpeed, FragileCargo.Core.Level.CrashTuning.Default)) slowDrops++; Debug.Log(string.Format(ci, "[DESERTSEG] crateDrop t={0:F1}s arc={1:F0} pos=({2:F1},{3:F1},{4:F1}) speed={5:F1} crate {6:F0}->{7:F0}", now - t0, arcNow, p.x, p.y, p.z, sp, lastValue, vNow)); if (dropShots < 3) { dropShots++; yield return new WaitForEndOfFrame(); Capture("seg_" + k.ToString("00") + "_crateDrop" + dropShots); } }
                    lastValue = vNow;
                    if (CheckpointRules.IsAt(k + 1, p) && arcNow >= b.Arc - 4f) { reached = true; break; }
                    if (car.transform.up.y < 0.25f) { flipFor += dt; if (flipFor > 1f && !flipped) { flipped = true; flips++; } } else { flipFor = 0f; flipped = false; }
                    { float tilt = Vector3.Angle(car.transform.up, Vector3.up), pitchDeg = Mathf.Abs(Mathf.Asin(Mathf.Clamp(car.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg);   // stall-pose rule: pitched nose-down/up (or rolled) > 25 deg and still > 5 s = a wedged rig a human must unstick
                      if ((pitchDeg > 25f || tilt > 25f) && sp < 0.6f) { poseStill += dt; if (poseStill > 5f && !stallPose) { stallPose = true; Debug.Log(string.Format(ci, "[DESERTSEG] STALL-POSE pitch={0:F0} tilt={1:F0} still {2:F1}s at {3}", pitchDeg, tilt, poseStill, p.ToString("F1"))); } } else poseStill = 0f; }
                    if (now - t0 > 3f && sp < 0.6f && holdRoute == null) { stillFor += dt; stillTotal += dt; } else stillFor = 0f;
                    if (stillFor > 3f + beatWait || now - t0 > budget) break;
                }

                float time = Time.realtimeSinceStartup - t0;
                if (!reached)
                {
                    StallDiag(car, car.Body.position);
                    Vector3 fp = car.Body.position + car.transform.forward * 3f; // what stands within 7 m ahead of the stalled rig
                    foreach (Collider c in Physics.OverlapSphere(fp, 7f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (c.attachedRigidbody != null && c.attachedRigidbody.transform.IsChildOf(car.transform.root)) continue;
                        string pth = c.name; for (Transform t = c.transform.parent; t != null; t = t.parent) pth = t.name + "/" + pth;
                        Debug.Log("[DESERTSEG] stallNear " + pth + " " + c.GetType().Name + " bounds=" + c.bounds.center.ToString("F1") + " size=" + c.bounds.size.ToString("F1"));
                    }
                }
                yield return new WaitForEndOfFrame();
                Capture("seg_" + k.ToString("00") + "_end" + (reached ? "" : "_STUCK"));
                DevRig.CrateIntegrity(out float valueNow, out float baseNow);
                float pct = baseNow > 0f ? 100f * valueNow / baseNow : -1f;
                bool crateBad = pct >= 0f && pct < 50f, fell = fellCount > 0, edgeBad = EdgeRectFrames > 0, slowBad = slowDrops > 0;   // slowBad: the crate lost health with the rig under SlowDropSpeed (unfair: walking-pace damage)   // edgeBad: striped rectangles at the screen edges (see EdgeRectCheck)
                   // a beat only passes if the crate survives the solo answer and the rig did not fall and respawn
                string line = string.Format(ci, "seg={0}->{1} arc={2:F0}->{3:F0} {4} endArc={5:F0} time={6:F1}s maxDev={7:F1}m vmax={8:F1} still={16:F1}s flips={9} recoveries={10}{11} crate={12:F0}% ({13:F0}/{14:F0}, start {15:F0})",
                    k, k + 1, a.Arc, b.Arc, reached ? (edgeBad ? "FAILED EDGE-RECT" : crateBad ? "FAILED CRATE-LOST" : slowBad ? "FAILED CRATE-SLOWDROP" : fell ? "FAILED FELL-RESPAWN" : beatWait > 0f && stillTotal > 2f ? "CROSSED BEAT-WAITED-OK" : "CROSSED") : "STUCK", arcNow, time, maxDev, vmax, flips, recoveries, recoveries > 0 ? "(" + lastReason + ")" : "", pct, valueNow, baseNow, valueStart, stillTotal);
                if (!reached || crateBad || slowBad || fell || edgeBad) stuckCount++;
                EdgeRectFrames = 0;
                Debug.Log("[DESERTSEG] " + line);
                System.IO.File.WriteAllText(System.IO.Path.Combine(_dir, "seg_" + k.ToString("00") + "_result.txt"), line + "\n");
            }

            PlayerVehicleInput.ScriptedRoute = default;
            WaitEncodes();
            Debug.Log("[DESERTSEG] done stuck=" + stuckCount);
            Application.Quit(stuckCount > 0 ? 1 : 0);
        }

        // Diagnostic for the brown striped rectangles at the screen edges of the seg PNGs: lists every enabled UI graphic wider/taller than 8 % of the screen.
        private static void LogBigUi()
        {
            foreach (var cm in Camera.allCameras) Debug.Log("[DESERTSEG] camera " + cm.name + " depth=" + cm.depth + " rect=" + cm.rect + " tex=" + (cm.targetTexture != null ? cm.targetTexture.name + " " + cm.targetTexture.width + "x" + cm.targetTexture.height : "screen") + " mask=" + cm.cullingMask + " clear=" + cm.clearFlags);
            foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) Debug.Log("[DESERTSEG] canvas " + cv.name + " mode=" + cv.renderMode + " root=" + cv.isRootCanvas + " order=" + cv.sortingOrder);
            foreach (var g in FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
            {
                if (!g.isActiveAndEnabled || g.canvas == null) continue;
                var r = g.rectTransform.rect; Vector3 sc = g.rectTransform.lossyScale;
                if (r.width * sc.x < Screen.width * 0.08f || r.height * sc.y < Screen.height * 0.08f) continue;
                var ri = g as UnityEngine.UI.RawImage; var im = g as UnityEngine.UI.Image;
                string path = g.name; for (Transform t = g.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                Debug.Log("[DESERTSEG] bigUI " + path + " " + g.GetType().Name + " " + (r.width * sc.x).ToString("F0") + "x" + (r.height * sc.y).ToString("F0") + " col=" + g.color + " tex=" + (ri != null ? (ri.texture != null ? ri.texture.name : "null") : im != null && im.sprite != null ? im.sprite.name : "-") + " canvas=" + g.canvas.rootCanvas.name);
            }
        }

        private static int NearestDesertIndexByPos(Vector3 p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < DesertLayout.Track.Length; i++) { float d = (DesertLayout.Track[i] - new Vector2(p.x, p.z)).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        private static int NearestDesertIndex(float arc)
        {
            int best = 0;
            for (int i = 0; i < DesertLayout.TrackArc.Length; i++) if (DesertLayout.TrackArc[i] <= arc) best = i; else break;
            return best;
        }
    }
}
