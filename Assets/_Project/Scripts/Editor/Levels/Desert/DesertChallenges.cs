using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Funny on-route desert set pieces (lane CAMPS, 2026-12-15), static and solid so they need no networking: dune kickers, a wreck gauntlet, a barrel pinball field, a washboard of
    /// half-buried logs, a tyre-wall chicane, a crumbling sandstone causeway with a gap and a pile of scrap-metal "ramps" beside it. Each leaves a clear lane of at least 4 m somewhere
    /// (never a lock) so the bus can always drive round; the point is the co-op "build a ramp / crash through it" choice. Placed by arc position along the track, ground-snapped.
    /// </summary>
    public static class DesertChallenges
    {
        private struct Frame { public Vector2 P, D, R; public float Y; }

        /// <summary>Camera poses (name, position, yaw) for the look tool: 22 m before and 6 m above each set piece, recorded by <see cref="Build"/>.</summary>
        public static readonly List<(string name, Vector3 pos, float yaw)> Shots = new List<(string, Vector3, float)>();
        private static void Shot(string name, Frame f, float fwd = 0f) { Vector2 p = XZ(f, 0f, fwd - 22f); Shots.Add((name, new Vector3(p.x, G(p) + 6f, p.y), Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg)); }

        private static Transform _root;
        private static System.Random _rng;
        private static int _rockSeed = 1;

        private static Frame At(float arc)
        {
            int i = 0;
            while (i < DesertLayout.TrackArc.Length - 2 && DesertLayout.TrackArc[i] < arc) i++;
            int a = Mathf.Max(i - 3, 0), b = Mathf.Min(i + 3, DesertLayout.Track.Length - 1);
            Vector2 d = (DesertLayout.Track[b] - DesertLayout.Track[a]).normalized;
            return new Frame { P = DesertLayout.Track[i], D = d, R = new Vector2(d.y, -d.x) };
        }

        private static float ArcOfControl(int c)
        {
            DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k);
            return DesertLayout.TrackArc[Mathf.Max(k, 0)];
        }

        private static Vector2 XZ(Frame f, float lat, float fwd) => f.P + f.R * lat + f.D * fwd;
        private static float G(Vector2 p) => DesertPlace.Ground(p.x, p.y);

        private static GameObject Box(string name, Vector3 centre, Quaternion rot, Vector3 size, string role)
        {
            if (role == "Stone" && (size.x > 5f || size.z > 5f)) return BlockMass(name, centre, rot, size);   // VEGIN: the causeway deck/ramp read as one flat tan box wall: courses of carved sandstone blocks instead
            if (role == "Stone")   // RIMMESH: textured rounded sandstone instead of a flat-coloured cube
            {
                var rg = new GameObject(name); rg.transform.SetParent(_root, false);
                rg.AddComponent<MeshFilter>().sharedMesh = DesertRockBox.Make(size, Mathf.Min(0.4f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.3f), 0.22f, _rockSeed++);
                rg.AddComponent<MeshRenderer>().sharedMaterial = OwnAssets.RoleMaterial("RedRockPale");
                rg.AddComponent<BoxCollider>().size = size;
                rg.transform.SetPositionAndRotation(centre, rot);
                GameObjectUtility.SetStaticEditorFlags(rg, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
                return rg;
            }
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name; g.transform.SetParent(_root, false);
            g.transform.SetPositionAndRotation(centre, rot); g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat(role);
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return g;
        }


        /// <summary>VEGIN: a solid made of real carved blocks. One BoxCollider for the whole mass (same size as the old box); visuals = running-bond courses of rounded, noise-chipped blocks (cached unit meshes scaled per block) around the four sides plus a paved top deck. Interior is hollow: only the outer 0.9 m shell exists.</summary>
        private static GameObject BlockMass(string name, Vector3 centre, Quaternion rot, Vector3 size)
        {
            var root = new GameObject(name); root.transform.SetParent(_root, false);
            root.AddComponent<BoxCollider>().size = size;
            root.transform.SetPositionAndRotation(centre, rot);
            Material mat = OwnAssets.RoleMaterial("RedRockPale");
            var rnd = new System.Random(7000 + _rockSeed++);
            const float T = 1.1f, DeckT = 0.34f, Course = 1.0f;
            float wallH = size.y - DeckT; int courses = Mathf.Max(1, Mathf.RoundToInt(wallH / Course)); float ch = wallH / courses;
            float[] lens = { 2.4f, 3.2f, 4.0f, 4.8f };
            void Blk(Vector3 pos, Vector3 dim, float yaw, int variant, float baseLen)
            {
                var g = new GameObject("Block"); g.transform.SetParent(root.transform, false);
                g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                g.AddComponent<MeshFilter>().sharedMesh = DesertRockBox.Make(new Vector3(baseLen, 0.5f, T), 0.1f, 0.06f, 31 + variant, 5f);
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                g.transform.localScale = new Vector3(dim.x / baseLen, dim.y / 0.5f, dim.z / T);
                GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            }
            // runs of blocks along one wall; axisX = run along local X (front/back faces), else along local Z (side faces); inward offset sign picks the face
            void Run(float total, float start, float y, float fixedCoord, bool axisX, float face, int course)
            {
                float pos = start - (course % 2 == 0 ? 0f : 0.9f), end = start + total; // running bond: odd courses start half a block early
                while (pos < end - 0.05f)
                {
                    int v = rnd.Next(lens.Length); float len = lens[v];
                    float a = Mathf.Max(pos, start), b = Mathf.Min(pos + len, end);
                    pos += len;
                    if (b - a < 0.3f) continue;
                    float mid = (a + b) * 0.5f, jit = ((float)rnd.NextDouble() - 0.5f) * 0.08f;
                    float inset = fixedCoord + face * jit;
                    float yaw = ((float)rnd.NextDouble() - 0.5f) * 3f;
                    Vector3 p = axisX ? new Vector3(mid, y, inset) : new Vector3(inset, y, mid);
                    Vector3 dim = axisX ? new Vector3(b - a + 0.03f, ch * (1.0f + 0.03f * (float)rnd.NextDouble()), T) : new Vector3(T, ch * (1.0f + 0.03f * (float)rnd.NextDouble()), b - a + 0.03f);
                    if (axisX) Blk(p, dim, yaw, v, len);
                    else
                    {   // side-face blocks are built along X then turned 90 deg so their long axis follows Z
                        var g = new GameObject("Block"); g.transform.SetParent(root.transform, false);
                        g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(0f, 90f + yaw, 0f);
                        g.AddComponent<MeshFilter>().sharedMesh = DesertRockBox.Make(new Vector3(len, 0.5f, T), 0.1f, 0.06f, 31 + v, 5f);
                        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                        g.transform.localScale = new Vector3((b - a + 0.03f) / len, dim.y / 0.5f, 1f);
                        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
                    }
                }
            }
            { var cg = new GameObject("Core"); cg.transform.SetParent(root.transform, false); cg.transform.localPosition = new Vector3(0f, -DeckT * 0.5f, 0f);
              cg.AddComponent<MeshFilter>().sharedMesh = DesertRockBox.Make(new Vector3(size.x - 0.4f, wallH, size.z - 0.4f), 0.1f, 0.02f, 99, 5f); cg.AddComponent<MeshRenderer>().sharedMaterial = mat;
              GameObjectUtility.SetStaticEditorFlags(cg, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic); }   // fills the hollow so joints never show light through
            for (int c = 0; c < courses; c++)
            {
                float y = -size.y * 0.5f + (c + 0.5f) * ch;
                Run(size.x, -size.x * 0.5f, y, size.z * 0.5f - T * 0.5f, true, 1f, c);
                Run(size.x, -size.x * 0.5f, y, -size.z * 0.5f + T * 0.5f, true, -1f, c + 1);
                Run(size.z - 2f * T, -size.z * 0.5f + T, y, size.x * 0.5f - T * 0.5f, false, 1f, c + 1);
                Run(size.z - 2f * T, -size.z * 0.5f + T, y, -size.x * 0.5f + T * 0.5f, false, -1f, c);
            }
            // paved deck: flagstones in a running bond, 2.5 m x ~1.9 m, thin and nearly flat (a rig drives on it)
            int cols = Mathf.Max(1, Mathf.RoundToInt(size.x / 2.5f)), rows = Mathf.Max(1, Mathf.RoundToInt(size.z / 1.9f));
            float cw = size.x / cols, rl = size.z / rows; float topY = size.y * 0.5f - DeckT * 0.5f;
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < cols; k++)
                {
                    float off = (r % 2 == 0 ? 0f : cw * 0.5f);
                    float x = -size.x * 0.5f + (k + 0.5f) * cw + off; if (x > size.x * 0.5f - cw * 0.25f) continue;
                    float wdt = cw; if (r % 2 == 1 && k == 0) { wdt = cw * 0.5f + 0.0f; x = -size.x * 0.5f + wdt * 0.5f; }
                    var g = new GameObject("Flag"); g.transform.SetParent(root.transform, false);
                    g.transform.localPosition = new Vector3(x, topY + (((r + k) % 2) * 0.012f), -size.z * 0.5f + (r + 0.5f) * rl);
                    g.AddComponent<MeshFilter>().sharedMesh = DesertRockBox.Make(new Vector3(2.5f, DeckT, 1.9f), 0.06f, 0.03f, 41 + (r * 3 + k) % 4, 5f);
                    g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    g.transform.localScale = new Vector3(wdt / 2.5f + 0.012f, 1f, rl / 1.9f + 0.012f);
                    GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
                }
            return root;
        }

        /// <summary>Wedge ramp whose top rises from ground at fwdA to +h at fwdB, centred on lat, width w. Thick skirt so no gap under it on a slope.</summary>
        private static void Ramp(Frame f, float lat, float fwdA, float fwdB, float h, float w, string role = "MudBrick")
        {
            Vector2 a = XZ(f, lat, fwdA), b = XZ(f, lat, fwdB);
            float y0 = Mathf.Max(G(a), G(b), G(XZ(f, lat + w * 0.5f, fwdA)), G(XZ(f, lat - w * 0.5f, fwdA))) - 0.05f;
            Vector3 pa = new Vector3(a.x, y0, a.y), pb = new Vector3(b.x, y0 + h, b.y);
            Vector3 s = (pb - pa); float len = s.magnitude; const float T = 3f;
            Quaternion rot = Quaternion.LookRotation(s.normalized, Vector3.up);
            Box("Ramp", (pa + pb) * 0.5f - rot * Vector3.up * (T * 0.5f), rot, new Vector3(w, T, len), role);
        }

        /// <summary>Flat solid slab with its top at ground+h (max of footprint) centred on lat/fwd.</summary>
        private static void Slab(Frame f, float lat, float fwd, float w, float len, float h, string role, float yaw = 0f)
        {
            Vector2 c = XZ(f, lat, fwd);
            float y0 = Mathf.Max(G(c), G(XZ(f, lat + w * 0.5f, fwd + len * 0.5f)), G(XZ(f, lat - w * 0.5f, fwd - len * 0.5f)), G(XZ(f, lat + w * 0.5f, fwd - len * 0.5f)), G(XZ(f, lat - w * 0.5f, fwd + len * 0.5f)));
            Quaternion rot = Quaternion.LookRotation(new Vector3(f.D.x, 0f, f.D.y)) * Quaternion.Euler(0f, yaw, 0f);
            Box("Slab", new Vector3(c.x, y0 + h - 1.5f, c.y), rot, new Vector3(w, 3f, len), role);
        }

        private static GameObject Prop(string name, Vector2 p, float yaw, float scale, bool collider = true, float tilt = 0f)
            => DesertPlace.Put(name, _root, p.x, p.y, yaw, scale, 0.8f, 0.04f, collider, tilt);

        private static float Yaw(Frame f, float extra = 0f) => Mathf.Atan2(f.D.x, f.D.y) * Mathf.Rad2Deg + extra;


        private const float Skirt = 1.0f;   // must match SKIRT in Tools/blender/props_challenges.py

        /// <summary>Wreck hull with a mesh collider (collider == mesh), grounded on the lowest footprint sample.</summary>
        private static GameObject Wreck(string name, Vector2 p, float yaw)
        {
            GameObject g = DesertPlace.Put(name, _root, p.x, p.y, yaw, 1f, 3.2f, 0.08f, true);
            return g;
        }

        /// <summary>Kicker ramp climbing along the road: toe at fwd, model centre fwd + len/2. Skirt buried so a slope never leaves a gap.</summary>
        private static GameObject Ramp(string model, Frame f, float lat, float fwd, float len, ref int n, bool reversed = false, float drop = 0f)
        {
            Vector2 c = XZ(f, lat, fwd + len * 0.5f);
            GameObject g = DesertPlace.Put(model, _root, c.x, c.y, Yaw(f, reversed ? 0f : 180f), 1f, len * 0.45f, Skirt + 0.2f + drop, true);
            if (g != null) n++;
            return g;
        }

        /// <summary>Ramp, trench, landing ramp. Two PlankAnchorPoints sit on the lip and the landing top so a support rider can lay a plank over the trench.</summary>
        private static void GapJump(Frame f, float lat, float fwd, string model, float len, float lipHeight, float gap, ref int n)
        {
            GameObject up = Ramp(model, f, lat, fwd, len, ref n);
            float drop = model == "Own_Desert_Kicker_Plank_A" ? 0.5f : 0f; // landing deck 0.5 m below the launch lip: a clean touch-down instead of clipping the far edge
            GameObject down = Ramp(model, f, lat, fwd + len + gap, len, ref n, true, drop);
            if (up == null || down == null) return;
            var cfg = AssetDatabase.LoadAssetAtPath<FragileCargo.FieldBuilding.PlankConfig>("Assets/_Project/ScriptableObjects/Cargo/PlankConfig.asset");
            float th = cfg != null ? cfg.Thickness : 0.15f;
            var anchors = new GameObject("PlankAnchors_" + model).transform; anchors.SetParent(_root, false);
            for (int i = 0; i < 2; i++)
            {
                GameObject src = i == 0 ? up : down;
                Vector2 edge = XZ(f, lat, i == 0 ? fwd + len : fwd + len + gap);
                var a = new GameObject("PlankAnchor"); a.transform.SetParent(anchors, false);
                a.transform.position = new Vector3(edge.x, src.transform.position.y + Skirt + lipHeight - Skirt + 0.0f + th, edge.y); // (the landing anchor follows its deck down)
                a.AddComponent<FragileCargo.FieldBuilding.PlankAnchorPoint>();
            }
        }

        /// <summary>D-solo-2: the PRE-LAID traction-board strip of drift zone 0 (Blender asset Own_Desert_TractionBoards_01, no collider): modules end to end along the right edge band that <see cref="DesertBeats.StripCover"/> makes firm.</summary>
        private static void TractionStrip(ref int n)
        {
            var strip = new GameObject("TractionStrip").transform; strip.SetParent(_root, false);
            for (int z = 0; z < DesertBeats.StripZoneCount; z++)
            {
                float a0 = DesertBeats.StripZoneStart(z) - DesertBeats.StripPad, a1 = DesertBeats.StripZoneEnd(z) + DesertBeats.StripPad;
                for (float arc = a0 + 2.4f; arc < a1; arc += 4.8f)
                {
                    Frame f = At(arc); Vector2 c = XZ(f, DesertBeats.StripCentre, 0f);
                    GameObject g = DesertPlace.Put("Own_Desert_TractionBoards_01", strip, c.x, c.y, Yaw(f), 1f, 2.2f, 0.03f, false);
                    if (g != null) n++;
                }
                Debug.Log("[DesertChallenges] traction strip zone " + z + " arcs " + a0.ToString("F0") + ".." + a1.ToString("F0"));
            }

            Debug.Log("[DesertChallenges] traction strip modules " + strip.childCount);
        }

        public static void Build(Transform root)
        {
            _root = new GameObject("DesertChallenges").transform; _root.SetParent(root, false);
            _rng = new System.Random(20261216); Shots.Clear();
            int n = 0;
            TractionStrip(ref n);
            // 1 + 2: plank trench-jump kicker. A solid plank ramp, a 3.2 m trench, and a matching landing ramp; the car can take it at speed, or a support rider lays a plank across it.
            Frame f = At(ArcOfControl(3) - 30f); Shot("ch_kicker1", f);   // firm sand (softness ~0.2): at Control 4 + 70 m (0.9-1.0 deep sand) the rig stalled 3 m before the toe, not on the ramp
            Debug.Log("[DesertChallenges] arcs kicker1=" + (ArcOfControl(3) - 30f).ToString("F0") + " wrecks=" + (ArcOfControl(6) - 120f).ToString("F0") + " kicker2=" + (ArcOfControl(6) - 36f).ToString("F0"));
            GapJump(f, 0f, 0f, "Own_Desert_Kicker_Plank_A", 14f, 3.4f, 3.0f, ref n);
            { Vector2 sp = XZ(f, -16f, 11f); Shots.Add(("ch_kicker_side", new Vector3(sp.x, G(sp) + 3.2f, sp.y), Mathf.Atan2(f.R.x, f.R.y) * Mathf.Rad2Deg)); }
            Prop("Own_Prop_Crate_01", XZ(f, -4.2f, 8f), Yaw(f), 1.6f); Prop("Own_Prop_Crate_02", XZ(f, -5.4f, 9.3f), Yaw(f, 20f), 1.6f); n += 2;
            f = At(ArcOfControl(5) + 55f); Ramp("Own_Desert_Kicker_Metal_A", f, -9.5f, 0f, 13f, ref n); // the big dune kicker: a sheet-metal wedge BESIDE the road (lat -6.5 still caught the bot weave lane at 13 m/s: -7 %; was lat -1 = across the road line: the desert walk seg 86 rammed its toe at 12.9 m/s or launched off it and crash-landed on the dune (-30 %); now an optional jump, the centre lane stays clear)

            // 3: wreck gauntlet before the nomad camp: rusted truck, bus shell and wagon hulks staggered across the road with one honest lane at each row
            f = At(ArcOfControl(6) - 120f); Shot("ch_wrecks", f, 10f);
            string[] wrecks = { "Own_Desert_Wreck_Truck_01", "Own_Desert_Wreck_Bus_01", "Own_Desert_Wreck_Wagon_01", "Own_Desert_Wreck_Truck_01" };
            // lane-aware: hull centres sit 6.4 m off the centreline on alternating sides, yawed so the near end points down the road; the centre lane (|lat| < 1.8) stays clear for the bus (checked below)
            float[] wlat = { -7.4f, 6.4f, -6.2f, 7.4f };
            float[] wyaw = { 80f, 100f, 78f, 98f };
            var hulls = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                GameObject h = Wreck(wrecks[i], XZ(f, wlat[i], i * 19f), Yaw(f, wyaw[i]));
                if (h != null) { n++; hulls.Add(h); }
            }
            foreach (GameObject h in hulls)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (MeshFilter mf in h.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    Bounds b = mf.sharedMesh.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 w = mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                        float lat = Vector2.Dot(new Vector2(w.x, w.z) - f.P, f.R);
                        lo = Mathf.Min(lo, lat); hi = Mathf.Max(hi, lat);
                    }
                }
                if (lo < 1.8f && hi > -1.8f) Debug.LogError("[DesertChallenges] wreck " + h.name + " blocks the clear lane: lateral " + lo.ToString("F1") + ".." + hi.ToString("F1") + " m");
                else Debug.Log("[DesertChallenges] wreck " + h.name + " leaves the lane clear (lateral " + lo.ToString("F1") + ".." + hi.ToString("F1") + " m)");
            }
            { Vector2 sp = XZ(f, -14f, 19f); Shots.Add(("ch_wrecks_side", new Vector3(sp.x, G(sp) + 3.5f, sp.y), Mathf.Atan2(f.R.x, f.R.y) * Mathf.Rad2Deg)); }
            GapJump(f, 0f, 84f, "Own_Desert_Kicker_Metal_B", 6f, 2.4f, 3.0f, ref n); // scrap-metal hop beyond the hulks: jump it, or a rider bridges it with a plank

            // 4 + 5 (barrel pinball field, washboard logs): removed 2026-12-15, replaced by the multiplayer slapstick kit (DesertSlapstick: tarps, crank gap, flinger, millstone dare, big jump)

            // 6: crumbling sandstone causeway after the halt: a raised deck, a 4.5 m gap, fallen blocks and a plank answer beside it
            f = At(ArcOfControl(12) - 140f); Shot("ch_causeway", f, 10f);
            {   // ONE continuous deck plane for the ramp and both slabs (2026-12-18): each piece used its own max-ground + 2 m, and on this 6 deg slope the first slab stood 1.8 m above the ramp's end: a vertical wall the solo rig stalled against (seg 99->100, arc 10023). The deck now follows the slope (pitched slabs) and stays 2 m above the highest ground under each point.
                float slope = (G(XZ(f, 0f, 31f)) - G(XZ(f, 0f, -5f))) / 36f;
                float c0 = -1e9f;
                for (float fw = -2f; fw <= 31f; fw += 3f) for (float lt = -5f; lt <= 5.01f; lt += 5f) c0 = Mathf.Max(c0, G(XZ(f, lt, fw)) - slope * fw);
                c0 += 2f;   // deck top height at fwd = 0
                float len = 10f;   // the ramp climbs from the ground at its foot to the deck at no more than ~11 deg
                for (int it = 0; it < 3; it++) len = Mathf.Max(10f, (c0 - slope * 0f - Mathf.Max(G(XZ(f, 0f, -len)), G(XZ(f, -5f, -len)), G(XZ(f, 5f, -len)))) / 0.2f);
                Vector2 ra = XZ(f, 0f, -len), rb = XZ(f, 0f, 0f);
                float y0 = Mathf.Max(G(ra), G(XZ(f, -5f, -len)), G(XZ(f, 5f, -len))) - 0.05f;
                Vector3 pa = new Vector3(ra.x, y0, ra.y), pb = new Vector3(rb.x, c0, rb.y); Vector3 sv = pb - pa;
                Quaternion rr = Quaternion.LookRotation(sv.normalized, Vector3.up);
                Box("Ramp", (pa + pb) * 0.5f - rr * Vector3.up * 1.5f, rr, new Vector3(10f, 3f, sv.magnitude), "Stone");
                Quaternion sr = Quaternion.LookRotation(new Vector3(f.D.x, slope, f.D.y).normalized, Vector3.up);
                void Deck(float fwd, float ln, float h, string role, float th) { Vector2 c = XZ(f, 0f, fwd); Vector3 top = new Vector3(c.x, c0 + slope * fwd + h, c.y); Box("Slab", top - sr * Vector3.up * (th * 0.5f), sr, new Vector3(role == "Stripe" ? 10.4f : 10f, th, ln), role); }
                Deck(6f, 12f, 0f, "Stone", 3f); Deck(22.5f, 14f, 0f, "Stone", 3f);   // BIGJUMP2: far slab 1.5 m nearer: the gap is 3.5 m (was 5.0): a flat deck gives no flight, so only bridging works and the Junker belly bridges < ~4.5 m (seg 99: stuck 3/3, also on main)
                Deck(12.15f, 0.3f, 0.02f, "Stripe", 3f); Deck(15.35f, 0.3f, 0.02f, "Stripe", 3f);   // BIGJUMP2: hazard stripes are PAINT (2 cm): at 12 cm they were a vertical step the rig's front skid hit at 7 m/s (crate -22 %, then stuck; seg 99, 3/3 runs)
                {   // BIGJUMP2: an exit ramp off the far slab (it ended 2 m above the ground: the rig that bridged the gap drove off the end and planted its nose at 10 m/s, crate -23 %, seg 99)
                    float endFwd = 22.5f + 7f, endTop = c0 + slope * endFwd, len2 = 10f;
                    float gFoot = 0f; for (int it = 0; it < 3; it++) { gFoot = Mathf.Max(G(XZ(f, 0f, endFwd + len2)), G(XZ(f, -5f, endFwd + len2)), G(XZ(f, 5f, endFwd + len2))); len2 = Mathf.Clamp((endTop - gFoot) / 0.18f, 8f, 40f); }
                    float yFoot = gFoot - 0.05f;
                    if (endTop - yFoot > 0.3f)
                    {
                        Vector2 ha = XZ(f, 0f, endFwd), hb = XZ(f, 0f, endFwd + len2);
                        Vector3 qa = new Vector3(ha.x, endTop, ha.y), qb = new Vector3(hb.x, yFoot, hb.y); Vector3 dv = qb - qa;
                        Quaternion dr = Quaternion.LookRotation(dv.normalized, Vector3.up);
                        Box("Ramp", (qa + qb) * 0.5f - dr * Vector3.up * 1.5f, dr, new Vector3(10f, 3f, dv.magnitude), "Stone");
                        Debug.Log("[DesertChallenges] causeway exit ramp " + len2.ToString("F1") + " m, drop " + (endTop - yFoot).ToString("F2") + " m");
                    }
                }
                Debug.Log("[DesertChallenges] causeway deck top " + c0.ToString("F2") + " slope " + slope.ToString("F3") + " ramp length " + len.ToString("F1") + " m rise " + (c0 - y0).ToString("F2") + " m");
            }
            n += 3;
            for (int i = 0; i < 4; i++) Box("FallenBlock", new Vector3(XZ(f, (i - 1.5f) * 2f, 14.2f + i % 2).x, G(XZ(f, 0f, 14.5f)) + 0.5f, XZ(f, (i - 1.5f) * 2f, 14.2f + i % 2).y), Quaternion.Euler(0f, i * 31f, 4f * i), new Vector3(1.6f, 1.1f, 1.5f), "Stone");

            // 7: tyre-wall chicane removed (slapstick kit replaces static dodging)

            // 8: scrap launch pad in the switchbacks
            f = At(ArcOfControl(15) + 30f); Ramp("Own_Desert_Kicker_Metal_B", f, 1f, 0f, 6f, ref n);
            Prop("Own_Prop_Barrel_Metal_01", XZ(f, -4f, 8f), 0f, 1.6f); Prop("Own_Prop_Barrel_Metal_02", XZ(f, -5.2f, 9f), 0f, 1.6f);
            Debug.Log("[DesertChallenges] placed " + n + " pieces");
        }
    }
}
