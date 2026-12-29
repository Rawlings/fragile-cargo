using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FragileCargo.Game
{
    // -winchproof (with -host -dev -shots DIR): proof in the real player that the winch takes the rig up the winch hill and that unstick there does not drop it into
    // the hill. T / W / Backspace are queued as keyboard events, so the normal input -> host path runs. Only the winch fitting and the start position are dev warps.
    public sealed partial class ScreenshotRecorder
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartWinchProof()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-winchproof") < 0) return;
            var recorder = FindFirstObjectByType<ScreenshotRecorder>();
            if (recorder != null) recorder.StartCoroutine(recorder.WinchProofRoutine());
        }

        private static float ArcOfCar() => RecoveryRules.TryArcOf(DevRig.Car.transform.position, out float arc) ? arc : -1f;

        private void LogRig(string tag)
        {
            Transform t = DevRig.Car.transform;
            Debug.Log("[WINCHPROOF] " + tag + " arc=" + ArcOfCar().ToString("F1") + " pos=" + t.position.ToString("F1") + " up=" + t.up.y.ToString("F2")
                + " speed=" + DevRig.Car.Body.linearVelocity.magnitude.ToString("F1") + " winch=" + DevRig.WinchActive + " anchor=" + DevRig.WinchAnchor.ToString("F1"));
        }

        private System.Collections.IEnumerator WinchProofRoutine()
        {
            _interval = 1e9f;
            _next = float.MaxValue;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _proofKeys = InputSystem.AddDevice<Keyboard>();
            for (int i = 0; i < 900 && (PlayerBridge.Local == null || DevRig.Car == null); i++) yield return null;
            yield return new WaitForSecondsRealtime(4f);
            Keys(Key.Backspace); // on foot, held: unstick puts the player in the free driver seat
            yield return new WaitForSecondsRealtime(3f);
            Keys();
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("[WINCHPROOF] seated=" + DevRig.LocalSeated);

            // the barricade approach as a driver sees it (stacks, wall, prompt)
            DevRig.WarpToArc(280f);
            yield return new WaitForSecondsRealtime(3f);
            Capture("bar_1_approach");
            DevRig.WarpToArc(302f);
            yield return new WaitForSecondsRealtime(3f);
            Capture("bar_2_near");

            DevRig.InstallWinch();
            DevRig.WarpToArc(1023f);
            yield return new WaitForSecondsRealtime(4f);
            LogRig("foot");
            Capture("winch_0_foot");
            Keys(Key.T);
            float start = Time.realtimeSinceStartup;
            bool hooked = false;
            for (int n = 0; Time.realtimeSinceStartup - start < 12f; n++)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                LogRig("reel t=" + (Time.realtimeSinceStartup - start).ToString("F1"));
                if (n == 1 || n == 4 || n == 8) Capture("winch_1_reel" + n);
                if (hooked && !DevRig.WinchActive) break;
                hooked |= DevRig.WinchActive;
            }

            Keys();
            Capture("winch_2_top");
            // drive off the top on the keys, steering for the road ahead (the reel leaves the nose pointing at the anchor tree)
            float logAt = 0f;
            for (float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 9f && ArcOfCar() < 1092f;)
            {
                CheckpointPose ahead = CheckpointRules.PoseAtArc(Mathf.Max(ArcOfCar(), 1040f) + 12f, false);
                float side = DevRig.Car.transform.InverseTransformPoint(ahead.Position).x;
                if (side > 1f) Keys(Key.W, Key.D); else if (side < -1f) Keys(Key.W, Key.A); else Keys(Key.W);
                if (Time.realtimeSinceStartup >= logAt) { logAt = Time.realtimeSinceStartup + 1f; LogRig("drive"); }
                yield return null;
            }

            LogRig("driving off the top");
            Keys();
            yield return new WaitForSecondsRealtime(1f);
            Capture("winch_3_over");

            Keys(Key.Backspace); // hold: unstick
            yield return new WaitForSecondsRealtime(3f);
            Keys();
            yield return new WaitForSecondsRealtime(2.5f);
            LogRig("after unstick");
            Capture("winch_4_after_unstick");
            WaitEncodes();
            Application.Quit();
        }
    }
}
