using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Route-side ground dressing for the first <see cref="SpanM"/> m of road after the pyramid exit (salt flat, Salt gate, Crank Gap): CLUSTERED rock groups, lee-side scrub, bone sites,
    /// abandoned-kit sites with the tyre tracks that lead to them. Nothing is sprinkled uniformly: seeds are gated by a slow noise (bare stretches, rich pockets) and every seed builds a
    /// small coherent group. Reuses the Blender models in Art/Own/Desert (no new meshes); tracks are a baked decal ribbon on the existing FragileCargo/TyreTrack shader. Keeps >= <see cref="Clear"/> m
    /// from the road centre line (free road width stays >= 7.5 m), clear of the slapstick sites, gates' devices, the summit zone and the scatter already placed. Seeded: deterministic.
    /// </summary>
    internal static class DesertRouteDressing
    {
        private const float SpanM = 3000f, Clear = 10.5f;
        private static readonly string[] Boulders = { "Own_Desert_Boulder_01", "Own_Desert_Boulder_02", "Own_Desert_Boulder_03", "Own_Desert_Boulder_04", "Own_Desert_Boulder_05", "Own_Desert_Boulder_06" };
        private static readonly string[] Scrub = { "Own_Desert_Shrub_01", "Own_Desert_GrassClump_01", "Own_Desert_GrassTuft_01", "Own_Desert_Agave_01", "Own_Desert_Tumbleweed_01" };
        private static readonly string[] Bones = { "Own_Desert_Skull_01", "Own_Desert_Ribs_01", "Own_Desert_BonePile_01" };
        private static readonly string[] Kit = { "Own_Desert_TractionBoards_01", "Own_Desert_Saddles_01", "Own_Desert_Driftwood_01", "Own_Desert_Driftwood_02", "Own_Desert_SandBoards_01" };

        private static System.Random _rng;
        private static Dictionary<long, List<Vector3>> _placed;
        private static Transform _parent;
        private static readonly List<Vector3> TrackV = new List<Vector3>(); private static readonly List<Vector2> TrackUv = new List<Vector2>(); private static readonly List<Color32> TrackC = new List<Color32>(); private static readonly List<int> TrackT = new List<int>();
        private static int _nRock, _nScrub, _nBone, _nKit, _nTrack;

        internal static void Build(Transform root)
        {
            _rng = new System.Random(20261219); _placed = new Dictionary<long, List<Vector3>>();
            _nRock = _nScrub = _nBone = _nKit = _nTrack = 0; TrackV.Clear(); TrackUv.Clear(); TrackC.Clear(); TrackT.Clear();
            var go = new GameObject("DesertRouteDressing"); go.transform.SetParent(root, false); _parent = go.transform;
            Transform scatter = root.Find("DesertScatter");
            if (scatter != null)
                foreach (Transform kind in scatter)
                {
                    float r = kind.name == "Boulder" || kind.name == "Outcrop" || kind.name == "Mesa" || kind.name == "Arch" ? 3.2f : kind.name == "DeadTree" || kind.name == "Saguaro" ? 1.6f : 0.9f;
                    foreach (Transform c in kind) Add(new Vector2(c.position.x, c.position.z), r);
                }

            var track = DesertLayout.Track; var arcs = DesertLayout.TrackArc;
            int i0 = DesertLayout.SpiralCount + 2; float a0 = arcs[i0], a = a0 + 25f;
            var keep = new List<Vector2> { new Vector2(DesertLayout.BaseCamp.x, DesertLayout.BaseCamp.z) };
            foreach (int c in DesertLayout.CheckpointIndex) keep.Add(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z));
            int clusters = 0;
            for (int i = i0; i < track.Length - 2 && arcs[i] < a0 + SpanM; i++)
            {
                if (arcs[i] < a) continue;
                a = arcs[i] + 9f + (float)_rng.NextDouble() * 16f;
                Vector2 dir = (track[i + 1] - track[i - 1]).normalized, nrm = new Vector2(-dir.y, dir.x);
                float side = _rng.NextDouble() < 0.5 ? -1f : 1f, lat = Clear + 1.5f + Mathf.Pow((float)_rng.NextDouble(), 1.3f) * 24f;
                Vector2 c = track[i] + nrm * side * lat;
                // slow noise gate: bare stretches and rich pockets instead of an even sprinkle
                float rich = 0.5f + 0.5f * Mathf.Sin(arcs[i] * 0.0123f + 1.7f) * Mathf.Sin(arcs[i] * 0.0047f + 0.6f) + 0.3f * Mathf.Sin(arcs[i] * 0.031f);
                if (_rng.NextDouble() > Mathf.Clamp(rich + 0.5f, 0.4f, 0.97f)) continue;
                if (!Valid(c, 2.5f, keep)) continue;
                double t = _rng.NextDouble();
                if (t < 0.34) RockGroup(c, side * -1f, nrm);
                else if (t < 0.58) ScrubPatch(c);
                else if (t < 0.65) BoneSite(c);   // 2026-12-19: bones were ~21 items (too many): bone sites 14 % -> 7 % of clusters, kit skull 40 %
                else KitSite(c, track[i], dir, nrm * side);
                clusters++;
            }

            BakeTracks();
            Debug.Log("[RouteDressing] arc " + a0.ToString("0") + ".." + (a0 + SpanM).ToString("0") + ": clusters=" + clusters + " rocks=" + _nRock + " scrub=" + _nScrub + " bones=" + _nBone + " kit=" + _nKit + " trackStrips=" + _nTrack);
        }

        // ------------------------------------------------------------------------------------------------------ groups
        private static void RockGroup(Vector2 c, float lee, Vector2 nrm)
        {
            float big = Rnd(0.95f, 1.75f);
            float dl = Mathf.Abs(Vector2.Dot(c - NearestTrackPoint(c), nrm));
            if (Put(Boulders[_rng.Next(Boulders.Length)], c, big, 0.5f, 0.22f, dl > 12.5f && big > 1.15f)) _nRock++;
            int n = 2 + _rng.Next(5);
            for (int k = 0; k < n; k++)
            {
                Vector2 p = c + Gauss() * 2.6f * big;
                if (Valid(p, 0.5f, null) && Put(Boulders[_rng.Next(Boulders.Length)], p, Rnd(0.3f, 0.8f) * Mathf.Lerp(1f, big, 0.4f), 0.5f, 0.3f, false)) _nRock++;
            }

            if (_rng.NextDouble() < 0.35)
            {
                Vector2 p = c + Gauss() * 3.4f;
                if (Valid(p, 1.6f, null) && Put("Own_Desert_RockPile_01", p, Rnd(0.7f, 1.1f), 1.2f, 0.12f, false)) _nRock++;
            }

            // lee-side scrub: the sand and brush gather on the side away from the wind (here: away from the road side)
            int sn = 2 + _rng.Next(5);
            for (int k = 0; k < sn; k++)
            {
                Vector2 p = c + nrm * -1f * 0f + Gauss() * 3.2f * big; p += (c - NearestTrackPoint(c)).normalized * 1.4f;
                if (Valid(p, 0.5f, null) && Put(Scrub[_rng.Next(3)], p, Rnd(0.8f, 1.5f), 0.6f, 0.05f, false)) _nScrub++;
            }
        }

        private static void ScrubPatch(Vector2 c)
        {
            int n = 5 + _rng.Next(7); float r = Rnd(3f, 6f);
            for (int k = 0; k < n; k++)
            {
                Vector2 p = c + Gauss() * r * 0.55f;
                int ty = _rng.NextDouble() < 0.18 ? 3 + _rng.Next(2) : _rng.Next(3);
                if (Valid(p, 0.6f, null) && Put(Scrub[ty], p, Rnd(0.8f, 1.6f), 0.6f, 0.05f, false)) _nScrub++;
            }

            if (_rng.NextDouble() < 0.3 && Valid(c, 0.5f, null) && Put(Boulders[_rng.Next(Boulders.Length)], c + Gauss() * 1.5f, Rnd(0.4f, 0.9f), 0.5f, 0.25f, false)) _nRock++;
        }

        private static void BoneSite(Vector2 c)
        {
            int n = 1 + _rng.Next(2);
            for (int k = 0; k < n; k++)
            {
                Vector2 p = c + Gauss() * 0.9f;   // tight: one carcass, not a sprinkle
                if (Valid(p, 0.6f, null) && Put(Bones[_rng.Next(Bones.Length)], p, Rnd(0.9f, 1.4f), 0.5f, 0.02f, false)) _nBone++;
            }

            for (int k = 0; k < 3; k++)
            {
                Vector2 p = c + Gauss() * 2.6f;
                if (Valid(p, 0.5f, null) && Put(Scrub[1 + _rng.Next(2)], p, Rnd(0.8f, 1.3f), 0.6f, 0.05f, false)) _nScrub++;
            }
        }

        /// <summary>An abandoned-kit site (sand boards, saddles, driftwood, a skull) at the end of a pair of tyre tracks that pull off the road: somebody got stuck here.</summary>
        private static void KitSite(Vector2 c, Vector2 roadPt, Vector2 dir, Vector2 outward)
        {
            int n = 1 + _rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                Vector2 p = c + Gauss() * 1.4f;
                if (Valid(p, 2.0f, null) && Put(Kit[_rng.Next(Kit.Length)], p, Rnd(0.9f, 1.25f), 0.8f, 0.03f, false, 2.4f)) _nKit++;
            }

            if (_rng.NextDouble() < 0.4 && Valid(c + Gauss() * 2f, 0.5f, null) && Put(Bones[0], c + Gauss() * 2f, Rnd(0.9f, 1.2f), 0.5f, 0.02f, false)) _nBone++;
            Tracks(roadPt + outward * 4.5f, c - outward * 2.4f, dir);
        }

        // ------------------------------------------------------------------------------------------------------ tyre tracks (one baked ribbon mesh)
        private static void Tracks(Vector2 from, Vector2 to, Vector2 dir)
        {
            float len = Vector2.Distance(from, to); if (len < 8f) return;
            Vector2 mid = (from + to) * 0.5f + new Vector2(-dir.y, dir.x) * Rnd(-0.18f, 0.18f) * len + dir * Rnd(-0.25f, 0.25f) * len;
            int steps = Mathf.CeilToInt(len / 1.15f);
            for (int w = -1; w <= 1; w += 2)
            {
                float seed = (float)_rng.NextDouble() * 50f; int baseIdx = TrackV.Count; float uv = 0f; Vector2 prev = from;
                for (int s = 0; s <= steps; s++)
                {
                    float u = s / (float)steps;
                    Vector2 p = (1f - u) * (1f - u) * from + 2f * u * (1f - u) * mid + u * u * to;
                    Vector2 tg = (2f * (1f - u) * (mid - from) + 2f * u * (to - mid)).normalized, nr = new Vector2(-tg.y, tg.x);
                    Vector2 a = p + nr * (w * 0.85f - 0.2f), b = p + nr * (w * 0.85f + 0.2f);
                    if (s > 0) uv += Vector2.Distance(p, prev) * 1.6f; prev = p;
                    float fade = Mathf.SmoothStep(0f, 1f, u / 0.18f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.12f);
                    float gap = Mathf.Clamp01((Mathf.PerlinNoise(seed + u * 9f, 3.1f) - 0.28f) * 4f);   // broken where the sand shifted
                    byte al = (byte)(255f * fade * gap * 0.62f);
                    TrackV.Add(new Vector3(a.x, DesertPlace.Ground(a.x, a.y) + 0.05f, a.y)); TrackV.Add(new Vector3(b.x, DesertPlace.Ground(b.x, b.y) + 0.05f, b.y));
                    TrackUv.Add(new Vector2(0f, uv)); TrackUv.Add(new Vector2(1f, uv));
                    TrackC.Add(new Color32(255, 255, 255, al)); TrackC.Add(new Color32(255, 255, 255, al));
                    if (s > 0) { int q = baseIdx + s * 2; TrackT.Add(q - 2); TrackT.Add(q - 1); TrackT.Add(q); TrackT.Add(q); TrackT.Add(q - 1); TrackT.Add(q + 1); }
                }

                _nTrack++;
            }
        }

        private static void BakeTracks()
        {
            if (TrackV.Count == 0) return;
            const string Dir = "Assets/_Project/Art/Water";
            System.IO.Directory.CreateDirectory(Dir);
            var mesh = new Mesh { name = "RouteTracks", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(TrackV); mesh.SetUVs(0, TrackUv); mesh.SetColors(TrackC); mesh.SetTriangles(TrackT, 0); mesh.RecalculateBounds();
            AssetDatabase.DeleteAsset(Dir + "/RouteTracks.asset"); AssetDatabase.CreateAsset(mesh, Dir + "/RouteTracks.asset");
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/RouteTread.asset");
            if (tex == null)
            {
                const int W = 32, H = 32; var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (W - 1f) * 2f - 1f, v = y / (float)H;
                        float chev = Mathf.Abs(Mathf.Repeat(v * 2f + Mathf.Abs(u) * 0.55f, 1f) - 0.5f) * 2f, bar = chev > 0.45f ? 1f : 0.72f, edge = 1f - Mathf.Clamp01((Mathf.Abs(u) - 0.55f) / 0.45f);
                        px[y * W + x] = new Color32(16, 11, 7, (byte)(Mathf.Clamp01(bar * edge) * 255f));
                    }

                tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "RouteTread", wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                tex.SetPixels32(px); tex.Apply(true, false); AssetDatabase.CreateAsset(tex, Dir + "/RouteTread.asset");
            }

            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoTyreTrack");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/RouteTracks.mat");
            if (mat == null) { mat = new Material(sh) { name = "RouteTracks" }; AssetDatabase.CreateAsset(mat, Dir + "/RouteTracks.mat"); }
            mat.shader = sh; mat.SetTexture("_BaseMap", tex); mat.SetColor("_Tint", new Color(0.20f, 0.12f, 0.07f)); mat.renderQueue = 2990;
            EditorUtility.SetDirty(mat);
            var go = new GameObject("RouteTracks"); go.transform.SetParent(_parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        // ------------------------------------------------------------------------------------------------------ helpers
        private static bool Put(string model, Vector2 p, float scale, float footprint, float sink, bool collider, float exclude = 0f)
        {
            GameObject g = DesertPlace.Put(model, _parent, p.x, p.y, Rnd(0f, 360f), scale, footprint, sink, collider);
            if (g == null) return false;
            Add(p, Mathf.Max(exclude, 0.55f * scale + (collider ? 0.6f : 0f)));
            return true;
        }

        private static Vector2 NearestTrackPoint(Vector2 p) { DesertLayout.NearestTrack(p, 400f, out _, out int k); return DesertLayout.Track[Mathf.Max(k, 0)]; }

        private static bool Valid(Vector2 p, float r, List<Vector2> keep)
        {
            if (p.x < DesertLayout.MinX + 60f || p.x > DesertLayout.MaxX - 60f || p.y < DesertLayout.MinZ + 60f || p.y > DesertLayout.MaxZ - 60f) return false;
            if (PyramidLayout.Metric(p.x, p.y) < PyramidLayout.OuterR + r + 14f) return false;
            if (DesertLayout.NearestTrack(p, Clear + r, out _, out _)) return false;   // free road width stays >= 7.5 m (centre line to prop edge >= 10.5 m)
            if (SummitClear.Contains(new Vector3(p.x, DesertPlace.Ground(p.x, p.y), p.y))) return false;
            if (keep != null) foreach (Vector2 k in keep) if ((p - k).sqrMagnitude < 45f * 45f) return false;
            if (DesertExtendBuild.Blocks(p) || DesertSlapstick.GustBlocks(p, r) || DesertSlapstick.CausewayBlocks(p, r) || DesertSlapstick.AvenueBlocks(p, r)) return false;
            for (int i = 0; i < SlapstickTerrain.Count; i++)
            {
                SlapstickTerrain.Site st = SlapstickTerrain.Sites[i]; if (st.Flat) continue;
                Vector2 d = p - st.F.P; float s = Vector2.Dot(d, st.F.D), l = Vector2.Dot(d, st.F.R);
                bool near = st.Trench ? s > st.G0 - 16f && s < st.G1 + 16f && Mathf.Abs(l) < SlapstickTerrain.Lh + 8f : Mathf.Abs(s) < st.TopHalf + st.Run + 6f && Mathf.Abs(l) < SlapstickTerrain.Lh + 70f;
                if (near || (Mathf.Abs(s) < 40f && Mathf.Abs(l) < 34f)) return false;   // site devices, plates, tarps, ramps, winch
            }

            float g = DesertPlace.Ground(p.x, p.y);
            if (Mathf.Abs(DesertPlace.Ground(p.x + 2f, p.y) - DesertPlace.Ground(p.x - 2f, p.y)) > 1.2f || Mathf.Abs(DesertPlace.Ground(p.x, p.y + 2f) - DesertPlace.Ground(p.x, p.y - 2f)) > 1.2f) return false;
            int cx = Mathf.FloorToInt(p.x / 12f), cz = Mathf.FloorToInt(p.y / 12f);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int z = cz - 1; z <= cz + 1; z++)
                    if (_placed.TryGetValue(Key(x, z), out var list))
                        foreach (Vector3 q in list) if ((p - new Vector2(q.x, q.y)).sqrMagnitude < (r + q.z) * (r + q.z) * 0.6f) return false;
            return g > -100f;
        }

        private static void Add(Vector2 p, float r)
        {
            long key = Key(Mathf.FloorToInt(p.x / 12f), Mathf.FloorToInt(p.y / 12f));
            if (!_placed.TryGetValue(key, out var l)) _placed[key] = l = new List<Vector3>();
            l.Add(new Vector3(p.x, p.y, r));
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        private static float Rnd(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        private static Vector2 Gauss() { double u = 1.0 - _rng.NextDouble(), v = _rng.NextDouble(); double r = System.Math.Sqrt(-2.0 * System.Math.Log(u)); return new Vector2((float)(r * System.Math.Cos(2 * System.Math.PI * v)), (float)(r * System.Math.Sin(2 * System.Math.PI * v))); }
    }
}
