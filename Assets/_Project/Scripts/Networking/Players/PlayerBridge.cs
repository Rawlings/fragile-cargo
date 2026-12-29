using System;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>One frame of on-foot / in-car intent, filled by the Game layer from <c>GameInput</c> (Networking has no input-system reference).</summary>
    public struct PlayerIntent
    {
        public Vector2 Move;
        /// <summary>Camera yaw (degrees): on-foot movement is relative to it.</summary>
        public float CameraYaw;
        public bool Sprint;
        /// <summary>Edge: pressed this frame.</summary>
        public bool Jump, Interact, Plank;
        /// <summary>Edge: the deliberate slapstick flop key (G).</summary>
        public bool Flop;
        /// <summary>Edge: horn (driver) or shout a warning (everyone else).</summary>
        public bool Call;
        /// <summary>Held: the winch key (T).</summary>
        public bool Winch;
        /// <summary>Edge: the unstick key has been held long enough this frame (the Game layer measures the hold).</summary>
        public bool Unstick;
        /// <summary>Edge: the unstick key was tapped (released within a third of a second): right the car where it stands.</summary>
        public bool RightCar;
        /// <summary>Dev only edge: +1 = warp the rig to the next checkpoint, -1 = previous (the host ignores it unless dev mode is on).</summary>
        public int DebugWarp;
    }

    /// <summary>FishNet-free view of the local player so camera/HUD code outside Networking never touches FishNet types.</summary>
    public sealed class LocalPlayerView
    {
        /// <summary>The character (feet at its origin); follows the seat while driving.</summary>
        public Transform Root;
        /// <summary>The car's smoothed visual root (null until the player knows its car).</summary>
        public Transform CarGraphics;
        /// <summary>Eye position when driving, in <see cref="CarGraphics"/> space.</summary>
        public Vector3 CockpitLocal;
        public bool Driving;
        /// <summary>The local player is carrying a package: the on-foot camera shifts over the shoulder and rises so the box does not hide the character.</summary>
        public bool Carrying;
        public float CharacterYaw;
        /// <summary>Shows or hides the character's renderers (hidden in the cockpit view).</summary>
        public Action<bool> SetVisible;

        public event Action<bool> DrivingChanged;

        internal void RaiseDriving(bool driving)
        {
            Driving = driving;
            DrivingChanged?.Invoke(driving);
        }
    }

    public static class PlayerBridge
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Intent = default;
            InteractLabel = "E";
            PlankLabel = "R";
            RightCarLabel = "Backspace";
            BraceLabel = "Space";
            CallLabel = "H";
            WinchLabel = "T";
            PlayerMode = default;
            LocalDriving = default;
            LocalIsDriver = default;
            Local = default;
            LoadCue = false;
            StashValid = false;
            LocalPlayerStarted = null;
        }

        /// <summary>While this machine's player carries a package within load range of a trailer: the free deck slot and deck centre (world). Drives the slot highlight and the loading camera lean.</summary>
        public static bool LoadCue;
        /// <summary>Local player and the first trailer deck (world), for stash fly-in effects; StashValid is false until both exist.</summary>
        public static bool StashValid;
        public static Vector3 StashPlayer, StashDeck;
        public static Vector3 LoadCueSlot, LoadCueDeck;

        /// <summary>World position of the first trailer, for prompts that must know the rig's rear (no FishNet types leak out).</summary>
        public static bool TryGetTrailer(out Vector3 pos)
        {
            var all = NetworkedTrailer.All;
            if (all.Count > 0 && all[0] != null) { pos = all[0].transform.position; return true; }
            pos = default;
            return false;
        }

        /// <summary>Written every frame by the Game layer; read by the local <see cref="NetworkedPlayer"/>.</summary>
        public static PlayerIntent Intent;

        /// <summary>Key labels for the HUD prompts (the Game layer sets them from GameInput so they follow rebinding).</summary>
        public static string InteractLabel = "E", PlankLabel = "R", WinchLabel = "T", RightCarLabel = "Backspace", BraceLabel = "Space", CallLabel = "H";

        /// <summary>True while this machine owns an on-foot player (the car then only takes input from a seated driver).</summary>
        public static bool PlayerMode { get; internal set; }

        /// <summary>True while this machine's player sits in the driver's seat.</summary>
        /// <summary>The local player sits in ANY bus seat (camera, build and pick-up treat them as "in the car").</summary>
        public static bool LocalDriving { get; internal set; }

        /// <summary>The local player sits in the DRIVER seat: only then does the car read their keys.</summary>
        public static bool LocalIsDriver { get; internal set; }

        public static LocalPlayerView Local { get; internal set; }

        /// <summary>Raised on the owning machine when its player has spawned.</summary>
        public static event Action<LocalPlayerView> LocalPlayerStarted;

        internal static void RaiseStarted(LocalPlayerView view) => LocalPlayerStarted?.Invoke(view);
    }
}
