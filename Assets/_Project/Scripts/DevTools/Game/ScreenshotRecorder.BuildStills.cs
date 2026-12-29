using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    // Build-mode stills (dev): a tour pose named bld_<scenario> sets the camera as usual, then this puts pieces down through the real placement path
    // (BuildInput forced pose + place, the host spawns real rigid bodies) a few metres in front of the camera and waits for physics before the capture.
    //   bld_ghost_ok  green ghost resting on the ground      bld_ghost_bad  red ghost sunk into the ground      bld_snap  ghost butted to a plank's end
    //   bld_seesaw    plank on a barrel (hinge), barrel dropped on one end        bld_spring  barrel thrown up by a spring pad
    //   bld_tyres     three stacked tyres, a barrel bounced off them              bld_raft    logs + planks lashed on the water, a barrel on the deck
    public sealed partial class ScreenshotRecorder
    {
        private const int PPlank = 0, PLong = 1, PLog = 2, PRamp = 3, PBarrel = 4, PTyre = 5, PSpring = 6, PTarp = 7;

        private static float GroundAt(float x, float z, float from)
        {
            return Physics.Raycast(new Vector3(x, from + 40f, z), Vector3.down, out RaycastHit h, 120f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : from;
        }

        // Highest ground within 1.6 m of the spot: flat test poses sit on the highest bump (as the lift does in play) so a slope does not bury a corner and turn the ghost red.
        private static float GroundMax(Vector3 b, Vector3 f, Vector3 r)
        {
            float g = GroundAt(b.x, b.z, b.y);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f, d = 1.6f;
                Vector3 p = b + (f * Mathf.Cos(a) + r * Mathf.Sin(a)) * d;
                g = Mathf.Max(g, GroundAt(p.x, p.z, b.y));
            }

            return g;
        }

        private System.Collections.IEnumerator PlacePiece(int piece, Vector3 pos, float yaw, float length = 0f, float settle = 0.5f)
        {
            BuildInput.DebugPiece = piece;
            BuildInput.DebugFreeLength = length;
            BuildInput.DebugFreePosition = pos;
            BuildInput.DebugFreeEuler = new Vector3(0f, yaw, 0f);
            BuildInput.DebugFreePoseSet = true;
            yield return new WaitForSecondsRealtime(0.35f);
            BuildInput.DebugPlaceNow = true;
            yield return new WaitForSecondsRealtime(settle);
        }

        private System.Collections.IEnumerator BuildStill(string name, Camera cam)
        {
            Time.timeScale = 1f;
            BuildInput.DebugActive = true;
            BuildInput.DebugFreeSnap = false;
            BuildBridge.DevIgnoreRange = true;
            BuildBridge.Have = _ => 99;
            yield return new WaitForSecondsRealtime(0.7f);
            Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            float dist = 7f;
            var dm = System.Text.RegularExpressions.Regex.Match(name, "_d(\\d+)");
            if (dm.Success) dist = int.Parse(dm.Groups[1].Value) * 0.5f; // _d7 = 3.5 m: close, fixed-camera A/B stills
            Vector3 b = cam.transform.position + f * dist;
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float g = GroundMax(b, f, r);
            bool water = name.Contains("raft");
            if (water) g = AmazonLayout.WaterY;

            if (name.Contains("rope"))
            {
                // Two-click zipline: first anchor 5 m up on the left, second low on the right (hotbar slot 9 = zipline, 10 = tow line).
                BuildInput.DebugPiece = name.Contains("tow") ? 9 : 8;
                Vector3 hi = new Vector3(b.x - r.x * 3.4f, g + 2.9f, b.z - r.z * 3.4f), lo = new Vector3(b.x + r.x * 4.4f + f.x * 1f, g + 0.7f, b.z + r.z * 4.4f + f.z * 1f);
                BuildInput.DebugRopeSet = true;
                BuildInput.DebugRopeEnd = hi;
                yield return new WaitForSecondsRealtime(0.5f);
                BuildInput.DebugPlaceNow = true;
                yield return new WaitForSecondsRealtime(0.4f);
                BuildInput.DebugRopeEnd = lo;
                yield return new WaitForSecondsRealtime(0.8f);
                if (name.Contains("done"))
                {
                    BuildInput.DebugPlaceNow = true;
                    yield return new WaitForSecondsRealtime(0.6f);
                    BuildInput.DebugRopeSet = false;
                    BuildInput.DebugActive = false;
                    yield return new WaitForSecondsRealtime(1.2f);
                }
            }
            else if (name.Contains("show_"))
            {
                // one piece set down on flat ground (the host spawns the real body): bld_show_<plank|long|log|ramp|barrel|tyre|spring|tarp>_dN
                string[] names = { "plank", "long", "log", "ramp", "barrel", "tyre", "spring", "tarp" };
                int piece = 0;
                for (int i = 0; i < names.Length; i++) if (name.Contains("show_" + names[i])) piece = i;
                float lift = piece == PRamp ? 0.44f : piece == PBarrel ? 0.5f : piece == PSpring ? 0.205f : piece == PTyre ? 0.17f : piece == PLog ? 0.2f : 0.1f;
                float rot = piece == PBarrel || piece == PTyre ? yaw + 35f : yaw + 90f; // a log lies across the track (axis = local z): it cannot roll away down the slope
                if (piece == PTarp) { BuildInput.DebugPiece = PTarp; }
                yield return PlacePiece(piece, new Vector3(b.x, g + lift, b.z), rot, 0f, piece == PLog || piece == PTarp ? 0.7f : 1.6f);
                BuildInput.DebugFreePoseSet = false;
                BuildInput.DebugActive = false; // no ghost in the way: this still shows the placed piece only
                yield return new WaitForSecondsRealtime(piece == PLog ? 0.2f : 0.8f);
            }
            else if (name.Contains("ghost_ok"))
            {
                BuildInput.DebugPiece = PPlank; BuildInput.DebugFreePosition = new Vector3(b.x, g + 0.045f, b.z); BuildInput.DebugFreeEuler = new Vector3(0f, yaw, 0f); BuildInput.DebugFreePoseSet = true;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            else if (name.Contains("ghost_bad"))
            {
                BuildInput.DebugPiece = PRamp; BuildInput.DebugFreePosition = new Vector3(b.x, g - 0.1f, b.z); BuildInput.DebugFreeEuler = new Vector3(0f, yaw, 0f); BuildInput.DebugFreePoseSet = true;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            else if (name.Contains("bus") || name.Contains("drive"))
            {
                var car = FragileCargo.Networking.DevRig.Car;
                if (car != null)
                {
                    Transform ct = car.Body.transform;
                    Vector3 cf = ct.forward; cf.y = 0f; cf.Normalize();
                    float cyaw = Mathf.Atan2(cf.x, cf.z) * Mathf.Rad2Deg;
                    if (name.Contains("bus"))
                    {
                        // plank dropped onto the bus roof: must show red with "the bus is in the way" and be refused by the host
                        BuildInput.DebugPiece = PPlank; BuildInput.DebugFreePosition = ct.position + Vector3.up * 1.2f; BuildInput.DebugFreeEuler = new Vector3(0f, cyaw, 0f); BuildInput.DebugFreePoseSet = true;
                        yield return new WaitForSecondsRealtime(0.5f);
                        BuildInput.DebugPlaceNow = true;
                        yield return new WaitForSecondsRealtime(0.4f);
                        Debug.Log("[BUILDUX] overlap place refused; (see [BUILD] server lines)");
                    }
                    else
                    {
                        Vector3 rp = ct.position + cf * 9f; float rg = GroundMax(rp, cf, Vector3.Cross(Vector3.up, cf));
                        yield return PlacePiece(PRamp, new Vector3(rp.x, rg + 0.2f, rp.z), cyaw, 0f, 1.5f);
                        BuildInput.DebugFreePoseSet = false;
                        Rigidbody rb = car.Body; float y0 = rb.position.y, maxY = y0, maxPitch = 0f, t0 = Time.realtimeSinceStartup;
                        while (Time.realtimeSinceStartup - t0 < 4f)
                        {
                            rb.linearVelocity = new Vector3(cf.x * 9f, rb.linearVelocity.y, cf.z * 9f);
                            maxY = Mathf.Max(maxY, rb.position.y);
                            maxPitch = Mathf.Max(maxPitch, Vector3.Angle(rb.transform.up, Vector3.up));
                            yield return null;
                        }
                        Debug.Log(string.Format("[BUILDUX] drive over ramp: y0={0:F2} maxY={1:F2} rise={2:F2} maxTilt={3:F1} deg", y0, maxY, maxY - y0, maxPitch));
                    }
                }
            }
            else if (name.Contains("snap"))
            {
                yield return PlacePiece(PLong, new Vector3(b.x - f.x * 2f, g + 0.056f, b.z - f.z * 2f), yaw, 0f, 0.8f);
                // the ghost is held 0.5 m short of the plank's far end and 12 degrees off: it jumps flush against it and lines up
                Vector3 end = new Vector3(b.x - f.x * 2f, g + 0.056f, b.z - f.z * 2f) + f * 4f;
                BuildInput.DebugFreeSnap = true;
                BuildInput.DebugPiece = PPlank; BuildInput.DebugFreePosition = end + f * (1.5f + 0.45f) + r * 0.1f; BuildInput.DebugFreeEuler = new Vector3(0f, yaw + 12f, 0f); BuildInput.DebugFreePoseSet = true;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            else if (name.Contains("seesaw"))
            {
                yield return PlacePiece(PBarrel, new Vector3(b.x, g + 0.46f, b.z), 0f, 0f, 0.9f);
                yield return PlacePiece(PPlank, new Vector3(b.x, g + 0.9f + 0.09f, b.z), yaw + 90f, 0f, 1.6f);
                yield return PlacePiece(PBarrel, b + r * -1.2f + Vector3.up * (g - b.y + 2.2f), 0f, 0f, 0.0f);
                BuildInput.DebugFreePoseSet = false;
                yield return new WaitForSecondsRealtime(1.1f);
            }
            else if (name.Contains("spring"))
            {
                yield return PlacePiece(PSpring, new Vector3(b.x, g + 0.205f, b.z), yaw, 0f, 1.2f);
                yield return PlacePiece(PBarrel, new Vector3(b.x, g + 1.6f, b.z), 0f, 0f, 0.0f);
                BuildInput.DebugFreePoseSet = false;
                yield return new WaitForSecondsRealtime(float.Parse(Arg("-springwait", "1.0"), System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (name.Contains("tyres"))
            {
                for (int i = 0; i < 3; i++) yield return PlacePiece(PTyre, new Vector3(b.x, g + 0.16f + i * 0.31f, b.z), yaw, 0f, 0.5f);
                yield return PlacePiece(PBarrel, new Vector3(b.x + 0.15f, g + 2.4f, b.z), 0f, 0f, 0.0f);
                BuildInput.DebugFreePoseSet = false;
                yield return new WaitForSecondsRealtime(0.85f);
            }
            else if (name.Contains("raft"))
            {
                for (int i = -1; i <= 1; i++) yield return PlacePiece(PLog, new Vector3(b.x + r.x * i * 0.75f, g + 0.7f, b.z + r.z * i * 0.75f), yaw, 0f, 0.7f);
                yield return new WaitForSecondsRealtime(1.5f);
                for (int i = -1; i <= 1; i += 2) yield return PlacePiece(PPlank, new Vector3(b.x + f.x * i * 1.2f, g + 1.2f, b.z + f.z * i * 1.2f), yaw + 90f, 3.0f, 0.5f);
                yield return PlacePiece(PBarrel, new Vector3(b.x, g + 2.4f, b.z), 0f, 0f, 0.0f);
                BuildInput.DebugFreePoseSet = false;
                yield return new WaitForSecondsRealtime(3.5f);
            }
            else if (name.Contains("ramp"))
            {
                yield return PlacePiece(PRamp, new Vector3(b.x, g + 0.44f, b.z), yaw, 0f, 0.8f);
                yield return PlacePiece(PSpring, new Vector3(b.x + f.x * 2.3f, g + 0.205f + 0.85f, b.z + f.z * 2.3f), yaw, 0f, 0.6f);
                BuildInput.DebugFreePoseSet = false;
                yield return new WaitForSecondsRealtime(0.8f);
            }

            var tt = FindFirstObjectByType<FragileCargo.UI.HudToasts>();
            if (tt != null) tt.Dismiss();
            for (int i = 0; i < 3; i++) yield return null;
            Capture(name);
            BuildInput.DebugFreePoseSet = false;
            BuildInput.DebugRopeSet = false;
            BuildInput.DebugFreeSnap = false;
            BuildInput.DebugActive = false;
            BuildInput.DebugPiece = -1;
        }
    }
}
