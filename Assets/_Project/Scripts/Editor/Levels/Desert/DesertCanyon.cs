using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// The red-rock canyon (lane CANYON, 2026-12-15): the Blender kit (Own_Canyon_*: strata cliff modules, natural arches over the road, hoodoos, fallen boulders, slot buttresses) set along the
    /// terrain walls of Control 14..19, sun shafts and dust motes, and three team challenges, each with a job for every rider and a funny failure:
    ///  1. CHASM JUMP  a pit across the road (<see cref="CanyonSetPieces"/> terrain cut), 3.4 m between two kicker lips: the driver jumps it, or riders carry planks from the stack and bridge it
    ///     (PlankAnchorPoint pair). Miss it and the rig drops into a soft sand pit that has a return ramp, so a fall is a detour, never a lock.
    ///  2. ROCKFALL SQUEEZE  a narrow neck jammed with loose boulders (host-spawned heavy props); a side slot canyon climbs to a bench holding three more boulders: riders shove them down the chute to
    ///     break the plug (or the driver rams through and pays in crate damage).
    ///  3. CLIFF-EDGE SWITCHBACK + CRUMBLING LEDGE  a bend with the ground dropping away on its outside (a boulder curb you can smash), then a 7.2 m ledge break with a central pier: two plank spans on
    ///     weak anchors (LoadScale 0.7): carry two planks, lay them, and cross without lingering.
    /// Everything static is solid; the only networked things are the existing NetworkedProp boulders (PropSpawner) and NetworkedPlanks (PlankPlacer). Call before DesertPyramidBeats.
    /// </summary>
    internal static partial class DesertCanyon
    {
        public static readonly List<Transform> LooseBoulderPoints = new List<Transform>();
        private const string Dir = "Assets/_Project/Art/Desert";
        private static Transform _root;
        private static System.Random _rng;
        private static int _n;
        private static readonly Dictionary<string, Vector3> Size = new Dictionary<string, Vector3>   // Unity extents (x width, y height, z depth) from the Blender manifest
        {
            { "Own_Canyon_Cliff_A", new Vector3(19.4f, 20.6f, 14.9f) }, { "Own_Canyon_Cliff_B", new Vector3(15.4f, 13.6f, 12f) }, { "Own_Canyon_Cliff_C", new Vector3(23.5f, 21f, 14.7f) },
        };

        private static float G(Vector2 p) => DesertPlace.Ground(p.x, p.y);
        private static Vector2 W(CanyonSetPieces.Frame f, float s, float l) => f.P + f.D * s + f.R * l;
        private static float YawOf(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        private static float RoadY(float arc) => CanyonSetPieces.YAt(arc);
        private static float ArcOfControl(int c) { DesertLayout.NearestTrack(new Vector2(DesertLayout.Control[c].x, DesertLayout.Control[c].z), 80f, out _, out int k); return DesertLayout.TrackArc[Mathf.Max(k, 0)]; }
        private static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        private static float FloorHalf(float arc) => Mathf.Lerp(DesertHeight.CanyonFloorHalf, CanyonSetPieces.SqueezeFloorHalf, CanyonSetPieces.Squeeze(arc));

        private static bool NearSlot(float arc, int side, float margin)
        {
            for (int i = 0; i < CanyonSetPieces.SlotArc.Length; i++) if (CanyonSetPieces.SlotSide[i] == side && Mathf.Abs(arc - CanyonSetPieces.SlotArc[i]) < margin) return true;
            return false;
        }

        private static GameObject Put(string model, Vector3 pos, float yaw, float scale, bool collider = true)
        {
            GameObject go = DesertPlace.Spawn(model, _root);
            if (go == null) return null;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); go.transform.localScale = Vector3.one * scale;
            if (collider) foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            _n++;
            return go;
        }

        private static GameObject Box(string name, Vector3 centre, Quaternion rot, Vector3 size, string role)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name; g.transform.SetParent(_root, false);
            g.transform.SetPositionAndRotation(centre, rot); g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = DesertPlace.RoleMat(role);
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            _n++;
            return g;
        }

        /// <summary>A solid block with world-scale box-projected UVs (3.5 m per texture tile), so the sandstone grain reads at its true size on big faces.</summary>
        private static GameObject TexBox(string name, Vector3 centre, Quaternion rot, Vector3 size, string role)
        {
            var g = new GameObject(name); g.transform.SetParent(_root, false); g.transform.SetPositionAndRotation(centre, rot);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 h = size * 0.5f;
            void Face(Vector3 o, Vector3 u, Vector3 w, float us, float ws)   // quad at o with edge vectors u, w (full length)
            {
                int k = v.Count;
                v.Add(o); v.Add(o + u); v.Add(o + u + w); v.Add(o + w);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(us / 3.5f, 0f)); uv.Add(new Vector2(us / 3.5f, ws / 3.5f)); uv.Add(new Vector2(0f, ws / 3.5f));
                t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);
            }

            Face(new Vector3(-h.x, -h.y, h.z), new Vector3(size.x, 0, 0), new Vector3(0, size.y, 0), size.x, size.y);        // +z
            Face(new Vector3(h.x, -h.y, -h.z), new Vector3(-size.x, 0, 0), new Vector3(0, size.y, 0), size.x, size.y);      // -z
            Face(new Vector3(h.x, -h.y, h.z), new Vector3(0, 0, -size.z), new Vector3(0, size.y, 0), size.z, size.y);       // +x
            Face(new Vector3(-h.x, -h.y, -h.z), new Vector3(0, 0, size.z), new Vector3(0, size.y, 0), size.z, size.y);      // -x
            Face(new Vector3(-h.x, h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, size.z), size.x, size.z);       // +y
            var m = new Mesh { name = name + "Mesh" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = DesertPlace.RoleMat(role);
            g.AddComponent<BoxCollider>().size = size;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            _n++;
            return g;
        }

        /// <summary>Invisible gameplay collider: the exact box the old primitive lip / pier used (every gameplay dimension is unchanged), the layered rock solid draws over it.</summary>
        private static void ColliderBox(string name, Vector3 centre, Quaternion rot, Vector3 size)
        {
            var g = new GameObject(name); g.transform.SetParent(_root, false); g.transform.SetPositionAndRotation(centre, rot);
            g.AddComponent<BoxCollider>().size = size;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            _n++;
        }

        private static float MaxGround(Vector2 c, Vector2 d, float half)
        {
            var q = new Vector2(d.y, -d.x);
            return Mathf.Max(Mathf.Max(G(c), G(c + d * half)), Mathf.Max(Mathf.Max(G(c - d * half), G(c + q * half)), G(c - q * half)));
        }

        private static float MinGround(Vector2 c, Vector2 d, float half)
        {
            var q = new Vector2(d.y, -d.x);
            float y = G(c);
            y = Mathf.Min(y, Mathf.Min(G(c + d * half), G(c - d * half)));
            y = Mathf.Min(y, Mathf.Min(G(c + q * half), G(c - q * half)));
            return y;
        }

        /// <summary>Look runs only (<c>-beatproxies</c>): loose boulders are spawned at runtime, so draw the SAME PropArt boulder for the stills (never saved into the scene).</summary>
        private static void Proxy(Transform at)
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-beatproxies") < 0) return;
            var g = new GameObject("BoulderProxy") { hideFlags = HideFlags.HideAndDontSave };
            g.transform.SetPositionAndRotation(at.position + Vector3.down * 0.1f, at.rotation);
            var gfx = new GameObject("Graphics") { hideFlags = HideFlags.HideAndDontSave }; gfx.transform.SetParent(g.transform, false);
            var art = g.AddComponent<FragileCargo.Game.Art.PropArt>(); art.Configure(FragileCargo.Game.Art.PropArt.PropKind.Boulder, new Vector3(1.75f, 1.75f, 1.75f));
            typeof(FragileCargo.Game.Art.PropArt).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(art, null);
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
        }

        private static void Shot(string name, Vector3 pos, float yaw) => DesertChallenges.Shots.Add((name, pos, yaw));
        private static void ShotAt(string name, CanyonSetPieces.Frame f, float s, float l, float up, float yawOffset = 0f) { Vector2 p = W(f, s, l); Shot(name, new Vector3(p.x, G(p) + up, p.y), YawOf(f.D) + yawOffset); }

        public static void Build(Transform parent)
        {
            _root = new GameObject("DesertCanyon").transform; _root.SetParent(parent, false);
            _rng = new System.Random(20261215); _n = 0; LooseBoulderPoints.Clear();
            Kit();
            Light();
            Bounce();
            Chasm();
            Rockfall();
            Switchback();
            LedgeBridge();
            // canyon overview stills
            float a14 = ArcOfControl(14);
            CanyonSetPieces.Frame f = CanyonSetPieces.At(a14 + 12f); ShotAt("canyon_entrance", f, -8f, 0f, 4.5f);
            f = CanyonSetPieces.At(ArcOfControl(15) + 60f); ShotAt("canyon_road_a", f, -8f, 0f, 4.5f);
            f = CanyonSetPieces.At(CanyonSetPieces.ChasmArc - 100f); { Vector2 p = W(f, 0f, 55f); Shot("canyon_overview", new Vector3(p.x, G(p) + 38f, p.y), YawOf(f.R * -1f) - 12f); }
            f = CanyonSetPieces.At(ArcOfControl(18) + 60f); ShotAt("canyon_road_b", f, -10f, 0f, 4.5f);
            Debug.Log("[DesertCanyon] placed " + _n + " pieces, " + LooseBoulderPoints.Count + " loose boulders");
        }

        // ------------------------------------------------------------------------------------------------ the rock kit along the walls

        private static void Kit()
        {
            float arc0 = ArcOfControl(14) - 24f, arc1 = ArcOfControl(19) + 10f;
            Vector2 camp = new Vector2(DesertLayout.Control[17].x, DesertLayout.Control[17].z);
            string[] cliffs = { "Own_Canyon_Cliff_A", "Own_Canyon_Cliff_B", "Own_Canyon_Cliff_C" };
            Walls(arc0, arc1, camp);   // CANYONWALL: continuous Blender wall segments + talus replace the old two rows of pancake pillars (DesertCanyon.Walls.cs)

            // hoodoos on the benches and the floor margins
            string[] hoo = { "Own_Canyon_Hoodoo_A", "Own_Canyon_Hoodoo_B", "Own_Canyon_Hoodoo_C" };
            for (float arc = arc0 + 12f; arc < arc1; arc += R(34f, 58f))
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(arc);
                if (Vector2.Distance(f.P, camp) < 44f) continue;
                int side = _rng.Next(2) == 0 ? -1 : 1;
                if (NearSlot(arc, side, 14f) || Mathf.Abs(arc - CanyonSetPieces.ChasmArc) < 48f || Mathf.Abs(arc - CanyonSetPieces.BridgeArc) < 18f) continue;
                if (side == CanyonSetPieces.DropSide && arc > CanyonSetPieces.DropArc0 - 25f && arc < CanyonSetPieces.DropArc1 + 25f) continue;
                Vector2 p = f.P + f.R * side * (FloorHalf(arc) + R(3f, 26f));
                Put(hoo[_rng.Next(3)], new Vector3(p.x, MinGround(p, f.D, 2.0f) - 0.7f, p.y), R(0f, 360f), R(0.9f, 1.5f));
            }

            // fallen boulders at the wall foot (never on the road, never over the set pieces)
            for (float arc = arc0 + 5f; arc < arc1; arc += R(10f, 17f))
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(arc);
                if (Vector2.Distance(f.P, camp) < 40f) continue;
                int side = _rng.Next(2) == 0 ? -1 : 1;
                if (NearSlot(arc, side, 11f) || Mathf.Abs(arc - CanyonSetPieces.ChasmArc) < 56f || Mathf.Abs(arc - CanyonSetPieces.BridgeArc) < 16f || Mathf.Abs(arc - CanyonSetPieces.SqueezeArc) < 10f) continue;
                if (side == CanyonSetPieces.DropSide && arc > CanyonSetPieces.DropArc0 - 25f && arc < CanyonSetPieces.DropArc1 + 25f) continue;
                Vector2 p = f.P + f.R * side * (FloorHalf(arc) + R(0.8f, 9f));
                bool big = _rng.Next(3) == 0;
                Put(big ? "Own_Canyon_Boulder_L" : "Own_Canyon_Boulder_M", new Vector3(p.x, MinGround(p, f.D, 2.2f) - 0.45f, p.y), R(0f, 360f), R(0.9f, 1.4f));
            }

            // natural arches springing from the canyon walls over the road
            foreach (float arc in new[] { CanyonSetPieces.ChasmArc - 66f, CanyonSetPieces.SqueezeArc + 52f, CanyonSetPieces.BridgeArc - 66f })
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(arc);
                Vector3 p = new Vector3(f.P.x, f.Y - 6.0f + CanyonSetPieces.ArchLift, f.P.y);   // D-arch-1: underside was 3.0 m over the road, the rig's StandRoof (3.0 m) jammed under it
                Put("Own_Canyon_Arch_Big", p, Mathf.Atan2(-f.R.y, f.R.x) * Mathf.Rad2Deg, 1f);
                ShotAt("canyon_arch" + Mathf.RoundToInt(arc), f, -30f, 0f, 4f);
            }

            // slot canyon mouths: leaning buttress fins either side
            for (int i = 0; i < CanyonSetPieces.SlotArc.Length; i++)
                foreach (int sgn in new[] { -1, 1 })
                {
                    CanyonSetPieces.Frame f = CanyonSetPieces.At(CanyonSetPieces.SlotArc[i] + sgn * 14.5f);
                    Vector2 p = f.P + f.R * CanyonSetPieces.SlotSide[i] * (FloorHalf(f.Arc) + 4.2f);
                    Put("Own_Canyon_Buttress", new Vector3(p.x, MinGround(p, f.D, 4f) - 1.5f, p.y), Mathf.Atan2(-f.D.y, f.D.x) * Mathf.Rad2Deg + R(-6f, 6f), R(1.1f, 1.4f));
                }
        }

        // ------------------------------------------------------------------------------------------------ light: sun shafts (additive planes along the sun rays) and dust motes

        private static Material _shaftMat, _dustMat; private static Mesh _shaftMesh;

        private static Material ParticleMat(string name, Color tint)
        {
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 1f); m.SetFloat("_ZWrite", 0f);
            m.SetColor("_BaseColor", tint); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
            m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m);
            return m;
        }

        // The motes had no texture, so Particles/Unlit drew hard white squares. A soft round falloff sub-asset on the (gitignored) material fixes that.
        private static void SoftDotInto(Material m)
        {
            string path = AssetDatabase.GetAssetPath(m);
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Texture2D old) { m.SetTexture("_BaseMap", old); EditorUtility.SetDirty(m); return; }
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "CanyonDustDot" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float a = Mathf.Clamp01(1f - d); a *= a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(a, a, a, a));
                }
            tex.Apply(false, false);
            AssetDatabase.AddObjectToAsset(tex, m);
            m.SetTexture("_BaseMap", tex); EditorUtility.SetDirty(m);
        }

        private static Mesh ShaftMesh()
        {
            string path = Dir + "/CanyonShaft.asset";
            Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            // a long ribbon along +Z, 4 m wide, soft at both ends and both edges (vertex colour alpha); two crossed ribbons read as a volume
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            const int rows = 8;
            for (int rib = 0; rib < 2; rib++)
            {
                int b = v.Count;
                for (int i = 0; i <= rows; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        float z = i / (float)rows, x = (j - 1) * 2.4f;
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.Min(z, 1f - z) * 3.2f) * (j == 1 ? 1f : 0f);
                        v.Add(rib == 0 ? new Vector3(x, 0f, z * 60f) : new Vector3(0f, x, z * 60f)); c.Add(new Color(1f, 1f, 1f, a));
                    }

                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        int a0 = b + i * 3 + j, a1 = a0 + 1, b0 = a0 + 3, b1 = b0 + 1;
                        t.Add(a0); t.Add(b0); t.Add(a1); t.Add(a1); t.Add(b0); t.Add(b1); t.Add(a0); t.Add(a1); t.Add(b0); t.Add(a1); t.Add(b1); t.Add(b0);   // double-sided
                    }
            }

            m = new Mesh { name = "CanyonShaft" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>ROCKREAL: warm bounce light on the canyon floor. The shaded floor only receives cool sky ambient, so it stayed a flat dark mud-brown whatever its albedo (a paler silt layer just went olive-grey).
        /// A soft additive ribbon (vertex colour = warm intensity, strongest mid-floor and fading to zero at the wall feet, broken up by slow noise) lifts it about 2x and tints it the colour of the sunlit sandstone
        /// walls. It stops at the chasm, the switchback drop and the ledge bridge (nothing to lie on there). Visual only: no collider, no shadows.</summary>
        private static void Bounce()
        {
            float arc0 = ArcOfControl(14) + 4f, arc1 = ArcOfControl(19) - 8f;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            const int cols = 9; const float step = 4f; bool prevOk = false; int prevBase = 0;
            for (float arc = arc0; arc < arc1; arc += step)
            {
                bool skip = Mathf.Abs(arc - CanyonSetPieces.ChasmArc) < 16f || (arc > CanyonSetPieces.DropArc0 - 14f && arc < CanyonSetPieces.DropArc1 + 14f) || Mathf.Abs(arc - CanyonSetPieces.BridgeArc) < 18f;
                if (skip) { prevOk = false; continue; }
                CanyonSetPieces.Frame f = CanyonSetPieces.At(arc); float half = FloorHalf(arc) + 2.5f;
                int b = v.Count; float along = 0.72f + 0.28f * Mathf.PerlinNoise(arc * 0.045f, 7.3f);
                for (int j = 0; j < cols; j++)
                {
                    float u = (j / (cols - 1f)) * 2f - 1f, lat = u * half; Vector2 p = W(f, 0f, lat);
                    float edge = 1f - Mathf.SmoothStep(0.45f, 1f, Mathf.Abs(u));
                    float k = edge * along * (0.8f + 0.2f * Mathf.PerlinNoise(arc * 0.2f + 3f, lat * 0.35f));
                    v.Add(new Vector3(p.x, G(p) + 0.12f, p.y)); c.Add(new Color(0.30f * k, 0.175f * k, 0.08f * k, 1f));
                }

                if (prevOk)
                    for (int j = 0; j < cols - 1; j++)
                    {
                        int a0 = prevBase + j, a1 = a0 + 1, b0 = b + j, b1 = b0 + 1;
                        t.Add(a0); t.Add(a1); t.Add(b0); t.Add(a1); t.Add(b1); t.Add(b0); t.Add(a0); t.Add(b0); t.Add(a1); t.Add(a1); t.Add(b0); t.Add(b1);   // double-sided
                    }

                prevOk = true; prevBase = b;
            }

            if (v.Count == 0) return;
            var m = new Mesh { name = "CanyonBounce", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            string path = Dir + "/CanyonBounce.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
            var g = new GameObject("CanyonBounce"); g.transform.SetParent(_root, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = ParticleMat("CanyonBounce", Color.white); mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            Debug.Log("[DesertCanyon] bounce ribbon verts " + v.Count);
        }

        private const bool SunShaftCards = false;

        private static void Light()
        {
            System.IO.Directory.CreateDirectory(Dir);
            _shaftMat = ParticleMat("CanyonShaft", new Color(1f, 0.82f, 0.55f, 0.04f));   // ROCKREAL: 0.10 -> 0.04: edge-on ribbons drew hair-thin bright vertical lines on the walls
            _dustMat = ParticleMat("CanyonDust", new Color(1f, 0.85f, 0.6f, 0.30f));
            SoftDotInto(_dustMat);
            _shaftMesh = ShaftMesh();
            Vector3 toSun = -(Quaternion.Euler(27f, 28f, 0f) * Vector3.forward);   // VisualSetup desert sun
            float arc0 = ArcOfControl(14), arc1 = ArcOfControl(19);
            for (float arc = arc0 + 15f; arc < arc1 - 20f; arc += R(26f, 44f))
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(arc);
                if (Vector2.Distance(f.P, new Vector2(DesertLayout.Control[17].x, DesertLayout.Control[17].z)) < 30f) continue;
                Vector2 p = f.P + f.R * R(-9f, 9f);
                Vector3 floor = new Vector3(p.x, f.Y + 0.3f, p.y);
                var g = new GameObject("SunShaft"); g.transform.SetParent(_root, false);
                g.transform.position = floor;
                g.transform.rotation = Quaternion.LookRotation(toSun) * Quaternion.Euler(0f, 0f, R(0f, 90f));
                g.transform.localScale = new Vector3(R(0.8f, 1.7f), R(0.8f, 1.7f), R(0.8f, 1.0f));
                // SunShaft ribbon mesh removed: its 35 x 35 x 55 m flat cards drew as big glowing white-yellow quads hanging in front of the arch (dl1_canyon_dense); the dust motes below stay
                if (SunShaftCards) { g.AddComponent<MeshFilter>().sharedMesh = _shaftMesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = _shaftMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; } else UnityEngine.Object.DestroyImmediate(g);
                // dust motes drifting in the beam (plays at runtime)
                var d = new GameObject("DustMotes"); d.transform.SetParent(_root, false); d.transform.position = floor + toSun * 12f + Vector3.up * 2f;
                var ps = d.AddComponent<ParticleSystem>(); var rend = d.GetComponent<ParticleSystemRenderer>(); rend.sharedMaterial = _dustMat;
                var main = ps.main; main.loop = true; main.startLifetime = 12f; main.startSpeed = 0.15f; main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.3f); main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.maxParticles = 140; main.simulationSpace = ParticleSystemSimulationSpace.World; main.prewarm = true;
                var em = ps.emission; em.rateOverTime = 12f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14f, 9f, 24f);
                var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();   // fade in/out so motes never pop
                gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) }); col.color = gr;
                var nz = ps.noise; nz.enabled = true; nz.strength = 0.35f; nz.frequency = 0.25f;
            }
        }

        // ------------------------------------------------------------------------------------------------ 1. chasm jump

        private static void Chasm()
        {
            CanyonSetPieces.Frame f = CanyonSetPieces.ChasmFrame;
            float len = DesertChallengeKit.KickerLen; float gap = CanyonSetPieces.ChasmGapHalf, th = 0.15f;
            var cfg = AssetDatabase.LoadAssetAtPath<FragileCargo.FieldBuilding.PlankConfig>("Assets/_Project/ScriptableObjects/Cargo/PlankConfig.asset");
            if (cfg != null) th = cfg.Thickness;
            var anchors = new GameObject("ChasmPlankAnchors").transform; anchors.SetParent(_root, false);
            float yawF = YawOf(f.D);
            for (int dirn = -1; dirn <= 1; dirn += 2)
            {
                // kicker up the near side (rises toward the gap) / landing ramp down the far side; tilted to the road grade so the toe meets the road (DesertChallengeKit)
                float toe = dirn < 0 ? -(gap + len) : gap;
                Vector2 lipP = W(f, dirn * gap, 0f);
                DesertChallengeKit.KickerPose(dirn < 0 ? W(f, toe, 0f) : W(f, gap + len, 0f), lipP, out Vector3 kpos, out Quaternion krot, dirn > 0 ? DesertChallengeKit.LandingDrop : 0f);
                GameObject k = Put(DesertChallengeKit.ChasmKickerModel(dirn), kpos, 0f, 1f);   // take-off side: the eased-crest C (lip slope ~7 deg, not 14: the squatted rear skid used to hit the crest); landing side keeps A
                if (k == null) continue;
                k.transform.rotation = krot;
                var a = new GameObject("PlankAnchor"); a.transform.SetParent(anchors, false);
                Vector2 e = W(f, dirn * gap, 0f);
                a.transform.position = DesertChallengeKit.LipAnchor(e, th, dirn > 0 ? DesertChallengeKit.LandingDrop : 0f);
                a.AddComponent<FragileCargo.FieldBuilding.PlankAnchorPoint>().LoadScale = DesertChallengeKit.SoundPlankScale;
                // the solid lip blocks that frame the pit: stone from the pit floor up under the kicker (nothing hangs in the air), hazard posts at the corners
                float s0 = dirn * (gap + 0.2f), s1 = dirn * (CanyonSetPieces.ChasmEdge + 1.2f);
                Vector2 bc = W(f, (s0 + s1) * 0.5f, 0f);
                float top = RoadY(f.Arc + (s0 + s1) * 0.5f) - 0.04f - (dirn > 0 ? DesertChallengeKit.LandingDrop : 0f), bottom = top - CanyonSetPieces.ChasmDepth - 1.5f;
                {
                    float topY = top, lipLen = Mathf.Abs(s1 - s0);
                    GameObject lipRock = DesertRockSolid.Build(_root, "ChasmLipRock", bc, yawF, 19.4f, lipLen, bottom - 0.3f, (x, z) => topY, 700 + dirn, 0.22f, 0.10f);
                    var lc = lipRock.AddComponent<BoxCollider>(); lc.center = new Vector3(0f, (top + bottom) * 0.5f, 0f); lc.size = new Vector3(19f, top - bottom, lipLen);   // the exact old 19 x h x len box (stakes at +-7.6 stand on it); the object sits at y = 0
                }
                foreach (float lat in new[] { -7.6f, 7.6f })
                {
                    float ps = dirn * (CanyonSetPieces.ChasmEdge - 1.2f); Vector2 pp = W(f, ps, lat);
                    Put("Own_Desert_Stake_Anchor_01", new Vector3(pp.x, RoadY(f.Arc + ps) - 0.05f - (dirn > 0 ? DesertChallengeKit.LandingDrop : 0f), pp.y), yawF + R(-25f, 25f), 1.0f);   // the landing-side lip is LandingDrop lower: stand on it
                }
                { Vector2 ab = W(f, dirn * (CanyonSetPieces.ChasmEdge + 2.5f), 11.6f); Put("Own_Desert_Abutment_01", new Vector3(ab.x, 0.5f * (MaxGround(ab, f.D, 3.4f) + MinGround(ab, f.D, 3.4f)) - 0.8f, ab.y), yawF - 90f, 1.0f); }   // bedded 1 m into the slope beside the lip: grows out of the ground, not stacked on the slab
                { Vector2 ab = W(f, dirn * (CanyonSetPieces.ChasmEdge + 2.5f), -11.6f); Put("Own_Desert_Abutment_01", new Vector3(ab.x, 0.5f * (MaxGround(ab, f.D, 3.4f) + MinGround(ab, f.D, 3.4f)) - 0.8f, ab.y), yawF - 90f, 1.0f); }   // bedded 1 m into the slope beside the lip: grows out of the ground, not stacked on the slab
            }

            // wreckage in the pit so a miss reads as funny, not empty: three boulders and a tilted timber
            for (int i = 0; i < 3; i++)
            {
                Vector2 p = W(f, R(-3.5f, 3.5f), R(-10f, 10f));
                Put("Own_Canyon_Boulder_M", new Vector3(p.x, G(p) - 0.2f, p.y), R(0f, 360f), R(0.7f, 1.1f));
            }

            ShotAt("chasm_approach", f, -34f, 0f, 5.5f);
            ShotAt("chasm_kicker", f, -15f, -3.5f, 3.2f);
            { Vector2 p = W(f, 0f, -22f); Shot("chasm_side", new Vector3(p.x, f.Y + 4.5f, p.y), YawOf(f.R)); }
            { Vector2 p = W(f, 0f, 11.5f); Shot("chasm_pit", new Vector3(p.x, G(p) + 3f, p.y), YawOf(-f.R) - 55f); }
        }

        // ------------------------------------------------------------------------------------------------ 2. rockfall squeeze

        private static float rngSign(int i) => _rng.Next(2) == 0 ? -1f : 1f;

        private static void Rockfall()
        {
            CanyonSetPieces.Frame f = CanyonSetPieces.SqueezeFrame;
            float yawF = YawOf(f.D);
            // the plug: two staggered rows of loose boulders across the neck (13 host-spawned props, gaps under 1 m: the rig cannot slip through, riders can squeeze between)
            float[] rowA = { -8.4f, -5.6f, -2.8f, 0f, 2.8f, 5.6f, 8.4f }, rowB = { -7f, -4.2f, -1.4f, 1.4f, 4.2f, 7f };
            for (int row = 0; row < 3; row++)
                foreach (float lat in row % 2 == 0 ? rowA : rowB)
                {
                    Vector2 p = W(f, row * 2.3f + R(-0.2f, 0.2f), lat + R(-0.15f, 0.15f));   // a heap, not a fence: rows wander along the road
                    var t = new GameObject("PlugBoulder").transform; t.SetParent(_root, false);
                    t.position = new Vector3(p.x, G(p) + 0.62f + R(0f, 0.25f), p.y);   // sunk into the sand t.rotation = Quaternion.Euler(R(0f, 360f), R(0f, 360f), 0f);
                    LooseBoulderPoints.Add(t); Proxy(t);
                }

            // the pocket: a side slot canyon on the left whose floor climbs 8 m to a flat bench; three boulders wait on it
            int side = CanyonSetPieces.SlotSide[0];
            for (int i = 0; i < 3; i++)
            {
                float dist = CanyonSetPieces.SlotRamp + 8f + i * 3.6f;
                Vector2 p = f.P + f.R * side * (CanyonSetPieces.SqueezeFloorHalf + dist) + f.D * (i - 1) * 1.8f;
                var t = new GameObject("BenchBoulder").transform; t.SetParent(_root, false);
                t.position = new Vector3(p.x, G(p) + 0.8f, p.y); t.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                LooseBoulderPoints.Add(t); Proxy(t);
            }

            foreach (int sg in new[] { -1, 1 }) { Vector2 pp = W(f, 3f, sg * 10.8f); Put("Own_Desert_RockPile_01", new Vector3(pp.x, G(pp) - 0.2f, pp.y), yawF - 90f + R(-10f, 10f), 1.0f); }
            { Vector2 p = W(f, 5f, side * 13f); Put("Own_Canyon_Boulder_L", new Vector3(p.x, G(p) - 0.4f, p.y), R(0f, 360f), 1.2f); }
            // CANYONWALL: the plug reads as a slide: talus fans pour off both walls into the neck, mixed rubble (no colliders on the small stuff: the loose boulders stay the gameplay blockers)
            foreach (int sg in new[] { -1, 1 }) { Vector2 pp = W(f, 2.5f, sg * 8.4f); Put("Own_CanyonScree_B", new Vector3(pp.x, G(pp) - 0.3f, pp.y), YawOf(-f.R * sg) + R(-10f, 10f), 1.1f); }
            for (int i = 0; i < 70; i++)
            {
                bool blk = i < 10;
                float side2 = rngSign(i); float tail = Mathf.Pow(R(0f, 1f), 0.6f);          // piled against the walls: density rises toward |lat| 9.5
                float lat = side2 * (blk ? R(7.2f, 11.5f) : 3.5f + tail * 6f);
                float sc = blk ? R(0.85f, 1.45f) : Mathf.Exp(R(-1.5f, -0.35f));
                Vector2 pp = W(f, blk ? R(-1f, 8f) : R(-2f, 8f) * (1f - 0.4f * (1f - Mathf.Abs(lat) / 10f)), lat);
                Put(blk ? "Own_Canyon_Boulder_L" : "Own_Canyon_Boulder_M", new Vector3(pp.x, G(pp) - R(0.2f, 0.4f) * sc * 1.4f, pp.y), R(0f, 360f), sc, blk && Mathf.Abs(lat) > 7.2f);
            }

            ShotAt("rockfall_approach", f, -34f, 0f, 5f);
            ShotAt("rockfall_plug", f, -13f, 0f, 3.4f);
            { Vector2 p = W(f, -4f, -side * 10f); Shot("rockfall_pocket", new Vector3(p.x, G(p) + 4.5f, p.y), YawOf(f.R * side) + 8f); }
            { Vector2 p = f.P + f.R * side * (CanyonSetPieces.SqueezeFloorHalf + CanyonSetPieces.SlotRamp + 24f); Shot("rockfall_bench_down", new Vector3(p.x, G(p) + 3f, p.y), YawOf(-f.R * side)); }
        }

        // ------------------------------------------------------------------------------------------------ 3a. cliff-edge switchback

        private static void Switchback()
        {
            float mid = 0.5f * (CanyonSetPieces.DropArc0 + CanyonSetPieces.DropArc1);
            int side = CanyonSetPieces.DropSide;
            // a boulder curb along the outside edge with two crash gaps; hazard posts mark the brink; hoodoos stand off the edge
            int i = 0;
            for (float arc = CanyonSetPieces.DropArc0 - 6f; arc < CanyonSetPieces.DropArc1 + 4f; arc += 6.8f, i++)
            {
                if (i % 6 == 3) continue;
                CanyonSetPieces.Frame f = CanyonSetPieces.At(arc);
                Vector2 p = f.P + f.R * side * 8.2f;
                Put(i % 3 == 0 ? "Own_Canyon_Boulder_L" : "Own_Canyon_Boulder_M", new Vector3(p.x, G(p) - 0.45f, p.y), R(0f, 360f), R(0.85f, 1.15f));
                if (i % 2 == 0)
                {
                    Vector2 q = f.P + f.R * side * 6.6f;
                }
            }

            foreach (float arc in new[] { CanyonSetPieces.DropArc0 + 18f, mid + 4f })
            {
                CanyonSetPieces.Frame f = CanyonSetPieces.At(arc);
                Vector2 p = f.P + f.R * side * 13.5f;
                Put("Own_Canyon_Hoodoo_B", new Vector3(p.x, G(p) - 0.5f, p.y), R(0f, 360f), 1.2f);
            }

            CanyonSetPieces.Frame m = CanyonSetPieces.At(mid);
            ShotAt("drop_approach", CanyonSetPieces.At(CanyonSetPieces.DropArc0 - 30f), 0f, 0f, 4.5f);
            { Vector2 p = m.P + m.R * side * 3f; Shot("drop_edge", new Vector3(p.x, m.Y + 3.2f, p.y), YawOf(m.R * side) + 20f); }
            { Vector2 p = m.P + m.R * side * 46f; Shot("drop_below", new Vector3(p.x, G(p) + 4f, p.y), YawOf(-m.R * side) + 12f); }
            { Vector2 p = m.P + m.R * side * 30f + m.D * -34f; Shot("drop_aerial", new Vector3(p.x, m.Y + 24f, p.y), YawOf(m.D * 1f + m.R * -side * 0.8f)); }
            { Vector2 p = m.P - m.R * side * 22f; Shot("drop_far_view", new Vector3(p.x, m.Y + 14f, p.y), YawOf(m.R * side)); }
        }

        // ------------------------------------------------------------------------------------------------ 3b. crumbling ledge bridge

        private static void LedgeBridge()
        {
            CanyonSetPieces.Frame f = CanyonSetPieces.BridgeFrame;
            float g = CanyonSetPieces.BridgeGapHalf, th = 0.15f;
            var cfg = AssetDatabase.LoadAssetAtPath<FragileCargo.FieldBuilding.PlankConfig>("Assets/_Project/ScriptableObjects/Cargo/PlankConfig.asset");
            if (cfg != null) th = cfg.Thickness;
            float yawF = YawOf(f.D);
            float yN = RoadY(f.Arc - g), yF = RoadY(f.Arc + g), yM = RoadY(f.Arc);
            float pitch = Mathf.Atan2(yN - yF, 2f * g) * Mathf.Rad2Deg;   // road falls with s: nose down
            Quaternion slope = Quaternion.Euler(pitch, yawF, 0f);
            float floorY = yM - 13.5f;
            var anchors = new GameObject("LedgeAnchors").transform; anchors.SetParent(_root, false);
            // lip blocks, tilted with the road, down to the notch floor
            for (int dirn = -1; dirn <= 1; dirn += 2)
            {
                foreach (var b in DesertChallengeKit.LedgeBlocks(f, g, dirn, floorY))
                    ColliderBox("LedgeLipCollider", b.centre, Quaternion.Euler(b.pitchDeg, yawF, 0f), b.size);   // gameplay colliders unchanged (tilted with the road)
                {   // one continuous layered rock face per side (the tilted segments left a sawtooth edge), top following the road grade
                    Vector2 lc = f.P + f.D * (dirn * (g + 5.35f)); CanyonSetPieces.Frame ff = f; float fl = floorY;
                    DesertRockSolid.Build(_root, "LedgeLipRock", lc, yawF, 30.6f, 10.1f, fl - 0.3f, (x, z) => RoadY(ff.Arc + Vector2.Dot(new Vector2(x, z) - ff.P, ff.D)) - 0.05f, 810 + dirn, 0.2f, 0.12f);
                }
                // crumbled front: three broken boulders at the foot
                for (int k = 0; k < 2; k++) { Vector2 p = W(f, dirn * (g + 1.6f + k * 1.5f), R(-9f, 9f)); Put("Own_Canyon_Boulder_M", new Vector3(p.x, G(p) - 0.3f, p.y), R(0f, 360f), R(0.9f, 1.4f)); }
            }

            // the pier: a rock column in mid-gap, wide enough for the plank ends (1.4 m), slightly lower than the lips so the spans are gentle ramps
            {
                float pTop = yM - 0.05f;
                GameObject pier = DesertRockSolid.Build(_root, "LedgePierRock", f.P, yawF, 3.7f, 1.6f, floorY - 0.3f, (x, z) => pTop, 830, 0.16f, 0.2f);   // a flared pier, wider at the foot like a real eroded stack
                var pc = pier.AddComponent<BoxCollider>(); pc.center = new Vector3(0f, (pTop + floorY) * 0.5f, 0f); pc.size = new Vector3(3.6f, pTop - floorY, 1.5f);
            }

            // anchors: lip near edge, pier near/far edges, lip far edge. LoadScale 0.7: a crumbling deck that tolerates less than a sound plank.
            float[] ss = { -g, -0.75f, 0.75f, g };
            for (int i = 0; i < 4; i++)
            {
                Vector2 e = W(f, ss[i], 0f);
                var a = new GameObject("PlankAnchor"); a.transform.SetParent(anchors, false);
                a.transform.position = new Vector3(e.x, RoadY(f.Arc + ss[i]) - 0.05f + th, e.y);   // lip top is 5 cm under the road: the plank rests on it
                a.AddComponent<FragileCargo.FieldBuilding.PlankAnchorPoint>().LoadScale = DesertChallengeKit.CrumblePlankScale;
            }

            // hanging splintered beams and hazard posts so the break reads from a distance
            foreach (int sgn in new[] { -1, 1 })
            {
                Vector2 pp = W(f, -(g + 0.6f), sgn * 8.6f);
                Put("Own_Desert_Stake_Anchor_01", new Vector3(pp.x, RoadY(f.Arc - (g + 0.6f)) - 0.05f, pp.y), yawF + R(-25f, 25f), 1.0f);
                { Vector2 dp = W(f, -(g + 2.2f), sgn * 9.5f); Put("Own_Desert_LedgeDeck_01", new Vector3(dp.x, RoadY(f.Arc - (g + 2.2f)) - 0.1f, dp.y), yawF + R(-12f, 12f), 1.0f); }
            }

            ShotAt("ledge_approach", CanyonSetPieces.At(f.Arc - 38f), 0f, 0f, 5f);
            { Vector2 p = W(f, 0f, -20f); Shot("ledge_side", new Vector3(p.x, yM + 5f, p.y), YawOf(f.R)); }
            { Vector2 p = W(f, 0f, 14f); Shot("ledge_below", new Vector3(p.x, floorY + 3f, p.y), YawOf(-f.R) - 25f); }
        }
    }
}
