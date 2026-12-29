using System;
using System.Collections.Generic;
using FragileCargo.Core.Build;
using FragileCargo.Core.Items;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>FishNet-free facade for the Game layer: the local player's builder, whether build mode is on, and where materials are counted.</summary>
    public static class BuildBridge
    {
        /// <summary>The local player's <see cref="BuildAgent"/> (null before it spawns or on a dedicated server).</summary>
        public static BuildAgent Local { get; internal set; }

        /// <summary>True while the local player is in build mode (set by the Game layer). The on-foot player ignores E for entering the car while it is.</summary>
        public static bool Active;

        /// <summary>Client-side count of an item for the HUD ("have / need"); default reads the vehicle inventory mirror.</summary>
        public static Func<string, int> Have = DefaultHave;

        /// <summary>Raised when any build piece appears, collapses or goes away (event-driven HUD cues).</summary>
        public static event Action PiecesChanged
        {
            add => NetworkedBuildPiece.Changed += value;
            remove => NetworkedBuildPiece.Changed -= value;
        }

        /// <summary>True if a standing player-built span (not the level's own gorge bridge) lies within <paramref name="radius"/> of the point on the ground plane.</summary>
        public static bool AnySpanWithin(Vector2 centre, float radius)
        {
            for (int i = 0; i < NetworkedBuildPiece.All.Count; i++)
            {
                NetworkedBuildPiece p = NetworkedBuildPiece.All[i];
                if (p == null || p.IsGorge || p.Collapsed) continue;
                Vector3 pp = p.transform.position;
                float dx = pp.x - centre.x, dz = pp.z - centre.y;
                if (dx * dx + dz * dz <= radius * radius) return true;
            }

            return false;
        }

        public static BuildConfig Config => Local != null ? Local.Config : null;

        public static bool Ready => Local != null;

        /// <summary>Set by the smoke tour (development builds only): the host skips the reach / car-distance rules for this player.</summary>
        public static bool DevIgnoreRange;
        public static bool DevStartRide() => Local != null && Local.DevStartRide();

        public static void RequestBuild(BuildKind kind, int variant, Vector3 origin, float yawDegrees)
        {
            if (Local != null) Local.RequestBuild(kind, variant, origin, yawDegrees, DevIgnoreRange);
        }

        /// <summary>Put a carried piece down at this exact pose (the host only checks reach, stock and that it is not buried).</summary>
        public static void RequestPlaceFree(BuildKind kind, Vector3 position, Quaternion rotation, float length = 0f)
        {
            if (Local != null) Local.RequestPlaceFree(kind, position, rotation, length, DevIgnoreRange);
        }

        /// <summary>Take back the last piece this player put down (the host refunds it).</summary>
        public static void RequestUndo()
        {
            if (Local != null) Local.RequestUndo();
        }

        /// <summary>Fills <paramref name="into"/> with the pose and size of every standing hand-placed piece (what a new piece can snap to).</summary>
        public static void CollectSnapTargets(System.Collections.Generic.List<SnapTarget> into)
        {
            into.Clear();
            for (int i = 0; i < NetworkedBuildPiece.All.Count; i++)
            {
                NetworkedBuildPiece p = NetworkedBuildPiece.All[i];
                if (p == null || !p.IsFree || p.Collapsed) continue;
                into.Add(new SnapTarget { Position = p.transform.position, Rotation = p.transform.rotation, Half = p.LocalHalf });
            }
        }

        /// <summary>The piece a collider belongs to (for "aim at it and pick it up"), or false.</summary>
        public static bool PieceOf(Collider collider, out int id, out string name)
        {
            NetworkedBuildPiece piece = collider != null ? collider.GetComponentInParent<NetworkedBuildPiece>() : null;
            id = piece != null ? piece.ObjectId : -1;
            name = piece != null && piece.Def != null ? piece.Def.Name : null;
            return piece != null && !piece.IsGorge;
        }

        /// <summary>The renderers of the piece a collider belongs to (build mode highlights the aimed piece), or null.</summary>
        public static Renderer[] PieceRenderers(Collider collider)
        {
            NetworkedBuildPiece piece = collider != null ? collider.GetComponentInParent<NetworkedBuildPiece>() : null;
            return piece != null ? piece.GetComponentsInChildren<Renderer>() : null;
        }

        /// <summary>Same room check the host makes before it accepts a put-down, so the ghost's colour never lies.</summary>
        public static bool IsClear(Vector3 centre, Quaternion rotation, Vector3 half) => BuildProbe.IsClear(centre, rotation, half);

        public static bool LiftUntilClear(ref Vector3 centre, Quaternion rotation, Vector3 half) => BuildProbe.LiftUntilClear(ref centre, rotation, half);

        /// <summary>The nearest standing build within <paramref name="radius"/> (measured to its footprint), for "hold E to take apart".</summary>
        public static bool FindNearestPiece(Vector3 point, float radius, out int id, out string name)
        {
            NetworkedBuildPiece piece = NetworkedBuildPiece.Nearest(point, radius);
            id = piece != null ? piece.ObjectId : -1;
            name = piece != null && piece.Def != null ? piece.Def.Name : null;
            return piece != null;
        }

        public static void RequestDeconstruct(int objectId)
        {
            if (Local == null) return;
            foreach (NetworkedBuildPiece piece in NetworkedBuildPiece.All)
            {
                if (piece != null && piece.ObjectId == objectId) { Local.RequestDeconstruct(piece); return; }
            }
        }

        /// <summary>Smoke: how far (m) along <paramref name="direction"/> from <paramref name="origin"/> the first car is (negative = before it).</summary>
        public static float ForwardProgress(Vector3 origin, Vector3 direction)
        {
            foreach (NetworkedVehicle v in NetworkedVehicle.All)
            {
                if (v == null) continue;
                Vector3 d = v.transform.position - origin;
                d.y = 0f;
                return Vector3.Dot(d, direction);
            }

            return float.NegativeInfinity;
        }

        /// <summary>Smoke: the nearest standing piece to a point (count 0 or 1) with its kind, length, hit points and load fractions.</summary>
        public static int DescribeNearest(Vector3 point, float radius, out BuildKind kind, out float length, out float hp, out float load)
        {
            NetworkedBuildPiece p = NetworkedBuildPiece.Nearest(point, radius);
            kind = BuildKind.PlankBridge;
            length = hp = load = 0f;
            if (p == null) return 0;
            kind = p.Kind;
            length = p.Length;
            hp = p.HpFraction;
            load = p.LoadFraction;
            return 1;
        }

        /// <summary>Smoke / tour (development builds only): ask the host to wear down every piece of a kind to nothing.</summary>
        public static void DebugCollapse(BuildKind kind)
        {
            if (Local != null) Local.RequestDebugCollapse(kind);
        }

        /// <summary>Smoke: where the first car is.</summary>
        public static bool TryGetVehiclePosition(out Vector3 position)
        {
            foreach (NetworkedVehicle v in NetworkedVehicle.All)
            {
                if (v == null) continue;
                position = v.transform.position;
                return true;
            }

            position = default;
            return false;
        }

        /// <summary>Smoke (development builds only): see <see cref="BuildAgent.RequestDebugGorge"/>.</summary>
        public static void DebugGorge(byte op, Vector3 position, float value)
        {
            if (Local != null) Local.RequestDebugGorge(op, position, value);
        }

        /// <summary>Smoke: weight (N) the nearest vehicle is on a bridge piece within a radius of a point, as a fraction of its limit (0 when no piece / not near).</summary>
        public static bool GorgeStanding(out float hp, out float load)
        {
            hp = 1f;
            load = 0f;
            foreach (NetworkedBuildPiece p in NetworkedBuildPiece.All)
            {
                if (p == null || !p.IsGorge || p.Collapsed) continue;
                hp = p.HpFraction;
                load = p.LoadFraction;
                return true;
            }

            return false;
        }

        public static bool TrySnap(Vector3 origin, float yawDegrees, float newHalfLength, out Vector3 snappedOrigin, out float snappedYaw) =>
            NetworkedBuildPiece.TrySnap(origin, yawDegrees, newHalfLength, out snappedOrigin, out snappedYaw);

        /// <summary>Flat distance (m) from a point to the nearest vehicle; float.MaxValue when there is none.</summary>
        public static float DistanceToNearestVehicle(Vector3 point)
        {
            float best = float.MaxValue;
            foreach (NetworkedVehicle v in NetworkedVehicle.All) if (v != null) best = Mathf.Min(best, Vector3.Distance(v.transform.position, point));
            return best;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Local = null;
            Active = false;
            Have = DefaultHave;
            DevIgnoreRange = false;
        }

        /// <summary>How many of an item the shared vehicle inventory holds (the client mirror kept by the inventory module).</summary>
        private static int DefaultHave(string name)
        {
            ItemDef def = BuildMaterials.Find(name);
            return def != null ? InventoryHub.Vehicle.Count(def.Id) : 0;
        }
    }

    /// <summary>
    /// Host side: which stock a builder draws from. Rule: materials live in the vehicle's shared inventory and and can be used from anywhere. <see cref="VehicleSource"/> is the single seam to the inventory module (adapter set by the
    /// composition root); until it is set a generous in-memory dev stock stands in, so building can be tested on its own.
    /// </summary>
    public static class BuildMaterials
    {
        /// <summary>Set by the inventory adapter: the material source behind a vehicle. Null = use the dev stock.</summary>
        public static Func<NetworkedVehicle, IMaterialSource> VehicleSource;

        private static readonly DevStock Dev = new DevStock();
        private static readonly StashSource Stash = new StashSource();

        /// <summary>Catalog lookup by display name ("Nails &amp; Bolts") or key ("nails_bolts").</summary>
        public static ItemDef Find(string name)
        {
            foreach (ItemDef def in ItemCatalog.Items) if (def.Name == name || def.Key == name) return def;
            return null;
        }

        /// <summary>The vehicle's shared 60-slot stash (<see cref="VehicleInventory"/>, host only).</summary>
        private sealed class StashSource : IMaterialSource
        {
            public int Count(string itemId)
            {
                ItemDef def = Find(itemId);
                return def != null ? VehicleInventory.Instance.ServerCountInVehicle(def.Id) : 0;
            }

            public bool TryConsume(string itemId, int n)
            {
                ItemDef def = Find(itemId);
                return def != null && VehicleInventory.Instance.ServerRemoveFromVehicle(def.Id, n);
            }

            public int Add(string itemId, int n)
            {
                ItemDef def = Find(itemId);
                return def != null && VehicleInventory.Instance.ServerAddToVehicle(def.Id, n) ? n : 0;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            VehicleSource = null;
            Dev.Reset();
        }

        /// <summary>The vehicle's shared stash, whatever the distance; null with a note when there is no car and this is not a dev / test run.</summary>
        public static IMaterialSource For(Vector3 playerPosition, out string note)
        {
            note = null;
            NetworkedVehicle nearest = null;
            float best = float.MaxValue;
            foreach (NetworkedVehicle v in NetworkedVehicle.All)
            {
                if (v == null) continue;
                float d = Vector3.Distance(v.transform.position, playerPosition);
                if (d < best) { best = d; nearest = v; }
            }

            if (nearest == null) return Fallback(out note); // no car: only dev / test runs get a stand-in stock
            // Materials are the vehicle's shared stash wherever the builder stands (owner): the old "stay within N m of the car" rule is gone; <paramref name="range"/> is ignored.
            IMaterialSource source = VehicleSource != null ? VehicleSource(nearest) : null;
            if (source == null && VehicleInventory.Instance != null && VehicleInventory.Instance.IsServerStarted) source = Stash;
            return source ?? Fallback(out note);
        }

        private static IMaterialSource Fallback(out string note)
        {
            note = BuildBridge.DevIgnoreRange ? null : "The car's stash is not available";
            return BuildBridge.DevIgnoreRange ? Dev : null; // never free unlimited materials in a real run
        }

        private sealed class DevStock : IMaterialSource
        {
            private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

            public DevStock() => Reset();

            public void Reset()
            {
                _counts.Clear();
                foreach (string id in new[] { BuildItems.Plank, BuildItems.LongPlank, BuildItems.Log, BuildItems.Rope, BuildItems.ScrapMetal, BuildItems.NailsBolts, BuildItems.Tyre, BuildItems.Barrel, BuildItems.Tarp, BuildItems.Sandbag, BuildItems.VineRope })
                    _counts[id] = 40;
            }

            public int Count(string itemId) => _counts.TryGetValue(itemId, out int n) ? n : 0;

            public bool TryConsume(string itemId, int n)
            {
                if (Count(itemId) < n) return false;
                _counts[itemId] -= n;
                return true;
            }

            public int Add(string itemId, int n)
            {
                _counts[itemId] = Count(itemId) + n;
                return n;
            }
        }
    }
}
