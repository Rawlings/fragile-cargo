using FragileCargo.Core.Build;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    // -beatseq tow|zip (with -host -autodrive -dev): real-frame proof of the two tool beats. tow: warp into the sink, tie a Tow Line bus -> anchor tree, let it haul, shots tow_1..3.
    // zip: look at the mound + platform, tie a Zipline from the mound top (bus-roof height) to the platform post, ride it; shots zip_1..4.
    public sealed partial class ScreenshotRecorder
    {
        private System.Collections.IEnumerator BeatSeqRoutine(string which)
        {
            yield return new WaitForSecondsRealtime(6f);
            for (int i = 0; i < 600 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[BEATSEQ] no vehicle"); Application.Quit(); yield break; }
            Transform car = DevRig.Car.transform;
            BuildBridge.DevIgnoreRange = true;
            PlayerVehicleInput.ScriptedRoute = new[] { car.position };
            Camera cam = Camera.main;
            if (which == "tow")
            {
                float s = ChallengeZones.Get(RouteBeats.TowName).S;
                DevRig.WarpToArc(s + RouteBeats.SinkStart - 16f);
                yield return new WaitForSecondsRealtime(2f);
                yield return new WaitForEndOfFrame();
                Capture("tow_0_approach_chase");
                var rigc = FindFirstObjectByType<PlayerCameraRig>(); if (rigc != null) rigc.enabled = false;
                var chasec = FindFirstObjectByType<ChaseCamera>(); if (chasec != null) chasec.enabled = false;
                GameObject pud = GameObject.Find("SinkPuddle");
                Vector3 pf = pud != null ? pud.transform.forward : car.forward, pc = pud != null ? pud.transform.position : car.position;
                Debug.Log("[BEATSEQ] puddle at " + pc + " fwd " + pf + " bus " + car.position);
                foreach (RaycastHit rh in Physics.RaycastAll(pc + Vector3.up * 10f, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore)) Debug.Log("[BEATSEQ] ray " + rh.collider.name + " y=" + rh.point.y.ToString("F2"));
                var prs = pud != null ? pud.GetComponent<Renderer>() : null; Debug.Log("[BEATSEQ] puddle renderer " + (prs != null ? prs.enabled + " bounds " + prs.bounds : "none"));
                cam.transform.SetPositionAndRotation(pc + Vector3.up * 16f - pf * 4f, Quaternion.LookRotation(pc - (pc + Vector3.up * 16f - pf * 4f)));
                yield return new WaitForEndOfFrame();
                Capture("tow_0_topdown");
                Vector3 cp0 = pc - pf * (RouteBeats.SinkLength * 0.5f + 15f) + Vector3.up * 3.2f;
                cam.transform.SetPositionAndRotation(cp0, Quaternion.LookRotation(pc - cp0));
                cam.fieldOfView = 60f;
                yield return new WaitForEndOfFrame();
                Capture("tow_0_approach_far15m");
                cp0 = pc - pf * (RouteBeats.SinkLength * 0.5f + 7f) + Vector3.up * 2.0f;
                cam.transform.SetPositionAndRotation(cp0, Quaternion.LookRotation(pc + pf * 4f - cp0));
                cam.fieldOfView = 70f;
                yield return new WaitForEndOfFrame();
                Capture("tow_0_approach_cockpit");
                if (rigc != null) rigc.enabled = true; if (chasec != null) chasec.enabled = true;
                DevRig.WarpToArc(s + RouteBeats.SinkStart + RouteBeats.SinkLength * 0.1f);
                yield return new WaitForSecondsRealtime(2f);
                yield return new WaitForEndOfFrame();
                Capture("tow_1_stuck");
                GameObject tree = null; float best = 1e9f;
                foreach (CapsuleCollider cc in FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None))
                    if (cc.name == "AnchorTree") { float d = (cc.transform.position - car.position).sqrMagnitude; if (d < best) { best = d; tree = cc.gameObject; } }
                if (tree == null) { Debug.Log("[BEATSEQ] no tree"); Application.Quit(); yield break; }
                Vector3 anchor = tree.transform.position; anchor.y = car.position.y + 1f;
                Vector3 toBus = car.position - anchor; toBus.y = 0f; anchor += toBus.normalized * (RouteBeats.TreeRadius + 0.15f);
                Vector3 before = car.position;
                RopeBridge.Place(RopeKind.TowLine, new Vector3(0f, 0.7f, 2.2f), anchor, 1);
                Debug.Log("[BEATSEQ] tow tied to " + anchor + " span " + Vector3.Distance(car.TransformPoint(new Vector3(0f, 0.7f, 2.2f)), anchor).ToString("F1"));
                yield return new WaitForSecondsRealtime(2.5f);
                yield return new WaitForEndOfFrame();
                Capture("tow_2_hauling");
                yield return new WaitForSecondsRealtime(7f);
                yield return new WaitForEndOfFrame();
                Capture("tow_3_out");
                Debug.Log("[BEATSEQ] tow moved " + Vector3.Distance(before, car.position).ToString("F1") + " m, now " + car.position);
            }
            else
            {
                float s = ChallengeZones.Get(RouteBeats.ZipName).S;
                DevRig.WarpToArc(s + RouteBeats.RampStart - 14f);
                yield return new WaitForSecondsRealtime(2f);
                yield return new WaitForEndOfFrame();
                Capture("zip_1_approach");
                GameObject post = GameObject.Find("ZipPost"), top = GameObject.Find("MoundTop");
                if (post == null || top == null) { Debug.Log("[BEATSEQ] no zip parts"); Application.Quit(); yield break; }
                Vector3 low = post.transform.position + Vector3.up * (RouteBeats.PostHeight * 0.5f - 0.1f);
                Vector3 hi = top.transform.position; hi.y += RouteBeats.BusRoof;
                Vector3 toward = low - hi; toward.y = 0f;
                hi += toward.normalized * 2f;
                var rig = FindFirstObjectByType<PlayerCameraRig>(); if (rig != null) rig.enabled = false;
                var chase = FindFirstObjectByType<ChaseCamera>(); if (chase != null) chase.enabled = false;
                Vector3 mid = (hi + low) * 0.5f, side = Vector3.Cross(toward.normalized, Vector3.up) * 11f;
                cam.transform.SetPositionAndRotation(mid + side + Vector3.up * 5f, Quaternion.LookRotation(mid - (mid + side + Vector3.up * 5f)));
                yield return new WaitForEndOfFrame();
                Capture("zip_2_site");
                RopeBridge.Place(RopeKind.Zipline, hi, low, 0);
                Debug.Log("[BEATSEQ] zip tied " + hi + " -> " + low + " verdict " + RopeMath.CheckSpan(RopeKind.Zipline, hi, low));
                yield return new WaitForSecondsRealtime(1.5f);
                yield return new WaitForEndOfFrame();
                Capture("zip_3_tied");
                Debug.Log("[BEATSEQ] ride " + BuildBridge.DevStartRide());
                yield return new WaitForSecondsRealtime(2.2f);
                yield return new WaitForEndOfFrame();
                Capture("zip_4_riding");
                yield return new WaitForSecondsRealtime(4f);
                yield return new WaitForEndOfFrame();
                Capture("zip_5_landed");
            }

            Application.Quit();
        }
    }
}
