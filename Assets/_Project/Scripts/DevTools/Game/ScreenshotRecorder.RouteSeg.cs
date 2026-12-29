using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    // -routeseg A-B (with -host -autodrive -dev): the segment-by-segment route traversal harness (Tools/route_seg.py, Docs/design/ROUTE_TRAVERSAL.md).
    // For every checkpoint k in A..B: warp the rig to checkpoint k, drive the track centreline with the scripted pursuit driver until checkpoint k+1 is reached,
    // the car stalls, or the time budget runs out; log one [ROUTESEG] line (reached, time, max lateral deviation, stall position + arc, flips, recoveries, crate value)
    // and write seg_<k>_start / seg_<k>_end PNGs. Segments are independent (each begins with a fresh warp), so a launch covers a few of them inside the 60 s rule.
    public sealed partial class ScreenshotRecorder
    {
        private const int FordSeg = 57;   // Two-hop ford: the segment whose start checkpoint is the one before the ford (see the [ROUTESEG] checkpoint arcs line)

        // gorge: true once the position is beyond the far lip of the first crossing along its direction
        private static float ArgFloat(string name, float def)
        {
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) return v;
            return def;
        }

        private static bool PastGorgeLip(Vector3 p, float margin = 2f)
        {
            AmazonLayout.CreekCrossing cr = AmazonLayout.Crossings[0];
            return Vector2.Dot(new Vector2(p.x, p.z) - cr.Center, cr.Dir) > AmazonHeight.CrossingLipHalf(0) + margin;
        }

        private static float LaneLat(float arc)
        {
            Vector3 l = AmazonBotRoute.BotLinePoint(arc); Vector2 q = FragileCargo.Game.Art.TrackPath.At(arc), t = FragileCargo.Game.Art.TrackPath.Tangent(arc);
            return (l.x - q.x) * t.y - (l.z - q.y) * t.x;
        }

        private System.Collections.IEnumerator RouteSegRoutine(string range)
        {
            string[] ab = range.Split('-');
            int from = int.Parse(ab[0]), to = ab.Length > 1 ? int.Parse(ab[1]) : from;
            to = Mathf.Min(to, CheckpointRules.Count - 2);
            float cruise = 8f;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-segcruise") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cruise);
            bool solve = System.Array.IndexOf(args, "-segsolve") >= 0;
            if (System.Array.IndexOf(args, "-segprofile") >= 0)
            {
                FragileCargo.Core.Level.AmazonHeight.Prepare();
                var sbp = new System.Text.StringBuilder();
                for (float ar = 500f; ar <= 800f; ar += 8f) { Vector2 pp = FragileCargo.Game.Art.TrackPath.At(ar); sbp.Append(ar.ToString("F0") + ":" + FragileCargo.Core.Level.AmazonHeight.Height(pp.x, pp.y).ToString("F1") + " "); }
                Debug.Log("[ROUTESEG] profile " + sbp);
            }

            { var cs = new System.Text.StringBuilder(); for (int c = 0; c < CheckpointRules.Count; c++) cs.Append(c + ":" + CheckpointRules.At(c).Arc.ToString("F0") + " "); Debug.Log("[ROUTESEG] checkpoint arcs " + cs); }
            bool lane = System.Array.IndexOf(args, "-centre") < 0;
            float launchStart = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(6f);
            for (int i = 0; i < 600 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[ROUTESEG] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            for (float w = Time.realtimeSinceStartup; !DevRig.LocalSeated && Time.realtimeSinceStartup - w < 15f;) yield return null;   // the scripted driver walks in first
            Debug.Log("[ROUTESEG] seated=" + DevRig.LocalSeated);
            launchStart = Time.realtimeSinceStartup - 8f;
            car.Body.gameObject.AddComponent<RouteHitLog>();   // dev diagnostic: every static contact on the way, with collider + renderer info
            int value = -1, baseValue = -1, recoveries = 0; RecoveryReason lastReason = RecoveryReason.None;
            System.Action<CargoIntegrity> onCargo = v => { value = v.Value; baseValue = v.BaseValue; };
            System.Action<RecoveryInfo> onRecover = r => { recoveries++; lastReason = r.Reason; };
            CargoEvents.LocalCrateIntegrity.Subscribe(onCargo);
            RecoveryEvents.Recovered.Subscribe(onRecover);
            var cam = FindFirstObjectByType<PlayerCameraRig>();
            for (int k = from; k <= to; k++)
            {
                if (Time.realtimeSinceStartup - launchStart > ArgFloat("-seglaunch", 30f)) { Debug.Log("[ROUTESEG] launch budget used up before segment " + k); break; }
                int tgt = solve && k == FordSeg ? k + 2 : k + 1;   // ford: checkpoint k+1 sits in the second gap (a warp there lands in the pit), so the solved run goes on to k+2
                CheckpointPose a = CheckpointRules.At(k), b = CheckpointRules.At(tgt);
                if (k == 0 && System.Array.IndexOf(args, "-fromspawn") >= 0) a = CheckpointRules.PoseAtArc(2f, false);   // through the base camp gate
                if (solve && k == 3) a = CheckpointRules.PoseAtArc(316f, false);   // the barricade is 2 m past the checkpoint: back the start off so the ramp has a run-up
                if (solve && k == 15) a = CheckpointRules.PoseAtArc(828f, false);   // the checkpoint is ON the lip: start back so the planks are laid ahead of the rig, not under it
                float len = b.Arc - a.Arc;
                var route = new System.Collections.Generic.List<Vector3>();
                for (float s = a.Arc + 4f; s < b.Arc + ((solve && k == 15) ? 48f : 24f); s += 6f)
                {
                    Vector3 bp = lane ? AmazonBotRoute.BotLinePoint(Mathf.Min(s, FragileCargo.Game.Art.TrackPath.Length)) : default;
                    Vector2 q = TrackAtArc(Mathf.Min(s, AmazonLayout.TrackArc[AmazonLayout.TrackArc.Length - 1]), out float ey);
                    route.Add(lane ? new Vector3(bp.x, ey, bp.z) : new Vector3(q.x, ey, q.y));
                }

                PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position };
                if (lane && Mathf.Abs(LaneLat(a.Arc)) > 0.5f)
                {
                    // the bot's weave/detour lane is already offset here (a real run drives into it from the approach): start ON the lane, pointing along it
                    Vector3 l0 = AmazonBotRoute.BotLinePoint(a.Arc), l1 = AmazonBotRoute.BotLinePoint(a.Arc + 6f);
                    float gy = a.Position.y;
                    if (Physics.Raycast(new Vector3(l0.x, a.Position.y + 25f, l0.z), Vector3.down, out RaycastHit gh, 60f, ~0, QueryTriggerInteraction.Ignore)) gy = gh.point.y + 1.2f;
                    DevRig.WarpToPosition(new Vector3(l0.x, gy, l0.z), Mathf.Atan2(l1.x - l0.x, l1.z - l0.z) * Mathf.Rad2Deg);
                }
                else if (Physics.Raycast(new Vector3(a.Position.x, a.Position.y + 25f, a.Position.z), Vector3.down, out RaycastHit top, 60f, ~0, QueryTriggerInteraction.Ignore) && top.point.y > a.Position.y + 2f)
                {
                    // a set piece's progress marker sits UNDER the raised structure (winch hill summit, deck): start on its top surface, as a rig that climbed it would be (not squeezed under the descent)
                    DevRig.WarpToPosition(new Vector3(a.Position.x, top.point.y + 1.2f, a.Position.z), a.Rotation.eulerAngles.y);
                }
                else DevRig.WarpToArc(a.Arc);
                DevRig.ClearCrateImmunity();
                recoveries = 0; lastReason = RecoveryReason.None;
                yield return new WaitForSecondsRealtime(0.8f);
                yield return new WaitForEndOfFrame();
                recoveries = 0; lastReason = RecoveryReason.None;
                PlayerVehicleInput.ScriptedCruise = 0f; PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position + car.transform.forward * 3f };   // hold still while the solve is laid (the route set before the warp pointed at the OLD position: the rig drove off while the planks went down)
                if (System.Array.IndexOf(args, "-segtrace") >= 0) Debug.Log("[ROUTESEG] pre-solve pos=" + car.Body.position.ToString("F1") + " yaw=" + car.transform.eulerAngles.y.ToString("F0") + " warpArc=" + a.Arc + " poseYaw=" + a.Rotation.eulerAngles.y.ToString("F0"));
                if (solve && (k == 3 || k == 9 || k == 15 || k == 68 || k == FordSeg)) yield return SolveObstacle(k);
                if (System.Array.IndexOf(args, "-segtrace") >= 0) { Debug.Log("[ROUTESEG] post-solve pos=" + car.Body.position.ToString("F1") + " yaw=" + car.transform.eulerAngles.y.ToString("F0")); foreach (Collider oc in Physics.OverlapSphere(car.Body.position, 7f, ~0, QueryTriggerInteraction.Ignore)) if (!(oc is TerrainCollider) && (oc.attachedRigidbody == null || oc.attachedRigidbody != car.Body)) Debug.Log("[ROUTESEG] near " + (oc.transform.parent != null ? oc.transform.parent.name : "") + "/" + oc.name + " rb=" + (oc.attachedRigidbody != null) + " ctr=" + oc.bounds.center.ToString("F1") + " size=" + oc.bounds.size.ToString("F1")); }
                Capture("seg_" + k.ToString("00") + "_start");
                PlayerVehicleInput.ScriptedCruise = solve && k == 15 ? Mathf.Min(cruise, 5f) : cruise;   // gorge: a 7 m/s hit on the plank ends costs the crate 30; 5 m/s crosses clean
                PlayerVehicleInput.ScriptedRoute = route.ToArray();
                float t0 = Time.realtimeSinceStartup, budget = ArgFloat("-segbudget", Mathf.Min(len / 4f + 5f, 28f)), stillFor = 0f, flipFor = 0f, maxDev = 0f, lastT = t0;
                int flips = 0; bool flipped = false, reached = false, stalled = false; Vector3 stallPos = default; float stallArc = 0f, vmax = 0f, arcNow = a.Arc;
                bool winchSeg = solve && k == 17, winchTried = false; if (winchSeg) DevRig.InstallWinch();   // Winch hill: the winch key is pressed (by a rider) at the foot of the slope
                int valueStart = value; bool traceOn = System.Array.IndexOf(args, "-segtrace") >= 0; float lastTrace = 0f;
                while (true)
                {
                    yield return null;
                    float now = Time.realtimeSinceStartup, dt = now - lastT; lastT = now;
                    Vector3 p = car.Body.position;
                    if (AmazonLayout.NearestTrack(new Vector2(p.x, p.z), p.y, 60f, out float dist, out int idx)) { maxDev = Mathf.Max(maxDev, dist); arcNow = AmazonLayout.TrackArc[idx]; }
                    if (winchSeg && !winchTried && arcNow >= 1024f && DevRig.StartWinch()) { winchTried = true; Debug.Log("[ROUTESEG] winch hooked at arc " + arcNow.ToString("F0")); }
                    float sp = new Vector2(car.Body.linearVelocity.x, car.Body.linearVelocity.z).magnitude; vmax = Mathf.Max(vmax, sp);
                    // Solved gorge: checkpoint 16 sits over the gap, so "at the checkpoint AND past the lip" can never hold. Arrival = the bus is 10 m past the far lip, i.e. the trailer (about 6 m behind the bus) is clear of the plank ends too.
                    if (solve && k == 15) { if (PastGorgeLip(p, 10f)) { reached = true; break; } }
                    else if (CheckpointRules.IsAt(tgt, p) && arcNow >= b.Arc - 4f) { reached = true; break; }
                    float el = now - t0;
                    if (car.transform.up.y < 0.25f) { flipFor += dt; if (flipFor > 1f && !flipped) { flipped = true; flips++; } } else { flipFor = 0f; flipped = false; }
                    if (traceOn && now - lastTrace > 0.5f) { lastTrace = now; Vector2 tg = FragileCargo.Game.Art.TrackPath.Tangent(arcNow); Debug.Log(string.Format("[ROUTESEG] trace t={0:F1} arc={1:F0} dev={2:F1} v={3:F1} yaw={4:F0} trackYaw={5:F0} pos=({6:F0},{7:F1},{8:F0}) steer={9:F2} thr={10:F2}", el, arcNow, AmazonLayout.NearestTrack(new Vector2(p.x, p.z), p.y, 60f, out float td, out int _ti) ? td : -1f, sp, car.transform.eulerAngles.y, Mathf.Atan2(tg.x, tg.y) * Mathf.Rad2Deg, p.x, p.y, p.z, car.CurrentInput.Steer, car.CurrentInput.Throttle)); }
                    if (el > 3f && sp < 0.6f) stillFor += dt; else stillFor = 0f;
                    if (stillFor > 3f) { stalled = true; stallPos = p; stallArc = arcNow; break; }
                    if (el > budget) { stalled = true; stallPos = p; stallArc = arcNow; break; }
                }

                float time = Time.realtimeSinceStartup - t0;
                if (!reached) StallDiag(car, stallPos);
                yield return new WaitForEndOfFrame();
                if (!reached && Camera.main != null)
                {   // side-on view of the stalled rig (the chase cam hides what the wheels are standing on)
                    Transform ct = Camera.main.transform; Vector3 keepP = ct.position; Quaternion keepR = ct.rotation;
                    Vector3 cp = car.Body.position, side = Vector3.ProjectOnPlane(car.transform.right, Vector3.up).normalized;
                    ct.SetPositionAndRotation(cp + side * 9f + Vector3.up * 1.5f, Quaternion.LookRotation(cp + Vector3.up * 0.3f - (cp + side * 9f + Vector3.up * 1.5f)));
                    Capture("seg_" + k.ToString("00") + "_side_STALL");
                    ct.SetPositionAndRotation(keepP, keepR);
                }

                if (!reached && System.Array.IndexOf(args, "-segretry") >= 0 && NetworkedVehicle.All.Count > 0)
                {   // the Backspace path: the driver's unstick puts rig + crate back at the last checkpoint (cooldown applies); then drive again from there
                    bool ok = NetworkedVehicle.All[0].ServerUnstick(out float cd);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Vector3 rp = car.Body.position;
                    AmazonLayout.NearestTrack(new Vector2(rp.x, rp.z), rp.y, 60f, out float rd, out int ri);
                    Debug.Log(string.Format("[ROUTESEG] backspace unstick ok={0} cooldownLeft={1:F1} -> arc={2:F0} (stall was {3:F0}) dist={4:F1} speed={5:F1}", ok, cd, AmazonLayout.TrackArc[ri], stallArc, rd, car.Body.linearVelocity.magnitude));
                }
                Capture("seg_" + k.ToString("00") + "_end" + (reached ? "" : "_STALL"));
                string verdictExtra = "";
                if (solve && k == 15)
                {   // gorge acceptance: end pose beyond the far lip AND the crew-wait prompt gone (this frame's context hints)
                    bool past = PastGorgeLip(car.Body.position), prompt = false;
                    for (int hi = 0; hi < ContextHints.Count; hi++) if (ContextHints.At(hi).Verb.Contains("must bridge")) prompt = true;
                    verdictExtra = " gorgePastLip=" + past + " waitPromptShown=" + prompt;
                    if (!past || prompt) reached = false;
                }
                Debug.Log(string.Format("[ROUTESEG] seg={0}->{1} arc={2:F0}->{3:F0} {4} time={5:F1}s maxDev={6:F1}m vmax={7:F1} flips={8} recoveries={9}{10} crate=${11}/{12} (start ${13}) crateNow={18} stall=({14:F0},{15:F1},{16:F0}) stallArc={17:F0}",
                    k, tgt, a.Arc, b.Arc, reached ? "reached" : (stillFor > 3f ? "STALLED" : "SLOW(budget, still moving)"), time, maxDev, vmax, flips, recoveries, recoveries > 0 ? "(" + lastReason + ")" : "", value, baseValue, valueStart,
                    stalled ? stallPos.x : 0f, stalled ? stallPos.y : 0f, stalled ? stallPos.z : 0f, stalled ? stallArc : 0f, DevRig.CrateIntegrity(out float ci, out float cm) ? (ci.ToString("F0") + "/" + cm.ToString("F0")) : "none"));
                { bool hv = DevRig.CrateIntegrity(out float rv, out float rm); System.IO.File.WriteAllText(System.IO.Path.Combine(_dir, "seg_" + k.ToString("00") + "_result.txt"), string.Format(System.Globalization.CultureInfo.InvariantCulture, "seg={0}->{1} verdict={2} crate={3}% ({4:F0}/{5:F0}) flips={6} time={7:F1}s endArc={8:F0}{9}\n", k, tgt, reached ? "CROSSED" : "STUCK", hv && rm > 0f ? (100f * rv / rm).ToString("F0") : "n/a", rv, rm, flips, time, stalled ? stallArc : arcNow, verdictExtra)); }
            }

            PlayerVehicleInput.ScriptedRoute = default;
            WaitEncodes();
            Debug.Log("[ROUTESEG] done");
            Application.Quit();
        }
    }

    public sealed partial class ScreenshotRecorder
    {
        // dev diagnostic: what is the stalled car touching / inside (names, bounds, trigger flag)
        private static void StallDiag(RaycastVehicle car, Vector3 at)
        {
            Debug.Log(string.Format("[ROUTESEG] stall-pose car pos={0} euler={1}", car.Body.position, car.transform.eulerAngles));
            var sb = new System.Text.StringBuilder();
            for (int w = 0; w < car.WheelCount; w++) { WheelState ws = car.GetWheelState(w); sb.Append(string.Format(" w{0}[g={1} N={2:F0} n=({3:F2},{4:F2},{5:F2}) cp=({6:F1},{7:F2},{8:F1})]", w, ws.Grounded ? 1 : 0, ws.NormalForce, ws.ContactNormal.x, ws.ContactNormal.y, ws.ContactNormal.z, ws.ContactPoint.x, ws.ContactPoint.y, ws.ContactPoint.z)); }
            for (int w = 0; w < car.WheelCount; w++)
            {
                WheelState ws = car.GetWheelState(w);
                if (Physics.Raycast(ws.ContactPoint + Vector3.up * 0.2f, Vector3.down, out RaycastHit gh, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Rigidbody rb = gh.collider.attachedRigidbody; Transform tt = gh.collider.transform; string path = tt.name; for (int i = 0; i < 3 && tt.parent != null; i++) { tt = tt.parent; path = tt.name + "/" + path; }
                    Debug.Log("[ROUTESEG] stall-under w" + w + " " + path + " rb=" + (rb == null ? "static" : (rb.isKinematic ? "kinematic" : "DYNAMIC v=" + rb.linearVelocity.magnitude.ToString("F2") + " m=" + rb.mass.ToString("F0"))));
                }
            }

            if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0].Trailer != null)
            {
                Transform tr = NetworkedVehicle.All[0].Trailer.transform; Rigidbody trb = tr.GetComponentInChildren<Rigidbody>() ?? tr.GetComponentInParent<Rigidbody>();
                Debug.Log("[ROUTESEG] stall-trailer pos=" + tr.position + " euler=" + tr.eulerAngles + " v=" + (trb != null ? trb.linearVelocity.ToString("F2") : "?") + " m=" + (trb != null ? trb.mass.ToString("F0") : "?"));
            }

            Debug.Log(string.Format("[ROUTESEG] stall-input thr={0:F2} brk={1:F2} steer={2:F2} backoff={3} wheels:{4}", car.CurrentInput.Throttle, car.CurrentInput.Brake, car.CurrentInput.Steer, car.BackoffTicksLeft, sb));
            var hits = Physics.OverlapSphere(car.Body.position, 3.5f, ~0, QueryTriggerInteraction.Collide);
            foreach (Collider c in hits)
            {
                if (c.attachedRigidbody != null && c.attachedRigidbody == car.Body) continue;
                Bounds b = c.bounds;
                Debug.Log(string.Format("[ROUTESEG] stall-near {0}/{1} {2} trigger={3} ctr=({4:F1},{5:F1},{6:F1}) size=({7:F1},{8:F1},{9:F1}) carY={10:F2} vel={11:F2}", c.transform.parent != null ? c.transform.parent.name : "", c.name, c.GetType().Name, c.isTrigger, b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, car.Body.position.y, car.Body.linearVelocity.magnitude));
            }
        }
    }

    /// <summary>Dev-only: logs every static collision enter on the car body ([HITLOG]) so invisible obstacles on the route can be named and located.</summary>
    internal sealed class RouteHitLog : MonoBehaviour
    {
        private int _n;

        private float _lastStay; private int _stays; private Rigidbody _rb;

        /// <summary>BIGJUMP2: while the rig is (nearly) stationary, every 1.5 s name each collider it is pressed against ([HITSTAY] ours/theirs/normal/separation), so a soft-lock cause is read, not guessed.</summary>
        private void OnCollisionStay(Collision c)
        {
            if (_stays > 80 || Time.realtimeSinceStartup - _lastStay < 1.5f || c.collider is TerrainCollider || (c.rigidbody != null && !c.rigidbody.isKinematic)) return;
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_rb != null && _rb.linearVelocity.magnitude > 0.4f) return;
            _lastStay = Time.realtimeSinceStartup;
            for (int i = 0; i < c.contactCount && i < 4; i++) { ContactPoint cp = c.GetContact(i); _stays++; Debug.Log("[HITSTAY] " + name + " ours=" + cp.thisCollider.name + " theirs=" + cp.otherCollider.name + " pt=" + cp.point.ToString("F2") + " n=" + cp.normal.ToString("F2") + " sep=" + cp.separation.ToString("F3")); }
        }

        private void OnCollisionEnter(Collision c)
        {
            if ((c.rigidbody != null && !c.rigidbody.isKinematic) || c.collider is TerrainCollider || _n++ > 400) return;
            Collider col = c.collider;
            Bounds b = col.bounds;
            Renderer r = col.GetComponent<Renderer>();
            if (r == null) r = col.GetComponentInChildren<Renderer>();
            if (r == null && col.transform.parent != null) r = col.transform.parent.GetComponentInChildren<Renderer>();
            Transform t = col.transform; string path = t.name;
            for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; path = t.name + "/" + path; }
            float arc = FragileCargo.Game.Art.TrackPath.ArcOf(b.center.x, b.center.z, out float dist);
            if (c.contactCount > 0) { ContactPoint cp = c.GetContact(0); Debug.Log("[HITLOG] contact pt=" + cp.point.ToString("F2") + " n=" + cp.normal.ToString("F2") + " ours=" + cp.thisCollider.name + " theirs=" + cp.otherCollider.name + "@" + cp.otherCollider.bounds.max.y.ToString("F2") + " sep=" + cp.separation.ToString("F2")); }
            Debug.Log(string.Format("[HITLOG] t={0:F1} imp={1:F0} {2} ({3}) rend={4} at=({5:F1},{6:F1},{7:F1}) size=({8:F1},{9:F1},{10:F1}) arc={11:F0} trackDist={12:F1}", Time.realtimeSinceStartup, c.impulse.magnitude, path, col.GetType().Name, r == null ? "NONE" : (r.enabled ? r.sharedMaterial != null ? r.sharedMaterial.name : "nomat" : "DISABLED"), b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, arc, dist));
        }
    }
}
