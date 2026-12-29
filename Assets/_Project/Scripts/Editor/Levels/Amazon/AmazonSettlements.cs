using System;
using System.IO;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Settlements/track workstream (S): textured dirt track ribbon, Base Camp, the 3 checkpoint camps (Village / Sawmill / River Camp) with a
    /// bright package pile each, river dock dressing, and the hazards re-fitted onto the track (washboard, fallen-log chicane, plank hump).
    /// Runs after the terrain. See Docs/design/LEVEL_AMAZON.md and Core/Level/AmazonLayout.cs. Everything is static scenery; only the hazards have colliders.
    /// </summary>
    public static partial class AmazonSettlements
    {
        private const string TrackDir = "Assets/_Project/Art/Track/";
        private const string CampDir = "Assets/_Project/Art/Camps/";
        private const string TexDir = CampDir + "Textures/";
        private const string MatDir = CampDir + "Materials/";

        /// <summary>Package piles stand this many metres beside the track centre line at each checkpoint (negative = left of travel, positive = right).</summary>
        public static readonly float[] PileLateral = { 9f, -9f, 9f };

        private static Transform _root;
        private static Material _wood, _bark, _thatch, _metal, _mudOpaque, _tarpOrange, _tarpOlive, _tarpBlue, _tarpRed, _dark, _hazard;

        public static void Build(Transform root)
        {
            var scenery = new GameObject("Settlements");
            scenery.transform.SetParent(root, false);
            _root = scenery.transform;
            try { MakeMaterials(); } catch (Exception e) { Debug.LogError("[Settlements] materials: " + e); return; }
            Section("track", BuildTrack);
            Section("baseCamp", BuildBaseCamp);
            Section("village", () => BuildVillage(0));
            Section("sawmill", () => BuildSawmill(1));
            Section("riverCamp", () => BuildRiverCamp(2));
            Section("decor", BuildCampDecor);
            Section("challenges", BuildChallenges);
            Section("dock", BuildDock);
            Section("campProps", BuildCampProps);
            Section("signs", BuildRoadSigns);
            Section("groundSnap", () => { if (AmazonVegetation.LegacyPlacement) return; var gs = AmazonGroundSnap.Run(_root, root.GetComponentInChildren<Terrain>()); Debug.Log("[SNAP] units " + gs.Units + " lowered " + gs.Lowered + " raised " + gs.Raised + " tilted " + gs.Tilted + " left " + gs.Left + " maxMove " + gs.MaxMove.ToString("0.00") + "\n" + gs.Log); });
            Section("colliders", () => Solidify(_root, "TrackRibbon", "Pad", "Challenges", "Decor"));
            Section("combine", CombineVisuals);
            foreach (Transform t in _root.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            string bis = Environment.GetEnvironmentVariable("CAMP_BISECT");
            if (bis == "ps") foreach (ParticleSystem ps in _root.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(ps.gameObject);
            if (bis == "light") foreach (Light lt in _root.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(lt.gameObject);
            foreach (CampSway sw in _root.GetComponentsInChildren<CampSway>(true)) foreach (Transform t in sw.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            foreach (CampIdle idle in _root.GetComponentsInChildren<CampIdle>(true)) foreach (Transform t in idle.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            AssetDatabase.SaveAssets();
            Debug.Log("[SETTLE] colliders=" + _root.GetComponentsInChildren<Collider>(true).Length + " challenges=" + _challengeCount + " trackLength=" + TrackPath.Length.ToString("F0") + " m");
        }

        private static void Section(string name, Action build)
        {
            try { build(); } catch (Exception e) { Debug.LogError("[Settlements] " + name + ": " + e); }
        }

        // ---------------------------------------------------------------- materials and textures

        private static void MakeMaterials()
        {
            Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh();
            string trackAlpha = TrackDir + "track_albedo_alpha.png", trackOpaque = TrackDir + "track_albedo.png";
            BakeTrackTexture(trackAlpha, true);   // always: the edge shape is tuned here
            if (!File.Exists(trackOpaque)) BakeTrackTexture(trackOpaque, false);
            Import(trackAlpha, false); Import(trackOpaque, false); Import(TrackDir + "aerial_mud_1_nor.jpg", true);

            Material ribbon = Mat("TrackRibbon", trackAlpha, TrackDir + "aerial_mud_1_nor.jpg", RoadTint, Vector2.one, 0.26f, true);
            ribbon.SetFloat("_BumpScale", 1.6f);
            _mudOpaque = Mat("TrackMud", trackOpaque, TrackDir + "aerial_mud_1_nor.jpg", RoadTint, new Vector2(2f, 1f), 0.1f, false);
            _wood = Mat("CampWood", TexDir + "raw_plank_wall_diff.jpg", TexDir + "raw_plank_wall_nor.jpg", new Color(0.62f, 0.5f, 0.4f), new Vector2(1.5f, 1.5f), 0.15f, false);
            _bark = Mat("CampBark", TexDir + "bark_brown_01_diff.jpg", TexDir + "bark_brown_01_nor.jpg", new Color(0.85f, 0.75f, 0.65f), new Vector2(1f, 3f), 0.1f, false);
            _thatch = Mat("CampThatch", TexDir + "thatch_roof_angled_diff.jpg", TexDir + "thatch_roof_angled_nor.jpg", new Color(1f, 0.9f, 0.75f), new Vector2(3f, 3f), 0.08f, false);
            _metal = Mat("CampMetal", TexDir + "corrugated_iron_diff.jpg", TexDir + "corrugated_iron_nor.jpg", new Color(0.6f, 0.42f, 0.33f), new Vector2(3f, 2f), 0.35f, false);
            _dark = Mat("CampDarkWood", TexDir + "raw_plank_wall_diff.jpg", TexDir + "raw_plank_wall_nor.jpg", new Color(0.45f, 0.32f, 0.24f), new Vector2(1.5f, 1.5f), 0.1f, false);
            _tarpOrange = Mat("TarpOrange", TexDir + "hessian_380_diff.jpg", TexDir + "hessian_380_nor.jpg", new Color(1f, 0.52f, 0.12f), new Vector2(3f, 3f), 0.1f, false);
            _hazard = Mat("HazardYellow", TexDir + "hessian_380_diff.jpg", TexDir + "hessian_380_nor.jpg", new Color(1f, 0.86f, 0.08f), new Vector2(3f, 3f), 0.1f, false);   // road hazards (washboard logs, rail posts) must read from 25 m against red dirt
            _tarpOlive = Mat("TarpOlive", TexDir + "hessian_380_diff.jpg", TexDir + "hessian_380_nor.jpg", new Color(0.55f, 0.62f, 0.3f), new Vector2(3f, 3f), 0.1f, false);
            _tarpBlue = Mat("TarpBlue", TexDir + "hessian_380_diff.jpg", TexDir + "hessian_380_nor.jpg", new Color(0.2f, 0.5f, 0.95f), new Vector2(3f, 3f), 0.1f, false);
            _tarpRed = Mat("TarpRed", TexDir + "hessian_380_diff.jpg", TexDir + "hessian_380_nor.jpg", new Color(0.85f, 0.18f, 0.12f), new Vector2(3f, 3f), 0.1f, false);
            string padPng = TrackDir + "pad_alpha.png";
            if (!File.Exists(padPng)) BakePadTexture(padPng);
            Import(padPng, false);
            _padMat = Mat("TrackPad", padPng, TrackDir + "aerial_mud_1_nor.jpg", RoadTint, Vector2.one, 0.1f, true);
            _ribbonMat = ribbon;
            MakeDressingMaterials();
        }

        // The baked mud is red-boosted; in sun patches it read as a pink/orange smear. Pull saturation and value down a notch (also forces a material refresh).
        private static readonly Color RoadTint = new Color(0.8f, 0.72f, 0.66f, 1f);
        private static Material _ribbonMat, _padMat;

        private static void Import(string path, bool normal)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool dirty = false;
            if (normal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; dirty = true; }
            if (!normal && path.EndsWith(".png") && !importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (importer.anisoLevel < 4) { importer.anisoLevel = 4; dirty = true; }
            if (dirty) importer.SaveAndReimport();
        }

        private static Material Mat(string name, string diffusePath, string normalPath, Color tint, Vector2 tiling, float smooth, bool transparent)
        {
            Import(diffusePath, false);
            if (!string.IsNullOrEmpty(normalPath)) Import(normalPath, true);
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }

            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath));
            m.SetTextureScale("_BaseMap", tiling);
            if (!string.IsNullOrEmpty(normalPath))
            {
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                m.SetTextureScale("_BumpMap", tiling);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }

            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", 5f);
                m.SetFloat("_DstBlend", 10f);
                m.SetFloat("_SrcBlendAlpha", 1f);
                m.SetFloat("_DstBlendAlpha", 10f);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = 3000;
            }

            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tints the grey tyre-track mud into red-brown Amazon mud; the alpha variant fades to nothing at the ribbon edges with a ragged border.</summary>
        private static void BakeTrackTexture(string outPath, bool alpha)
        {
            byte[] bytes = File.ReadAllBytes(TrackDir + "aerial_mud_1_diff.jpg");
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(src, bytes);
            int w = src.width, h = src.height;
            Color32[] px = src.GetPixels32();
            var o = new Color32[px.Length];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1), d = Mathf.Min(v, 1f - v);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    Color32 c = px[y * w + x];
                    float lum = (c.r + c.g + c.b) / (3f * 255f);
                    float r = Mathf.Lerp(c.r / 255f, lum, 0.5f), g = Mathf.Lerp(c.g / 255f, lum, 0.5f), b = Mathf.Lerp(c.b / 255f, lum, 0.5f);
                    float a = 1f;
                    if (alpha)
                    {
                        // The fade must finish inside +-6 m: past that the graded road ends and the terrain rises through the ribbon in a ruler-straight line.
                        // Ragged border (each side its own phase): tongues of dirt and verge 1-5 m long, plus fine crumbs.
                        float ph = v < 0.5f ? 0f : 2.4f;
                        float n = 0.028f * (Mathf.Sin(6.2832f * 3f * u + ph) + 0.7f * Mathf.Sin(6.2832f * 7f * u + 2f + ph * 2f) + 0.5f * Mathf.Sin(6.2832f * 17f * u + 0.7f + ph));
                        float crumb = Mathf.PerlinNoise(u * 90f, v * 90f) - 0.5f;
                        a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - (0.11f + n + crumb * 0.09f)) / 0.14f));
                    }

                    o[y * w + x] = new Color(Mathf.Min(1f, r * 1.8f), Mathf.Min(1f, g * 1.05f), Mathf.Min(1f, b * 0.78f), a);
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(o);
            byte[] png = tex.EncodeToPNG();
            if (File.Exists(outPath))
            {
                if (System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(outPath), png)) return;
                File.SetAttributes(outPath, FileAttributes.Normal);   // LFS "lockable" checkouts are read-only
            }
            File.WriteAllBytes(outPath, png);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(src);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>Worn red-mud disc with a ragged, fading rim for the flat camp pads.</summary>
        private static void BakePadTexture(string outPath)
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(src, File.ReadAllBytes(TrackDir + "aerial_mud_1_diff.jpg"));
            int w = src.width, h = src.height;
            Color32[] px = src.GetPixels32();
            var o = new Color32[px.Length];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w - 0.5f, v = y / (float)h - 0.5f, d = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
                    float n = 0.02f * (Mathf.Sin(ang * 7f) + 0.6f * Mathf.Sin(ang * 17f + 1f) + 0.4f * Mathf.Sin(ang * 31f + 2f));
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.47f + n - d) / 0.17f));
                    Color32 c = px[y * w + x];
                    float lum = (c.r + c.g + c.b) / (3f * 255f);
                    float r = Mathf.Lerp(c.r / 255f, lum, 0.55f), g = Mathf.Lerp(c.g / 255f, lum, 0.55f), b = Mathf.Lerp(c.b / 255f, lum, 0.55f);
                    o[y * w + x] = new Color(Mathf.Min(1f, r * 1.8f), Mathf.Min(1f, g * 1.05f), Mathf.Min(1f, b * 0.78f), a);
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(o);
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(src);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>A flat disc decal (grid mesh conformed to the terrain) with the worn-mud texture.</summary>
        private static void Pad(Transform parent, string name, Vector3 centre, float radius)
        {
            const int n = 10;
            var verts = new Vector3[(n + 1) * (n + 1)];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j <= n; j++)
            {
                for (int i = 0; i <= n; i++)
                {
                    float x = centre.x + (i / (float)n - 0.5f) * radius * 2f, z = centre.z + (j / (float)n - 0.5f) * radius * 2f;
                    verts[j * (n + 1) + i] = new Vector3(x, G(x, z) + 0.05f, z);
                    uvs[j * (n + 1) + i] = new Vector2(i / (float)n, j / (float)n);
                }
            }

            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _padMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- primitive helpers

        private static float G(float x, float z) => AmazonHeight.Height(x, z);

        private static Transform Pivot(Transform parent, string name, Vector3 pos, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, G(pos.x, pos.z) + pos.y, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        private static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material m, bool collider = false)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = scale;
            if (m != null) g.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) { Collider c = g.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c); }
            return g;
        }

        private static GameObject Cube(Transform p, string n, Vector3 pos, Vector3 size, Material m, float yaw = 0f) => Prim(PrimitiveType.Cube, p, n, pos, size, Quaternion.Euler(0f, yaw, 0f), m);

        /// <summary>Upright cylinder of this radius and total height whose base is at <paramref name="pos"/>.y.</summary>
        private static GameObject Post(Transform p, string n, Vector3 pos, float radius, float height, Material m) =>
            Prim(PrimitiveType.Cylinder, p, n, pos + Vector3.up * (height * 0.5f), new Vector3(radius * 2f, height * 0.5f, radius * 2f), Quaternion.identity, m);

        /// <summary>A log lying along the world direction <paramref name="along"/> (horizontal) with its middle at <paramref name="mid"/>.</summary>
        private static GameObject LogAlong(Transform p, string n, Vector3 mid, Vector3 along, float radius, float length, Material m, bool collider = false) =>
            Prim(PrimitiveType.Cylinder, p, n, mid, new Vector3(radius * 2f, length * 0.5f, radius * 2f), Quaternion.FromToRotation(Vector3.up, along.normalized), m, collider);

        private static GameObject Rock(Transform p, string name, Vector3 pos, float yaw, float size, bool collider)
        {
            if (!VendorProps.Available || !VendorProps.Exists(name)) return null;
            GameObject r = VendorProps.PlaceSpanning(name, p, new Vector3(pos.x, G(pos.x, pos.z) + pos.y, pos.z), yaw, size);
            if (r != null && collider)
            {
                Bounds nb = VendorProps.RendererBounds(r);
                var col = new GameObject("RockCollider");
                col.transform.SetParent(p, false);
                col.transform.position = nb.center;
                col.AddComponent<BoxCollider>().size = nb.size * 0.85f;
            }

            return r;
        }

        private static GameObject Prop(Transform p, string name, Vector3 pos, float yaw, float scale = 1f)
        {
            if (!VendorProps.Available || !VendorProps.Exists(name)) return null;
            return VendorProps.PlaceOnGround(name, p, new Vector3(pos.x, G(pos.x, pos.z) + pos.y, pos.z), yaw, scale);
        }

        private static GameObject Kenney(string pack, string name, Transform p, Vector3 pos, float yaw, float length) =>
            KenneyProps.Available ? KenneyProps.Place(pack, name, p, new Vector3(pos.x, G(pos.x, pos.z) + pos.y, pos.z), yaw, length) : null;

        private static void Gable(Transform p, string name, float baseY, float span, float length, float angle, Material m, bool ends, Material endMat)
        {
            float half = span * 0.5f, rise = half * Mathf.Tan(angle * Mathf.Deg2Rad), len = half / Mathf.Cos(angle * Mathf.Deg2Rad);
            Cube(p, name + "R", new Vector3(half * 0.5f, baseY + rise * 0.5f, 0f), new Vector3(len, 0.12f, length), m).transform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            Cube(p, name + "L", new Vector3(-half * 0.5f, baseY + rise * 0.5f, 0f), new Vector3(len, 0.12f, length), m).transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            Cube(p, name + "Ridge", new Vector3(0f, baseY + rise + 0.03f, 0f), new Vector3(0.22f, 0.16f, length + 0.1f), _dark);
            if (ends)
            {
                foreach (float s in new[] { -1f, 1f }) EndTriangle(p, name + "End", new Vector3(0f, baseY, s * (length * 0.5f - 0.02f)), half, rise, s, endMat);
            }
        }

        private static void EndTriangle(Transform p, string name, Vector3 baseCentre, float half, float rise, float side, Material m)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), new Vector3(0f, rise, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f) };
            mesh.triangles = side > 0 ? new[] { 0, 1, 2 } : new[] { 0, 2, 1 };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            var go = new GameObject(name);
            go.transform.SetParent(p, false);
            go.transform.localPosition = baseCentre;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        private static readonly System.Collections.Generic.Dictionary<char, string[]> Glyphs = new System.Collections.Generic.Dictionary<char, string[]>
        {
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" }, ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
            ['C'] = new[] { "01110", "10001", "10000", "10000", "10000", "10001", "01110" }, ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" }, ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
            ['J'] = new[] { "00111", "00010", "00010", "00010", "00010", "10010", "01100" }, ['X'] = new[] { "10001", "01010", "00100", "00100", "00100", "01010", "10001" },
            ['Z'] = new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" }, ['G'] = new[] { "01110", "10001", "10000", "10111", "10001", "10001", "01111" },
            ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" }, ['I'] = new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" },
            ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" }, ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
            ['M'] = new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" }, ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
            ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" }, ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
            ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" }, ['S'] = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
            ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" }, ['U'] = new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['V'] = new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" }, ['W'] = new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" },
            ['Y'] = new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" }, [' '] = new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" },
        };

        /// <summary>A painted wooden board: lettering baked into its own texture (block letters), readable from both faces. No runtime fonts or text meshes.</summary>
        private static Material SignMaterial(string text, float w, float h, Color ink, Color? bg = null)
        {
            string key = text.Replace(' ', '_') + "_" + Mathf.RoundToInt(w * 10) + "x" + Mathf.RoundToInt(h * 10) + (bg.HasValue ? "_c" + ColorUtility.ToHtmlStringRGB(bg.Value) : "");
            string dir = CampDir + "Signs/";
            Directory.CreateDirectory(dir);
            string png = dir + key + ".png";
            int H = 128, W = Mathf.Clamp(Mathf.RoundToInt(H * w / h), 64, 1024);
            int cols = text.Length * 6 - 1;
            float cell = Mathf.Min(W * 0.88f / cols, H * 0.66f / 7f);
            float x0 = (W - cols * cell) * 0.5f, y0 = (H - 7 * cell) * 0.5f;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float grain = 0.5f + 0.5f * Mathf.Sin(y * 0.9f + Mathf.Sin(x * 0.05f) * 3f);
                    Color c = Color.Lerp(new Color(0.20f, 0.13f, 0.08f), new Color(0.28f, 0.19f, 0.12f), grain * 0.6f);
                    bool border = x < 5 || y < 5 || x >= W - 5 || y >= H - 5;
                    if (bg.HasValue) c = Color.Lerp(bg.Value, bg.Value * 0.8f, grain * 0.3f);
                    if (border) c = Color.Lerp(c, ink, 0.55f);
                    float fx = (x - x0) / cell, fy = (H - 1 - y - y0) / cell;
                    int gx = Mathf.FloorToInt(fx), gy = Mathf.FloorToInt(fy);
                    if (gx >= 0 && gx < cols && gy >= 0 && gy < 7 && gx % 6 != 5)
                    {
                        int ci = gx / 6, cx = gx % 6;
                        if (Glyphs.TryGetValue(text[ci], out string[] g) && g[gy][cx] == '1')
                        {
                            float edge = Mathf.Min(fx - gx, 1f - (fx - gx), fy - gy, 1f - (fy - gy));
                            c = Color.Lerp(c, ink, Mathf.Clamp01(edge * cell * 0.5f + 0.3f));
                        }
                    }

                    px[y * W + x] = c;
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Import(png, false);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            string path = MatDir + "Sign_" + key + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Sign_" + key }; AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private const bool WorldSigns = false;

        private static GameObject Sign(Transform parent, string text, Vector3 pos, float facingYaw, float w, float h, Color textColour, Material board, bool posts = false, Color? bg = null)
        {
            // facingYaw: the direction the readable face points towards, as a yaw (0 = +z).
            Transform s = Pivot(parent, "Sign " + text, pos, facingYaw);
            if (!WorldSigns) return s.gameObject; // owner: no world signs (HUD waypoints and the minimap replace them); empty pivot keeps callers working
            Cube(s, "Board", Vector3.zero, new Vector3(w, h, 0.18f), _dark);
            Material face = SignMaterial(text, w, h, textColour, bg);
            Prim(PrimitiveType.Quad, s, "FaceFront", new Vector3(0f, 0f, 0.092f), new Vector3(w, h, 1f), Quaternion.Euler(0f, 180f, 0f), face);
            Prim(PrimitiveType.Quad, s, "FaceBack", new Vector3(0f, 0f, -0.092f), new Vector3(w, h, 1f), Quaternion.identity, face);
            if (posts) foreach (float sx in new[] { -1f, 1f }) Post(s, "SignPost", new Vector3(sx * (w * 0.5f - 0.2f), -pos.y, 0.05f), 0.08f, pos.y, _bark);
            return s.gameObject;
        }

        /// <summary>Owner order: no waypoint flags anywhere. Kept as a no-op so the call sites stay trivial.</summary>
        private static void Flag(Transform parent, Vector3 pos, float height, Material cloth, float yaw = 0f) { }

        private static Material Colour(string name, Color c, bool glow)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.35f);
            if (glow) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.0f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material FxMat(string name, string shader, Color c, float intensity)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find(shader);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_Color", c);
            m.SetFloat("_Intensity", intensity);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- structures

        /// <summary>The package hand-over: a pallet with crates and sacks under a tall bright marker pole and banner, facing the track (yaw). The gameplay zone sits at the checkpoint centre.</summary>
        private static void PackagePile(Transform parent, Vector3 pos, float yaw, Color colour, string label, bool objective = true)
        {
            Transform p = Pivot(parent, "PackagePile " + label, pos, yaw);
            GameObject pallet = Pallet(p, new Vector3(0f, 0f, 0f), 3.6f, 3.6f);
            Transform c = new GameObject("Load").transform;
            c.SetParent(p, false);
            c.localPosition = new Vector3(0f, 0.18f, 0f);
            c.localRotation = Quaternion.Euler(0f, 15f, 0f);
            string[] n = { "SM_Gen_Prop_Crate_01", "SM_Gen_Prop_Crate_02", "SM_Gen_Prop_Crate_03", "SM_Gen_Prop_Crate_Preset_01" };
            Vector3[] layout = { new Vector3(-0.9f, 0f, -0.8f), new Vector3(0.45f, 0f, -0.9f), new Vector3(1.0f, 0f, 0.5f), new Vector3(-0.8f, 0f, 0.7f), new Vector3(-0.35f, 1.1f, -0.7f), new Vector3(0.5f, 1.1f, -0.4f), new Vector3(0.1f, 2.2f, -0.55f) };
            Vector3 loadOrigin = c.position;
            Quaternion loadRot = c.rotation;
            for (int i = 0; i < layout.Length; i++) CrateAt(c, loadOrigin + loadRot * (new Vector3(layout[i].x * 1.1f, layout[i].y * 0.95f, layout[i].z * 1.1f)), yaw + 15f + i * 17f, i % 3 == 2, 1.05f);
            SackHeap(c, new Vector3(0.1f, 0f, 1.35f), 25f, 7);   // SackAt takes LOCAL coordinates (a world-space call put the sacks up to 75 m away, floating)
            Material paint = Colour("Marker_" + label, colour, true);
            Vector3 sp = p.TransformPoint(new Vector3(0f, 0f, 2.6f));
            if (!objective) { Boxify(pallet.transform); Boxify(c); return; } // base-camp decor: only the real package piles carry the sign and the light shaft, so the first 30 s have ONE objective
            Sign(parent, "PACKAGE", new Vector3(sp.x, 4.2f, sp.z), yaw, 3.2f, 1.2f, new Color(0.1f, 0.06f, 0.04f), _dark, true, colour);
            // ground ring so the spot reads even without the pole
            // (soft additive pool + a tall soft additive beam in the pile colour: LootRing / LootBeam shaders, no hard-edged solid disc)
            Color glowCol = Color.Lerp(colour, Color.white, 0.25f);
            GameObject ring = Prim(PrimitiveType.Quad, p, "Ring", new Vector3(0f, 0.09f, 0f), new Vector3(7.2f, 7.2f, 1f), Quaternion.Euler(90f, 0f, 0f), FxMat("PileRing_" + label, "FragileCargo/LootRing", glowCol, 0.75f));
            GameObject beam = Prim(PrimitiveType.Quad, p, "Beam", new Vector3(0f, 0.09f + 11f, 0f), new Vector3(2.6f, 22f, 1f), Quaternion.identity, FxMat("PileBeam_" + label, "FragileCargo/LootBeam", glowCol, 1.4f));
            foreach (GameObject fx in new[] { ring, beam }) { var r = fx.GetComponent<Renderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            // simplified colliders: pallet+load box, pole capsule
            Boxify(pallet.transform); Boxify(c);
        }


        // ---------------------------------------------------------------- river dock

        private static void BuildDock()
        {
            Transform d = new GameObject("RiverDock").transform;
            d.SetParent(_root, false);
            // north bank: cargo staged for the barge, a shed, bollards
            CrateStack(d, new Vector3(24f, 0f, -42f), 10f, 21);
            CrateStack(d, new Vector3(-24f, 0f, -43f), -12f, 22);
            for (int k = 0; k < 5; k++) BarrelAt(d, new Vector3(30f + (k % 3) * 1f, 0f, -44f + (k / 3) * 1.2f), k * 41f, k);
            for (int k = 0; k < 4; k++) SackAt(d, Ground(new Vector3(-30f + k * 0.9f, 0f, -45f)), k * 50f, k);
            Kenney("Watercraft", "boat-fishing-small", d, new Vector3(32f, 0f, -49.5f), 90f, 5.5f);
            Kenney("Watercraft", "boat-row-small", d, new Vector3(-30f, 0f, -49.5f), 85f, 4.6f);
            foreach (float sx in new[] { -1f, 1f }) Flag(d, new Vector3(sx * 11.5f, 0f, -44f), 6f, sx < 0 ? _tarpOrange : _tarpBlue);
            Sign(d, "RIVER RIDE", new Vector3(0f, 5.4f, -40f), 0f, 11f, 1.8f, new Color(1f, 0.93f, 0.7f), _dark);
            foreach (float sx in new[] { -1f, 1f }) Post(d, "GatePost", new Vector3(sx * 6.5f, G(sx * 6.5f, -40f), -40f), 0.26f, 6f, _bark);
            // south bank: delivery platform, sign, stacked deliveries
            Vector3 dz = AmazonLayout.DeliveryZone;
            Transform dp = Pivot(d, "DeliveryDeck", new Vector3(dz.x, 0.04f, dz.z), 0f);
            Cube(dp, "Deck", new Vector3(0f, 0f, 0f), new Vector3(13f, 0.1f, 11f), _dark);
            // The delivery landing floor: the outer edge of its stone kerb is the real delivery footprint (AmazonLayout.DeliveryPadSize, built into the model).
            // Under a "Decor" name so it gets no collider: wheels roll on the deck cube below.
            Transform padRoot = new GameObject("DecorDeliveryPad").transform;
            padRoot.SetParent(d, false);
            padRoot.position = new Vector3(dz.x, 0.095f, dz.z);
            GameObject pad = VendorProps.Spawn("Own_Prop_DeliveryPad");
            if (pad != null)
            {
                pad.transform.SetParent(padRoot, false);
                pad.transform.localPosition = Vector3.zero;
            }

            BuildLandingShed(d, dz);
            CrateStack(d, new Vector3(dz.x + 18f, 0f, dz.z + 2f), 8f, 31);
            CrateStack(d, new Vector3(dz.x - 18f, 0f, dz.z - 2f), -8f, 32);
            for (int k = 0; k < 5; k++) BarrelAt(d, new Vector3(dz.x - 16f + (k % 3) * 1f, 0f, dz.z + 9f + (k / 3) * 1.2f), k * 37f, k + 1);
            DockFittings();
            BuildHarbourLandmarks();
        }

        /// <summary>dress6: the delivery landing as a destination: a roofed Blender shed (Own_Prop_LandingShed: plank deck, posts, thatch roof, crates, lanterns, hoist jib) behind the pad and lantern posts at the pad corners. No signs or flags; colliders on the back wall and front posts only.</summary>
        private static void BuildLandingShed(Transform d, Vector3 dz)
        {
            const float shedYaw = 0f, back = 9.8f;
            Vector3 c = new Vector3(dz.x, G(dz.x, dz.z - back), dz.z - back);
            GameObject shed = VendorProps.Spawn("Own_Prop_LandingShed");
            if (shed != null)
            {
                shed.name = "LandingShed";
                shed.transform.SetParent(d, false);
                shed.transform.SetPositionAndRotation(c, Quaternion.Euler(0f, shedYaw, 0f));
            }
            var col = new GameObject("LandingShedColliders").transform;
            col.SetParent(d, false);
            col.SetPositionAndRotation(c, Quaternion.Euler(0f, shedYaw, 0f));
            void Box(Vector3 local, Vector3 size) { var g = new GameObject("Col"); g.transform.SetParent(col, false); g.transform.localPosition = local; g.AddComponent<BoxCollider>().size = size; }
            Box(new Vector3(0f, 1.7f, -2.65f), new Vector3(13.6f, 3.4f, 0.4f)); // wall: Blender +Y maps to Unity -Z
            foreach (float px in new[] { -6.3f, -2.2f, 2.2f, 6.3f }) Box(new Vector3(px, 1.7f, 2.65f), new Vector3(0.4f, 3.4f, 0.4f));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    GameObject lamp = VendorProps.Spawn("Own_Prop_LandingLamp");
                    if (lamp == null) continue;
                    lamp.name = "PadLamp";
                    lamp.transform.SetParent(d, false);
                    float lx = dz.x + sx * 6.3f, lz = dz.z + sz * 5.6f;
                    lamp.transform.SetPositionAndRotation(new Vector3(lx, G(lx, lz), lz), Quaternion.Euler(0f, sx > 0 ? 180f : 0f, 0f));
                }
        }

        /// <summary>Blender-built dock parts (Own_Prop_Piling/Bollard/Cleat/Plank) on the raft jetty and the pier: corner pilings, rope-wound bollards, iron cleats, loose boards. Looks only.</summary>
        private static void DockFittings()
        {
            Transform f = new GameObject("DockFittings").transform;
            f.SetParent(_root, false);
            void Put(string n, Vector3 p, float yaw, float scale = 1f)
            {
                GameObject g = VendorProps.Spawn(n);
                if (g == null) return;
                g.transform.SetParent(f, false);
                g.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
                g.transform.localScale = Vector3.one * scale;
            }

            // raft jetty (top y = 0.12, x0 +- 6.4, from the quay to the face)
            float x0 = RiverRide.RaftMoorX, zb = AmazonLayout.HarborDockZ + 0.2f, zf = AmazonLayout.HarborDockZ - RiverRide.JettyLength;
            {
                // visible plank deck on the jetty (the solid collider is RiverRideArt's RaftJetty; this root is "Decor" so it adds none)
                Transform deck = new GameObject("DecorJettyDeck").transform;
                deck.SetParent(f, false);
                Cube(deck, "Stringer", new Vector3(x0, 0.06f, (zb + zf) * 0.5f), new Vector3(12.9f, 0.1f, zb - zf), _dark);
                for (int k = 0; k < 26; k++)
                {
                    float bx = x0 - 6.25f + k * 0.5f;
                    Cube(deck, "Board", new Vector3(bx, 0.115f, (zb + zf) * 0.5f), new Vector3(0.46f, 0.05f, zb - zf - 0.1f), k % 3 == 0 ? _bark : _wood);
                }
                for (float bz = zf + 0.5f; bz < zb; bz += 1.6f) Cube(deck, "Cross", new Vector3(x0, 0.15f, bz), new Vector3(12.6f, 0.03f, 0.12f), _dark);
            }
            foreach (float sx in new[] { -6.4f, 6.4f })
            {
                Put("Own_Prop_Piling", new Vector3(x0 + sx, -2.4f, zf + 0.1f), sx * 20f);
                Put("Own_Prop_Piling", new Vector3(x0 + sx, -2.4f, zb - 0.7f), sx * 13f, 0.92f);
                Put("Own_Prop_Bollard", new Vector3(x0 + sx * 0.93f, 0.1f, zf + 0.6f), sx * 31f);
                Put("Own_Prop_Cleat", new Vector3(x0 + sx * 0.97f, 0.1f, (zb + zf) * 0.5f), 90f);
            }

            // edge rail: short posts along both jetty sides with a sagging rope between them, a lantern on the seaward corner post, mooring lines down to the water
            float jl = zb - zf;
            foreach (float sx in new[] { -6.7f, 6.7f })
            {
                for (int k = 0; k <= 4; k++)
                {
                    float zp = Mathf.Lerp(zf + 0.3f, zb - 0.3f, k / 4f);
                    Post(f, "RailPost", new Vector3(x0 + sx, 0.55f, zp), 0.07f, 0.95f, _bark);
                    if (k < 4)
                    {
                        float zn = Mathf.Lerp(zf + 0.3f, zb - 0.3f, (k + 1) / 4f), zm = (zp + zn) * 0.5f;
                        Rope(f, new Vector3(x0 + sx, 0.95f, zp), new Vector3(x0 + sx, 0.78f, zm), 0.018f, "RailRope");
                        Rope(f, new Vector3(x0 + sx, 0.78f, zm), new Vector3(x0 + sx, 0.95f, zn), 0.018f, "RailRope");
                    }
                }

                Rope(f, new Vector3(x0 + sx * 0.93f, 0.35f, zf + 0.6f), new Vector3(x0 + sx * 1.12f, -0.55f, zf - 1.8f), 0.03f, "DecorMooringRope");
                Rope(f, new Vector3(x0 + sx * 0.93f, 0.35f, zf + 0.6f), new Vector3(x0 + sx * 1.04f, -0.6f, zf + 1.6f), 0.025f, "DecorMooringRope");
            }

            HangingLantern(f, new Vector3(x0 + 6.7f, 1.55f, zf + 0.3f), 0.45f, false);
            Post(f, "LanternPost", new Vector3(x0 + 6.7f, 0.85f, zf + 0.3f), 0.09f, 1.5f, _bark);
            Put("Own_Prop_Bollard", new Vector3(x0 - 5.4f, 0.1f, zf + 0.5f), 40f, 0.9f);
            Put("Own_Prop_Bollard", new Vector3(x0 + 5.4f, 0.1f, zf + 0.5f), 200f, 0.9f);
            for (int k = 0; k < 4; k++) Put("Own_Prop_Plank", new Vector3(x0 - 4f + k * 2.3f, 0.13f + k * 0.003f, zb - 1.2f - 0.9f * (k % 3)), 90f + (k * 37 % 11) - 5f);

            // pier nose
            float nose = RiverRide.PierNoseZ, cx = RiverRide.LandX;
            // nothing solid where the raft lands (DockX = cx - 8, the raft is 8 m wide and may arrive skewed): pilings there held it off the pier and stopped the bus driving off
            for (int k = 0; k <= 5; k++)
                Put("Own_Prop_Piling", new Vector3(cx + k * 3f, -2.2f - (k & 1) * 0.15f, nose + 0.4f), k * 47f, 0.95f + 0.1f * ((k + 5) % 3));
            foreach (float sx in new[] { 7.5f, 15f })
            {
                Put("Own_Prop_Bollard", new Vector3(cx + sx, 0.02f, nose - 0.7f), sx * 17f);
                Put("Own_Prop_Cleat", new Vector3(cx + sx + 1.8f, 0.02f, nose - 0.5f), 90f);
            }
        }

    }
}
