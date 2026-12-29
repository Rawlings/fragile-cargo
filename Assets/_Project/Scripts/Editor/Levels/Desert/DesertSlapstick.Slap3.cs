using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane SLAP3 (2026-12-16): two more multiplayer slapstick sites on the desert route.
    ///  SEE-SAW: a 15 m ravine spanned by an 18 m plank pivoting on a stone pier. Empty it rests near-end-down (a ramp up); the rig tips it as its centre passes the pivot. Riders are comic counterweights
    ///  (pre-tip it, level it, or get bucked off the rising end). Solo: the rig just rides the flip over.
    ///  SWINGING LOG: a rampart gate with a 14 m log on 9 m ropes sweeping the road. Solo: time the dash (clear half the swing) or wait 40 s and the road gang hoists it. Team: a rider on the pin plate hoists it.
    /// Visuals: Blender models (Tools/blender/props_slapart.py, D-slapart-1); code primitives remain only as a missing-model fallback.
    /// </summary>
    internal static partial class DesertSlapstick
    {
        private static GameObject Box3(string name, Transform parent, Vector3 localPos, Vector3 size, string role, bool collide = false) => Prim(PrimitiveType.Cube, name, parent, localPos, size, role, collide);

        // ------------------------------------------------------------------ SEE-SAW plank bridge
        private static void SeeSaw(in SlapstickTerrain.Site st)
        {
            SlapstickConfig cfg = Config();
            const float halfLen = 9f, halfW = 2.8f;
            Transform s = Site("SeeSaw", st, 0.5f * (st.G0 + st.G1), -2.5f, out float y0);
            float ph = halfLen * Mathf.Sin(cfg.SeeSawMaxTilt * Mathf.Deg2Rad);   // pivot top height: the resting near end lands flush on the road
            float floorY = G(SlapstickTerrain.World(st, 0.5f * (st.G0 + st.G1), 0f)) - s.position.y;
            var pivot = Local("SeeSawPivot", s, new Vector3(0f, ph, 0f));
            // dressed ashlar pier in the pit (under the pivot, clear of the tipping plank), iron axle on a bearing cap above it (Blender: SeePier_01, SeePivot_01)
            float pierTop = ph - 0.95f - 0.37f, pierH = pierTop - floorY + 0.4f;   // model cap sits 0.37 m lower so the axle bears on the plank's saddle block
            Transform pier = Local("Pier", s, new Vector3(0f, floorY - 0.4f, 0f));
            GameObject pm = Model("SeePier_01", pier, Vector3.zero, 0f, new Vector3(1f, pierH / 4.087f, 1f));
            if (pm == null) Box3("Pier", s, new Vector3(0f, floorY - 0.4f + pierH * 0.5f, 0f), new Vector3(3.4f, pierH, 2.2f), "HeroRockDark");
            var pierCol = new GameObject("PierCollider").transform; pierCol.SetParent(s, false);
            Col(pierCol, new Vector3(0f, floorY - 0.4f + (pierH + 0.37f) * 0.5f, 0f), new Vector3(3.4f, pierH + 0.37f, 2.2f));
            Model("SeePivot_01", s, new Vector3(0f, pierTop, 0f));
            // fallen blocks and wind-blown rubble on the ravine floor
            var rngR = new System.Random(331);
            for (int i = 0; i < 7; i++)
            {
                float lx = (float)(rngR.NextDouble() * 2 - 1) * 5.5f, lz = (float)(rngR.NextDouble() * 2 - 1) * 5.5f;
                if (Mathf.Abs(lx) < 2.6f && Mathf.Abs(lz) < 2f) continue;
                Vector3 w = s.TransformPoint(new Vector3(lx, 0f, lz));
                DesertPlace.Put("Own_Desert_Boulder_0" + (1 + rngR.Next(6)), s, w.x, w.z, (float)rngR.NextDouble() * 360f, 0.7f + (float)rngR.NextDouble() * 0.7f, 1.2f, 0.15f, false);
            }
            // the plank: a kinematic body rotated about the pivot; top surface at local y = 0
            var plank = new GameObject("Plank"); plank.transform.SetParent(pivot, false);
            var rb = plank.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            Col(plank.transform, new Vector3(0f, -0.25f, 0f), new Vector3(halfW * 2f, 0.5f, halfLen * 2f));
            // NO curb colliders (the model's curb rails are visual only): a rig 1.5 m off line put a wheel/front skid on a 0.15-0.45 m curb end face at 9-10 m/s (20 kN, crate -30 %, wedged on the pier);
            // the 5.6 m plank is 2.5x the bus width, so the curbs were not needed to keep wheels on (2026-12-19 landing)
            // bevelled lead-in/out on both plank ends: the road at the ramp foot sits a hand below the plank's 0.5 m end face, which a front skid hit at 9-10 m/s (+-1.5 m off line: 20 kN, crate -30 %); 0.9 m of 15 degree wedge continues the top surface down to below the road
            foreach (float sz in new[] { -1f, 1f })
            {
                var lead = new GameObject(sz < 0f ? "LeadIn" : "LeadOut").transform; lead.SetParent(plank.transform, false);
                const float ang = 15f, ln = 1.4f; float rad = ang * Mathf.Deg2Rad;
                lead.localPosition = new Vector3(0f, -0.5f * ln * Mathf.Sin(rad) - 0.25f * Mathf.Cos(rad), sz * (halfLen + 0.5f * ln * Mathf.Cos(rad) - 0.25f * Mathf.Sin(rad)));
                lead.localRotation = Quaternion.Euler(sz < 0f ? -ang : ang, 0f, 0f);
                Col(lead, Vector3.zero, new Vector3(halfW * 2f - 0.6f, 0.5f, ln));
            }
            GameObject pk = Model("SeePlank_01", plank.transform, new Vector3(0f, -0.46f, 0f));   // boards top at model z = 0.46
            if (pk == null)
            {
                Box3("Slab", plank.transform, new Vector3(0f, -0.25f, 0f), new Vector3(halfW * 2f, 0.5f, halfLen * 2f), "WoodDark");
                Box3("CurbL", plank.transform, new Vector3(-halfW + 0.15f, 0.2f, 0f), new Vector3(0.3f, 0.5f, halfLen * 2f), "Stripe");
                Box3("CurbR", plank.transform, new Vector3(halfW - 0.15f, 0.2f, 0f), new Vector3(0.3f, 0.5f, halfLen * 2f), "Stripe");
            }
            var bridge = Dev<SeeSawBridge>(pivot.gameObject);
            bridge.Setup(plank.transform, rb);
            // a stone marker post each side of the road at the near lip tells a driver it is a bridge, not a trap
            DriverShot("slap3_seesaw_driver", st, 42f);
            Shot("slap3_seesaw_side", s, new Vector3(-24f, 6.5f, -4f), 90f);
            Shot("slap3_seesaw_near", s, new Vector3(-9f, 5.5f, -30f), 15f);
            Shot("slap3_seesaw_far", s, new Vector3(5f, 6f, 30f), 195f);
        }

        // ------------------------------------------------------------------ SWINGING LOG gate
        private static void SwingLog(in SlapstickTerrain.Site st)
        {
            SlapstickConfig cfg = Config();
            Transform s = Site("SwingLogGate", st, 0f, 0f, out float y0);
            float rope = cfg.SwingRope, r = 0.8f, halfL = 7.2f, hb = rope + r + 0.5f;   // beam height above the road: log underside 0.5 m up at rest
            float topY = hb + 1.6f;
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 pp = OnGround(s, sx * 8.7f, 0f, -1.2f);
                float k = Mathf.Max(0.5f, (s.position.y + topY - pp.y) / 7.255f);
                GameObject py = Model("GatePylon_01", s, s.InverseTransformPoint(pp), 0f, new Vector3(1.2f, k, 1.2f));
                if (py != null) Col(py.transform, new Vector3(0f, 3.6f, 0f), new Vector3(2.3f, 7.2f, 2.3f));
            }

            if (Model("SwingBeam_01", s, new Vector3(0f, hb - 0.355f, 0f)) == null) Box3("Beam", s, new Vector3(0f, hb + 0.35f, 0f), new Vector3(18.6f, 0.9f, 1.1f), "WoodDark");
            var dev = new GameObject("SwingLog"); dev.transform.SetParent(s, false);
            var pivot = new GameObject("SwingPivot"); pivot.transform.SetParent(dev.transform, false); pivot.transform.localPosition = new Vector3(0f, hb, 0f);
            var rb = pivot.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            float ropeLen = rope - r - 0.55f; int pieces = Mathf.Max(1, Mathf.CeilToInt(ropeLen / 3f));   // 3 m hemp pieces, stacked down from the beam eye bolt to the log's eye bolt
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < pieces; i++)
                    Model("SwingRope_01", pivot.transform, new Vector3(sx * 5.6f, -0.25f - ropeLen + i * ropeLen / pieces, 0f), 0f, new Vector3(1f, ropeLen / pieces / 3.039f, 1f));
            var logVis = Local("LogVisual", pivot.transform, new Vector3(0f, -rope - 0.86f, 0f));
            if (Model("SwingLog_01", logVis, Vector3.zero) == null)
            {
                GameObject log = Prim(PrimitiveType.Cylinder, "Log", pivot.transform, new Vector3(0f, -rope, 0f), new Vector3(r * 2f, halfL, r * 2f), "WoodDark");
                log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            Col(pivot.transform, new Vector3(0f, -rope, 0f), new Vector3(halfL * 2f, r * 2f, r * 2f));
            var gate = Dev<SwingingLogGate>(dev);
            // pin plate on the road's left verge before the beam
            Transform plateRoot = Local("LogPinPlate", s, Vector3.zero); plateRoot.position = OnGround(s, -5.2f, -18f, -0.02f);
            Transform plateVis = Local("PlateVisual", plateRoot, Vector3.zero);
            Model("Plate", plateVis, Vector3.zero, 0f);
            Col(plateRoot, new Vector3(0f, 0.09f, 0f), new Vector3(3f, 0.18f, 3f));
            gate.Setup(pivot.transform, rb, plateVis, hb, r, halfL, new Vector3(1.5f, 0.5f, 1.5f), dev.transform.InverseTransformPoint(plateRoot.position));
            gate.SetupAuto(s.TransformPoint(new Vector3(0f, 1.5f, -16.5f)), new Vector3(9f, 3f, 7.5f), s.rotation);
            BermRocks(st, s);
            DriverShot("slap3_log_driver", st, 46f);
            Shot("slap3_log_side", s, new Vector3(-24f, 6.5f, -8f), 80f);
            Shot("slap3_log_gate", s, new Vector3(7f, 5f, -32f), -12f);
        }

        /// <summary>DRESSING 2026-12-19: boulder and slab clusters along the swing-log berm's crest and foot, OUTER part only (|l| &gt; 26 m: the corridor, pylons and plate are untouched), so the bank reads as a rock-and-sand outcrop instead of a smooth slab. Seeded; groups of one big boulder plus satellites with gaps between them.</summary>
        private static void BermRocks(in SlapstickTerrain.Site st, Transform parent)
        {
            string[] rocks = { "Own_Desert_Boulder_01", "Own_Desert_Boulder_02", "Own_Desert_Boulder_03", "Own_Desert_Boulder_04", "Own_Desert_Boulder_05", "Own_Desert_Boulder_06" };
            var rng = new System.Random(9505); var root = new GameObject("BermRocks").transform; root.SetParent(parent, false);
            int n = 0;
            foreach (float side in new[] { -1f, 1f })
                for (float al = 27f + (float)rng.NextDouble() * 6f; al < 125f; al += 7f + (float)rng.NextDouble() * 14f)
                {
                    if (rng.NextDouble() < 0.3) continue;   // gaps: never an even row
                    bool crest = rng.NextDouble() < 0.4; float taper = Mathf.Clamp01(1f - (al - 95f) / 40f);
                    float sc0 = (crest ? 1.1f : 1.7f) * (0.55f + 0.45f * taper);
                    float ss = (rng.NextDouble() < 0.5 ? -1f : 1f) * (crest ? 2.5f + (float)rng.NextDouble() * 3f : 11.5f + (float)rng.NextDouble() * 3f);
                    int k = 1 + rng.Next(4);
                    for (int i = 0; i < k; i++)
                    {
                        float dl = i == 0 ? 0f : ((float)rng.NextDouble() - 0.5f) * 7f, ds = i == 0 ? 0f : ((float)rng.NextDouble() - 0.5f) * 5f;
                        Vector2 w = SlapstickTerrain.World(st, ss + ds, side * (al + dl));
                        float sc = i == 0 ? sc0 : sc0 * (0.35f + 0.35f * (float)rng.NextDouble());
                        if (DesertPlace.Put(rocks[rng.Next(rocks.Length)], root, w.x, w.y, (float)rng.NextDouble() * 360f, sc, 0.5f, i == 0 ? 0.25f : 0.3f, i == 0 && !crest) != null) n++;
                    }
                }

            Debug.Log("[BermRocks] " + n);
        }
    }
}
