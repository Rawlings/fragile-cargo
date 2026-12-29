using System;
using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>Replicated state of one slapstick device: tiny, so the host can send it ten times a second. Which fields matter depends on the device.</summary>
    public struct SlapState
    {
        public Vector3 Pos;
        public Quaternion Rot;
        public float A;
        /// <summary>Solo-fallback countdown fraction 0..1 (gates, drawbridge).</summary>
        public float B;
        public byte Flags;
    }

    /// <summary>
    /// Registry + hooks between the slapstick devices (network-agnostic simulation) and the networking layer, same idea as <see cref="ParapetField"/>.
    /// The host (or an offline run) steps the devices; a pure client only mirrors the state the host broadcasts. Networking fills the hooks.
    /// </summary>
    public static class SlapstickWorld
    {
        public const float RiderMass = 75f;

        /// <summary>False on a client that is not the host: devices follow broadcast state instead of simulating.</summary>
        public static bool Authoritative = true;
        /// <summary>Smoke tests only (-slapfast): divides the solo-fallback countdowns so a scripted run fits the one-minute rule. 1 in the real game.</summary>
        public static float FallbackScale = 1f;
        /// <summary>The host's stuck-recovery watch must not fire before this time: a rig is WAITING at a solo-fallback gate (it may hold the throttle against the shut gate; a teleport back would reset the countdown for ever).</summary>
        public static float StuckHoldUntil;
        public static void HoldStuck(float seconds = 0.6f) => StuckHoldUntil = Mathf.Max(StuckHoldUntil, Time.time + seconds);
        /// <summary>Networking: fills the list with the on-foot riders (feet transforms) the host knows about. Null offline.</summary>
        public static Action<List<Transform>> FillRiders;
        /// <summary>Networking: knocks a rider over with this velocity change (host only). Returns false when refused (cooldown etc.).</summary>
        public static Func<Transform, Vector3, bool> LaunchRider;

        public static readonly List<SlapstickDevice> Devices = new List<SlapstickDevice>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Devices.Clear(); Authoritative = true; FallbackScale = 1f; StuckHoldUntil = 0f; FillRiders = null; LaunchRider = null; }

        internal static void Register(SlapstickDevice d) { if (!Devices.Contains(d)) Devices.Add(d); }
        internal static void Unregister(SlapstickDevice d) => Devices.Remove(d);

        public static SlapstickDevice ById(int id)
        {
            for (int i = 0; i < Devices.Count; i++) if (Devices[i] != null && Devices[i].Id == id) return Devices[i];
            return null;
        }
    }
}
