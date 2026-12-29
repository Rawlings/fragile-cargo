using FragileCargo.Core;
using FragileCargo.Core.Level;
using FragileCargo.FieldBuilding;
using FragileCargo.Game;
using FragileCargo.Game.Art;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>Water/bridges workstream (W): rivers, creeks, bridges (intact + broken with plank anchors), widened harbour river water + banks. Runs after the terrain. See Docs/design/LEVEL_AMAZON.md and Core/Level/AmazonLayout.cs.</summary>
    public static class AmazonWaterBridges
    {
        private const float DeckTop = 0.02f;
        private const float DeckThickness = 0.3f;
        private const float GapHalf = 1.5f;       // broken bridge: 3.0 m missing in the middle
        private const float AnchorInset = 0.3f;   // anchors sit 0.3 m inside each deck end (3.6 m apart)
        private const float WaterAboveBed = 0.7f; // contract with the terrain: valley floor = DeckY - Depth, water surface 0.7 m above it
        private const string BridgeDir = "Assets/_Project/Art/Bridges";
        private const string WaterDir = "Assets/_Project/Art/Water";

        /// <summary>audit3: seat each hazard-sign pole on the real ground (approach ground 11 m back can be 3 m above/below the deck): foot 0.3 m embedded, sign lifted clear of rising ground.</summary>
        private static void SnapWarning(Transform w)
        {
            foreach (Transform pole in new List<Transform>(Children(w)))
            {
                if (pole.name != "Pole") continue;
                Vector3 wp = pole.position;
                float g = AmazonHeight.Height(wp.x, wp.z);
                float signCy = wp.y + 1.8f, lift = Mathf.Max(0f, g + 2.3f - signCy);
                float top = signCy + lift + 0.1f, bottom = g - 0.3f;
                foreach (Transform s in new List<Transform>(Children(w)))
                    if (s != pole && Mathf.Abs(s.localPosition.x - pole.localPosition.x) < 0.4f && s.name.StartsWith("Sign") || s.name.StartsWith("Bang") && Mathf.Abs(s.localPosition.x - pole.localPosition.x) < 0.4f)
                        s.position += Vector3.up * lift;
                pole.position = new Vector3(wp.x, (top + bottom) * 0.5f, wp.z);
                pole.localScale = new Vector3(pole.localScale.x, top - bottom, pole.localScale.z);
            }
        }

        private static IEnumerable<Transform> Children(Transform t) { foreach (Transform c in t) yield return c; }

        /// <summary>The bridge's Blender model (Tools/blender/props_bridges.py -> Own/Bridge/Own_Bridge_C#) in the same local frame as the old code-built mesh; its mesh child becomes the "BridgeArt" node (the clearance audit and the build piece look it up by that name). False when the model is missing.</summary>
        private static bool PlaceOwnBridge(Transform bridge, string tag, Material plank, Material log, Material iron, Material splinter, Material rope)
        {
            GameObject own = VendorProps.Spawn("Own_Bridge_" + tag);
            if (own == null) return false;
            MeshFilter mf = own.GetComponentInChildren<MeshFilter>();
            if (mf == null) { Object.DestroyImmediate(own); return false; }
            var mr = mf.GetComponent<MeshRenderer>();
            Material[] mats = mr.sharedMaterials;
            var nm = mf.sharedMesh;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] != null ? mats[i].name : "";
                if (n == "Plank") mats[i] = plank; else if (n == "Log") mats[i] = log; else if (n == "Iron") mats[i] = iron; else if (n == "Splinter") mats[i] = splinter;
                else if (n == "End") mats[i] = OwnAssets.RoleMaterial("WoodEnd"); else if (n == "Rope") mats[i] = rope;
            }
            mr.sharedMaterials = mats;
            Transform art = mf.transform;
            art.SetParent(bridge, false);
            art.name = "BridgeArt";
            art.localPosition = Vector3.zero; art.localRotation = Quaternion.identity; art.localScale = Vector3.one;
            if (own != art.gameObject) Object.DestroyImmediate(own);   // a one-mesh FBX imports as the root itself
            return true;
        }

        /// <summary>Writes the geometry inputs of each bridge (Logs/blender/bridge_C#.json) so props_bridges.py builds the SAME spans: length, deck width, gap, bed depth, suspension anchor heights.</summary>
        private static void DumpBridgeSpec(string tag, BridgeArt.Spec spec)
        {
            float hl = spec.Length * 0.5f, hw = spec.DeckWidth * 0.5f, cx = hw - 0.12f, az = hl + 5f;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string anchors = "";
            if (spec.GroundY != null && spec.Suspension)
                foreach (int end in new[] { -1, 1 }) foreach (int side in new[] { -1, 1 }) anchors += (anchors.Length > 0 ? "," : "") + (spec.GroundY(side * cx, end * az) + 0.1f).ToString("F3", ci);
            string json = "{\"tag\":\"" + tag + "\",\"length\":" + spec.Length.ToString("F3", ci) + ",\"deckWidth\":" + spec.DeckWidth.ToString("F3", ci) + ",\"deckTop\":" + spec.DeckTop.ToString("F3", ci)
                        + ",\"gapHalf\":" + spec.GapHalf.ToString("F3", ci) + ",\"bedDepth\":" + spec.BedDepth.ToString("F3", ci) + ",\"suspension\":" + (spec.Suspension ? "true" : "false") + ",\"seed\":" + spec.Seed
                        + ",\"railH\":" + RouteClearance.RailHeight.ToString("F3", ci) + ",\"minClear\":" + RouteClearance.MinClearHeight.ToString("F3", ci) + ",\"anchorY\":[" + anchors + "]}";
            System.IO.Directory.CreateDirectory("Logs/blender");
            System.IO.File.WriteAllText("Logs/blender/bridge_" + tag + ".json", json);
        }

        public static void Build(Transform root)
        {
            var group = new GameObject("WaterBridges").transform;
            group.SetParent(root, false);
            EnsureDir(BridgeDir);
            EnsureDir(WaterDir);
            Material plank = WoodMaterial("Bridge_Planks", new Color(1.45f, 1.15f, 0.85f));
            Material log = WoodMaterial("Bridge_Logs", new Color(1.2f, 0.9f, 0.65f));
            Material rock = PropMaterial("River_Rock", "RiverRock_D.jpg", "RiverRock_N.jpg", "Assets/_Project/Art/Terrain/Textures/Rock_D.jpg", "Assets/_Project/Art/Terrain/Textures/Rock_N.jpg", new Color(0.8f, 0.78f, 0.72f), false);
            Material boltIron = PropMaterial("Bridge_Iron", "BridgeIron_D.jpg", "BridgeIron_N.jpg", "Assets/_Project/Art/Camps/Textures/corrugated_iron_diff.jpg", "Assets/_Project/Art/Camps/Textures/corrugated_iron_nor.jpg", new Color(0.32f, 0.27f, 0.24f), false);
            Material reed = PropMaterial("River_Reed", "RiverReed_D.jpg", null, "Assets/_Project/Art/Terrain/Textures/Grass_D.jpg", null, new Color(0.5f, 0.62f, 0.28f), true);
            float plankThickness = AssetDatabase.LoadAssetAtPath<PlankConfig>("Assets/_Project/ScriptableObjects/Cargo/PlankConfig.asset") is PlankConfig pc ? pc.Thickness : 0.15f;
            var anchors = new GameObject("PlankAnchors_Creeks").transform;
            anchors.SetParent(group, false);
            var props = new RiverProps();
            var rng = new System.Random(4711);

            BuildBigRiver(group, props, rng);

            for (int i = 0; i < AmazonLayout.Crossings.Length; i++)
            {
                AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
                var dir = new Vector3(c.Dir.x, 0f, c.Dir.y).normalized;
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
                var centre = new Vector3(c.Center.x, c.DeckY, c.Center.y);
                string tag = "C" + (i + 1);
                bool gorge = i == 0;
                float waterY = AmazonHeight.CrossingWaterY(i);

                BuildStream(group, c, tag, waterY, gorge, AmazonHeight.CrossingFlow(i), props, rng);

                // The bridge: baked mesh (so stills show it), deck + rail colliders, plank anchors when broken.
                float length = Mathf.Max(gorge ? 32f : 20f, AmazonHeight.CrossingLipHalf(i) * 2f + 6f);
                float deckWidth = RouteClearance.DeckWidth;   // one derived width for every bridge: bus + roof box envelope + 1.2 m each side rail to rail
                var spec = new BridgeArt.Spec { Length = length, DeckWidth = deckWidth, DeckTop = DeckTop, GapHalf = c.Broken ? c.GapHalf : 0f, BedDepth = Mathf.Max(2f, c.Depth + 0.5f), Suspension = gorge, Seed = 11 + i * 7, GroundY = (lx, lz) => { Vector3 w = centre + rot * new Vector3(lx, 0f, lz); return AmazonHeight.Height(w.x, w.z) - centre.y; } };
                var bridge = new GameObject(c.Broken ? "Bridge_" + tag + "_Broken" : gorge ? "Bridge_" + tag + "_Gorge" : "Bridge_" + tag);
                bridge.transform.SetParent(group, false);
                bridge.transform.SetPositionAndRotation(centre, rot);
                DumpBridgeSpec(tag, spec);
                if (!PlaceOwnBridge(bridge.transform, tag, plank, log, boltIron, WoodMaterial("Bridge_Splinter", new Color(2.6f, 2.0f, 1.25f)), WoodMaterial("Bridge_Rope", new Color(0.8f, 0.62f, 0.42f))))
                {
                    // Fallback (a fresh clone without Own_Bridge_*): the old code-built deck.
                    Mesh mesh = SaveMesh(BridgeArt.Build(spec), BridgeDir + "/Bridge_" + tag + ".asset");
                    var art = new GameObject("BridgeArt");
                    art.transform.SetParent(bridge.transform, false);
                    art.AddComponent<MeshFilter>().sharedMesh = mesh;
                    art.AddComponent<MeshRenderer>().sharedMaterials = new[] { plank, log, boltIron, WoodMaterial("Bridge_Splinter", new Color(2.6f, 2.0f, 1.25f)) };
                }

                float half = length * 0.5f;
                if (c.Broken)
                {
                    AddGorgeDress(bridge.transform, centre, rot, waterY, tag, props, rng);
                    Material warnRed = PaintMaterial("Warn_Red", "Assets/_Project/Art/Camps/Textures/", "raw_plank_wall", new Color(0.95f, 0.12f, 0.08f), 0.08f, 0f);
                    foreach (float side in new[] { -1f, 1f }) SnapWarning(BridgeArt.BuildWarning(bridge.transform, side, c.GapHalf, deckWidth, DeckTop, log, warnRed, () => VendorProps.Spawn("Own_Prop_Lantern_01")).transform);
                    float len = half - c.GapHalf;
                    AddDeck(bridge.transform, "DeckNear", deckWidth, -(c.GapHalf + half) * 0.5f, len);
                    AddDeck(bridge.transform, "DeckFar", deckWidth, (c.GapHalf + half) * 0.5f, len);
                    // No rail colliders on a broken bridge's stubs (they bounced the bus back when the road met the stub off-axis); a wide gentle apron
                    // funnels the road onto the bridge line instead. The rails stay as art only.
                    AddApron(bridge.transform, -1f, half, deckWidth, plank, log, tag + "n");
                    AddApron(bridge.transform, 1f, half, deckWidth, plank, log, tag + "f");
                    // Rails DO collide on the stubs now (owner: drove through them), but only from 6 m inside the outer end, behind a flared lead-in, with a frictionless material so the bus slides along instead of bouncing.
                    AddStubRails(bridge.transform, deckWidth, half, c.GapHalf);
                    if (c.GapHalf <= 2f) foreach (float s in new[] { -1f, 1f }) // a wide gap has no legacy plank anchors: it is bridged in build mode
                    {
                        var a = new GameObject("PlankAnchor_" + tag);
                        a.transform.SetParent(anchors, false);
                        a.transform.position = centre + dir * (s * (c.GapHalf + AnchorInset)) + Vector3.up * (DeckTop + plankThickness);
                        a.AddComponent<PlankAnchorPoint>().LoadScale = FragileCargo.Core.Level.DesertChallengeKit.SoundPlankScale; // heavier rig than the 20 kN PlankConfig was authored for
                    }
                }
                else
                {
                    AddDeck(bridge.transform, "Deck", deckWidth, 0f, length);
                    AddRails(bridge.transform, deckWidth, 0f, length);
                    // segcheck: the plain deck ended in a vertical lip where the road ribbon sits below the deck top (bus + trailer stalled at the intact creek bridge, arc ~1808-1814): ramp wedges like the broken bridges have.
                    AddApron(bridge.transform, -1f, length * 0.5f, deckWidth, plank, log, tag + "n");
                    AddApron(bridge.transform, 1f, length * 0.5f, deckWidth, plank, log, tag + "f");
                }
            }

            // Bank props baked into two combined meshes (rocks, reeds).
            if (props.RockCount > 0) AddProp(group, "RiverRocks", SaveMesh(props.RockMesh(), WaterDir + "/RiverRocks.asset"), rock, true);
            if (props.ReedCount > 0) AddProp(group, "RiverReeds", SaveMesh(props.ReedMesh(), WaterDir + "/RiverReeds.asset"), reed, false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Visual only: dresses the REAL terrain gorge under the missing span (the old fake shaft was a flat 5.5 x 6 m column that hid the carved valley). Samples the terrain
        /// to find the cliff face on both banks and hangs banana-leaf vines down it, wedges mossy boulder ledges into it, drops rocks with foam rings in the creek.
        /// </summary>
        private static void AddGorgeDress(Transform bridge, Vector3 centre, Quaternion rot, float waterY, string tag, RiverProps props, System.Random rng)
        {
            float waterLocal = waterY - centre.y;
            float H(float lx, float lz) { Vector3 w = centre + rot * new Vector3(lx, 0f, lz); return AmazonHeight.Height(w.x, w.z); }
            float Face(float x, float y, float side) // local z of the cliff face at local height y, scanning in from outside; NaN when the bank is lower than y
            {
                if (H(x, side * 22f) < centre.y + y) return float.NaN;
                for (float a = 22f; a > 0f; a -= 0.1f) if (H(x, side * a) < centre.y + y) return side * a;
                return float.NaN;
            }

            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();   // vines + leaves (leaf material, double-sided)
            var fv = new List<Vector3>(); var fc = new List<Color>(); var ft = new List<int>();                                // foam
            Vector3 World(Vector3 l) => centre + rot * l;

            foreach (float side in new[] { -1f, 1f })
            {
                for (int k = 0; k < 14; k++)
                {
                    float x = Mathf.Lerp(-9f, 9f, (k + (float)rng.NextDouble() * 0.8f) / 14f);
                    float len = 2f + (float)rng.NextDouble() * 6f, phase = (float)rng.NextDouble() * 6.3f, sway = 0.08f + (float)rng.NextDouble() * 0.2f;
                    float yEnd = Mathf.Max(-len, waterLocal + 1.2f);
                    int i0 = v.Count;
                    int rows = 0;
                    float nextLeaf = -0.8f - (float)rng.NextDouble() * 0.6f, leafSide = rng.NextDouble() < 0.5 ? -1f : 1f;
                    for (float y = -0.3f; y > yEnd; y -= 0.4f)
                    {
                        float zf = Face(x, y, side);
                        if (float.IsNaN(zf)) break;
                        float taper = 1f - 0.5f * (-y / Mathf.Max(len, 1f));
                        float xc = x + Mathf.Sin(y * 0.6f + phase) * sway * (-y * 0.15f + 0.2f), z = zf - side * 0.16f, hw = 0.01f * taper + 0.005f;
                        v.Add(new Vector3(xc - hw, y, z)); v.Add(new Vector3(xc + hw, y, z));
                        n.Add(Vector3.back * side); n.Add(Vector3.back * side);
                        uv.Add(new Vector2(0.47f, 0.5f)); uv.Add(new Vector2(0.53f, 0.5f));   // the central vein of the frond texture reads as a thin cord
                        if (rows > 0) { int a2 = i0 + (rows - 1) * 2; t.AddRange(new[] { a2, a2 + 2, a2 + 1, a2 + 1, a2 + 2, a2 + 3 }); }
                        rows++;
                        if (y < nextLeaf)   // a small leaf cluster at intervals, tilted off the cord, tip kept clear of the (sloping) rock
                        {
                            nextLeaf = y - 0.45f - (float)rng.NextDouble() * 0.4f;
                            for (int c = 0; c < 2; c++)
                            {
                                leafSide = -leafSide;
                                float w = 0.2f + (float)rng.NextDouble() * 0.14f, h = 0.45f + (float)rng.NextDouble() * 0.3f, ex = leafSide * (0.18f + (float)rng.NextDouble() * 0.12f);
                                float zt = Face(xc + ex, y - h, side);
                                float zTip = float.IsNaN(zt) ? z : Mathf.Abs(zt) < Mathf.Abs(zf) ? zt : zf;
                                zTip -= side * 0.14f;
                                Vector3 c0 = new Vector3(xc, y, z), tip = new Vector3(xc + ex, y - h, zTip);
                                Vector3 right = new Vector3(w, 0f, 0f);
                                int b = v.Count;
                                Vector3 mid = Vector3.Lerp(c0, tip, 0.45f) + Vector3.back * (side * 0.05f);
                                v.Add(c0); v.Add(mid - right); v.Add(mid + right); v.Add(tip + (tip - c0) * 0.15f); // pointed almond leaf
                                for (int q = 0; q < 4; q++) n.Add((Vector3.back * side + Vector3.up).normalized);
                                uv.Add(new Vector2(0.5f, 1f)); uv.Add(new Vector2(0.15f, 0.55f)); uv.Add(new Vector2(0.85f, 0.55f)); uv.Add(new Vector2(0.5f, 0f));
                                t.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                            }
                        }
                    }
                }

                // mossy boulder ledges wedged into the face (baked into the shared river rock mesh, world space)
                foreach (float ly in new[] { -3.2f, -7.0f, -10.4f })
                {
                    if (ly < waterLocal + 0.6f) continue;
                    for (int k = 0; k < 2; k++)
                    {
                        float x = Mathf.Lerp(-8f, 8f, (k + (float)rng.NextDouble()) / 2f);
                        float zf = Face(x, ly, side);
                        if (float.IsNaN(zf)) continue;
                        props.Rock(World(new Vector3(x, ly - 0.1f, zf + side * 0.35f)), 0.9f + (float)rng.NextDouble() * 1.1f, rng);
                    }
                }
            }

            // creek rocks with foam rings where the water breaks over them
            for (int k = 0; k < 3; k++)
            {
                Vector3 l = new Vector3(Mathf.Lerp(-8f, 8f, (k + 0.15f + (float)rng.NextDouble() * 0.7f) / 3f), waterLocal, ((float)rng.NextDouble() - 0.5f) * 4f);
                float r = 0.8f + (float)rng.NextDouble() * 0.6f;
                props.Rock(World(l) - Vector3.up * 0.1f, r, rng);
                Vector3 wc = World(l) + Vector3.up * 0.06f;
                int b = fv.Count;
                fv.Add(wc); fc.Add(new Color(0.2f, 1f, 1f, 0.85f));
                const int seg = 14;
                for (int ring = 0; ring < 2; ring++)
                    for (int s = 0; s < seg; s++)
                    {
                        float a = s * Mathf.PI * 2f / seg, rr = ring == 0 ? r * 1.35f : r * 2.4f;
                        fv.Add(wc + new Vector3(Mathf.Cos(a) * rr * (1f + 0.25f * Mathf.Sin(a * 3f + k)), 0f, Mathf.Sin(a) * rr * 0.8f)); fc.Add(new Color(0.25f, 1f, 1f, ring == 0 ? 0.8f : 0f));
                    }

                for (int ring = 0; ring < 2; ring++)
                    for (int s = 0; s < seg; s++)
                    {
                        int a0 = b + 1 + ring * seg + s, a1 = b + 1 + ring * seg + (s + 1) % seg;
                        if (ring == 0) { ft.Add(b); ft.Add(a1); ft.Add(a0); }
                        else { int i0 = b + 1 + s, i1 = b + 1 + (s + 1) % seg; ft.Add(i0); ft.Add(i1); ft.Add(a0); ft.Add(i1); ft.Add(a1); ft.Add(a0); }
                    }
            }

            var dress = new GameObject("GorgeDress");
            dress.transform.SetParent(bridge, false);
            if (v.Count > 0 && !(System.Environment.GetEnvironmentVariable("FC_ABL") ?? "").Contains("novines"))
            {
                var m = new Mesh { name = "GorgeVines", indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
                m = SaveMesh(m, BridgeDir + "/GorgeVines_" + tag + ".asset");
                var go = new GameObject("Vines"); go.transform.SetParent(dress.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = LeafMaterial(); r.shadowCastingMode = ShadowCastingMode.Off;
            }

            if (fv.Count > 0)
            {
                var m = new Mesh { name = "GorgeFoam", indexFormat = IndexFormat.UInt32 };
                var fl = new List<Vector3>(fv.Count); foreach (Vector3 w in fv) fl.Add(Quaternion.Inverse(rot) * (w - centre));
                m.SetVertices(fl); m.SetColors(fc); m.SetTriangles(ft, 0);
                var fn = new Vector3[fl.Count]; for (int i = 0; i < fn.Length; i++) fn[i] = Vector3.up; m.SetNormals(fn); m.RecalculateBounds();
                m = SaveMesh(m, BridgeDir + "/GorgeFoam_" + tag + ".asset");
                var go = new GameObject("Foam"); go.transform.SetParent(dress.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = ShoreMaterial(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }

        /// <summary>Painted metal / timber from a camp texture (copied next to the water assets), tinted and with its own smoothness/metallic.</summary>
        private static Material PaintMaterial(string name, string dir, string tex, Color tint, float smooth, float metal)
        {
            Material m = PropMaterial(name, "Paint_" + tex + "_D.jpg", "Paint_" + tex + "_N.jpg", dir + tex + "_diff.jpg", dir + tex + "_nor.jpg", tint, false);
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Alpha-clipped banana-leaf frond (the jungle vegetation texture) for the hanging vines.</summary>
        private static Material LeafMaterial()
        {
            string path = BridgeDir + "/Gorge_Leaf.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Gorge_Leaf" };
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Vegetation/Textures/Tex_BigLeaf2.png"));
                m.SetFloat("_Cull", 0f); m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.SetFloat("_Smoothness", 0.15f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetColor("_BaseColor", new Color(0.9f, 1.5f, 0.55f));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void AddProp(Transform parent, string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            go.isStatic = true;
        }

        private static Mesh SaveMesh(Mesh mesh, string path) => AmazonVegetationMeshes.SaveInPlace(mesh, path);

        private static void AddDeck(Transform bridge, string name, float width, float zCentre, float length)
        {
            var deck = new GameObject(name);
            deck.transform.SetParent(bridge, false);
            deck.transform.localPosition = new Vector3(0f, DeckTop - DeckThickness * 0.5f, zCentre);
            var box = deck.AddComponent<BoxCollider>();
            box.size = new Vector3(width, DeckThickness, length);
        }

        /// <summary>
        /// Timber ramp from the deck end down to the ground (side -1 = near, +1 = far). What you see is what you drive on: the old invisible slab left the
        /// deck looking like it floated, with nothing to show where to drive up. Flares a little so an off-line approach still rolls on.
        /// </summary>
        private static void AddApron(Transform bridge, float side, float half, float deckWidth, Material plank, Material timber, string tag)
        {
            float innerZ = side * (half - 0.2f), outerHalf = deckWidth * 0.5f + 2f, innerHalf = deckWidth * 0.5f;
            float Ground(float x, float z) => AmazonHeight.Height(bridge.TransformPoint(new Vector3(x, 0f, z)).x, bridge.TransformPoint(new Vector3(x, 0f, z)).z) - bridge.position.y;
            float len = 6f, yL = DeckTop, yR = DeckTop; // yL / yR: the two toe corners
            for (float l = 6f; l <= 42f; l += 1f)
            {
                len = l;
                float z = side * (half + l);
                // the built terrain sits up to 0.5 m under the height function here: bury the toe
                float yC = Mathf.Min(DeckTop + 0.3f, Ground(0f, z) - 0.5f); // length comes from the road; the flared corners only lean towards the verge
                yL = Mathf.Clamp(Ground(-outerHalf, z) - 0.5f, yC - 0.4f, yC + 0.2f);
                yR = Mathf.Clamp(Ground(outerHalf, z) - 0.5f, yC - 0.4f, yC + 0.2f);
                if (DeckTop - yC <= l * 0.27f) break; // at most ~15 degrees
            }

            float outerZ = side * (half + len);
            Vector3 il = new Vector3(-innerHalf, DeckTop, innerZ), ir = new Vector3(innerHalf, DeckTop, innerZ);
            Vector3 ol = new Vector3(-outerHalf, yL, outerZ), or = new Vector3(outerHalf, yR, outerZ);

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var planks = new List<int>(); var sides = new List<int>();
            void Quad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { Vector3 t = b; b = d; d = t; }
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                foreach (Vector3 q in new[] { a, b, c, d }) uv.Add(Mathf.Abs(outward.y) > 0.5f ? new Vector2(q.x, q.z) * 0.5f : new Vector2(q.z, q.y) * 0.5f);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            int count = Mathf.CeilToInt(len / 0.45f);
            for (int k = 0; k < count; k++)
            {
                float a = k / (float)count, b = (k + 0.9f) / count, next = (k + 1f) / count;
                Vector3 l0 = Vector3.Lerp(il, ol, a), r0 = Vector3.Lerp(ir, or, a), l1 = Vector3.Lerp(il, ol, b), r1 = Vector3.Lerp(ir, or, b);
                Quad(planks, l0, r0, r1, l1, Vector3.up);
                Vector3 l2 = Vector3.Lerp(il, ol, next), r2 = Vector3.Lerp(ir, or, next), sink = Vector3.down * 0.05f;
                Quad(sides, l1 + sink, r1 + sink, r2 + sink, l2 + sink, Vector3.up); // dark seam between planks
                // side walls down to the ground (never deeper than 3 m: the inner end hangs over the gorge)
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 p = s < 0f ? l0 : r0, q = s < 0f ? l2 : r2;
                    float Foot(Vector3 t) => Mathf.Max(DeckTop - 3f, Mathf.Min(t.y - 0.35f, Ground(t.x, t.z) - 0.6f));
                    Quad(sides, p, q, new Vector3(q.x, Foot(q), q.z), new Vector3(p.x, Foot(p), p.z), new Vector3(s, 0f, 0f));
                }
            }

            var mesh = new Mesh { name = "Apron_" + tag };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(planks, 0);
            mesh.SetTriangles(sides, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject("Apron");
            go.transform.SetParent(bridge, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, BridgeDir + "/Apron_" + tag + ".asset");
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { plank, timber };

            var hull = new Mesh { name = "ApronHull_" + tag };
            Vector3 down = Vector3.down * 0.5f;
            hull.vertices = new[] { il, ir, or, ol, il + down, ir + down, or + down, ol + down };
            hull.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 0, 4, 5, 0, 5, 1, 2, 6, 7, 2, 7, 3, 1, 5, 6, 1, 6, 2, 3, 7, 4, 3, 4, 0 };
            var col = go.AddComponent<MeshCollider>();
            col.convex = true;
            col.sharedMesh = SaveMesh(hull, BridgeDir + "/ApronHull_" + tag + ".asset");
        }

        /// <summary>Simple rail colliders: one thin tall box per side along the deck edge.</summary>
        private static void AddRails(Transform bridge, float width, float zCentre, float length)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                var rail = new GameObject("Rail");
                rail.transform.SetParent(bridge, false);
                rail.transform.localPosition = new Vector3(side * (width * 0.5f - RouteClearance.RailThickness * 0.5f), DeckTop + RouteClearance.RailHeight * 0.5f, zCentre);
                var rbc = rail.AddComponent<BoxCollider>(); rbc.size = new Vector3(RouteClearance.RailThickness, RouteClearance.RailHeight, length); rbc.sharedMaterial = ColliderFill.RailMaterial();
            }
        }

        private static void AddStubRails(Transform bridge, float width, float half, float gapHalf)
        {
            float Lead = Mathf.Min(6f, (half - gapHalf) * 0.35f); const float Flare = 3f;
            var slick = ColliderFill.RailMaterial();
            foreach (float zs in new[] { -1f, 1f })
            foreach (float side in new[] { -1f, 1f })
            {
                float innerEnd = zs * gapHalf, outerStart = zs * (half - Lead);
                float len = Mathf.Abs(outerStart - innerEnd);
                if (len < 1f) continue;
                float x = side * (width * 0.5f - RouteClearance.RailThickness * 0.5f), y = DeckTop + RouteClearance.RailHeight * 0.5f;
                var rail = new GameObject("StubRail");
                rail.transform.SetParent(bridge, false);
                rail.transform.localPosition = new Vector3(x, y, (innerEnd + outerStart) * 0.5f);
                var bc = rail.AddComponent<BoxCollider>(); bc.size = new Vector3(RouteClearance.RailThickness, RouteClearance.RailHeight, len); bc.sharedMaterial = slick;
                var fl = new GameObject("StubRailFlare");
                fl.transform.SetParent(bridge, false);
                fl.transform.localPosition = new Vector3(x + side * Flare * 0.17f, y, outerStart + zs * Flare * 0.5f);
                fl.transform.localRotation = Quaternion.Euler(0f, -zs * side * 20f, 0f);
                var fc = fl.AddComponent<BoxCollider>(); fc.size = new Vector3(RouteClearance.RailThickness, RouteClearance.RailHeight, Flare); fc.sharedMaterial = slick;
            }
        }

        private const float StreamHalfReach = 150f, StreamStep = 3f, ScanHalf = 36f, ScanStep = 0.5f;

        /// <summary>
        /// Flowing creek water baked as a ribbon that follows the carved valley: for every row across the valley the water spans where the terrain is below
        /// <paramref name="waterY"/> (so it fits whatever the terrain workstream carved), with a foamy lip and a fade at both banks. No collider.
        /// </summary>
        private static void BuildStream(Transform group, AmazonLayout.CreekCrossing c, string tag, float waterY, bool narrow, Vector2 flowDir, RiverProps props, System.Random rng)
        {
            Vector2 dir = c.Dir.normalized, axis = new Vector2(-dir.y, dir.x);
            int rows = Mathf.RoundToInt(StreamHalfReach * 2f / StreamStep) + 1;
            var left = new float[rows]; var right = new float[rows]; var valid = new bool[rows];
            int samples = Mathf.RoundToInt(ScanHalf * 2f / ScanStep) + 1;
            var hs = new float[samples];
            float flowSign = 1f;
            for (int r = 0; r < rows; r++)
            {
                float t = -StreamHalfReach + r * StreamStep;
                Vector2 p = c.Center + axis * t;
                int lo = 0; float min = float.MaxValue;
                for (int k = 0; k < samples; k++)
                {
                    Vector2 q = p + dir * (-ScanHalf + k * ScanStep);
                    hs[k] = AmazonHeight.Height(q.x, q.y);
                    if (hs[k] < min) { min = hs[k]; lo = k; }
                }

                if (min >= waterY) continue;
                int a = lo, b = lo;
                while (a > 0 && hs[a - 1] < waterY) a--;
                while (b < samples - 1 && hs[b + 1] < waterY) b++;
                left[r] = -ScanHalf + Edge(hs, a, a - 1, waterY) * ScanStep;
                right[r] = -ScanHalf + Edge(hs, b, b + 1, waterY) * ScanStep;
                valid[r] = right[r] - left[r] > 0.8f && right[r] - left[r] < 45f; // a wider 'stream' = the terrain is not carved here
            }

            flowSign = 1f;

            var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
            const int nc = 7;
            int prevBase = -1;
            var bankRocks = new List<(Vector3 pos, float size, bool wet)>();   // varied Own_Env_Rock_* models instead of identical baked ellipsoids
            for (int r = 0; r < rows; r++)
            {
                if (!valid[r]) { prevBase = -1; continue; }
                float t = -StreamHalfReach + r * StreamStep;
                Vector2 p = c.Center + axis * t;
                float l = left[r], rr = right[r], w = rr - l, inner = Mathf.Min(1.2f, w * 0.3f), ext = 0.9f;
                float[] lat = { l - ext, l, l + inner, (l + rr) * 0.5f, rr - inner, rr, rr + ext };
                // water thins out to nothing where the valley runs dry at the ends of the reach
                float endFade = Mathf.Clamp01(Mathf.Min(RowsToEnd(valid, r, 1), RowsToEnd(valid, r, -1)) / 3f);
                float[] alpha = { 0f, 0.85f * endFade, endFade, endFade, endFade, 0.85f * endFade, 0f };
                float[] foam = { 0.6f, 0.9f, 0.15f, 0f, 0.15f, 0.9f, 0.6f };
                int bs = verts.Count;
                for (int k = 0; k < nc; k++)
                {
                    Vector2 q = p + dir * lat[k];
                    verts.Add(new Vector3(q.x, waterY, q.y));
                    cols.Add(new Color(1f - foam[k] * 0.8f, 1f, 1f, alpha[k]));
                }

                if (prevBase >= 0)
                {
                    for (int k = 0; k < nc - 1; k++)
                    {
                        int a0 = prevBase + k, a1 = a0 + 1, b0 = bs + k, b1 = b0 + 1;
                        tris.Add(a0); tris.Add(b0); tris.Add(a1);
                        tris.Add(a1); tris.Add(b0); tris.Add(b1);
                    }
                }

                prevBase = bs;
                // bank dressing
                if (r % 2 == 0)
                {
                    foreach (int sd in new[] { 0, 1 })
                    {
                        float lt = sd == 0 ? l : rr;
                        float off = (sd == 0 ? 1f : -1f) * (0.2f + (float)rng.NextDouble() * 1.2f);
                        Vector2 q = p + dir * (lt + off);
                        float y = AmazonHeight.Height(q.x, q.y);
                        if (rng.NextDouble() < 0.5) props.Reeds(new Vector3(q.x, y, q.y), 0.9f, 2.2f, rng);
                        else bankRocks.Add((new Vector3(q.x, y, q.y), 0.7f + (float)rng.NextDouble() * 1.5f, rng.NextDouble() < 0.35));
                    }
                }
            }

            SpawnHarbourRocks(group, bankRocks, rng);
            if (verts.Count == 0) { Debug.LogWarning("[WaterBridges] no stream row below water level " + waterY + " at " + tag + " (terrain not carved yet?)"); return; }
            var mesh = new Mesh { name = "Stream_" + tag, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, WaterDir + "/Stream_" + tag + ".asset");
            var go = new GameObject("Creek_" + tag);
            go.transform.SetParent(group, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = CreekMaterial("Creek_" + tag, flowDir.normalized * (narrow ? 1.6f : 0.9f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>Fractional sample index (in steps from sample 0) where the terrain crosses <paramref name="level"/> between a sample below it and its neighbour.</summary>
        private static float Edge(float[] hs, int inside, int outside, float level)
        {
            if (outside < 0 || outside >= hs.Length) return inside;
            float u = Mathf.InverseLerp(hs[inside], hs[outside], level);
            return Mathf.Lerp(inside, outside, Mathf.Clamp01(u));
        }

        private static int RowsToEnd(bool[] valid, int r, int step)
        {
            int n = 1;
            for (int i = r + step; i >= 0 && i < valid.Length && valid[i]; i += step) n++;
            return n;
        }

        /// <summary>Our own Blender rocks along the quay waterline: varied model, size, squash, yaw, and a grey / warm / mossy tint; some half sunk in the shallows. Visual only.</summary>
        private static void SpawnHarbourRocks(Transform group, List<(Vector3 pos, float size, bool wet)> rocks, System.Random rng)
        {
            var root = new GameObject("HarbourRocks").transform;
            root.SetParent(group, false);
            Color[] tints = { new Color(0.62f, 0.6f, 0.55f), new Color(0.72f, 0.62f, 0.5f), new Color(0.5f, 0.56f, 0.42f), new Color(0.45f, 0.45f, 0.45f), new Color(0.58f, 0.64f, 0.46f) };
            int n = 0;
            foreach (var r in rocks)
            {
                n++;   // consecutive rocks never share a model or tint: cycle, then jitter
                int pick = (n * 3 + rng.Next(3)) % 7;
                GameObject g = VendorProps.Spawn("Own_Env_RiverRock_0" + (1 + pick % 6)) ?? VendorProps.Spawn("Own_Env_Rock_0" + (1 + pick));   // RIVERROCKS: eroded one-surface Blender boulders (no per-face moss patches)
                if (g == null) continue;
                foreach (Collider c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                g.transform.SetParent(root, false);
                g.transform.rotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 14f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 14f);
                Bounds b = VendorProps.RendererBounds(g);
                float k = r.size / Mathf.Max(0.2f, Mathf.Max(b.size.x, b.size.z));
                float vs = 0.7f + (float)rng.NextDouble() * 0.7f;   // size variety on top of the listed size
                g.transform.localScale = new Vector3(k * vs * (0.8f + (float)rng.NextDouble() * 0.5f), k * vs * (0.55f + (float)rng.NextDouble() * 0.7f), k * vs * (0.8f + (float)rng.NextDouble() * 0.5f));
                b = VendorProps.RendererBounds(g);
                float sink = r.wet ? b.size.y * 0.45f : b.size.y * 0.25f;
                g.transform.position = r.pos + Vector3.up * (-sink - (b.min.y - g.transform.position.y));
                // never perched over a sloping bank: bury the lowest point under the lowest ground of the footprint (at most 0.6 m further down)
                Bounds f = VendorProps.RendererBounds(g);
                float ground = AmazonHeight.Height(f.center.x, f.center.z);
                foreach (float cx in new[] { f.min.x, f.max.x })
                    foreach (float cz in new[] { f.min.z, f.max.z }) ground = Mathf.Min(ground, AmazonHeight.Height(cx, cz));
                g.transform.position += Vector3.down * Mathf.Clamp(f.min.y - ground + 0.05f, 0f, 0.6f);
                var mpb = new MaterialPropertyBlock();
                Color t = tints[(n + rng.Next(2)) % tints.Length] * (0.85f + (float)rng.NextDouble() * 0.3f);
                mpb.SetColor("_BaseColor", t);
                foreach (Renderer rd in g.GetComponentsInChildren<Renderer>()) rd.SetPropertyBlock(mpb);
            }
        }

        /// <summary>
        /// The river across the map in z [FarDockZ, HarborDockZ]: one WaterReflection band from MinX to MaxX (so one mirror camera serves the whole river),
        /// murky brown-green, plus a baked soft shoreline along both banks where the terrain really meets the water (foam lip + a shallow fade, not along the quay).
        /// </summary>
        private static void BuildBigRiver(Transform group, RiverProps props, System.Random rng)
        {
            GameObject old = GameObject.Find("Water");
            float level = AmazonLayout.WaterY;
            if (old != null)
            {
                level = old.transform.position.y + old.transform.localScale.y * 0.5f;
                Object.DestroyImmediate(old);
            }

            Material baseMat = Phase0Mat("River_Bed", new Color(0.12f, 0.13f, 0.07f));
            AmazonHeight.RiverExtent(out float zLo, out float zHi);
            float zc = (zLo + zHi) * 0.5f, depth = zHi - zLo;   // one big water cube; the meandering terrain hides it outside the river
            float width = AmazonLayout.MaxX - AmazonLayout.MinX;
            var river = GameObject.CreatePrimitive(PrimitiveType.Cube);
            river.name = "Water";
            Object.DestroyImmediate(river.GetComponent<Collider>());
            river.transform.SetParent(group, false);
            river.transform.position = new Vector3((AmazonLayout.MinX + AmazonLayout.MaxX) * 0.5f, level - 0.5f, zc);
            river.transform.localScale = new Vector3(width, 1f, depth);
            river.GetComponent<Renderer>().sharedMaterial = baseMat;
            river.AddComponent<WaterReflection>();

            // Shoreline: every 4 m along x, find where the terrain crosses the water level on each bank.
            var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
            var mv = new List<Vector3>(); var mc = new List<Color>(); var mt = new List<int>();   // wet-mud / sand skirt along the waterline
            float y = level + 0.03f;
            int[] prev = { -1, -1 }, mprev = { -1, -1 };
            var harbourRocks = new List<(Vector3 pos, float size, bool wet)>();
            for (float x = AmazonLayout.MinX; x <= AmazonLayout.MaxX; x += 3f)
            {
                bool harbour = Mathf.Abs(x) < 36f;   // the quay: no foam, no reeds, but the mud skirt still breaks the straight bank
                for (int bank = 0; bank < 2; bank++)
                {
                    float sgn = bank == 0 ? 1f : -1f; // +z = north bank (toward the harbour road), -z = south bank
                    float zcx = AmazonHeight.RiverCenterAt(x), zEdge = float.NaN;
                    for (float d = 0f; d <= 56f; d += 0.5f)
                    {
                        float z = zcx + sgn * d;
                        if (AmazonHeight.Height(x, z) >= level) { float zPrev = zcx + sgn * (d - 0.5f); float h0 = AmazonHeight.Height(x, zPrev); zEdge = Mathf.Lerp(zPrev, z, Mathf.InverseLerp(h0, AmazonHeight.Height(x, z), level)); break; }
                    }

                    if (float.IsNaN(zEdge) || Mathf.Abs(zEdge - zcx) < 3f) { prev[bank] = mprev[bank] = -1; continue; }
                    int bs = verts.Count;
                    float fw = 0.55f + 1.3f * AmazonHeight.ValueNoise(x * 0.04f, bank * 9.7f, 71);   // foam width varies along the bank
                    float fa = Mathf.Clamp01(0.35f + 1.2f * AmazonHeight.ValueNoise(x * 0.07f, 4f + bank * 5.3f, 73)); // and so does its density (patches / gaps)
                    if (harbour) fa = 0f;
                    fa *= Mathf.SmoothStep(0.45f, 0.8f, AmazonHeight.ValueNoise(x * 0.05f, 40f + bank * 3.1f, 91)) * 0.8f;   // soft irregular patches only, never a continuous strip
                    zEdge += sgn * -0.5f * (AmazonHeight.ValueNoise(x * 0.31f, 17f + bank, 95) - 0.5f);   // frays the foam edge sideways
                    float[] dz = { 0.8f, 0f, -1.6f * fw, -3.8f * fw };       // from land (hidden) to water
                    float[] a = { 0f, 0.8f * fa, 0.5f * fa, 0f };
                    float[] f = { 0.6f, 0.9f, 0.2f, 0f };
                    for (int k = 0; k < 4; k++)
                    {
                        verts.Add(new Vector3(x, y, zEdge + sgn * dz[k]));
                        cols.Add(new Color(1f - f[k] * 0.8f, 1f, 1f, a[k]));
                    }

                    if (prev[bank] >= 0)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            int a0 = prev[bank] + k, a1 = a0 + 1, b0 = bs + k, b1 = b0 + 1;
                            if (bank == 0) { tris.Add(a0); tris.Add(a1); tris.Add(b0); tris.Add(a1); tris.Add(b1); tris.Add(b0); }
                            else { tris.Add(a0); tris.Add(b0); tris.Add(a1); tris.Add(a1); tris.Add(b0); tris.Add(b1); }
                        }
                    }

                    if (Mathf.Abs(x + 2f) > 8.6f && Mathf.Abs(x - 150f) > 20f)
                    {
                        // sand / mud skirt: starts under the water, climbs the bank 0.5-3 m with a ragged land edge (noise on width), darker and wetter at the water
                        float mw = 0.5f + 2.6f * AmazonHeight.ValueNoise(x * 0.13f, 60f + bank * 7f, 97) * AmazonHeight.ValueNoise(x * 0.5f, 5f + bank, 98) * 1.6f;
                        if (harbour)
                        {   // the quay contour is dead straight: wobble the skirt both ways and let it vary a lot in width (lobes of mud, bare stretches)
                            zEdge += sgn * ((AmazonHeight.ValueNoise(x * 0.11f, 33f + bank, 101) - 0.45f) * 3.2f + (AmazonHeight.ValueNoise(x * 0.6f, 12f + bank, 102) - 0.5f) * 1.1f);
                            mw = 0.4f + 4.2f * Mathf.SmoothStep(0.25f, 0.85f, AmazonHeight.ValueNoise(x * 0.09f, 71f + bank * 5f, 103)) + 1.2f * AmazonHeight.ValueNoise(x * 0.45f, 9f + bank, 104);
                        }
                        float sand = AmazonHeight.ValueNoise(x * 0.03f, 80f + bank * 2f, 99);
                        float[] md = { -0.8f, 0f, 0.45f * mw, mw };
                        int mbs = mv.Count;
                        for (int k = 0; k < 4; k++)
                        {
                            float zz = zEdge + sgn * md[k];
                            float hh = AmazonHeight.Height(x, zz);
                            if (harbour && k < 2)
                            {   // a ragged shelf of mud at water level pushing out over the straight quay lip (water thins to nothing over it): no dead-straight waterline
                                float lobe = Mathf.SmoothStep(0.2f, 0.8f, AmazonHeight.ValueNoise(x * 0.35f, 27f + bank * 4f, 105)) * (0.6f + AmazonHeight.ValueNoise(x * 0.07f, 3f + bank, 106));
                                zz = zEdge + sgn * (k == 0 ? -0.3f - 1.1f * lobe : -0.1f - 0.3f * lobe);   // RIVERFIX: was 2.4 m: a flat slab running out into the water
                                hh = level + (k == 0 ? 0.015f : 0.04f);
                            }
                            Color wet = Color.Lerp(new Color(0.16f, 0.11f, 0.06f), new Color(0.27f, 0.2f, 0.11f), sand);
                            Color dry = Color.Lerp(new Color(0.24f, 0.18f, 0.1f), new Color(0.33f, 0.27f, 0.17f), sand);
                            mv.Add(new Vector3(x, harbour && k < 2 ? hh : hh + (k == 3 ? -0.12f : 0.025f), zz));
                            { Color mcol = k == 0 ? wet : Color.Lerp(wet, dry, k / 3f); mcol.a = k == 0 ? 0f : k == 1 ? 0.8f : k == 2 ? 1f : 0.3f; mc.Add(mcol); }   // k = 0 is the water-side rim: transparent
                        }

                        if (mprev[bank] >= 0)
                            for (int k = 0; k < 3; k++)
                            {
                                int a0 = mprev[bank] + k, a1 = a0 + 1, b0 = mbs + k, b1 = b0 + 1;
                                if (bank == 0) { mt.Add(a0); mt.Add(a1); mt.Add(b0); mt.Add(a1); mt.Add(b1); mt.Add(b0); }
                                else { mt.Add(a0); mt.Add(b0); mt.Add(a1); mt.Add(a1); mt.Add(b0); mt.Add(b1); }
                            }

                        mprev[bank] = mbs;
                    }
                    else mprev[bank] = -1;

                    prev[bank] = bs;
                    if (harbour && Mathf.Abs(x + 2f) > 9.5f && Mathf.Abs(x - FragileCargo.Core.Level.RiverRide.LandX) > FragileCargo.Core.Level.RiverRide.PierHalfWidth + 2f && AmazonHeight.ValueNoise(x * 0.08f, 8f + bank * 3.9f, 109) > 0.4f)   // quay: a few reed clumps, rocks and half-sunk logs-stones along the waterline (not at the dock)
                    {
                        for (int q = 0; q < 2; q++)
                        {
                            float zl = zEdge + sgn * (0.1f + (float)rng.NextDouble() * 2.2f);
                            float hz = AmazonHeight.Height(x + (float)(rng.NextDouble() - 0.5) * 2f, zl);
                            float rr = (float)rng.NextDouble();
                            if (rr < 0.6f) props.Reeds(new Vector3(x, hz, zl), 1.0f, 2.0f, rng);
                            else harbourRocks.Add((new Vector3(x, hz, zl), 0.5f + (float)rng.NextDouble() * 1.4f, false));
                        }

                        if (rng.NextDouble() < 0.45)   // half-submerged boulder out in the shallows
                        {
                            float zw = zEdge - sgn * (1.2f + (float)rng.NextDouble() * 3.5f);
                            harbourRocks.Add((new Vector3(x + (float)(rng.NextDouble() - 0.5) * 2f, level, zw), 0.7f + (float)rng.NextDouble() * 1.3f, true));
                        }
                    }

                    if (!harbour && Mathf.Abs(x) < 900f && Mathf.Abs(x - FragileCargo.Core.Level.RiverRide.LandX) > FragileCargo.Core.Level.RiverRide.PierHalfWidth + 2f && AmazonHeight.ValueNoise(x * 0.05f, 8f + bank * 3.9f, 79) > 0.38f)   // reeds grow in clumps, with bare gaps
                    {
                        float zl = zEdge + sgn * (0.3f + (float)rng.NextDouble() * 1.5f);
                        float hz = AmazonHeight.Height(x, zl);
                        float rr = (float)rng.NextDouble();
                        if (rr < 0.75f) props.Reeds(new Vector3(x, hz, zl), 1.1f, 2.2f, rng);
                        else harbourRocks.Add((new Vector3(x, hz, zl), 0.5f + (float)rng.NextDouble() * 1.6f, rng.NextDouble() < 0.3));
                    }
                }
            }

            SpawnHarbourRocks(group, harbourRocks, rng);
            if (mv.Count > 0)
            {
                var mm = new Mesh { name = "RiverMud", indexFormat = IndexFormat.UInt32 };
                mm.SetVertices(mv); mm.SetColors(mc); mm.SetTriangles(mt, 0);
                mm.RecalculateNormals(); mm.RecalculateBounds();
                mm = SaveMesh(mm, WaterDir + "/RiverMud.asset");
                var mgo = new GameObject("RiverMud");
                mgo.transform.SetParent(group, false);
                mgo.AddComponent<MeshFilter>().sharedMesh = mm;
                var mmr = mgo.AddComponent<MeshRenderer>();
                mmr.sharedMaterial = MudMaterial();
                mmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            if (verts.Count > 0)
            {
                var mesh = new Mesh { name = "RiverShore", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
                var nrm = new Vector3[verts.Count];
                for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up;
                mesh.SetNormals(nrm);
                mesh.RecalculateBounds();
                mesh = SaveMesh(mesh, WaterDir + "/RiverShore.asset");
                var go = new GameObject("RiverShore");
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ShoreMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static Material Phase0Mat(string name, Color c) => SceneKit.Mat(name, c);

        private static Material WaterMat(string name, Vector2 flow, bool foamOnly)
        {
            string path = WaterDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("FragileCargo/Water")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetFloat("_Mirror", 0f);
            m.SetFloat("_VertexColor", 1f);
            m.SetFloat("_FoamOnly", foamOnly ? 1f : 0f);
            m.SetVector("_Flow", new Vector4(flow.x, flow.y, 0f, 0f));
            m.SetColor("_Deep", new Color(0.07f, 0.08f, 0.03f));
            m.SetColor("_Shallow", new Color(0.22f, 0.20f, 0.07f));
            m.SetColor("_Silt", new Color(0.30f, 0.23f, 0.09f));
            m.SetFloat("_Opacity", 0.9f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreekMaterial(string name, Vector2 flow) => WaterMat(name, flow, false);
        /// <summary>Vertex-coloured matt mud (the Particles/Unlit-free route: URP Lit with a white base would ignore colours, so use the vertex-colour unlit shader of the project if present).</summary>
        private static Material MudMaterial()
        {
            string path = WaterDir + "/River_Mud.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("FragileCargo/Mud");
                m = new Material(sh) { name = "River_Mud" };
                AssetDatabase.CreateAsset(m, path);
            }

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material ShoreMaterial() => WaterMat("River_Shore", new Vector2(0.5f, 0f), true);

        /// <summary>Lit prop material from a real photo texture copied next to the water assets (so the files this workstream uses live in one folder).</summary>
        private static Material PropMaterial(string name, string diffuseName, string normalName, string sourceDiffuse, string sourceNormal, Color tint, bool doubleSided)
        {
            string path = WaterDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                string dPath = WaterDir + "/" + diffuseName;
                if (!System.IO.File.Exists(dPath) && System.IO.File.Exists(sourceDiffuse)) AssetDatabase.CopyAsset(sourceDiffuse, dPath);
                Texture2D d = AssetDatabase.LoadAssetAtPath<Texture2D>(dPath);
                Texture2D n = null;
                if (normalName != null)
                {
                    string nPath = WaterDir + "/" + normalName;
                    if (!System.IO.File.Exists(nPath) && System.IO.File.Exists(sourceNormal)) AssetDatabase.CopyAsset(sourceNormal, nPath);
                    n = ImportTexture(nPath, true);
                }

                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                if (d != null) m.SetTexture("_BaseMap", d);
                if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Smoothness", 0.08f);
                if (doubleSided) m.SetFloat("_Cull", 0f);
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material WoodMaterial(string name, Color tint)
        {
            EnsureDir(BridgeDir);
            string path = BridgeDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) { m.SetColor("_BaseColor", tint); m.SetFloat("_BumpScale", 1.7f); m.SetFloat("_Smoothness", 0.22f); EditorUtility.SetDirty(m); return m; }
            Texture2D diffuse = ImportTexture(BridgeDir + "/BridgeWood_Diffuse.jpg", false);
            Texture2D normal = ImportTexture(BridgeDir + "/BridgeWood_Normal.jpg", true);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", tint);
            if (diffuse != null) m.SetTexture("_BaseMap", diffuse);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_BumpScale", 1f);
            }

            m.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Texture2D ImportTexture(string path, bool normalMap)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null) AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                bool want = normalMap;
                if ((importer.textureType == TextureImporterType.NormalMap) != want)
                {
                    importer.textureType = want ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureDir(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
            }
        }

        /// <summary>Direction of travel (x,z) of the Track polyline at the point nearest <paramref name="p"/>.</summary>
        public static Vector2 TrackDirection(Vector2 p)
        {
            Vector2[] t = AmazonLayout.Track;
            float best = float.MaxValue;
            Vector2 dir = Vector2.down;
            for (int i = 0; i + 1 < t.Length; i++)
            {
                Vector2 a = t[i], b = t[i + 1], ab = b - a;
                float u = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                float d = (a + ab * u - p).sqrMagnitude;
                if (d < best) { best = d; dir = ab.normalized; }
            }

            return dir;
        }
    }
}
