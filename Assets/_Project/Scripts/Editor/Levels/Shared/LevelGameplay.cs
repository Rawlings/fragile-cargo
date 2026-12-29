using System.Collections.Generic;
using FishNet.Managing;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// The ONE gameplay wiring every level goes through (Amazon, Desert, the next one): pickup referee + the ten physical packages in piles at <see cref="ILevel.Checkpoints"/>,
    /// the checkpoint tracker, the package HUD and the autodrive bot route. Reads <see cref="ILevel"/> only. Runs after the BoardingRoute and DeliveryZone exist.
    /// </summary>
    public static class LevelGameplay
    {
        private const float RouteSpacing = 60f;
        private const float CampHoldSeconds = 3.5f;   // PickupTuning.DwellSeconds with slack: the bot's slow dwell inside the pickup radius loads the camp's packages

        public static void Build(Transform root, ILevel level, FragileCargo.Game.BoardingRoute route, FragileCargo.CargoSystem.DeliveryZone zone)
        {
            NetworkManager nm = Object.FindFirstObjectByType<NetworkManager>();
            if (nm != null)
            {
                // Runtime pieces live next to the NetworkManager (the other run components are there too): host package referee (spawns the physical packages), HUD.
                var pickup = nm.gameObject.AddComponent<PickupManager>();
                SceneKit.SetRef(pickup, "_networkManager", nm);
                pickup.SetPackagePrefab(LevelPackages.Build(root)); // ten physical boxes, spawned by the host in piles at the camps
                EditorUtility.SetDirty(pickup);
                nm.gameObject.AddComponent<FragileCargo.UI.PackageHud>();
                var checkpoints = nm.gameObject.AddComponent<CheckpointTracker>();
                SceneKit.SetRef(checkpoints, "_networkManager", nm);
            }
            else Debug.LogWarning("[LevelGameplay] no NetworkManager in the scene: pickups are not wired");

            if (route != null)
            {
                if (level is AmazonLevel) FragileCargo.Game.AmazonBotRoute.Build(route); // Amazon refines its hand-built river-ride route (bridge stops, weaves)
                EditorUtility.SetDirty(route);
            }
        }

        /// <summary>Generic autodrive route over any level's track: a waypoint every ~60 m, a hold at each camp so the pickup fires, ending on the delivery pad.</summary>
        public static FragileCargo.Game.BoardingRoute BuildTrackRoute(ILevel level)
        {
            var route = new GameObject("BoardingRoute").AddComponent<FragileCargo.Game.BoardingRoute>();
            var pts = new List<Vector3>();
            var holds = new List<float>();
            var camps = new List<float>();
            foreach (Vector3 c in level.Checkpoints)
            {
                level.NearestTrack(new Vector2(c.x, c.z), 60f, out _, out int idx);
                camps.Add(level.TrackArc[idx]);
            }

            float next = RouteSpacing;
            int ci = 0;
            for (int i = 1; i < level.Track.Length; i++)
            {
                float arc = level.TrackArc[i];
                bool camp = ci < camps.Count && arc >= camps[ci];
                if (!camp && arc < next) continue;
                if (camp) { ci++; next = arc + RouteSpacing; }
                else next += RouteSpacing;
                Vector2 t = level.Track[i];
                pts.Add(new Vector3(t.x, level.HeightAt(t.x, t.y), t.y));
                holds.Add(camp ? CampHoldSeconds : 0f);
            }

            pts.Add(level.DeliveryZone);
            holds.Add(0f);
            route.HoldSeconds = holds.ToArray();
            route.CruiseSpeed = 9f;
            route.Waypoints = new Transform[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                var wp = new GameObject("Waypoint" + i).transform;
                wp.SetParent(route.transform, false);
                wp.position = pts[i];
                route.Waypoints[i] = wp;
            }

            EditorUtility.SetDirty(route);
            return route;
        }
    }
}
