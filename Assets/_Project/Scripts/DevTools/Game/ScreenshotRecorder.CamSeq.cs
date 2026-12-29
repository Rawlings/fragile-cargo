using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    public sealed partial class ScreenshotRecorder
    {
        // -camseq: walking inside the bus: teleport the player into the cabin and look around (stills cam*_).
        private System.Collections.IEnumerator CamSeqRoutine()
        {
            for (int i = 0; i < 1500 && (FindFirstObjectByType<PlayerCameraRig>() == null || PlayerBridge.Local == null || PlayerBridge.Local.CarGraphics == null); i++) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            var toasts = FindFirstObjectByType<FragileCargo.UI.HudToasts>();
            if (toasts != null) toasts.Dismiss();
            yield return new WaitForSecondsRealtime(1f);
            Capture("cam00_hud_start");
            var rig = FindFirstObjectByType<PlayerCameraRig>();
            Transform car = PlayerBridge.Local.CarGraphics;
            float g = FragileCargo.VehiclePhysics.Greybox.GreyboxVehicleBuilder.BusGround;
            DevRig.TeleportPlayer(car.TransformPoint(new Vector3(0f, 0.8f - g, -0.6f)));
            float[] yaws = { 0f, 90f, 180f, 270f, 45f };
            float[] pitches = { 10f, 25f, 10f, -20f, 40f };
            for (int k = 0; k < yaws.Length; k++)
            {
                rig.DebugLook(car.eulerAngles.y + yaws[k], pitches[k]);
                yield return new WaitForSecondsRealtime(1.2f);
                rig.DebugLook(car.eulerAngles.y + yaws[k], pitches[k]);
                yield return new WaitForSecondsRealtime(0.3f);
                Capture("cam" + (k + 1).ToString("00") + "_inside");
            }
            DevRig.TeleportPlayer(car.TransformPoint(new Vector3(-0.5f, 0.8f - g, 1.0f)));
            rig.DebugLook(car.eulerAngles.y + 90f, 5f);
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("cam06_near_wall");
            DevRig.TeleportPlayer(car.TransformPoint(new Vector3(4f, 0.2f - g, 0f)));
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("cam07_outside_hud");
        }
    }
}
