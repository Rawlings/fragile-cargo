using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane BIOMES: dresses the transition set pieces of <see cref="DesertBiomes"/> (Blender models, real terrain heights, seeded):
    ///  fincut   two sculpted rock fins (Own_RegionA_Fin_*) flank the road across a low spur: pyramid foot -> salt flat
    ///  archgate canyon-wall segments clad the cleft; a pier with the cantilever of a collapsed arch, a broken stub and the fallen lintel (Own_Biome_*): badlands -> canyon
    ///  dustbank crest, then ~50 layered dust sheets across the whole width: canyon red cut -> sunken city crater
    ///  rimcrest cliff blocks on the spur flanks, boulders: sunken city -> salt pan
    /// </summary>
    internal static class DesertBiomeBuild
    {
        private static Transform _root; private static System.Random _rng; private static int _n;
        private static readonly string[] WallModel = { "Own_CanyonWall_A", "Own_CanyonWall_B", "Own_CanyonWall_C", "Own_CanyonWall_D", "Own_CanyonWall_E" };
        private static readonly float[] WallHeight = { 52f, 64f, 43f, 72f, 58f };

        private static float G(Vector2 p) => DesertPlace.Ground(p.x, p.y);
        private static float Rr(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        private static float YawOf(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        private static float MinGround(Vector2 c, float r) { float y = G(c); y = Mathf.Min(y, G(c + Vector2.right * r)); y = Mathf.Min(y, G(c - Vector2.right * r)); y = Mathf.Min(y, G(c + Vector2.up * r)); return Mathf.Min(y, G(c - Vector2.up * r)); }

        private static GameObject Put(string model, Vector3 pos, float yaw, Vector3 scale, bool collider = true)
        {
            GameObject go = DesertPlace.Spawn(model, _root);
            if (go == null) return null;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); go.transform.localScale = scale;
            if (collider) foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.ContributeGI);
            _n++;
            return go;
        }

        public static void Build(Transform parent)
        {
            if (DesertBiomes.Off) return;   // FC_BIOMES_OFF=1: the 'before' build for comparison shots
            _root = new GameObject("DesertBiomes").transform; _root.SetParent(parent, false); _rng = new System.Random(20261216); _n = 0;
            foreach (var t in DesertBiomes.Transitions)
            {
                switch (t.Kind)
                {
                    case DesertBiomes.Kind.FinCut: FinCut(t); break;
                    case DesertBiomes.Kind.ArchGate: ArchGate(t); break;
                    case DesertBiomes.Kind.DustBank: DustBank(t); break;
                    case DesertBiomes.Kind.RimCrest: RimCrest(t); break;
                }
            }

            Debug.Log("[DesertBiomes] " + _n + " transition objects");
        }

        private static CanyonSetPieces.Frame F(DesertBiomes.Transition t, float s) => CanyonSetPieces.At(t.Arc + s);

        /// <summary>Canyon wall segments down both sides of a cleft, scaled to the ridge height at their foot.</summary>
        private static void CladCleft(DesertBiomes.Transition t, float lat, float s0, float s1, float minH, System.Func<float, bool> skip = null)
        {
            foreach (int side in new[] { -1, 1 })
            {
                int last = -1;
                for (float s = s0; s < s1; s += 44f)
                {
                    float c = s + 22f;
                    if (skip != null && skip(c)) continue;
                    var f = F(t, c); Vector2 w = f.R * side, pf = f.P + w * lat;
                    float yG = MinGround(pf, 8f), top = G(f.P + w * (t.Core * 0.7f + 10f)) - yG;
                    if (top < minH) continue;
                    int v = 2; float b = 1e9f;
                    for (int i = 0; i < 5; i++) { float d = Mathf.Abs(WallHeight[i] - top); if (d < b && i != last) { b = d; v = i; } }
                    last = v;
                    float sy = Mathf.Clamp((top + 1.5f) / WallHeight[v], 0.3f, 1.1f);
                    Put(WallModel[v], new Vector3(pf.x, yG - 0.6f, pf.y), YawOf(-w) + Rr(-2f, 2f), new Vector3(1f, sy, 1f));
                }
            }
        }

        private static void FinCut(DesertBiomes.Transition t)
        {
            var fins = new[] { "Own_RegionA_Fin_04", "Own_RegionA_Fin_02", "Own_RegionA_Fin_06", "Own_RegionA_Fin_01", "Own_RegionA_Fin_05", "Own_RegionA_Fin_07" };
            int k = 0;
            var saltSite = FragileCargo.Core.Level.SlapstickTerrain.Get(FragileCargo.Core.Level.SlapstickTerrain.SiteId.SaltLedge);
            Vector2 saltPlate = FragileCargo.Core.Level.SlapstickTerrain.World(saltSite, 0.5f * (FragileCargo.Core.Level.SlapstickTerrain.LedgeS0 + FragileCargo.Core.Level.SlapstickTerrain.LedgeS1), 0.5f * (FragileCargo.Core.Level.SlapstickTerrain.LedgeL0 + FragileCargo.Core.Level.SlapstickTerrain.LedgeL1));
            foreach (int side in new[] { -1, 1 })
                for (float s = -t.Half * 0.55f; s <= t.Half * 0.55f; s += 40f, k++)
                {
                    var f = F(t, s); Vector2 w = f.R * side;
                    float sx = Rr(0.95f, 1.15f), sy = Rr(1.05f, 1.3f), sz = Rr(0.85f, 1.0f);
                    Vector2 p = f.P + w * (t.Gap + 5f + 11f * sx);
                    Vector2 d = f.D;
                    // PROMPTS 2026-12-18: a 38 x 34 m fin stood exactly on the Salt Ledge pressure plate (plate inside the rock bounds: unseen, unreachable). No fin within 34 m of it (rng already consumed, so the other fins keep their dice)
                    if ((p - saltPlate).sqrMagnitude < 34f * 34f) continue;
                    float gy = float.MaxValue;
                    for (int j = -2; j <= 2; j++) gy = Mathf.Min(gy, G(p + d * (j * 8f)));
                    Put(fins[k % fins.Length], new Vector3(p.x, gy - 2.4f * sy + 0.5f, p.y), YawOf(d) + (side > 0 ? 180f : 0f) + Rr(-4f, 4f), new Vector3(sx * side, sy, sz));
                }

            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 7; i++)
                {
                    var f = F(t, Rr(-t.Half, t.Half)); Vector2 p = f.P + f.R * side * Rr(t.Gap + 1.5f, t.Gap + 7f);
                    float sc = Rr(0.7f, 1.5f);
                    Put(i % 3 == 0 ? "Own_Canyon_Boulder_L" : "Own_Canyon_Boulder_M", new Vector3(p.x, MinGround(p, 1.4f * sc) - 0.35f * sc, p.y), Rr(0f, 360f), Vector3.one * sc);
                }
        }

        private static void ArchGate(DesertBiomes.Transition t)
        {
            // the pier with the arch cantilever stands on the right of travel; the broken stub and the fallen lintel on the left. Cladding skips them.
            float pierS = -6f, stubS = 12f;
            // no cladding wall segments (zigzag chevrons) and no facade: the terrain ridge is the wall; Blender gate piers flank the cleft
            string[] gp = { "Own_Biome_GatePier_A", "Own_Biome_GatePier_B" }; int gi = 0;
            foreach (int side in new[] { -1, 1 })
                for (float s = -t.Half + 12f; s <= t.Half - 12f; s += 34f, gi++)
                {
                    if (Mathf.Abs(s - pierS) < 26f && side > 0) continue;
                    var gf = F(t, s + Rr(-5f, 5f)); Vector2 gq = gf.P + gf.R * side * (t.Gap + 17f + Rr(0f, 6f));
                    float gpY = Mathf.Max(MinGround(gq, 8f), G(gq) - 4f) - 1.5f;   // PYRFIX: MinGround over +-8 m on a ridge/cleft edge sank pier B ~70 m under the terrace; never lower than 4 m under the ground at its own foot
                    Debug.Log("[GatePier] " + gp[gi % 2] + " at " + gq + " y=" + gpY + " ground=" + G(gq) + " minGround=" + MinGround(gq, 8f));
                    Put(gp[gi % 2], new Vector3(gq.x, gpY, gq.y), Rr(0f, 360f), new Vector3(1f, Rr(1.1f, 1.5f), 1f) * Rr(1f, 1.25f));
                }
            var f = F(t, pierS); Vector2 p = f.P + f.R * (t.Gap + 14f);
            float gy = MinGround(p, 7f);
            // local +X (the cantilever) must point at the road (-R): yaw so that local X maps to -f.R
            Put("Own_Biome_ArchPier", new Vector3(p.x, gy - 1.2f, p.y), Mathf.Atan2(f.R.y, -f.R.x) * Mathf.Rad2Deg, Vector3.one);   // local +X (the arch cantilever) -> toward the road (-R)
            var g = F(t, stubS); Vector2 q = g.P - g.R * (t.Gap + 11f);
            Put("Own_Biome_PierStub", new Vector3(q.x, MinGround(q, 5f) - 0.8f, q.y), Rr(0f, 360f), Vector3.one);
            var h = F(t, stubS + 22f); Vector2 l = h.P - h.R * (t.Gap + 4.5f);
            Put("Own_Biome_Lintel", new Vector3(l.x, MinGround(l, 5f) - 1.2f, l.y), YawOf(h.D) + 90f + 18f, Vector3.one);
            for (int i = 0; i < 9; i++)
            {
                var b = F(t, Rr(-t.Half * 0.8f, t.Half * 0.8f)); Vector2 bp = b.P + b.R * (_rng.Next(2) * 2 - 1) * Rr(t.Gap + 1.5f, t.Gap + 9f); float sc = Rr(0.7f, 1.4f);
                Put(i % 2 == 0 ? "Own_Canyon_Boulder_L" : "Own_Canyon_Boulder_M", new Vector3(bp.x, MinGround(bp, 1.4f * sc) - 0.35f * sc, bp.y), Rr(0f, 360f), Vector3.one * sc);
            }
        }

        private static void RimCrest(DesertBiomes.Transition t)
        {
            var cliffs = new[] { "Own_Biome_RimBlock_A", "Own_Biome_RimBlock_B", "Own_Biome_RimBlock_C" };
            int k = 0;
            foreach (int side in new[] { -1, 1 })
                for (float s = -t.Half * 0.7f; s <= t.Half * 0.7f; s += 30f, k++)
                {
                    var f = F(t, s + Rr(-4f, 4f)); Vector2 w = f.R * side; float sc = Rr(1.0f, 1.4f);
                    Vector2 p = f.P + w * (t.Gap + 22f + Rr(0f, 8f));
                    Put(cliffs[k % 3], new Vector3(p.x, MinGround(p, 9f * sc) - 2.5f * sc, p.y), Rr(0f, 360f), new Vector3(1f, Rr(1.0f, 1.4f), 1f) * sc);
                }

            for (int i = 0; i < 14; i++)
            {
                var b = F(t, Rr(-t.Half, t.Half)); Vector2 bp = b.P + b.R * (_rng.Next(2) * 2 - 1) * Rr(t.Gap + 1.5f, t.Gap + 14f); float sc = Rr(0.7f, 1.6f);
                Put(i % 3 == 0 ? "Own_Canyon_Boulder_L" : "Own_Canyon_Boulder_M", new Vector3(bp.x, MinGround(bp, 1.4f * sc) - 0.35f * sc, bp.y), Rr(0f, 360f), Vector3.one * sc);
            }
        }

        // ---- dust bank ----
        private const string DustMat = "Assets/_Project/Art/Biomes/DustBank.mat";

        // POLISH6: the alpha-cutout cards read as flat cardboard clouds with hard edges. Dust is now soft camera-facing puffs (FragileCargo/DustPuff: procedural billowy
        // edge, soft-particle depth fade, fades near the camera). Blended, no depth write: the Atmosphere haze pass runs after transparents and only fogs by the depth behind a puff,
        // which just lerps the already-blended colour toward haze (it can no longer erase a puff), so no depth-writing trick is needed.
        private static Material DustMaterial(string suffix, Color tint, float density)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Biomes")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Biomes");
            string mpath = DustMat.Replace(".mat", suffix + ".mat");
            Shader sh = Shader.Find("FragileCargo/DustPuff");
            var m = AssetDatabase.LoadAssetAtPath<Material>(mpath);
            if (m == null) { m = new Material(sh) { name = "DustBank" + suffix }; AssetDatabase.CreateAsset(m, mpath); }
            m.shader = sh;
            m.SetColor("_Tint", tint); m.SetFloat("_Density", density); m.SetFloat("_SoftDist", 8f); m.SetFloat("_NearFade", 16f); m.SetFloat("_Billow", 0.6f);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private const float DustClearHalf = 12f;

        /// <summary>True when the horizontal segment a-b passes within DustClearHalf of the transition's road centreline.</summary>
        private static bool NearRoad(DesertBiomes.Transition t, Vector2 a, Vector2 b)
        {
            for (float s = 0f; s <= 175f; s += 5f)
            {
                Vector2 c = F(t, s).P, ab = b - a;
                float k = Mathf.Clamp01(Vector2.Dot(c - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                if ((a + ab * k - c).sqrMagnitude < DustClearHalf * DustClearHalf) return true;
            }
            return false;
        }

        private static void DustBank(DesertBiomes.Transition t)
        {
            Material[] mats = { DustMaterial("", new Color(0.86f, 0.68f, 0.48f, 1f), 0.5f), DustMaterial("_B", new Color(0.78f, 0.60f, 0.42f, 1f), 0.45f), DustMaterial("_C", new Color(0.92f, 0.76f, 0.56f, 1f), 0.5f) };
            Mesh quad = new Mesh { name = "DustQuad" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }; quad.triangles = new[] { 0, 1, 2, 0, 2, 3 }; quad.RecalculateNormals(); quad.bounds = new Bounds(Vector3.zero, Vector3.one * 1.3f);   // POLISH6: billboarded in the shader, so the flat quad's bounds must be a cube
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Biomes")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Biomes");
            AssetDatabase.CreateAsset(quad, "Assets/_Project/Art/Biomes/DustQuad.asset");
            var holder = new GameObject("DustBank").transform; holder.SetParent(_root, false);
            // BIOMES3: alpha-CUTOUT cards (they write depth, so the Atmosphere haze pass treats them as near objects; the old alpha-blended sheets never wrote depth, so the haze repainted
            // everything behind them and the gate showed through). A low bank of billowy cards 32..150 m past the crest: the road is clear for 30 m, then vanishes into dust.
            void Card(float s, float lat, float w, float h, float yawJit)
            {
                var f = F(t, s); Vector2 p = f.P + f.R * lat;
                float yg = (G(p) + G(p + f.D * 20f) + G(p - f.D * 20f)) / 3f;
                // 2-3 overlapping layers per card: offset sideways/in depth, own roll/pitch/scale/tint/mirror, so no straight vertical edge lines up
                int layers = 2;
                for (int l = 0; l < layers; l++)
                {
                    // MAINCHECK5: dust cards have no colliders, so the rig drives straight through them and a driver camera inside a 60-90 m flat card sees a tan wall with a dotted edge
                    // (ext_city_gate). Keep the drive corridor clear: slide any card whose width segment comes within ClearHalf of the road centreline out to the side.
                    Vector2 off = f.R * Rr(-0.3f, 0.3f) * w + f.D * Rr(-6f, 6f);
                    float sc = Rr(0.75f, 1.25f), hh = h * sc;
                    Quaternion q = Quaternion.Euler(Rr(-10f, 10f), YawOf(f.D) + yawJit + Rr(-25f, 25f), Rr(-7f, 7f));
                    float halfW = w * sc * 1.2f * 0.5f;
                    Vector2 axis = new Vector2((q * Vector3.right).x, (q * Vector3.right).z).normalized;
                    Vector2 centre = p + off;
                    for (int push = 0; push < 12 && NearRoad(t, centre - axis * halfW, centre + axis * halfW); push++) centre += f.R * (lat >= 0f ? 5f : -5f) * 1f;
                    off = centre - p;
                    var go = new GameObject("Dust"); go.transform.SetParent(holder, false);
                    go.transform.SetPositionAndRotation(new Vector3(p.x + off.x, yg + hh * 0.5f - 3f + Rr(-2f, 3f), p.y + off.y), q);
                    go.transform.localScale = new Vector3(w * sc * Rr(0.8f, 1.1f), hh * 1.5f, hh);   // POLISH6: billboard puff (the shader faces the camera and rolls the noise), roughly round
                    go.AddComponent<MeshFilter>().sharedMesh = quad;
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats[_rng.Next(3)]; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                }
                _n++;
            }

            for (float cs = 34f; cs <= 150f; cs += 8f) for (int k = -1; k <= 1; k++) Card(cs + Rr(-2f, 2f), k * 30f + Rr(-6f, 6f), Rr(60f, 90f), Rr(24f, 40f), Rr(-18f, 18f));
            for (int i = 0; i < 120; i++) Card(Rr(32f, 160f), Rr(-48f, 48f), Rr(36f, 80f), Rr(20f, 38f), _rng.NextDouble() < 0.75 ? Rr(-45f, 45f) : 90f + Rr(-25f, 25f));

            for (int i = 0; i < 10; i++)
            {
                var b = F(t, Rr(-t.Half, t.Half)); Vector2 bp = b.P + b.R * (_rng.Next(2) * 2 - 1) * Rr(11f, 30f); float sc = Rr(0.8f, 1.8f);
                Put("Own_Canyon_Boulder_L", new Vector3(bp.x, MinGround(bp, 1.4f * sc) - 0.35f * sc, bp.y), Rr(0f, 360f), Vector3.one * sc);
            }
        }
    }
}
