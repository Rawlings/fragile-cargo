using FragileCargo.Core.Level;
using FragileCargo.Core.Mounts;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// The desert's part of the loot placement (rules shared with the Amazon via Levels/Shared/LevelLoot.cs): camp stockpiles come from the shared camp pass, this adds
    /// caches beside the track every 70-120 m (sand boards = planks, dead timber = logs, rope, scrap, tyres, barrels, tarps), big building stacks at both approaches of the
    /// dry wadi (Control[9]), the rail viaduct, the dune sea and the canyon switchbacks, and the seven mounts spread by track fraction. Seeded, ground-snapped on ILevel.HeightAt,
    /// never inside the road corridor (TryAdd).
    /// </summary>
    public static partial class LevelLoot
    {
        private static readonly int[] DesertExtras = { LootCatalog.Barrel, LootCatalog.Tyre, LootCatalog.Tarp, LootCatalog.GasCan, LootCatalog.Pipe, LootCatalog.Crate, LootCatalog.Wheel,
            LootCatalog.Cable, LootCatalog.ToolKit, LootCatalog.Canvas, LootCatalog.Sandbag };
        private static readonly int[] DesertBag = { LootCatalog.Plank, LootCatalog.Log, LootCatalog.Rope, LootCatalog.ScrapMetal, LootCatalog.Tyre, LootCatalog.Barrel, LootCatalog.Tarp,
            LootCatalog.Canvas, LootCatalog.Pipe, LootCatalog.GasCan, LootCatalog.LongPlank, LootCatalog.NailsBolts, LootCatalog.Crate, LootCatalog.Cable };

        private static int RandomBag() => DesertBag[_rng.Next(DesertBag.Length)];

        private static float ControlArc(int i) => ArcOf(DesertLayout.Control[i].x, DesertLayout.Control[i].z);

        private static void PlaceDesert()
        {
            int camps0 = _specs.Count;

            // ---- caches beside the track: two or three piles of mixed materials every 70-120 m, alternating sides
            int side = 1;
            for (float s = 90f; s < _level.TrackLength - 80f; s += R(70f, 120f))
            {
                side = -side;
                TryAdd(s, side * R(8.5f, 13f), RandomBag(), 0, LootKind.Supply, 8f, 5f);
                TryAdd(s + R(4f, 12f), side * R(9f, 14f), RandomBag(), 0, LootKind.Supply, 8f, 5f);
                if (_rng.Next(3) == 0) TryAdd(s + R(-10f, 10f), -side * R(9f, 14f), RandomBag(), 0, LootKind.Bonus, 8f, 5f);
            }

            // ---- big building stacks where the route asks for a build: both approaches of the dry wadi (Control[9]), the viaduct (13), switchbacks (15), the dune sea (4, 5)
            // the open-ground beats (DesertBeats): boards/logs/rope BEFORE every drift zone, at the foot of the dune wall (run-up ramp + winch kit) and at the canyon ledge (ramp)
            for (int d = 0; d < DesertLayout.DriftStart.Length - 1; d++)
            {
                Stack(DesertLayout.DriftStart[d], -34f, 40, 28, 20, 14);
                Stack(DesertLayout.DriftStart[d], 12f, 24, 16, 12, 8);
            }

            Stack(DesertLayout.WallArc - DesertBeats.WallRun - 60f, -30f, 40, 34, 24, 18); // dune wall: planks for a switchback/ramp, rope for the winch
            Stack(DesertLayout.WallArc - DesertBeats.WallRun - 60f, 14f, 24, 20, 16, 12);
            Stack(DesertLayout.LedgeArc - 45f, -30f, 36, 30, 24, 14);                      // canyon ledge: a plank/log ramp
            Stack(DesertLayout.LedgeArc - 45f, 14f, 20, 18, 12, 8);
            Stack(DesertLayout.TempleLedgeArc - 45f, -30f, 36, 30, 24, 14);                  // sunken city temple steps: a ramp
            Stack(DesertLayout.TempleLedgeArc - 45f, 14f, 20, 18, 12, 8);
            for (int d = 0; d < DesertLayout.SaltDriftStart.Length; d++) { Stack(DesertLayout.SaltDriftStart[d] - 30f, -34f, 40, 28, 20, 14); Stack(DesertLayout.SaltDriftStart[d] - 30f, 12f, 24, 16, 12, 8); }
            Stack(ControlArc(13), -45f, 20, 18, 12, 8);
            Stack(ControlArc(15), -45f, 16, 14, 10, 8);
            Stack(CanyonSetPieces.ChasmArc - 75f, -20f, 24, 18, 16, 10);                    // canyon chasm: planks to carry to the lip anchors
            Stack(CanyonSetPieces.BridgeArc - 70f, -20f, 30, 20, 20, 10);                   // crumbling ledge bridge: two spans, so two planks plus spares
            Stack(ControlArc(4), -40f, 18, 14, 8, 8);
            Stack(ControlArc(5), 30f, 14, 12, 8, 8);

            // ---- mounts by track fraction, in the order they pay off (sand kit and chains before the dunes, winch before the wadi, lamps for the canyon)
            float len = _level.TrackLength;
            PlaceMount(MountId.TyreChains, ControlArc(3) - 30f, new[] { 7.8f, -7.8f, 10f });
            PlaceMount(MountId.MudKit, ControlArc(4), new[] { -9f, 9f, 13f, -13f });
            PlaceMount(MountId.RoofBox, len * 0.30f, new[] { -8f, 8f, 11f });
            PlaceMount(MountId.Winch, ControlArc(9) - 140f, new[] { 8f, -8f, 11f });
            PlaceMount(MountId.BullBar, ControlArc(12), new[] { -8f, 8f, 11f });
            PlaceMount(MountId.LampBar, ControlArc(14) - 20f, new[] { 8f, -8f, 11f });
            PlaceMount(MountId.Beacon, len * 0.62f, new[] { 27f, -27f, 31f, -31f, 23f, -23f }); // hidden: a detour off the road
            Debug.Log("[LOOT] desert: " + (_specs.Count - camps0) + " piles beyond the camp stockpiles");
        }

        /// <summary>Three-pile supply stack (planks, logs/long planks, rope + extra) on both sides of the road at arc s (+ offset); counts are the big tier.</summary>
        private static void Stack(float s, float offset, int planks, int logs, int longPlanks, int rope)
        {
            float at = s + offset, sd = SideOf(at, 3);
            TryAdd(at, 8.6f * sd, LootCatalog.Plank, planks, LootKind.Supply, 2f, 3f);
            TryAdd(at - 3.5f, 8.8f * sd, LootCatalog.Log, logs, LootKind.Supply, 2f, 3f);
            TryAdd(at - 7f, 8.6f * sd, LootCatalog.LongPlank, longPlanks, LootKind.Supply, 2f, 3f);
            TryAdd(at + 1f, -8.8f * sd, LootCatalog.Rope, rope, LootKind.Supply, 2f, 3f);
            TryAdd(at - 3f, -9f * sd, LootCatalog.Plank, planks / 2, LootKind.Supply, 2f, 3f);
        }

    }
}
