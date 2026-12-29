using FragileCargo.Core.Events;
using FragileCargo.Core.Build;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    // -desertdrive A-B (with -host -autodrive -dev -segcruise C -shots DIR): scripted desert drive. Warps the rig to desert track arc A (metres), then pursues the
    // track centreline until arc B (or the oasis). One [DESERTDRIVE] line every 2 s (arc, deviation, speed, crate, recoveries) and a final summary, plus real-player shots every 6 s
    // (rig in frame). Ranges are chosen so each launch stays inside the one-minute rule; a whole-route proof is several ranges.
    public sealed partial class ScreenshotRecorder
    {
        private System.Collections.IEnumerator DesertDriveRoutine(string range)
        {
            string[] ab = range.Split('-');
            float from = float.Parse(ab[0], System.Globalization.CultureInfo.InvariantCulture);
            float total = DesertLayout.TrackLength;
            float to = ab.Length > 1 ? Mathf.Min(float.Parse(ab[1], System.Globalization.CultureInfo.InvariantCulture), total) : total;
            float cruise = 12f, budget = 40f, latOff = 0f, shotEvery = 6f; bool followCam = false;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-segcruise") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cruise);
                if (args[i] == "-latoff") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out latOff);
                if (args[i] == "-chaseint") { followCam = true; float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out shotEvery); }
                if (args[i] == "-drivebudget") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out budget);
            }

            yield return new WaitForSecondsRealtime(4f);
            for (int i = 0; i < 600 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[DESERTDRIVE] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            float seatWait = Time.realtimeSinceStartup; while (!PlayerBridge.LocalIsDriver && Time.realtimeSinceStartup - seatWait < 35f) yield return null; // the scripted player walks round and sits first (~12 s)
            float value = -1f, baseValue = -1f; int recoveries = 0;
            System.Action<RecoveryInfo> onRecover = r => recoveries++;
            RecoveryEvents.Recovered.Subscribe(onRecover);

            var route = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < DesertLayout.Track.Length; i++)
                if (DesertLayout.TrackArc[i] >= from + 3f && DesertLayout.TrackArc[i] <= to + 30f && (route.Count == 0 || i % 2 == 0))
                    route.Add(new Vector3(DesertLayout.Track[i].x, DesertLayout.TrackElev[i], DesertLayout.Track[i].y));
            if (latOff != 0f) for (int i = 0; i < route.Count; i++) { Vector3 d = route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(i - 1, 0)]; Vector2 dir = new Vector2(d.x, d.z).normalized; route[i] += new Vector3(dir.y, 0f, -dir.x) * latOff; }
            bool kickLine = System.Array.IndexOf(args, "-kickline") >= 0; float runUp = 45f;
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-runup") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out runUp);
            GameObject kick = null; Vector3 kd = Vector3.forward, kc = default; // harness-only lookup of the climbing ramp (the one with the lower track arc of the pair)
            if (kickLine)
            {
                float best = float.MaxValue;
                foreach (GameObject go in FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                {
                    if (go.name != "Own_Desert_Kicker_Plank_A") continue;
                    if (DesertLayout.NearestTrack(new Vector2(go.transform.position.x, go.transform.position.z), 80f, out _, out int ti) && DesertLayout.TrackArc[ti] < best) { best = DesertLayout.TrackArc[ti]; kick = go; }
                }
                if (kick != null)
                {
                    int ia = NearestIndexByArc(best), ib = Mathf.Min(ia + 4, DesertLayout.Track.Length - 1);
                    kd = new Vector3(DesertLayout.Track[ib].x - DesertLayout.Track[ia].x, 0f, DesertLayout.Track[ib].y - DesertLayout.Track[ia].y).normalized;
                    kc = kick.transform.position;
                }
            }
            Vector3 kickWarp = default; float kickYaw = 0f;
            if (kick != null)
            {
                route.Clear();
                for (float d = -runUp - 5f; d <= 40f; d += 3f) { Vector3 q = kc + kd * d; q.y = DesertHeight.Height(q.x, q.z); route.Add(q); }
                kickWarp = route[0]; kickYaw = Mathf.Atan2(kd.x, kd.z) * Mathf.Rad2Deg;
                to = 1e9f; // the arc test never triggers; the run ends on budget or a 4 s stall
                Debug.Log("[DESERTDRIVE] kickline centre=" + kc + " dir=" + kd + " warp=" + kickWarp);
            }
            int s0 = NearestIndexByArc(from);
            Vector2 a = DesertLayout.Track[s0], b = DesertLayout.Track[Mathf.Min(s0 + 2, DesertLayout.Track.Length - 1)];
            float yaw = Mathf.Atan2(b.x - a.x, b.y - a.y) * Mathf.Rad2Deg;
            PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position };
            if (kick != null) DevRig.WarpToPosition(new Vector3(kickWarp.x, kickWarp.y + 1.5f, kickWarp.z), kickYaw);
            else if (from > 5f) DevRig.WarpToPosition(new Vector3(a.x, DesertHeight.Height(a.x, a.y) + 1.5f, a.y), yaw);
            yield return new WaitForSecondsRealtime(1.2f);
            int solveVariant = 1; // 0/1/2 = 12/20/28 degrees (-solvevar N)
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-solvevar") int.TryParse(args[i + 1], out solveVariant);
            // -solve a,b,c: ask the host (through the real build kit) for a Jump Ramp at each route arc (m) before driving, to prove a beat is solvable by building
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-solve")
                {
                    BuildBridge.DevIgnoreRange = true;
                    BuildBridge.Have = _ => 99;
                    for (int w = 0; w < 300 && !BuildBridge.Ready; w++) yield return null;
                    foreach (string part in args[i + 1].Split(','))
                    {
                        float at = float.Parse(part, System.Globalization.CultureInfo.InvariantCulture);
                        int k = NearestIndexByArc(at);
                        Vector2 q0 = DesertLayout.Track[k], q1 = DesertLayout.Track[Mathf.Min(k + 2, DesertLayout.Track.Length - 1)];
                        float ryaw = Mathf.Atan2(q1.x - q0.x, q1.y - q0.y) * Mathf.Rad2Deg;
                        Vector3 origin = new Vector3(q0.x, DesertHeight.Height(q0.x, q0.y), q0.y);
                        BuildBridge.RequestBuild(BuildKind.Ramp, solveVariant, origin, ryaw);
                        Debug.Log("[DESERTDRIVE] solve: ramp at arc " + at + " origin=" + origin + " yaw=" + ryaw);
                        yield return new WaitForSecondsRealtime(0.8f);
                    }
                }

            DevRig.ClearCrateImmunity();
            recoveries = 0;
            DevRig.CrateIntegrity(out value, out baseValue);
            float valueStart = value;
            PlayerVehicleInput.ScriptedCruise = cruise;
            PlayerVehicleInput.ScriptedRoute = route.ToArray();
            float t0 = Time.realtimeSinceStartup, nextLog = 0f, nextShot = 3f, maxDev = 0f, prevArc = from, regress = 0f, stillFor = 0f, lastT = t0, arc = from, vmax = 0f;
            bool traceDrive = System.Array.IndexOf(args, "-segtrace") >= 0; bool done = false, stalled = false, noShots = System.Array.IndexOf(args, "-driveNoShots") >= 0; float airNow = 0f, airTotal = 0f, airMax = 0f, peakY = -1e9f;   // Editor Play Mode in batch mode never reaches WaitForEndOfFrame
            while (!done)
            {
                yield return null;
                float now = Time.realtimeSinceStartup, el = now - t0, dt = now - lastT; lastT = now;
                Vector3 p = car.Body.position; DevRig.CrateIntegrity(out value, out baseValue);
                if (DesertLayout.NearestTrack(new Vector2(p.x, p.z), 120f, out float dist, out int idx)) { arc = DesertLayout.TrackArc[idx]; maxDev = Mathf.Max(maxDev, dist); }
                regress = Mathf.Max(regress, prevArc - arc); prevArc = Mathf.Max(prevArc, arc);
                float sp = new Vector2(car.Body.linearVelocity.x, car.Body.linearVelocity.z).magnitude; vmax = Mathf.Max(vmax, sp);
                if (car.Telemetry.GroundedWheels == 0) { airNow += dt; airTotal += dt; airMax = Mathf.Max(airMax, airNow); peakY = Mathf.Max(peakY, p.y); } else airNow = 0f; // airborne spells (-kickline acceptance: longest >= 0.5 s)
                if (el > nextLog) { nextLog += kick != null ? 0.5f : 2f; Debug.Log(string.Format("[DESERTDRIVE] t={0:F0}s arc={1:F0} pos=({2:F0},{3:F1},{4:F0}) dev={5:F1} speed={6:F1} up={7:F2} crate={8:F0}/{9:F0} recoveries={10}", el, arc, p.x, p.y, p.z, dist, sp, car.transform.up.y, value, baseValue, recoveries)); }
                if (traceDrive && arc > 10710f && arc < 10770f) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[DRIVETRACE] t={0:F2} arc={1:F0} sp={2:F1} pos=({3:F2},{4:F2},{5:F2}) pitch={6:F0} vy={7:F1} wheels={8}", el, arc, sp, p.x, p.y, p.z, car.transform.eulerAngles.x > 180 ? car.transform.eulerAngles.x - 360 : car.transform.eulerAngles.x, car.Body.linearVelocity.y, car.Telemetry.GroundedWheels));   // -segtrace: landing diagnosis
                if (el > nextShot && !noShots) { nextShot += shotEvery; yield return new WaitForEndOfFrame(); if (followCam) PlaceFollowCam(car.transform, car.Body.linearVelocity, shotEvery); Capture("desert_" + ((int)arc).ToString("0000")); }
                if (arc >= to - 8f) done = true;
                if (el > (kick != null ? 4f : 10f) + (kick != null ? runUp / 6f : 0f) && sp < 0.6f) stillFor += dt; else stillFor = 0f;
                if (stillFor > 4f) { stalled = true; done = true; }
                if (el > budget) { stalled = true; done = true; }
            }

            if (!noShots) { yield return new WaitForEndOfFrame(); Capture("desert_end"); }
            Debug.Log(string.Format("[DESERTDRIVE] RESULT range={0:F0}-{1:F0} {2} reachedArc={3:F0} time={4:F1}s maxDev={5:F1}m vmax={6:F1} regress={7:F1}m recoveries={8} crate={9:F0}/{10:F0} (start {11:F0}) pos={12} airMax={13:F2}s airTotal={14:F2}s",
                from, to, stalled ? (stillFor > 4f ? "STALLED" : "BUDGET") : "REACHED", arc, Time.realtimeSinceStartup - t0, maxDev, vmax, regress, recoveries, value, baseValue, valueStart, car.Body.position, airMax, airTotal));
            PlayerVehicleInput.ScriptedRoute = default;
            WaitEncodes();
            Application.Quit();
        }

        private static int NearestIndexByArc(float arc)
        {
            int best = 0;
            for (int i = 0; i < DesertLayout.TrackArc.Length; i++) if (DesertLayout.TrackArc[i] <= arc) best = i; else break;
            return best;
        }
    }
}
