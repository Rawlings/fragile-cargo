using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane BEAT3 (2026-12-16, D-beat3): the CRUMBLING CRATER-RIM CAUSEWAY. Three stone slabs on the rim climb rest sagged to alternating sides and slide rigs toward their low edge; a support rider on a slab's ballast plate
    /// (or a rig hugging the high edge) levels it. No terrain footprint (<see cref="SlapstickTerrain.Site.Flat"/>), no collider moves: the slabs are visual skins 0.04 m over the real road. Models (Tools/blender/props_causeway.py):
    /// Own_Causeway_Slab_01 / _Ballast_01 / _Gauge_01, each with a primitive fallback.
    /// </summary>
    internal static partial class DesertSlapstick
    {
        private const float CwStep = 4f;

        /// <summary>True when world point p (radius m) is inside the causeway set (road corridor, slabs, plates and gauges on both verges): scatter keeps clear.</summary>
        internal static bool CausewayBlocks(Vector2 p, float radius)
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.Causeway);
            Vector2 d = p - st.F.P; float s = Vector2.Dot(d, st.F.D), l = Vector2.Dot(d, st.F.R);
            CausewayRules.Tune t = CausewayRules.Tune.Default;
            return s > -10f - radius && s < t.Length + 10f + radius && Mathf.Abs(l) < t.PlateLat + 9f + 12f + radius;   // + 12 m: the real road wanders from the site line over the sweep
        }

        private static void Causeway(in SlapstickTerrain.Site st)
        {
            SlapstickConfig cfg = Config(); CausewayRules.Tune tn = CausewayRules.Tune.From(cfg);
            Transform s = Site("Causeway", st, 0f, 0f, out float y0);
            int n = Mathf.CeilToInt((tn.Length + 16f) / CwStep) + 2; var roadL = new float[n]; var roadYaw = new float[n];
            for (int i = 0; i < n; i++)
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(st.Arc + (i - 1) * CwStep);
                Vector2 d = f.P - st.F.P;
                roadL[i] = Vector2.Dot(d, st.F.R); roadYaw[i] = Mathf.Atan2(Vector2.Dot(f.D, st.F.R), Vector2.Dot(f.D, st.F.D));
            }

            float Lat(float sPos, out float yaw) { float f = Mathf.Clamp((sPos + CwStep) / CwStep, 0f, n - 1f); int a = (int)f, b = Mathf.Min(a + 1, n - 1); yaw = Mathf.Lerp(roadYaw[a], roadYaw[b], f - a); return Mathf.Lerp(roadL[a], roadL[b], f - a); }

            var slabs = new Transform[CausewayRules.Slabs]; var plates = new Transform[CausewayRules.Slabs]; var bobs = new Transform[CausewayRules.Slabs]; var plateLocal = new Vector3[CausewayRules.Slabs];
            for (int i = 0; i < CausewayRules.Slabs; i++)
            {
                int bias = CausewayRules.Bias(i); float sc = tn.SlabCentre(i); float l = Lat(sc, out float yaw);
                float cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);   // road right = (cs, -sn) in site (x, z)
                // slab root: on the road at the slab centre, yawed with the road and pitched with the road grade; the child "Roll" is what the device rolls
                Transform root = Local("CwSlab" + i, s, Vector3.zero);
                float h0 = G(SlapstickTerrain.World(st, sc - tn.SlabLen * 0.5f, l)), h1 = G(SlapstickTerrain.World(st, sc + tn.SlabLen * 0.5f, l));
                root.position = OnGround(s, l, sc, 0.10f);   // INTEG1: 0.04 -> 0.10 (+ deck datum 0.04 in the model): the 22 m slab was buried by the road's undulation
                root.rotation = s.rotation * Quaternion.Euler(-Mathf.Atan2(h1 - h0, tn.SlabLen) * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0f);
                Transform roll = Local("Roll", root, Vector3.zero);
                if (AvModel("Own_Causeway_Slab_01", roll, Vector3.zero) == null)
                {
                    Prim(PrimitiveType.Cube, "SlabDeck", roll, new Vector3(0f, -0.2f, 0f), new Vector3(tn.SlabHalf * 2f, 0.4f, tn.SlabLen), "StoneDark");
                    foreach (float kx in new[] { -1f, 1f }) Prim(PrimitiveType.Cube, "Kerb", roll, new Vector3(kx * (tn.SlabHalf - 0.3f), 0.02f, 0f), new Vector3(0.6f, 0.14f, tn.SlabLen), "Stripe");
                }

                slabs[i] = roll;
                // ballast plate on the HIGH side (opposite the sag), 3 m, collider = the trigger
                float pl = l - bias * cs * tn.PlateLat, ps = sc + bias * sn * tn.PlateLat;
                Transform pr = Local("CwBallast" + i, s, Vector3.zero);
                pr.position = OnGround(s, pl, ps, -0.02f);
                pr.rotation = s.rotation * Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                if (AvModel("Own_Causeway_Ballast_01", pr, Vector3.zero) == null) Prim(PrimitiveType.Cube, "BallastSlab", pr, new Vector3(0f, 0.08f, 0f), new Vector3(3f, 0.16f, 3f), "StoneDark");
                Col(pr, new Vector3(0f, 0.09f, 0f), new Vector3(3f, 0.18f, 3f));
                plates[i] = pr; plateLocal[i] = s.InverseTransformPoint(pr.position);
                // clinometer gauge just outside the plate on the high side, its face to the approach (-route), so riders on the plate and the driver read the sag
                Transform gr = Local("CwGauge" + i, s, Vector3.zero);
                gr.position = OnGround(s, l - bias * cs * (tn.PlateLat + 3.2f), sc + bias * sn * (tn.PlateLat + 3.2f), -0.05f);
                gr.rotation = s.rotation * Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                GameObject gm = AvModel("Own_Causeway_Gauge_01", gr, Vector3.zero, 180f);   // INTEG1: the engraved face pointed AWAY from the approach
                Transform bob = gm != null ? FindChild(gm.transform, "Bob") : null;
                if (bob == null)
                {
                    if (gm != null) Object.DestroyImmediate(gm);
                    Prim(PrimitiveType.Cube, "Stele", gr, new Vector3(0f, 1.7f, 0f), new Vector3(2f, 3.4f, 0.45f), "StoneDark");
                    bob = Local("Bob", gr, new Vector3(0f, 3f, -0.4f));
                    Prim(PrimitiveType.Sphere, "Weight", bob, new Vector3(0f, -1.5f, 0f), new Vector3(0.5f, 0.6f, 0.5f), "RustMetal");
                }

                bobs[i] = bob;
            }

            var dev = Dev<CrumblingCauseway>(s.gameObject);
            dev.Setup(slabs, plates, plateLocal, bobs, roadL, roadYaw, CwStep); dev.BobSign = -1f;   // the gauge model is yawed 180: keep the plumb bob swinging toward the low side
            DriverShot("causeway_driver", st, 30f);
            Shot("causeway_side", s, new Vector3(-24f, 8f, 47f), 90f);
            Shot("causeway_plate", s, new Vector3(8f, 5f, 4f), 0f);
        }
    }
}
