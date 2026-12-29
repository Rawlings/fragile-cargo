using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Settlements workstream (S), part 2: track-frame helpers, the textured track ribbon + camp pads, Base Camp, the three checkpoint camps (placed on the
    /// v2 track points, facing the track), the road signs and the collider pass. Camps use a track frame: lateral metres (negative = left of travel,
    /// positive = right) and forward metres along the track at the camp's arc length.
    /// </summary>
    public static partial class AmazonSettlements
    {
        // ---------------------------------------------------------------- track frame

        private struct Frame
        {
            public float S;
            public Vector2 P, T, R; // position, unit tangent (towards the harbour), unit right
        }

        private static Frame FrameAt(float s)
        {
            s = Mathf.Clamp(s, 0.5f, TrackPath.Length - 0.5f);
            Vector2 p = TrackPath.At(s), t = TrackPath.Tangent(s);
            return new Frame { S = s, P = p, T = t, R = new Vector2(t.y, -t.x) };
        }

        private static Frame FrameAtPoint(Vector3 world) => FrameAt(TrackPath.ArcOf(world.x, world.z, out _));

        private static Vector2 XZ(Frame f, float lat, float fwd) => f.P + f.R * lat + f.T * fwd;

        /// <summary>World x/z at (lat, fwd) with y = height offset above the ground (the helpers add the terrain height).</summary>
        private static Vector3 P(Frame f, float lat, float fwd, float dy = 0f)
        {
            Vector2 q = XZ(f, lat, fwd);
            return new Vector3(q.x, dy, q.y);
        }

        private static float YawOf(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

        /// <summary>Yaw that makes an object's local +z (its door / face) point at the track centre line from lateral offset <paramref name="lat"/>.</summary>
        private static float FaceTrack(Frame f, float lat) => YawOf(f.R * (lat > 0f ? -1f : 1f));

        // ---------------------------------------------------------------- colliders

        /// <summary>One BoxCollider on <paramref name="t"/> that covers every renderer beneath it, in t's local space (simplified collider for huts, tents, crate stacks...).</summary>
        private static bool Boxify(Transform t)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return false;
            bool any = false;
            Bounds b = new Bounds();
            Matrix4x4 toLocal = t.worldToLocalMatrix;
            foreach (Renderer r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                Bounds lb;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) lb = mf.sharedMesh.bounds;      // exact mesh-space bounds (r.localBounds is not reliable for freshly built objects)
                else { Bounds wb = r.bounds; lb = new Bounds(r.transform.InverseTransformPoint(wb.center), r.transform.InverseTransformVector(wb.size)); }
                Matrix4x4 m = toLocal * r.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 q = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }

            if (!any) return false;
            if (b.size.x > 60f || b.size.y > 60f || b.size.z > 60f) { Debug.LogWarning("[Camps] Boxify skipped an oversized collider on " + t.name + " size " + b.size); return false; }
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size;
            return true;
        }

        /// <summary>Capsule collider for a cylinder primitive (unit cylinder = radius 0.5, height 2 in local space), so the world size follows the primitive's scale.</summary>
        private static void Capsulify(Transform t, float radius, float height)
        {
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            c.direction = 1;
            c.radius = 0.5f;
            c.height = 2f;
            c.center = Vector3.zero;
        }

        /// <summary>Gives every direct child of <paramref name="root"/> (and of its sections) that has meshes but no collider yet a simplified box. Names starting with a skip prefix stay collider-free (decals, the ribbon).</summary>
        private static void Solidify(Transform root, params string[] skip)
        {
            foreach (Transform section in root)
            {
                if (StartsWithAny(section.name, skip)) continue;
                if (section.name == "TrackRibbon") continue;
                foreach (Transform child in section)
                {
                    if (StartsWithAny(child.name, skip)) continue;
                    if (child.GetComponentInChildren<Collider>(true) != null) continue;
                    if (child.GetComponentInChildren<Light>(true) != null && child.GetComponentInChildren<Renderer>() == null) continue;
                    Boxify(child);
                }
            }
        }

        private static bool StartsWithAny(string n, string[] prefixes)
        {
            foreach (string p in prefixes) if (n.StartsWith(p)) return true;
            return false;
        }

        // ---------------------------------------------------------------- track

        private static void BuildTrack()
        {
            var go = new GameObject("TrackRibbon");
            go.transform.SetParent(_root, false);
            var art = go.AddComponent<TrackArt>();
            var so = new SerializedObject(art);
            so.FindProperty("_material").objectReferenceValue = _ribbonMat;
            so.ApplyModifiedPropertiesWithoutUndo();
            Frame bc = FrameAt(1f);
            Pad(_root, "PadBaseCamp", AmazonLayout.BaseCamp + new Vector3(bc.T.x, 0f, bc.T.y) * -4f, 26f);
            foreach (Vector3 cp in AmazonLayout.Checkpoints) Pad(_root, "PadCheckpoint", cp, 15f);
        }

        // ---------------------------------------------------------------- base camp

        private static void BuildBaseCamp()
        {
            Transform c = new GameObject("BaseCamp").transform;
            c.SetParent(_root, false);
            Frame f = FrameAt(1f);
            // gate over the start of the track (clear of the 24 x 24 m spawn square)
            const float gateFwd = 26f;
            Frame g = FrameAt(gateFwd);
            foreach (float sx in new[] { -1f, 1f })
            {
                Transform gp = Pivot(c, "GatePost", P(g, sx * 7.6f, 0f), YawOf(g.T));
                // audit5: pole planted below the lowest ground under it and collared with stones
                float gmin = 0f;
                for (int k = 0; k < 8; k++) gmin = Mathf.Min(gmin, GroundLocal(gp, new Vector3(Mathf.Cos(k * 0.785f), 0f, Mathf.Sin(k * 0.785f)) * 0.9f));
                Post(gp, "Pole", new Vector3(0f, gmin - 0.5f, 0f), 0.3f, 7f - (gmin - 0.5f), _bark);
                for (int k = 0; k < 4; k++) { float a = k * 1.571f + 0.4f; StonePier(gp, Mathf.Cos(a) * 0.55f, Mathf.Sin(a) * 0.55f, GroundLocal(gp, new Vector3(Mathf.Cos(a) * 0.55f, 0f, Mathf.Sin(a) * 0.55f)) + 0.45f, 0.5f, k); }
                Cube(gp, "Brace", new Vector3(-sx * 0.9f, 5.6f, 0f), new Vector3(2.2f, 0.25f, 0.25f), _dark).transform.localRotation = Quaternion.Euler(0f, 0f, sx * 35f);
            }

            // a lintel log and a hanging plank board join the two posts, so the pair reads as the camp's gateway (and as "this way out"), not two gallows.
            // Parts are local to a pivot on the road's centre (more than 3 m up, so the ground snap leaves them on the posts).
            Transform top = Pivot(c, "GateTop", P(g, 0f, 0f), YawOf(g.T));
            Cube(top, "Lintel", new Vector3(0f, 6.6f, 0f), new Vector3(16.2f, 0.42f, 0.42f), _bark);
            // the board hangs high: its lower edge (5.6 m) clears the bus, roof box and margin
            for (int k = 0; k < 2; k++) Cube(top, "GateBoard", new Vector3(0f, 6.05f - k * 0.3f, 0f), new Vector3(k == 0 ? 5.2f : 4.9f, 0.3f, 0.12f), k == 1 ? _dark : _bark);
            foreach (float sx in new[] { -2.2f, 2.2f }) Cube(top, "GateStrap", new Vector3(sx, 6f, 0f), new Vector3(0.09f, 0.82f, 0.18f), _dark);
            Sign(c, "BASE CAMP", P(g, 0f, 0f, 6.2f), YawOf(-g.T), 15f, 2.4f, new Color(1f, 0.93f, 0.7f), _dark);
            Flag(c, P(g, -7.6f, 0f, 7f), 2.2f, _tarpRed);
            Flag(c, P(g, 7.6f, 0f, 7f), 2.2f, _tarpOrange);

            // Designed camp (opening-shot pass). The rig stands on the track at fwd -1..-9 (bus, trailer, crate); everything is arranged round it.
            // 1) loading area on the right: the first package pile on a pallet beside the trailer, crate stacks and barrels lined up behind it.
            PackagePile(c, P(f, 7.5f, -6f), FaceTrack(f, 7.5f), new Color(1f, 0.78f, 0.1f), "BASE", false);
            CrateStack(c, P(f, 12.5f, -2f), FaceTrack(f, 12.5f) + 8f, 3);
            CrateStack(c, P(f, 12.5f, -11f), FaceTrack(f, 12.5f) - 8f, 5);
            string[] bar = { "SM_Gen_Prop_Barrel_Wood_01", "SM_Gen_Prop_Barrel_Metal_01", "SM_Gen_Prop_Barrel_Wood_02", "SM_Gen_Prop_Barrel_Metal_02" };
            for (int i = 0; i < 4; i++) BarrelAt(c, P(f, 10f + (i % 2) * 1.1f, -15f - (i / 2) * 1.1f), i * 40f, i);
            SackHeap(c, Ground(P(f, 5.8f, -12.5f)), 20f, 3);
            // 2) campfire clearing on the left: one fire, seats round it, three tents in an arc behind it, all facing the fire.
            const float fireLat = -15f, fireFwd = -7f;
            FirePit(c, P(f, fireLat, fireFwd));
            Vector2 fireXZ = XZ(f, fireLat, fireFwd);
            foreach (Vector3 tt in new[] { new Vector3(-23.5f, -1.5f, 0f), new Vector3(-24.5f, -8f, 0f), new Vector3(-22f, -14.5f, 0f) })
            {
                Vector2 tp = XZ(f, tt.x, tt.y);
                Tent(c, P(f, tt.x, tt.y), YawOf(fireXZ - tp), 4.6f, 5.6f, tt.y > -5f ? _tarpOlive : tt.y > -11f ? _tarpOrange : _tarpBlue);
            }

            // 3) the trailhead board, ahead-left of the bus (world signs are off, so the board is just posts + a plank frame)
            Sign(c, "DELIVER ALL", P(f, -7.5f, 12f, 2.5f), YawOf(-f.T), 4.2f, 1f, new Color(1f, 0.93f, 0.7f), _dark, true);
            WaterTank(c, P(f, -31f, -20f), YawOf(f.T) + 20f);
            Report("BaseCamp", c);
        }

        // ---------------------------------------------------------------- checkpoints

        private static void CampName(Transform parent, string text, Frame f, float lat, float fwd)
        {
            Sign(parent, text, P(f, lat, fwd, 3.6f), YawOf(-f.T), 4.6f, 1.0f, new Color(1f, 0.93f, 0.75f), _dark, true);
        }

        private static void BuildVillage(int i)
        {
            Transform c = new GameObject("Village").transform;
            c.SetParent(_root, false);
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[i]);
            StiltHut(c, P(f, -12f, 7f), FaceTrack(f, -12f) + 10f, 5f, 4.4f);
            StiltHut(c, P(f, -13f, -7f), FaceTrack(f, -13f) - 10f, 4.4f, 4f);
            StiltHut(c, P(f, -14f, 24f), FaceTrack(f, -14f), 4.2f, 3.8f); // audit4: was inside the bell tower footprint
            // Village straddles the road: two huts on the far side and a communal fire, so the stop feels like arriving somewhere.
            StiltHut(c, P(f, 14f, 9f), FaceTrack(f, 14f) + 180f - 8f, 4.6f, 4.2f);
            StiltHut(c, P(f, 15f, -8f), FaceTrack(f, 15f) + 180f + 8f, 4.2f, 3.9f);
            FirePit(c, P(f, -15f, 1f));
            Kenney("Watercraft", "boat-row-small", c, P(f, -8.5f, -14f), YawOf(f.T) + 8f, 4.6f);
            Kenney("Watercraft", "boat-row-small", c, P(f, -9f, -19f), YawOf(f.T) - 6f, 4.2f);
            FishRack(c, P(f, -9f, 0f), YawOf(f.T) + 90f);
            FishRack(c, P(f, -9.4f, 4f), YawOf(f.T) + 85f);
            for (int k = 0; k < 4; k++) BarrelAt(c, P(f, -9f - k * 0.9f, 12f), k * 33f, k);
            SackHeap(c, Ground(P(f, -8.5f, -4f)), 30f, 5);
            Flag(c, P(f, -8f, 9f), 6f, _tarpOrange);
            PackagePile(c, P(f, PileLateral[i], 0f), FaceTrack(f, PileLateral[i]), new Color(1f, 0.45f, 0.05f), "Village");
            CampName(c, "VILLAGE", f, -8f, -20f);
            BellTower(c, P(f, -20f, 12f), YawOf(f.T));
            Report("Village", c);
        }

        private static void FishRack(Transform parent, Vector3 pos, float yaw)
        {
            Transform p = Pivot(parent, "FishRack", pos, yaw);
            foreach (float s in new[] { -1f, 1f }) { Post(p, "Leg", new Vector3(s * 1.6f, 0f, -0.35f), 0.07f, 1.9f, _bark); Post(p, "Leg", new Vector3(s * 1.6f, 0f, 0.35f), 0.07f, 1.9f, _bark); }
            Prim(PrimitiveType.Cylinder, p, "Beam", new Vector3(0f, 1.85f, 0f), new Vector3(0.1f, 1.7f, 0.1f), Quaternion.Euler(0f, 0f, 90f), _bark);
            Material fish = Colour("Fish", new Color(0.75f, 0.8f, 0.82f), false);
            for (int k = 0; k < 9; k++) Prim(PrimitiveType.Capsule, p, "Fish", new Vector3(-1.4f + k * 0.35f, 1.4f, (k % 2) * 0.12f - 0.06f), new Vector3(0.14f, 0.24f, 0.07f), Quaternion.Euler(0f, 0f, (k % 3 - 1) * 4f), fish);
        }

        private static void BuildSawmill(int i)
        {
            Transform c = new GameObject("Sawmill").transform;
            c.SetParent(_root, false);
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[i]);
            // open shed (right): 4 posts and a sloped iron roof, saw table and a blade
            Transform s = Pivot(c, "SawShed", P(f, 15f, 2f), YawOf(f.T) + 90f);
            foreach (float sx in new[] { -1f, 1f }) { foreach (float sz in new[] { -1f, 1f }) Post(s, "ShedPost", new Vector3(sx * 3f, 0f, sz * 2.3f), 0.14f, 3.3f, _bark); }
            Cube(s, "Roof", new Vector3(0f, 3.5f, 0f), new Vector3(7.2f, 0.12f, 5.6f), _metal).transform.localRotation = Quaternion.Euler(0f, 0f, 6f);
            Cube(s, "Table", new Vector3(0f, 0.85f, 0f), new Vector3(4.2f, 0.18f, 1.1f), _wood);
            foreach (float sx in new[] { -1f, 1f }) Cube(s, "TableLeg", new Vector3(sx * 1.8f, 0.4f, 0f), new Vector3(0.18f, 0.8f, 0.9f), _dark);
            Prim(PrimitiveType.Cylinder, s, "Blade", new Vector3(0.3f, 1.25f, 0f), new Vector3(1.3f, 0.025f, 1.3f), Quaternion.Euler(0f, 0f, 90f), Colour("SawSteel", new Color(0.7f, 0.72f, 0.75f), false));
            LogAlong(s, "TableLog", new Vector3(-0.7f, 1.2f, 0f), Vector3.right, 0.3f, 3f, _bark);
            BarrelAt(c, P(f, 11f, -3f), 0f, 0);
            BarrelAt(c, P(f, 11f, -4.2f), 20f, 1);
            // log piles and plank stacks (right), loose logs (left)
            LogPile(c, P(f, 13f, 14f), YawOf(f.T) + 90f);
            LogPile(c, P(f, 17f, 11f), YawOf(f.T) + 80f);
            LogPile(c, P(f, 13f, -13f), YawOf(f.T) + 95f);
            PlankStack(c, P(f, 18f, -8f), YawOf(f.T) + 90f);
            PlankStack(c, P(f, 19f, -3f), YawOf(f.T) + 95f);
            for (int k = 0; k < 5; k++) Rock(c, "SM_Gen_Env_Log_0" + (1 + k % 2), P(f, -17.5f - k * 0.5f, 10f - k * 0.3f), 20f + k * 7f, 3f, true);
            Tent(c, P(f, -15f, -8f), FaceTrack(f, -15f), 4.5f, 5f, _tarpOlive);
            Flag(c, P(f, 9f, 7f), 6f, _tarpBlue);
            PackagePile(c, P(f, PileLateral[i], 0f), FaceTrack(f, PileLateral[i]), new Color(0.1f, 0.85f, 1f), "Sawmill");
            CampName(c, "SAWMILL", f, 8f, -20f);
            LogDerrick(c, P(f, 19f, 18f), YawOf(f.R));
            SawmillStack(c, P(f, 24f, -2f), YawOf(f.T) + 90f);
            Report("Sawmill", c);
        }

        private static void BuildRiverCamp(int i)
        {
            Transform c = new GameObject("RiverCamp").transform;
            c.SetParent(_root, false);
            Frame f = FrameAtPoint(AmazonLayout.Checkpoints[i]);
            // tents round a fire on the left, boats pulled ashore on the right, facing the track
            Tent(c, P(f, -19f, -7f), FaceTrack(f, -19f) + 10f, 5.5f, 6f, _tarpBlue); // audit5: 2 m further out, clear of the barrels once the pad footing is added
            Tent(c, P(f, -18f, -16f), FaceTrack(f, -18f) - 15f, 5f, 5.5f, _tarpOrange);
            Tent(c, P(f, -19f, -26f), FaceTrack(f, -19f) + 20f, 4f, 4.5f, _tarpOlive);
            FirePit(c, P(f, -11f, -11f));
            GameObject boat1 = Prop(c, "Own_Prop_Boat_01", P(f, 10f, -10f), YawOf(f.T) + 15f, 1.05f);
            Prop(c, "Own_Prop_Boat_01", P(f, 11f, 12f), YawOf(f.T) - 10f + 180f, 0.9f);
            Prop(c, "Own_Prop_Oars_01", P(f, 9f, -7.5f), YawOf(f.T) + 70f);
            for (int k = 0; k < 5; k++) BarrelAt(c, P(f, -12f + (k % 3) * 1f, -2f + (k / 3) * 1f), k * 29f, k);
            CrateStack(c, P(f, -19f, -30f), 15f, 9);
            Prop(c, "SM_Gen_Prop_Rope_02", P(f, -10.2f, -6f), 0f);
            Flag(c, P(f, -8.5f, -1f), 6.5f, _tarpRed);
            PackagePile(c, P(f, PileLateral[i], 0f), FaceTrack(f, PileLateral[i]), new Color(1f, 0.1f, 0.65f), "RiverCamp");
            CampName(c, "RIVER CAMP", f, 8f, -20f);
            LanternMast(c, Flattest(P(f, -27f, 4f), 0f, 8f, 8f, 4f));
            Report("RiverCamp", c);
        }

        // ---------------------------------------------------------------- camp landmarks: one tall, differently coloured silhouette per camp, readable above the canopy from the road (visual only)

        /// <summary>Village: a timber bell tower with an orange pyramid roof, ~17 m.</summary>
        private static void BellTower(Transform parent, Vector3 pos, float yaw)
        {
            Transform p = Pivot(parent, "BellTower", pos, yaw);
            const float h = 23f;
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
            {
                // audit5: each leg reaches its own ground and stands on a stone footing
                float gl = GroundLocal(p, new Vector3(sx * 2.4f, 0f, sz * 2.4f)), by = Mathf.Min(-0.5f, gl - 0.45f);
                Post(p, "Leg", new Vector3(sx * 2.4f, by, sz * 2.4f), 0.28f, h - by, _bark);
                StonePier(p, sx * 2.4f, sz * 2.4f, gl + 0.5f, 1.1f, (int)(sx * 2f + sz));
            }
            for (int k = 1; k <= 4; k++)
            {
                float y = k * 5f;
                Cube(p, "Brace", new Vector3(0f, y, -2.4f), new Vector3(4.9f, 0.22f, 0.22f), _wood);
                Cube(p, "Brace", new Vector3(0f, y, 2.4f), new Vector3(4.9f, 0.22f, 0.22f), _wood);
                Cube(p, "Brace", new Vector3(-2.4f, y, 0f), new Vector3(0.22f, 0.22f, 4.9f), _wood);
                Cube(p, "Brace", new Vector3(2.4f, y, 0f), new Vector3(0.22f, 0.22f, 4.9f), _wood);
            }

            Cube(p, "Belfry", new Vector3(0f, h + 0.2f, 0f), new Vector3(8f, 0.4f, 8f), _wood);
            for (int k = 0; k < 5; k++)
            {
                float w = 9.6f - k * 1.9f;
                Cube(p, "Roof", new Vector3(0f, h + 2.8f + 0.275f + k * 0.55f, 0f), new Vector3(w, 0.55f, w), _tarpOrange);
            }

            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
                Post(p, "RoofPost", new Vector3(sx * 2.4f, h + 0.4f, sz * 2.4f), 0.16f, 2.4f, _bark);
            Prim(PrimitiveType.Sphere, p, "Bell", new Vector3(0f, h + 2.2f, 0f), new Vector3(1.5f, 1.7f, 1.5f), Quaternion.identity, _metal);
        }

        /// <summary>Sawmill: an A-frame log derrick with a hanging log (no pennant: owner bans flags), ~38 m.</summary>
        private static void LogDerrick(Transform parent, Vector3 pos, float yaw)
        {
            Transform p = Pivot(parent, "LogDerrick", pos, yaw);
            const float h = 38f, spread = 9f;
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 b = new Vector3(sx * spread, -0.4f, 0f), t = new Vector3(sx * 0.12f, h, 0f);
                LogAlong(p, "Leg", (b + t) * 0.5f, t - b, 0.38f, (t - b).magnitude, _bark);
            }

            foreach (float ty in new[] { 10f, 22f })
            {
                float legX = Mathf.Lerp(spread, 0.12f, (ty + 0.4f) / (h + 0.4f));   // the legs' x at this height: the tie ends bury into them
                Cube(p, "Tie", new Vector3(0f, ty, 0f), new Vector3(legX * 2f, 0.3f, 0.3f), _wood);
            }
            LogAlong(p, "Boom", new Vector3(0f, h + 0.1f, 3.6f), Vector3.forward, 0.28f, 9f, _bark);
            LogAlong(p, "Chain", new Vector3(0f, h - 3.4f, 7.4f), Vector3.up, 0.05f, 7f, _metal);
            LogAlong(p, "HangingLog", new Vector3(0f, h - 7.4f, 7.4f), Vector3.right, 0.42f, 5.6f, _bark);
        }

        /// <summary>River camp: a tall mast with a cross-yard, guy ropes and three glowing pink lanterns, ~30 m.</summary>
        private static void LanternMast(Transform parent, Vector3 pos)
        {
            Transform p = Pivot(parent, "LanternMast", pos, 0f);
            const float h = 28f;
            float mg = 0f;
            for (int k = 0; k < 8; k++) mg = Mathf.Min(mg, GroundLocal(p, new Vector3(Mathf.Cos(k * 0.785f), 0f, Mathf.Sin(k * 0.785f)) * 1.1f));
            Post(p, "Mast", new Vector3(0f, mg - 0.5f, 0f), 0.3f, h - (mg - 0.5f), _bark);
            for (int k = 0; k < 5; k++) { float a = k * 1.2566f; StonePier(p, Mathf.Cos(a) * 0.7f, Mathf.Sin(a) * 0.7f, GroundLocal(p, new Vector3(Mathf.Cos(a) * 0.7f, 0f, Mathf.Sin(a) * 0.7f)) + 0.5f, 0.6f, k); }
            Cube(p, "Yard", new Vector3(0f, h - 4f, 0f), new Vector3(7f, 0.25f, 0.25f), _wood);
            Material glow = new Material(_tarpRed) { name = "LanternGlowEmissive" };
            glow.SetColor("_BaseColor", new Color(1f, 0.15f, 0.65f));
            glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", new Color(3f, 0.3f, 1.8f));
            for (int k = 0; k < 3; k++)
                Prim(PrimitiveType.Sphere, p, "Lantern", new Vector3(k == 1 ? 0f : (k == 0 ? -3.2f : 3.2f), k == 1 ? h + 0.8f : h - 5.2f, 0f), Vector3.one * (k == 1 ? 1.6f : 1.1f), Quaternion.identity, glow);
            // audit5: the guy anchors are real stone cairns, but on a steep bank a 12 m run drops them 5 m below the mast foot; pick, per corner, the run that keeps the anchor within ~1.3 m of the foot's height
            foreach (Vector2 g in new[] { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) })
            {
                Vector3 t = new Vector3(0f, 9.5f, 0f), b = Vector3.zero; float bestScore = float.MaxValue; // guys anchor low and short, not long lines across the view
                for (float d = 8.5f; d >= 4.5f; d -= 0.5f)
                {
                    float gl = GroundLocal(p, new Vector3(g.x, 0f, g.y) * (d * 0.7071f));
                    float score = Mathf.Max(0f, Mathf.Abs(gl) - 1.3f) * 4f - d * 0.15f;
                    if (score < bestScore) { bestScore = score; b = new Vector3(g.x * d * 0.7071f, gl - 0.1f, g.y * d * 0.7071f); }
                }
                LogAlong(p, "Guy", (b + t) * 0.5f, t - b, 0.04f, (t - b).magnitude, _dark);
                StonePier(p, b.x, b.z, b.y + 0.7f, 0.9f, (int)(g.x * 2f + g.y));
            }
        }

        private static void Report(string name, Transform camp)
        {
            foreach (Transform t in camp)
            {
                float d = TrackPath.DistanceTo(t.position.x, t.position.z);
                if (d < 7.5f && !t.name.StartsWith("Flag") && !t.name.StartsWith("Sign")) Debug.LogWarning("[Settlements] " + name + "/" + t.name + " is only " + d.ToString("F1") + " m from the track centre");
            }
        }

        // ---------------------------------------------------------------- road signs at the camps

        private static void BuildRoadSigns()
        {
            Transform t = new GameObject("RoadSigns").transform;
            t.SetParent(_root, false);
            for (int i = 0; i < AmazonLayout.Checkpoints.Length; i++)
            {
                Vector3 cp = AmazonLayout.Checkpoints[i];
                float s = TrackPath.ArcOf(cp.x, cp.z, out _) - 30f;
                Frame f = FrameAt(s);
                Sign(t, AmazonLayout.CheckpointNames[i].ToUpper() + " AHEAD", P(f, 6.8f, 0f, 2.4f), YawOf(-f.T), 5.4f, 0.9f, new Color(1f, 0.93f, 0.7f), _dark, true);
            }
        }
    }
}
