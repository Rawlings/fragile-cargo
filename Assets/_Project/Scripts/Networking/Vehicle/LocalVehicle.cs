using System;
using FragileCargo.CargoSystem;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>FishNet-free view of the car this machine controls, so camera/HUD code outside Networking never touches FishNet types.</summary>
    public sealed class LocalVehicle
    {
        public Transform Root;
        public Transform Graphics;
        public RaycastVehicle Vehicle;
        public ReconcileStats Stats;

        /// <summary>Asks the host to lay a plank ahead of this car. Null when the car cannot place planks.</summary>
        public Action RequestPlank;
    }

    public static class NetworkEvents
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LocalVehicleStarted = null;
            LocalCrateStarted = null;
            RunFinished = null;
            RunRestarted = null;
            RestartRequester = default;
        }

        /// <summary>Raised on the machine that owns a car, once it is live (client or host).</summary>
        public static event Action<LocalVehicle> LocalVehicleStarted;

        /// <summary>Raised on the machine that owns the car this crate belongs to, once the crate has spawned there.</summary>
        public static event Action<Crate> LocalCrateStarted;

        /// <summary>Raised on every client (and the host) when the host ends the run.</summary>
        public static event Action<FragileCargo.Core.Events.RunResult> RunFinished;

        /// <summary>Raised on every machine when the host starts a fresh run (argument: the run number, 1-based).</summary>
        public static event Action<int> RunRestarted;

        /// <summary>Set by the run director while a session is live: asks the host for a new run (does nothing until the current run has finished). Null when no session.</summary>
        public static Action RestartRequester;

        /// <summary>Server only: the host put a rig back on the road (argument: it had fallen off the edge). Feeds the campaign run stats.</summary>
        public static event Action<bool> ServerRecovered;

        internal static void RaiseServerRecovered(bool fell) => ServerRecovered?.Invoke(fell);

        internal static void RaiseRunRestarted(int runNumber) => RunRestarted?.Invoke(runNumber);

        internal static void RaiseRunFinished(FragileCargo.Core.Events.RunResult result) => RunFinished?.Invoke(result);

        internal static void RaiseLocalCrateStarted(Crate crate) => LocalCrateStarted?.Invoke(crate);

        internal static void RaiseLocalVehicleStarted(LocalVehicle vehicle) => LocalVehicleStarted?.Invoke(vehicle);
    }
}
