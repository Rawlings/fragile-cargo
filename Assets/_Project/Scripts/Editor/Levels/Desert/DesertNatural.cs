using System.Collections.Generic;
using System.IO;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane NATURAL2 post-pass over the built desert: ages every ruin / camp / halt piece (sink, tilt within a float-safe limit, yaw jitter, 3 weathering material variants, sand cap on flat tops),
    /// banks wind-blown sand against the windward base of big pieces with a lee streak behind, and varies the oasis palms (height, lean, dead/dry ones). Visual only: the drift wedges have no colliders,
    /// gameplay pieces (challenges, canyon, slapstick, pyramid, camels) keep their transforms (challenge pieces only get colour variants). Deterministic (seeded by position).
    /// </summary>
    internal static class DesertNatural
    {
        private const string Dir = "Assets/_Project/Art/Desert/Aged";
        private static readonly Vector2 Wind = new Vector2(0.34f, 0.94f).normalized;   // sand travels along this; ripples in DesertTerrain lie across it
        private static readonly Dictionary<string, Material> Variants = new Dictionary<string, Material>();
        private static Mesh _wedge, _cap; private static Material _sand;
        private static int _aged, _drifts, _caps, _palms, _recoloured;

        internal static void Apply(Transform root)
        {
            Directory.CreateDirectory(Dir);
            _aged = _drifts = _caps = _palms = _recoloured = 0;
            var holder = new GameObject("NaturalDrifts").transform; holder.SetParent(root, false);
            foreach (string g in new[] { "DesertCamps", "DesertExtend" }) Age(root.Find(g), holder, true);
            Age(root.Find("DesertChallenges"), holder, false);
            Palms(root.Find("DesertOasis"));
            Cacti(root.Find("DesertScatter"));
            AssetDatabase.SaveAssets();
            Debug.Log("[DesertNatural] aged " + _aged + " pieces, " + _caps + " sand caps, " + _drifts + " drift banks, " + _palms + " palms varied, " + _recoloured + " recoloured");
        }

        private static bool IsRock(Transform t) => t.name.Contains("Boulder") || t.name.Contains("Rock") || t.name.Contains("Outcrop") || t.name.Contains("Scree") || t.name.Contains("Mesa");

        private static bool IsPiece(Transform t) => t.name.StartsWith("Own_") || t.name.StartsWith("Ruin_");

        private static void Age(Transform group, Transform holder, bool transforms)
        {
            if (group == null) return;
            var pieces = new List<Transform>(); Collect(group, pieces);
            foreach (Transform t in pieces)
            {
                if (t == null || t.GetComponentInChildren<Renderer>() == null) continue;
                if (t.GetComponentInChildren<Rigidbody>() != null || t.name.Contains("Palm") || t.name.Contains("Camel")) continue;
                var rnd = new System.Random(Mathf.RoundToInt(t.position.x * 13f + t.position.z * 7f) * 31 + 17);
                Bounds b = BoundsOf(t); float R = Mathf.Max(b.extents.x, b.extents.z);
                bool tall = b.size.y > 1.2f, thin = b.size.y > 2.5f * Mathf.Max(b.size.x, b.size.z);   // obelisks, poles
                if (transforms && !t.name.Contains("Kicker") && !t.name.Contains("Ramp"))
                {
                    float sink = tall ? Mathf.Min(0.08f + (float)rnd.NextDouble() * 0.22f, b.size.y * 0.12f) : 0.03f + (float)rnd.NextDouble() * 0.08f;
                    float maxTilt = Mathf.Min(3.5f, Mathf.Atan2(0.13f, Mathf.Max(R, 0.4f)) * Mathf.Rad2Deg);
                    float tilt = tall ? (float)rnd.NextDouble() * maxTilt : (float)rnd.NextDouble() * maxTilt * 0.5f, dir = (float)rnd.NextDouble() * 360f;
                    t.position += Vector3.down * sink;
                    t.rotation = Quaternion.AngleAxis(tilt, Quaternion.Euler(0f, dir, 0f) * Vector3.right) * Quaternion.Euler(0f, ((float)rnd.NextDouble() - 0.5f) * 12f, 0f) * t.rotation;
                    _aged++;
                    b = BoundsOf(t);
                    if (R > 1.1f && R < 2.2f && b.size.y > 0.6f && !thin && !IsRock(t)) Drift(holder, b, rnd, tall);   // ROCKREAL: the 12 x 19 m lee wedge of a 1.9x pillar (R > 2.2) was the hard-edged pale disc under the boulders in ext_city_gate (its tail rim floats on sloped ground); big pieces get no wedge, and rocks never do
                    if (tall && !thin && group.name == "DesertCamps" && b.size.x * b.size.z > 3f && b.size.x < 8f && b.size.z < 8f && b.size.y < 6f && !t.name.Contains("Brazier") && !t.name.Contains("Signal") && !t.name.Contains("Banner") && !t.name.Contains("Tent") && !t.name.Contains("Laundry")) SandCap(holder, b, rnd);
                }

                Recolour(t, (int)(rnd.NextDouble() * 3));
            }
        }

        private static void Collect(Transform t, List<Transform> into)
        {
            foreach (Transform c in t)
            {
                if (IsPiece(c) && c.GetComponentInChildren<MeshFilter>() != null) into.Add(c);
                else Collect(c, into);
            }
        }

        private static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(); Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds); return b;
        }

        /// <summary>Three weathering looks per source material: as built, sun-bleached/dusty, rust/iron-stained. Variants are cached assets.</summary>
        private static void Recolour(Transform t, int variant)
        {
            if (variant == 0) return;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_BaseColor")) continue;
                    string key = mats[i].name + "_w" + variant;
                    if (!Variants.TryGetValue(key, out Material m) || m == null)
                    {
                        string path = Dir + "/" + key.Replace('/', '_') + ".mat";
                        m = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (m == null) { m = new Material(mats[i]) { name = key }; AssetDatabase.CreateAsset(m, path); }
                        if (mats[i].HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", mats[i].GetTexture("_BaseMap")); m.SetTextureScale("_BaseMap", mats[i].GetTextureScale("_BaseMap")); }   // MATFIX: variants keep the role texture (they were cloned flat)
                        if (mats[i].HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", mats[i].GetTexture("_BumpMap")); m.SetTextureScale("_BumpMap", mats[i].GetTextureScale("_BumpMap")); if (mats[i].GetTexture("_BumpMap") != null) m.EnableKeyword("_NORMALMAP"); }
                        Color c = mats[i].GetColor("_BaseColor");
                        Color sand = new Color(0.78f, 0.66f, 0.48f);
                        m.SetColor("_BaseColor", variant == 1 ? Color.Lerp(c, sand, 0.32f) * 1.04f : Color.Lerp(c, new Color(0.45f, 0.22f, 0.10f), 0.22f) * 0.9f);
                        EditorUtility.SetDirty(m); Variants[key] = m;
                    }
                    mats[i] = m; ch = true;
                }
                if (ch) { r.sharedMaterials = mats; _recoloured++; }
            }
        }

        private static float Ground(float x, float z) => DesertPlace.Ground(x, z);

        /// <summary>Sand ramp against the windward base plus a tapering lee streak; its rim sinks below the terrain so it grows out of the ground.</summary>
        private static void Drift(Transform holder, Bounds b, System.Random rnd, bool tall)
        {
            if (_drifts >= 220) return;
            { var sf = CanyonSetPieces.At((DesertReveals.SlotA + DesertReveals.SlotB) * 0.5f); if (Vector2.Distance(new Vector2(b.center.x, b.center.z), sf.P) < 95f) return; }   // REVEAL4: no sand pyramids in the slot canyon
            if (Vector2.Distance(new Vector2(b.center.x, b.center.z), DesertRegionC.PanCentre) < DesertRegionC.PanWallR + 8f) return;   // GROUND3: no orange sand blobs/rectangles on the salt crust
            float R = Mathf.Max(b.extents.x, b.extents.z), H = Mathf.Clamp(Mathf.Min(b.size.y * 0.55f, R * 0.7f), 0.35f, 1.5f);
            float yaw = Mathf.Atan2(-Wind.y, Wind.x) * Mathf.Rad2Deg + ((float)rnd.NextDouble() - 0.5f) * 30f;
            var go = new GameObject("DriftBank"); go.transform.SetParent(holder, false);
            // VEG: a per-instance mesh whose every vertex sits on the terrain (a shared wedge hovered on slopes and sank into rises, and its vertical rim read as a grey pasted-on card);
            // the height field falls to zero with a smooth shoulder on every side, so the bank melts into the ground like a low dune.
            Mesh mesh = DriftMesh(new Vector2(b.center.x, b.center.z), yaw, R * (0.95f + 0.25f * (float)rnd.NextDouble()), R * (0.9f + 0.3f * (float)rnd.NextDouble()), H, _drifts);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = SandMat(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            _drifts++;
        }

        private static void SandCap(Transform holder, Bounds b, System.Random rnd)
        {
            if (_caps >= 120) return;
            if (Vector2.Distance(new Vector2(b.center.x, b.center.z), DesertRegionC.PanCentre) < DesertRegionC.PanWallR + 8f) return;
            if (_cap == null) _cap = CapMesh();
            var go = new GameObject("SandCap"); go.transform.SetParent(holder, false);
            go.transform.SetPositionAndRotation(new Vector3(b.center.x, b.max.y - 0.04f, b.center.z), Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f));
            go.transform.localScale = new Vector3(b.extents.x * 0.75f, 0.22f + 0.18f * (float)rnd.NextDouble(), b.extents.z * 0.75f);
            go.AddComponent<MeshFilter>().sharedMesh = _cap;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = SandMat(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            _caps++;
        }

        private static Material SandMat()
        {
            if (_sand != null) return _sand;
            string path = Dir + "/Natural_Drift.mat";
            _sand = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_sand == null) { _sand = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(_sand, path); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Terrain/Textures/Desert_SandPale_D.jpg");
            if (tex != null) _sand.SetTexture("_BaseMap", tex);
            _sand.SetColor("_BaseColor", new Color(1.05f, 0.92f, 0.78f));   // DESERTVIS: was (1, .93, .8) x SandPale = 0.59/0.46/0.31, brighter and yellower than the terrain sand; now the same family as the terrain layers _sand.SetFloat("_Smoothness", 0.04f); _sand.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(_sand);
            return _sand;
        }

        /// <summary>World-space dune: x runs along the wind (windward nose -1.3 .. lee tail +3 in units of rx), z across (+-1 in units of rz). Heights follow the terrain exactly and fade to 0 (rim 2 cm under ground).</summary>
        private static Mesh DriftMesh(Vector2 c, float yawDeg, float rx, float rz, float height, int index)
        {
            const int NX = 26, NZ = 13;
            var v = new List<Vector3>(NX * NZ); var uv = new List<Vector2>(NX * NZ); var t = new List<int>();
            float yr = yawDeg * Mathf.Deg2Rad, cs = Mathf.Cos(yr), sn = Mathf.Sin(yr);
            for (int i = 0; i < NX; i++)
                for (int j = 0; j < NZ; j++)
                {
                    float x = Mathf.Lerp(-1.3f, 3f, i / (NX - 1f)), z = Mathf.Lerp(-1f, 1f, j / (NZ - 1f));
                    float w = x < 0f ? Mathf.Sqrt(Mathf.Max(0f, 1f - (x / 1.3f) * (x / 1.3f))) + 0.15f : Mathf.Lerp(1f, 0.18f, Mathf.Clamp01(x / 3f));
                    float across = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(z) / Mathf.Max(w, 0.05f)));
                    float prof = x < 0f ? Mathf.Pow(1f - Mathf.Clamp01(-x / 1.3f), 1.6f) : Mathf.Exp(-x * 1.15f) * 0.8f + 0.2f * (1f - Mathf.Clamp01(x / 3f));
                    float h = prof * across;
                    float lx = x * rx, lz = z * rz;
                    float wx = c.x + lx * cs + lz * sn, wz = c.y - lx * sn + lz * cs;   // = Quaternion.Euler(0, yaw, 0) applied to (lx, 0, lz)
                    float ripple = 0.06f * h * Mathf.Sin(lx * 2.3f + lz * 0.9f);
                    v.Add(new Vector3(wx, Ground(wx, wz) + h * height + ripple - (h < 0.002f ? 0.02f : 0f), wz)); uv.Add(new Vector2(wx * 0.22f, wz * 0.22f));
                }
            for (int i = 0; i < NX - 1; i++)
                for (int j = 0; j < NZ - 1; j++)
                {
                    int a = i * NZ + j, b = a + 1, c2 = a + NZ, d = c2 + 1;
                    // wind both ways round the winding so the surface always faces up regardless of the yaw
                    bool up = Vector3.Cross(v[c2] - v[a], v[b] - v[a]).y >= 0f;
                    if (up) { t.Add(a); t.Add(c2); t.Add(b); t.Add(b); t.Add(c2); t.Add(d); } else { t.Add(a); t.Add(b); t.Add(c2); t.Add(b); t.Add(d); t.Add(c2); }
                }
            var m = new Mesh { name = "Natural_Drift_" + index }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            string p = Dir + "/Natural_Drift_" + index + ".asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p);
            return m;
        }

        /// <summary>Unit wedge: x = along the wind (-1.3 windward foot .. +3 lee tail), z = across (+-1). Height 0..1; rim at -0.35 so it sinks into the ground.</summary>
        private static Mesh WedgeMesh()
        {
            const int NX = 22, NZ = 11; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < NX; i++)
                for (int j = 0; j < NZ; j++)
                {
                    float x = Mathf.Lerp(-1.3f, 3f, i / (NX - 1f)), z = Mathf.Lerp(-1f, 1f, j / (NZ - 1f));
                    float w = x < 0f ? Mathf.Sqrt(Mathf.Max(0f, 1f - (x / 1.3f) * (x / 1.3f))) * 1.0f + 0.15f : Mathf.Lerp(1f, 0.18f, Mathf.Clamp01(x / 3f));   // half-ellipse nose, tapering tail
                    float across = Mathf.Clamp01(1f - Mathf.Abs(z) / Mathf.Max(w, 0.05f));
                    across = across * across * (3f - 2f * across);
                    float prof = x < 0f ? Mathf.Pow(1f - Mathf.Clamp01(-x / 1.3f), 1.6f) : Mathf.Exp(-x * 1.15f) * 0.8f + 0.2f * (1f - Mathf.Clamp01(x / 3f));
                    float h = prof * across;
                    v.Add(new Vector3(x, -0.35f + (h > 0.001f ? 0.35f + h : 0f) * (h > 0.001f ? 1f : 0f), z)); uv.Add(new Vector2(x * 0.7f, z * 0.7f));
                }

            for (int i = 0; i < NX - 1; i++)
                for (int j = 0; j < NZ - 1; j++)
                {
                    int a = i * NZ + j, b = a + 1, c = a + NZ, d = c + 1;
                    t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
                }

            var m = new Mesh { name = "Natural_DriftWedge" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            string p = Dir + "/Natural_DriftWedge.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p);
            return m;
        }

        /// <summary>Flat dome of sand (unit disc, height 1 in the middle, rim at 0).</summary>
        private static Mesh CapMesh()
        {
            const int Ring = 4, Seg = 14; var v = new List<Vector3> { new Vector3(0f, 1f, 0f) }; var uv = new List<Vector2> { Vector2.zero }; var t = new List<int>();
            for (int r = 1; r <= Ring; r++)
                for (int s = 0; s < Seg; s++)
                {
                    float f = r / (float)Ring, a = s / (float)Seg * Mathf.PI * 2f, wob = 1f + 0.18f * Mathf.Sin(a * 3f + 1f);
                    v.Add(new Vector3(Mathf.Cos(a) * f * wob, 1f - f * f * 1.1f, Mathf.Sin(a) * f * wob)); uv.Add(new Vector2(Mathf.Cos(a) * f, Mathf.Sin(a) * f));
                }

            for (int s = 0; s < Seg; s++) { t.Add(0); t.Add(1 + (s + 1) % Seg); t.Add(1 + s); }
            for (int r = 1; r < Ring; r++)
                for (int s = 0; s < Seg; s++)
                {
                    int a = 1 + (r - 1) * Seg + s, b = 1 + (r - 1) * Seg + (s + 1) % Seg, c = a + Seg, d = b + Seg;
                    t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
                }

            var m = new Mesh { name = "Natural_SandCap" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            string p = Dir + "/Natural_SandCap.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p);
            return m;
        }

        /// <summary>Palms: varied height, lean and age. Roughly one in six is a dry, dead-looking palm (sun-bleached fronds, stronger lean).</summary>
        // ---- VEG2: scatter cacti. Five saguaro shapes, per-instance hue/scale jitter on dull waxy materials, no cacti on crests or steep ground.
        private const float CactusMaxSlope = 0.36f, CactusMaxCrest = 0.45f;

        private static void Cacti(Transform scatter)
        {
            if (scatter == null) return;
            var sag = new List<GameObject>();
            for (int i = 1; i <= 5; i++) { var g = OwnAssets.Load("Own_Desert_Saguaro_0" + i); if (g != null) sag.Add(g); }
            if (sag.Count == 0) return;
            float[] weight = { 1f, 0.8f, 0.9f, 0.8f, 0.7f };
            int swapped = 0, removed = 0, tinted = 0;
            foreach (string kind in new[] { "Saguaro", "Barrel", "Agave" })
            {
                Transform kr = scatter.Find(kind); if (kr == null) continue;
                var list = new List<Transform>(); foreach (Transform c in kr) list.Add(c);
                foreach (Transform c in list)
                {
                    bool isSag = kind == "Saguaro", isBarrel = kind == "Barrel", isPear = kind == "Agave" && c.name.Contains("PricklyPear");
                    if (!isSag && !isBarrel && !isPear) continue;
                    var rnd = new System.Random(Mathf.RoundToInt(c.position.x * 17f + c.position.z * 29f) * 7 + 3);
                    float x = c.position.x, z = c.position.z;
                    float h = Ground(x, z), ring = 0f;
                    for (int a = 0; a < 8; a++) { float an = a * Mathf.PI * 0.25f; ring += Ground(x + Mathf.Cos(an) * 6f, z + Mathf.Sin(an) * 6f); }
                    float crest = h - ring / 8f;
                    float gx = Ground(x + 1.5f, z) - Ground(x - 1.5f, z), gz = Ground(x, z + 1.5f) - Ground(x, z - 1.5f);
                    float slope = Mathf.Sqrt(gx * gx + gz * gz) / 3f;
                    if (isSag && (crest > CactusMaxCrest || slope > CactusMaxSlope) || !isSag && slope > 0.5f) { Object.DestroyImmediate(c.gameObject); removed++; continue; }
                    var mf = c.GetComponentInChildren<MeshFilter>(); var mr = c.GetComponentInChildren<MeshRenderer>(); if (mf == null || mr == null) continue;
                    GameObject src = null;
                    if (isSag)
                    {
                        float w = 0f; foreach (float q in weight) w += q; float pick = (float)rnd.NextDouble() * w; int v = 0;
                        for (; v < weight.Length - 1; v++) { pick -= weight[v]; if (pick <= 0f) break; }
                        src = sag[Mathf.Min(v, sag.Count - 1)];
                        var smf = src.GetComponentInChildren<MeshFilter>(); var smr = src.GetComponentInChildren<MeshRenderer>();
                        if (smf != null && smr != null)
                        {
                            mf.sharedMesh = smf.sharedMesh; mr.sharedMaterials = smr.sharedMaterials;
                            var cap = mf.GetComponent<CapsuleCollider>();
                            if (cap != null) { Bounds b = smf.sharedMesh.bounds; bool zUp = b.size.z > b.size.y; cap.direction = zUp ? 2 : 1; cap.center = b.center; cap.height = Mathf.Max(zUp ? b.size.z : b.size.y, cap.radius * 2f); }
                            swapped++;
                        }
                    }
                    // independent size / proportion / lean / spin per plant
                    float s = 0.78f + 0.5f * (float)rnd.NextDouble(), asp = 0.88f + 0.24f * (float)rnd.NextDouble();
                    c.localScale = new Vector3(c.localScale.x * s * asp, c.localScale.y * s, c.localScale.z * s * (2f - asp));
                    c.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f) * Quaternion.Euler(((float)rnd.NextDouble() - 0.5f) * 5f, 0f, ((float)rnd.NextDouble() - 0.5f) * 5f);
                    // settle: lowest ground under the footprint, sunk a little
                    float foot = 0.6f * s, y = h;
                    for (int a = 0; a < 8; a++) { float an = a * Mathf.PI * 0.25f; y = Mathf.Min(y, Ground(x + Mathf.Cos(an) * foot, z + Mathf.Sin(an) * foot)); }
                    c.position = new Vector3(x, y - 0.05f * s, z);
                    TintCactus(mr, rnd); tinted++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[DesertNatural] cacti: " + swapped + " saguaros re-shaped, " + removed + " removed (crest/steep), " + tinted + " tinted");
        }

        /// <summary>One of six cached hue/value variants of the cactus body + pleat materials (blue-green to grey-green to olive), never the shared role material.</summary>
        private static void TintCactus(MeshRenderer r, System.Random rnd)
        {
            int v = rnd.Next(6); float dh = (v - 2.5f) * 0.012f, dv = 0.88f + 0.05f * ((v * 5) % 6), ds = 0.85f + 0.07f * ((v * 3) % 5);
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !(mats[i].name.StartsWith("CactusSage") || mats[i].name.StartsWith("CactusValley"))) continue;
                string baseName = mats[i].name.Split('_')[0]; string key = baseName + "_h" + v;
                if (!Variants.TryGetValue(key, out Material m) || m == null)
                {
                    string path = Dir + "/" + key + ".mat";
                    m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    Material srcM = OwnAssets.RoleMaterial(baseName);
                    if (m == null) { m = new Material(srcM) { name = key }; AssetDatabase.CreateAsset(m, path); }
                    m.SetTexture("_BaseMap", srcM.GetTexture("_BaseMap")); m.SetTexture("_BumpMap", srcM.GetTexture("_BumpMap")); m.SetTextureScale("_BaseMap", srcM.GetTextureScale("_BaseMap"));   // DESERTVIS: variants carry the baked cactus skin (also heals variants made before it existed)
                    Color.RGBToHSV(srcM.GetColor("_BaseColor"), out float H, out float S, out float V);
                    m.SetColor("_BaseColor", Color.HSVToRGB(Mathf.Repeat(H + dh, 1f), Mathf.Clamp01(S * ds), Mathf.Clamp01(V * dv)));
                    m.SetFloat("_Smoothness", 0.04f); m.SetFloat("_Metallic", 0f);
                    EditorUtility.SetDirty(m); Variants[key] = m;
                }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }

        private static void Palms(Transform oasis)
        {
            if (oasis == null) return;
            foreach (Transform t in oasis.GetComponentsInChildren<Transform>())
            {
                if (!t.name.Contains("Palm") || !IsPiece(t) || t.GetComponentInChildren<MeshFilter>() == null) continue;
                var rnd = new System.Random(Mathf.RoundToInt(t.position.x * 11f + t.position.z * 5f));
                bool dead = rnd.NextDouble() < 0.17;
                float s = 0.72f + (float)rnd.NextDouble() * 0.66f, lean = ((float)rnd.NextDouble() - 0.5f) * (dead ? 28f : 14f);
                t.localScale = new Vector3(t.localScale.x * s * (0.92f + 0.16f * (float)rnd.NextDouble()), t.localScale.y * s * (dead ? 0.85f : 1f), t.localScale.z * s);
                t.rotation = Quaternion.AngleAxis(lean, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f) * Vector3.right) * t.rotation;
                if (dead)
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] == null || !mats[i].name.Contains("PalmLeaf")) continue;
                            string path = Dir + "/PalmLeaf_dead.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                            if (m == null) { m = new Material(mats[i]) { name = "PalmLeaf_dead" }; m.SetColor("_BaseColor", new Color(0.55f, 0.46f, 0.24f)); AssetDatabase.CreateAsset(m, path); }
                            { var hs = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Camps/Textures/hessian_380_diff.jpg"); var hn = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Camps/Textures/hessian_380_nor.jpg"); if (hs != null) { m.SetTexture("_BaseMap", hs); m.SetTextureScale("_BaseMap", new Vector2(3f, 3f)); m.SetColor("_BaseColor", new Color(0.78f, 0.68f, 0.44f)); } if (hn != null) { m.SetTexture("_BumpMap", hn); m.EnableKeyword("_NORMALMAP"); } EditorUtility.SetDirty(m); }   // VEGIN: dead fronds get a real fibre texture (RenderAudit: flat PalmLeaf_dead)
                            mats[i] = m;
                        }
                        r.sharedMaterials = mats;
                    }
                _palms++;
            }
        }
    }
}
