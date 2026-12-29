using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    // -pyrcrash LAP (with -host -autodrive -dev -shots DIR): warps the rig onto the pyramid road at lap LAP (east side), drives tangentially then curves straight out
    // through the parapet and off the edge; logs [PYRCRASH] every 0.25 s and captures frames (~every 0.35 s) until it has settled on the terrace below.
    public sealed partial class ScreenshotRecorder
    {
        private static float FollowSide = 4f, FollowUp = 8f;
        private float _fcLast; private Vector3 _fcPos, _fcFwd = Vector3.forward; private bool _fcInit;

        /// <summary>Harness-only external follow camera (replaces the cab view in crash/jump shots): sits behind and to the side of the rig, above it, smoothed, looking at the bus.</summary>
        private void PlaceFollowCam(Transform rig, Vector3 velocity, float dt)
        {
            Camera cam = Camera.main; if (cam == null) return;
            float rt = Time.realtimeSinceStartup; dt = _fcInit ? rt - _fcLast : 1f; _fcLast = rt; // smooth by real time between shots, whatever the caller passes
            var rigc = FindFirstObjectByType<PlayerCameraRig>(); if (rigc != null) rigc.enabled = false;
            var chase = FindFirstObjectByType<ChaseCamera>(); if (chase != null) chase.enabled = false;
            Vector3 h = new Vector3(velocity.x, 0f, velocity.z); if (h.sqrMagnitude < 4f) { h = rig.forward; h.y = 0f; }
            h.Normalize();
            _fcFwd = _fcInit ? Vector3.Slerp(_fcFwd, h, Mathf.Clamp01(dt * 5f)) : h; 
            Vector3 right = Vector3.Cross(Vector3.up, _fcFwd);
            Vector3 want = rig.position - _fcFwd * 16f + right * FollowSide + Vector3.up * FollowUp;
            _fcPos = _fcInit ? Vector3.Lerp(_fcPos, want, Mathf.Clamp01(dt * 6f)) : want; _fcInit = true;
            cam.transform.SetPositionAndRotation(_fcPos, Quaternion.LookRotation(rig.position + Vector3.up * 1.5f - _fcPos, Vector3.up));
            cam.fieldOfView = 55f;
        }

        private System.Collections.IEnumerator PyramidCrashRoutine(string lapArg)
        {
            int lap = int.Parse(lapArg, System.Globalization.CultureInfo.InvariantCulture);
            float cruise = 14f;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-segcruise") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cruise);
            yield return new WaitForSecondsRealtime(4f);
            for (int i = 0; i < 600 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[PYRCRASH] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            float seatWait = Time.realtimeSinceStartup; while (!PlayerBridge.LocalIsDriver && Time.realtimeSinceStartup - seatWait < 35f) yield return null;
            // route: tangent run on the road (CCW as the spiral), then radius ramps from road centre to 1.6 terraces out
            var route = new System.Collections.Generic.List<Vector3>();
            float s0 = lap + 0.0f; // th = 0 (east)
            const float Span = 0.30f, Pre = 0.15f;
            for (int i = 0; i <= 30; i++)
            {
                float f = i / 30f, s = s0 - Pre + f * Span;
                float off = 0.5f + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.42f) / 0.40f)) * 1.6f;
                float th = ((s - lap) % 1f + 1f) % 1f * PyramidLayout.TwoPi;
                Vector2 p = PyramidLayout.PointAt(PyramidLayout.RTop + PyramidLayout.Step * (s + off), th);
                route.Add(new Vector3(p.x, PyramidLayout.Height(p.x, p.y), p.y));
            }
            Vector3 a = PyramidLayout.RoadPoint(s0 - Pre), b = PyramidLayout.RoadPoint(s0 - Pre + 0.01f);
            float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
            PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position };
            DevRig.WarpToPosition(new Vector3(a.x, a.y + 1.5f, a.z), yaw);
            yield return new WaitForSecondsRealtime(1.5f);
            DevRig.ClearCrateImmunity();
            DevRig.CrateIntegrity(out float v0, out float baseV);
            int recoveries = 0; System.Action<RecoveryInfo> onRecover = r => recoveries++; RecoveryEvents.Recovered.Subscribe(onRecover);
            PlayerVehicleInput.ScriptedCruise = cruise;
            PlayerVehicleInput.ScriptedRoute = route.ToArray();
            float t0 = Time.realtimeSinceStartup, nextLog = 0f, nextShot = 0f, startY = car.Body.position.y, minY = startY, still = 0f, lastT = t0, vmax = 0f, fallStart = -1f;
            bool done = false;
            while (!done)
            {
                yield return null;
                float now = Time.realtimeSinceStartup, el = now - t0, dt = now - lastT; lastT = now;
                Vector3 p = car.Body.position; Vector3 vel = car.Body.linearVelocity; float sp = new Vector2(vel.x, vel.z).magnitude; vmax = Mathf.Max(vmax, sp); minY = Mathf.Min(minY, p.y);
                DevRig.CrateIntegrity(out float val, out _);
                if (fallStart < 0f && p.y < startY - 1.2f) fallStart = el;
                if (el >= nextLog) { nextLog += 0.25f; Debug.Log(string.Format("[PYRCRASH] t={0:F2} pos=({1:F1},{2:F2},{3:F1}) h={4:F1} speed={5:F1} vy={6:F1} up={7:F2} crate={8:F1}/{9:F0} rec={10}", el, p.x, p.y, p.z, PyramidLayout.Height(p.x, p.z), sp, vel.y, car.transform.up.y, val, baseV, recoveries)); }
                if (el >= nextShot && el > 1f) { nextShot = el + 0.3f; yield return new WaitForEndOfFrame(); PlaceFollowCam(car.transform, vel, dt); Capture("pyrcrash_" + ((int)(el * 100)).ToString("0000")); }
                if (fallStart > 0f && el - fallStart > 2.5f && vel.magnitude < 1.5f) still += dt; else still = 0f;
                if (still > 1.5f || el > 25f) done = true;
            }
            yield return new WaitForEndOfFrame(); PlaceFollowCam(car.transform, Vector3.zero, 0.1f); Capture("pyrcrash_end");
            DevRig.CrateIntegrity(out float v1, out _);
            Debug.Log(string.Format("[PYRCRASH] RESULT lap={0} dropped={1:F1}m fell={2} vmax={3:F1} crate {4:F1}->{5:F1}/{6:F0} up={7:F2} recoveries={8} final=({9:F1},{10:F2},{11:F1}) groundH={12:F2}", lap, startY - minY, fallStart > 0f, vmax, v0, v1, baseV, car.transform.up.y, recoveries, car.Body.position.x, car.Body.position.y, car.Body.position.z, PyramidLayout.Height(car.Body.position.x, car.Body.position.z)));
            PlayerVehicleInput.ScriptedRoute = default;
            WaitEncodes();
            Application.Quit();
        }
    }
}
