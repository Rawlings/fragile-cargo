using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Core.Slapstick;
using FragileCargo.FieldBuilding;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Places the five FORCING slapstick sites (lane FORCE, 2026-12-15). Each site is a barrier across the whole route (terrain from <see cref="SlapstickTerrain"/>: ravines 4.4 m deep or gate walls, 100+ m to each side), so
    /// the team action is the only way across:
    ///  SALT LEDGE gate (acrobat: tarp-bounce onto the ledge, stamp the plate -> portcullis lifts), CRANK GAP (winch hand: crank the drawbridge over the ravine), PLANK FLINGER gate (stomper + passenger: fling a rider
    ///  over the wall onto the wall-top plate), MILLSTONE gate (plate runner: stand on the plate -> gate lifts and the stone rolls across the corridor; driver times the dash), BIG JUMP (driver: kicker over the ravine;
    ///  falling short costs time and crate integrity, the recovery lane leads back to the near side). Models: Own_Desert_Slap_* (props_slapstick.py, props_slapstick2.py).
    /// </summary>
    internal static partial class DesertSlapstick
    {
        private const string ConfigPath = "Assets/_Project/ScriptableObjects/Level/SlapstickConfig.asset";
        private static Transform _root;
        private static SlapstickConfig _cfg;
        private static int _id;
        private static bool _flip, _flipKnown;

        internal static SlapstickConfig Config()
        {
            if (_cfg != null) return _cfg;
            _cfg = AssetDatabase.LoadAssetAtPath<SlapstickConfig>(ConfigPath);
            if (_cfg == null)
            {
                // an existing asset that fails to load (script reference not resolved yet) must NEVER be overwritten by a default one: that wiped the tuned gate waits and wrote m_Script fileID 0 (null config in the player)
                if (System.IO.File.Exists(ConfigPath)) throw new System.InvalidOperationException("SlapstickConfig asset exists at " + ConfigPath + " but did not load (script reference unresolved); refusing to replace it with defaults. Re-import (Assets > Reimport) or run the build again.");
                if (!AssetDatabase.IsValidFolder("Assets/_Project/ScriptableObjects/Level")) AssetDatabase.CreateFolder("Assets/_Project/ScriptableObjects", "Level");
                _cfg = ScriptableObject.CreateInstance<SlapstickConfig>();
                AssetDatabase.CreateAsset(_cfg, ConfigPath);
            }

            return _cfg;
        }

        // ------------------------------------------------------------------ model helpers
        /// <summary>The FBX maps Blender +Y onto Unity -Z or +Z depending on the exporter; find out once from the kicker (it climbs along Blender +Y).</summary>
        private static bool Flip()
        {
            if (_flipKnown) return _flip;
            GameObject g = DesertPlace.Spawn("Own_Desert_Slap_Kicker_01", null);
            float hiLow = float.MinValue, hiHigh = float.MinValue, zc = 0f; int n = 0;
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>()) foreach (Vector3 v in mf.sharedMesh.vertices) { zc += mf.transform.TransformPoint(v).z; n++; }
            zc /= Mathf.Max(n, 1);
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 w = mf.transform.TransformPoint(v);
                    if (w.z < zc - 2f) hiLow = Mathf.Max(hiLow, w.y); else if (w.z > zc + 2f) hiHigh = Mathf.Max(hiHigh, w.y);
                }

            Object.DestroyImmediate(g);
            _flip = hiLow > hiHigh;   // the high end sits at -Z: turn the model round so it climbs along +Z
            _flipKnown = true;
            Debug.Log("[DesertSlapstick] model flip=" + _flip);
            return _flip;
        }

        private static GameObject Model(string name, Transform parent, Vector3 localPos, float yaw = 0f, Vector3? scale = null, bool collide = false)
        {
            GameObject go = DesertPlace.Spawn("Own_Desert_Slap_" + (name.Contains("_") ? name : name + "_01"), parent);
            if (go == null) return null;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, (Flip() ? 180f : 0f) + yaw, 0f);
            go.transform.localScale = scale ?? Vector3.one;
            if (collide) foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, collide ? StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic : 0);
            return go;
        }

        private static Transform Local(string name, Transform parent, Vector3 localPos, float yaw = 0f)
        {
            var g = new GameObject(name).transform; g.SetParent(parent, false); g.localPosition = localPos; g.localRotation = Quaternion.Euler(0f, yaw, 0f); return g;
        }

        private static BoxCollider Col(Transform t, Vector3 centre, Vector3 size) { var c = t.gameObject.AddComponent<BoxCollider>(); c.center = centre; c.size = size; return c; }
        private static T Dev<T>(GameObject g) where T : SlapstickDevice { var d = g.AddComponent<T>(); d.Cfg = Config(); d.Id = _id++; return d; }

        // ------------------------------------------------------------------ placement helpers
        private static float G(Vector2 p) => DesertPlace.Ground(p.x, p.y);
        private static float YawOf(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        /// <summary>Site root at route position s along the site frame; local +z = along the route, +x = right. Y from the road ground <paramref name="yRef"/> m along the route (the trench cut starts at the lip).</summary>
        private static Transform Site(string name, in SlapstickTerrain.Site st, float s, float yRef, out float y0)
        {
            Vector2 p = SlapstickTerrain.World(st, s, 0f);
            y0 = G(SlapstickTerrain.World(st, yRef, 0f));
            var t = new GameObject(name).transform; t.SetParent(_root, false);
            t.SetPositionAndRotation(new Vector3(p.x, y0, p.y), Quaternion.Euler(0f, YawOf(st.F.D), 0f));
            return t;
        }

        /// <summary>World position of the site-local (l right, s forward) point, on the terrain surface.</summary>
        private static Vector3 OnGround(Transform site, float l, float s, float lift = 0f)
        {
            Vector3 w = site.TransformPoint(new Vector3(l, 0f, s));
            return new Vector3(w.x, G(new Vector2(w.x, w.z)) + lift, w.z);
        }

        private static void Shot(string name, Transform site, Vector3 localOffset, float yawExtra = 0f)
        {
            Vector3 p = site.TransformPoint(localOffset); p.y = Mathf.Max(p.y, DesertPlace.Ground(p.x, p.z) + 2f);
            DesertChallenges.Shots.Add((name, p, site.eulerAngles.y + yawExtra));
        }

        /// <summary>A driver's-eye shot: 3.3 m above the road, <paramref name="back"/> m before the site, looking along the route.</summary>
        private static void DriverShot(string name, in SlapstickTerrain.Site st, float back, float lat = 0f)
        {
            Vector2 p = SlapstickTerrain.World(st, -back, lat);
            DesertChallenges.Shots.Add((name, new Vector3(p.x, G(p) + 3.3f, p.y), YawOf(st.F.D)));
        }

        /// <summary>SOLO FALLBACK box (world): the 16 m of road in front of a gate, on the approach side, where a waiting rig starts the auto-open countdown.</summary>
        private static void AutoBox(Transform gate, out Vector3 centre, out Vector3 half, out Quaternion rot)
        {
            centre = gate.position - gate.forward * 9.5f + Vector3.up * 1.5f; half = new Vector3(9f, 3f, 8f); rot = gate.rotation;
        }

        // ------------------------------------------------------------------ shared pieces
        /// <summary>One trampoline tarp: tarp centre at the site origin, canvas collider flush, device with the canvas as the squash target.</summary>
        internal static BounceTarp Tarp(Transform parent, Vector3 worldPos, float yawDeg, string name)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false);
            root.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yawDeg, 0f));
            GameObject vis = Model("Tarp", root, Vector3.zero, 0f);
            Col(root, new Vector3(0f, 0.2f, 0f), new Vector3(5f, 0.4f, 5f));
            var tarp = Dev<BounceTarp>(root.gameObject);
            tarp.Setup(new Vector3(2.4f, 0.35f, 2.4f), 0.4f, vis != null ? vis.transform : null);
            return tarp;
        }

        /// <summary>Stone pylons either side of the road corridor and the portcullis across it (kinematic gate, four 3.75 m modules). Returns the gate root (at road level, collider 15 m x 5.2 m).</summary>
        private static Transform GateAcross(Transform site, float s, float wallHeight, string name)
        {
            float pylonH = wallHeight + 1.8f, k = (pylonH + 1.2f) / 7.255f;
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 pp = OnGround(site, sx * 8.7f, s, -1.2f);
                GameObject py = Model("GatePylon_01", site, site.InverseTransformPoint(pp), 0f, new Vector3(1f, k, 1f));
                if (py != null) Col(py.transform, new Vector3(0f, 3.6f, 0f), new Vector3(2.3f, 7.2f, 2.3f));
            }

            var gate = new GameObject(name); gate.transform.SetParent(site, false);
            Vector3 gp = OnGround(site, 0f, s, 0f); gate.transform.position = gp; gate.transform.rotation = site.rotation;
            var rb = gate.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            Col(gate.transform, new Vector3(0f, 2.6f, 0f), new Vector3(15.2f, 5.2f, 0.6f));
            for (int i = 0; i < 4; i++) Model("Portcullis_01", gate.transform, new Vector3(-5.625f + i * 3.75f, 0f, 0f), 0f);
            return gate.transform;
        }

        /// <summary>A stone ramp (13 m long, mesh toe top 1.0 above its base, rises 2.4 m) fitted to the REAL terrain: toe top 3 cm under the ground at the toe, high end at <paramref name="highRel"/> m above the site origin (the pier / deck top it must meet). A fixed offset left the toe a hard 0.5 m lip on sloping sand (hard contacts in the smoke runs, rig stopped dead).</summary>
        private static void FitRamp(Transform site, float centreS, float yaw, float highRel)
        {
            float toeS = centreS + (Mathf.Abs(yaw) > 90f ? 6.5f : -6.5f);
            float tg = OnGround(site, 0f, toeS).y - site.position.y - 0.03f;
            float k = Mathf.Max(0.2f, (highRel - tg) / 2.4f), y = tg - k * 1.0f;
            Model("Ramp", site, new Vector3(0f, y, centreS), yaw, new Vector3(1f, k, 1f), true);
        }

        /// <summary>A ramp that ASCENDS along +s from a toe flush with a structure (<paramref name="toeTopRel"/>, site space) to the real ground at its high end (CRANKFIX: the road beyond Crank Gap climbs 2 m over 13 m, so the old descending far ramp floated 1.6 m above the ground and read as a 2.4 m wall).</summary>
        private static void FitRampUp(Transform site, float centreS, float toeTopRel)
        {
            float highS = centreS + 6.5f;
            float gh = OnGround(site, 0f, highS).y - site.position.y + 0.02f;
            // DRESSING: the ground across the 5.6 m width and along the 13 m run is not planar (dune noise); a plane fitted to the centre line at the high end left the terrain poking through the stone as a sawtooth (the shadow teeth along the right edge). Lift the high end until the ramp surface clears the ground at every footprint sample (capped 0.6 m above the centre), the buried prism sides carry the rest.
            float s0 = centreS - 6.5f, worst = gh;
            for (int si = 1; si <= 12; si++)
            {
                float f = si / 12f;
                for (int xi = -1; xi <= 1; xi++)
                {
                    float g = OnGround(site, xi * 2.9f, s0 + 13f * f).y - site.position.y + 0.04f;
                    worst = Mathf.Max(worst, toeTopRel + (g - toeTopRel) / f);
                }
            }
            gh = Mathf.Min(worst, gh + 0.6f);
            float k = Mathf.Max(0.2f, (gh - toeTopRel) / 2.4f), y = toeTopRel - k * 1.0f;
            Model("Ramp", site, new Vector3(0f, y, centreS), 0f, new Vector3(1f, k, 1f), true);
        }

        // ------------------------------------------------------------------ SALT LEDGE gate: tarp -> ledge -> plate
        private static void SaltLedge(in SlapstickTerrain.Site st)
        {
            Transform s = Site("SaltLedgeGate", st, 0f, 0f, out float y0);
            Transform gate = GateAcross(s, 0f, st.Height, "SaltGate");
            float ls = 0.5f * (SlapstickTerrain.LedgeS0 + SlapstickTerrain.LedgeS1), ll = 0.5f * (SlapstickTerrain.LedgeL0 + SlapstickTerrain.LedgeL1);
            // tarp on the road side of the ledge face, plate on the ledge top
            Tarp(s, OnGround(s, SlapstickTerrain.LedgeL1 + 3.4f, ls, -0.02f), s.eulerAngles.y, "LedgeTarp");
            // PROMPTS: the 4.2 m plate sat at the ground height of its CENTRE; the dune noise under its corners was up to ~1 m higher, so half of it was buried and only a triangle showed. Stand it on the highest ground under its footprint.
            Vector3 platePos = OnGround(s, ll, ls, 0f);
            for (int ix = -1; ix <= 1; ix++) for (int iz = -1; iz <= 1; iz++) platePos.y = Mathf.Max(platePos.y, OnGround(s, ll + ix * 2.1f, ls + iz * 2.1f, 0f).y);
            platePos.y += 0.03f;
            // FLOATFIX 2026-12-19: raising the plate to the highest ground left its low side up to 0.5 m in the air. Seat it on a levelled stone plinth (top flush with the plate base) plus a wider, lower apron step, both down to the lowest ground under the pad.
            float lowG = platePos.y;
            for (int ix = -2; ix <= 2; ix++) for (int iz = -2; iz <= 2; iz++) lowG = Mathf.Min(lowG, OnGround(s, ll + ix * 1.2f, ls + iz * 1.2f, 0f).y);
            lowG -= 0.4f;
            float plinthH = platePos.y - lowG, apronTop = platePos.y - Mathf.Min(0.3f, plinthH * 0.5f);
            Transform plinthRoot = Local("LedgePlinth", s, s.InverseTransformPoint(new Vector3(platePos.x, lowG, platePos.z)));
            Prim(PrimitiveType.Cube, "Plinth", plinthRoot, new Vector3(0f, plinthH * 0.5f, 0f), new Vector3(4.5f, plinthH, 4.5f), "Stone", true);
            Prim(PrimitiveType.Cube, "Apron", plinthRoot, new Vector3(0f, (apronTop - lowG) * 0.5f, 0f), new Vector3(5.4f, apronTop - lowG, 5.4f), "StoneDark", true);
            Transform plateRoot = Local("LedgePlate", s, s.InverseTransformPoint(platePos));
            Transform plateVis = Local("PlateVisual", plateRoot, Vector3.zero);
            Model("Plate", plateVis, Vector3.zero, 0f);
            Col(plateRoot, new Vector3(0f, 0.09f, 0f), new Vector3(3f, 0.18f, 3f));
            var latch = Dev<GateLatch>(plateRoot.gameObject);
            latch.Setup(gate, plateVis, new Vector3(1.4f, 0.5f, 1.4f), Vector3.up * 5.4f, gate.position + Vector3.up * 2f, new Vector3(7.5f, 3f, 3.5f), gate.rotation, 24f);
            AutoBox(gate, out Vector3 wc, out Vector3 wh, out Quaternion wr);
            latch.SetupAuto(Config().SaltAutoSeconds, wc, wh, wr);   // SOLO: the gate lifts by itself after SaltAutoSeconds of waiting
            DriverShot("force_salt_driver", st, 55f);
            Shot("force_salt_ledge", s, new Vector3(6f, 6f, -54f), -57f);
            Shot("force_salt_gate", s, new Vector3(7f, 4.5f, -26f), -15f);
        }

        // ------------------------------------------------------------------ CRANK GAP: ravine, causeway piers, winch drawbridge
        private static void CrankGap(in SlapstickTerrain.Site st)
        {
            Transform s = Site("CrankGap", st, 0f, -2.5f, out float y0);
            Vector3 pierScale = new Vector3(1.3f, 1f, 1f);
            FitRamp(s, -13.5f, 0f, 2.2f);
            Transform near = Local("NearCauseway", s, new Vector3(0f, -7.2f, -3.5f)); Model("Causeway_01", near, Vector3.zero, 0f, pierScale);
            Col(near, new Vector3(0f, 4.7f, 0f), new Vector3(8.3f, 9.4f, 7f));
            Transform far = Local("FarCauseway", s, new Vector3(0f, -7.2f, 13.0f)); Model("Causeway_01", far, Vector3.zero, 0f, pierScale);
            Col(far, new Vector3(0f, 4.7f, 0f), new Vector3(8.3f, 9.4f, 7f));
            FitRampUp(s, 16.0f, 2.2f);   // far ramp: from the pier top (deck level) UP to the climbing road
            Transform tower = Local("WinchTower", s, new Vector3(3.15f, 2.2f, -3.2f), 0f);
            Model("Winch_02", tower, Vector3.zero, 0f);
            Col(tower, new Vector3(0f, 1.6f, 0f), new Vector3(1.7f, 3.2f, 1.7f));
            Transform wheelHub = Local("CrankWheel", tower, new Vector3(1.25f, 1.3f, 0f));
            Model("CrankWheel_02", wheelHub, new Vector3(0f, -0.8f, 0f), 0f);
            Transform crankPoint = Local("CrankPoint", tower, new Vector3(1.6f, 0.4f, 0f));
            var hinge = new GameObject("Drawbridge"); hinge.transform.SetParent(s, false); hinge.transform.localPosition = new Vector3(0f, 2.2f - 0.35f, -0.25f);
            var rb = hinge.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            Transform deckVis = Local("DeckVisual", hinge.transform, new Vector3(0f, 0f, 5f));
            Model("Deck", deckVis, Vector3.zero, 0f);
            Col(hinge.transform, new Vector3(0f, 0.175f, 5f), new Vector3(4.6f, 0.35f, 10f));
            var bridge = Dev<Drawbridge>(hinge);
            bridge.Setup(hinge.transform, rb, wheelHub, crankPoint);
            bridge.SetupAuto(Config().WinchAutoSeconds, new Vector3(0f, -1.5f, -15f), new Vector3(8f, 4.5f, 11f));   // SOLO: the counterweight lets the deck down after 45 s of a rig waiting
            DrawbridgeRigging(s, hinge.transform, deckVis);
            Tarp(s, s.TransformPoint(new Vector3(-9f, -0.02f, -3.5f)), s.eulerAngles.y + 90f, "LedgeTarp");   // optional hop onto the pier beside the tower
            DriverShot("force_crank_driver", st, 40f);
            Shot("slap_crankgap", s, new Vector3(-14f, 6.5f, -26f));
            Shot("force_crank_ravine", s, new Vector3(-30f, 9f, 4f), 90f);
            Shot("slap_crankgap_far", s, new Vector3(2f, 5.5f, 42f), 180f);
        }

        private static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 localPos, Vector3 scale, string role, bool collide = false)
        {
            GameObject g = GameObject.CreatePrimitive(t); g.name = name; g.transform.SetParent(parent, false); g.transform.localPosition = localPos; g.transform.localScale = scale;
            if (!collide) Object.DestroyImmediate(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat(role);
            GameObjectUtility.SetStaticEditorFlags(g, 0);
            return g;
        }

        /// <summary>The raised drawbridge must read as a drawbridge: an iron hinge axle with stone bearing blocks at the deck foot, a stone gantry (two posts + cross beam) on the near pier and two chains from the deck's far corners over pulleys on the beam.</summary>
        private static void DrawbridgeRigging(Transform site, Transform hinge, Transform deckVis)
        {
            var rig = new GameObject("DrawbridgeRigging").transform; rig.SetParent(site, false);
            // axle across the hinge line (cylinder default axis is Y: lay it along the site's X) + bearing blocks either end
            GameObject axle = Prim(PrimitiveType.Cylinder, "HingeAxle", rig, site.InverseTransformPoint(hinge.position), new Vector3(0.42f, 2.9f, 0.42f), "RustMetal");
            axle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "HingeBearing", rig, site.InverseTransformPoint(hinge.position) + new Vector3(sx * 2.75f, -0.15f, 0f), new Vector3(0.7f, 0.95f, 0.9f), "HeroRockDark");
                Prim(PrimitiveType.Cube, "HingeStrap", rig, site.InverseTransformPoint(hinge.position) + new Vector3(sx * 2.0f, 0.0f, 0f), new Vector3(0.22f, 0.5f, 0.6f), "RustMetal");
            }

            // gantry on the near pier top (pier top is y = 2.2 in site space), well clear of the 4.6 m deck and the car
            Vector3 pierTop = new Vector3(0f, 2.2f, -5.6f);
            float postH = 5.2f; Transform[] pulley = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                Prim(PrimitiveType.Cube, "GantryPost", rig, pierTop + new Vector3(sx * 3.6f, postH / 2f, 0f), new Vector3(0.8f, postH, 0.8f), "HeroRockDark", true);
                Prim(PrimitiveType.Cube, "GantryCap", rig, pierTop + new Vector3(sx * 3.6f, postH + 0.12f, 0f), new Vector3(1.0f, 0.24f, 1.0f), "HeroRock");
            }

            Prim(PrimitiveType.Cube, "GantryBeam", rig, pierTop + new Vector3(0f, postH + 0.45f, 0f), new Vector3(8.4f, 0.5f, 0.6f), "WoodDark");
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                GameObject pu = Prim(PrimitiveType.Cylinder, "Pulley", rig, pierTop + new Vector3(sx * 2.05f, postH + 0.45f, 0.5f), new Vector3(0.7f, 0.12f, 0.7f), "RustMetal");
                pu.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                pulley[k] = pu.transform;
                // the deck-side end of the chain rides on the deck (rotates with it): a corner marker 9.6 m out along the deck
                var corner = new GameObject("DeckCorner").transform; corner.SetParent(hinge, false); corner.localPosition = new Vector3(sx * 2.05f, 0.3f, 9.6f);
                const int links = 16; var ls = new Transform[links];
                for (int i = 0; i < links; i++) ls[i] = Prim(PrimitiveType.Cube, "Link", rig, Vector3.zero, new Vector3(0.07f, 0.17f, 0.3f), "RustMetal").transform;
                rig.gameObject.AddComponent<ChainVisual>().Setup(corner, pulley[k], ls);
            }
        }

        // ------------------------------------------------------------------ PLANK FLINGER gate: stomp the board, ride over the wall, stamp the plate on top
        private static void Flinger(in SlapstickTerrain.Site st)
        {
            Transform s = Site("PlankFlingerGate", st, 0f, 0f, out float y0);
            Transform gate = GateAcross(s, 0f, st.Height, "FlingerGate");
            // the plate on the wall top, beside the corridor; the board stands before the wall, facing along the route
            Transform plateRoot = Local("WallPlate", s, s.InverseTransformPoint(OnGround(s, SlapGateGeometry.FlingerLat, SlapGateGeometry.PlateS, -0.02f)));
            Transform plateVis = Local("PlateVisual", plateRoot, Vector3.zero);
            float plateSize = SlapGateGeometry.PlateHalf * 2f;   // a rider flung from 9 m lands roughly, so the target is big
            Model("Plate", plateVis, Vector3.zero, 0f, new Vector3(plateSize / 3f, 1f, plateSize / 3f));
            Col(plateRoot, new Vector3(0f, 0.09f, 0f), new Vector3(plateSize, 0.18f, plateSize));
            var latch = Dev<GateLatch>(plateRoot.gameObject);
            latch.Setup(gate, plateVis, new Vector3(SlapGateGeometry.PlateHalf, 0.9f, SlapGateGeometry.PlateHalf), Vector3.up * 5.4f, gate.position + Vector3.up * 2f, new Vector3(7.5f, 3f, 3.5f), gate.rotation, 24f);
            AutoBox(gate, out Vector3 wc, out Vector3 wh, out Quaternion wr);
            latch.SetupAuto(Config().FlingerAutoSeconds, wc, wh, wr);   // SOLO: the wall gate lifts by itself after FlingerAutoSeconds of waiting
            Transform f = new GameObject("FlingerRoot").transform; f.SetParent(s, false);
            Vector3 fp = OnGround(s, SlapGateGeometry.FlingerLat, SlapGateGeometry.FlingerBoardS); f.position = fp; f.rotation = s.rotation;
            Model("FlingerFulcrum", f, new Vector3(0f, -0.05f, 0f), 0f, null, true);
            var board = new GameObject("FlingerBoard"); board.transform.SetParent(f, false); board.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            var rb = board.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            Model("FlingerBoard", board.transform, Vector3.zero, 0f);
            Col(board.transform, new Vector3(0f, 0.14f, 0f), new Vector3(1.5f, 0.28f, 9f));
            var pivot = new GameObject("FlingerPivot"); pivot.transform.SetParent(f, false); pivot.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Dev<PlankFlinger>(pivot).Setup(board.transform, rb, 9f);
            DriverShot("force_flinger_driver", st, 50f);
            Shot("force_flinger_board", s, new Vector3(2f, 6f, -34f), 20f);
            Shot("force_flinger_wall", s, new Vector3(-16f, 6.5f, -22f), 55f);
            Shot("force_flinger_side", s, new Vector3(SlapGateGeometry.FlingerLat + 12f, 4f, SlapGateGeometry.FlingerBoardS), -90f);
            Shot("force_flinger_close", s, new Vector3(SlapGateGeometry.FlingerLat + 4f, 3f, SlapGateGeometry.FlingerBoardS - 7f), -25f);
            Shot("force_flinger_plate", s, new Vector3(SlapGateGeometry.FlingerLat - 3f, 8f, 6f), 180f);
            Shot("force_flinger_from_cradle", s, new Vector3(SlapGateGeometry.FlingerLat, 3.5f, SlapGateGeometry.CradleS - 2.5f), 0f);
            Shot("force_flinger_high", s, new Vector3(SlapGateGeometry.FlingerLat + 6f, 24f, -45f), 0f);
        }

        // ------------------------------------------------------------------ MILLSTONE gate: plate -> gate lifts + stone rolls across the corridor
        private static void Millstone(in SlapstickTerrain.Site st)
        {
            Transform s = Site("MillstoneGate", st, 0f, 0f, out float y0);
            SlapstickConfig cfg = Config();
            if (cfg.StoneRadius < 1.45f) { cfg.StoneRadius = 1.5f; cfg.StoneMass = 4200f; EditorUtility.SetDirty(cfg); }   // a big, visible stone
            float stoneScale = cfg.StoneRadius / 1.15f;
            const float slope = SlapstickTerrain.ChuteSlopeDeg, len = 16f;
            float rise = len * Mathf.Sin(slope * Mathf.Deg2Rad), run = len * Mathf.Cos(slope * Mathf.Deg2Rad), low = SlapstickTerrain.ChuteLow;
            Transform cf = Local("ChuteFrame", s, new Vector3(low + run / 2f, rise / 2f, 0f), 0f);
            cf.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(slope * Mathf.Deg2Rad), Mathf.Sin(slope * Mathf.Deg2Rad), 0f), Vector3.up);
            Model("Chute_02", cf, Vector3.zero, 0f, null, false);
            Col(cf, new Vector3(0f, -0.15f, 0f), new Vector3(3.2f, 0.7f, len));
            Col(cf, new Vector3(-1.45f, 0.45f, 0f), new Vector3(0.35f, 0.9f, len)); Col(cf, new Vector3(1.45f, 0.45f, 0f), new Vector3(0.35f, 0.9f, len));
            Col(cf, new Vector3(0f, 0.9f, len / 2f - 0.2f), new Vector3(3.2f, 1.8f, 0.5f));
            var wedge = new GameObject("ChuteSupport").transform; wedge.SetParent(s, false);
            wedge.localPosition = new Vector3(low + run / 2f, rise / 2f - 2.0f, 0f); wedge.localRotation = Quaternion.Euler(0f, 0f, slope);
            Col(wedge, Vector3.zero, new Vector3(len, 4f, 3.2f));
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(plinth.GetComponent<Collider>()); plinth.name = "ChutePlinth"; plinth.transform.SetParent(wedge, false);
            plinth.transform.localScale = new Vector3(len, 4f, 3.0f); plinth.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat("HeroRockDark");
            float tn = Mathf.Tan(slope * Mathf.Deg2Rad), cs = Mathf.Cos(slope * Mathf.Deg2Rad);
            float stoneX = low + run - 2.4f, stoneY = rise / 2f + (stoneX - (low + run / 2f)) * tn + (0.2f + cfg.StoneRadius) / cs + 0.05f;
            var stoneGo = new GameObject("Millstone"); stoneGo.transform.SetParent(s, false); stoneGo.transform.localPosition = new Vector3(stoneX, stoneY, 0f);
            var srb = stoneGo.AddComponent<Rigidbody>(); srb.mass = cfg.StoneMass; srb.angularDamping = 0.15f; srb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; srb.interpolation = RigidbodyInterpolation.None;
            stoneGo.AddComponent<SphereCollider>().radius = cfg.StoneRadius;
            Model("Millstone_02", stoneGo.transform, new Vector3(0f, -cfg.StoneRadius, 0f), 0f, Vector3.one * stoneScale);
            // the stone's own portcullis (in front of it, toward the road) and the road gate across the corridor
            var sgate = new GameObject("Portcullis"); sgate.transform.SetParent(s, false);
            sgate.transform.localPosition = new Vector3(stoneX - 1.95f, stoneY + 0.4f, 0f);
            var grb = sgate.AddComponent<Rigidbody>(); grb.isKinematic = true;
            Col(sgate.transform, Vector3.zero, new Vector3(0.4f, 3.6f, 3.2f));
            for (int i = 0; i < 6; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(bar.GetComponent<Collider>()); bar.name = "GateBar"; bar.transform.SetParent(sgate.transform, false);
                bar.transform.localPosition = new Vector3(0f, 0f, -1.4f + i * 0.56f); bar.transform.localScale = new Vector3(0.3f, 3.6f, 0.2f);
                bar.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat("RustMetal");
            }

            Transform roadGate = GateAcross(s, 4f, st.Height, "RoadGate");
            // the plate on the road's left edge before the gate: a rider steps on it (the bus can roll over it too, deliberately)
            Transform plateRoot = Local("MillstonePlate", s, Vector3.zero);
            plateRoot.position = OnGround(s, -4.9f, -9.5f, -0.02f);
            Transform plateVis = Local("PlateVisual", plateRoot, Vector3.zero);
            Model("Plate", plateVis, Vector3.zero, 0f);
            Col(plateRoot, new Vector3(0f, 0.09f, 0f), new Vector3(3f, 0.18f, 3f));
            var trap = Dev<MillstoneTrap>(plateRoot.gameObject);
            trap.Setup(srb, sgate.transform, plateVis, new Vector3(1.5f, 0.5f, 1.5f), Vector3.up * 4f);
            trap.SetupRoadGate(roadGate, Vector3.up * 5.4f, roadGate.position + Vector3.up * 2f + roadGate.forward * -2f, new Vector3(7.5f, 3f, 7f), roadGate.rotation);
            AutoBox(roadGate, out Vector3 mc, out Vector3 mh, out Quaternion mr);
            trap.SetupAuto(cfg.MillAutoSeconds, mc, mh, mr);   // SOLO: the road gate lifts (stone stays put) after MillAutoSeconds of waiting
            DriverShot("force_mill_driver", st, 45f);
            Shot("force_mill_gate", s, new Vector3(-9f, 6.5f, -26f), 25f);
            Shot("force_mill_chute", s, new Vector3(-1f, 10f, -11f), 62f);
            Shot("slap_millstone_side", s, new Vector3(-6f, 6f, 20f), 160f);
            Shot("force_mill_high", s, new Vector3(14f, 24f, -45f), 0f);
            Shot("force_mill_plate", s, new Vector3(-4.9f, 3f, -17f), 0f);
            Shot("force_mill_far", s, new Vector3(0f, 4f, 24f), 180f);
        }

        // ------------------------------------------------------------------ BIG JUMP: kicker over the ravine, recovery lane on the near side
        private static void BigJump(in SlapstickTerrain.Site st)
        {
            Transform s = Site("BigJump", st, 0f, BigJumpGeometry.DeckToeS - 2.5f, out float y0);   // datum = the road ground just before the deck toe (s = -2.5 is now inside the pit, which starts at PitNearS)
            // BIGJUMP2 (2026-12-18): the take-off is the Blender JumpDeck (visual) over ONE tilted box collider, replacing the render-mesh MeshCollider kicker whose lip snagged the rig's stand boards and soft-locked seg 100.
            // The deck's toe meets the REAL ground (measured), its lip meets the nominal lip height the far deck and girder are sized from; the whole model is pitched by the small difference (Core BigJumpGeometry.DeckGrade).
            float toeY = G(SlapstickTerrain.World(st, BigJumpGeometry.DeckToeS, 0f)) - s.position.y - 0.03f;
            float lipTop = BigJumpGeometry.KickerLipTop;
            if (!BigJumpGeometry.DeckFits(toeY, lipTop)) { lipTop = toeY + Mathf.Clamp(BigJumpGeometry.DeckGrade(toeY, lipTop), 0.06f, BigJumpGeometry.DeckMaxGrade) * BigJumpGeometry.DeckLength; Debug.LogWarning("[DesertSlapstick] BigJump deck toe " + toeY.ToString("F2") + " m does not fit the nominal lip: lip moved to " + lipTop.ToString("F2")); }
            const float modelRise = 1.5f, modelSkirt = 5.0f, modelHalf = 4.75f;   // Tools/blender/props_slapstick.py jumpdeck(): H0, toe top above the model's lowest point, half length
            float a0 = Mathf.Atan2(modelRise, BigJumpGeometry.DeckLength), aa = Mathf.Atan(BigJumpGeometry.DeckGrade(toeY, lipTop));
            Transform deck = Local("KickerJumpDeck", s, new Vector3(0f, toeY, BigJumpGeometry.DeckToeS));
            deck.localRotation = Quaternion.Euler(-(aa - a0) * Mathf.Rad2Deg, 0f, 0f);
            GameObject kicker = Model("JumpDeck_01", deck, new Vector3(0f, -modelSkirt, modelHalf));
            if (kicker != null) kicker.name = "JumpDeckVisual";
            float ls = Mathf.Sqrt(BigJumpGeometry.DeckLength * BigJumpGeometry.DeckLength + modelRise * modelRise), th = 0.5f;
            Transform dcol = Local("KickerDeckCollider", deck, new Vector3(0f, Mathf.Sin(a0) * ls * 0.5f - Mathf.Cos(a0) * th * 0.5f, Mathf.Cos(a0) * ls * 0.5f + Mathf.Sin(a0) * th * 0.5f));
            dcol.localRotation = Quaternion.Euler(-a0 * Mathf.Rad2Deg, 0f, 0f);
            Col(dcol, Vector3.zero, new Vector3(BigJumpGeometry.DeckWidth, th, ls));
            Debug.Log("[DesertSlapstick] BigJump deck toe " + toeY.ToString("F2") + " lip " + lipTop.ToString("F2") + " grade " + BigJumpGeometry.DeckGrade(toeY, lipTop).ToString("F3") + " (model " + (modelRise / BigJumpGeometry.DeckLength).ToString("F3") + ")");

            Transform far = Local("FarDeck", s, new Vector3(0f, BigJumpGeometry.FarDeckOriginY, BigJumpGeometry.FarDeckCentreS)); Model("Causeway_01", far, Vector3.zero, 0f);
            Col(far, new Vector3(0f, 4.7f, 0f), new Vector3(6.4f, 9.4f, 7f));
            // the road climbs ~2 m past the ravine (the real ground at s = 26 stands above the 0.8 m landing deck): a DESCENDING ramp then clamped to a 0.7 m sliver above the deck, i.e. a 2.2 m wall the solo rig stalled against (2026-12-18, smoke: nose up 22 deg at s = 12.7).
            // When the ground is higher the ramp ASCENDS from the deck end to the ground at s = 26 instead.
            float tgFar = OnGround(s, 0f, 26f).y - s.position.y - 0.03f;
            float rampS = BigJumpGeometry.FarDeckFarS + 6.5f, deckTop = BigJumpGeometry.FarDeckTop;
            if (tgFar > deckTop + 0.3f) { float kk = (tgFar - deckTop) / 2.4f; Model("Ramp", s, new Vector3(0f, deckTop - 1.0f * kk, rampS), 0f, new Vector3(1f, kk, 1f), true); Debug.Log("[DesertSlapstick] BigJump far ramp ascends to ground " + tgFar.ToString("F2") + " m (k " + kk.ToString("F2") + ")"); }
            else FitRamp(s, rampS, 180f, deckTop);   // high end (s = 13.0) meets the landing deck end exactly (was s = 16.5: a 3.5 m hole behind the deck)
            // fallen sleepers on the ravine floor so the gap reads as a broken viaduct (placed on the floor, never floating)
            for (int i = 0; i < 3; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = "FallenSleeper"; g.transform.SetParent(s, false);
                Vector3 w = OnGround(s, -1.5f + i * 1.6f, 1.4f + i * 1.3f, 0.12f); g.transform.position = w;
                g.transform.rotation = s.rotation * Quaternion.Euler(0f, 24f * i - 10f, 7f); g.transform.localScale = new Vector3(3.2f, 0.22f, 0.3f);
                g.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat("StoneDark");
            }

            // SOLO FALLBACK (D-bigjump-1): a girder section parked left of the gap slides across after a rig has waited 45 s in the approach (the jump is the fast way)
            var dev = new GameObject("ViaductPlankDevice"); dev.transform.SetParent(s, false); dev.transform.localPosition = Vector3.zero;
            // The kicker lip stands 2.0 m above the site datum and the far deck top 0.8 m: a flat girder at 0.8 made a 1.2 m step off the lip, the belly hit it (impulse 13000, crate -23 %) and the rig wedged (desert walk seg 100, 2026-12-18).
            // The girder is therefore a tilted deck whose top plane runs from the kicker's end to the far deck's near edge (numbers in Core BigJumpGeometry, asserted by BigJumpGeometryTests).
            float gDeckLen = BigJumpGeometry.GirderLengthFor(lipTop), gMidS = BigJumpGeometry.GirderMidS, gMidTop = BigJumpGeometry.GirderMidTopFor(lipTop);
            float gSlope = BigJumpGeometry.GirderSlopeFor(lipTop);
            Transform girder = Local("ViaductGirder", s, new Vector3(-11f, gMidTop - 0.75f, gMidS));
            girder.localRotation = Quaternion.Euler(Mathf.Atan(gSlope) * Mathf.Rad2Deg, 0f, 0f);
            var grb = girder.gameObject.AddComponent<Rigidbody>(); grb.isKinematic = true; grb.interpolation = RigidbodyInterpolation.None;
            Model("Deck", girder, new Vector3(0f, 0.4f, -gDeckLen * 0.5f), 0f, new Vector3(1f, 1f, gDeckLen / 10f));   // the Deck model runs +z from its origin (10 m, 0.35 m thick); top flush with the collider
            Col(girder, new Vector3(0f, 0.575f, 0f), new Vector3(4.6f, 0.35f, gDeckLen));
            // SEATFIX 2026-12-19: the parked girder used to rest on a pale rim-ledge loaf; with the stratified ledges the support is gone (FloatAudit 4.61 m). Seat both ends on stone piers (renderer only: the deck slides sideways over them, so no collider) from the lowest ground to just under the deck.
            foreach (float pz in new[] { -gDeckLen * 0.5f + 1.4f, -1.4f })
            {
                Vector3 under = girder.TransformPoint(new Vector3(0f, 0.4f, pz));
                float low = float.MaxValue;
                for (int ix = -1; ix <= 1; ix++) for (int iz = -1; iz <= 1; iz++) low = Mathf.Min(low, G(new Vector2(under.x + ix * 1.0f, under.z + iz * 0.7f)));
                float h = under.y - 0.03f - (low - 0.3f);
                if (h < 0.2f) continue;
                Transform pier = Local("GirderPier", s, s.InverseTransformPoint(new Vector3(under.x, low - 0.3f, under.z)));
                Prim(PrimitiveType.Cube, "Pier", pier, new Vector3(0f, h * 0.5f, 0f), new Vector3(2.6f, h, 1.8f), "HeroRockDark");
            }
            var plank = Dev<ViaductPlank>(dev);
            plank.Setup(girder, grb, -11f, 40f);
            plank.SetupAuto(Config().BigJumpAutoSeconds, new Vector3(0f, 1.5f, -9f), new Vector3(4.5f, 3f, 9f));
            DriverShot("force_jump_driver", st, 40f);
            Shot("slap_bigjump", s, new Vector3(-9f, 5.5f, -24f));
            Shot("force_jump_ravine", s, new Vector3(-28f, 8f, 3f), 90f);
        }

        public static void Build(Transform parent)
        {
            _root = new GameObject("DesertSlapstick").transform; _root.SetParent(parent, false);
            _id = 0; _flipKnown = false;
            Config();
            _root.gameObject.AddComponent<FragileCargo.Networking.SlapstickNet>();
            SaltLedge(SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltLedge));
            CrankGap(SlapstickTerrain.Get(SlapstickTerrain.SiteId.CrankGap));
            Flinger(SlapstickTerrain.Get(SlapstickTerrain.SiteId.Flinger));
            Millstone(SlapstickTerrain.Get(SlapstickTerrain.SiteId.Millstone));
            BigJump(SlapstickTerrain.Get(SlapstickTerrain.SiteId.BigJump));
            SeeSaw(SlapstickTerrain.Get(SlapstickTerrain.SiteId.SeeSaw));
            SwingLog(SlapstickTerrain.Get(SlapstickTerrain.SiteId.SwingLog));
            AvenueWheel(SlapstickTerrain.Get(SlapstickTerrain.SiteId.AvenueWheel));
            SaltGusts(SlapstickTerrain.Get(SlapstickTerrain.SiteId.SaltGust));
            Causeway(SlapstickTerrain.Get(SlapstickTerrain.SiteId.Causeway));
            Debug.Log("[DesertSlapstick] placed " + _id + " devices");
        }
    }
}
