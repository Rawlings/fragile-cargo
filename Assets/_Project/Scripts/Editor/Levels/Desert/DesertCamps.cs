using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// The three desert camps (workstream B, 2026-12-13): Nomad Camp (Control[6]), Railway Halt (Control[11]), Canyon Camp (Control[17]). Each is laid out in the road's local frame
    /// (along = travel direction, lat = right of the road) from a fixed table: big silhouette pieces (tents, hut, water tower, ruined arch, stalls) 12-20 m off the road axis so they
    /// read from 100 m, with small reused Own props clustered around them. Never within 9.5 m of the road centre; only the hut, the tower and the arch get static mesh colliders.
    /// Models: Tools/blender/props_oasis.py plus the existing Own_Prop_* camp/cargo/barrel models.
    /// </summary>
    public static class DesertCamps
    {
        // name, along, lat, yaw mode (0 = face the road, 1 = parallel to the road, 2 = random), scale, collider
        private struct P { public string N; public float A, L; public int Y; public float S; public bool C; public P(string n, float a, float l, int y, float s, bool c = false) { N = n; A = a; L = l; Y = y; S = s; C = c; } }

        private static readonly P[] Nomad =
        {
            new P("Own_Desert_Tent_01", 6f, 15f, 0, 1.25f), new P("Own_Desert_Tent_01", -12f, -17f, 0, 1.1f), new P("Own_Prop_FireBarrel_01", 2f, 10.5f, 2, 1.3f),
            new P("Own_Prop_Bench_01", 5.5f, 10.8f, 1, 1.4f), new P("Own_Prop_Stool_01", 2.5f, 12.5f, 2, 1.4f), new P("Own_Prop_Stool_01", -0.5f, 12.2f, 2, 1.4f),
            new P("Own_Prop_Barrel_Wood_01", -5f, 11f, 2, 1.4f), new P("Own_Prop_Crate_01", -7f, 11.5f, 2, 1.4f), new P("Own_Prop_Jerrycan_01", -2f, -11f, 2, 1.5f),
            new P("Own_Prop_Jerrycan_01", -3.2f, -11.4f, 2, 1.5f), new P("Own_Prop_Sack_Stack_01", 1f, -12f, 2, 1.4f), new P("Own_Prop_RopeCoil_01", 9f, 11.5f, 2, 1.4f),
            new P("Own_Prop_TarpFold_01", -9f, -11.5f, 2, 1.3f), new P("Own_Desert_DeadTree_01", 14f, -22f, 2, 1.2f), new P("Own_Desert_Skull_01", 4f, -14f, 2, 1.6f),
            new P("Own_Desert_Brazier_01", 4.5f, 12.5f, 2, 1.4f), new P("Own_Desert_Laundry_01", -6f, -22f, 0, 1.3f), new P("Own_Desert_Saddles_01", 8f, 13.5f, 2, 1.3f),
            new P("Own_Desert_Well_01", -15f, 14f, 2, 1.3f, true), new P("Own_Desert_Tent_01", 18f, -16f, 0, 1.2f), new P("Own_Desert_Tent_01", 16f, 17f, 0, 1.15f),
            new P("Own_Desert_Stall_01", -16f, -15f, 0, 1.3f), new P("Own_Desert_SandBoards_01", -9f, 13.5f, 1, 1.5f), new P("Own_Desert_SandBoards_01", -10.2f, 13.8f, 1, 1.5f),
            new P("Own_Desert_Brazier_01", 20f, -12f, 2, 1.5f), new P("Own_Prop_Barrel_Wood_01", 19f, 13f, 2, 1.4f), new P("Own_Prop_Crate_02", 20.2f, 13.4f, 2, 1.4f), new P("Own_Prop_Crate_01", 19.5f, 14.4f, 2, 1.4f),
        };
        private static readonly P[] Halt =
        {
            new P("Own_Desert_RuinArch_01", 4f, 17f, 1, 1.15f, true), new P("Own_Desert_Pillar_01", -9f, 15f, 2, 1.2f), new P("Own_Desert_Pillar_01", 14f, -15f, 2, 1.0f),
            new P("Own_Desert_RailBit_01", -6f, -13f, 1, 1.1f), new P("Own_Desert_RailBit_01", 2f, -13f, 1, 1.1f), new P("Own_Desert_RailBit_01", 10f, -13f, 1, 1.1f),
            new P("Own_Prop_PlankPile_01", -3f, 12f, 1, 1.5f), new P("Own_Prop_Barrel_Metal_01", 11f, 12f, 2, 1.4f), new P("Own_Prop_Barrel_Metal_02", 12.5f, 12.8f, 2, 1.4f),
            new P("Own_Prop_Crate_02", 9.5f, 13.2f, 2, 1.4f), new P("Own_Prop_TyreStack_01", -12f, -12f, 2, 1.3f), new P("Own_Desert_Boulder_02", -16f, 17f, 2, 1.8f),
            new P("Own_Desert_Tumbleweed_01", 6f, -18f, 2, 1.5f),
            new P("Own_Desert_Locomotive_01", 0f, -22f, 1, 1.35f, true), new P("Own_Desert_WagonBox_01", -13f, -22f, 1, 1.35f, true), new P("Own_Desert_WagonOpen_01", -26f, -23f, 1, 1.35f, true),
            new P("Own_Desert_RailBit_01", 10f, -22f, 1, 1.35f), new P("Own_Desert_RailBit_01", 17f, -22f, 1, 1.35f), new P("Own_Desert_Signal_01", 12f, 12f, 2, 1.4f),
            new P("Own_Desert_Brazier_01", 5f, 11f, 2, 1.5f), new P("Own_Desert_Well_01", 16f, 15f, 2, 1.3f, true), new P("Own_Desert_Laundry_01", -22f, 14f, 0, 1.3f),
            new P("Own_Desert_SandBoards_01", -5f, 13f, 1, 1.5f), new P("Own_Desert_SandBoards_01", -6.2f, 13.2f, 1, 1.5f), new P("Own_Prop_TyreStack_01", -14f, 13f, 2, 1.4f), new P("Own_Desert_Stall_02", 22f, 14f, 0, 1.3f),
        };
        private static readonly P[] Canyon =
        {
            new P("Own_Desert_WaterTower_01", 2f, 19f, 2, 1.3f, true), new P("Own_Desert_MudHut_01", -6f, -17f, 0, 1.3f, true), new P("Own_Desert_Stall_01", 13f, -14.5f, 0, 1.3f),
            new P("Own_Prop_Barrel_Metal_01", 6.5f, 14f, 2, 1.4f), new P("Own_Prop_Barrel_Metal_02", 7.7f, 15f, 2, 1.4f), new P("Own_Prop_Barrel_Metal_03", 5.5f, 15.5f, 2, 1.4f),
            new P("Own_Prop_Jerrycan_01", -3f, 12.5f, 2, 1.5f), new P("Own_Prop_Jerrycan_01", -4.2f, 12.9f, 2, 1.5f), new P("Own_Prop_PalletLoad_01", -9f, 13f, 2, 1.2f),
            new P("Own_Prop_FireBarrel_01", -1f, -12f, 2, 1.3f), new P("Own_Prop_Table_01", 4f, -11.5f, 1, 1.4f), new P("Own_Prop_Bench_01", 6.5f, -11.5f, 1, 1.4f),
            new P("Own_Prop_TarpFold_01", 10f, 12.5f, 2, 1.3f), new P("Own_Desert_Boulder_01", 14f, 16f, 2, 1.8f),
            new P("Own_Desert_Brazier_01", 0f, 11f, 2, 1.6f), new P("Own_Desert_Well_01", 20f, -15f, 2, 1.3f, true), new P("Own_Desert_Laundry_01", -12f, -22f, 0, 1.3f), new P("Own_Desert_Saddles_01", 8f, -13f, 2, 1.3f),
            new P("Own_Desert_Tent_01", 12f, -20f, 0, 1.25f), new P("Own_Desert_Tent_01", -20f, 15f, 0, 1.2f), new P("Own_Desert_Signal_01", -16f, -13f, 2, 1.4f), new P("Own_Desert_Brazier_01", 24f, 12f, 2, 1.6f),
            new P("Own_Desert_SandBoards_01", 9f, 13.5f, 1, 1.5f), new P("Own_Desert_SandBoards_01", 10.2f, 13.8f, 1, 1.5f), new P("Own_Prop_Crate_01", -7f, 13f, 2, 1.4f), new P("Own_Prop_Crate_02", -8f, 13.4f, 2, 1.4f),
        };

        /// <summary>The camp's package pile (positions come from <see cref="PilePlacement"/> on ILevel, the same rule as the Amazon): two pallets under the 2 x 2 block of boxes the host spawns here, 5 m off the road.</summary>
        private static void PackagePile(Transform group, int camp, Vector2 dir)
        {
            int first = PickupTuning.FirstOfCamp(camp), n = PickupTuning.PerCamp[camp];
            var centre = Vector3.zero;
            int used = 0;
            for (int k = 0; k < n; k++)
            {
                if (first + k == PilePlacement.StarterPackage) continue; // the starter box lies beside the spawn rig, not at the camp
                centre += PilePlacement.SlotPosition(DesertLevel.Instance, first + k);
                used++;
            }

            centre /= Mathf.Max(1, used);
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            Vector2 along = dir;
            foreach (float off in new[] { -2.4f, 2.4f })
                DesertPlace.Put("Own_Prop_Pallet_01", group, centre.x + along.x * off, centre.z + along.y * off, yaw, 2.2f, 0.6f, 0.05f, false);
        }

        public static void Build(Transform root)
        {
            var camps = new GameObject("DesertCamps").transform; camps.SetParent(root, false);
            var rng = new System.Random(20261215);
            P[][] tables = { Nomad, Halt, Canyon };
            for (int c = 0; c < DesertLayout.CheckpointIndex.Length; c++)
            {
                Vector3 ctrl = DesertLayout.Control[DesertLayout.CheckpointIndex[c]];
                var center = new Vector2(ctrl.x, ctrl.z);
                var group = new GameObject(DesertLayout.CheckpointNames[c]).transform; group.SetParent(camps, false);
                Vector2 dir = DesertPlace.TrackDir(center, out Vector2 on);
                Vector2 right = new Vector2(dir.y, -dir.x);
                int placed = 0, skipped = 0;
                foreach (P p in tables[c])
                {
                    Vector2 pos = on + dir * p.A + right * p.L + new Vector2((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f) * 0.8f;
                    if (!DesertPlace.OffRoad(pos, 9.5f)) { skipped++; continue; }
                    float roadYaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                    float yaw = p.Y == 0 ? DesertPlace.YawToward(pos, pos - right * p.L) : p.Y == 1 ? roadYaw : (float)rng.NextDouble() * 360f;
                    float big = p.S > 1.15f && p.N.Contains("Desert") ? 2.5f : 0.6f;
                    GameObject go = DesertPlace.Put(p.N, group, pos.x, pos.y, yaw, p.S, big, 0.04f, p.C);
                    if (go != null) placed++; else skipped++;
                }
                PackagePile(group, c, dir);
                Debug.Log("[DesertCamps] " + DesertLayout.CheckpointNames[c] + ": placed " + placed + ", skipped " + skipped);
            }
        }
    }
}
