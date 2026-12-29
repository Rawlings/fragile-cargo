using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane BEAT2 (2026-12-16, D-beat2): the SALT GUSTS of the pan run. A cross-wind rolls in from the pan side on a fixed cycle (dust sheets slide across the crust as the warning), shoves rigs toward the left and
    /// knocks riders on foot off their feet. Three canvas sails stand on the windward (right) verge: a rider on a sail's lashing plate keeps it taut and the road behind it is sheltered. No terrain footprint
    /// (<see cref="SlapstickTerrain.Site.Flat"/>). Solo: nothing waits; the push is capped and costs no time. Visuals (lane SAILART, Tools/blender/props_gusts.py): Own_Gust_Sail_01 / Own_Gust_Plate_01 with the old code primitives kept as the fallback (art brief in Docs/design/CHALLENGES.md "Salt gusts").
    /// </summary>
    internal static partial class DesertSlapstick
    {
        private const float GustStep = 4f;

        /// <summary>True when world point p (radius m) is inside the salt-gust set (the road corridor, the sails and plates on the windward verge, the lee run-off): scatter keeps clear.</summary>
        internal static bool GustBlocks(Vector2 p, float radius)
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltGust);
            Vector2 d = p - st.F.P; float s = Vector2.Dot(d, st.F.D), l = Vector2.Dot(d, st.F.R);
            GustRules.Tune t = GustRules.Tune.Default;
            float bend = 14f;   // the real road drifts from the site's straight line by up to ~12 m over the run (GustRulesTests)
            return s > -12f - radius && s < t.Length + 14f + radius && l > -(t.MaxLee + 8f) - bend - radius && l < t.PlateLat + 7f + bend + radius;
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static void SaltGusts(in SlapstickTerrain.Site st)
        {
            SlapstickConfig cfg = Config(); GustRules.Tune tn = GustRules.Tune.From(cfg);
            Transform s = Site("SaltGust", st, 0f, 0f, out float y0);
            // the real road under the zone: lateral offset and heading relative to the site frame, so the wind, the lee limit and the sails follow the bend
            int n = Mathf.CeilToInt((tn.Length + 16f) / GustStep) + 2; var roadL = new float[n]; var roadYaw = new float[n];
            for (int i = 0; i < n; i++)
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(st.Arc + (i - 1) * GustStep);
                Vector2 d = f.P - st.F.P;
                roadL[i] = Vector2.Dot(d, st.F.R); roadYaw[i] = Mathf.Atan2(Vector2.Dot(f.D, st.F.R), Vector2.Dot(f.D, st.F.D));
            }

            float Lat(float sPos, out float yaw) { float f = Mathf.Clamp((sPos + GustStep) / GustStep, 0f, n - 1f); int a = (int)f, b = Mathf.Min(a + 1, n - 1); yaw = Mathf.Lerp(roadYaw[a], roadYaw[b], f - a); return Mathf.Lerp(roadL[a], roadL[b], f - a); }

            var sails = new Transform[GustRules.Panels]; var plates = new Transform[GustRules.Panels]; var plateLocal = new Vector3[GustRules.Panels];
            for (int i = 0; i < GustRules.Panels; i++)
            {
                float sPos = tn.PanelS(i); float l = Lat(sPos, out float yaw);
                float cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);   // road right = (cs, -sn) in site (x, z)
                // lashing plate on the windward verge at PlateLat from the road centre
                Transform pr = Local("GustPlate" + i, s, Vector3.zero);
                pr.position = OnGround(s, l + cs * tn.PlateLat, sPos - sn * tn.PlateLat, -0.02f);
                pr.rotation = s.rotation * Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                if (AvModel("Own_Gust_Plate_01", pr, Vector3.zero) == null)   // lane SAILART: Blender lashing plate (stone lip, striped timber deck top 0.18, ring bolt + cleats); primitives only without the FBX
                {
                    Prim(PrimitiveType.Cube, "PlateSlab", pr, new Vector3(0f, 0.08f, 0f), new Vector3(3f, 0.16f, 3f), "StoneDark");
                    Prim(PrimitiveType.Cube, "PlateBand", pr, new Vector3(0f, 0.17f, 0f), new Vector3(2.4f, 0.04f, 0.5f), "Stripe");   // a bright band across the slab: stand here, hold the rope
                    Prim(PrimitiveType.Cylinder, "LashStake", pr, new Vector3(1.2f, 0.5f, 0f), new Vector3(0.22f, 0.5f, 0.22f), "RustMetal");   // the rope's anchor
                }

                Col(pr, new Vector3(0f, 0.09f, 0f), new Vector3(3f, 0.18f, 3f));
                plates[i] = pr; plateLocal[i] = s.InverseTransformPoint(pr.position);
                // the sail 3.2 m further out on the windward side: two masts and a canvas curtain that stands up when it is held (the device scales it)
                Transform sr = Local("GustSail" + i, s, Vector3.zero);
                sr.position = OnGround(s, l + cs * (tn.PlateLat + 3.2f), sPos - sn * (tn.PlateLat + 3.2f), -0.05f);
                sr.rotation = s.rotation * Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                // lane SAILART: Own_Gust_Sail_01 = two objects, "Canvas" (animated here by the device: scale Y / lean Z about the BOOM pivot: the Canvas node sits at y 4.7) and "Masts" (static); primitives when the FBX is missing
                GameObject sailMdl = AvModel("Own_Gust_Sail_01", sr, Vector3.zero);
                Transform sail = sailMdl != null ? FindChild(sailMdl.transform, "Canvas") : null;
                if (sail == null)
                {
                    if (sailMdl != null) Object.DestroyImmediate(sailMdl);
                    Transform mast = Local("MastBase", sr, Vector3.zero);   // masts stay full height, only the canvas scales
                    foreach (float mz in new[] { -4.6f, 4.6f }) Prim(PrimitiveType.Cylinder, "Mast", mast, new Vector3(0f, 2.35f, mz), new Vector3(0.28f, 2.35f, 0.28f), "WoodDark");
                    Prim(PrimitiveType.Cube, "Boom", mast, new Vector3(0f, 4.7f, 0f), new Vector3(0.14f, 0.14f, 9.4f), "WoodDark");
                    sail = Local("Canvas", sr, new Vector3(0f, 4.7f, 0f));   // pivot on the boom axis, like the model (ALCOVE2): the cloth hangs below it
                    Prim(PrimitiveType.Cube, "Cloth", sail, new Vector3(0f, 2.3f - 4.7f, 0f), new Vector3(0.07f, 4.4f, 9.0f), "Canvas");
                    Prim(PrimitiveType.Cube, "Hem", sail, new Vector3(0f, 0.12f - 4.7f, 0f), new Vector3(0.1f, 0.24f, 9.1f), "Stripe");
                }

                sails[i] = sail;
            }

            // wind streaks: thin pale slabs that slide across the crust toward the lee while the dust curtain is up
            var streaks = new Transform[10];
            for (int i = 0; i < streaks.Length; i++) streaks[i] = Prim(PrimitiveType.Cube, "DustSheet" + i, s, Vector3.zero, new Vector3(4f, 0.05f, 0.18f), "Canvas").transform;
            var dev = Dev<SaltGust>(s.gameObject);
            dev.Setup(sails, plates, plateLocal, null, streaks, roadL, roadYaw, GustStep);
            DriverShot("gust_driver", st, 30f);
            Shot("gust_side", s, new Vector3(-26f, 7f, 54f), 90f);
            Shot("gust_sails", s, new Vector3(2f, 6f, 6f), 0f);
        }
    }
}
