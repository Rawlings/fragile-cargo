using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Camp set dressing with our own Blender props (Tools/blender/props_camp.py -> Art/Own/Camp): benches, tables, buckets, tools, lanterns, boat gear and dock
    /// furniture, grouped so each camp tells what happens there. Lives under a "Decor*" root so the collider pass skips it (visual only).
    /// </summary>
    public static partial class AmazonSettlements
    {
        private static Transform _props;

        private static void BuildCampProps()
        {
            _props = new GameObject("DecorCampProps").transform;
            _props.SetParent(_root, false);
            BaseCampProps();
            VillageProps();
            SawmillProps();
            RiverCampProps();
            DockProps();
            BuildCampLife();
        }

        /// <summary>Own prop at track-frame (lat, fwd), turned by <paramref name="yaw"/> degrees on top of the track direction (or facing the track / a point).</summary>
        private static GameObject CP(string id, Frame f, float lat, float fwd, float yaw, float scale = 1f) =>
            Prop(_props, "Own_Prop_" + id, P(f, lat, fwd), yaw, scale);

        private static float Toward(Frame f, float lat, float fwd, float tLat, float tFwd) => YawOf(XZ(f, tLat, tFwd) - XZ(f, lat, fwd));

        private static void BaseCampProps()
        {
            Frame f = FrameAt(1f);
            float tr = YawOf(f.T);
            // camp kitchen between the tents and the fire: table, two stools, bucket and a water can
            CP("Table_01", f, -18.6f, -3.6f, Toward(f, -18.6f, -3.6f, -15f, -7f) + 90f);
            CP("Stool_01", f, -17.2f, -1.9f, 20f);
            CP("Stool_01", f, -16.4f, -4.4f, 70f);
            CP("Bucket_01", f, -19.8f, -6.2f, 0f);
            CP("Jerrycan_01", f, -19.2f, -6.5f, 25f);
            CP("Jerrycan_01", f, -18.6f, -6.2f, -40f);
            // wood corner by the last tent: chopping block, sawhorse, tool rack
            CP("ChoppingBlock_01", f, -17f, -13.4f, 30f);
            CP("Sawhorse_01", f, -17.2f, -17.5f, Toward(f, -17.2f, -17.5f, -15f, -7f) + 90f);
            CP("ToolRack_01", f, -26.5f, -4.8f, FaceTrack(f, -26.5f) + 90f);
            // lanterns at the tent doors
            CP("Lantern_01", f, -20.6f, -1.0f, 0f);
            CP("Lantern_01", f, -21.4f, -9.2f, 0f);
            CP("Lantern_01", f, -19.4f, -13.5f, 0f);
            // loading side: planks waiting, a barrow of sacks, a rope coil by the trailer
            CP("PlankPile_01", f, 17f, -7f, tr + 90f);
            CP("Wheelbarrow_01", f, 4.2f, -16.2f, tr + 200f);
            CP("RopeCoil_01", f, 4.2f, -3.6f, 30f);
            CP("Bench_01", f, 10.2f, -7.5f, tr + 90f);
            ApronYard(f);
        }

        private static void VillageProps()
        {
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[0]);
            float tr = YawOf(f.T);
            // drying fish: crates under the racks, a bucket for the offcuts
            CP("FishCrate_01", f, -10.9f, 1.8f, tr + 90f);
            CP("FishCrate_01", f, -10.9f, 2.8f, tr + 100f);
            CP("Bucket_01", f, -8.0f, 2.6f, 0f);
            // porch life: stools and a bench at the huts, lanterns by the doors
            CP("Bench_01", f, -9.6f, 7.2f, tr + 90f);
            CP("Stool_01", f, -9.0f, 4.9f, 10f);
            CP("Lantern_01", f, -9.8f, 5.4f, 0f);
            CP("Stool_01", f, -10.0f, -6.4f, 30f);
            CP("Lantern_01", f, -10.6f, -5.2f, 0f);
            CP("Table_01", f, 10.8f, 11.2f, tr + 90f);
            CP("Stool_01", f, 10.9f, 9.7f, 0f);
            CP("Stool_01", f, 10.9f, 12.8f, 40f);
            CP("Jerrycan_01", f, 11.6f, -5.4f, 20f);
            CP("Bucket_01", f, 11.8f, -6.0f, 0f);
            // chopping corner behind the huts, a barrow by the barrels
            CP("ChoppingBlock_01", f, -17.8f, 6.6f, 70f);
            CP("Sawhorse_01", f, -18.2f, 3.6f, tr + 60f);
            CP("Wheelbarrow_01", f, -12.4f, 14.6f, tr + 80f);
            // boats pulled ashore: bollard and coil, oars laid beside them
            CP("Bollard_01", f, -10.8f, -11.2f, 0f);
            CP("RopeCoil_01", f, -9.7f, -11.9f, 40f);
            CP("Oars_01", f, -11.8f, -16.6f, tr + 82f);
        }

        private static void SawmillProps()
        {
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[1]);
            float tr = YawOf(f.T);
            // cutting yard in front of the shed: two sawhorses with a plank across, tool rack, a plank pile
            CP("Sawhorse_01", f, 10.3f, 9.8f, tr + 90f);
            CP("Sawhorse_01", f, 10.3f, 7.4f, tr + 84f);
            CP("ToolRack_01", f, 11.2f, -0.4f, FaceTrack(f, 11.2f) + 90f);
            CP("PlankPile_01", f, 21.5f, -13.5f, tr + 92f);
            CP("Bucket_01", f, 9.2f, 3.2f, 0f);
            CP("Jerrycan_01", f, 9.0f, 2.5f, 30f);
            CP("Lantern_01", f, 12.0f, 3.4f, 0f);
            // woodcutters' camp: block with an axe, barrow, bench by the tent
            CP("ChoppingBlock_01", f, -10.6f, 6.4f, 200f);
            CP("Wheelbarrow_01", f, -11.8f, 3.6f, tr + 20f);
            CP("Bench_01", f, -11.6f, -8.8f, tr + 90f);
            CP("Lantern_01", f, -12.6f, -6.4f, 0f);
            CP("Jerrycan_01", f, -12.9f, -11.8f, 10f);
        }

        private static void RiverCampProps()
        {
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[2]);
            float tr = YawOf(f.T);
            // kitchen by the fire
            CP("Table_01", f, -15.2f, -12.8f, Toward(f, -15.2f, -12.8f, -11f, -11f) + 90f);
            CP("Stool_01", f, -13.6f, -14.3f, 15f);
            CP("Stool_01", f, -14.6f, -10.8f, 60f);
            CP("Bucket_01", f, -14.8f, -14.9f, 0f);
            CP("ChoppingBlock_01", f, -16.0f, -2.4f, 80f);
            CP("Sawhorse_01", f, -15.6f, -19.0f, tr + 90f);
            CP("Lantern_01", f, -16.2f, -9.6f, 0f);
            CP("Lantern_01", f, -15.4f, -19.6f, 0f);
            CP("Lantern_01", f, -16.4f, -28.5f, 0f);
            // boat gear at the boats on the right bank
            CP("Oars_01", f, 7.6f, -5.4f, tr + 78f);
            CP("FishCrate_01", f, 7.4f, -13.6f, tr + 15f);
            CP("FishCrate_01", f, 7.9f, -14.6f, tr - 10f);
            CP("Bucket_01", f, 8.0f, -9.2f, 0f);
            CP("Bollard_01", f, 7.8f, 6.6f, 0f);
            CP("RopeCoil_01", f, 8.8f, 5.8f, 100f);
            CP("Jerrycan_01", f, 12.6f, 9.4f, 20f);
            CP("Wheelbarrow_01", f, -9.6f, 1.2f, tr + 70f);
        }

        private static void DockProps()
        {
            // north bank (staging side): lamps at the gate, bollards with coils along the water, boat gear, a barrow and a plank pile by the shed
            foreach (float sx in new[] { -1f, 1f })
            {
                Prop(_props, "Own_Prop_DockLamp_01", new Vector3(sx * 9.5f, 0f, -41.5f), sx < 0 ? 90f : 270f);
                Prop(_props, "Own_Prop_DockLamp_01", new Vector3(sx * 20f, 0f, -45.5f), sx < 0 ? 90f : 270f);
            }
            float[] bx = { -34f, -26f, 25f, 34f };
            for (int k = 0; k < bx.Length; k++)
            {
                Prop(_props, "Own_Prop_Bollard_01", new Vector3(bx[k], 0f, -46.8f), k * 70f);
                if (k % 2 == 0) Prop(_props, "Own_Prop_RopeCoil_01", new Vector3(bx[k] + 0.9f, 0f, -46.4f), k * 50f);
            }
            Prop(_props, "Own_Prop_Oars_01", new Vector3(36.5f, 0f, -46f), 8f);
            Prop(_props, "Own_Prop_Oars_01", new Vector3(-37.5f, 0f, -46f), -6f);
            Prop(_props, "Own_Prop_FishCrate_01", new Vector3(28.5f, 0f, -47.2f), 10f);
            Prop(_props, "Own_Prop_FishCrate_01", new Vector3(29.4f, 0f, -47.4f), -8f);
            Prop(_props, "Own_Prop_Bucket_01", new Vector3(-23.8f, 0f, -46.5f), 0f);
            Prop(_props, "Own_Prop_Wheelbarrow_01", new Vector3(-32.5f, 0f, -42.5f), 160f);
            Prop(_props, "Own_Prop_PlankPile_01", new Vector3(-29.5f, 0f, -37f), 0f);
            Prop(_props, "Own_Prop_Lantern_01", new Vector3(-33.5f, 0f, -40.5f), 0f);
            // south bank (delivery): lamps either side of the deck, bollards and barrow
            Vector3 dz = AmazonLayout.DeliveryZone;
            foreach (float sx in new[] { -1f, 1f })
            {
                Prop(_props, "Own_Prop_DockLamp_01", new Vector3(dz.x + sx * 10.5f, 0f, dz.z + 3f), sx < 0 ? 90f : 270f);
                Prop(_props, "Own_Prop_Bollard_01", new Vector3(dz.x + sx * 12.5f, 0f, dz.z - 6f), sx * 30f);
            }
            Prop(_props, "Own_Prop_RopeCoil_01", new Vector3(dz.x - 11.4f, 0f, dz.z - 6.8f), 20f);
            Prop(_props, "Own_Prop_Wheelbarrow_01", new Vector3(dz.x + 15.5f, 0f, dz.z + 6f), 40f);
            Prop(_props, "Own_Prop_Jerrycan_01", new Vector3(dz.x + 14.2f, 0f, dz.z + 4.5f), 10f);
        }
    }
}
