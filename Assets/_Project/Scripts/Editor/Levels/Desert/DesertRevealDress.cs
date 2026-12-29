using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane REVEAL4 (2026-12-16): dresses the two REVEAL3 set pieces and gives the oasis/grass foliage wind.
    ///  SLOT: both walls are clad with the continuous Blender canyon-wall segments (Own_CanyonWall_*), so the 2.8 m terrain heightmap's triangular facets never show; scree at the foot, crest hoodoos.
    ///  VISTA: caprock rim ledges along the lip (gapped so the first frame stays open), hoodoos + spires + boulders on the canyon floor and shelves (never inside the wadi's valley), scree under the lip.
    ///  WIND: palm fronds / reeds / scrub / grass swap to <c>FragileCargo/WindFoliage</c> (vertex-shader sway); called last in the builder before the scatter is combined.
    /// </summary>
    internal static class DesertRevealDress
    {
        private static readonly float[] WallH = { 46f, 58f, 36f, 66f, 52f };
        private static readonly string[] WallM = { "Own_CanyonWall_A", "Own_CanyonWall_B", "Own_CanyonWall_C", "Own_CanyonWall_D", "Own_CanyonWall_E" };
        private static readonly string[] Scree = { "Own_Reveal_Talus_01", "Own_Reveal_Talus_02", "Own_CanyonScree_A", "Own_CanyonScree_B" };
        private static int _berm, _walls, _scree, _ledges, _hood, _spires, _boulders;

        private static float G(Vector2 p) => DesertPlace.Ground(p.x, p.y);
        private static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        internal static void Build(Transform root)
        {
            var go = new GameObject("RevealDress"); go.transform.SetParent(root, false);
            _walls = _scree = _ledges = _hood = _spires = _boulders = 0;
            Slot(go.transform);
            DesertRevealWalls.Build(go.transform);
            Vista(go.transform);
            Berm(go.transform);
            // REVEAL5: float settle + audit. A prop on a steep face has its lowest point above the ground on the downhill side of its footprint: lower it into the slope until nothing is
            // >0.15 m above the lowest baked-terrain sample under the footprint (up to 2.5 m of sink); anything that would need more is removed (a floating hoodoo is a blocker, a missing one is not).
            int floating = 0, audited = 0, settled = 0, removed = 0; float worst = 0f; string worstName = "";
            var kids = new List<Transform>(); foreach (Transform t in go.transform) kids.Add(t);
            foreach (Transform t in kids)
            {
                if (t.name == "RevealWalls") continue;
                if (t.name.StartsWith("Own_Reveal_RimLedge") || t.name.StartsWith("Own_Reveal_Berm")) continue;   // RIMMESH: lip caps overhang the drop by design (rooted in the inland terrain) and mounds are embedded; both are covered by Tools/float_gate.py
                float gap = Gap(t, out bool any); if (!any) continue;
                audited++;
                if (gap > 0.15f)
                {
                    if (gap > 2.5f) { Object.DestroyImmediate(t.gameObject); removed++; continue; }
                    t.position += Vector3.down * (gap + 0.1f); settled++;
                    gap = Gap(t, out _);
                }
                if (gap > 0.15f) { floating++; if (gap > worst) { worst = gap; worstName = t.name; } }
            }
            Debug.Log("[RevealDress] settle: " + settled + " lowered, " + removed + " removed");
            Debug.Log("[RevealDress] float audit: " + audited + " placed, " + floating + " float > 0.15 m (worst " + worst.ToString("0.00") + " m " + worstName + ")");
            Debug.Log("[RevealDress] slot walls " + _walls + " scree " + _scree + " ledges " + _ledges + " hoodoos " + _hood + " spires " + _spires + " boulders " + _boulders + " berm mounds " + _berm);
        }

        /// <summary>Metres the lowest renderer point of <paramref name="t"/> hangs above the lowest baked-terrain sample under its bounds (centre + four extents).</summary>
        private static float Gap(Transform t, out bool any)
        {
            var rs = t.GetComponentsInChildren<Renderer>(); any = rs.Length > 0; if (!any) return 0f;
            Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            float g = float.MaxValue; foreach (Vector2 o in new[] { Vector2.zero, new Vector2(b.extents.x, 0), new Vector2(-b.extents.x, 0), new Vector2(0, b.extents.z), new Vector2(0, -b.extents.z) }) g = Mathf.Min(g, G(new Vector2(b.center.x + o.x, b.center.z + o.y)));
            return b.min.y - g;
        }

        private static GameObject Rock(string model, Transform parent, Vector3 pos, float yaw, Vector3 scale, bool collider)
        {
            GameObject go = DesertPlace.Spawn(model, parent);
            if (go == null) return null;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); go.transform.localScale = scale;
            if (collider) foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, collider ? StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic : StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static float MinG(Vector2 c, Vector2 d, float half)
        {
            var q = new Vector2(d.y, -d.x); float y = G(c);
            return Mathf.Min(y, Mathf.Min(Mathf.Min(G(c + d * half), G(c - d * half)), Mathf.Min(G(c + q * half), G(c - q * half))));
        }

        // ---------------------------------------------------------------- slot
        private static void Slot(Transform parent)
        {
            var rng = new System.Random(20261217);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int side = -1; side <= 1; side += 2)
            {
                // scree at the foot (small: the road is 12 m wide), hoodoos on the crest line behind
                for (float a = DesertReveals.SlotA - 14f; a < DesertReveals.SlotB + 14f; a += R(7f, 12f))   // REVEAL5: dense, bigger scree hides the foot where the terrain's sand layer shows as yellow sawtooth
                {
                    if (DesertReveals.SlotWeight(a) < 0.25f) continue;
                    CanyonSetPieces.Frame f = CanyonSetPieces.At(a); Vector2 wv = f.R * side; float half = DesertReveals.SlotHalf(a);
                    Vector2 p = f.P + wv * (half + 1.6f);
                    if (Rock(Scree[rng.Next(2)], parent, new Vector3(p.x, MinG(p, f.D, 3f) - 0.25f, p.y), Yaw(-wv) + R(-12f, 12f), Vector3.one * R(0.7f, 1.05f), true) != null) _scree++;   // COLLFIT: solid (static mesh colliders): the piles stand >= 5 m off the centre line, but a walker went straight through them (SceneCollisionAudit NOCOL)
                }
                // mouth foot: sandstone boulders round the entrance cover the terrain's yellow sand-layer sawtooth where the walls meet the dunes
                for (float a = DesertReveals.SlotA - 22f; a < DesertReveals.SlotA + 16f; a += R(4f, 7f))
                {
                    CanyonSetPieces.Frame f = CanyonSetPieces.At(a); Vector2 wv = f.R * side; float half = Mathf.Max(DesertReveals.SlotHalf(a), 12f);
                    Vector2 p = f.P + wv * (half + R(0.5f, 6f));
                    if (DesertPlace.Put("Own_Desert_Boulder_0" + (1 + rng.Next(6)), parent, p.x, p.y, R(0f, 360f), R(1.6f, 3.0f), 2f, 0.5f) != null) _boulders++;
                }
                for (float a = DesertReveals.SlotA + 20f; a < DesertReveals.SlotB - 10f; a += R(34f, 60f))
                {
                    CanyonSetPieces.Frame f = CanyonSetPieces.At(a); Vector2 wv = f.R * side; float half = DesertReveals.SlotHalf(a);
                    Vector2 p = f.P + wv * (half + R(16f, 30f));
                    var g = DesertPlace.Put("Own_Desert_Hoodoo_0" + (1 + rng.Next(3)), parent, p.x, p.y, R(0f, 360f), R(1.0f, 1.6f), 1.6f, 0.4f);
                    if (g != null) _hood++;
                }
            }
        }

        // ---------------------------------------------------------------- berm
        /// <summary>RIMMESH: the screening berm as overlapping smooth rock mounds (Own_Reveal_Berm_*) along the left of the road: swells in over ~45 m and ends in a rounded mound, not a terrain wedge. Solid (mesh collider).</summary>
        private static void Berm(Transform parent)
        {
            var rng = new System.Random(20261219);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int placed = 0;
            for (float s = DesertReveals.BermA - 38f; s < DesertReveals.VistaA - 6f; s += R(10f, 13f))
            {
                float ramp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DesertReveals.BermA - 40f, DesertReveals.BermA + 8f, s));
                float end = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DesertReveals.VistaA - 40f, DesertReveals.VistaA - 6f, s)) * 0.45f;
                if (ramp < 0.15f) continue;
                CanyonSetPieces.Frame f = CanyonSetPieces.At(s); Vector2 p = f.P - f.R * R(14f, 17f);
                float h = DesertReveals.BermMoundH * ramp * end / 4.4f, len = R(0.55f, 0.7f);
                if (G(p) - MinG(p, f.D, 11f) > 2.5f) continue;   // never on the cliff edge (it sank a mound 45 m down)
                var g = Rock("Own_Reveal_Berm_0" + (1 + rng.Next(2)), parent, new Vector3(p.x, MinG(p, f.D, 11f) - 0.4f, p.y), Yaw(f.D) + 90f + R(-10f, 10f), new Vector3(len, Mathf.Max(h, 0.2f), len * R(0.9f, 1.15f)), true);
                if (g != null) placed++;
            }
            _berm = placed;
        }

        // ---------------------------------------------------------------- vista
        private static bool Clear(Vector2 p, float roadMin = 15f)
        {
            // never on or near the road corridor, never in the wadi valley
            DesertLayout.NearestTrack(p, 40f, out float d, out _);
            if (d < roadMin) return false;
            return !DesertWadi.Nearest(p.x, p.y, out float wd, out _, out _, out _) || wd > 60f;
        }

        private static void Vista(Transform parent)
        {
            var rng = new System.Random(20261218);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float va = DesertReveals.VistaA, vb = DesertReveals.VistaB;
            // rim: march outward (left of travel) from the road until the canyon cut passes 5 m, then stand a small caprock slab 4-6 m inboard, aligned to the lip
            for (float s = va - 6f; s < vb + 60f; s += R(16f, 24f))
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(s);
                Vector2 Rim(float ss) { CanyonSetPieces.Frame ff = CanyonSetPieces.At(ss); float l = 7f; for (; l < 140f; l += 1f) { Vector2 pp = ff.P - ff.R * l; if (DesertReveals.VistaDepth(pp.x, pp.y) > 5f) return pp; } return new Vector2(float.NaN, 0f); }
                Vector2 r0 = Rim(s - 8f), r1 = Rim(s + 8f), rm = Rim(s);
                if (float.IsNaN(r0.x) || float.IsNaN(r1.x) || float.IsNaN(rm.x)) continue;
                Vector2 tan = (r1 - r0).normalized, inward = new Vector2(-tan.y, tan.x);
                if (Vector2.Dot(inward, f.P - rm) < 0f) inward = -inward;
                float k = R(0.7f, 0.95f);   // RIMMESH: smooth rounded caprock (Tools/blender/props_rimmesh.py) straddling the lip: rooted in the inland ground, overhanging the drop, capping the baked terrain's faceted wedge
                if (!Clear(rm, 9f)) continue;
                Vector2 q = rm + inward * R(-0.3f, 0.6f);
                float y = Mathf.Min(G(rm + inward * 2.5f), G(rm + inward * 5f)) - 0.55f;
                var g = Rock("Own_Reveal_RimLedge_0" + (1 + rng.Next(3)), parent, new Vector3(q.x, y, q.y), Yaw(tan) + 90f + R(-8f, 8f), new Vector3(k, k * R(0.9f, 1.2f), k), false);
                if (g != null)
                {
                    _ledges++;
                    // VEGIN: the lip caps were flat saturated orange lumps (camp1_near); give them the ROCKREAL photo skin (BoulderRed/Dark/Pale = Poly Haven rock_boulder_cracked) like the canyon boulders
                    foreach (Renderer rr in g.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] ms = rr.sharedMaterials;
                        for (int mi = 0; mi < ms.Length; mi++)
                        {
                            if (ms[mi] == null) continue; string mn = ms[mi].name.Split('.')[0].Split(' ')[0];
                            string to = mn == "RedRockDark" ? "BoulderDark" : mn == "RedRockPale" || mn == "RedRockCream" ? "BoulderPale" : mn.StartsWith("RedRock") ? "BoulderRed" : null;
                            if (to != null) { Material bm = OwnAssets.RoleMaterial(to); if (bm != null) ms[mi] = bm; }
                        }
                        rr.sharedMaterials = ms;
                    }
                }
            }
            // scree and boulders just below the lip, hoodoos/spires further down on the shelves and floor, mesa foot
            int tries = 0;
            for (int n = 0; n < 700 && tries < 1400; n++, tries++)
            {
                float s = R(va - 10f, vb + 90f); CanyonSetPieces.Frame f = CanyonSetPieces.At(s);
                float lat = R(14f, 330f); Vector2 p = f.P - f.R * lat;
                float depth = DesertReveals.VistaDepth(p.x, p.y);
                if (depth < 3f || !Clear(p)) continue;
                float slope = Mathf.Abs(DesertPlace.Ground(p.x + 2f, p.y) - DesertPlace.Ground(p.x - 2f, p.y)) * 0.25f + Mathf.Abs(DesertPlace.Ground(p.x, p.y + 2f) - DesertPlace.Ground(p.x, p.y - 2f)) * 0.25f;
                double r = rng.NextDouble();
                if (depth > 22f && slope < 0.2f && r < 0.07 && _spires < 26)
                {
                    if (DesertPlace.Put("Own_Reveal_Spire_0" + (1 + rng.Next(2)), parent, p.x, p.y, R(0f, 360f), R(0.9f, 1.7f), 3.2f, 1.2f) != null) _spires++;
                }
                else if (depth > 12f && slope < 0.25f && r < 0.20 && _hood < 120)
                {
                    if (DesertPlace.Put("Own_Desert_Hoodoo_0" + (1 + rng.Next(3)), parent, p.x, p.y, R(0f, 360f), R(1.2f, 2.4f), 1.8f, 0.5f) != null) _hood++;
                }
                else if (slope < 0.35f && r < 0.55 && _boulders < 230)
                {
                    if (DesertPlace.Put("Own_Desert_Boulder_0" + (1 + rng.Next(6)), parent, p.x, p.y, R(0f, 360f), R(2.0f, 4.8f), 2f, 0.6f, false, R(-8f, 8f)) != null) _boulders++;
                }
            }
        }

        // ---------------------------------------------------------------- wind
        private static readonly Dictionary<string, Vector4> WindRoles = new Dictionary<string, Vector4>
        {   // amplitude (m), speed, radial (1 = fronds, 0 = bending by height), reach (m)
            { "PalmLeaf", new Vector4(0.55f, 1.25f, 1f, 3.6f) }, { "Reed", new Vector4(0.20f, 1.9f, 0f, 1.5f) }, { "Scrub", new Vector4(0.14f, 1.6f, 0f, 1.0f) }, { "Grass", new Vector4(0.24f, 1.8f, 0f, 1.0f) },
        };

        /// <summary>Swaps the role material of palm fronds, reeds, scrub and grass under <paramref name="root"/> to the wind-swaying foliage shader and un-batches those renderers (a static batch would lose each plant's pivot).</summary>
        internal static void Wind(Transform root)
        {
            Shader sh = Shader.Find("FragileCargo/WindFoliage");
            if (sh == null) { Debug.LogWarning("[RevealDress] FragileCargo/WindFoliage not found"); return; }
            var made = new Dictionary<string, Material>(); int renderers = 0;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = r.sharedMaterials; bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string role = mats[i].name.Split(' ')[0].Split('.')[0];
                    if (!WindRoles.TryGetValue(role, out Vector4 wv)) continue;
                    if (!made.TryGetValue(role, out Material wm))
                    {
                        string path = OwnAssets.Root + "/Materials/Wind_" + role + ".mat";
                        wm = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (wm == null) { wm = new Material(sh); AssetDatabase.CreateAsset(wm, path); }
                        wm.shader = sh; wm.enableInstancing = true;
                        Color c = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : Color.green; wm.SetColor("_BaseColor", c);
                        wm.SetFloat("_Smoothness", role == "PalmLeaf" ? 0.22f : 0.1f);
                        wm.SetFloat("_WindAmp", wv.x); wm.SetFloat("_WindSpeed", wv.y); wm.SetFloat("_Radial", wv.z); wm.SetFloat("_Reach", wv.w);
                        EditorUtility.SetDirty(wm); made[role] = wm;
                    }
                    mats[i] = wm; any = true;
                }
                if (!any) continue;
                r.sharedMaterials = mats; renderers++;
                var fl = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, fl & ~StaticEditorFlags.BatchingStatic);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[RevealDress] wind foliage on " + renderers + " renderers, roles " + string.Join(",", made.Keys));
        }
    }
}
