using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game
{
    /// <summary>
    /// Jungle air: slow drifting dust/mist puffs and tiny sun-lit pollen/insect specks in a volume that follows the active camera. Two world-space
    /// particle systems (no colliders, no shadows, soft-dot texture built in code). Cheap: ~150 mist + ~120 specks alive. Presentation only.
    /// </summary>
    public sealed class AirMotes : MonoBehaviour
    {
        private Transform _cam;
        private float _nextFind;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var go = new GameObject("AirMotes");
            DontDestroyOnLoad(go);
            go.AddComponent<AirMotes>().Build();
        }

        private void Build()
        {
            // our own Resources shader: the URP particle shader renders OPAQUE squares when its blend state is not set up (editor) and is stripped from players
            Shader shader = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Texture2D dot = SoftDot();
            var mist = new Material(shader) { name = "Mist (runtime)", mainTexture = dot };
            mist.renderQueue = 3000;
            var spark = new Material(shader) { name = "Motes (runtime)", mainTexture = dot };
            spark.SetFloat("_DstBlend", (float)BlendMode.One); spark.renderQueue = 3001; // additive: warm specks catch the sun
            MakeSystem("Mist", mist, 150, new Vector3(46f, 7f, 46f), 9f, 14f, 2.2f, 5.0f, new Color(0.86f, 0.9f, 0.8f, 0.11f), 0.25f, 0.12f);
            MakeSystem("Motes", spark, 120, new Vector3(24f, 8f, 24f), 7f, 12f, 0.025f, 0.06f, new Color(1f, 0.9f, 0.6f, 0.7f), 0.5f, 0.35f);
        }

        private void MakeSystem(string name, Material mat, int count, Vector3 box, float lifeMin, float lifeMax, float sizeMin, float sizeMax, Color c, float speed, float noise)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = true; m.playOnAwake = false; m.prewarm = true;
            m.simulationSpace = ParticleSystemSimulationSpace.Local; // the box follows the camera; motes are re-seeded as it moves
            m.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
            m.startColor = c;
            m.maxParticles = count;
            m.gravityModifier = 0f;
            ParticleSystem.EmissionModule e = ps.emission;
            e.rateOverTime = count / ((lifeMin + lifeMax) * 0.5f);
            ParticleSystem.ShapeModule s = ps.shape;
            s.shapeType = ParticleSystemShapeType.Box; s.scale = box; s.position = new Vector3(0f, -box.y * 0.2f, 0f);
            ParticleSystem.NoiseModule n = ps.noise;
            n.enabled = true; n.strength = noise; n.frequency = 0.35f; n.scrollSpeed = 0.2f; n.quality = ParticleSystemNoiseQuality.Low;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        private static Texture2D SoftDot()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "MoteDot" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }

            tex.Apply(false, true);
            return tex;
        }

        private void LateUpdate()
        {
            if (_cam == null)
            {
                if (Time.unscaledTime < _nextFind) return;
                _nextFind = Time.unscaledTime + 1f;
                Camera c = Camera.main;
                if (c == null) return;
                _cam = c.transform;
            }

            transform.position = _cam.position + _cam.forward * 10f;
        }
    }
}
