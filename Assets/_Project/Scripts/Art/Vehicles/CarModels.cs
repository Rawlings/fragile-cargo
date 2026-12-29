using System.Collections.Generic;

using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// A parked car for the store's car park and the road outside: four shapes (hatch, estate, SUV, van) lofted from rounded cross-sections (smooth body,
    /// raked glass house, painted roof, pillars, arches with trim, five-spoke wheels, lamps, grille, mirrors, plates with invented numbers). Written into a
    /// <see cref="ProcMesh.Bank"/> in world space, so a whole car park is a handful of draws. Nose along local +Z, pivot on the ground under the middle.
    /// The shapes are built once and cached; everything is a pure function of its arguments, so every peer builds the same cars. Visual only.
    /// </summary>
    internal static partial class CarModels
    {
        public enum Model { Hatch, Estate, Suv, Van, Wagon, Bus }

        /// <summary>Dull car-park colours: silver, white, black, graphite, red, navy, green, beige, light blue.</summary>
        public static readonly Color[] Paints =
        {
            new Color(0.70f, 0.71f, 0.74f), new Color(0.90f, 0.90f, 0.88f), new Color(0.07f, 0.075f, 0.09f), new Color(0.26f, 0.27f, 0.30f),
            new Color(0.55f, 0.09f, 0.10f), new Color(0.12f, 0.20f, 0.40f), new Color(0.15f, 0.30f, 0.23f), new Color(0.62f, 0.56f, 0.44f), new Color(0.46f, 0.60f, 0.72f),
        };

        /// <summary>A model from a roll of 0..9: half hatchbacks, then estates, SUVs and the odd van.</summary>
        public static Model Pick(int roll) => roll < 5 ? Model.Hatch : roll < 7 ? Model.Estate : roll < 9 ? Model.Suv : Model.Van;

        public const int Plates = 32;

        // ---- Shapes -----------------------------------------------------------------------------------------------------

        private sealed class Spec
        {
            public float Nose, Tail, Half, Yb, Belt, Roof, Cowl, ScreenTop, RoofEnd, DeckZ, RearExp, CabinHalf, CabinTaper, Front, Rear, TyreR, TyreW, NoseLen, TailLen, GlassEnd;
            public bool Painted, Rails;
            public float[] Top;   // (z, y) pairs, nose to tail
        }

        private static readonly Spec[] Specs =
        {
            new Spec { Nose = 1.95f, Tail = -2.05f, Half = 0.82f, Yb = 0.20f, Belt = 0.94f, Roof = 1.46f, Cowl = 0.85f, ScreenTop = 0.20f, RoofEnd = -0.95f, DeckZ = -1.60f, RearExp = 1.7f,
                CabinHalf = 0.72f, CabinTaper = 0.14f, Front = 1.30f, Rear = -1.30f, TyreR = 0.31f, TyreW = 0.20f, NoseLen = 0.42f, TailLen = 0.36f,
                Top = new[] { 1.95f, 0.62f, 1.55f, 0.78f, 0.90f, 0.93f, -1.20f, 0.94f, -1.75f, 0.92f, -2.05f, 0.84f } },
            new Spec { Nose = 2.20f, Tail = -2.40f, Half = 0.84f, Yb = 0.21f, Belt = 0.95f, Roof = 1.48f, Cowl = 0.95f, ScreenTop = 0.35f, RoofEnd = -1.60f, DeckZ = -2.20f, RearExp = 3.0f,
                CabinHalf = 0.75f, CabinTaper = 0.12f, Front = 1.38f, Rear = -1.38f, TyreR = 0.33f, TyreW = 0.21f, NoseLen = 0.42f, TailLen = 0.30f, Rails = true,
                Top = new[] { 2.20f, 0.64f, 1.75f, 0.82f, 1.00f, 0.95f, -2.00f, 0.97f, -2.40f, 0.95f } },
            new Spec { Nose = 2.20f, Tail = -2.30f, Half = 0.90f, Yb = 0.29f, Belt = 1.10f, Roof = 1.70f, Cowl = 0.95f, ScreenTop = 0.40f, RoofEnd = -1.75f, DeckZ = -2.15f, RearExp = 3.5f,
                CabinHalf = 0.80f, CabinTaper = 0.12f, Front = 1.35f, Rear = -1.35f, TyreR = 0.38f, TyreW = 0.24f, NoseLen = 0.40f, TailLen = 0.26f, Rails = true,
                Top = new[] { 2.20f, 0.78f, 1.75f, 0.98f, 1.00f, 1.10f, -2.00f, 1.12f, -2.30f, 1.08f } },
            new Spec { Nose = 2.35f, Tail = -2.45f, Half = 0.90f, Yb = 0.28f, Belt = 1.05f, Roof = 1.95f, Cowl = 1.10f, ScreenTop = 0.60f, RoofEnd = -2.38f, DeckZ = -2.38f, RearExp = 1f,
                CabinHalf = 0.86f, CabinTaper = 0.03f, Front = 1.50f, Rear = -1.45f, TyreR = 0.34f, TyreW = 0.20f, NoseLen = 0.45f, TailLen = 0.10f, Painted = true, GlassEnd = -0.20f,
                Top = new[] { 2.35f, 0.72f, 1.95f, 0.88f, 1.50f, 0.98f, 1.05f, 1.04f, -2.40f, 1.05f, -2.45f, 1.03f } },
            // Expedition station wagon: 4.6 m x 1.8 m, wheels on the physics axles (+-1.3 m), long roof, near-vertical tailgate.
            new Spec { Nose = 2.30f, Tail = -2.30f, Half = 0.90f, Yb = 0.30f, Belt = 1.00f, Roof = 1.62f, Cowl = 1.05f, ScreenTop = 0.40f, RoofEnd = -2.05f, DeckZ = -2.26f, RearExp = 4f,
                CabinHalf = 0.80f, CabinTaper = 0.12f, Front = 1.30f, Rear = -1.30f, TyreR = 0.35f, TyreW = 0.24f, NoseLen = 0.40f, TailLen = 0.22f, Rails = false,
                Top = new[] { 2.30f, 0.66f, 1.85f, 0.72f, 1.20f, 0.80f, 1.05f, 0.97f, 0.40f, 1.0f, -2.0f, 1.0f, -2.30f, 0.98f } }, // low bonnet: seen from the driver's eye it must not fill the view
        };

        private struct Station { public float Z, A, Yb, Yt, Rb, Rt, Taper; }

        private const int M = 15;   // points in a ring

        private static float TopY(Spec s, float z)
        {
            var p = s.Top;
            if (z >= p[0]) return p[1];
            for (int i = 2; i < p.Length; i += 2)
                if (z >= p[i]) return Mathf.Lerp(p[i + 1], p[i - 1], Mathf.InverseLerp(p[i], p[i - 2], z));
            return p[p.Length - 1];
        }

        // The plan of the nose and tail: a rounded end that stops at 61% of the width, so the face is flat and the corners are round.
        private static float EndFactor(float t) => Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, 2.6f)), 1f / 2.6f);

        private static Station BodyAt(Spec s, float z, float t) => new Station
        {
            Z = z, A = s.Half * EndFactor(t), Yb = s.Yb + 0.10f * t * t, Rb = 0.09f + 0.05f * t, Rt = 0.12f + 0.10f * t, Taper = 0.04f,
            Yt = Mathf.Max(TopY(s, z), s.Yb + 0.30f),
        };

        private static List<Station> BodyStations(Spec s)
        {
            var list = new List<Station>();
            float[] tt = { 0.88f, 0.8f, 0.6f, 0.3f, 0f };
            foreach (float t in tt) list.Add(BodyAt(s, s.Tail + s.TailLen - s.TailLen * t / 0.88f, t));
            float z0 = s.Tail + s.TailLen, z1 = s.Nose - s.NoseLen;
            int n = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) / 0.5f));
            for (int i = 1; i < n; i++) list.Add(BodyAt(s, Mathf.Lerp(z0, z1, i / (float)n), 0f));
            for (int i = 0; i < tt.Length; i++)
            {
                float t = tt[tt.Length - 1 - i];
                list.Add(BodyAt(s, z1 + s.NoseLen * t / 0.88f, t));
            }
            return list;
        }

        private static float CabinH(Spec s, float z)
        {
            float full = s.Roof - s.Belt, h;
            if (z >= s.ScreenTop) h = full * (1f - Mathf.Pow(Mathf.Clamp01((z - s.ScreenTop) / (s.Cowl - s.ScreenTop)), 1.5f));
            else if (z >= s.RoofEnd) h = full;
            else h = full * (1f - Mathf.Pow(Mathf.Clamp01((s.RoofEnd - z) / (s.RoofEnd - s.DeckZ)), s.RearExp));
            return Mathf.Max(0.01f, h);
        }

        private static Station CabinAt(Spec s, float z)
        {
            float full = s.Roof - s.Belt, h = CabinH(s, z), k = Mathf.Clamp01(h / full);
            return new Station { Z = z, A = s.CabinHalf * (0.88f + 0.12f * Mathf.Clamp01(k * 3f)), Yb = s.Belt - 0.03f, Yt = s.Belt + h, Rb = 0f, Rt = Mathf.Min(0.22f, h * 0.55f), Taper = s.CabinTaper * k };
        }

        private static List<float> CabinZs(Spec s)
        {
            var zs = new List<float> { s.Cowl, s.ScreenTop, (s.ScreenTop + s.RoofEnd) * 0.5f, s.RoofEnd, s.DeckZ };
            foreach (float t in new[] { 0.25f, 0.5f, 0.75f, 0.92f }) zs.Add(Mathf.Lerp(s.ScreenTop, s.Cowl, t));
            if (!s.Painted) foreach (float t in new[] { 0.2f, 0.42f, 0.62f, 0.8f, 0.92f }) zs.Add(Mathf.Lerp(s.RoofEnd, s.DeckZ, t));
            else { zs.Add(s.GlassEnd); zs.Add(-1.0f); zs.Add(-1.8f); }
            zs.Sort();
            for (int i = zs.Count - 1; i > 0; i--) if (zs[i] - zs[i - 1] < 0.01f) zs.RemoveAt(i);
            return zs;
        }

        // One ring of the cross-section, right half bottom to top then mirrored: indices 3..11 are the roof's upper corners and top.
        private static void Ring(Station s, Vector2[] r)
        {
            float a = Mathf.Max(0.02f, s.A), yb = s.Yb, yt = Mathf.Max(s.Yt, s.Yb + 0.01f);
            float rb = Mathf.Min(s.Rb, (yt - yb) * 0.4f), taper = Mathf.Min(s.Taper, a * 0.5f);
            float rt = Mathf.Max(0f, Mathf.Min(s.Rt, Mathf.Min((yt - yb) * 0.45f, a - taper)));
            float xs = a - taper;
            r[0] = new Vector2(a - rb, yb);
            r[1] = new Vector2(a - rb + rb * 0.7071f, yb + rb * 0.2929f);
            r[2] = new Vector2(a, yb + rb);
            var c = new Vector2(xs - rt, yt - rt);
            for (int i = 0; i < 4; i++)
            {
                float p = i * 30f * Mathf.Deg2Rad;
                r[3 + i] = c + new Vector2(Mathf.Cos(p), Mathf.Sin(p)) * rt;
            }
            r[7] = new Vector2(0f, yt);
            for (int i = 0; i < 7; i++) r[8 + i] = new Vector2(-r[6 - i].x, r[6 - i].y);
        }

        private static Vector3 RingPoint(Station s, int k)
        {
            var r = new Vector2[M];
            Ring(s, r);
            return new Vector3(r[k].x, r[k].y, s.Z);
        }

        /// <summary>Stations tail to nose become a smooth skin (k0..k1 of each ring; the whole ring closes round), pushed out by <paramref name="push"/>.</summary>
        private static Mesh Loft(List<Station> stations, int k0, int k1, bool caps, float push, string name)
        {
            int n = k1 - k0 + 1, rows = stations.Count;
            bool wrap = n == M;
            var verts = new List<Vector3>(rows * n + 2 * (M + 1));
            var tris = new List<int>();
            var ring = new Vector2[M];
            for (int j = 0; j < rows; j++)
            {
                Ring(stations[j], ring);
                var centre = new Vector2(0f, (stations[j].Yb + stations[j].Yt) * 0.5f);
                for (int k = k0; k <= k1; k++)
                {
                    var p = ring[k];
                    if (push > 0f) p += (p - centre).normalized * push;
                    verts.Add(new Vector3(p.x, p.y, stations[j].Z));
                }
            }
            int edges = wrap ? n : n - 1;
            for (int j = 0; j + 1 < rows; j++)
                for (int e = 0; e < edges; e++)
                {
                    int e2 = (e + 1) % n;
                    int a = j * n + e, b = j * n + e2, c = (j + 1) * n + e2, d = (j + 1) * n + e;
                    tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d);
                }
            if (caps && wrap)
                foreach (int end in new[] { 0, rows - 1 })
                {
                    Ring(stations[end], ring);
                    var st = stations[end];
                    int centre = verts.Count;
                    verts.Add(new Vector3(0f, (st.Yb + st.Yt) * 0.5f, st.Z));
                    int first = verts.Count;
                    for (int k = 0; k < M; k++) verts.Add(new Vector3(ring[k].x, ring[k].y, st.Z));
                    for (int k = 0; k < M; k++)
                    {
                        int k2 = (k + 1) % M;
                        if (end == rows - 1) { tris.Add(centre); tris.Add(first + k); tris.Add(first + k2); }
                        else { tris.Add(centre); tris.Add(first + k2); tris.Add(first + k); }
                    }
                }
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();

        // kind: 0 body, 1 glass house (glass part), 2 roof panel, 3 painted rear box (van)
        private static Mesh MeshOf(Model model, int kind)
        {
            int key = (int)model * 8 + kind;
            if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
            var s = Specs[(int)model];
            Mesh mesh;
            if (kind == 0) mesh = Loft(BodyStations(s), 0, M - 1, true, 0f, "Car body");
            else
            {
                var all = CabinZs(s);
                var list = new List<Station>();
                if (kind == 1) foreach (float z in all) { if (!s.Painted || z >= s.GlassEnd - 0.001f) list.Add(CabinAt(s, z)); }
                else if (kind == 3) foreach (float z in all) { if (z <= s.GlassEnd + 0.001f) list.Add(CabinAt(s, z)); }
                else
                {
                    float last = s.Painted ? s.GlassEnd : s.RoofEnd;
                    foreach (float z in new[] { last, (last + s.ScreenTop) * 0.5f, s.ScreenTop }) list.Add(CabinAt(s, z));
                }
                mesh = kind == 2 ? Loft(list, 3, 11, false, 0.008f, "Car roof") : Loft(list, 0, M - 1, true, 0f, kind == 1 ? "Car glass" : "Car box");
            }
            meshes[key] = mesh;
            return mesh;
        }

        // ---- Materials and plates ---------------------------------------------------------------------------------------

        private static Texture2D plateAtlas;
        private static Material plateFront, plateRear;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { plateFront = plateRear = null; }   // the shapes and the atlas are HideAndDontSave and outlive a session

        private static Material PlateMaterial(bool rear)
        {
            if (rear ? plateRear != null : plateFront != null) return rear ? plateRear : plateFront;
            if (plateAtlas == null) plateAtlas = MakePlates();
            var colour = rear ? new Color(1f, 0.80f, 0.16f) : Color.white;
            Material tint = ArtMaterials.Tint(colour);
            if (tint == null) return null;
            var m = new Material(tint) { name = rear ? "Car plate rear" : "Car plate front", hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", plateAtlas);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", plateAtlas);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            m.color = colour;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
            if (rear) plateRear = m; else plateFront = m;
            return m;
        }

        // 4 x 8 plates of 128 x 32: seven invented characters in the 5 x 7 pixel font, a dark rim. Consonants only, so nothing spells a word.
        private const string Charset = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        private static readonly int[] Font =
        {
            0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11,   // A
            0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E,   // B
            0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E,   // C
            0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E,   // D
            0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F,   // E
            0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10,   // F
            0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F,   // G
            0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11,   // H
            0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E,   // I
            0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C,   // J
            0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11,   // K
            0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F,   // L
            0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11,   // M
            0x11, 0x11, 0x19, 0x15, 0x13, 0x11, 0x11,   // N
            0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E,   // O
            0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10,   // P
            0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D,   // Q
            0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11,   // R
            0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E,   // S
            0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04,   // T
            0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E,   // U
            0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04,   // V
            0x11, 0x11, 0x11, 0x15, 0x15, 0x15, 0x0A,   // W
            0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11,   // X
            0x11, 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04,   // Y
            0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F,   // Z
            0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E,   // 0
            0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E,   // 1
            0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F,   // 2
            0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E,   // 3
            0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02,   // 4
            0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E,   // 5
            0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E,   // 6
            0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08,   // 7
            0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E,   // 8
            0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C,   // 9
        };

        /// <summary>One pixel of the 5 x 7 font (A-Z, 0-9), row 0 at the top, for the car park's painted lettering.</summary>
        internal static bool GlyphBit(char c, int col, int row)
        {
            int g = Charset.IndexOf(c);
            return g >= 0 && col >= 0 && col < 5 && row >= 0 && row < 7 && ((Font[g * 7 + row] >> (4 - col)) & 1) != 0;
        }

        private static string PlateText(int i)
        {
            const string consonants = "BCDFGHJKLMNPRSTVWXYZ";
            char L(int k) => consonants[Mathf.FloorToInt(DecorHash(i, k) * consonants.Length) % consonants.Length];
            char D(int k) => (char)('0' + Mathf.FloorToInt(DecorHash(i, k) * 10f) % 10);
            return "" + L(1) + L(2) + D(3) + D(4) + " " + L(5) + L(6) + L(7);
        }

        private static float DecorHash(int a, int b) => ArtShapes.Hash01(a, b, 8801);

        private static Texture2D MakePlates()
        {
            const int cw = 128, ch = 32, cols = 4, rows = 8;
            var px = new Color32[cols * cw * rows * ch];
            var paper = new Color32(244, 243, 236, 255);
            var ink = new Color32(18, 18, 22, 255);
            for (int cell = 0; cell < cols * rows; cell++)
            {
                int ox = (cell % cols) * cw, oy = (cell / cols) * ch;
                string text = PlateText(cell);
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        bool rim = x < 2 || x >= cw - 2 || y < 2 || y >= ch - 2;
                        bool on = rim;
                        if (!rim)
                        {
                            int fy = ch - 1 - y;                  // from the top of the plate
                            float gx = (x - 8f) / 15f;
                            int ci = Mathf.FloorToInt(gx);
                            if (gx >= 0f && ci < text.Length && text[ci] != ' ')
                            {
                                int col = Mathf.FloorToInt((gx - ci) * 15f / 2.4f), row = Mathf.FloorToInt((fy - 5.5f) / 3f);
                                int g = Charset.IndexOf(text[ci]);
                                if (g >= 0 && col >= 0 && col < 5 && row >= 0 && row < 7) on = ((Font[g * 7 + row] >> (4 - col)) & 1) != 0;
                            }
                        }
                        px[(oy + y) * cols * cw + ox + x] = on ? ink : paper;
                    }
            }
            var t = new Texture2D(cols * cw, rows * ch, TextureFormat.RGBA32, true) { name = "Car plates", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        // ---- Building ---------------------------------------------------------------------------------------------------

        /// <summary>A full-detail car in world space. <paramref name="plate"/> picks one of <see cref="Plates"/> invented numbers.</summary>
        public static void Build(ProcMesh.Bank bank, Vector3 at, float yaw, Color paint, Model model, int plate, bool shadows = true, bool wheels = true)
        {
            var s = Specs[(int)model];
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var move = Matrix4x4.TRS(at, rot, Vector3.one);
            Vector3 P(float x, float y, float z) => at + rot * new Vector3(x, y, z);

            var body = bank.Of(paint, 0.62f, 0.3f, shadows);
            var glass = bank.Of(new Color(0.05f, 0.07f, 0.09f), 0.92f, 0.4f, false);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            var chrome = bank.Of(new Color(0.78f, 0.80f, 0.83f), 0.75f, 0.9f, false);
            var tyre = bank.Of(new Color(0.045f, 0.045f, 0.05f), 0.15f, 0f, shadows);
            var alloy = bank.Of(new Color(0.66f, 0.68f, 0.72f), 0.6f, 0.85f, false);
            var lamp = bank.Of(ArtMaterials.Glow("Car headlamp", new Color(1f, 0.97f, 0.86f), 1.1f), false);
            var tail = bank.Of(ArtMaterials.Glow("Car tail lamp", new Color(0.85f, 0.05f, 0.04f), 1.0f), false);
            var front = bank.Of(PlateMaterial(false), false);
            var rear = bank.Of(PlateMaterial(true), false);

            body.Add(MeshOf(model, 0), move);
            glass.Add(MeshOf(model, 1), move);
            body.Add(MeshOf(model, 2), move);
            if (s.Painted) body.Add(MeshOf(model, 3), move);
            dark.Box(P(0f, s.Yb - 0.02f, (s.Nose + s.Tail) * 0.5f), new Vector3(s.Half * 1.7f, 0.05f, s.Nose - s.Tail - 0.6f), rot);

            float fw = s.Half * EndFactor(0.88f);
            float noseTop = TopY(s, s.Nose), noseBot = s.Yb + 0.077f, tailTop = TopY(s, s.Tail);
            // Front: valance, grille in a chrome frame, lamps, plate.
            dark.Box(P(0f, noseBot + 0.07f, s.Nose - 0.01f), new Vector3(fw * 1.92f, 0.14f, 0.05f), rot);
            dark.Box(P(0f, noseBot + 0.17f, s.Nose - 0.005f), new Vector3(fw * 0.95f, 0.085f, 0.04f), rot);
            chrome.Box(P(0f, noseBot + 0.17f, s.Nose + 0.005f), new Vector3(fw * 0.98f, 0.012f, 0.02f), rot);
            foreach (float sx in new[] { -1f, 1f })
            {
                float lx = sx * s.Half * 0.44f, ly = noseTop - 0.08f;
                dark.Box(P(lx, ly, s.Nose - 0.005f), new Vector3(0.31f, 0.10f, 0.045f), rot);
                lamp.Box(P(lx, ly, s.Nose + 0.012f), new Vector3(0.26f, 0.065f, 0.012f), rot);
                tail.Box(P(lx, Mathf.Min(tailTop - 0.12f, 0.80f), s.Tail + 0.0f), new Vector3(0.30f, 0.10f, 0.05f), rot * Quaternion.identity);
                dark.Box(P(sx * s.Half * 0.40f, 0.24f, s.Tail - 0.01f), new Vector3(0.05f, 0.05f, 0.18f), rot);
            }
            PlateQuad(front, P(0f, noseBot + 0.07f, s.Nose + 0.012f), rot, 1f, plate);
            PlateQuad(rear, P(0f, Mathf.Min(0.62f, tailTop - 0.2f), s.Tail - 0.012f), rot, -1f, plate);
            dark.Box(P(0f, noseBot + 0.07f, s.Nose + 0.004f), new Vector3(0.55f, 0.14f, 0.012f), rot);   // the plate's backing
            dark.Box(P(0f, Mathf.Min(0.62f, tailTop - 0.2f), s.Tail - 0.004f), new Vector3(0.55f, 0.14f, 0.012f), rot);
            dark.Box(P(0f, 0.34f, s.Tail - 0.02f), new Vector3(fw * 1.9f, 0.13f, 0.05f), rot);   // the rear bumper

            float handleY = s.Belt - 0.12f;
            foreach (float sx in new[] { -1f, 1f })
            {
                // Mirror, door seams and handles.
                float mx = sx * (s.Half + 0.07f);
                body.RoundBox(P(mx, s.Belt + 0.12f, s.Cowl - 0.12f), new Vector3(0.10f, 0.09f, 0.17f), 0.03f, rot * Quaternion.Euler(0f, sx * -10f, 0f));
                dark.Box(P(sx * (s.Half - 0.05f), s.Belt + 0.07f, s.Cowl - 0.10f), new Vector3(0.1f, 0.025f, 0.05f), rot);
                foreach (float seam in new[] { s.Cowl - 0.50f, (s.Cowl + s.RoofEnd) * 0.5f - 0.1f, s.RoofEnd + 0.2f })
                    dark.Box(P(sx * (s.Half - 0.03f), (s.Yb + s.Belt) * 0.5f + 0.02f, seam), new Vector3(0.02f, s.Belt - s.Yb - 0.3f, 0.012f), rot);
                foreach (float hz in new[] { s.Cowl - 0.78f, (s.Cowl + s.RoofEnd) * 0.5f - 0.35f })
                    chrome.Box(P(sx * (s.Half - 0.02f), handleY, hz), new Vector3(0.025f, 0.025f, 0.14f), rot);
                dark.Box(P(sx * (s.Half - 0.015f), s.Yb + 0.07f, 0f), new Vector3(0.04f, 0.09f, s.Front - s.Rear - 0.9f), rot);   // sill
                // Wheels.
                foreach (float wz in new[] { s.Front, s.Rear }) Wheel(tyre, alloy, dark, at, rot, s, sx, wz, wheels);
            }
            // Pillars (paint) along the glass: A, B and C.
            var cowl = CabinAt(s, s.Cowl); var top = CabinAt(s, s.ScreenTop);
            float zB = (s.ScreenTop + s.RoofEnd) * 0.5f - 0.1f;
            var mid = CabinAt(s, zB); var rearTop = CabinAt(s, s.RoofEnd); var deck = CabinAt(s, s.DeckZ);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 Side(Station st, int k) { var p = RingPoint(st, k); return P(sx * Mathf.Abs(p.x), p.y, p.z); }
                body.Tube(0.024f, 5, Side(cowl, 2), Side(top, 3));
                if (!s.Painted)
                {
                    body.Tube(0.020f, 5, Side(mid, 2), Side(mid, 3));
                    body.Tube(0.042f, 6, Side(rearTop, 3), Side(deck, 2));
                }
                if (s.Rails)
                {
                    var a = RingPoint(top, 3); var b = RingPoint(rearTop, 3);
                    dark.Tube(0.014f, 5, P(sx * (a.x - 0.03f), s.Roof + 0.035f, s.ScreenTop - 0.05f), P(sx * (b.x - 0.03f), s.Roof + 0.035f, s.RoofEnd + 0.08f));
                }
            }
            if (!s.Painted) dark.RoundBox(P(0f, s.Roof + 0.02f, s.RoofEnd + 0.18f), new Vector3(0.10f, 0.045f, 0.2f), 0.02f, rot);   // the aerial fin
            else
            {
                dark.Box(P(0f, s.Belt + 0.45f, s.Tail - 0.006f), new Vector3(0.012f, 0.9f, 0.012f), rot);   // the split in the rear doors
                glass.Box(P(-0.37f, s.Belt + 0.55f, s.Tail - 0.006f), new Vector3(0.58f, 0.34f, 0.012f), rot);
                glass.Box(P(0.37f, s.Belt + 0.55f, s.Tail - 0.006f), new Vector3(0.58f, 0.34f, 0.012f), rot);
            }
        }

        private static void PlateQuad(ProcMesh m, Vector3 centre, Quaternion rot, float dir, int plate)
        {
            plate = ((plate % Plates) + Plates) % Plates;
            float u0 = (plate % 4) / 4f, v0 = (plate / 4) / 8f, u1 = u0 + 0.25f, v1 = v0 + 0.125f;
            var n = rot * new Vector3(0f, 0f, dir);
            var right = rot * new Vector3(-dir, 0f, 0f) * 0.26f;   // the viewer's right: -x looking at the front, +x looking at the rear
            var up = Vector3.up * 0.055f;
            m.Quad(centre - right - up, centre - right + up, centre + right + up, centre + right - up, n, new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
        }

        /// <summary>The tyre, alloy rim, spokes and hub of one wheel; <paramref name="foot"/> is the centre of the inner face and the axis is <paramref name="wrot"/> * up.</summary>
        private static void WheelParts(ProcMesh tyre, ProcMesh alloy, ProcMesh dark, Vector3 foot, Quaternion wrot, float r, float w)
        {
            tyre.Lathe(foot, wrot, 14, new Vector2(0f, 0f), new Vector2(r - 0.06f, 0f), new Vector2(r - 0.015f, 0.02f), new Vector2(r, 0.05f), new Vector2(r, w - 0.05f),
                new Vector2(r - 0.015f, w - 0.02f), new Vector2(r - 0.06f, w), new Vector2(0f, w));
            float rr = r * 0.66f;
            alloy.Lathe(foot, wrot, 12, new Vector2(0f, w - 0.02f), new Vector2(rr, w - 0.02f), new Vector2(rr, w - 0.006f), new Vector2(0f, w - 0.006f));
            dark.Lathe(foot, wrot, 12, new Vector2(0f, w - 0.006f), new Vector2(rr * 0.82f, w - 0.006f), new Vector2(rr * 0.82f, w - 0.0035f), new Vector2(0f, w - 0.0035f));
            alloy.Lathe(foot, wrot, 8, new Vector2(0f, w - 0.003f), new Vector2(0.055f, w - 0.003f), new Vector2(0.05f, w + 0.01f), new Vector2(0f, w + 0.012f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                var local = new Vector3(Mathf.Cos(a) * rr * 0.45f, w - 0.0035f, Mathf.Sin(a) * rr * 0.45f);
                alloy.Box(foot + wrot * local, new Vector3(rr * 0.78f, 0.008f, 0.04f), wrot * Quaternion.Euler(0f, -i * 72f, 0f));
            }
        }

        /// <summary>
        /// One wheel centred on the origin with its axle along X (alloy faces +X), for the vehicle's own spinning, steering wheel visuals; the body is built
        /// with <c>wheels: false</c>. Scale it by physics radius / <see cref="WheelRadius"/>.
        /// </summary>
        public static void BuildWheel(ProcMesh.Bank bank, Model model)
        {
            var s = Specs[(int)model];
            var tyre = bank.Of(new Color(0.045f, 0.045f, 0.05f), 0.15f, 0f, true);
            var alloy = bank.Of(new Color(0.66f, 0.68f, 0.72f), 0.6f, 0.85f, false);
            var dark = bank.Of(new Color(0.035f, 0.035f, 0.04f), 0.3f, 0f, false);
            WheelParts(tyre, alloy, dark, new Vector3(-s.TyreW * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f), s.TyreR, s.TyreW);
        }

        public static float WheelRadius(Model model) => Specs[(int)model].TyreR;

        private static void Wheel(ProcMesh tyre, ProcMesh alloy, ProcMesh dark, Vector3 at, Quaternion rot, Spec s, float side, float z, bool withTyre = true)
        {
            float r = s.TyreR, w = s.TyreW, xo = side * (s.Half + 0.015f);
            var wrot = rot * Quaternion.Euler(0f, 0f, -90f * side);
            Vector3 P(float x, float y, float zz) => at + rot * new Vector3(x, y, zz);
            var foot = P(xo - side * w, r, z);
            if (withTyre) WheelParts(tyre, alloy, dark, foot, wrot, r, w);
            // The arch: a dark disc on the body side behind the tyre, and a lip of trim over the top.
            dark.Lathe(P(side * (s.Half + 0.002f), r, z), wrot, 14, new Vector2(0f, 0f), new Vector2(r + 0.06f, 0f), new Vector2(r + 0.06f, 0.004f), new Vector2(0f, 0.004f));
            var lip = new Vector3[9];
            for (int i = 0; i < lip.Length; i++)
            {
                float a = Mathf.Lerp(8f, 172f, i / 8f) * Mathf.Deg2Rad;
                lip[i] = P(side * (s.Half + 0.012f), r + Mathf.Sin(a) * (r + 0.07f), z + Mathf.Cos(a) * (r + 0.07f));
            }
            dark.Tube(0.018f, 5, lip);
        }

        /// <summary>A cheap car for the distance (the road and the retail park across it): body, glass and four dark blocks for wheels.</summary>
        public static void BuildFar(ProcMesh.Bank bank, Vector3 at, float yaw, Color paint, Model model)
        {
            var s = Specs[(int)model];
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var move = Matrix4x4.TRS(at, rot, Vector3.one);
            bank.Of(paint, 0.55f, 0.25f, false).Add(MeshOf(model, 0), move);
            bank.Of(new Color(0.05f, 0.07f, 0.09f), 0.9f, 0.4f, false).Add(MeshOf(model, 1), move);
            bank.Of(paint, 0.55f, 0.25f, false).Add(MeshOf(model, 2), move);
            if (s.Painted) bank.Of(paint, 0.55f, 0.25f, false).Add(MeshOf(model, 3), move);
            var tyre = bank.Of(new Color(0.045f, 0.045f, 0.05f), 0.15f, 0f, false);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float wz in new[] { s.Front, s.Rear })
                    tyre.Box(at + rot * new Vector3(sx * (s.Half + 0.01f - s.TyreW * 0.5f), s.TyreR, wz), new Vector3(s.TyreW, s.TyreR * 1.9f, s.TyreR * 1.9f), rot);
        }
    }
}
