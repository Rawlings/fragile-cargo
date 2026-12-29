using System;
using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>The things a player can build. Append only (the value travels over the network as one byte). <see cref="GorgeBridge"/> is the level's own intact suspension bridge at the gorge (host-spawned, never built by a player).</summary>
    public enum BuildKind : byte { PlankBridge = 0, LogBridge = 1, Ramp = 2, BigJump = 3, Stairs = 4, BarrelStack = 5, Seesaw = 6, GorgeBridge = 7, FreePlank = 8, FreeLongPlank = 9, FreeLog = 10, FreeRamp = 11, FreeBarrel = 12, FreeTyre = 13, FreeSpring = 14, FreeTarp = 15, Zipline = 16, TowLine = 17 }

    /// <summary>Inventory item ids the build costs use (they must match <c>ItemCatalog</c>; see Docs/reference/INVENTORY_API.md).</summary>
    public static class BuildItems
    {
        public const string Plank = "Plank", LongPlank = "Long Plank", Log = "Log", Rope = "Rope", ScrapMetal = "Scrap Metal", NailsBolts = "Nails & Bolts",
            Tyre = "Tyre", Barrel = "Barrel", Tarp = "Tarp", Sandbag = "Sandbag", VineRope = "Vine Rope", Spring = "Spring";
    }

    [Serializable]
    public struct BuildCost
    {
        public string ItemId;
        public int Count;

        public BuildCost(string itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }
    }

    /// <summary>
    /// Where building materials come from: the vehicle's shared inventory (adapter in Networking over <c>Core/Inventory</c>). Host side only.
    /// </summary>
    public interface IMaterialSource
    {
        int Count(string itemId);

        bool TryConsume(string itemId, int n);

        /// <summary>Hands materials back (deconstruction refund). Returns how many fitted.</summary>
        int Add(string itemId, int n);
    }

    /// <summary>One element of a piece: a board, a log, a rope, a tyre, a barrel or an invisible collider. Local space of the piece.</summary>
    public struct BuildPart
    {
        public enum ShapeKind : byte { Box, Cylinder, Torus, Wedge }

        public enum MaterialKind : byte { Plank, Log, Rope, Rubber, Metal, Barrel, Tarp }

        public ShapeKind Shape;
        public MaterialKind Material;
        /// <summary>Box: full size. Cylinder / Torus: (diameter, diameter, length) with the axis along local Z. Wedge: (width, height, length), rising toward +Z (a ramp).</summary>
        public Vector3 Size;
        public Vector3 Center;
        public Quaternion Rotation;
        /// <summary>Gets a physics collider (a box of <see cref="Size"/>; a cylinder uses its bounding box).</summary>
        public bool Collide;
        /// <summary>Gets drawn. Collider-only parts (a deck slab) are not.</summary>
        public bool Render;
        /// <summary>0 = fixed part, 1 = the tilting board of a seesaw.</summary>
        public int Group;
    }

    /// <summary>What a piece looks like once built, as the Game layer's art hands it back (visual only).</summary>
    public interface IBuildVisual
    {
        /// <summary>Bridges: how far (m) the deck dips in the middle.</summary>
        void SetSag(float metres);

        /// <summary>Seesaw: the board's angle (degrees about local X).</summary>
        void SetTilt(float degrees);

        /// <summary>Spawns the loose, falling pieces of a collapsed build (visual + local physics, cleans itself up after <paramref name="seconds"/>).</summary>
        void Collapse(Transform pieceRoot, float seconds, int seed);

        void Destroy();
    }

    /// <summary>Hook through which the Game layer supplies the art (Networking cannot reference Game).</summary>
    public static class BuildVisuals
    {
        public delegate IBuildVisual Factory(BuildKind kind, System.Collections.Generic.IReadOnlyList<BuildPart> parts, float length, Transform parent);

        public static Factory Create;

        /// <summary>Set by Networking just before <see cref="IBuildVisual.Collapse"/>: colliders (the rig: car, trailer, crate) the loose debris must pass through, so falling planks never hurt the crate.</summary>
        public static System.Collections.Generic.IReadOnlyList<Collider> DebrisIgnore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Create = null;
            DebrisIgnore = null;
        }
    }
}
