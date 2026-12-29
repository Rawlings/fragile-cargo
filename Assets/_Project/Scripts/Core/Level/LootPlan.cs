using System;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Pure loot vocabulary and tuning (no engine objects): the item ids players stash and build with, how piles scale, how the host streams and respawns them.</summary>
    public static class LootCatalog
    {
        /// <summary>Item ids (the same strings INV's ItemCatalog uses). The index in this array is what a spec / prefab stores.</summary>
        public static readonly string[] Ids =
        {
            "Plank", "Long Plank", "Log", "Rope", "Scrap Metal", "Nails & Bolts", "Tyre", "Barrel", "Tarp", "Sandbag",
            "Gas Can", "Wheel", "Cable", "Pipe", "Bamboo", "Vine Rope", "Canvas", "Crate", "Tool Kit",
        };

        private static readonly string[] Plurals =
        {
            "Planks", "Long Planks", "Logs", "Ropes", "Scrap Metal", "Nails & Bolts", "Tyres", "Barrels", "Tarps", "Sandbags",
            "Gas Cans", "Wheels", "Cables", "Pipes", "Bamboo", "Vine Ropes", "Canvas", "Crates", "Tool Kits",
        };

        public const int Plank = 0, LongPlank = 1, Log = 2, Rope = 3, ScrapMetal = 4, NailsBolts = 5, Tyre = 6, Barrel = 7, Tarp = 8, Sandbag = 9,
            GasCan = 10, Wheel = 11, Cable = 12, Pipe = 13, Bamboo = 14, VineRope = 15, Canvas = 16, Crate = 17, ToolKit = 18;

        public const float RespawnSeconds = 90f;
        /// <summary>Piles beside a broken crossing (<see cref="LootKind.Bridge"/>) come back this fast (s), so a rig that lost its planks in the gap is never stuck.</summary>
        public const float GapRespawnSeconds = 20f;
        /// <summary>Scales the plank/log/rope piles at each crossing (baked by the loot builder; rebuild the level after changing).</summary>
        public const float GapLootMultiplier = 2f;
        /// <summary>Press-E reach to the pile centre (metres); bigger piles add <see cref="TakeRangePerTier"/> per tier.</summary>
        public const float TakeRange = 2.5f, TakeRangePerTier = 0.5f;
        /// <summary>The host spawns a pile when any player or vehicle is within StreamIn and despawns it beyond StreamOut.</summary>
        public const float StreamIn = 150f, StreamOut = 190f;
        /// <summary>A respawning pile waits until nobody is this close (it must not pop into view).</summary>
        public const float RespawnClear = 14f;

        /// <summary>Host check for a take request: the taker's BODY (never the bus: the first connection owns the bus first) is within reach plus latency slack, and not on another level.</summary>
        public static bool InReach(Vector3 body, Vector3 pile, float reach)
        {
            Vector3 d = body - pile;
            return new Vector2(d.x, d.z).magnitude <= reach + 2.5f && Mathf.Abs(d.y) <= 4f;
        }

        public static int Count => Ids.Length;

        public static string Id(int index) => Ids[Mathf.Clamp(index, 0, Ids.Length - 1)];

        public static int IndexOf(string id)
        {
            for (int i = 0; i < Ids.Length; i++) if (Ids[i] == id) return i;
            return -1;
        }

        /// <summary>"Take 12 Planks" style noun phrase: "12 Planks", "1 Log".</summary>
        public static string Describe(int index, int count)
        {
            index = Mathf.Clamp(index, 0, Ids.Length - 1);
            return count + " " + (count == 1 ? Ids[index] : Plurals[index]);
        }

        /// <summary>0 = small, 1 = medium, 2 = big pile (drives how much stuff the pile visibly contains).</summary>
        public static int Tier(int count) => count < 6 ? 0 : count < 16 ? 1 : 2;
    }

    public enum LootKind : byte { Cache, Camp, Supply, Loose, Bonus, Bridge, Mount }

    /// <summary>One pile of loot the host may spawn: where, what, how many.</summary>
    [Serializable]
    public struct LootSpec
    {
        public Vector3 Position;
        public float Yaw;
        /// <summary>Index into <see cref="LootCatalog.Ids"/>; for <see cref="LootKind.Mount"/> it is the <c>MountId</c> instead.</summary>
        public byte Item;
        public ushort Count;
        public LootKind Kind;
        /// <summary>Arc length along the track (metres) the pile was placed at, for logs/tests.</summary>
        public float S;
    }

    /// <summary>Scene component holding the baked placement of every loot pile (written by Editor/Amazon/AmazonLoot, consumed by the host's LootSpawner).</summary>
    public sealed class LootPlan : MonoBehaviour
    {
        public LootSpec[] Specs = new LootSpec[0];
    }
}
