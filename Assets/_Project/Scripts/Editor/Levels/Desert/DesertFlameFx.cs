using System.IO;
using FragileCargo.Game.Art;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// SUMMITFX: the brazier fire. Four camera-facing flame cards (shader FragileCargo/FlameCard: procedural teardrop mask + two scrolling noise octaves, generated here), a few drifting
    /// embers, and one flickering point light (FireFlicker, no shadows). No modelled flame (the old cone read as candy corn). Textures and materials are written once into Art/Desert.
    /// </summary>
    internal static class DesertFlameFx
    {
        private const string Dir = "Assets/_Project/Art/Desert/";
        private static Material[] _cards;
        private static Material _ember;

        private static Texture2D Png(string file, int w, int h, System.Func<float, float, float> f, bool clamp)
        {
            string path = Dir + file;
            if (!File.Exists(path))
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { float v = Mathf.Clamp01(f((i + 0.5f) / w, (j + 0.5f) / h)); t.SetPixel(i, j, new Color(v, v, v, v)); }
                File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.sRGBTexture = false; imp.mipmapEnabled = false; imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.alphaSource = TextureImporterAlphaSource.None; imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>GLSL-style smoothstep (Mathf.SmoothStep is a different function: it interpolates between from and to).</summary>
        private static float Sm(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / Mathf.Max(1e-5f, e1 - e0)); return t * t * (3f - 2f * t); }

        /// <summary>Rewrites the generated textures in place (GUID kept, so built scenes stay valid); dev tool for tuning the look without a scene rebuild.</summary>
        internal static void Regenerate() { File.Delete(Dir + "Summit_FlameMask.png"); Mask(); File.Delete(Dir + "Summit_FlameNoise.png"); Noise(); }

        private static float Hash(int x, int y, int p) { uint h = (uint)(((x % p + p) % p) * 73856093) ^ (uint)(((y % p + p) % p) * 19349663) ^ 0x9E3779B9u; h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; return (h & 0xFFFF) / 65535f; }

        /// <summary>Tileable value noise at one octave: cells x cells lattice, smooth interpolation, wraps seamlessly.</summary>
        private static float Value(float u, float v, int cells)
        {
            float x = u * cells, y = v * cells; int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, cells), Hash(xi + 1, yi, cells), fx), Mathf.Lerp(Hash(xi, yi + 1, cells), Hash(xi + 1, yi + 1, cells), fx), fy);
        }

        private static Texture2D Noise() => Png("Summit_FlameNoise.png", 128, 128, (u, v) => Value(u, v, 4) * 0.5f + Value(u, v, 8) * 0.3f + Value(u, v, 16) * 0.2f, false);

        /// <summary>Teardrop: wide soft base, narrowing to a tip; v = 0 at the bottom of the card.</summary>
        private static Texture2D Mask() => Png("Summit_FlameMask.png", 96, 192, (u, v) =>
        {
            float w = 0.40f * Mathf.Pow(Mathf.Max(0f, 1f - v), 0.85f) * (0.45f + 0.55f * Sm(0f, 0.16f, v));
            float d = Mathf.Abs(u - 0.5f);
            float body = 1f - Sm(w * 0.35f, Mathf.Max(w, 0.001f), d);
            return body * Sm(0f, 0.05f, v) * (1f - Sm(0.9f, 1f, v));
        }, true);

        private static Material CardMat(int i, Texture2D mask, Texture2D noise)
        {
            string path = Dir + "Summit_FlameCard" + i + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("FragileCargo/FlameCard")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("FragileCargo/FlameCard");
            m.SetTexture("_Mask", mask); m.SetTexture("_Noise", noise);
            m.SetFloat("_Seed", 0.17f + i * 0.29f); m.SetFloat("_Speed", 0.75f + i * 0.22f); m.SetFloat("_Intensity", i == 3 ? 1.2f : 1.4f);
            m.renderQueue = 3010 + i;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material EmberMat()
        {
            string path = Dir + "Summit_Ember.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            return m;
        }

        /// <summary>Adds the fire to a brazier bowl: <paramref name="localPos"/> is the bowl's coal bed in the brazier's local space.</summary>
        internal static void Add(Transform parent, Vector3 localPos)
        {
            if (_cards == null)
            {
                Texture2D mask = Mask(), noise = Noise();
                _cards = new Material[4]; for (int i = 0; i < 4; i++) _cards[i] = CardMat(i, mask, noise);
                _ember = EmberMat();
                AssetDatabase.SaveAssets();
            }

            var fire = new GameObject("Fire"); fire.transform.SetParent(parent, false); fire.transform.localPosition = localPos;
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            // width, height (model metres, the parent's 1.1 scale applies), offset
            (float w, float h, Vector3 off)[] cards = { (0.95f, 1.55f, new Vector3(0f, 0f, 0f)), (0.75f, 1.15f, new Vector3(0.13f, 0.02f, 0.07f)), (0.70f, 1.30f, new Vector3(-0.12f, 0.02f, -0.09f)), (0.50f, 0.75f, new Vector3(0.02f, 0f, 0.15f)) };
            for (int i = 0; i < cards.Length; i++)
            {
                var c = new GameObject("FlameCard" + i); c.transform.SetParent(fire.transform, false);
                c.transform.localPosition = cards[i].off; c.transform.localScale = new Vector3(cards[i].w, cards[i].h, 1f);
                c.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = c.AddComponent<MeshRenderer>(); r.sharedMaterial = _cards[i];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }

            AddEmbers(fire.transform);

            var lg = new GameObject("BrazierLight"); lg.transform.SetParent(fire.transform, false); lg.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 11f; l.intensity = 1.9f; l.color = new Color(1f, 0.62f, 0.28f); l.shadows = LightShadows.None;
            var fl = lg.AddComponent<FireFlicker>(); var so = new SerializedObject(fl);
            so.FindProperty("_light").objectReferenceValue = l; so.FindProperty("_baseIntensity").floatValue = 1.9f; so.FindProperty("_amount").floatValue = 0.3f; so.FindProperty("_speed").floatValue = 7f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddEmbers(Transform parent)
        {
            var eg = new GameObject("Embers"); eg.transform.SetParent(parent, false); eg.transform.localPosition = new Vector3(0f, 0.1f, 0f); eg.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var es = eg.AddComponent<ParticleSystem>(); es.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var em2 = es.main; em2.loop = true; em2.playOnAwake = true; em2.prewarm = true; em2.maxParticles = 16; em2.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f); em2.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.0f);
            em2.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); em2.gravityModifier = -0.05f; em2.simulationSpace = ParticleSystemSimulationSpace.World; em2.startColor = new Color(1f, 0.6f, 0.2f, 1f);
            var ee = es.emission; ee.rateOverTime = 6f;
            var esh = es.shape; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 20f; esh.radius = 0.2f;
            var no = es.noise; no.enabled = true; no.strength = 0.7f; no.frequency = 0.6f;
            var ec = es.colorOverLifetime; ec.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.75f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ec.color = g;
            var er = eg.GetComponent<ParticleSystemRenderer>(); er.renderMode = ParticleSystemRenderMode.Billboard; er.sharedMaterial = _ember; er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; er.receiveShadows = false;
            es.Play(true);
        }
    }
}
