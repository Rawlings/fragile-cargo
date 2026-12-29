using FragileCargo.Core.Events;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    public sealed partial class ScreenshotRecorder
    {
        // -cargoseq (with -host -autocarry): HUD proof of the cargo value. Stills: start ($0, empty trailer), the pickup moments (+$100 mid-animation), after one hard crash (small red -$N). ~40 s.
        private System.Collections.IEnumerator CargoSeqRoutine()
        {
            for (int i = 0; i < 1500 && (FindFirstObjectByType<PlayerCameraRig>() == null || FindFirstObjectByType<FragileCargo.CargoSystem.Crate>() == null); i++) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("cs0_start");
            int value = -1, change = 0;
            System.Action<CargoIntegrity> on = v => { value = v.Value; change = v.Change; Debug.Log("[CARGOSEQ] value=$" + v.Value + " change=" + v.Change); };
            CargoEvents.LocalCrateIntegrity.Subscribe(on);
            for (int i = 0; i < 3000 && !(value >= 100 && change > 0); i++) yield return null;
            Debug.Log("[CARGOSEQ] pickup seen value=$" + value);
            for (int k = 0; k < 4; k++) { yield return new WaitForSecondsRealtime(k == 0 ? 0.12f : 0.18f); Capture("cs1_pickup_" + k); }
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("cs2_settled");
            int before = value;
            var crate = FindFirstObjectByType<FragileCargo.CargoSystem.Crate>();
            if (crate != null) crate.ApplyImpact(560f);
            yield return new WaitForSecondsRealtime(0.15f);
            Capture("cs3_crash_0");
            yield return new WaitForSecondsRealtime(0.25f);
            Capture("cs3_crash_1");
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("cs4_after");
            Debug.Log("[CARGOSEQ] RESULT before=$" + before + " after=$" + value + " (lost $" + (before - value) + ")");
            CargoEvents.LocalCrateIntegrity.Unsubscribe(on);
            Application.Quit();
        }

        // -pkgshots (with -host -pkgshots): the empty trailer at the start, then six loaded packages, each from the chase view and a close 3/4 view of the deck.
        private System.Collections.IEnumerator PkgShotsRoutine()
        {
            for (int i = 0; i < 1500 && (FindFirstObjectByType<PlayerCameraRig>() == null || !PickupManager.TryGetDeckAndPlayer(out _, out _)); i++) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            Capture("pk0_empty_chase");
            ThreeQuarter("pk0_empty_close");
            PickupManager pm = null;
            for (int i = 0; i < 1500 && (pm = PickupManager.Instance) != null && pm.Count < 6; i++) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            Capture("pk1_loaded_chase");
            ThreeQuarter("pk1_loaded_close");
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log("[PKGSHOTS] loaded=" + (pm != null ? pm.Count : -1));
            Application.Quit();
        }

        private void ThreeQuarter(string name)
        {
            Camera cam = Camera.main;
            if (cam == null || !PickupManager.TryGetDeckAndPlayer(out Vector3 deck, out _)) return;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            cam.transform.position = deck + cam.transform.right * 3.2f + Vector3.up * 3.4f - fwd * 3.6f;
            cam.transform.rotation = Quaternion.LookRotation(deck + Vector3.up * 0.3f - cam.transform.position);
            Capture(name);
        }
    }
}
