using FragileCargo.Core;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Variety pass (agent-variety): five set pieces that each ask a DIFFERENT question, replacing repeated rockfalls / mud pit / cliff edges / log hop.
    /// Bowling alley (plough a loose-barrel pyramid), Slick bend (skid, grip lane beside), Sidehill (banked camber, lean riders uphill),
    /// Whoops (a rhythm of dirt humps: air time or skim), Mine tunnel (dark timber shaft; lamps help, loose barrels inside).
    /// Everything is static slabs/capsules on the v2 track plus the existing loose-barrel spawn points and <c>SurfaceGripZone</c>; no locks, every beat has a clear shoulder.
    /// </summary>
    public static partial class AmazonSettlements
    {
        // Bowling alley: pins (barrel rows 4-3-2-1), foul line, kerb logs; all metres from the zone start.
        private const float BowlLine = 14f, BowlPins = 32f, BowlPitch = 1.45f, BowlKerb = 6.2f;
        // Slick bend: slick patch lateral range, the dry gravel lane is the rest of the road on the +lat side.
        private const float SlickLatA = -9.5f, SlickLatB = 3.0f;
        // Sidehill: bank angle (deg), ramp-in/out length (m), deck half width (m).
        private const float BankDeg = 11f, BankRamp = 12f, BankHalf = 6.4f;
        // Whoops: hump count, spacing and height (m).
        private const int WhoopCount = 4;
        private const float WhoopSpacing = 11f, WhoopHeight = 0.55f;   // 0.9 m humps cost the crate 60 % at 9 m/s: a rhythm section, not a wall
        private static Material _oilMat;

        private static FragileCargo.Core.SurfaceGripConfig GripCfg(string assetName, float grip, float roll)
        {
            string path = "Assets/_Project/ScriptableObjects/Physics/" + assetName + ".asset";
            var c = AssetDatabase.LoadAssetAtPath<FragileCargo.Core.SurfaceGripConfig>(path);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<FragileCargo.Core.SurfaceGripConfig>();
                c.GripMultiplier = grip;
                c.ExtraRollingResistance = roll;
                AssetDatabase.CreateAsset(c, path);
            }

            return c;
        }

        // ---------------------------------------------------------------- bowling alley (replaces Rockfall 1)

        private static Vector3 OnDeck(Vector3 p, float y) => new Vector3(p.x, y, p.z);

        private static void BowlingAlley(float s0, float len)
        {
            Warn("BOWLING", s0);
            Frame f = FrameAt(s0);
            // foul line (flat red strip, no collider) and kerb logs either side of the lane: low enough to hop, with gaps so the sides stay open
            VisualSlab("FoulLine", Wd(f, 0f, BowlLine, 0.05f), Wd(FrameAt(s0 + BowlLine + 0.8f), 0f, 0f, 0.05f), BowlKerb * 2f, 0.04f, Dir3(f.R), _tarpRed);
            foreach (float sx in new[] { -1f, 1f })
            {
                for (float d = BowlLine + 4f; d < len - 6f; d += 9f)
                {
                    Frame g = FrameAt(s0 + d);
                    LogAlong(_ch, "KerbLog", Wd(g, sx * BowlKerb, 0f, 0.28f), Dir3(g.T), 0.28f, 6.5f, _bark, true);
                }
            }

            // the pins: loose barrels in a 4-3-2-1 triangle (server-spawned rigid bodies): strike through, clip the edge, or roll round the side
            int row = 0;
            for (int count = 4; count >= 1; count--, row++)
            {
                Frame g = FrameAt(s0 + BowlPins + row * BowlPitch * 0.9f);
                for (int k = 0; k < count; k++)
                    AddLooseBarrel(g, 0f, (k - (count - 1) * 0.5f) * BowlPitch, "Pin" + row + "_" + k);
            }

            // a spare plank-stack tarp pile at the back of the alley to crash into
            Frame back = FrameAt(s0 + len - 3f);
            Cube(_ch, "BackTarp", Wd(back, 0f, 0f, 1.1f), new Vector3(9f, 0.12f, 2.4f), _tarpOrange, YawOf(back.T));
        }

        // ---------------------------------------------------------------- slick bend (replaces Mud pit 2)

        private static Material _glossOil, _wetMud, _puddle;

        /// <summary>Real geometry (not a decal that can hide under the road mesh): a glossy strip following the road in 6 m pieces, optional puddles.</summary>
        private static void SurfaceStrip(string name, float s0, float len, float lat0, float lat1, Material m, float dy, int puddles, int seed)
        {
            const float step = 6f;
            for (float d = 0f; d < len; d += step)
            {
                float e = Mathf.Min(len, d + step);
                Frame fa = FrameAt(s0 + d), fb = FrameAt(s0 + e);
                float c = (lat0 + lat1) * 0.5f;
                VisualSlab(name, Wd(fa, c, 0f, dy), Wd(fb, c, 0f, dy), lat1 - lat0, 0.05f, Dir3(fa.R), m);
            }

            if (_puddle == null) _puddle = Mat("StandingWater", TrackDir + "pad_alpha.png", null, new Color(0.18f, 0.24f, 0.27f, 1f), Vector2.one, 0.97f, false);
            var rng = new System.Random(seed);
            for (int k = 0; k < puddles; k++)
            {
                float d = Mathf.Lerp(1f, len - 3f, (k + 0.5f) / puddles), c = Mathf.Lerp(lat0 + 1.5f, lat1 - 1.5f, (float)rng.NextDouble());
                Frame fa = FrameAt(s0 + d), fb = FrameAt(s0 + d + 2.4f + (float)rng.NextDouble() * 1.5f);
                VisualSlab("Puddle", Wd(fa, c, 0f, dy + 0.04f), Wd(fb, c, 0f, dy + 0.04f), 1.6f + (float)rng.NextDouble() * 1.4f, 0.04f, Dir3(fa.R), _puddle);
            }
        }

        private static void MudSheet(string name, float s0, float len, float lat0, float lat1, int seed)
        {
            if (_wetMud == null) _wetMud = Mat("WetMud", TrackDir + "aerial_mud_1_diff.jpg", TrackDir + "aerial_mud_1_nor.jpg", new Color(0.30f, 0.19f, 0.12f, 1f), new Vector2(3f, 3f), 0.72f, false);
            SurfaceStrip(name, s0, len, lat0, lat1, _wetMud, 0.16f, 3, seed);
        }

        private static void OilSheet(string name, float s0, float len, float lat0, float lat1)
        {
            if (_glossOil == null) _glossOil = Mat("OilGloss", TrackDir + "pad_alpha.png", null, new Color(0.02f, 0.025f, 0.045f, 1f), Vector2.one, 0.97f, false);
            SurfaceStrip(name, s0, len, lat0, lat1, _glossOil, 0.14f, 0, 1);
        }

        private static void SlickBend(float s0, float len)
        {
            Warn("OIL SLICK", s0);
            if (_oilMat == null) _oilMat = Mat("OilSlick", TrackDir + "pad_alpha.png", null, new Color(0.03f, 0.04f, 0.06f, 0.88f), Vector2.one, 0.92f, true);
            Frame f = FrameAt(s0);
            OilSheet("OilSheet", s0, len, SlickLatA - 0.3f, SlickLatB + 0.3f);
            Decal("OilDecal", f, SlickLatA - 0.5f, SlickLatB + 0.5f, -2f, len + 2f, _oilMat, 0.22f);
            Vector3 a = Wd(f, 0f, 0f, 0.03f), b = Wd(f, 0f, len, 0.03f);
            float c = (SlickLatA + SlickLatB) * 0.5f, w = SlickLatB - SlickLatA;
            var g = new GameObject("OilSurface");
            g.transform.SetParent(_ch, false);
            Vector3 fwd = (Wd(FrameAt(s0 + len), c, 0f, 0.03f) - Wd(f, c, 0f, 0.03f)).normalized;
            Vector3 mid = (Wd(f, c, 0f, 0.03f) + Wd(FrameAt(s0 + len), c, 0f, 0.03f)) * 0.5f;
            g.transform.SetPositionAndRotation(mid - Vector3.up * 0.05f, Quaternion.LookRotation(fwd, Vector3.up));
            var bc = g.AddComponent<BoxCollider>();
            bc.size = new Vector3(w, 0.1f, len);
            g.AddComponent<FragileCargo.Core.SurfaceGripZone>().Config = GripCfg("SurfaceGrip_Slick", 0.5f, 0f);
            // dry gravel lane along the +lat side, marked by posts: the cautious line
            for (int k = 0; k < 5; k++)
            {
                Frame p = FrameAt(s0 - 4f + k * (len + 8f) / 4f);
                RailPost(Wd(p, Mathf.Max(SlickLatB + 0.6f, RouteClearance.EnvelopeWidth * 0.5f + RouteClearance.SideMargin + 0.2f), 0f, 0f), 1.4f, 0.11f);
            }

            // the soft landing at the far end of the slide: loose barrels on the outside edge (a bumper), plus spilled-barrel props
            Frame end = FrameAt(s0 + len + 2.5f);
            for (int k = 0; k < 4; k++) AddLooseBarrel(end, 0f, SlickLatA + 0.8f + k * 1.5f, "BumperBarrel" + k);
        }

        // ---------------------------------------------------------------- sidehill camber (replaces Cliff edge 2)

        private static void Sidehill(float s0, float len)
        {
            Warn("SIDEHILL", s0);
            const float step = 5f;
            Frame f0 = FrameAt(s0);
            var rng = new System.Random((int)s0);
            for (float d = 0f; d < len; d += step)
            {
                Frame fa = FrameAt(s0 + d), fb = FrameAt(s0 + Mathf.Min(len, d + step));
                float tilt = BankDeg * Mathf.Clamp01(Mathf.Min((d + step * 0.5f) / BankRamp, (len - d - step * 0.5f) / BankRamp));
                float rise = Mathf.Tan(tilt * Mathf.Deg2Rad);
                Vector3 ra = Dir3(fa.R) + Vector3.up * rise;
                Vector3 a = Wd(fa, 0f, 0f, 0.35f), b = Wd(fb, 0f, 0f, 0.35f);
                SlabCollider("BankCol", a, b, BankHalf * 2f, 0.9f, ra);
                VisualSlab("BankDeck", a, b, BankHalf * 2f - 0.2f, 0.18f, ra, _wood);
                // low-side drop rail on posts (right side = low side after tilting; +lat is raised, so the rail goes on -lat)
                Vector3 pl = Wd(fa, -BankHalf - 0.4f, 0f, 0f);
                RailPost(pl, 1.3f, 0.11f);
                if (d + step < len) Boulder(_ch, "HighRock", P(fa, BankHalf + 2.4f + (float)rng.NextDouble(), 0f), rng.Next(360), 2.6f, (int)d);
            }

            // timber props on the low side: stacked logs the car can slide into (soft) and a hint of a drop
            Frame m = FrameAt(s0 + len * 0.5f);
            LogAlong(_ch, "SlideLogA", Wd(m, -BankHalf - 1.6f, 0f, 0.3f), Dir3(m.T), 0.3f, 12f, _bark, true);
            LogAlong(_ch, "SlideLogB", Wd(m, -BankHalf - 2.0f, 0.4f, 0.85f), Dir3(m.T), 0.3f, 12f, _bark, true);
        }

        // ---------------------------------------------------------------- whoops (replaces Log jump 2)

        private static void Whoops(float s0, float len)
        {
            Warn("WHOOPS", s0);
            const int seg = 6;
            const float w = 8.8f;
            for (int h = 0; h < WhoopCount; h++)
            {
                float start = 5f + h * WhoopSpacing;
                for (int k = 0; k < seg; k++)
                {
                    float d0 = start + WhoopSpacing * k / seg, d1 = start + WhoopSpacing * (k + 1) / seg;
                    float y0 = WhoopHeight * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * k / seg)), y1 = WhoopHeight * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (k + 1) / seg));
                    Frame fa = FrameAt(s0 + d0), fb = FrameAt(s0 + d1);
                    Vector3 a = Wd(fa, 0f, 0f, y0), b = Wd(fb, 0f, 0f, y1);
                    SlabCollider("WhoopCol", a, b, w, 0.7f, Dir3(fa.R));
                    VisualSlab("Whoop", a, b, w, 0.7f, Dir3(fa.R), h % 2 == 0 ? _hazard : _tarpOrange);   // was _mudOpaque = the road material: the humps were invisible
                }
            }

            // end of the rhythm: a short log rail either side of the first and last hump marks the rhythm lane; the verges stay open
            foreach (float sx in new[] { -1f, 1f })
            {
                Frame a0 = FrameAt(s0 + 4f);
                LogAlong(_ch, "WhoopKerb", Wd(a0, sx * (w * 0.5f + 0.7f), 0f, 0.28f), Dir3(a0.T), 0.26f, 5f, _bark, true);
            }
        }

        // ---------------------------------------------------------------- mine tunnel (replaces Rockfall 2)

        private static void MineTunnel(float s0, float len)
        {
            Warn("MINE", s0);
            float half = Mathf.Max(6.9f, RouteClearance.MinClearWidth * 0.5f + 1f), hgt = Mathf.Max(6.2f, RouteClearance.MinClearHeight + 0.8f);   // roof beams' underside (hgt - 0.35) clears the bus + roof box + margin
            const float bay = 6f;
            Frame f0 = FrameAt(s0 + 6f);
            float inLen = len - 12f;
            // side walls (dark planks; collider) and roof (shadow-casting; no collider so the camera and riders are never trapped)
            for (float d = 0f; d < inLen; d += bay)
            {
                Frame a = FrameAt(s0 + 6f + d), b = FrameAt(s0 + 6f + Mathf.Min(inLen, d + bay));
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 pa = Wd(a, sx * half, 0f, 0f), pb = Wd(b, sx * half, 0f, 0f);
                    Vector3 mid = (pa + pb) * 0.5f + Vector3.up * (hgt * 0.5f);
                    Vector3 dir = pb - pa; dir.y = 0f;
                    GameObject wall = Prim(PrimitiveType.Cube, _ch, "MineWall", mid, new Vector3(0.5f, hgt, dir.magnitude + 0.1f), Quaternion.LookRotation(dir.normalized, Vector3.up), _dark, true);
                    wall.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }

                Vector3 ca = Wd(a, 0f, 0f, hgt), cb = Wd(b, 0f, 0f, hgt);
                Vector3 cdir = cb - ca; cdir.y = 0f;
                Prim(PrimitiveType.Cube, _ch, "MineRoof", (ca + cb) * 0.5f + Vector3.up * 0.15f, new Vector3(half * 2f + 1.4f, 0.3f, cdir.magnitude + 0.1f), Quaternion.LookRotation(cdir.normalized, Vector3.up), _dark, false);
                // timber frame + a hanging lantern (visual; the roof-box/lamp mounts light the way, a lantern marks each bay)
                Frame fr = a;
                foreach (float sx in new[] { -1f, 1f }) Post(_ch, "MinePost", Wd(fr, sx * (half - 0.4f), 0f, 0f), 0.3f, hgt, _bark);
                Cube(_ch, "MineBeam", Wd(fr, 0f, 0f, hgt - 0.1f), new Vector3(half * 2f, 0.5f, 0.5f), _bark, YawOf(fr.T));
                if (((int)(d / bay)) % 2 == 1)
                {
                    GameObject lamp = Prim(PrimitiveType.Sphere, _ch, "Lantern", Wd(fr, -half + 1.4f, 1f, hgt - 1.6f), Vector3.one * 0.35f, Quaternion.identity, _tarpOrange, false);
                    lamp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // portal arch at the mouth (visual)
            Frame mouth = FrameAt(s0 + 6f);
            foreach (float sx in new[] { -1f, 1f }) Post(_ch, "PortalPost", Wd(mouth, sx * (half + 0.6f), -0.6f, 0f), 0.4f, hgt + 0.9f, _bark);
            Cube(_ch, "PortalBeam", Wd(mouth, 0f, -0.6f, hgt + 0.7f), new Vector3((half + 0.6f) * 2f + 0.8f, 0.7f, 0.7f), _tarpRed, YawOf(mouth.T));
            // inside the dark: a spilled barrel trio (loose) to bowl through, and a puddle patch
            Frame mid2 = FrameAt(s0 + 6f + inLen * 0.45f);
            for (int k = 0; k < 3; k++) AddLooseBarrel(mid2, k * 0.5f, -3.2f + k * 1.5f, "DarkBarrel" + k);
            Frame mid3 = FrameAt(s0 + 6f + inLen * 0.75f);
            AddLooseBarrel(mid3, 0f, 3.4f, "DarkBarrelLate");
        }

        // ---------------------------------------------------------------- tow pull-out + zip drop (tool beats)

        private static void BeatHintAt(Vector3 pos, string keys, string verb)
        {
            var g = new GameObject("BeatHint");
            g.transform.SetParent(_ch, false);
            g.transform.position = pos;
            var h = g.AddComponent<FragileCargo.Game.BeatHint>();
            h.Keys = keys;
            h.Verb = verb;
        }

        /// <summary>A bus-sized soft sink in the road with a firm lane beside it and two sturdy trees beyond it: lay a Tow Line (or use the winch) to a tree and get hauled out; a run-up also skims it.</summary>
        private static void TowPullOut(float s0, float len)
        {
            Warn("MUD SINK", s0);
            if (_oilMat == null) _oilMat = Mat("OilSlick", TrackDir + "pad_alpha.png", null, new Color(0.03f, 0.04f, 0.06f, 0.88f), Vector2.one, 0.92f, true);
            Frame f = FrameAt(s0 + RouteBeats.SinkStart);
            float l = RouteBeats.SinkLength;
            Material sinkMat = Mat("SinkMud", TrackDir + "pad_alpha.png", TrackDir + "aerial_mud_1_nor.jpg", new Color(0.10f, 0.06f, 0.04f, 1f), Vector2.one, 0.3f, true);
            Decal("SinkDecal", f, RouteBeats.SinkLatA - 0.6f, RouteBeats.SinkLatB + 0.6f, -1.5f, l + 1.5f, sinkMat, 0.12f);
            Decal("SinkDeep", f, RouteBeats.SinkLatA + 1f, RouteBeats.SinkLatB - 1f, 1f, l - 1f, sinkMat, 0.15f);
            float c = (RouteBeats.SinkLatA + RouteBeats.SinkLatB) * 0.5f, w = RouteBeats.SinkLatB - RouteBeats.SinkLatA;
            var g = new GameObject("SinkSurface");
            g.transform.SetParent(_ch, false);
            Vector3 p0 = Wd(f, c, 0f, 0.03f), p1 = Wd(FrameAt(s0 + RouteBeats.SinkStart + l), c, 0f, 0.03f);
            g.transform.SetPositionAndRotation((p0 + p1) * 0.5f - Vector3.up * 0.05f, Quaternion.LookRotation((p1 - p0).normalized, Vector3.up));
            g.AddComponent<BoxCollider>().size = new Vector3(w, 0.1f, l);
            // visible wet-mud pool: overlapping flattened glossy ellipsoids (cubes did not render here), a hand's width proud of the road, visual only
            Material pool = Mat("SinkMudWet", TrackDir + "track_albedo.png", null, new Color(0.22f, 0.13f, 0.09f, 1f), Vector2.one, 0.85f, false);
            for (float d = 0.5f; d < l; d += 2.2f)
            {
                Frame pf3 = FrameAt(s0 + RouteBeats.SinkStart + d);
                for (float pl3 = RouteBeats.SinkLatA + 1.4f; pl3 < RouteBeats.SinkLatB; pl3 += 2.4f)
                    Prim(PrimitiveType.Sphere, _ch, "MudPool", Wd(pf3, pl3, 0f, 0.0f), new Vector3(3.0f, 0.1f, 3.0f), Quaternion.identity, pool, false);
            }

            g.AddComponent<FragileCargo.Core.SurfaceGripZone>().Config = GripCfg("SurfaceGrip_Sink", RouteBeats.SinkGrip, RouteBeats.SinkRoll);
            // the sturdy trees on the far side (capsule colliders are what the winch and tow line tie to), each with a red tarp-band so they read as "the anchors"
            Frame tf = FrameAt(s0 + RouteBeats.SinkStart + l + RouteBeats.TreeFwd);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 b = Wd(tf, sx * RouteBeats.TreeLat, 0f, 0f);
                GameObject t = Post(_ch, "AnchorTree", b, RouteBeats.TreeRadius, RouteBeats.TreeHeight, _bark);
                Capsulify(t.transform, RouteBeats.TreeRadius, RouteBeats.TreeHeight);
                if (!DressAnchorTree(t, b)) Cube(_ch, "TreeBand", b + Vector3.up * 1.5f, new Vector3(1.4f, 0.3f, 1.4f), _tarpRed, 0f);
            }

            // half-sunk props as the hint: a tyre stack and a plank sticking out of the mud
            Frame hf = FrameAt(s0 + RouteBeats.SinkStart + l * 0.5f);
            Prim(PrimitiveType.Cylinder, _ch, "SunkTyre", Wd(hf, 1.9f, 0f, 0.25f), new Vector3(0.9f, 0.18f, 0.9f), Quaternion.identity, _dark, false);
            LogAlong(_ch, "SunkPlank", Wd(hf, -2.6f, 1f, 0.5f), Dir3(hf.T) + Vector3.up * 0.8f, 0.12f, 2.6f, _wood, false);
            // wallow dressing: rut marks leading in, a dark berm and tall reeds on the outer side, glossy splash puddles with bubbles, a hazard sign at the mouth
            Material wet = Mat("SinkMudWet", TrackDir + "track_albedo.png", null, new Color(0.22f, 0.13f, 0.09f, 1f), Vector2.one, 0.85f, false);
            foreach (float rl in new[] { -1.7f, 0.9f })
            {
                for (float rd = -16f; rd < 0f; rd += 2.4f)
                    Prim(PrimitiveType.Sphere, _ch, "Rut", Wd(FrameAt(s0 + RouteBeats.SinkStart + rd), rl, 0f, 0.02f), new Vector3(0.6f, 0.12f, 2.6f), Quaternion.Euler(0f, YawOf(FrameAt(s0 + RouteBeats.SinkStart + rd).T), 0f), wet, false);
            }

            var rr = new System.Random((int)s0);
            for (int k = 0; k < 5; k++)
            {
                Frame pf2 = FrameAt(s0 + RouteBeats.SinkStart + 1f + k * l / 5f);
                float pl = Mathf.Lerp(RouteBeats.SinkLatA + 1.2f, RouteBeats.SinkLatB - 1.2f, (float)rr.NextDouble());
                Prim(PrimitiveType.Cylinder, _ch, "Splash", Wd(pf2, pl, 0f, 0.34f), new Vector3(1.4f + (float)rr.NextDouble(), 0.02f, 1.4f + (float)rr.NextDouble()), Quaternion.identity, _dark, false);
                for (int b = 0; b < 3; b++) Prim(PrimitiveType.Sphere, _ch, "Bubble", Wd(pf2, pl + (b - 1) * 0.35f, b * 0.2f, 0.4f), Vector3.one * (0.18f + 0.08f * b), Quaternion.identity, wet, false);
            }

            for (float d = -1f; d <= l + 1f; d += 2.6f)
            {
                Frame bf = FrameAt(s0 + RouteBeats.SinkStart + d);
                Prim(PrimitiveType.Sphere, _ch, "MudBerm", Wd(bf, RouteBeats.SinkLatA - 0.4f, 0f, 0.04f), new Vector3(3.4f, 0.14f, 2.8f), Quaternion.identity, wet, false);
                Prim(PrimitiveType.Sphere, _ch, "MudBermFirm", Wd(bf, RouteBeats.SinkLatB + 2.6f, 0f, 0.04f), new Vector3(2.6f, 0.12f, 2.4f), Quaternion.identity, wet, false);
                for (int r = 0; r < 5; r++)
                    Prim(PrimitiveType.Cylinder, _ch, "Reed", Wd(bf, RouteBeats.SinkLatA - 1.2f - (float)rr.NextDouble() * 1.6f, (float)rr.NextDouble() * 2f, 1.1f), new Vector3(0.07f, 1.1f, 0.07f), Quaternion.Euler((float)rr.NextDouble() * 10f, 0f, (float)rr.NextDouble() * 10f), _tarpOlive, false);
            }

            Frame sf = FrameAt(s0 + RouteBeats.SinkStart - 7f);
            Sign(_ch, "MUD", P(sf, 5.2f, 0f, 2.1f), YawOf(-sf.T), 2.4f, 0.9f, Ink, _dark, true, Yellow);
            Boxify(_ch.GetChild(_ch.childCount - 1));
            BeatHintAt(Wd(f, 0f, -6f, 1f), "", "Soft mud: if you bog down, Tow Line to a tree (or winch)");
        }

        /// <summary>A bonus cache on a stilt platform, 20 m down the verge from a log-and-earth mound: park on the mound, tie a Zipline from the bus roof to the platform post, ride over and grab it. Bonus only.</summary>
        private static void ZipDrop(float s0, float len)
        {
            Warn("ZIP DROP", s0);
            float side = RouteBeats.ZipSide, lat = side * RouteBeats.MoundLat;
            // the mound: a drive-up ramp then a flat top (collider slabs), log-faced
            const int steps = 6;
            for (int k = 0; k < steps; k++)
            {
                float d0 = Mathf.Lerp(RouteBeats.RampStart, RouteBeats.RampEnd, k / (float)steps), d1 = Mathf.Lerp(RouteBeats.RampStart, RouteBeats.RampEnd, (k + 1) / (float)steps);
                float y0 = RouteBeats.MoundTop * k / steps, y1 = RouteBeats.MoundTop * (k + 1) / steps;
                Frame a = FrameAt(s0 + d0), b = FrameAt(s0 + d1);
                Vector3 pa = Wd(a, lat, 0f, y0), pb = Wd(b, lat, 0f, y1);
                SlabCollider("MoundRamp", pa, pb, RouteBeats.MoundWidth, 1.2f, Dir3(a.R));
                VisualSlab("MoundRampDeck", pa, pb, RouteBeats.MoundWidth, 0.2f, Dir3(a.R), _wood);
            }

            Frame top0 = FrameAt(s0 + RouteBeats.RampEnd), top1 = FrameAt(s0 + RouteBeats.PlateauEnd);
            Vector3 ta = Wd(top0, lat, 0f, RouteBeats.MoundTop), tb = Wd(top1, lat, 0f, RouteBeats.MoundTop);
            SlabCollider("MoundTop", ta, tb, RouteBeats.MoundWidth, 1.2f, Dir3(top0.R));
            VisualSlab("MoundTopDeck", ta, tb, RouteBeats.MoundWidth, 0.2f, Dir3(top0.R), _wood);
            foreach (float sx in new[] { -1f, 1f })
            {
                Frame mf = FrameAt(s0 + (RouteBeats.RampEnd + RouteBeats.PlateauEnd) * 0.5f);
                LogAlong(_ch, "MoundKerb", Wd(mf, lat + sx * (RouteBeats.MoundWidth * 0.5f + 0.1f), 0f, RouteBeats.MoundTop - 0.2f), Dir3(mf.T), 0.35f, RouteBeats.PlateauEnd - RouteBeats.RampEnd, _bark, false);
            }

            // the stilt platform with its anchor post (capsule collider) and a bright tarp so it reads from the road; the bonus crate is placed on its deck by the loot builder
            Frame pf = FrameAt(s0 + RouteBeats.PlatformFwd);
            float h = RouteBeats.DeckHeight, sz = RouteBeats.PlatformSize;
            Prim(PrimitiveType.Cube, _ch, "PlatformDeck", Wd(pf, lat, 0f, h - 0.15f), new Vector3(sz, 0.3f, sz), Quaternion.Euler(0f, YawOf(pf.T), 0f), _wood, true);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz2 in new[] { -1f, 1f })
                    Post(_ch, "Stilt", Wd(pf, lat + sx * (sz * 0.5f - 0.3f), sz2 * (sz * 0.5f - 0.3f), -0.8f), 0.18f, h + 0.8f, _bark);
            float deckY = Wd(pf, lat, 0f, h).y;   // the deck is level at its centre height: rail posts / zip post stand ON it, not at the sloping ground under their own footing (they floated 2 m)
            // railings: posts and a top bar on both sides and the far end (the mound side stays open for the landing)
            foreach (float sx in new[] { -1f, 1f })
            {
                for (float rz = -sz * 0.5f + 0.2f; rz <= sz * 0.5f - 0.1f; rz += 1.2f) RailPost(OnDeck(Wd(pf, lat + sx * (sz * 0.5f - 0.1f), rz, h), deckY), 1.0f, 0.06f);
                Prim(PrimitiveType.Cube, _ch, "DeckRail", OnDeck(Wd(pf, lat + sx * (sz * 0.5f - 0.1f), 0f, h + 1.0f), deckY + 1.0f), new Vector3(0.08f, 0.08f, sz), Quaternion.Euler(0f, YawOf(pf.T), 0f), _wood, false);
            }

            for (float rx = -sz * 0.5f + 0.2f; rx <= sz * 0.5f - 0.1f; rx += 1.2f) RailPost(OnDeck(Wd(pf, lat + rx, sz * 0.5f - 0.1f, h), deckY), 1.0f, 0.06f);
            Prim(PrimitiveType.Cube, _ch, "DeckRail", OnDeck(Wd(pf, lat, sz * 0.5f - 0.1f, h + 1.0f), deckY + 1.0f), new Vector3(sz, 0.08f, 0.08f), Quaternion.Euler(0f, YawOf(pf.T), 0f), _wood, false);
            
            Vector3 pb2 = OnDeck(Wd(pf, lat, sz * 0.5f - 0.4f, h), deckY);
            GameObject post = Post(_ch, "ZipPost", pb2, 0.16f, RouteBeats.PostHeight, _bark);
            Capsulify(post.transform, 0.16f, RouteBeats.PostHeight);
            Cube(_ch, "PlatformTarp", Wd(pf, lat, -sz * 0.5f + 0.2f, h + 1.2f), new Vector3(sz, 1.8f, 0.08f), _tarpOrange, YawOf(pf.T));
            // a tall mast at the platform corner with a sagging demo line down to the mound top, so the two zip ends read from the road
            Vector3 mastBase = OnDeck(Wd(pf, lat - side * (sz * 0.5f - 0.3f), sz * 0.5f - 0.3f, h), deckY);
            GameObject mast = Post(_ch, "ZipMast", mastBase, 0.12f, 7f, _bark);
            Capsulify(mast.transform, 0.12f, 7f);
            Vector3 hi = mastBase + Vector3.up * 6.6f, lo = Wd(top0, lat, 0f, RouteBeats.MoundTop + 1.0f);
            Prim(PrimitiveType.Cube, _ch, "ZipDemoLine", (hi + lo) * 0.5f, new Vector3(0.05f, 0.05f, Vector3.Distance(hi, lo)), Quaternion.LookRotation(hi - lo), _dark, false);
            BeatHintAt(Wd(FrameAt(s0 + RouteBeats.RampStart), lat, 0f, 1f), "", "Drive up the mound: Zipline from the bus roof to the platform post");
        }
    }
}
