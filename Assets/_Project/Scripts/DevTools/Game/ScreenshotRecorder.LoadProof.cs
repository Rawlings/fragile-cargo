using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FragileCargo.Game
{
    // -first2 load (with -host -dev): proof that a real player can get a package onto the trailer. W / E / Space are queued as keyboard events, so the normal
    // input -> reach -> carry -> load path runs. The starter needs no warp at all; for the Village the rig and the walker are warped there, then walk on keys.
    public sealed partial class ScreenshotRecorder
    {
        private Keyboard _proofKeys;

        private void Keys(params Key[] down) => InputSystem.QueueStateEvent(_proofKeys, new KeyboardState(down));

        private System.Collections.IEnumerator Tap(Key key)
        {
            Keys(key);
            yield return new WaitForSecondsRealtime(0.15f);
            Keys();
            yield return new WaitForSecondsRealtime(0.8f);
        }

        /// <summary>Holds W toward <paramref name="target"/> (camera yaw steers) until within <paramref name="reach"/> m on the ground; hops and side-steps when stuck.</summary>
        private System.Collections.IEnumerator WalkTo(System.Func<Vector3> target, float reach)
        {
            var rig = FindFirstObjectByType<PlayerCameraRig>();
            float end = Time.realtimeSinceStartup + 25f, checkAt = Time.realtimeSinceStartup + 1f, side = 1f;
            Vector3 last = PlayerBridge.Local.Root.position;
            while (Time.realtimeSinceStartup < end)
            {
                Vector3 to = target() - PlayerBridge.Local.Root.position; to.y = 0f;
                if (to.magnitude <= reach) break;
                if (rig != null) rig.DebugLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 18f);
                Keys(Key.W);
                if (Time.realtimeSinceStartup >= checkAt)
                {
                    if ((PlayerBridge.Local.Root.position - last).magnitude < 0.4f)
                    {
                        Keys(Key.W, side > 0f ? Key.D : Key.A, Key.Space);
                        side = -side;
                        yield return new WaitForSecondsRealtime(0.9f);
                    }

                    last = PlayerBridge.Local.Root.position;
                    checkAt = Time.realtimeSinceStartup + 1f;
                }

                yield return null;
            }

            Keys();
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private System.Collections.IEnumerator CarryOne(string tag, int index)
        {
            yield return WalkTo(() => PackageProbe.Position(index), 1.3f);
            Capture(tag + "1_at_package");
            yield return Tap(Key.E);
            bool picked = PackageProbe.Carried(index);
            Capture(tag + "2_carrying");
            yield return WalkTo(PackageProbe.DeckPosition, 2.6f);
            Capture(tag + "3_at_trailer");
            yield return Tap(Key.E);
            yield return new WaitForSecondsRealtime(1.5f);
            Capture(tag + "4_loaded");
            Debug.Log("[LOADPROOF] " + tag + " package " + index + " pickedUp=" + picked + " loadedOnTrailer=" + PackageProbe.OnDeck(index)
                + " player " + PlayerBridge.Local.Root.position.ToString("F1") + " box " + PackageProbe.Position(index).ToString("F1"));
        }

        private System.Collections.IEnumerator LoadProofRoutine()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _proofKeys = InputSystem.AddDevice<Keyboard>();
            for (int i = 0; i < 600 && (PlayerBridge.Local == null || !PackageProbe.Ready); i++) yield return null;
            yield return new WaitForSecondsRealtime(4f);
            yield return CarryOne("starter_", PilePlacement.StarterPackage);

            string[] names = LevelContext.Current.CheckpointNames;
            int village = System.Array.IndexOf(names, "Village");
            ILevel level = LevelContext.Current;
            Vector3 camp = level.Checkpoints[village];
            level.NearestTrack(new Vector2(camp.x, camp.z), 60f, out _, out int at);
            Vector2 along = level.Track[at + 1] - level.Track[at - 1];
            DevRig.WarpToPosition(new Vector3(camp.x, level.TrackElev[at] + 1.5f, camp.z), Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg);
            yield return new WaitForSecondsRealtime(2.5f);
            Vector3 beside = DevRig.Car.transform.TransformPoint(new Vector3(-4f, 0f, -2f));
            if (Physics.Raycast(beside + Vector3.up * 4f, Vector3.down, out RaycastHit ground, 12f, ~0, QueryTriggerInteraction.Ignore)) beside = ground.point + Vector3.up * 0.1f;
            DevRig.TeleportPlayer(beside);
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("[LOADPROOF] village camp " + camp.ToString("F1") + " car " + DevRig.Car.transform.position.ToString("F1") + " player " + PlayerBridge.Local.Root.position.ToString("F1"));
            yield return CarryOne("village_", PackageProbe.Nearest(village, beside));
            WaitEncodes();
            Application.Quit();
        }
    }
}
