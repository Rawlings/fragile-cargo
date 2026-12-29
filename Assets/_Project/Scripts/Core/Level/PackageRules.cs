using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// Tunables and pure maths of the physical packages (one place, no magic numbers in components). Ten boxes lie in piles at the three camps
    /// (<see cref="PerCamp"/>); a player on foot carries one at a time to the trailer and loads it onto the deck; the goal accepts the delivery
    /// only when all of them rest on the deck.
    /// </summary>
    public static class PickupTuning
    {
        /// <summary>Packages in the level; every one has to be on the trailer at the goal.</summary>
        public const int Total = 10;

        /// <summary>Packages per camp (Village, Sawmill, River Camp); sums to <see cref="Total"/>.</summary>
        public static readonly int[] PerCamp = { 3, 4, 3 };

        /// <summary>Which side of the track each pile stands on (+1 right of travel, -1 left): the side of the camp's pallet (matches <c>AmazonSettlements.PileLateral</c>).</summary>
        public static readonly int[] PileSide = { 1, -1, 1 };

        /// <summary>Lateral distance (m) of the physical pile from the track centre line: just off the road, between the track and the camp's pallet.</summary>
        public const float PileLateral = 5.0f;

        /// <summary>Package box size (m); the collider and the art (PackageArt.PackageSize) use it.</summary>
        public static readonly Vector3 BoxSize = new Vector3(0.58f, 0.45f, 0.58f);

        /// <summary>Where the carried box centre sits, in the carrier's local space: against the chest, near enough that a rider's arms (~0.5 m) wrap its sides with bent elbows. The carry animations are solved against this exact value (Tools/blender/make_rider_anims.py parses it). The carried box has no collider, so this only moves where it is drawn.</summary>
        public static readonly Vector3 CarryOffset = new Vector3(0f, 1.15f, 0.45f);

        /// <summary>Package mass (kg); the prefab and the impact scale below use it.</summary>
        public const float BoxMass = 6f;

        /// <summary>
        /// The trailer starts empty: the cargo's damage ledger (<c>Crate</c>) only feels packages that rest on the deck. A package impact (N*s) is multiplied by this before it
        /// reaches the ledger so a hard knock to a 6 kg box costs about what it cost the old 80 kg crate.
        /// </summary>
        public const float LedgerImpulseScale = 10f;

        /// <summary>A package can be picked up from this far (m, on the ground plane) and this far vertically.</summary>
        public const float ReachRange = 2.3f;
        public const float ReachHeight = 2.2f;

        /// <summary>The carrier must be within this distance (m) of the trailer deck to load; the host allows a little more than the client's prompt.</summary>
        public const float LoadRange = 3f;

        /// <summary>Walking speed multiplier while carrying (no sprint, no jump).</summary>
        public const float CarrySpeedScale = 0.6f;

        /// <summary>A package that is lost (water, gorge, off the map) comes back at its camp pile after this many seconds.</summary>
        public const float RespawnSeconds = 20f;

        /// <summary>A package counts as loaded only after resting on the deck this long (s); leaving the deck un-counts it at once.</summary>
        public const float DeckSettleSeconds = 0.5f;

        /// <summary>The host re-checks deck and lost state this often (s).</summary>
        public const float CheckInterval = 0.2f;

        /// <summary>Lost when below this height (m), or this far (m) below the nearest track point (the elevated route over a gorge).</summary>
        public const float KillY = -6f;
        public const float KillBelowTrack = 9f;

        /// <summary>Test hooks (<c>-autoload</c>): a car this slow (m/s) for this long (s) inside the camp's pickup radius gets that camp's packages loaded by the host.</summary>
        public const float MaxSpeed = 3f;
        public const float DwellSeconds = 1.5f;
        public const float MaxHeightDelta = 12f;

        /// <summary>How often (s) the host repeats the 'need N more packages' message while the rig sits in the goal.</summary>
        public const float BlockedMessageSeconds = 4f;

        public static int CampOf(int package)
        {
            int rest = package;
            for (int c = 0; c < PerCamp.Length; c++)
            {
                if (rest < PerCamp[c]) return c;
                rest -= PerCamp[c];
            }

            return PerCamp.Length - 1;
        }

        public static int FirstOfCamp(int camp)
        {
            int first = 0;
            for (int c = 0; c < camp && c < PerCamp.Length; c++) first += PerCamp[c];
            return first;
        }
    }

    /// <summary>
    /// Where packages sit on the trailer deck, in the space of the trailer's <c>LoadDeck</c> transform (origin on the deck surface, centred on the free part of the deck
    /// behind the crate; see <c>NetworkedTrailer.LoadDeck</c>, 2 x 2 m). Pure maths.
    /// </summary>
    public static class DeckMath
    {
        /// <summary>Half extents of the counted area (x = across, z = along) in LoadDeck space: the whole 2 x 4 m cage floor plus a little slack so a box nudged sideways still counts. The surface is y = 0.</summary>
        public const float HalfX = 1.1f, HalfZ = 2.1f, TopY = 0f;

        /// <summary>Slots: three columns by four rows (12), centre-to-centre 0.66 m so 0.58 m boxes do not overlap and the outer ones clear the 2 m wide cage; rear row first.</summary>
        public static readonly Vector3[] Slots =
        {
            new Vector3(-0.66f, 0f, -0.99f), new Vector3(0f, 0f, -0.99f), new Vector3(0.66f, 0f, -0.99f),
            new Vector3(-0.66f, 0f, -0.33f), new Vector3(0f, 0f, -0.33f), new Vector3(0.66f, 0f, -0.33f),
            new Vector3(-0.66f, 0f, 0.33f), new Vector3(0f, 0f, 0.33f), new Vector3(0.66f, 0f, 0.33f),
            new Vector3(-0.66f, 0f, 0.99f), new Vector3(0f, 0f, 0.99f), new Vector3(0.66f, 0f, 0.99f),
        };

        /// <summary>Is a point (LoadDeck space) on or just above the deck? <paramref name="margin"/> widens the area (used for the 'left the deck' side of the hysteresis).</summary>
        public static bool OnDeck(Vector3 local, float margin)
        {
            return Mathf.Abs(local.x) <= HalfX + margin && Mathf.Abs(local.z) <= HalfZ + margin && local.y >= TopY - 0.15f - margin && local.y <= TopY + 1.1f;
        }

        /// <summary>Slot centre (LoadDeck space) for a package resting at the given slot: half a package above the deck.</summary>
        public static Vector3 SlotCentre(int slot, float packageHeight)
        {
            Vector3 s = Slots[Mathf.Clamp(slot, 0, Slots.Length - 1)];
            return new Vector3(s.x, TopY + packageHeight * 0.5f + s.y + 0.01f, s.z);
        }

        /// <summary>Horizontal distance from a point (LoadDeck space) to the deck rectangle (0 when above it).</summary>
        public static float DistanceToDeck(Vector3 local)
        {
            float dx = Mathf.Max(Mathf.Abs(local.x) - HalfX, 0f), dz = Mathf.Max(Mathf.Abs(local.z) - HalfZ, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>First slot (in order) with no package within 0.3 m horizontally / 0.25 m vertically; the last slot when all are taken.</summary>
        public static int FreeSlot(System.Collections.Generic.IList<Vector3> occupiedLocal, float packageHeight)
        {
            for (int s = 0; s < Slots.Length; s++)
            {
                Vector3 c = SlotCentre(s, packageHeight);
                bool taken = false;
                for (int i = 0; i < occupiedLocal.Count && !taken; i++)
                {
                    Vector3 d = occupiedLocal[i] - c;
                    taken = new Vector2(d.x, d.z).sqrMagnitude < 0.16f && Mathf.Abs(d.y) < 0.3f;
                }

                if (!taken) return s;
            }

            return Slots.Length - 1;
        }
    }

    /// <summary>Which packages are on the trailer deck right now (bit per package index). Pure data, no engine objects.</summary>
    public struct PackageCounter
    {
        public int Mask;

        public int Count
        {
            get
            {
                int n = 0;
                for (int m = Mask; m != 0; m &= m - 1) n++;
                return n;
            }
        }

        public bool Has(int package) => package >= 0 && package < PickupTuning.Total && (Mask & (1 << package)) != 0;

        /// <summary>Marks a package as on / off the deck; false when out of range or nothing changed.</summary>
        public bool Set(int package, bool onDeck)
        {
            if (package < 0 || package >= PickupTuning.Total || Has(package) == onDeck) return false;
            if (onDeck) Mask |= 1 << package;
            else Mask &= ~(1 << package);
            return true;
        }

        /// <summary>Packages still missing from the deck.</summary>
        public int Missing => PickupTuning.Total - Count;

        /// <summary>The gated-delivery rule: the goal accepts the run only once every package is on the trailer.</summary>
        public bool CanDeliver => Count >= PickupTuning.Total;

        public void Reset() => Mask = 0;
    }

    /// <summary>Dwell clock of the <c>-autoload</c> test hook: the car has to stay inside the radius, slowly, long enough.</summary>
    public struct PickupDwell
    {
        public float Seconds;

        /// <summary>Advances one step; returns true on the step the dwell completes. Leaving or driving too fast restarts the clock.</summary>
        public bool Step(bool inside, float speed, float dt)
        {
            if (!inside || speed >= PickupTuning.MaxSpeed)
            {
                Seconds = 0f;
                return false;
            }

            Seconds += dt;
            if (Seconds < PickupTuning.DwellSeconds) return false;
            Seconds = 0f;
            return true;
        }
    }

    /// <summary>Where the physical piles stand (derived from the layout, no scene data needed) and the pure objective choice.</summary>
    public static class PilePlacement
    {
        /// <summary>Offsets (lateral further from the track, along the track) of each package within its pile: a tidy 2 x 2 block.</summary>
        private static readonly Vector2[] Offsets = { new Vector2(0f, -0.75f), new Vector2(0f, 0.75f), new Vector2(0f, -2.25f), new Vector2(0f, 2.25f) };

        /// <summary>World x/z (y = the checkpoint's height) where a package starts, beside the track at its camp.</summary>
        public static Vector3 SlotPosition(int package) => SlotPosition(LevelContext.Current, package);

        public static Vector3 SlotPosition(ILevel level, int package)
        {
            if (package == StarterPackage) return StarterPosition(level);
            int camp = PickupTuning.CampOf(package);
            int k = package - PickupTuning.FirstOfCamp(camp);
            Vector3 cp = level.Checkpoints[camp];
            Vector2 tangent = Vector2.up;
            if (level.NearestTrack(new Vector2(cp.x, cp.z), 40f, out _, out int i))
            {
                int a = Mathf.Max(i - 1, 0), b = Mathf.Min(i + 1, level.Track.Length - 1);
                Vector2 d = level.Track[b] - level.Track[a];
                if (d.sqrMagnitude > 1e-4f) tangent = d.normalized;
            }

            Vector2 right = new Vector2(tangent.y, -tangent.x);
            float side = PickupTuning.PileSide[camp];
            Vector2 o = Offsets[k % Offsets.Length];
            Vector2 p = new Vector2(cp.x, cp.z) + right * side * (PickupTuning.PileLateral + o.x) + tangent * o.y;
            return new Vector3(p.x, cp.y, p.y);
        }

        /// <summary>Package 0 is the starter: it lies beside the spawn rig (not at the Village), the first thing a new player picks up and stows.</summary>
        public const int StarterPackage = 0;

        /// <summary>World x/z beside the left of the trailer at the start (Base Camp frame: 4.3 m left of the bus line, 8.5 m behind the bus origin). y = Base Camp height; the host snaps it to the terrain.</summary>
        public static Vector3 StarterPosition() => StarterPosition(LevelContext.Current);

        public static Vector3 StarterPosition(ILevel level)
        {
            Vector2 d = (level.Track[12] - level.Track[0]).normalized;
            Vector2 fwd = d.sqrMagnitude > 1e-6f ? d : Vector2.up;
            Vector2 right = new Vector2(fwd.y, -fwd.x);
            Vector2 c = new Vector2(level.BaseCamp.x, level.BaseCamp.z);
            Vector2 p = c - right * 4.3f - fwd * 8.5f;
            return new Vector3(p.x, level.BaseCamp.y, p.y);
        }

        /// <summary>Is a point below the ground the players can reach (water, gorge, off the map)? <paramref name="packagePos"/> is in world space.</summary>
        public static bool IsLost(Vector3 packagePos) => IsLost(LevelContext.Current, packagePos);

        public static bool IsLost(ILevel level, Vector3 packagePos)
        {
            if (packagePos.y < PickupTuning.KillY) return true;
            if (!level.NearestTrack(new Vector2(packagePos.x, packagePos.z), 60f, out _, out int i)) return false;
            return packagePos.y < level.TrackElev[i] - PickupTuning.KillBelowTrack;
        }
    }
}

namespace FragileCargo.Core.Level
{
    /// <summary>Picks the objective marker's target (pure, testable).</summary>
    public static class ObjectiveMath
    {
        /// <summary>Index of the camp that still has a package not on the deck and is closest to <paramref name="from"/> on the ground plane; -1 when the deck is full.</summary>
        public static int NearestMissing(int mask, UnityEngine.Vector3 from) => NearestMissing(LevelContext.Current, mask, from);

        public static int NearestMissing(ILevel level, int mask, UnityEngine.Vector3 from)
        {
            Vector3[] camps = level.Checkpoints;
            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < camps.Length; i++)
            {
                int first = PickupTuning.FirstOfCamp(i);
                bool missing = false;
                for (int k = 0; k < PickupTuning.PerCamp[i]; k++) missing |= (mask & (1 << (first + k))) == 0;
                if (!missing) continue;
                float dx = camps[i].x - from.x, dz = camps[i].z - from.z;
                float sq = dx * dx + dz * dz;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }

            return best;
        }
    }
}
