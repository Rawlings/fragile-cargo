using System;
using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>
    /// The pyramid's breakable parapet: a ring of kinematic sandstone blocks along each terrace's outer edge. Network-agnostic.
    /// The host decides a burst (<see cref="ParapetBlock"/> contact at 8+ m/s) and raises <see cref="BurstRequested"/>; the networking
    /// layer broadcasts it and every machine calls <see cref="ApplyBurst"/>. Offline, the request is applied directly.
    /// </summary>
    public static class ParapetField
    {
        /// <summary>Blocks each side of the hit block that burst with it, so the gap is wide enough for the rig.</summary>
        public const int BurstReach = 4;
        public const float DebrisSeconds = 4f;
        /// <summary>Burst blocks are thrown aside with colliders for this long, then become visual-only so they cannot wedge or trap the rig.</summary>
        public const float DebrisColliderSeconds = 0.5f;

        private static readonly List<ParapetBlock> Blocks = new List<ParapetBlock>();

        /// <summary>False on a client that is not the host: it only mirrors bursts.</summary>
        public static bool Authoritative = true;
        /// <summary>When set (networking), requests go here instead of being applied locally; the host applies them through its own broadcast path.</summary>
        public static Action<int, Vector3, float> BurstRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Blocks.Clear(); Authoritative = true; BurstRequested = null; }

        internal static int Register(ParapetBlock b) { Blocks.Add(b); return Blocks.Count - 1; }
        internal static void Unregister(ParapetBlock b) { int i = Blocks.IndexOf(b); if (i >= 0) Blocks[i] = null; }
        public static int Count => Blocks.Count;

        internal static void Request(int index, Vector3 dir, float speed)
        {
            if (BurstRequested != null) BurstRequested(index, dir, speed);
            else ApplyBurst(index, dir, speed);
        }

        /// <summary>Bursts the block and its neighbours on the same lap (index order follows the edge).</summary>
        public static void ApplyBurst(int index, Vector3 dir, float speed)
        {
            if (index < 0 || index >= Blocks.Count) return;
            ParapetBlock hit = Blocks[index];
            int lap = hit != null ? hit.Lap : -1;
            for (int i = Mathf.Max(0, index - BurstReach); i <= Mathf.Min(Blocks.Count - 1, index + BurstReach); i++)
            {
                ParapetBlock b = Blocks[i];
                if (b != null && b.Lap == lap) b.Burst(dir, speed);
            }
        }

        /// <summary>Dust cloud where a rig touches down after a drop (strength 0..1 scales the size).</summary>
        public static void LandingDust(Vector3 at, float strength) => Dust.Puff(at, 10 + Mathf.RoundToInt(20f * strength), 2.2f + 2f * strength);

        /// <summary>The 8 m/s rule (PyramidCrashRules) for one contact.</summary>
        public static bool Bursts(float impactSpeed) => PyramidCrashRules.ParapetBursts(impactSpeed, PyramidCrashTuning.Default);
    }

    internal static class Dust
    {
        private static Material _mat;
        private static Texture2D _tex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _mat = null; _tex = null; }

        /// <summary>64 px soft round blob (smooth radial falloff): untextured particles render as hard-edged squares.</summary>
        private static Texture2D SoftDisc()
        {
            if (_tex != null) return _tex;
            const int n = 64;
            _tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "ParapetDustSoft (runtime)", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f)) / 31.5f;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // smoothstep: zero at the rim, no visible edge
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }

            _tex.SetPixels32(px);
            _tex.Apply(false, true);
            return _tex;
        }

        private static Material Mat()
        {
            if (_mat != null) return _mat;
            Shader sh = Resources.Load<Shader>("Shaders/FragileCargoSplash");
            if (sh == null) sh = Shader.Find("Sprites/Default"); // a particle system with no material renders magenta in a player
            return _mat = new Material(sh) { name = "ParapetDust (runtime)", mainTexture = SoftDisc(), renderQueue = 3003 };
        }

        public static void Puff(Vector3 at, int count = 6, float size = 1.8f)
        {
            var go = new GameObject("ParapetDust");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f); main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size); main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = Color.white; main.gravityModifier = -0.02f; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            var tint = new Color(0.86f, 0.7f, 0.46f); // warm sand
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint * 0.9f, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f)));
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = Mat(); pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.receiveShadows = false;
            ps.Play();
            UnityEngine.Object.Destroy(go, 2f);
        }
    }
}
