using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    // -first2 menu|drive|village : real-camera stills of a new player's first two minutes (player camera and HUD left alone).
    //   menu    (no other flags needed; add -introseq): title -> lobby -> spawn sweep -> standing still at camp -> walk up to the bus.
    //   drive   (-host -autoseat 0): walk to the seat, sit, drive off along the track.
    //   load    (-host -dev): real key presses carry the starter and then a Village package onto the trailer (ScreenshotRecorder.LoadProof.cs).
    //   village (-host -dev -autoseat 0 -autoexit 4, FC_PACKAGE_TEST=autocarry): warp to the Village, get out, pick up and load.
    public sealed partial class ScreenshotRecorder
    {
        private System.Collections.IEnumerator FirstTwoRoutine(string mode)
        {
            if (mode == "load")
            {
                yield return LoadProofRoutine();
            }
            else if (mode == "menu")
            {
                yield return new WaitForSecondsRealtime(3f);
                Capture("a01_title");
                FragileCargo.Core.UI.HudEvents.MenuInput.Raise(FragileCargo.Core.UI.MenuNav.Confirm);
                yield return new WaitForSecondsRealtime(2.5f);
                Capture("a02_lobby");
                FragileCargo.Core.UI.HudEvents.MenuInput.Raise(FragileCargo.Core.UI.MenuNav.Confirm);
                float t0 = Time.realtimeSinceStartup;
                foreach (float at in new[] { 0.6f, 1.8f, 3.2f, 5f, 7.5f, 11f })
                {
                    while (Time.realtimeSinceStartup - t0 < at) yield return null;
                    Capture("a03_spawn_" + Mathf.RoundToInt(at * 10f).ToString("D3"));
                }

                if (DevRig.Car != null && PlayerBridge.Local != null)
                {
                    Vector3 pkg = FragileCargo.Core.Level.PilePlacement.StarterPosition();
                    Vector3 away = pkg - DevRig.Car.transform.position; away.y = 0f;
                    Vector3 stand = pkg + away.normalized * 1.4f; stand.y = PlayerBridge.Local.Root.position.y;
                    DevRig.TeleportPlayer(stand);
                    var look = FindFirstObjectByType<PlayerCameraRig>();
                    if (look != null) look.DebugLook(Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg, 18f);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Capture("a035_at_package");
                    Debug.Log("[FIRST2] stood at " + stand + " now " + PlayerBridge.Local.Root.position + " starter " + pkg);
                    Transform car = DevRig.Car.transform;
                    Vector3 from = PlayerBridge.Local.Root.position;
                    Vector3 door = car.TransformPoint(new Vector3(2.4f, 0f, 1.2f));
                    var rig = FindFirstObjectByType<PlayerCameraRig>();
                    foreach (float k in new[] { 0.55f, 1f })
                    {
                        Vector3 p = Vector3.Lerp(from, new Vector3(door.x, from.y, door.z), k);
                        DevRig.TeleportPlayer(p);
                        Vector3 to = car.position - p;
                        if (rig != null) rig.DebugLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 10f);
                        yield return new WaitForSecondsRealtime(1.2f);
                        Capture("a04_near_bus_" + Mathf.RoundToInt(k * 100f));
                    }
                }
            }
            else if (mode == "drive")
            {
                for (int i = 0; i < 1500 && DevRig.Car == null; i++) yield return null;
                for (float t = 0; t < 14f && !DevRig.LocalSeated; t += 1f) { yield return new WaitForSecondsRealtime(1f); Capture("b01_walk_" + Mathf.RoundToInt(t).ToString("D2")); }
                yield return new WaitForSecondsRealtime(1.5f);
                Capture("b02_seated");
                var route = new System.Collections.Generic.List<Vector3>();
                for (float s = 8f; s < 220f; s += 6f) route.Add(AmazonBotRoute.BotLinePoint(s));
                PlayerVehicleInput.ScriptedCruise = 7f;
                PlayerVehicleInput.ScriptedRoute = route.ToArray();
                for (int i = 0; i < 8; i++) { yield return new WaitForSecondsRealtime(2.5f); Capture("b03_drive_" + i); Debug.Log("[FIRST2] drive " + i + " hints=" + FragileCargo.Core.UI.ContextHints.Count + " driving=" + PlayerBridge.LocalDriving + " driver=" + PlayerBridge.LocalIsDriver + " menu=" + FragileCargo.Core.UI.MenuState.Any); }
            }
            else
            {
                for (int i = 0; i < 1500 && !DevRig.LocalSeated; i++) yield return new WaitForSecondsRealtime(0.01f);
                float arc = FragileCargo.Core.Level.CheckpointRules.At(4).Arc;
                for (int c = 0; c < FragileCargo.Core.Level.CheckpointRules.Count && c < FragileCargo.Core.Level.LevelContext.Current.CheckpointNames.Length; c++)
                    if (FragileCargo.Core.Level.LevelContext.Current.CheckpointNames[c] == "Village") arc = FragileCargo.Core.Level.CheckpointRules.At(c).Arc;
                DevRig.WarpToArc(arc - 6f);
                yield return new WaitForSecondsRealtime(1.2f);
                Capture("c01_arrive");
                for (int i = 0; i < 18; i++) { yield return new WaitForSecondsRealtime(1f); Capture("c02_village_" + i.ToString("D2")); }
            }

            PlayerVehicleInput.ScriptedRoute = default;
            WaitEncodes();
            Application.Quit();
        }
    }
}
