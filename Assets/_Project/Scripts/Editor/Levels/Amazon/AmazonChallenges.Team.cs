using System.Collections.Generic;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Team set pieces (owner 2026-12-13: "challenges for the entire team that require building"). Each is solid static scenery that a bare bus cannot just roll over, one big
    /// supply stack beside it (placed by LevelLoot.TeamStacks), and the existing free-build pieces (planks, logs, ramps, tow line) as the answer. Never a lock: every pit
    /// has a climb-out slope, so a brave driver with a run-up can still crash through; unstick covers the rest. Supporters haul the stack, the driver lines up and revs.
    /// </summary>
    public static partial class AmazonSettlements
    {
        private const float TeamHalfW = 5.6f, PitDepth = 1.7f;
        private static int _jamVariant;

        /// <summary>Rise per metre of the ground along the structure being built (the culvert sits on the ~14 deg climb to the cliffs: a level ditch there is buried in the hillside); 0 = level.</summary>
        private static float _grade;

        private static Vector3 At3(Frame f, float lat, float fwd, float y) { Vector2 q = XZ(f, lat, fwd); return new Vector3(q.x, y + _grade * fwd, q.y); }

        /// <summary>Solid box with a collider, top surface from a to b, drawn in <paramref name="m"/>.</summary>
        private static GameObject Block(string name, Vector3 a, Vector3 b, float width, float thick, Vector3 rightH, Material m)
        {
            GameObject g = Slab(name, a, b, width, thick, rightH, m);
            if (g != null) g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>Keeps the collider of a solid block but stops drawing its flat box (a Blender model is placed over it).</summary>
        private static void HideVisual(GameObject g)
        {
            if (g == null) return;
            Renderer r = g.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
        }

        /// <summary>One of our own Blender models (origin: footprint centre on the ground) placed under the challenge root; null when the model is missing.</summary>
        /// <summary>Own_Prop_AnchorTree (Tools/blender/props_obstacles.py: bark trunk, stubs, hemp lashing + red band) replaces the primitive post's look; the capsule collider the winch ties to is unchanged.</summary>
        private static bool DressAnchorTree(GameObject post, Vector3 foot)
        {
            GameObject model = PlaceOwn("Own_Prop_AnchorTree", foot + Vector3.down * 0.15f, Quaternion.Euler(0f, (foot.x * 37f + foot.z * 11f) % 360f, 0f));
            if (model == null) return false;
            model.name = "AnchorTreeModel";
            foreach (Renderer r in post.GetComponentsInChildren<Renderer>()) r.enabled = false;
            return true;
        }

        private static GameObject PlaceOwn(string name, Vector3 pos, Quaternion rot)
        {
            GameObject g = VendorProps.Spawn(name);
            if (g == null) return null;
            g.transform.SetParent(_ch, false);
            g.transform.SetPositionAndRotation(pos, rot);
            return g;
        }

        private static void LogRow(Frame f, float latA, float latB, float fwd, float y, int rows, float r)
        {
            for (int k = 0; k < rows; k++)
                LogAlong(_ch, "StackLog", At3(f, (latA + latB) * 0.5f, fwd + (k % 2) * 0.35f, y + r + k * r * 1.75f), Dir3(f.R), r, Mathf.Abs(latB - latA), _bark, false);
        }

        /// <summary>Draws one of the Own_Prop_Crib* Blender models over a physics slab (same frame as <see cref="Slab"/>: pivot = top-surface centre, +Z along a-&gt;b, up perpendicular to the slope); the slab keeps its collider but is no longer drawn. Z is scaled to the slab length.</summary>
        private static GameObject DressSlab(string model, GameObject slab, Vector3 a, Vector3 b, Vector3 rightH, float modelLen, bool flip = false)
        {
            if (slab == null || !VendorProps.Exists(model)) return null;
            Vector3 fwd = (b - a).normalized;
            Vector3 right = (rightH - Vector3.Dot(rightH, fwd) * fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, right);
            GameObject g = PlaceOwn(model, (a + b) * 0.5f, Quaternion.LookRotation(fwd, up) * Quaternion.Euler(0f, flip ? 180f : 0f, 0f));
            if (g == null) return null;
            g.transform.localScale = new Vector3(1f, 1f, (b - a).magnitude / modelLen);
            g.name = model + "_Dress";
            HideVisual(slab);
            return g;
        }

        private static string CribModel(string family, int variants) => "Own_Prop_" + family + "_0" + (1 + (_cribVariant++ % variants));
        private static int _cribVariant;

        /// <summary>Earth ramp up to deck height <paramref name="h"/>, flat deck, sides closed by earth shoulders (no bypass over the verge).</summary>
        private static void Ramp(Frame f, float y0, float fwdA, float fwdB, float h, bool up, float halfW = TeamHalfW)
        {
            Vector3 a = At3(f, 0f, up ? fwdA : fwdB, y0), b = At3(f, 0f, up ? fwdB : fwdA, y0 + h);
            Vector3 from = up ? a : b, to = up ? b : a;
            GameObject slab = Block(up ? "RampUp" : "RampDown", from, to, halfW * 2f, h + 2f, Dir3(f.R), _bark);
            DressSlab(CribModel("CribRamp", 2), slab, from, to, Dir3(f.R), 8.2f, !up);
        }

        private static void Deck(Frame f, float y0, float fwdA, float fwdB, float h, bool pitAhead = false)
        {
            // drawn as 3 m crib/plank modules (the one that ends at a pit carries the crib face); the slab collider is unchanged
            GameObject deckSlab = Block("Deck", At3(f, 0f, fwdA, y0 + h), At3(f, 0f, fwdB, y0 + h), TeamHalfW * 2f, h + 2f, Dir3(f.R), _bark);
            int modules = Mathf.Max(1, Mathf.RoundToInt((fwdB - fwdA) / 3f));
            for (int k = 0; k < modules; k++)
            {
                float m0 = Mathf.Lerp(fwdA, fwdB, k / (float)modules), m1 = Mathf.Lerp(fwdA, fwdB, (k + 1) / (float)modules);
                bool face = pitAhead && k == modules - 1;
                DressSlab(face ? CribModel("CribDeck", 3) : CribModel("CribDeckPlain", 2), deckSlab, At3(f, 0f, m0, y0 + h), At3(f, 0f, m1, y0 + h), Dir3(f.R), 3f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                GameObject cheek = Block("Cheek", At3(f, sx * (TeamHalfW + 2.4f), fwdA, y0 + h), At3(f, sx * (TeamHalfW + 2.4f), fwdB, y0 + h), 4.8f, h + 2f, Dir3(f.R), _bark);
                for (int k = 0; k < modules; k++)
                {
                    float m0 = Mathf.Lerp(fwdA, fwdB, k / (float)modules), m1 = Mathf.Lerp(fwdA, fwdB, (k + 1) / (float)modules);
                    DressSlab(CribModel("CribCheek", 2), cheek, At3(f, sx * (TeamHalfW + 2.4f), m0, y0 + h), At3(f, sx * (TeamHalfW + 2.4f), m1, y0 + h), Dir3(f.R), 3f);
                }
                LogAlong(_ch, "CheekRail", At3(f, sx * (TeamHalfW + 0.2f), (fwdA + fwdB) * 0.5f, y0 + h + 0.2f), Dir3(f.T), 0.2f, fwdB - fwdA, _bark, false);
            }
        }

        /// <summary>A dip: the deck ends at <paramref name="edge"/>, the floor (terrain) runs <paramref name="floor"/> m, then a climb-out slope up to deck height.</summary>
        private static void Pit(Frame f, float y0, float edge, float floor, float h, bool water)
        {
            Vector3 a = At3(f, 0f, edge + floor, y0 - 0.2f), b = At3(f, 0f, edge + floor + h * 2.3f, y0 + h);
            GameObject climb = Block("ClimbOut", a, b, TeamHalfW * 2f, h + 2f, Dir3(f.R), _mudOpaque);
            DressSlab(CribModel("CribClimb", 2), climb, a, b, Dir3(f.R), 4.4f);
            // readability: a washed-out hole must read as one. Churned dark floor, splintered logs jammed across it, rubble and hazard-yellow lip posts at the broken edge.
            if (!water) Decal("PitFloor", f, -TeamHalfW, TeamHalfW, edge + 0.3f, edge + floor + 0.8f, _mudDecal, 0.12f);
            Vector3 jam = P(f, 0f, edge + floor * 0.5f, 0f);
            // 4 Blender variants (props_logjam.py), picked per pit so the piles differ; the first that exists, else the code-built sticks
            string jamModel = "Own_Prop_LogJam_0" + (1 + (_jamVariant++ % 4));
            if (Prop(_ch, jamModel, jam, 90f + (water ? 20f : -15f), 1.5f) == null && Prop(_ch, "Own_Prop_LogJam_01", jam, 90f + (water ? 20f : -15f), 1.5f) == null)
                for (int k = 0; k < 3; k++)
                    LogAlong(_ch, "JamStick", At3(f, (k - 1) * 2.6f, edge + floor * (0.3f + 0.2f * k), y0 - h * 0.45f), Dir3(f.R + f.T * ((k % 2 == 0 ? 0.35f : -0.3f))), 0.3f, 6.5f, _bark, false);
            // eye-level read from the approach: a hazard-striped band on the deck end and tall posts at the broken edge
            // Own_Prop_HazardBand tiles (1.4 x 1.2 m weathered chevron-painted strips) replace the flat yellow slab; the plain slab stays as the fallback without the model
            bool bandModels = false;
            {
                int tiles = Mathf.RoundToInt(TeamHalfW * 2f / 1.4f); float tw = TeamHalfW * 2f / tiles;
                for (int k = 0; k < tiles; k++)
                {
                    // Own_Prop_PitBand: muted ochre-painted boards between raw grey ones (the glossy yellow/black chevron strip was a road-works marker in a jungle)
                    Quaternion bandRot = Quaternion.LookRotation(At3(f, 0f, 1f, 0f) - At3(f, 0f, 0f, 0f), Vector3.up);
                    GameObject t = PlaceOwn("Own_Prop_PitBand", At3(f, (k - (tiles - 1) * 0.5f) * tw, edge - 0.8f, y0 + h), bandRot) ?? PlaceOwn("Own_Prop_HazardBand", At3(f, (k - (tiles - 1) * 0.5f) * tw, edge - 0.8f, y0 + h), bandRot);
                    if (t == null) break;
                    t.name = "LipBandTile"; t.transform.localScale = new Vector3(tw / 1.4f, 1f, 1f); bandModels = true;
                }
            }
            if (!bandModels) VisualSlab("LipBand", At3(f, 0f, edge - 1.4f, y0 + h + 0.05f), At3(f, 0f, edge - 0.2f, y0 + h + 0.05f), TeamHalfW * 2f, 0.06f, Dir3(f.R), _hazard);
            for (int k = 0; k < 7; k++)
                Boulder(_ch, "LipRubble", P(f, (k - 3) * 1.55f + ((k % 2) * 0.5f), edge + 0.2f + (k % 3) * 0.5f, 0f), k * 47f, 1.3f + 0.25f * (k % 3), k);
            foreach (float sx in new[] { -1f, 1f })
            {
                GameObject lp = Cube(_ch, "LipPost", At3(f, sx * (TeamHalfW - 0.4f), edge - 0.5f, y0 + h + 1.5f), new Vector3(0.3f, 3.0f, 0.3f), _hazard, 0f);
                GameObject pm = PlaceOwn("Own_Prop_PitPost", At3(f, sx * (TeamHalfW - 0.4f), edge - 0.5f, y0 + h), Quaternion.Euler(0f, sx * 17f, 0f)) ?? PlaceOwn("Own_Prop_HazardPost", At3(f, sx * (TeamHalfW - 0.4f), edge - 0.5f, y0 + h), Quaternion.LookRotation(Dir3(f.T), Vector3.up));
                if (pm != null) { pm.name = "LipPostModel"; HideVisual(lp); }   // the box collider stays; the primitive cube is the fallback look
            }
            if (water) Decal("PitWater", f, -TeamHalfW, TeamHalfW, edge + 0.4f, edge + floor + 0.6f, _waterMat, 0.12f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 wa = At3(f, sx * (TeamHalfW + 2.4f), edge, y0 + h), wb = At3(f, sx * (TeamHalfW + 2.4f), edge + floor + h * 2.3f, y0 + h);
                GameObject wall = Block("PitWall", wa, wb, 4.8f, h + 2.5f, Dir3(f.R), _mudOpaque);
                DressSlab(CribModel("CribWall", 3), wall, wa, wb, Dir3(f.R), 7.9f);
            }
        }

        // ---------------------------------------------------------------- 1. timber barricade: a wall of logs across the road; haul logs, build a ramp
        private static void TimberBarricade(float s0, float len)
        {
            Frame f = FrameAt(s0 + 30f);
            float y0 = G(f.P.x, f.P.y) - 0.1f, h = 1.75f;
            float wallW = TeamHalfW * 2f + 9f;
            GameObject collider = Block("Barricade", At3(f, 0f, 0f, y0 + h), At3(f, 0f, 3.2f, y0 + h), wallW, h + 2f, Dir3(f.R), _mudOpaque);
            HideVisual(collider);
            // Own_Prop_LogWall (Tools/blender/props_obstacles.py): 5.05 x 3.2 x 1.75 m modules of stacked, strapped logs; four of them fill the 20.2 m collider exactly
            Quaternion face = Quaternion.LookRotation(Dir3(f.T), Vector3.up);
            const float module = 5.05f;
            int modules = Mathf.CeilToInt(wallW / module);
            for (int m = 0; m < modules; m++)
                if (PlaceOwn("Own_Prop_LogWall", At3(f, (m - (modules - 1) * 0.5f) * module, 1.6f, y0), face * Quaternion.Euler(0f, m % 2 == 0 ? 0f : 180f, 0f)) == null)
                    LogAlong(_ch, "WallLog", At3(f, 0f, -0.25f, y0 + 0.9f), Dir3(f.R), 0.32f, wallW, _bark, false); // fallback without the Blender model
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                    Boulder(_ch, "WallRock", P(f, sx * (TeamHalfW + 5.8f + k * 1.6f), 1.5f + k, 0f), k * 70f, 3.4f, k + (sx > 0 ? 3 : 0));
            // starts beside the supply stacks (s0 + 30 - 34 = 296), so the answer is in view while the wall is still ahead
            BeatHintAt(Wd(FrameAt(s0 - 4f), 0f, 0f, 1f), "", "Log wall ahead: don't ram it. Carry logs from the roadside stack and build a ramp over");
        }

        // ---------------------------------------------------------------- 2. culvert gap: a washed-out ditch; carry planks across and lay a bridge
        private static void CulvertGap(float s0, float len)
        {
            Frame f = FrameAt(s0 + 6f);
            float y0 = G(f.P.x, f.P.y) - 0.1f, h = PitDepth;
            Vector2 far = XZ(f, 0f, 36f);
            _grade = (G(far.x, far.y) - G(f.P.x, f.P.y)) / 36f;   // follow the hill: the whole structure is built parallel to the road grade
            Ramp(f, y0, 0f, 8f, h, true);
            Deck(f, y0, 8f, 11f, h, true);
            Pit(f, y0, 11f, 4f, h, false);
            Deck(f, y0, 11f + 4f + h * 2.3f, 11f + 7f + h * 2.3f, h);
            Ramp(f, y0, 11f + 7f + h * 2.3f, 11f + 15f + h * 2.3f, h, false);
            _grade = 0f;
            BeatHintAt(Wd(f, 0f, 0f, 1f), "", "Washed-out culvert: lay planks across (supporters carry them from the stacks)");
        }

        // ---------------------------------------------------------------- 3. winch hill: slick steep slope; winch or tow to the trees on top, riders pull
        // Profile of the Own_Prop_WinchHill model (Tools/blender/props_obstacles.py): 17 m ramp, 12 m summit, 20 m descent, side cheeks. The hill is bent along the road
        // (curve and grade) so both ends meet it; heights are raised by HillRise and the descent stretched by HillDescStretch to keep the slopes despite the falling road.
        private const float HillRun = 17f, HillRise = 6.5f, HillSummit = 12f, HillDesc = 20f, HillLength = HillRun + HillSummit + HillDesc;
        private const float HillRiseScale = 1.25f, HillDescStretch = 1.6f, HillLaneHalf = 5.6f, HillHalf = 10.4f, HillSkirt = 2f;

        private static float LaneHeight(float u) => u <= HillRun ? HillRise * u / HillRun : u <= HillRun + HillSummit ? HillRise : Mathf.Max(0f, HillRise * (1f - (u - HillRun - HillSummit) / HillDesc));

        private static float CheekHeight(float u) => u <= HillRun ? HillRise * u / HillRun : Mathf.Max(0f, HillRise * (1f - (u - HillRun) / 32f));

        /// <summary>World point of hill coordinates: <paramref name="u"/> m along the profile, <paramref name="lat"/> m right of the road, <paramref name="h"/> m above it (profile units).</summary>
        private static Vector3 HillPoint(float s0, float u, float lat, float h)
        {
            float top = HillRun + HillSummit, s = s0 + (u <= top ? u : top + (u - top) * HillDescStretch);
            Vector2 p = TrackPath.At(s), t = (TrackPath.At(s + 3f) - TrackPath.At(s - 3f)).normalized, q = p + new Vector2(t.y, -t.x) * lat;
            return new Vector3(q.x, G(p.x, p.y) - 0.1f + (h > 0f ? h * HillRiseScale : h), q.y);
        }

        /// <summary>Collision surface between cross-section points <paramref name="from"/> and <paramref name="to"/> (left to right) for u0..u1.</summary>
        private static GameObject HillSurface(string name, float s0, float u0, float u1, int from, int to)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            int steps = Mathf.CeilToInt(u1 - u0), n = to - from + 1;
            for (int k = 0; k <= steps; k++)
            {
                float u = Mathf.Lerp(u0, u1, k / (float)steps), hl = LaneHeight(u), hc = CheekHeight(u);
                var section = new[] { new Vector2(-HillHalf, -HillSkirt), new Vector2(-HillHalf, hc), new Vector2(-HillLaneHalf, hc), new Vector2(-HillLaneHalf, hl),
                    new Vector2(HillLaneHalf, hl), new Vector2(HillLaneHalf, hc), new Vector2(HillHalf, hc), new Vector2(HillHalf, -HillSkirt) };
                for (int i = from; i <= to; i++) verts.Add(HillPoint(s0, u, section[i].x, section[i].y));
            }

            for (int k = 0; k < steps; k++)
                for (int i = 0; i < n - 1; i++)
                {
                    int a = k * n + i, b = a + n;
                    tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(_ch, false);
            g.AddComponent<MeshCollider>().sharedMesh = mesh;
            return g;
        }

        /// <summary>Bends the straight hill model (local x across, z along centred, y = height + skirt) onto the road.</summary>
        private static void BendHill(GameObject hill, float s0)
        {
            Transform root = hill.transform;
            foreach (MeshFilter mf in hill.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = Object.Instantiate(mf.sharedMesh);
                mesh.name = "WinchHillBent";
                Vector3[] v = mesh.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 m = root.InverseTransformPoint(mf.transform.TransformPoint(v[i])); // root is at the origin, unrotated: model space in metres
                    float u = m.z + HillLength * 0.5f;
                    v[i] = mf.transform.InverseTransformPoint(HillPoint(s0, u, m.x, m.y - HillSkirt));
                }

                mesh.vertices = v;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mf.sharedMesh = mesh;
            }
        }

        private static void WinchHill(float s0, float len)
        {
            float s = s0 + 8f;
            GameObject ramp = HillSurface("SlickSlope", s, 0f, HillRun, 3, 4);
            ramp.AddComponent<FragileCargo.Core.SurfaceGripZone>().Config = GripCfg("SurfaceGrip_SlickHill", 0.22f, 0.2f);
            var rest = new List<GameObject> { HillSurface("Summit", s, HillRun, HillLength, 3, 4), HillSurface("CheekLeft", s, 0f, HillLength, 0, 3), HillSurface("CheekRight", s, 0f, HillLength, 4, 7) };

            // Anchors at the far end of the summit: in winch range (32 m) from the foot, and the reel ends with the drive wheels on the grippy summit.
            const float treeU = 29f;
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 tb = HillPoint(s, treeU, sx * 4.8f, LaneHeight(treeU));
                GameObject t = Post(_ch, "AnchorTree", tb, RouteBeats.TreeRadius, RouteBeats.TreeHeight, _bark);
                Capsulify(t.transform, RouteBeats.TreeRadius, RouteBeats.TreeHeight);
                if (!DressAnchorTree(t, tb)) Cube(_ch, "TreeBand", tb + Vector3.up * 1.5f, new Vector3(1.4f, 0.3f, 1.4f), _tarpRed, 0f);
            }

            GameObject hill = PlaceOwn("Own_Prop_WinchHill", Vector3.zero, Quaternion.identity);
            if (hill != null) BendHill(hill, s);
            else
            {
                rest.Add(ramp);
                foreach (GameObject g in rest)
                {
                    g.AddComponent<MeshFilter>().sharedMesh = g.GetComponent<MeshCollider>().sharedMesh;
                    g.AddComponent<MeshRenderer>().sharedMaterial = _mudOpaque;
                }
            }

            BeatHintAt(Wd(FrameAt(s), 0f, -6f, 1f), "", "Slick hill: winch (hold T) or Tow Line to a tree on top; riders on foot lean on the rope");
        }

        // ---------------------------------------------------------------- 4. two-hop ford: two flooded gaps with a stone island; relay planks across both
        private static void TwoHopFord(float s0, float len)
        {
            Frame f = FrameAt(s0 + 6f);
            float y0 = G(f.P.x, f.P.y) - 0.1f, h = PitDepth, c = h * 2.3f;
            Ramp(f, y0, 0f, 8f, h, true);
            Deck(f, y0, 8f, 11f, h, true);
            Pit(f, y0, 11f, 5f, h, true);
            float isl = 11f + 5f + c;
            Deck(f, y0, isl, isl + 6f, h, true);
            Pit(f, y0, isl + 6f, 5f, h, true);
            float far = isl + 6f + 5f + c;
            Deck(f, y0, far, far + 3f, h);
            Ramp(f, y0, far + 3f, far + 11f, h, false);
            for (int k = 0; k < 4; k++) Boulder(_ch, "IslandRock", P(f, (k % 2 == 0 ? -1f : 1f) * (TeamHalfW + 1.4f), isl + 1.5f + k, h), k * 50f, 2.2f, k);
            BeatHintAt(Wd(f, 0f, 0f, 1f), "", "Flooded ford, two gaps: bridge the first, haul planks onto the island, bridge the second");
        }
    }
}
