using FragileCargo.Core.Level;
using FragileCargo.FieldBuilding;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>Dev / screenshot-tour hooks onto the first rig, FishNet-free so the Game layer can call them (host only for the warp).</summary>
    public static class DevRig
    {
        /// <summary>The first rig's car; null before it spawns.</summary>
        public static RaycastVehicle Car => NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null ? NetworkedVehicle.All[0].Vehicle : null;

        /// <summary>The first rig's winch is reeling (replicated, so true for every player).</summary>
        public static bool WinchActive => NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null && NetworkedVehicle.All[0].WinchActive;

        /// <summary>Harness (host only): fits the front winch, as picking up the roadside one does.</summary>
        public static void InstallWinch() { if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null) NetworkedVehicle.All[0].ServerInstallMount(FragileCargo.Core.Mounts.MountId.Winch); }

        /// <summary>Harness (host only): presses the winch key (hooks the best tree in front, in range); false when none.</summary>
        public static bool StartWinch() => NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null && NetworkedVehicle.All[0].DevStartWinch();

        /// <summary>Harness: the hook the winch cable is on (zero when idle).</summary>
        public static Vector3 WinchAnchor => WinchActive ? NetworkedVehicle.All[0].GetComponent<FragileCargo.Core.Mounts.VehicleMounts>().WinchAnchor : Vector3.zero;

        /// <summary>Harness: the local player sits in the car (warping before that leaves the walker behind).</summary>
        public static bool LocalSeated => NetworkedPlayer.Local != null && NetworkedPlayer.Local.InSeat;

        /// <summary>Puts the first rig on the track <paramref name="arc"/> metres from the start (host only).</summary>
        public static void WarpToArc(float arc)
        {
            if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null && NetworkedVehicle.All[0].IsServerStarted)
                NetworkedVehicle.All[0].ServerDebugWarpTo(CheckpointRules.PoseAtArc(arc, false));
        }

        /// <summary>Harness (host only): puts the first rig at a world position facing yaw degrees (desert drives).</summary>
        public static void WarpToPosition(Vector3 position, float yaw)
        {
            if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null && NetworkedVehicle.All[0].IsServerStarted) NetworkedVehicle.All[0].DevWarpTo(position, yaw);
        }

        /// <summary>Harness (host only): the warp grants crate immunity; clear it so ramming right after a warp is measured.</summary>
        public static void ClearCrateImmunity()
        {
            if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null && NetworkedVehicle.All[0].IsServerStarted && NetworkedVehicle.All[0].CargoCrate != null)
                NetworkedVehicle.All[0].CargoCrate.Crate.ClearImmunity();
        }

        /// <summary>Harness (host only): the whole package load goes onto the trailer.</summary>
        public static void LoadAllPackages() { if (PickupManager.Instance != null) PickupManager.Instance.ServerLoadAllOntoDeck(); }

        /// <summary>Harness: packages counted on the deck.</summary>
        public static int PackagesAboard => PickupManager.Instance != null ? PickupManager.Instance.Count : -1;

        /// <summary>The first raft (river barge); null before it spawns.</summary>
        public static Transform Raft => NetworkedBarge.All.Count > 0 && NetworkedBarge.All[0] != null ? NetworkedBarge.All[0].transform : null;

        /// <summary>Harness (host only): casts the raft off and puts it, with the rig on its deck, at x metres along the river ride.</summary>
        public static void WarpToRide(float x, bool withRig)
        {
            if (NetworkedBarge.All.Count == 0 || NetworkedBarge.All[0] == null || !NetworkedBarge.All[0].IsServerStarted) return;
            Barge barge = NetworkedBarge.All[0].Barge;
            Rigidbody b = barge.Body;
            var at = new Vector3(x, b.position.y, AmazonHeight.RiverCenterAt(x));
            b.position = at; b.rotation = Quaternion.identity;
            b.linearVelocity = RiverRide.Flow(at, barge.Config.RideSpeed, barge.Config.RideCentring, barge.Config.RapidBoost, barge.Config.WhirlSwirl);
            b.angularVelocity = Vector3.zero;
            barge.Moored = false; barge.Docked = false;
            Physics.SyncTransforms();
            if (withRig && NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null) NetworkedVehicle.All[0].DevWarpTo(new Vector3(at.x, at.y + 0.75f, at.z - 2.5f), 180f);
        }

        /// <summary>Harness (host only): puts the rig on the harbour quay, facing the raft, so the bot drives aboard by itself.</summary>
        public static void WarpToQuay(float z)
        {
            if (NetworkedVehicle.All.Count == 0 || NetworkedVehicle.All[0] == null || !NetworkedVehicle.All[0].IsServerStarted) return;
            float y = 2f;
            if (Physics.Raycast(new Vector3(FragileCargo.Core.Level.RiverRide.RaftMoorX, 30f, z), Vector3.down, out RaycastHit h, 60f, ~0, QueryTriggerInteraction.Ignore)) y = h.point.y + 1.2f;
            NetworkedVehicle.All[0].DevWarpTo(new Vector3(FragileCargo.Core.Level.RiverRide.RaftMoorX, y, z), 180f);
        }

        /// <summary>Harness (host only): the rig is put on the quay at x, facing the river (south).</summary>
        public static void WarpToQuayAt(float x, float z)
        {
            if (NetworkedVehicle.All.Count == 0 || NetworkedVehicle.All[0] == null || !NetworkedVehicle.All[0].IsServerStarted) return;
            float y = 2f;
            if (Physics.Raycast(new Vector3(x, 30f, z), Vector3.down, out RaycastHit h, 60f, ~0, QueryTriggerInteraction.Ignore)) y = h.point.y + 1.2f;
            NetworkedVehicle.All[0].DevWarpTo(new Vector3(x, y, z), 180f);
        }

        /// <summary>Harness: the first rig's crate integrity and its maximum; false before the rig exists.</summary>
        public static bool CrateIntegrity(out float integrity, out float max)
        {
            integrity = 0f; max = 0f;
            if (NetworkedVehicle.All.Count == 0 || NetworkedVehicle.All[0] == null || NetworkedVehicle.All[0].CargoCrate == null || NetworkedVehicle.All[0].CargoCrate.Crate == null) return false;
            integrity = NetworkedVehicle.All[0].CargoCrate.Crate.Integrity; max = NetworkedVehicle.All[0].CargoCrate.Crate.Config.MaxIntegrity;
            return true;
        }

        /// <summary>Harness: where the rig's trailer and crate are.</summary>
        public static bool RigParts(out Transform trailer, out Transform crate)
        {
            trailer = null; crate = null;
            if (NetworkedVehicle.All.Count == 0 || NetworkedVehicle.All[0] == null) return false;
            var t = NetworkedVehicle.All[0].Trailer; var c = NetworkedVehicle.All[0].CargoCrate;
            if (t != null) trailer = t.transform; if (c != null) crate = c.transform;
            return t != null && c != null;
        }

        /// <summary>True while the raft is still tied up at the quay.</summary>
        public static bool RaftMoored => NetworkedBarge.All.Count > 0 && NetworkedBarge.All[0] != null && NetworkedBarge.All[0].Barge.Moored;

        /// <summary>True once the raft has docked at the landing.</summary>
        public static bool RaftDocked => NetworkedBarge.All.Count > 0 && NetworkedBarge.All[0] != null && NetworkedBarge.All[0].Barge.Docked;

        /// <summary>Harness: the first rig is recovered exactly as an auto-recovery would (inside a challenge zone: back to before it). Host only.</summary>
        public static void Recover()
        {
            if (NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null && NetworkedVehicle.All[0].IsServerStarted) NetworkedVehicle.All[0].DevRecover();
        }

        /// <summary>Harness: the first player (on foot) is put at <paramref name="position"/>. Host only.</summary>
        public static void TeleportPlayer(Vector3 position)
        {
            if (NetworkedPlayer.ServerAll.Count > 0 && NetworkedPlayer.ServerAll[0] != null) NetworkedPlayer.ServerAll[0].DevTeleport(position);
        }

        /// <summary>Harness: the F8 dev warp (next checkpoint) for the first rig. Host only.</summary>
        public static void WarpNext()
        {
            if (CheckpointTracker.Instance != null && NetworkedVehicle.All.Count > 0 && NetworkedVehicle.All[0] != null) CheckpointTracker.Instance.ServerWarpRelative(NetworkedVehicle.All[0], 1);
        }

        /// <summary>Harness: the intact gorge bridge snaps (host only). True when there was one to break.</summary>
        public static bool CollapseGorge()
        {
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All)
                if (p != null && p.IsGorge && p.IsServerStarted && !p.Collapsed) { p.Damage(1e6f, "harness"); return true; }
            return false;
        }

        /// <summary>Harness: what the players built is still in the world ("builtPieces=2 plankProps=0"), for the restart proof log.</summary>
        public static string BuiltReport()
        {
            int built = 0, free = 0;
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All)
                if (p != null && !p.IsGorge && p.IsSpawned) { built++; if (p.Collapsed) free++; }
            return "builtPieces=" + built + " (collapsed " + free + ") plankProps=" + NetworkedPlank.All.Count;
        }

        /// <summary>Harness: kind, position and renderer count of every player-built piece.</summary>
        public static string BuiltDetail()
        {
            var sb = new System.Text.StringBuilder();
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All)
                if (p != null && !p.IsGorge && p.IsSpawned) sb.Append(p.Kind).Append('@').Append(p.transform.position.ToString("F2")).Append(" renderers=").Append(p.GetComponentsInChildren<Renderer>().Length).Append("; ");
            return sb.ToString();
        }

        /// <summary>Harness: "alive=1 collapsed=0 sceneActive=1" for the gorge bridge, for the restart proof log.</summary>
        public static string GorgeReport()
        {
            int alive = 0, collapsed = 0;
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All)
                if (p != null && p.IsGorge) { alive++; if (p.Collapsed) collapsed++; }
            GameObject scene = GameObject.Find(NetworkedBuildPiece.GorgeSceneName);
            return "gorgePieces=" + alive + " collapsed=" + collapsed + " sceneObjectActive=" + (scene != null && scene.activeInHierarchy ? 1 : 0);
        }
    }
}
