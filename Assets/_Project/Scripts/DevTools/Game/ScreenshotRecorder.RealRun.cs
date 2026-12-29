using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    // Real-run harnesses (agent-realrun). All need -host -dev; each is one launch inside the 60 s rule.
    //   -realseg A-B [-segcruise N]  per-checkpoint-segment drive times + EVERY crate hit (arc, speed, $ lost) + a still of the HUD feedback 0.3 s after the first hit.
    //   -gorgereset                  gorge before placing -> planks placed -> Play again: stills + [GORGERESET] lines (BuildAgent.ServerResetGorge).
    //   -resultsshot [-resultsecs S] results card with a given run clock (RunEvents.Finished raised locally, as -menutour does).
    public sealed partial class ScreenshotRecorder
    {
        private System.Collections.IEnumerator RealSegRoutine(string range)
        {
            string[] ab = range.Split('-');
            int from = int.Parse(ab[0]), to = ab.Length > 1 ? int.Parse(ab[1]) : from;
            to = Mathf.Min(to, CheckpointRules.Count - 2);
            float cruise = float.Parse(Arg("-segcruise", "8"), System.Globalization.CultureInfo.InvariantCulture);
            bool lane = !Flag("-centre");
            float launchStart = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(6f);
            for (int i = 0; i < 600 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[REALSEG] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            int value = -1, baseValue = -1, hits = 0, shots = 0; bool shotDue = false; float shotAt = 0f; float arcNow = 0f; int curSeg = from;
            System.Action<CargoIntegrity> onCargo = v =>
            {
                value = v.Value; baseValue = v.BaseValue;
                if (v.Damage <= 0f) return;
                hits++;
                Debug.Log(string.Format("[REALSEG] HIT seg={0} arc={1:F0} speed={2:F1} dmg={3:F1} lost=${4} value=${5}/{6} integrity={7:F0}/{8:F0} pos=({9:F0},{10:F0},{11:F0})", curSeg, arcNow, new Vector2(car.Body.linearVelocity.x, car.Body.linearVelocity.z).magnitude,
                    v.Damage, v.ValueLost, v.Value, v.BaseValue, v.Integrity, v.Max, car.Body.position.x, car.Body.position.y, car.Body.position.z));
                if (shots < 2 && !shotDue) { shotDue = true; shotAt = Time.realtimeSinceStartup + 0.3f; }
            };
            CargoEvents.LocalCrateIntegrity.Subscribe(onCargo);
            for (int k = from; k <= to; k++)
            {
                if (Time.realtimeSinceStartup - launchStart > 31f) { Debug.Log("[REALSEG] launch budget used up before segment " + k); break; }
                curSeg = k;
                CheckpointPose a = CheckpointRules.At(k), b = CheckpointRules.At(k + 1);
                float len = b.Arc - a.Arc;
                var route = new System.Collections.Generic.List<Vector3>();
                for (float s = a.Arc + 4f; s < b.Arc + 24f; s += 6f)
                {
                    Vector3 bp = AmazonBotRoute.BotLinePoint(Mathf.Min(s, FragileCargo.Game.Art.TrackPath.Length));
                    Vector2 q = TrackAtArc(Mathf.Min(s, AmazonLayout.TrackArc[AmazonLayout.TrackArc.Length - 1]), out float ey);
                    route.Add(lane ? new Vector3(bp.x, ey, bp.z) : new Vector3(q.x, ey, q.y));
                }

                PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position };
                DevRig.WarpToArc(a.Arc);
                yield return new WaitForSecondsRealtime(0.8f);
                int hitsAtStart = hits; int valueStart = value;
                PlayerVehicleInput.ScriptedCruise = cruise;
                PlayerVehicleInput.ScriptedRoute = route.ToArray();
                float t0 = Time.realtimeSinceStartup, budget = Mathf.Min(len / 4f + 5f, 28f), stillFor = 0f, lastT = t0, vmax = 0f, tg0 = Time.time;
                bool reached = false;
                arcNow = a.Arc;
                while (true)
                {
                    yield return null;
                    float now = Time.realtimeSinceStartup, dt = now - lastT; lastT = now;
                    Vector3 p = car.Body.position;
                    if (AmazonLayout.NearestTrack(new Vector2(p.x, p.z), p.y, 60f, out _, out int idx)) arcNow = AmazonLayout.TrackArc[idx];
                    float sp = new Vector2(car.Body.linearVelocity.x, car.Body.linearVelocity.z).magnitude; vmax = Mathf.Max(vmax, sp);
                    if (shotDue && now >= shotAt) { shotDue = false; shots++; yield return new WaitForEndOfFrame(); Capture("hit_" + shots + "_seg" + k + "_arc" + Mathf.RoundToInt(arcNow)); }
                    if (CheckpointRules.IsAt(k + 1, p)) { reached = true; break; }
                    float el = now - t0;
                    if (el > 3f && sp < 0.6f) stillFor += dt; else stillFor = 0f;
                    if (stillFor > 3f || el > budget) break;
                }

                Debug.Log(string.Format("[REALSEG] seg={0}->{1} arc={2:F0}->{3:F0} len={4:F0}m reached={5} time={6:F1}s avg={7:F1}m/s vmax={8:F1} hits={9} lost=${10} cruise={11}", k, k + 1, a.Arc, b.Arc, len, reached,
                    Time.realtimeSinceStartup - t0, len / Mathf.Max(0.1f, Time.realtimeSinceStartup - t0), vmax, hits - hitsAtStart, valueStart >= 0 && value >= 0 ? valueStart - value : 0, cruise));
            }

            PlayerVehicleInput.ScriptedRoute = default;
            WaitEncodes();
            Debug.Log("[REALSEG] done totalHits=" + hits);
            Application.Quit();
        }

        private System.Collections.IEnumerator GorgeResetRoutine()
        {
            yield return new WaitForSecondsRealtime(7f);
            for (int i = 0; i < 400 && (DevRig.Car == null || FindFirstObjectByType<RunDirector>() == null); i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[GORGERESET] no vehicle"); Application.Quit(); yield break; }
            AmazonLayout.CreekCrossing cr = AmazonLayout.Crossings[0];
            var dir = new Vector3(cr.Dir.x, 0f, cr.Dir.y).normalized;
            var centre = new Vector3(cr.Center.x, cr.DeckY, cr.Center.y);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 lateral = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            float lip = AmazonHeight.CrossingLipHalf(0);
            Debug.Log("[GORGERESET] crossing[0] broken=" + cr.Broken + " lipHalf=" + lip.ToString("F1") + " at " + centre.ToString("F0") + " " + DevRig.GorgeReport() + " " + DevRig.BuiltReport());
            var rig = FindFirstObjectByType<PlayerCameraRig>(); var chase = FindFirstObjectByType<ChaseCamera>();
            if (rig != null) rig.enabled = false; if (chase != null) chase.enabled = false;
            void Shot(string nm)
            {
                Camera cm = Camera.main; if (cm == null) return;
                Vector3 cp = centre + lateral * 4f - dir * 10f + Vector3.up * 5.5f;
                cm.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(centre + Vector3.up * 0.5f - cp)); cm.fieldOfView = 60f;
                Capture(nm);
            }

            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && r.bounds.Contains(centre + Vector3.down * 1.5f)) Debug.Log("[GORGERESET] renderer at gap: " + r.name + " / " + r.transform.root.name + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null") + " bounds=" + r.bounds.size.ToString("F1"));
            foreach (Collider c in Physics.OverlapSphere(centre + Vector3.down * 1.5f, 1.5f, ~0, QueryTriggerInteraction.Collide)) Debug.Log("[GORGERESET] collider at gap: " + c.name + " / " + c.transform.root.name + " trigger=" + c.isTrigger);
            yield return new WaitForSecondsRealtime(1f);
            Shot("rg1_before"); yield return new WaitForEndOfFrame();
            Debug.Log("[GORGERESET] before placing: " + DevRig.GorgeReport() + " " + DevRig.BuiltReport());
            // two long planks across the gap, one per wheel track (as -gorgeseq); then a ramp piece beside the near lip
            BuildInput.DebugActive = true; BuildInput.DebugOriginSet = true; BuildInput.DebugOrigin = centre - dir * (lip + 2f); BuildInput.DebugYaw = yaw;
            BuildInput.DebugPiece = 1; FragileCargo.Networking.BuildBridge.DevIgnoreRange = true; FragileCargo.Networking.BuildBridge.Have = _ => 99;
            yield return new WaitForSecondsRealtime(1f);
            foreach (float off in new[] { -0.9f, 0.9f })
            {
                BuildInput.DebugFreePosition = centre + lateral * off + Vector3.up * 0.2f;
                BuildInput.DebugFreeEuler = new Vector3(0f, yaw, 0f);
                BuildInput.DebugFreePoseSet = true;
                yield return new WaitForSecondsRealtime(0.5f);
                BuildInput.DebugPlaceNow = true;
                yield return new WaitForSecondsRealtime(0.6f);
            }

            BuildInput.DebugFreePoseSet = false; BuildInput.DebugActive = false; BuildInput.DebugOriginSet = false;
            yield return new WaitForSecondsRealtime(3f);
            Shot("rg2_planks"); yield return new WaitForEndOfFrame();
            Debug.Log("[GORGERESET] deckY=" + centre.y.ToString("F2") + " " + DevRig.BuiltDetail());
            Debug.Log("[GORGERESET] planks placed: " + DevRig.GorgeReport() + " " + DevRig.BuiltReport());
            FindFirstObjectByType<RunDirector>()?.DevForceFinish();
            yield return new WaitForSecondsRealtime(2.5f);
            Debug.Log("[GORGERESET] run finished, results up: " + DevRig.BuiltReport());
            FragileCargo.Core.UI.HudEvents.MenuInput.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Play again
            yield return new WaitForSecondsRealtime(4f);
            Shot("rg3_after_play_again"); yield return new WaitForEndOfFrame();
            Debug.Log("[GORGERESET] after Play again: " + DevRig.GorgeReport() + " " + DevRig.BuiltReport());
            WaitEncodes();
            Application.Quit();
        }

        private System.Collections.IEnumerator ResultsShotRoutine()
        {
            yield return new WaitForSecondsRealtime(9f);
            foreach (ChallengeZone z in ChallengeZones.All) Debug.Log("[ZONES] " + z.Name + " arc " + z.Start.ToString("F0") + ".." + z.End.ToString("F0") + (z.Bridge ? " (bridge)" : ""));
            Debug.Log("[ZONES] checkpoints=" + CheckpointRules.Count + " lastArc=" + CheckpointRules.At(CheckpointRules.Count - 1).Arc.ToString("F0") + " trackLen=" + AmazonLayout.TrackArc[AmazonLayout.TrackArc.Length - 1].ToString("F0"));
            float secs = float.Parse(Arg("-resultsecs", "300"), System.Globalization.CultureInfo.InvariantCulture);
            RunEvents.Finished.Raise(new RunResult(true, 78f, 100f, secs, FragileCargo.Core.Economy.CargoValueMath.Cargo(PickupTuning.Total, 78f, 100f)));
            yield return new WaitForSecondsRealtime(2.2f);
            Capture("results_" + Mathf.RoundToInt(secs) + "s");
            WaitEncodes();
            Application.Quit();
        }
    }
}
