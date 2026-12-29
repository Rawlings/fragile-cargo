using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Lane CANYONART: a layered, chamfered, faceted sandstone solid (visual only) that replaces the flat primitive lip / pit-wall / pier boxes of the canyon set pieces.
    /// Footprint is a rectangle (width along local X, length along local Z) rotated by <c>yaw</c>; the top follows <c>topY</c> (world x, z -> world y) so a block can follow the road grade;
    /// the walls are stacked strata (RedRock / RedRockPale / RedRockDark bands) each stepped in or out a little, every perimeter vertex jittered, flat-shaded like the cliff kit.
    /// Gameplay colliders stay the caller's plain BoxColliders (dimensions unchanged): the visual never extends past them except the optional <c>flare</c> below the road line.
    /// </summary>
    internal static class DesertRockSolid
    {
        private static readonly string[] Bands = { "RedRock", "RedRockPale", "RedRock", "RedRockDark", "RedRock" };

        private static float Hash(int a, int b, int c, int seed)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791) ^ (uint)(seed * 2654435761u);
                h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;   // [0, 1)
            }
        }

        /// <param name="flare">metres the walls grow outward per metre below the top (0 = straight walls); capped at 2 m total</param>
        public static GameObject Build(Transform parent, string name, Vector2 centreXZ, float yawDeg, float width, float length, float bottomY, Func<float, float, float> topY,
                                       int seed, float chamfer = 0.2f, float flare = 0f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(centreXZ.x, 0f, centreXZ.y), Quaternion.Euler(0f, yawDeg, 0f));
            float hx = width * 0.5f, hz = length * 0.5f;
            float Top(float lx, float lz) { Vector3 w = go.transform.TransformPoint(new Vector3(lx, 0f, lz)); return topY(w.x, w.z); }

            // perimeter polygon (counter-clockwise seen from above), ~1.4 m per segment
            var per = new List<Vector2>(); var arc = new List<float>(); float run = 0f;
            void Side(Vector2 a, Vector2 b)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 1.4f));
                for (int i = 0; i < n; i++) { Vector2 p = Vector2.Lerp(a, b, i / (float)n); if (per.Count > 0) run += Vector2.Distance(per[per.Count - 1], p); per.Add(p); arc.Add(run); }
            }
            Side(new Vector2(-hx, -hz), new Vector2(hx, -hz)); Side(new Vector2(hx, -hz), new Vector2(hx, hz)); Side(new Vector2(hx, hz), new Vector2(-hx, hz)); Side(new Vector2(-hx, hz), new Vector2(-hx, -hz));
            int N = per.Count;
            float closeLen = run + Vector2.Distance(per[N - 1], per[0]);

            float minTop = float.MaxValue, maxTop = float.MinValue;
            var tops = new float[N];
            for (int j = 0; j < N; j++) { tops[j] = Top(per[j].x, per[j].y); minTop = Mathf.Min(minTop, tops[j]); maxTop = Mathf.Max(maxTop, tops[j]); }

            // strata boundaries from the floor up to just below the lowest top
            var bounds = new List<float> { bottomY };
            var rnd = new System.Random(seed);
            float y = bottomY;
            while (y < minTop - 0.95f) { y += 0.9f + (float)rnd.NextDouble() * 0.8f; bounds.Add(y); }
            bounds.Add(maxTop + 0.01f);   // the cap layer reaches every column's top
            int layers = bounds.Count - 1;

            int RoleIdx(int layer) { string r = Bands[(layer * 2 + (int)(Hash(layer, 5, 5, seed) * 3)) % Bands.Length]; return r == "RedRock" ? 0 : r == "RedRockPale" ? 1 : 2; }

            // ring vertex: position at height yy for perimeter index j with inset d (shrinks toward the axis)
            Vector3 RingV(int j, float yy, float d)
            {
                Vector2 p = per[j];
                float sx = Mathf.Max(0.05f, (hx - d) / hx), sz = Mathf.Max(0.05f, (hz - d) / hz);
                return new Vector3(p.x * sx, yy, p.y * sz);   // world-space y (the object sits at y = 0)
            }
            float Inset(int layer, int j, bool top)
            {
                float baseI = layer == layers - 1 ? 0f : (layer == layers - 2 ? 0.12f : 0.05f + 0.34f * Hash(layer, 0, 1, seed) * (layer % 2 == 0 ? 1f : 0.45f));
                float noise = (Hash(layer, j, top ? 2 : 3, seed) - 0.5f) * (layer == layers - 1 ? 0.16f : 0.26f);
                return Mathf.Max(0f, baseI + noise);
            }

            // flat-shaded strips: every triangle owns its vertices (RecalculateNormals then gives facets)
            var fv = new List<Vector3>(); var fuv = new List<Vector2>(); var ft = new List<List<int>> { new List<int>(), new List<int>(), new List<int>() };
            void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                int k = fv.Count; fv.Add(a); fv.Add(b); fv.Add(c); fuv.Add(ua); fuv.Add(ub); fuv.Add(uc);
                ft[sub].Add(k); ft[sub].Add(k + 1); ft[sub].Add(k + 2);
            }
            void Q(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Tri(sub, a, b, c, ua, ub, uc); Tri(sub, a, c, d, ua, uc, ud);
            }

            float us(int j) => (j < N ? arc[j] : closeLen) / 3.5f + Hash(seed, 1, 1, 1) * 3f;
            float flareAt(float yy) => Mathf.Min(2f, Mathf.Max(0f, (maxTop - yy)) * flare);
            for (int L = 0; L < layers; L++)
            {
                int sub = RoleIdx(L);
                for (int j = 0; j < N; j++)
                {
                    int j2 = (j + 1) % N;
                    // per column bottom / top heights (a column's top clamps to its terrain-following top, with the chamfer)
                    float yb0 = Mathf.Min(bounds[L], tops[j]), yb1 = Mathf.Min(bounds[L], tops[j2]);
                    float yt0 = Mathf.Min(bounds[L + 1], tops[j]), yt1 = Mathf.Min(bounds[L + 1], tops[j2]);
                    if (yt0 - yb0 < 0.005f && yt1 - yb1 < 0.005f) continue;
                    float dB0 = Inset(L, j, false) - flareAt(yb0), dB1 = Inset(L, j2, false) - flareAt(yb1), dT0 = Inset(L, j, true) - flareAt(yt0), dT1 = Inset(L, j2, true) - flareAt(yt1);
                    bool capLayer = L == layers - 1;
                    if (capLayer)
                    {   // the cap layer's top edge rolls in by `chamfer`
                        yt0 -= chamfer; yt1 -= chamfer; yb0 = Mathf.Min(yb0, yt0); yb1 = Mathf.Min(yb1, yt1);
                    }
                    Vector3 a = RingV(j, yb0, dB0), b = RingV(j2, yb1, dB1), c = RingV(j2, yt1, dT1), d = RingV(j, yt0, dT0);
                    float u0 = us(j), u1 = us(j + 1 == N ? N : j + 1);
                    Q(sub, a, d, c, b, new Vector2(u0, yb0 / 3.5f), new Vector2(u0, yt0 / 3.5f), new Vector2(u1, yt1 / 3.5f), new Vector2(u1, yb1 / 3.5f));   // winding: outward
                    if (capLayer)
                    {   // chamfer strip up to the flat top
                        Vector3 e = RingV(j, tops[j], dT0 + chamfer), f = RingV(j2, tops[j2], dT1 + chamfer);
                        Q(sub, d, c, f, e, new Vector2(u0, yt0 / 3.5f), new Vector2(u1, yt1 / 3.5f), new Vector2(u1, (yt1 + chamfer) / 3.5f), new Vector2(u0, (yt0 + chamfer) / 3.5f));
                    }

                    // ledge between this layer and the next one up (visible where the upper course steps back, or its underside where it overhangs)
                    if (L + 1 < layers)
                    {
                        float ya0 = Mathf.Min(bounds[L + 1], tops[j]), ya1 = Mathf.Min(bounds[L + 1], tops[j2]);
                        float nB0 = Inset(L + 1, j, false) - flareAt(ya0), nB1 = Inset(L + 1, j2, false) - flareAt(ya1);
                        if (Mathf.Abs(nB0 - dT0) > 0.01f || Mathf.Abs(nB1 - dT1) > 0.01f)
                        {
                            Vector3 p0 = RingV(j, ya0, dT0), p1 = RingV(j2, ya1, dT1), q1 = RingV(j2, ya1, nB1), q0 = RingV(j, ya0, nB0);
                            Q(sub, p0, p1, q1, q0, new Vector2(p0.x / 3.5f, p0.z / 3.5f), new Vector2(p1.x / 3.5f, p1.z / 3.5f), new Vector2(q1.x / 3.5f, q1.z / 3.5f), new Vector2(q0.x / 3.5f, q0.z / 3.5f));
                            Q(sub, p0, q0, q1, p1, new Vector2(p0.x / 3.5f, p0.z / 3.5f), new Vector2(q0.x / 3.5f, q0.z / 3.5f), new Vector2(q1.x / 3.5f, q1.z / 3.5f), new Vector2(p1.x / 3.5f, p1.z / 3.5f));   // underside too
                        }
                    }
                }
            }

            // flat top: a fan from the centre over the chamfer's inner ring
            {
                int sub = RoleIdx(layers - 1);
                Vector3 centre = new Vector3(0f, Top(0f, 0f), 0f);
                for (int j = 0; j < N; j++)
                {
                    int j2 = (j + 1) % N;
                    Vector3 e = RingV(j, tops[j], Inset(layers - 1, j, true) + chamfer), f = RingV(j2, tops[j2], Inset(layers - 1, j2, true) + chamfer);
                    Vector2 ue = new Vector2(e.x / 3.5f, e.z / 3.5f), uf = new Vector2(f.x / 3.5f, f.z / 3.5f), uc = new Vector2(centre.x / 3.5f, centre.z / 3.5f);
                    Tri(sub, centre, f, e, uc, uf, ue);
                }
            }

            var m = new Mesh { name = name + "Mesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(fv); m.SetUVs(0, fuv);
            m.subMeshCount = 3;
            for (int s = 0; s < 3; s++) m.SetTriangles(ft[s], s);
            m.RecalculateNormals(); m.RecalculateBounds();
            // the object sits at y = 0 with only a yaw, so the mesh y values are world y
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { DesertPlace.RoleMat("RedRock"), DesertPlace.RoleMat("RedRockPale"), DesertPlace.RoleMat("RedRockDark") };
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return go;
        }
    }
}
