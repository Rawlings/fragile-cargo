using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game
{
    /// <summary>
    /// The light of the day follows route progress: mid-morning at Base Camp, golden hour in the later route, deep-blue dusk at the harbour
    /// (data: <see cref="DayCycleConfig"/>). Progress is the local car's track arc, sampled 4x a second and applied only when it moved; sun, ambient, fog,
    /// sky and the Atmosphere haze all follow one <see cref="DayKey"/> so the post grade stays untouched. At dusk camps get fireflies and a warm lantern
    /// glow so they stay readable. Stock headlights are always on; the lamp bar (VehicleMountVisuals) gives the big cone. Presentation only.
    /// </summary>
    public sealed partial class DayCycle : MonoBehaviour
    {
        private static DayCycle _instance;
        private static readonly int HazeTint = Shader.PropertyToID("_FcHaze");
        private static readonly int HazeMix = Shader.PropertyToID("_FcDusk");

        private Light _sun;
        private float _sunYaw;
        private Material _sky;
        private float _baseFog, _lastFog = -1f, _baseReflection;
        private Transform _car;
        private float _nextPoll, _shown = -1f, _target;
        private float _debugArc = -1f;
        private float _lastNight = -1f;
        private Camp[] _camps;
        private Transform _cam;

        private sealed class Camp
        {
            public Vector3 Pos;
            public ParticleSystem Flies;
            public Light Lantern;
        }

        /// <summary>Dev stills: pin the light to this track arc (m) regardless of where the car is. Negative = follow the car.</summary>
        public static void SetDebugArc(float arc)
        {
            if (_instance != null) { _instance._debugArc = arc; _instance._shown = -1f; _instance.Refresh(true); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !FragileCargo.Core.Level.LevelContext.Current.HasDayCycle) return;
            var go = new GameObject("DayCycle");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<DayCycle>();
        }

        private void OnEnable() => NetworkEvents.LocalVehicleStarted += OnVehicle;
        private void OnDisable() => NetworkEvents.LocalVehicleStarted -= OnVehicle;
        private void OnVehicle(LocalVehicle v) => _car = v != null ? v.Root : null;

        private void Start()
        {
            _sun = RenderSettings.sun;
            if (_sun == null) { enabled = false; return; }
            _sunYaw = _sun.transform.eulerAngles.y;
            _baseFog = RenderSettings.fogDensity;
            _baseReflection = RenderSettings.reflectionIntensity;
            if (RenderSettings.skybox != null) { _sky = new Material(RenderSettings.skybox) { name = "Sky (day cycle)" }; RenderSettings.skybox = _sky; }
            BuildCamps();
            BuildLandingLamps();
            BuildLightBudget();
            Refresh(true);
        }

        private void Update()
        {
            BudgetLights();

            if (Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 0.25f;
                Refresh(false);
            }

            if (_shown >= 0f && !Mathf.Approximately(_shown, _target))
            {
                float cfg = Mathf.Max(0.1f, DayCycleConfig.Active.CatchUpSeconds);
                _shown = Mathf.MoveTowards(_shown, _target, Time.unscaledDeltaTime / cfg * 0.5f); // 0.5 of the route per catch-up period: only a warp is visibly eased
                Apply(_shown);
            }
        }

        private void Refresh(bool snap)
        {
            float arc;
            if (_debugArc >= 0f) arc = _debugArc;
            else if (_car != null) arc = TrackPath.ArcOf(_car.position.x, _car.position.z, out _);
            else return;
            _target = Mathf.Clamp01(arc / Mathf.Max(1f, TrackPath.Length));
            if (snap || _shown < 0f) { _shown = _target; Apply(_shown); }
        }

        private void Apply(float f)
        {
            DayKey k = DayCycleConfig.Active.Evaluate(f);
            _night = k.Night;
            if (_sun != null)
            {
                _sun.transform.rotation = Quaternion.Euler(k.SunElevation, _sunYaw, 0f);
                _sun.color = k.SunColor;
                _sun.intensity = k.SunIntensity;
            }

            float lift = 1f + 0.4f * (1f - k.Night);   // shade under the canopy must still read (owner: ground too dark)
            RenderSettings.ambientSkyColor = k.AmbientSky * lift;
            if (_sun != null) _sun.color = k.SunColor * FragileCargo.Core.Level.AmazonZones.AtArc(f * Mathf.Max(1f, FragileCargo.Core.Level.LevelContext.Current.TrackLength)).Tint;
            RenderSettings.ambientEquatorColor = k.AmbientEquator * lift;
            RenderSettings.ambientGroundColor = k.AmbientGround * lift;
            var zn = FragileCargo.Core.Level.AmazonZones.AtArc(f * Mathf.Max(1f, FragileCargo.Core.Level.LevelContext.Current.TrackLength));
            Color haze = k.Haze * zn.Tint; haze.a = 1f;
            RenderSettings.fogColor = haze;
            if (_lastFog >= 0f && !Mathf.Approximately(RenderSettings.fogDensity, _lastFog)) _baseFog = RenderSettings.fogDensity; // graphics settings changed it
            _lastFog = _baseFog * k.FogDensityMul * zn.FogMul;
            RenderSettings.fogDensity = _lastFog;
            RenderSettings.reflectionIntensity = _baseReflection * k.ReflectionMul;
            if (_sky != null)
            {
                _sky.SetFloat("_Exposure", k.SkyExposure);
                _sky.SetColor("_Tint", k.SkyTint);
            }

            Shader.SetGlobalColor(HazeTint, haze);
            Shader.SetGlobalFloat(HazeMix, Mathf.Clamp01(k.Night * 4f));
            if (Mathf.Abs(k.Night - _lastNight) > 0.02f) { _lastNight = k.Night; DayEvents.Night.Raise(k.Night); ApplyCamps(k.Night); }
        }

        // ---- camps: fireflies + lantern glow ------------------------------------------------------------------------------

        private void BuildCamps()
        {
            var lvl = FragileCargo.Core.Level.LevelContext.Current;
            var spots = new System.Collections.Generic.List<Vector3> { lvl.BaseCamp };
            spots.AddRange(lvl.Checkpoints);
            spots.Add(lvl.DeliveryZone);
            _camps = new Camp[spots.Count];
            Shader shader = Resources.Load<Shader>("Shaders/FragileCargoSplash"); // not URP Particles/Unlit: opaque squares unless its blend state is set up
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "Fireflies (runtime)", mainTexture = Dot() };
            mat.SetFloat("_DstBlend", (float)BlendMode.One); mat.renderQueue = 3002;
            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 p = spots[i];
                var go = new GameObject("CampDusk" + i);
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(p.x, p.y + 2f, p.z);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule m = ps.main;
                m.loop = true; m.playOnAwake = false; m.prewarm = true;
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.3f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                m.startColor = new Color(0.85f, 1f, 0.45f, 1f);
                m.maxParticles = 70;
                ParticleSystem.EmissionModule e = ps.emission;
                e.rateOverTime = 70f / 7f;
                ParticleSystem.ShapeModule s = ps.shape;
                s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(34f, 4f, 34f);
                ParticleSystem.NoiseModule n = ps.noise;
                n.enabled = true; n.strength = 0.9f; n.frequency = 0.5f; n.scrollSpeed = 0.4f; n.quality = ParticleSystemNoiseQuality.Low;
                ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient(); // slow blink: fade up, pulse, fade out
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.2f, 0.35f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.15f, 0.8f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
                r.maxParticleSize = 0.008f; // a firefly drifting past the lens stays a speck, not a lime disc
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;

                var lg = new GameObject("Lantern");
                lg.transform.SetParent(go.transform, false);
                lg.transform.localPosition = new Vector3(4f, 0.5f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.38f); l.range = 22f; l.intensity = 0f; l.shadows = LightShadows.None;
                _camps[i] = new Camp { Pos = go.transform.position, Flies = ps, Lantern = l };
                go.SetActive(false);
            }
        }

        // ---- landings: a warm pool of light under every dock lamp ------------------------------------------------------------

        private readonly System.Collections.Generic.List<Light> _landing = new System.Collections.Generic.List<Light>();

        private void BuildLandingLamps()
        {
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                {
                    if (!t.name.StartsWith("Own_Prop_DockLamp", System.StringComparison.Ordinal)) continue;
                    var go = new GameObject("DockLampLight");
                    go.transform.SetParent(transform, false);
                    go.transform.position = t.position + Vector3.up * 2.4f;
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point; l.color = new Color(1f, 0.68f, 0.34f); l.range = 14f; l.intensity = 0f; l.shadows = LightShadows.None; l.enabled = false;
                    _landing.Add(l);
                }
        }

        private void ApplyCamps(float night)
        {
            foreach (Light l in _landing) { l.intensity = 4f * Mathf.Clamp01((night - 0.15f) / 0.5f); l.enabled = night > 0.15f; }
            if (_camps == null) return;
            foreach (Camp c in _camps)
            {
                bool on = night > 0.12f;
                if (c.Flies.gameObject.activeSelf != on)
                {
                    c.Flies.gameObject.SetActive(on);
                    if (on) c.Flies.Play();
                }
            }
        }

        private static Texture2D Dot()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FireflyDot" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * a));
                }

            tex.Apply(false, true);
            return tex;
        }
    }
}
