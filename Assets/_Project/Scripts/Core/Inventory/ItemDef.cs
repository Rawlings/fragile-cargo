using UnityEngine;

namespace FragileCargo.Core.Items
{
    public enum ItemCategory : byte { Material = 0, Tool = 1, Package = 2, Consumable = 3 }

    /// <summary>
    /// Stable item ids. NEVER renumber or reuse a value (they travel over the network and live in saved/baked data); append only.
    /// 0 is "nothing".
    /// </summary>
    public enum ItemId : ushort
    {
        None = 0,
        Plank = 1, LongPlank = 2, Log = 3, Rope = 4, ScrapMetal = 5, NailsAndBolts = 6, Tyre = 7, Barrel = 8,
        Tarp = 9, Sandbag = 10, GasCan = 11, Wheel = 12, Cable = 13, Pipe = 14, Bamboo = 15, VineRope = 16,
        Canvas = 17, Crate = 18, ToolKit = 19, WinchHook = 20, WoodenWedge = 21, Spring = 22, PlanksBundle = 23,
        BridgeKit = 24, Package = 25, Hammer = 26, Jerrycan = 27, Pulley = 28, Chain = 29, Battery = 30, FirstAid = 31,
        Banana = 32, Lantern = 33,
    }

    /// <summary>Immutable definition of one item type. Data only: icon colour/shape are what the UI paints a procedural icon from.</summary>
    public sealed class ItemDef
    {
        public readonly ItemId Id;
        public readonly string Key;
        public readonly string Name;
        public readonly ItemCategory Category;
        public readonly int StackSize;
        /// <summary>Kilograms per unit.</summary>
        public readonly float Weight;
        public readonly Color Colour;
        public readonly ItemShape Shape;
        /// <summary>One line for the tooltip: what it is good for (what it builds).</summary>
        public readonly string Use;

        public ItemDef(ItemId id, string key, string name, ItemCategory category, int stackSize, float weight, Color colour, ItemShape shape, string use)
        {
            Id = id; Key = key; Name = name; Category = category; StackSize = stackSize; Weight = weight; Colour = colour; Shape = shape; Use = use;
        }
    }

    /// <summary>Silhouette the UI uses for the procedural icon.</summary>
    public enum ItemShape : byte { Bar, Round, Square, Coil, Sack, Can, Cross, Hook }

    /// <summary>One slot's content. Empty when <see cref="Count"/> is 0.</summary>
    public readonly struct ItemStack
    {
        public readonly ItemId Id;
        public readonly int Count;

        public ItemStack(ItemId id, int count) { Id = count > 0 ? id : ItemId.None; Count = count > 0 ? count : 0; }

        public bool IsEmpty => Count <= 0 || Id == ItemId.None;
    }
}
