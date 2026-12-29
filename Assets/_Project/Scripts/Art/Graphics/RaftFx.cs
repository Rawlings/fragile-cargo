using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Visual-only motion cues for the river raft (D-raft-4): bow V wake and stern foam trail, ripple rings at the punt pole, leaves and sticks drifting
    /// past slower than the raft, and a gentle swell bob/roll of the art root. Lives on the barge <c>Graphics</c> child; reads the Rigidbody only.
    /// Particles are emitted by hand into four pooled systems (no per-frame allocation); each machine makes its own.
    /// </summary>
    public sealed class RaftFx : MonoBehaviour
    {
        private Rigidbody _body;
        private Vector2 _half;
        private ParticleSystem _foam, _ring, _leaf, _stick;
        private float _carryFoam, _carryDebris, _nextRing, _phase;
        private Vector3 _pole;
        private Quaternion _baseRot;
        private Vector3 _basePos;
        private float _speedSmooth, _nextLight;
        private Material _foamMat, _ringMat, _leafMat, _stickMat;
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        public void Configure(Rigidbody body, Vector2 halfExtents, Vector3 poleLocal, float deckTop)
        {
            _body = body;
            _half = halfExtents;
            _pole = poleLocal;
            _basePos = transform.localPosition;
            _baseRot = transform.localRotation;
            _phase = Mathf.Abs(body.GetInstanceID() % 97) * 0.37f;
            Shader shader = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var dot = new Material(shader) { name = "RaftFx dot", mainTexture = SoftDot(), renderQueue = 3000 };
            _foamMat = dot;
            var ring = new Material(shader) { name = "RaftFx ring", mainTexture = WaterSplash.Sprite(true), renderQueue = 3000 };
            _ringMat = ring;
            _leafMat = new Material(shader) { name = "RaftFx leaf", mainTexture = Shape(false), renderQueue = 3000 };
            _stickMat = new Material(shader) { name = "RaftFx stick", mainTexture = Shape(true), renderQueue = 3000 };
            _foam = Make("RaftFoam", dot, 3.5f, 6f, 0.55f, 1.0f, 1.0f, 1.8f, new Color(0.97f, 0.97f, 0.95f), 0.6f, 2500);
            _ring = Make("RaftRings", ring, 1.6f, 2.4f, 0.7f, 1.0f, 0.4f, 4f, new Color(0.95f, 0.95f, 0.9f), 0.8f, 100);
            _leaf = Make("RaftLeaves", _leafMat, 16f, 22f, 0.25f, 0.45f, 1f, 1f, new Color(0.5f, 0.6f, 0.15f), 1f, 200);
            BuildLamps(shader, deckTop, (Texture2D)dot.mainTexture);
            _stick = Make("RaftSticks", _stickMat, 16f, 22f, 1.6f, 2.8f, 1f, 1f, new Color(0.18f, 0.11f, 0.06f), 1f, 100);
        }

        private ParticleSystem Make(string name, Material mat, float lifeMin, float lifeMax, float sMin, float sMax, float sizeStart, float sizeEnd, Color tint, float alpha, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = false; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            m.startSize = new ParticleSystem.MinMaxCurve(sMin, sMax);
            m.startColor = tint;
            m.maxParticles = max;
            ParticleSystem.EmissionModule e = ps.emission; e.enabled = false;
            ParticleSystem.ShapeModule s = ps.shape; s.enabled = false;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.08f), new GradientAlphaKey(alpha * 0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, sizeStart), new Keyframe(1f, sizeEnd)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>Gaussian-ish soft blob with a long feathered edge (no visible disc rim).</summary>
        private static Texture2D SoftDot()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "RaftSoftDot" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float a = Mathf.Exp(-d * d * 4.5f) * Mathf.Clamp01((1f - d) * 3f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }

            tex.Apply(true, true);
            return tex;
        }

        // ---- night lanterns: a short post at each deck corner with a warm bulb, a point light and a soft glow lying on the water ----

        private readonly Light[] _lamps = new Light[4];
        private Material _bulbMat, _poolMat;

        private void BuildLamps(Shader shader, float deckTop, Texture2D dot)
        {
            _bulbMat = new Material(shader) { name = "RaftFx bulb", mainTexture = Texture2D.whiteTexture, renderQueue = 3000 };
            _poolMat = new Material(shader) { name = "RaftFx lamp pool", mainTexture = dot, renderQueue = 3001 };
            _poolMat.SetFloat("_DstBlend", 1f); // additive: the water shader takes no point lights, so this is its glint
            var post = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RaftFx post", color = new Color(0.16f, 0.1f, 0.06f) };
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3((i & 1) == 0 ? -_half.x + 0.12f : _half.x - 0.12f, deckTop, i < 2 ? -_half.y + 0.3f : _half.y - 0.3f);
                Part(PrimitiveType.Cylinder, "LampPost", at + Vector3.up * 0.55f, new Vector3(0.09f, 0.55f, 0.09f), post);
                Transform bulb = Part(PrimitiveType.Sphere, "LampBulb", at + Vector3.up * 1.22f, Vector3.one * 0.24f, _bulbMat);
                var l = bulb.gameObject.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.66f, 0.3f); l.range = 9f; l.intensity = 0f; l.shadows = LightShadows.None;
                _lamps[i] = l;
                Vector3 outward = new Vector3(Mathf.Sign(at.x) * 1.3f, 0f, 0f);
                Transform pool = Part(PrimitiveType.Quad, "LampPool", at + outward, new Vector3(4.5f, 4.5f, 1f), _poolMat);
                pool.localRotation = Quaternion.Euler(90f, 0f, 0f);
                pool.localPosition = new Vector3(pool.localPosition.x, deckTop - 0.3f, pool.localPosition.z);
            }
        }

        private Transform Part(PrimitiveType type, string name, Vector3 local, Vector3 scale, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            c.enabled = false; // Destroy is deferred; never let art push the rig
            Destroy(c);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private void UpdateLamps()
        {
            if (_bulbMat == null) return;
            float night = Shader.GetGlobalFloat("_FcDusk"); // 0 by day, 1 from dusk on (DayCycle)
            foreach (Light l in _lamps) { l.intensity = 3.5f * night; l.enabled = night > 0.01f; }
            _bulbMat.SetColor(TintId, Color.Lerp(new Color(0.45f, 0.3f, 0.14f), new Color(1f, 0.8f, 0.45f), night));
            _poolMat.SetColor(TintId, new Color(1f, 0.55f, 0.2f, 0.28f * night));
        }

        /// <summary>Scene brightness 0..1 from ambient and sun (DayCycle drives both), so night foam dims instead of glowing.</summary>
        private void UpdateLight()
        {
            Color amb = RenderSettings.ambientEquatorColor;
            float lum = amb.r * 0.3f + amb.g * 0.59f + amb.b * 0.11f;
            Light sun = RenderSettings.sun;
            float sunL = sun != null ? sun.intensity * (sun.color.r * 0.3f + sun.color.g * 0.59f + sun.color.b * 0.11f) : 0f;
            float b = Mathf.Clamp01(lum * 1.2f + sunL * 0.35f);
            b = Mathf.Clamp(b, 0.06f, 1f);
            var c = new Color(Mathf.Lerp(b, 1f, 0.1f) * 0.98f + 0.0f, b, b * 0.97f, Mathf.Lerp(0.3f, 1f, b));
            c.r = b; c.g = b; c.b = b * 0.97f;
            if (_foamMat != null) _foamMat.SetColor(TintId, c);
            if (_ringMat != null) _ringMat.SetColor(TintId, c);
            var drift = new Color(c.r, c.g, c.b, 1f); // unlit leaves and sticks dim with the day too (they glowed lime at dusk)
            if (_leafMat != null) _leafMat.SetColor(TintId, drift);
            if (_stickMat != null) _stickMat.SetColor(TintId, drift);
        }

        /// <summary>Soft leaf blob (ellipse) or a thin stick, white so the system tint colours it.</summary>
        private static Texture2D Shape(bool stick)
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = stick ? "RaftStick" : "RaftLeaf" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float a = stick ? (Mathf.Abs(v) < 0.12f && Mathf.Abs(u) < 0.95f ? 1f : 0f) : Mathf.Clamp01((1f - (u * u * 0.8f + v * v * 2.6f)) * 4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }

            tex.Apply(true, true);
            return tex;
        }

        private void OnDestroy()
        {
            if (_foam != null) Destroy(_foam.gameObject);
            if (_ring != null) Destroy(_ring.gameObject);
            if (_leaf != null) Destroy(_leaf.gameObject);
            if (_stick != null) Destroy(_stick.gameObject);
        }

        private static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float rot, float size = 0f)
        {
            var p = new ParticleSystem.EmitParams { position = pos, velocity = vel, rotation = rot };
            if (size > 0f) p.startSize = size;
            ps.Emit(p, 1);
        }

        private void LateUpdate()
        {
            if (_body == null || _foam == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Time.time >= _nextLight) { _nextLight = Time.time + 0.25f; UpdateLight(); UpdateLamps(); }
            Vector3 pos = _body.position;
            Vector3 vel = _body.linearVelocity; vel.y = 0f;
            float speed = vel.magnitude;
            _speedSmooth = Mathf.Lerp(_speedSmooth, speed, 1f - Mathf.Exp(-2f * dt));
            float waterY = FragileCargo.Core.Level.LevelContext.Current.WaterY;

            // Swell bob and roll of the art (the deck colliders do not move, so it is a few cm and under a degree).
            float t = Time.time + _phase;
            float rough = RiverRide.Roughness(pos.x);
            float amp = Mathf.Clamp01(_speedSmooth / 4f) * (0.5f + rough);
            float bob = (Mathf.Sin(t * 1.1f) * 0.018f + RiverRide.Chop(pos.x, pos.z, 0.28f) * 0.25f) * amp;
            float roll = (Mathf.Sin(t * 0.8f + 1f) * 0.45f + Mathf.Sin(t * 2.1f) * 0.25f * rough) * amp;
            float pitch = Mathf.Sin(t * 0.65f + 2f) * 0.3f * amp;
            transform.localPosition = _basePos + new Vector3(0f, bob, 0f);
            transform.localRotation = _baseRot * Quaternion.Euler(pitch, 0f, roll);

            Vector3 fwd = speed > 0.3f ? vel / speed : _body.transform.forward;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 ax = _body.transform.right, az = _body.transform.forward;
            float along = Mathf.Abs(Vector3.Dot(fwd, ax)) * _half.x + Mathf.Abs(Vector3.Dot(fwd, az)) * _half.y;
            float across = Mathf.Abs(Vector3.Dot(right, ax)) * _half.x + Mathf.Abs(Vector3.Dot(right, az)) * _half.y;
            Vector3 centre = new Vector3(pos.x, waterY + 0.05f, pos.z);

            if (_speedSmooth > 0.4f)
            {
                _carryFoam += Mathf.Min(_speedSmooth, 6f) * 16f * dt;
                int n = (int)_carryFoam;
                _carryFoam -= n;
                for (int i = 0; i < n; i++)
                {
                    float rnd = Random.value;
                    float side = (i & 1) == 0 ? 1f : -1f;
                    // bow V: from each bow corner, spreading outward and falling behind
                    Vector3 bow = centre + fwd * along * 0.96f + right * side * across * Random.Range(0.85f, 1.02f);
                    Emit(_foam, bow, right * side * Random.Range(0.6f, 1.0f) + vel * 0.6f, Random.value * 360f, Random.Range(0.45f, 0.75f));
                    if (rnd < 0.5f) // side hull foam, drifting back
                        Emit(_foam, centre + fwd * along * Random.Range(-0.9f, 0.9f) + right * side * (across + 0.15f), vel * 0.4f - fwd * 0.1f, Random.value * 360f, 0.7f);
                    if (rnd < 0.35f) // stern churn
                        Emit(_foam, centre - fwd * (along + 0.2f) + right * Random.Range(-across, across) * 0.8f, vel * 0.3f, Random.value * 360f, 1.0f);
                }
            }

            // Ripple rings where the punt pole meets the water (every ~1.3 s while under way).
            if (_speedSmooth > 0.8f && Time.time >= _nextRing)
            {
                _nextRing = Time.time + 1.3f;
                Vector3 foot = _body.transform.TransformPoint(_pole);
                Emit(_ring, new Vector3(foot.x, waterY + 0.04f, foot.z), vel * 0.7f, Random.value * 360f);
            }

            // Flotsam: spawn in a band ahead of / beside the raft, drift at 40 % of the flow so the raft overtakes it.
            if (_speedSmooth > 0.4f)
            {
                _carryDebris += 3.5f * dt;
                while (_carryDebris >= 1f)
                {
                    _carryDebris -= 1f;
                    Vector3 spot = centre + fwd * Random.Range(4f, 24f) + right * Random.Range(-11f, 11f);
                    spot.y = waterY + 0.06f;
                    if (Mathf.Abs(Vector3.Dot(spot - centre, right)) < across + 1f) spot += right * Mathf.Sign(Random.value - 0.5f) * (across + 2f);
                    Vector3 drift = vel * 0.4f + right * Random.Range(-0.15f, 0.15f);
                    if (Random.value < 0.65f) Emit(_leaf, spot, drift, Random.value * 360f);
                    else Emit(_stick, spot, drift, Random.value * 360f);
                }
            }
        }
    }
}
