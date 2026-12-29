using System.Collections.Generic;
using FragileCargo.VehiclePhysics;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    public sealed partial class ScreenshotRecorder
    {
        // -turnshot (with -host -autodrive): the player's own chase camera while the rig takes the sharpest early bend of the track.
        // Writes turn_N.png and logs where the car sits in the frame (viewport y, 0 = bottom).
        private System.Collections.IEnumerator TurnShotRoutine()
        {
            yield return new WaitForSecondsRealtime(5f);
            for (int i = 0; i < 300 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[TURNSHOT] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            for (float w = Time.realtimeSinceStartup; !DevRig.LocalSeated && Time.realtimeSinceStartup - w < 15f;) yield return null;

            float bend = 40f, most = 0f;
            for (float a = 40f; a < 1400f; a += 4f)
            {
                Vector2 p0 = TrackAtArc(a, out _), p1 = TrackAtArc(a + 12f, out _), p2 = TrackAtArc(a + 24f, out _);
                float turn = Vector2.Angle(p1 - p0, p2 - p1);
                if (turn > most) { most = turn; bend = a; }
            }

            Debug.Log("[TURNSHOT] bend at arc " + bend + " turn " + most.ToString("F0") + " deg");
            DevRig.WarpToArc(bend - 20f);
            yield return new WaitForSecondsRealtime(2.5f);
            var route = new List<Vector3>();
            for (float a = bend - 8f; a <= bend + 80f; a += 6f)
            {
                Vector2 q = TrackAtArc(a, out float ey);
                route.Add(new Vector3(q.x, ey, q.y));
            }

            PlayerVehicleInput.ScriptedRoute = route.ToArray();
            PlayerVehicleInput.ScriptedCruise = 8f;
            for (int k = 0; k < 8; k++)
            {
                yield return new WaitForSecondsRealtime(0.8f);
                Camera cam = Camera.main;
                if (cam == null) continue;
                Vector3 vp = cam.WorldToViewportPoint(car.transform.position + Vector3.up * 1.2f);
                Debug.Log("[TURNSHOT] " + k + " carViewport=(" + vp.x.ToString("F2") + "," + vp.y.ToString("F2") + ") speed=" + car.Body.linearVelocity.magnitude.ToString("F1"));
                Capture("turn_" + k);
            }

            // then a hard steering turn: back to the bend, aim a point well off to the right of the nose
            DevRig.WarpToArc(bend - 20f);
            yield return new WaitForSecondsRealtime(2.5f);
            Transform ct = car.transform;
            PlayerVehicleInput.ScriptedRoute = new[] { ct.position + ct.forward * 14f + ct.right * 14f };
            PlayerVehicleInput.ScriptedCruise = 7f;
            for (int k = 0; k < 4; k++)
            {
                yield return new WaitForSecondsRealtime(0.7f);
                Camera cam = Camera.main;
                if (cam == null) continue;
                Vector3 vp = cam.WorldToViewportPoint(car.transform.position + Vector3.up * 1.2f);
                Debug.Log("[TURNSHOT] hard " + k + " carViewport=(" + vp.x.ToString("F2") + "," + vp.y.ToString("F2") + ") yaw=" + car.transform.eulerAngles.y.ToString("F0") + " speed=" + car.Body.linearVelocity.magnitude.ToString("F1"));
                Capture("turn_hard_" + k);
            }

            Application.Quit();
        }
    }
}
