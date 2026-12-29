using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// REALISM3 desert atmosphere, one component on one object. Camera-following: drifting dust motes, sun shaft cards, ground-hugging blown sand, a heat-shimmer screen quad
    /// and a distant dust-storm wall. Fixed world-space: a few dust devils beside the route. All visual only (no colliders); particle counts stay small (see Docs/reference/PERF_AUDIT.md).
    /// </summary>
    [DisallowMultipleComponent, ExecuteAlways]
    public sealed class DesertAtmosphere : MonoBehaviour
    {
        [SerializeField] private Vector3[] _devilPositions = new Vector3[0];
        [SerializeField] private float _stormAzimuth = 205f;

        private GameObject _root;
        private const bool DustWallRing = false;
        private const bool HeatShimmer = false;   // REVEAL5: off. HeatHaze samples _CameraOpaqueTexture (URP asset m_RequireOpaqueTexture: 0), so it painted a flat grey translucent band under the horizon wherever far ground showed (the "grey slab" over the canyon)
        private Material _atmo, _heat, _shaft, _wall;
        private Transform _follow, _heatQuad, _wallMesh;
        private ParticleSystem _motes, _sand, _shafts;
        private Transform _lastCam;

        private static Material Make(string shaderName, float mode)
        {
            Shader s = Shader.Find(shaderName) ?? Resources.Load<Shader>("Shaders/" + shaderName.Replace("FragileCargo/", "FragileCargo"));
            if (s == null) return null;
            var m = new Material(s) { hideFlags = HideFlags.DontSave };
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", mode);
            return m;
        }

        private void OnEnable()
        {
            if (_root != null) return;
            _root = new GameObject("AtmoRuntime") { hideFlags = HideFlags.HideAndDontSave };
            _atmo = Make("FragileCargo/Atmo", 0f);
            _shaft = Make("FragileCargo/Atmo", 1f);
            _wall = Make("FragileCargo/Atmo", 2f);
            _heat = Make("FragileCargo/HeatHaze", 0f);
            if (_atmo == null) return;
            _follow = new GameObject("AtmoFollow").transform; _follow.SetParent(_root.transform, false);

            _motes = Particles("Motes", _atmo, 140, 9f, new Vector3(70f, 14f, 70f), 0.05f, 0.14f, new Color(1f, 0.93f, 0.8f, 0.45f), Vector3.zero, 0f, 0.6f);
            _sand = Particles("BlownSand", _atmo, 90, 5f, new Vector3(110f, 0.4f, 110f), 1.6f, 4.5f, new Color(0.86f, 0.72f, 0.52f, 0.12f), new Vector3(1f, 0f, 0.35f).normalized * 4.5f, 0f, 0.15f);
            _shafts = Particles("Shafts", _shaft, 16, 40f, new Vector3(260f, 4f, 260f), 14f, 30f, new Color(1f, 1f, 1f, 0.09f), Vector3.zero, 0f, 0f);
            var sr = _shafts.GetComponent<ParticleSystemRenderer>();
            _shafts.transform.localPosition = new Vector3(0f, 45f, 0f);
            sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 12f; sr.velocityScale = 0f; sr.cameraVelocityScale = 0f;

            if (_heat != null && HeatShimmer)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(q.GetComponent<Collider>());
                q.name = "HeatShimmer"; q.transform.SetParent(_root.transform, false); q.transform.localScale = new Vector3(14f, 14f, 1f);
                var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = _heat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                _heatQuad = q.transform;
            }
            if (_wall != null && DustWallRing)   // SLAPART: off. The 1.8 km half-ring read as a grey translucent triangle/slab hanging in the sky in every aerial; the region C dust wall remains the storm gag
            {
                var q = new GameObject("DustStormWall"); q.transform.SetParent(_root.transform, false);
                q.AddComponent<MeshFilter>().sharedMesh = WallMesh(1800f, 0.9f, 420f, -60f);
                var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = _wall; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                _wallMesh = q.transform;
            }
            for (int i = 0; i < _devilPositions.Length; i++) Devil(_devilPositions[i], i);
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            if (_root != null) { if (Application.isPlaying) Destroy(_root); else DestroyImmediate(_root); _root = null; _follow = null; }
        }

        private static Mesh WallMesh(float radius, float arcFrac, float top, float bottom)
        {
            const int n = 40; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n, a = (f - 0.5f) * arcFrac * Mathf.PI;
                var p = new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
                v.Add(p + Vector3.up * bottom); uv.Add(new Vector2(f, 0f)); v.Add(p + Vector3.up * top); uv.Add(new Vector2(f, 1f));
                if (i > 0) { int b = i * 2; tr.AddRange(new[] { b - 2, b - 1, b, b - 1, b + 1, b }); }
            }
            var m = new Mesh { name = "DustWall" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.bounds = new Bounds(Vector3.zero, new Vector3(4000f, 4000f, 4000f));
            return m;
        }

        private ParticleSystem Particles(string name, Material mat, int max, float life, Vector3 box, float sizeMin, float sizeMax, Color col, Vector3 vel, float grav, float vertOffset)
        {
            var go = new GameObject(name); go.transform.SetParent(_follow, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = true; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life); main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(col, new Color(col.r, col.g, col.b, col.a * 0.55f)); main.startSpeed = 0f; main.gravityModifier = grav; main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var em = ps.emission; em.rateOverTime = max / life;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vo = ps.velocityOverLifetime; vo.enabled = true; vo.space = ParticleSystemSimulationSpace.World;
            vo.x = vel.x + (vel == Vector3.zero ? 0.25f : 0f); vo.y = vertOffset * 0.1f; vo.z = vel.z;
            var cl = ps.colorOverLifetime; cl.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            cl.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Simulate(life * 0.9f, true, true); ps.Play();
            return ps;
        }

        private void Devil(Vector3 p, int i)
        {
            float y = DesertHeight.Height(p.x, p.z);
            var go = new GameObject("DustDevil" + i); go.transform.SetParent(_root.transform, false); go.transform.position = new Vector3(p.x, y, p.z);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.maxParticles = 260; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f); main.startSize = new ParticleSystem.MinMaxCurve(4f, 8f); main.startSpeed = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.70f, 0.50f, 0.30f), new Color(0.78f, 0.64f, 0.46f, 0.18f)); main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var em = ps.emission; em.rateOverTime = 44f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.4f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var vo = ps.velocityOverLifetime; vo.enabled = true; vo.space = ParticleSystemSimulationSpace.World; vo.y = 9f; vo.orbitalY = 1.6f; vo.radial = 0.35f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 2.6f)));
            var cl = ps.colorOverLifetime; cl.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            cl.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = _atmo; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Simulate(6f, true, true); ps.Play();
        }

        private void OnCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (_follow == null || cam == null || cam.name == "Water reflection camera" || cam.cameraType == CameraType.Reflection || cam.cameraType == CameraType.Preview) return;
            Transform t = cam.transform; Vector3 p = t.position;
            _follow.position = p;
            var light = RenderSettings.sun;
            if (light != null && _shafts != null)
            {
                // shaft cards run along the sun's rays (stretch axis = velocity); regenerated direction each frame is cheap since only the module value changes
                var vo = _shafts.velocityOverLifetime; vo.enabled = true; vo.space = ParticleSystemSimulationSpace.World;
                Vector3 d = light.transform.forward * 0.02f; vo.x = d.x; vo.y = d.y; vo.z = d.z;
            }
            if (_heatQuad != null) { _heatQuad.position = p + t.forward * 1.2f; _heatQuad.rotation = t.rotation; }
            if (_wallMesh != null) _wallMesh.SetPositionAndRotation(new Vector3(p.x, 0f, p.z), Quaternion.Euler(0f, _stormAzimuth, 0f));
        }
    }
}
