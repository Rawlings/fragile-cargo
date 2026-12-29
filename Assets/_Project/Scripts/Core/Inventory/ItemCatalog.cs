using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Items
{
    /// <summary>
    /// The one table of item types (small static data; ids are stable, see <see cref="ItemId"/>). Stackable materials hold 40-200 per slot,
    /// big things 5-10, tools 1-5. Other systems refer to items by <see cref="ItemId"/>.
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Immutable item table built once in the static constructor from constants.")]
    public static class ItemCatalog
    {
        private static readonly ItemDef[] ById;
        private static readonly List<ItemDef> All = new List<ItemDef>();

        static ItemCatalog()
        {
            Add(ItemId.Plank, "plank", "Plank", ItemCategory.Material, 40, 3f, C(0.74f, 0.56f, 0.34f), ItemShape.Bar, "Short bridge deck and ramp surface. Builds: plank bridge, ramp.");
            Add(ItemId.LongPlank, "long_plank", "Long Plank", ItemCategory.Material, 20, 6f, C(0.66f, 0.48f, 0.28f), ItemShape.Bar, "Spans wide gaps. Builds: long bridge, ramp.");
            Add(ItemId.Log, "log", "Log", ItemCategory.Material, 10, 25f, C(0.45f, 0.31f, 0.19f), ItemShape.Round, "Heavy beam and pillar. Builds: log bridge, scaffold, tower.");
            Add(ItemId.Rope, "rope", "Rope", ItemCategory.Material, 60, 0.6f, C(0.80f, 0.70f, 0.48f), ItemShape.Coil, "Lashes pieces together. Builds: rope bridge, winch line, lashing.");
            Add(ItemId.ScrapMetal, "scrap_metal", "Scrap Metal", ItemCategory.Material, 100, 1.5f, C(0.58f, 0.60f, 0.62f), ItemShape.Square, "Patch plates and braces. Builds: metal ramp, reinforcement.");
            Add(ItemId.NailsAndBolts, "nails_bolts", "Nails & Bolts", ItemCategory.Material, 200, 0.05f, C(0.50f, 0.50f, 0.54f), ItemShape.Cross, "Fixes pieces for good. Used by nearly every build.");
            Add(ItemId.Tyre, "tyre", "Tyre", ItemCategory.Material, 8, 9f, C(0.14f, 0.13f, 0.13f), ItemShape.Round, "Bouncy cushion. Builds: bounce pad, bumper, crash pile.");
            Add(ItemId.Barrel, "barrel", "Barrel", ItemCategory.Material, 6, 12f, C(0.30f, 0.45f, 0.62f), ItemShape.Can, "Floats and stacks. Builds: pontoon, float bridge, scaffold.");
            Add(ItemId.Tarp, "tarp", "Tarp", ItemCategory.Material, 20, 1.2f, C(0.30f, 0.52f, 0.60f), ItemShape.Sack, "Covers and shelters. Builds: rain cover, sail, cargo wrap.");
            Add(ItemId.Sandbag, "sandbag", "Sandbag", ItemCategory.Material, 20, 15f, C(0.78f, 0.68f, 0.50f), ItemShape.Sack, "Ballast and weights. Builds: counterweight, anchor.");
            Add(ItemId.GasCan, "gas_can", "Gas Can", ItemCategory.Consumable, 5, 8f, C(0.82f, 0.22f, 0.16f), ItemShape.Can, "Refuels the car. Explodes when kicked (maybe).");
            Add(ItemId.Wheel, "wheel", "Wheel", ItemCategory.Material, 6, 11f, C(0.20f, 0.19f, 0.19f), ItemShape.Round, "Spare wheel. Builds: cart, roller, spare.");
            Add(ItemId.Cable, "cable", "Cable", ItemCategory.Material, 40, 0.8f, C(0.18f, 0.20f, 0.24f), ItemShape.Coil, "Strong line. Builds: tow line, zip line.");
            Add(ItemId.Pipe, "pipe", "Pipe", ItemCategory.Material, 20, 4f, C(0.50f, 0.54f, 0.56f), ItemShape.Bar, "Hollow rail. Builds: railing, scaffold, rollers.");
            Add(ItemId.Bamboo, "bamboo", "Bamboo", ItemCategory.Material, 60, 1.5f, C(0.62f, 0.72f, 0.36f), ItemShape.Bar, "Light poles. Builds: scaffold, light bridge.");
            Add(ItemId.VineRope, "vine_rope", "Vine Rope", ItemCategory.Material, 80, 0.4f, C(0.36f, 0.55f, 0.26f), ItemShape.Coil, "Cheap lashing. Builds: vine bridge, hand lines.");
            Add(ItemId.Canvas, "canvas", "Canvas", ItemCategory.Material, 30, 1.0f, C(0.84f, 0.80f, 0.66f), ItemShape.Sack, "Tough cloth. Builds: sail, awning, patch.");
            Add(ItemId.Crate, "crate", "Crate", ItemCategory.Material, 5, 14f, C(0.62f, 0.44f, 0.24f), ItemShape.Square, "Stackable box. Builds: steps, scaffold, tower.");
            Add(ItemId.ToolKit, "tool_kit", "Tool Kit", ItemCategory.Tool, 1, 3f, C(0.88f, 0.44f, 0.14f), ItemShape.Square, "Needed to build most things. Carried, not used up.");
            Add(ItemId.WinchHook, "winch_hook", "Winch Hook", ItemCategory.Tool, 4, 2.5f, C(0.74f, 0.74f, 0.20f), ItemShape.Hook, "Tow and anchor point. Builds: winch, tow anchor.");
            Add(ItemId.WoodenWedge, "wooden_wedge", "Wooden Wedge", ItemCategory.Material, 20, 1.2f, C(0.70f, 0.52f, 0.30f), ItemShape.Bar, "Chocks and shims. Builds: wheel chock, ramp lip.");
            Add(ItemId.Spring, "spring", "Spring", ItemCategory.Material, 10, 2f, C(0.60f, 0.62f, 0.70f), ItemShape.Coil, "Bouncy. Builds: launcher, bounce pad, suspension.");
            Add(ItemId.PlanksBundle, "planks_bundle", "Planks Bundle", ItemCategory.Material, 8, 30f, C(0.80f, 0.62f, 0.38f), ItemShape.Bar, "Ten planks tied together. Builds: big bridge.");
            Add(ItemId.BridgeKit, "bridge_kit", "Bridge Kit", ItemCategory.Tool, 2, 20f, C(0.30f, 0.60f, 0.40f), ItemShape.Cross, "Ready-made bridge pieces. Builds: quick bridge.");
            Add(ItemId.Package, "package", "Package", ItemCategory.Package, 1, 5f, C(0.78f, 0.60f, 0.38f), ItemShape.Square, "Delivery package. Carry to the car; deliver at the goal.");
            Add(ItemId.Hammer, "hammer", "Hammer", ItemCategory.Tool, 1, 1.5f, C(0.55f, 0.36f, 0.20f), ItemShape.Hook, "Faster building. Carried, not used up.");
            Add(ItemId.Jerrycan, "jerrycan", "Jerrycan", ItemCategory.Consumable, 5, 9f, C(0.34f, 0.46f, 0.26f), ItemShape.Can, "Water for the radiator and thirsty crew.");
            Add(ItemId.Pulley, "pulley", "Pulley", ItemCategory.Tool, 6, 2f, C(0.66f, 0.58f, 0.40f), ItemShape.Round, "Halves the pull. Builds: crane, winch.");
            Add(ItemId.Chain, "chain", "Chain", ItemCategory.Material, 30, 2.5f, C(0.42f, 0.44f, 0.48f), ItemShape.Coil, "Heavy tie-down. Builds: anchors, tow chain.");
            Add(ItemId.Battery, "battery", "Battery", ItemCategory.Consumable, 4, 7f, C(0.25f, 0.30f, 0.34f), ItemShape.Square, "Powers winch and lights.");
            Add(ItemId.FirstAid, "first_aid", "First Aid Kit", ItemCategory.Consumable, 5, 1f, C(0.88f, 0.88f, 0.86f), ItemShape.Cross, "Patches up a bruised crew.");
            Add(ItemId.Banana, "banana", "Banana", ItemCategory.Consumable, 20, 0.2f, C(0.96f, 0.82f, 0.24f), ItemShape.Sack, "Snack. Slippery on the track.");
            Add(ItemId.Lantern, "lantern", "Lantern", ItemCategory.Tool, 3, 1.5f, C(0.95f, 0.72f, 0.28f), ItemShape.Can, "Light for dark corners.");

            int max = 0;
            for (int i = 0; i < All.Count; i++) max = Mathf.Max(max, (int)All[i].Id);
            ById = new ItemDef[max + 1];
            for (int i = 0; i < All.Count; i++) ById[(int)All[i].Id] = All[i];
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        private static void Add(ItemId id, string key, string name, ItemCategory cat, int stack, float weight, Color colour, ItemShape shape, string use) =>
            All.Add(new ItemDef(id, key, name, cat, stack, weight, colour, shape, use));

        /// <summary>Every defined item, in id order of definition (read-only use).</summary>
        public static IReadOnlyList<ItemDef> Items => All;

        public static int Count => All.Count;

        /// <summary>The definition for an id, or null for <see cref="ItemId.None"/> / an unknown id.</summary>
        public static ItemDef Get(ItemId id)
        {
            int i = (int)id;
            return i > 0 && i < ById.Length ? ById[i] : null;
        }

        public static bool TryGet(ItemId id, out ItemDef def) => (def = Get(id)) != null;

        /// <summary>Lookup by the stable string key ("plank", "scrap_metal", ...), for data files and tools.</summary>
        public static ItemDef Get(string key)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].Key == key) return All[i];
            return null;
        }

        public static int StackSize(ItemId id) => Get(id)?.StackSize ?? 0;
    }
}
