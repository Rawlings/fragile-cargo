using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// The look of the greybox levels: soft cascaded shadows, SSAO, a procedural sky with haze, a filmic colour grade (ACES, bloom,
    /// cool shadows / warm highlights, a faint vignette) and glossier materials. Everything here is an asset or a scene object the scene
    /// builders create, so the look is regenerated with the scenes and nothing at runtime depends on this class.
    /// Tuned for open daylight.
    /// </summary>
    internal static class VisualSetup
    {
        private const string PipelinePath = "Assets/_Project/Settings/FragileCargo_URP.asset";
        private const string RendererPath = "Assets/_Project/Settings/FragileCargo_URP_Renderer.asset";
        private const string AmazonGradePath = "Assets/_Project/Settings/FragileCargo_Grade.asset";
        // one grade asset PER LEVEL: before, both builders wrote the single tracked asset and the last build won
        private static string GradePath => Desert ? "Assets/_Project/Settings/FragileCargo_Grade_Desert.asset" : AmazonGradePath;
        private const string SkyPath = "Assets/_Project/Art/Materials/Sky_Day.mat";

        private const string SkyTexturePath = "Assets/_Project/Art/Sky/Sky_Morning_v9.png";
        /// <summary>True while building the desert scene: blue sky, sandy bounce light, higher sun, thinner haze, its own sky texture and material.</summary>
        internal static bool Desert;
        private static Quaternion SunRotation => Desert ? Quaternion.Euler(21f, 28f, 0f) : Quaternion.Euler(27f, 22f, 0f);
        private static string SkyTexPath => Desert ? "Assets/_Project/Art/Sky/Sky_Desert_v2.png" : SkyTexturePath;
        private static string SkyMatPath => Desert ? "Assets/_Project/Art/Materials/Sky_Desert.mat" : SkyPath;
        private static Color HazeNow => Desert ? new Color(0.84f, 0.80f, 0.74f) : HazeColour;
        /// <summary>Haze colour: the fog colour AND the sky's horizon colour, so distant jungle fades into the sky with no band.</summary>
        internal static readonly Color HazeColour = new Color(0.78f, 0.82f, 0.72f);
        internal const float FogDensity = 0.0011f; // distance fog; the Atmosphere pass adds height fog + sun scatter on top
        private static readonly Color Haze = HazeColour;

        /// <summary>Pipeline asset + renderer features. Safe to run repeatedly.</summary>
        internal static void ConfigurePipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline != null)
            {
                var so = new SerializedObject(pipeline);
                so.FindProperty("m_MSAA").intValue = 4;
                so.FindProperty("m_ShadowDistance").floatValue = 150f;
                so.FindProperty("m_ShadowCascadeCount").intValue = 4;
                so.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.07f, 0.2f, 0.5f);
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.FindProperty("m_SoftShadowQuality").intValue = 1;
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
                so.FindProperty("m_CascadeBorder").floatValue = 0.15f; // gentler cascade blend: no visible seam on the track
                so.FindProperty("m_ReflectionProbeBlending").boolValue = true; // probes (and the sky default) blend instead of popping
                so.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipeline);
            }

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer != null) TuneSsao(renderer);
            if (renderer != null) EnsureAtmospherePass(renderer);
            if (renderer != null && !renderer.rendererFeatures.Any(f => f is ScreenSpaceAmbientOcclusion))
            {
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
                var so = new SerializedObject(renderer);
                SerializedProperty features = so.FindProperty("m_RendererFeatures");
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(renderer);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>Contact shadows in the undergrowth and under the car: a wider, softer radius at half resolution (cheaper than the default).</summary>
        private static void TuneSsao(UniversalRendererData renderer)
        {
            ScreenSpaceAmbientOcclusion ssao = renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
            if (ssao == null) return;
            var so = new SerializedObject(ssao);
            SerializedProperty st = so.FindProperty("m_Settings");
            st.FindPropertyRelative("Downsample").boolValue = true;
            st.FindPropertyRelative("Intensity").floatValue = 2.6f;
            st.FindPropertyRelative("Radius").floatValue = 0.08f;
            st.FindPropertyRelative("DirectLightingStrength").floatValue = 0.15f;
            st.FindPropertyRelative("Falloff").floatValue = 60f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ssao);
        }

        /// <summary>Atmosphere.mat is shared by both levels (last scene build wins); this untracked marker records which level wrote it so the player builders can refuse a mismatch.</summary>
        internal const string AtmosphereMarkerPath = "Library/FragileCargo/atmosphere_level.txt";
        private static void WriteAtmosphereMarker(string level)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AtmosphereMarkerPath));
            File.WriteAllText(AtmosphereMarkerPath, level);
        }

        /// <summary>Fails the player build loudly if Atmosphere.mat was last written by the other level's scene build. No marker (fresh clone) = warn and proceed.</summary>
        internal static bool AtmosphereMatchesLevel(string level)
        {
            var verdict = FragileCargo.Core.Build.AtmosphereMarker.Judge(File.Exists(AtmosphereMarkerPath) ? File.ReadAllText(AtmosphereMarkerPath) : null, level);
            if (verdict == FragileCargo.Core.Build.AtmosphereVerdict.Missing) { Debug.LogWarning("[FragileCargo] ATMOSPHERE GUARD: no marker (" + AtmosphereMarkerPath + "); cannot verify Atmosphere.mat matches the " + level.ToUpperInvariant() + " level, building anyway."); return true; }
            if (verdict == FragileCargo.Core.Build.AtmosphereVerdict.Match) return true;
            string written = File.ReadAllText(AtmosphereMarkerPath).Trim();
            Debug.LogError("[FragileCargo] ATMOSPHERE GUARD FAILED: Atmosphere.mat was last written by the " + written.ToUpperInvariant() + " scene build; rebuild the " + level.ToUpperInvariant() + " scene first (python3 Tools/go.py for Amazon, Tools/make_playtest.py --desert --desert-scene for desert).");
            return false;
        }

        /// <summary>Height fog + sun-side haze + light shafts as one full-screen pass (see Art/Atmosphere/Atmosphere.shader). No-op if the shader is missing.</summary>
        private static void EnsureAtmospherePass(UniversalRendererData renderer)
        {
            Shader shader = Shader.Find("Hidden/FragileCargo/Atmosphere");
            if (shader == null) return;
            const string matPath = "Assets/_Project/Art/Atmosphere/Atmosphere.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = shader;
            mat.SetColor("_HazeColor", Desert ? new Color(0.80f, 0.78f, 0.78f) : new Color(0.72f, 0.83f, 0.88f)); // desert: blue-white haze (the Amazon haze is green-grey and tinted the whole sand frame green)
            if (mat.HasProperty("_RidgeTint")) { mat.SetColor("_RidgeTint", Desert ? new Color(0.86f, 0.66f, 0.48f) : new Color(0.78f, 0.84f, 0.86f)); mat.SetFloat("_RidgeMix", Desert ? 1.7f : 1.9f); mat.SetFloat("_RidgeGrain", Desert ? 0.05f : 0.16f); }   // GROUNDFIX: the far ridges were forest green in the desert
            if (mat.HasProperty("_RidgeMode")) { mat.SetFloat("_RidgeMode", Desert ? 1f : 0f); mat.SetFloat("_GroundY", 5f); }   // BACKDROP: desert gets the mesa-silhouette backdrop
            if (mat.HasProperty("_Aerial")) mat.SetFloat("_Aerial", Desert ? 1f : 1f);
            if (mat.HasProperty("_AerialK")) { mat.SetFloat("_AerialK", Desert ? 0.0015f : 0.0011f); mat.SetFloat("_AerialH", Desert ? 0.022f : 0.011f); mat.SetFloat("_AerialRefY", Desert ? 62f : 20f); mat.SetFloat("_AerialDust", Desert ? 0.3f : 0f); }   // DESERTHAZE: dune troughs denser than crests, slow dust clumps   // FOGS: Amazon aerial perspective (far = paler, bluer, desaturated)
            mat.SetFloat("_Glow", Desert ? 0.10f : 0.45f);   // GRADE: 0.25 -> 0.10, the sun flare washed the top-centre of every frame
            mat.SetFloat("_Wet", Desert ? 0f : 0.35f);
            mat.SetFloat("_Lift", Desert ? 0f : 0.03f);
            if (Desert) { mat.SetFloat("_FogDensity", 0.0019f); mat.SetFloat("_FogFalloff", 0.014f); mat.SetFloat("_SunScatter", 0.32f); mat.SetFloat("_Shafts", 0.08f); }
            else { mat.SetFloat("_FogDensity", 0.0028f); mat.SetFloat("_FogFalloff", 0.017f); mat.SetFloat("_SunScatter", 0.85f); mat.SetFloat("_Shafts", 0.55f); }
            EditorUtility.SetDirty(mat);
            WriteAtmosphereMarker(Desert ? "desert" : "amazon");

            FullScreenPassRendererFeature feature = renderer.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f => f.name == "AtmospherePass");
            bool created = feature == null;
            if (created)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "AtmospherePass";
                AssetDatabase.AddObjectToAsset(feature, renderer);
            }

            feature.passMaterial = mat;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.Depth;
            EditorUtility.SetDirty(feature);
            if (created)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
                var so = new SerializedObject(renderer);
                SerializedProperty features = so.FindProperty("m_RendererFeatures");
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(renderer);
        }

        /// <summary>Sun, ambient, fog, sky, post-processing volume and the camera flag for the open scene.</summary>
        internal static void ApplyToScene(Camera camera)
        {
            ConfigurePipeline();

            Light sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            if (sun != null)
            {
                sun.color = Desert ? new Color(1f, 0.90f, 0.76f) : new Color(1f, 0.9f, 0.76f);
                sun.intensity = Desert ? 1.9f : 1.8f;   // GRADE: 2.2 -> 1.9 (late-morning sun, no clipped sand)
                sun.transform.rotation = SunRotation;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = Desert ? 0.88f : 0.94f;
                sun.shadowBias = Desert ? 0.12f : 0.08f;
                sun.shadowNormalBias = Desert ? 1.2f : 0.8f;
                RenderSettings.sun = sun;
                if (!Desert) ApplyCanopyCookie(sun);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            if (Desert) AddDesertAtmosphere();
            RenderSettings.ambientSkyColor = Desert ? new Color(0.40f, 0.58f, 0.92f) : new Color(0.62f, 0.74f, 0.88f); // blue sky fill: shade reads cool against the warm sun
            RenderSettings.ambientEquatorColor = Desert ? new Color(0.62f, 0.60f, 0.56f) : new Color(0.66f, 0.76f, 0.52f); // green bounce from the canopy
            RenderSettings.ambientGroundColor = Desert ? new Color(0.50f, 0.42f, 0.34f) : new Color(0.42f, 0.36f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = HazeNow;
            RenderSettings.fogDensity = Desert ? 0.0009f : FogDensity;
            RenderSettings.skybox = Sky();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; // paint, glass and water reflect the real sky + sun
            RenderSettings.defaultReflectionResolution = 256;
            RenderSettings.reflectionBounces = 1;
            RenderSettings.reflectionIntensity = 1.1f;
            DynamicGI.UpdateEnvironment();

            var volumeGo = new GameObject("Grade");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Grade();

            if (camera != null)
            {
                camera.allowHDR = true;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camera.GetUniversalAdditionalCameraData().antialiasingQuality = AntialiasingQuality.High;
            }
        }

        /// <summary>REALISM3: dust motes, shaft cards, blown sand, heat shimmer, dust-storm wall and a few dust devils beside the route (runtime component; visual only).</summary>
        private static void AddDesertAtmosphere()
        {
            if (Object.FindFirstObjectByType<FragileCargo.Game.Art.DesertAtmosphere>() != null) return;
            new GameObject("DesertZoneGrade").AddComponent<FragileCargo.Game.Art.DesertZoneGrade>();   // GRADE: per-zone light by route arc
            var go = new GameObject("DesertAtmosphere");
            var pos = new System.Collections.Generic.List<Vector3>();
            var tr = FragileCargo.Core.Level.DesertLayout.Track; int sc = FragileCargo.Core.Level.DesertLayout.SpiralCount;
            foreach (int k in new[] { sc + 150, sc + 330, sc + 560 })
            {
                if (k + 3 >= tr.Length) continue;
                Vector2 d = (tr[k + 3] - tr[k]).normalized, side = new Vector2(-d.y, d.x) * 85f;
                pos.Add(new Vector3(tr[k].x + side.x, 0f, tr[k].y + side.y));
            }
            var so = new SerializedObject(go.AddComponent<FragileCargo.Game.Art.DesertAtmosphere>());
            var prop = so.FindProperty("_devilPositions"); prop.arraySize = pos.Count;
            for (int i = 0; i < pos.Count; i++) prop.GetArrayElementAtIndex(i).vector3Value = pos[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            AddHorizonRing();
        }

        private const string RingFbx = "Assets/_Project/Art/Own/Desert/Own_Desert_HorizonRing.fbx", RingMat = "Assets/_Project/Art/Atmosphere/HorizonRing.mat";

        /// <summary>HORIZON2: distant ranges as real geometry (Blender: Tools/blender/props_horizon.py) replacing the shader's painted mesa layers.</summary>
        private static void AddHorizonRing()
        {
            Mesh mesh = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(RingFbx)) if (o is Mesh m) { mesh = m; break; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RingMat);
            if (mat == null)
            {
                var sh = Shader.Find("FragileCargo/HorizonRing");
                if (sh == null) return;
                mat = new Material(sh) { name = "HorizonRing" };
                AssetDatabase.CreateAsset(mat, RingMat);
            }
            if (mesh == null) { Debug.LogWarning("HorizonRing mesh missing: " + RingFbx); return; }
            var go = new GameObject("HorizonRing");
            var so = new SerializedObject(go.AddComponent<FragileCargo.Game.Art.HorizonRing>());
            so.FindProperty("_mesh").objectReferenceValue = mesh; so.FindProperty("_material").objectReferenceValue = mat;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const string CookiePath = "Assets/_Project/Art/Sky/CanopyDapple_v1.png";

        /// <summary>Amazon only: a tiling leaf-gap cookie on the sun so the track and ground read as dappled sun patches with cooler shade between. World-fixed (no flicker), soft edged.</summary>
        private static void ApplyCanopyCookie(Light sun)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CookiePath);
            if (tex == null)
            {
                const int n = 512;
                Directory.CreateDirectory(Path.GetDirectoryName(CookiePath));
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n;
                        float a = TileFbm(u, v, 5f, 5f, n), b = TileFbm(u + 0.37f, v + 0.61f, 11f, 11f, n);
                        float f = a * 0.7f + b * 0.3f;
                        float light = SS(0.40f, 0.56f, f);
                        byte g = (byte)Mathf.RoundToInt(255f * (0.30f + 0.70f * light));
                        px[y * n + x] = new Color32(g, g, g, g);
                    }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                t.SetPixels32(px);
                File.WriteAllBytes(CookiePath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(CookiePath, ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(CookiePath);
                imp.textureType = TextureImporterType.Cookie;
                imp.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CookiePath);
            }

            sun.cookie = tex;
            sun.cookieSize = 22f;
            var data = sun.GetUniversalAdditionalLightData();
            data.lightCookieSize = new Vector2(22f, 22f);
            data.lightCookieOffset = Vector2.zero;
            sun.intensity *= 1.0f;
        }

        // Periodic fbm: Perlin sampled on a torus by blending four wrapped samples.
        private static float TileFbm(float u, float v, float fx, float fy, int n)
        {
            float sum = 0f, amp = 0.55f;
            for (int i = 0; i < 4; i++)
            {
                float f = Mathf.Pow(2f, i);
                float px = u * fx * f, py = v * fy * f, w = fx * f, h = fy * f;
                float n00 = Mathf.PerlinNoise(px + i * 13f, py + i * 7f), n10 = Mathf.PerlinNoise(px - w + i * 13f, py + i * 7f);
                float n01 = Mathf.PerlinNoise(px + i * 13f, py - h + i * 7f), n11 = Mathf.PerlinNoise(px - w + i * 13f, py - h + i * 7f);
                float nx0 = Mathf.Lerp(n00, n10, u), nx1 = Mathf.Lerp(n01, n11, u);
                sum += Mathf.Lerp(nx0, nx1, v) * amp;
                amp *= 0.5f;
            }
            return sum;
        }

        /// <summary>REALISM2: Poly Haven CC0 HDRI (syferfontein_18d_clear_puresky, sun at 18.4 deg elevation, u=0.5996) rotated so its sun disc sits under our directional light.</summary>
        private const float HdriRotation = 82f;
        private static Texture2D DesertHdri()
        {
            const string path = "Assets/_Project/Art/Sky/Sky_Desert_HDRI.hdr";
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.wrapMode != TextureWrapMode.Clamp || imp.mipmapEnabled)) { imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = false; imp.maxTextureSize = 2048; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Sky()
        {
            Texture2D tex = Desert ? DesertHdri() ?? SkyTexture() : SkyTexture();
            bool hdri = Desert && tex != null && tex.name == "Sky_Desert_HDRI";
            var material = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            Shader panoramic = Shader.Find("Skybox/Panoramic");
            if (material == null)
            {
                material = new Material(panoramic);
                AssetDatabase.CreateAsset(material, SkyMatPath);
            }

            material.shader = panoramic;
            material.SetTexture("_MainTex", tex);
            material.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            material.SetFloat("_Exposure", hdri ? 0.68f : 1.0f);   // GRADE: 0.95 -> 0.82 (sun disc less blown)
            material.SetFloat("_Rotation", hdri ? HdriRotation : 0f);
            material.SetFloat("_Mapping", 1f);
            material.SetFloat("_ImageType", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static float Fbm(float x, float y)
        {
            float sum = 0f, amp = 0.55f;
            for (int i = 0; i < 5; i++) { sum += Mathf.PerlinNoise(x, y) * amp; x = x * 2.03f + 17.1f; y = y * 2.03f + 5.7f; amp *= 0.5f; }
            return sum;
        }

        /// <summary>Equirectangular morning sky: horizon in exactly the fog colour, soft blue zenith, warm sun glow in the sun's real direction, soft cumulus. Generated once and cached.</summary>
        private static float SS(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D SkyTexture()
        {
            string texPath = SkyTexPath;
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;
            Color haze = HazeNow;
            float c0 = Desert ? 0.52f : 0.43f, c1 = Desert ? 0.68f : 0.6f; // desert: fewer, smaller clouds
            const int w = 1536, h = 768;
            Directory.CreateDirectory(Path.GetDirectoryName(texPath));
            Vector3 toSun = -(SunRotation * Vector3.forward);
            var px = new Color32[w * h];
            Color zenith = new Color(0.15f, 0.34f, 0.74f), mid = new Color(0.38f, 0.60f, 0.88f), low = new Color(0.78f, 0.84f, 0.88f);
            if (Desert) { zenith = new Color(0.10f, 0.32f, 0.78f); mid = new Color(0.30f, 0.58f, 0.92f); low = new Color(0.60f, 0.78f, 0.95f); }
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float lat = (1f - v) * Mathf.PI; // 0 = straight up
                float dy = Mathf.Cos(lat), ring = Mathf.Sin(lat);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float lon = (0.5f - u) * 2f * Mathf.PI;
                    Vector3 dir = new Vector3(ring * Mathf.Cos(lon), dy, ring * Mathf.Sin(lon));
                    Color c;
                    if (dy <= 0f) c = haze;
                    else
                    {
                        float y01 = Mathf.Clamp01(dy);
                        Color sky = Color.Lerp(low, mid, Mathf.SmoothStep(0f, 1f, y01 / 0.3f));
                        sky = Color.Lerp(sky, zenith, Mathf.SmoothStep(0f, 1f, (y01 - 0.25f) / 0.75f));
                        c = Color.Lerp(haze, sky, Mathf.SmoothStep(0f, 1f, y01 / 0.14f));

                        // Billowy cumulus on a projected plane: domain-warped fbm, shaped to have flat bases + puffy tops, shaded by marching toward the sun
                        // (self-shadow) with a bright silver rim; plus a thin high cirrus veil. Fades into the haze at the horizon.
                        float px0 = dir.x / (dy + 0.14f), pz0 = dir.z / (dy + 0.14f);
                        float wx = Fbm(px0 * 0.35f + 40f, pz0 * 0.35f + 11f) * 0.9f, wz = Fbm(px0 * 0.35f + 7f, pz0 * 0.35f + 93f) * 0.9f;
                        float d = Fbm(px0 * 0.85f + wx + 3f, pz0 * 0.85f + wz + 9f);
                        float dens = SS(c0, c1, d);
                        float cover = SS(0.02f, 0.14f, dy);
                        float cloud = Mathf.Clamp01(dens * cover * 0.95f);
                        float shade = 0f;
                        for (int k = 1; k <= 4; k++)
                        {
                            float ds = Fbm(px0 * 0.85f + wx + 3f + toSun.x * 0.035f * k, pz0 * 0.85f + wz + 9f + toSun.z * 0.035f * k);
                            shade += SS(c0, c1, ds);
                        }

                        shade = Mathf.Clamp01(shade * 0.25f); // 0 = sun-facing edge, 1 = buried in cloud
                        float rim = Mathf.Clamp01(1f - dens * 1.6f) * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(dir, toSun)) * 0.5f + 0.5f, 3f);
                        Color lit = new Color(1.0f, 0.95f, 0.84f), dark = new Color(0.40f, 0.50f, 0.66f);
                        Color cloudCol = Color.Lerp(lit, dark, shade * 0.95f) + new Color(1f, 0.85f, 0.6f) * rim * 0.6f;
                        float cirrus = SS(0.55f, 0.8f, Fbm(dir.x / (dy + 0.3f) * 0.9f + 70f, dir.z / (dy + 0.3f) * 3.2f + 5f)) * SS(0.08f, 0.4f, dy) * 0.22f;
                        c = Color.Lerp(c, new Color(0.96f, 0.96f, 0.95f), cirrus);
                        c = Color.Lerp(c, cloudCol, cloud);
                    }

                    float sd = Mathf.Max(0f, Vector3.Dot(dir, toSun));
                    c += new Color(1.0f, 0.74f, 0.44f) * (Mathf.Pow(sd, 36f) * 0.6f + Mathf.Pow(sd, 5f) * 0.14f) + new Color(1f, 0.97f, 0.88f) * SS(0.99965f, 0.99985f, sd) * 2f; // glow + crisp sun disc
                    px[y * w + x] = c;
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static VolumeProfile Grade()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GradePath);
            if (existing != null) AssetDatabase.DeleteAsset(GradePath); // regenerate so retuning here always lands

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, GradePath);

            T Add<T>() where T : VolumeComponent
            {
                var component = profile.Add<T>(true);
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }

            Add<Tonemapping>().mode.Override(TonemappingMode.ACES);

            var colour = Add<ColorAdjustments>();
            colour.postExposure.Override(Desert ? -0.04f : -0.05f);
            colour.contrast.Override(Desert ? 30f : 34f);
            colour.saturation.Override(Desert ? -10f : 10f); // desert: pull the sand out of Mars-orange toward Sahara (GRADE: -6 -> -10, zone table adds more)
            colour.colorFilter.Override(Desert ? new Color(1f, 0.97f, 0.93f) : new Color(0.97f, 1f, 0.97f));

            var balance = Add<WhiteBalance>();
            balance.temperature.Override(Desert ? 6f : 7f);
            balance.tint.Override(Desert ? 0f : -2f); // humid green-magenta lean

            // Cool shadows, warm highlights: daylight and shade read as different light.
            var split = Add<ShadowsMidtonesHighlights>();
            split.shadows.Override(Desert ? new Vector4(0.80f, 0.92f, 1.06f, -0.05f) : new Vector4(0.88f, 0.98f, 1.0f, -0.06f));   // desert: shade is blue-violet, not brown
            split.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            split.highlights.Override(Desert ? new Vector4(1.02f, 1.0f, 0.95f, -0.08f) : new Vector4(1.03f, 1.0f, 0.93f, -0.04f));

            var bloom = Add<Bloom>();
            bloom.threshold.Override(Desert ? 2.6f : 1.2f);
            bloom.intensity.Override(Desert ? 0.16f : 0.32f);
            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(40f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.97f, 0.9f));

            var vignette = Add<Vignette>();
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.6f);

            var aberration = Add<ChromaticAberration>(); // a whisper of lens fringing at the screen edge: reads as optics, not a render
            aberration.intensity.Override(0.06f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>Surface properties by material name: glossy paint, dull rubber, wet water. Run after the materials exist.</summary>
        internal static void RetuneMaterials()
        {
            Tune("Greybox_Body", 0.7f, 0.25f);      // painted metal
            Tune("Greybox_Wheel", 0.3f, 0f);
            Tune("Greybox_Ground", 0.08f, 0f);
            TintAsset("Greybox_Ground", new Color(0.27f, 0.38f, 0.19f)); // grass, to sit with the vendor landscape
            Tune("Greybox_Obstacle", 0.25f, 0f);
            Tune("Greybox_Support", 0.5f, 0f);

            Material water = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Greybox_Water.mat");
            if (water != null)
            {
                water.SetColor("_BaseColor", new Color(0.10f, 0.38f, 0.52f, 0.82f));
                water.SetFloat("_Smoothness", 0.96f);
                water.SetFloat("_Metallic", 0f);
                water.SetFloat("_Surface", 1f);
                water.SetFloat("_Blend", 0f);
                water.SetFloat("_ZWrite", 0f);
                water.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                water.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                water.SetOverrideTag("RenderType", "Transparent");
                water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                water.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(water);
            }

            AssetDatabase.SaveAssets();
        }

        private static void TintAsset(string name, Color colour)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/" + name + ".mat");
            if (material == null) return;
            material.SetColor("_BaseColor", colour);
            EditorUtility.SetDirty(material);
        }

        private static void Tune(string name, float smoothness, float metallic)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/" + name + ".mat");
            if (material == null) return;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(material);
        }
    }
}
