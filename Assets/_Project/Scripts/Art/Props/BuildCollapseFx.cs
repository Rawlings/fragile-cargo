using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// The "it gave way" read of a collapsing build: a rolling dust cloud and a spray of pale splinters along the whole piece, and a splash wherever a falling
    /// board reaches the creek under a crossing. Presentation only (no colliders, no gameplay); every machine makes its own from the same collapse.
    /// </summary>
    public sealed class BuildCollapseFx : MonoBehaviour
    {
        private static Material _dust, _chip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _dust = null; _chip = null; } // no stale materials across play sessions (domain reload off)

        private ParticleSystem _cloud, _chips;
        private float _waterY = float.NaN;
        private bool _splashed;

        /// <summary>Creek surface under <paramref name="at"/>, or NaN away from the crossings.</summary>
        private static float CreekY(Vector3 at)
        {
            for (int i = 0; i < AmazonLayout.Crossings.Length; i++)
            {
                AmazonLayout.CreekCrossing c = AmazonLayout.Crossings[i];
                float dx = at.x - c.Center.x, dz = at.z - c.Center.y;
                if (dx * dx + dz * dz < 40f * 40f && Mathf.Abs(at.y - c.DeckY) < c.Depth + 6f) return AmazonHeight.CrossingWaterY(i);
            }

            return float.NaN;
        }

        /// <summary>One burst at <paramref name="at"/> (call once per fallen part).</summary>
        public static BuildCollapseFx Begin(Vector3 centre)
        {
            var go = new GameObject("BuildCollapseFx");
            go.transform.position = centre;
            var fx = go.AddComponent<BuildCollapseFx>();
            FragileCargo.Core.Audio.AudioEvents.Impact.Raise(new FragileCargo.Core.Audio.ImpactEvent(FragileCargo.Core.Audio.ImpactKind.Collapse, 12f));
            fx._cloud = fx.Make("Dust", ref _dust, false, -0.03f, new Color(0.8f, 0.66f, 0.48f), 0.75f, 0.6f, 2.2f);
            fx._chips = fx.Make("Splinters", ref _chip, false, 1.3f, new Color(0.86f, 0.68f, 0.42f), 1f, 1f, 0.7f);
            if (Application.isPlaying) Destroy(go, 4f);
            return fx;
        }

        public void Puff(Vector3 at, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            for (int i = 0; i < 4; i++)
                _cloud.Emit(new ParticleSystem.EmitParams { position = at + new Vector3(R() - 0.5f, R() * 0.3f, R() - 0.5f), velocity = new Vector3(R() - 0.5f, R() * 0.6f, R() - 0.5f) * 2f, startSize = 1.3f + R() * 1.6f, startLifetime = 1.2f + R(), startColor = Color.white }, 1);
            for (int i = 0; i < 5; i++)
                _chips.Emit(new ParticleSystem.EmitParams { position = at, velocity = new Vector3((R() - 0.5f) * 5f, 1f + R() * 4f, (R() - 0.5f) * 5f), startSize = 0.05f + R() * 0.09f, startLifetime = 0.8f + R() * 0.8f, startColor = Color.white }, 1);
        }

        /// <summary>Editor stills only: advance the particles so the burst can be photographed.</summary>
        public void Preview()
        {
            if (Application.isPlaying) return;
            _cloud.Simulate(0.5f, false, false, false);
            _chips.Simulate(0.35f, false, false, false);
        }

        /// <summary>Makes a falling board splash when it reaches the creek.</summary>
        public static void WatchForSplash(GameObject debris)
        {
            float y = CreekY(debris.transform.position);
            if (float.IsNaN(y)) return;
            debris.AddComponent<BuildCollapseFx>()._waterY = y;
        }

        private void Update()
        {
            if (_splashed || float.IsNaN(_waterY) || transform.position.y > _waterY) return;
            _splashed = true;
            Vector3 p = transform.position;
            p.y = _waterY + 0.05f;
            GameObject splash = WaterSplash.DebugBurst(p, Vector3.forward, 7f);
            splash.hideFlags = HideFlags.None;
            foreach (ParticleSystem ps in splash.GetComponentsInChildren<ParticleSystem>()) ps.Play(false);
            Destroy(splash, 4f);
            FragileCargo.Core.Audio.AudioEvents.Impact.Raise(new FragileCargo.Core.Audio.ImpactEvent(FragileCargo.Core.Audio.ImpactKind.Splash, 7f));
        }

        private ParticleSystem Make(string name, ref Material mat, bool flat, float gravity, Color tint, float alpha, float s0, float s1)
        {
            if (mat == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                mat = new Material(sh) { name = "Collapse " + name + " (runtime)", mainTexture = WaterSplash.Sprite(false), renderQueue = 3003 };
            }

            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = false;
            m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.gravityModifier = gravity;
            m.maxParticles = 300;
            ParticleSystem.EmissionModule e = ps.emission;
            e.enabled = false;
            ParticleSystem.ShapeModule s = ps.shape;
            s.enabled = false;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint * 0.9f, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.08f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, s0), new Keyframe(1f, s1)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play(false); // emission module is off; a playing system keeps hand-emitted particles
            return ps;
        }
    }
}
