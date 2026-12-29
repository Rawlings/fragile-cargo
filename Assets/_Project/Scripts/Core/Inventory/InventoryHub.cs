using System;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Core.Items
{
    /// <summary>The kinds of request a player's UI can make of the vehicle stash (executed by the host). Everything is shared: there are no personal pockets.</summary>
    public enum InventoryOp : byte
    {
        /// <summary>Stash slot -> the world: take the stack (count 0 = whole stack) out and drop it in front of the player.</summary>
        Drop = 2,
    }

    /// <summary>
    /// The seam between the inventory UI/input (no network access) and the networked inventory. Networking fills the mirrors and implements
    /// <see cref="Request"/>; UI and Game read the mirrors and listen to the events. Everything here lives on the local machine.
    /// </summary>
    public static class InventoryHub
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Vehicle.ClearListeners();
            Vehicle.Clear();
            PointerPosition = default;
            PointerLeftDown = default;
            PointerRightDown = default;
            ShiftHeld = default;
            PanelRequested.Clear();
            Message.Clear();
            RequestHandler = default;
        }

        public const int VehicleSlots = 60;

        /// <summary>Client-side copy of the car+trailer inventory (updated from host deltas). Never write to it from gameplay code; use the host.</summary>
        public static readonly Inventory Vehicle = new Inventory(VehicleSlots);

        /// <summary>What the vehicle holds when a run starts (so building is possible in the first minute).</summary>
        public static readonly ItemStack[] StarterStash =
        {
            new ItemStack(ItemId.Plank, 20), new ItemStack(ItemId.LongPlank, 6), new ItemStack(ItemId.Log, 10), new ItemStack(ItemId.Rope, 20), new ItemStack(ItemId.ScrapMetal, 20),
            new ItemStack(ItemId.NailsAndBolts, 60), new ItemStack(ItemId.VineRope, 10), new ItemStack(ItemId.Barrel, 4), new ItemStack(ItemId.Tyre, 4),
            new ItemStack(ItemId.Tarp, 4), new ItemStack(ItemId.Spring, 4), new ItemStack(ItemId.Sandbag, 4), new ItemStack(ItemId.GasCan, 2), new ItemStack(ItemId.ToolKit, 1),
        };

        /// <summary>Pointer state for the inventory panel (fed each frame by the composition root while the panel is open; UI never reads devices).</summary>
        public static Vector2 PointerPosition;
        public static bool PointerLeftDown, PointerRightDown, ShiftHeld;

        /// <summary>Raised when the panel should open/close (Game maps the key; it may open from anywhere).</summary>
        public static readonly EventChannel<bool> PanelRequested = new EventChannel<bool>();

        /// <summary>A short message for the HUD toast ("Vehicle inventory full").</summary>
        public static readonly EventChannel<string> Message = new EventChannel<string>();

        /// <summary>Set by Networking: sends a request to the host. Null when there is no session.</summary>
        public static Action<InventoryOp, int, int> RequestHandler;

        /// <summary>Ask the host to do <paramref name="op"/> on a slot (count 0 = whole stack).</summary>
        public static void Request(InventoryOp op, int slot, int count = 0) => RequestHandler?.Invoke(op, slot, count);

        public static void ResetForTests()
        {
            Vehicle.Clear();
                RequestHandler = null;
        }
    }
}
