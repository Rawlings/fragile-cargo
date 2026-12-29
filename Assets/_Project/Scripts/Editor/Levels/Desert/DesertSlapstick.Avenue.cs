using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane AVENUE (2026-12-16, D-avenue-1): the RUNAWAY WHEEL of the Sunken City avenue. A carved stone wheel sleeps in an alcove on the left of the road; a rig passing the trigger sets it chasing down the avenue, weaving.
    /// Riders stamp a verge plate (left, then a second chance on the right) in time to steer it into a side channel where it crumbles. Solo: just keep driving (a caught rig is only bowled onward).
    /// No terrain footprint (<see cref="SlapstickTerrain.Site.Flat"/>). Visuals (lane WHEELART): Blender-built Own_Avenue_* models (Tools/blender/props_avenue.py: carved sandstone wheel, ruined alcove, hand/foot plates, channel rubble); each keeps a primitive fallback when its model is missing.
    /// </summary>
    internal static partial class DesertSlapstick
    {
        // Own_Avenue_* models are dropped in unflipped (site-local +Z = along the route); null when the FBX is missing (callers keep the primitive).
        private static GameObject AvModel(string name, Transform parent, Vector3 localPos, float yaw = 0f)
        {
            GameObject go = DesertPlace.Spawn(name, parent);
            if (go == null) return null;
            go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); go.transform.localScale = Vector3.one;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            return go;
        }

        /// <summary>True when world point p (radius m) is inside the avenue-wheel set (alcove, road run, both channels and plates): the scatter keeps clear so no prop sits where the wheel rolls or the models stand.</summary>
        internal static bool AvenueBlocks(Vector2 p, float radius)
        {
            SlapstickTerrain.Site st = SlapstickTerrain.Get(SlapstickTerrain.SiteId.AvenueWheel);
            Vector2 d = p - st.F.P; float s = Vector2.Dot(d, st.F.D), l = Vector2.Dot(d, st.F.R);
            WheelChaseRules.Tune t = WheelChaseRules.Tune.Default;
            float lat = Mathf.Max(Mathf.Abs(t.AlcoveLat), t.ChannelLat) + 7f;   // alcove + models, channel rubble, verge plates
            return s > -9f - radius && s < t.Length + 12f + radius && Mathf.Abs(l) < lat + radius;
        }

        private static void AvenueWheel(in SlapstickTerrain.Site st)
        {
            SlapstickConfig cfg = Config();
            Transform s = Site("AvenueWheel", st, 0f, 0f, out float y0);
            float r = cfg.WheelRadius, hw = cfg.WheelWidth * 0.5f;
            // road height under the centre line, 2 m steps over the run (the wheel rides it)
            int n = Mathf.CeilToInt((cfg.WheelLength + 10f) / 2f) + 1; var ground = new float[n];
            for (int i = 0; i < n; i++) ground[i] = G(SlapstickTerrain.World(st, i * 2f, 0f)) - s.position.y;

            // the wheel: axle on local X (it rolls along +Z). Disc + raised rim + hub + 8 carved spokes; the parent is rotated about X by the device
            var wheel = new GameObject("Wheel").transform; wheel.SetParent(s, false);
            GameObject mdl = AvModel("Own_Avenue_Wheel_01", wheel, Vector3.zero);   // pivot = wheel centre, axle on local X, radius == cfg.WheelRadius (WheelAssetTests)
            if (mdl == null)
            {
                GameObject disc = Prim(PrimitiveType.Cylinder, "Disc", wheel, Vector3.zero, new Vector3(r * 2f, hw, r * 2f), "HeroRockDark");
                disc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                GameObject hub = Prim(PrimitiveType.Cylinder, "Hub", wheel, Vector3.zero, new Vector3(r * 0.7f, hw + 0.25f, r * 0.7f), "Stripe");
                hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                for (int i = 0; i < 8; i++)   // spoke ribs so the roll reads (a plain disc rolling looks static)
                {
                    GameObject rib = Prim(PrimitiveType.Cube, "Rib" + i, wheel, Vector3.zero, new Vector3(cfg.WheelWidth + 0.3f, 0.35f, r * 1.9f), "WoodDark");
                    rib.transform.localRotation = Quaternion.Euler(i * 22.5f, 0f, 0f);
                }
            }

            wheel.localPosition = new Vector3(cfg.WheelAlcoveLat, ground[0] + r, 0f);   // rest pose == RunawayWheel.Place() at S=0, so scene stills match what the device shows at run time

            // alcove: the ruined cradle model (pillars, lintel, chocks, back wall); without it two low stone chocks either side of the sleeping wheel
            GameObject alcove = AvModel("Own_Avenue_Alcove_01", s, s.InverseTransformPoint(OnGround(s, cfg.WheelAlcoveLat, 0f, 0f)));
            if (alcove == null) foreach (float sz in new[] { -1f, 1f })
            {
                Vector3 w = OnGround(s, cfg.WheelAlcoveLat, sz * (r * 0.9f + 0.4f), 0f);
                Prim(PrimitiveType.Cube, "Chock", s, s.InverseTransformPoint(w) + Vector3.up * 0.4f, new Vector3(cfg.WheelWidth + 1.2f, 0.9f, 0.9f), "HeroRockDark");
            }

            // lever plates on the verges, mid-window: left for the first points, right for the second chance
            Transform plateRoot(string name, bool right, out Vector3 local)
            {
                float lat = right ? 6.8f : -6.8f;
                Transform pr = Local(name, s, Vector3.zero); pr.position = OnGround(s, lat, WheelChaseRules.PlateS(right, WheelChaseRules.Tune.From(cfg)), -0.02f);
                Transform vis = Local("PlateVisual", pr, Vector3.zero);
                if (AvModel(right ? "Own_Avenue_PlateFoot_01" : "Own_Avenue_PlateHand_01", vis, Vector3.zero, 0f) == null) Model("Plate", vis, Vector3.zero, 0f);   // visual only: the 3 x 0.18 x 3 m trigger collider below is unchanged
                Col(pr, new Vector3(0f, 0.09f, 0f), new Vector3(3f, 0.18f, 3f));
                local = s.InverseTransformPoint(pr.position);
                return vis;
            }

            // rubble on the outer lips of the two side channels (visual only, beyond the diverted wheel's path)
            WheelChaseRules.Tune tn = WheelChaseRules.Tune.From(cfg); int ri = 0;
            foreach (float sw in new[] { tn.SwitchS, tn.SwitchS2 })
                foreach (float sg in new[] { -1f, 1f })
                {
                    float rs = sw + tn.DivertRun * 0.5f + sg * 3f;
                    AvModel("Own_Avenue_ChannelRubble_01", s, s.InverseTransformPoint(OnGround(s, sg * (tn.ChannelLat + 4.7f), rs, -0.05f)), 37f * ri++);
                }

            Transform visL = plateRoot("WheelLeverL", false, out Vector3 lpL), visR = plateRoot("WheelLeverR", true, out Vector3 lpR);
            var dev = Dev<RunawayWheel>(s.gameObject);
            dev.Setup(wheel, visL, visR, lpL, lpR, ground, 2f, r, hw);
            DriverShot("avenue_wheel_driver", st, 34f);
            Shot("avenue_wheel_side", s, new Vector3(-22f, 6.5f, 14f), 78f);
            Shot("avenue_wheel_chase", s, new Vector3(0f, 5f, 4f), 0f);
        }
    }
}
