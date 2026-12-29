using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>
    /// Kinematic road pieces that are SCENERY for the rig's low side steps/boards (VehiclePhysics.StepGhost ghosts those against static scenery only). A moving girder needs a kinematic Rigidbody, which made it
    /// "not static" and let the bus's StandBoard / StandStep colliders catch its edge: the desert Big Jump soft-lock (seg 100, 4/4 runs; reproduced in SlapstickDeviceTests.BigJumpDeckWithGirderCarriesTheRigAtWalkPace).
    /// Setup-time writes only; the contact callback only reads.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Set of kinematic scenery body ids, written at scene setup, read by the contact callback.")]
    public static class GhostScenery
    {
        private static readonly HashSet<int> Bodies = new HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Bodies.Clear();

        public static void Register(Rigidbody kinematicBody) { if (kinematicBody != null && kinematicBody.isKinematic) Bodies.Add(kinematicBody.GetInstanceID()); }
        public static bool Contains(int bodyInstanceId) => Bodies.Contains(bodyInstanceId);
    }
}
