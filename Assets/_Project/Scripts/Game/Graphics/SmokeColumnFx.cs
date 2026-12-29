using FragileCargo.Core.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace FragileCargo.Game
{
    /// <summary>
    /// Camp-fire and chimney smoke. The baked smoke-plume mesh is an opaque stack of lumps that read as floating boulders (and filled the screen when the
    /// camera was inside one); in play it is replaced by soft, see-through particle puffs of the same height. Presentation only.
    /// </summary>
    public sealed class SmokeColumnFx : MonoBehaviour
    {
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private Material _mat;
        private Texture2D _tex;
        private GameObject _smoke;

        private void Start()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Shader shader = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            Renderer[] meshes = GetComponentsInChildren<Renderer>();
            if (shader == null || meshes.Length == 0) return;
            Bounds b = meshes[0].bounds;
            foreach (Renderer r in meshes) b.Encapsulate(r.bounds);
            foreach (Renderer r in meshes) r.enabled = false;

            float height = Mathf.Max(3f, b.size.y), width = Mathf.Clamp(height * 0.12f, 0.5f, 2.2f);
            _tex = WaterSplash.Sprite(false);
            _mat = new Material(shader) { name = "Smoke (runtime)", mainTexture = _tex, renderQueue = 3000 };
            _smoke = new GameObject("Smoke");
            _smoke.transform.position = transform.position;
            var ps = _smoke.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            const float life = 8f;
            m.startLifetime = life;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(width * 1.6f, width * 2.4f);
            m.startColor = new Color(0.72f, 0.72f, 0.69f, 1f);
            m.maxParticles = 60;
            ParticleSystem.EmissionModule e = ps.emission; e.rateOverTime = 6f;
            ParticleSystem.ShapeModule s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(width * 0.3f, 0.1f, width * 0.3f);
            ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
            v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = 0.25f; v.y = height / life; v.z = 0.12f;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.2f)));
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.12f), new GradientAlphaKey(0.3f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = _smoke.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = _mat;
            pr.maxParticleSize = 0.4f; // never a screen-filling sheet when the camera is inside the column
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
            DayEvents.Night.Subscribe(OnNight);
        }

        private void OnNight(float night)
        {
            float k = Mathf.Lerp(1f, 0.35f, night); // unlit smoke must not glow at dusk
            if (_mat != null) _mat.SetColor(TintId, new Color(k, k, k, 1f));
        }

        private void OnDestroy()
        {
            DayEvents.Night.Unsubscribe(OnNight);
            if (_smoke != null) Destroy(_smoke);
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }
    }
}
