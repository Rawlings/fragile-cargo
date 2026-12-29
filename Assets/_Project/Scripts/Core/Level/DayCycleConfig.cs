using System;
using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>One light state along the route. <see cref="Fraction"/> is route progress 0..1 (arc / track length).</summary>
    [Serializable]
    public struct DayKey
    {
        public float Fraction;
        [Tooltip("Sun height above the horizon (deg). Low values = long shadows; at deep dusk this is the cool 'moon' fill, not a real sun.")]
        public float SunElevation;
        public Color SunColor;
        public float SunIntensity;
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;
        [Tooltip("Fog / haze / horizon colour.")]
        public Color Haze;
        [Tooltip("Multiplier on the graphics-settings fog density.")]
        public float FogDensityMul;
        [Tooltip("Skybox exposure and tint (Skybox/Panoramic).")]
        public float SkyExposure;
        public Color SkyTint;
        [Range(0f, 1f)] public float ReflectionMul;
        [Tooltip("0 = daylight, 1 = deep dusk. Drives fireflies and the camp glow.")]
        [Range(0f, 1f)] public float Night;
    }

    /// <summary>
    /// The day drifting over the run: starts mid-morning at Base Camp, golden hour by the later route, deep-blue dusk at the harbour. Pure data plus
    /// <see cref="Evaluate"/>; the Game layer's DayCycle applies it from route progress. Tunables live in the asset
    /// <c>ScriptableObjects/Resources/DayCycle/DayCycleConfig</c>. Floor: the darkest ambient is still bright enough that the road reads without the lamp bar.
    /// </summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Day Cycle Config", fileName = "DayCycleConfig")]
    public sealed class DayCycleConfig : ScriptableObject
    {
        private static DayCycleConfig _active;

        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _active = null; }

        public static DayCycleConfig Active
        {
            get
            {
                if (_active != null) return _active;
                _active = Resources.Load<DayCycleConfig>("DayCycle/DayCycleConfig");
                if (_active == null) { _active = CreateInstance<DayCycleConfig>(); _active.hideFlags = HideFlags.HideAndDontSave; }
                return _active;
            }
        }

        [Tooltip("Seconds for the light to catch up after a big jump in progress (respawn, warp).")]
        public float CatchUpSeconds = 2.5f;

        public DayKey[] Keys = Defaults();

        public static DayKey[] Defaults()
        {
            return new[]
            {
                Key(0.00f, 27f, new Color(1f, 0.90f, 0.76f), 1.8f, new Color(0.62f, 0.74f, 0.88f), new Color(0.66f, 0.76f, 0.52f), new Color(0.42f, 0.36f, 0.22f), new Color(0.78f, 0.82f, 0.72f), 1.0f, 1.0f, new Color(0.5f, 0.5f, 0.5f), 1f, 0f),
                Key(0.35f, 33f, new Color(1f, 0.92f, 0.78f), 1.9f, new Color(0.62f, 0.74f, 0.88f), new Color(0.66f, 0.76f, 0.52f), new Color(0.42f, 0.36f, 0.22f), new Color(0.78f, 0.82f, 0.72f), 1.0f, 1.0f, new Color(0.5f, 0.5f, 0.5f), 1f, 0f),
                Key(0.62f, 14f, new Color(1f, 0.68f, 0.38f), 1.9f, new Color(0.56f, 0.60f, 0.76f), new Color(0.64f, 0.56f, 0.38f), new Color(0.38f, 0.28f, 0.18f), new Color(0.88f, 0.68f, 0.48f), 1.15f, 0.9f, new Color(0.55f, 0.46f, 0.42f), 0.8f, 0.12f),
                Key(0.82f, 5f, new Color(1f, 0.46f, 0.24f), 1.1f, new Color(0.34f, 0.37f, 0.58f), new Color(0.40f, 0.34f, 0.34f), new Color(0.22f, 0.17f, 0.15f), new Color(0.58f, 0.40f, 0.40f), 1.3f, 0.5f, new Color(0.5f, 0.42f, 0.5f), 0.5f, 0.5f),
                Key(1.00f, 26f, new Color(0.66f, 0.77f, 1f), 1.6f, new Color(0.44f, 0.54f, 0.76f), new Color(0.42f, 0.49f, 0.60f), new Color(0.29f, 0.29f, 0.33f), new Color(0.19f, 0.28f, 0.42f), 1.05f, 0.42f, new Color(0.38f, 0.44f, 0.64f), 0.8f, 1f),
            };
        }

        private static DayKey Key(float f, float elev, Color sun, float sunI, Color sky, Color eq, Color gr, Color haze, float fog, float exposure, Color tint, float refl, float night)
        {
            return new DayKey { Fraction = f, SunElevation = elev, SunColor = sun, SunIntensity = sunI, AmbientSky = sky, AmbientEquator = eq, AmbientGround = gr, Haze = haze, FogDensityMul = fog, SkyExposure = exposure, SkyTint = tint, ReflectionMul = refl, Night = night };
        }

        /// <summary>Linear blend of the two keys around <paramref name="fraction"/> (clamped). Keys must be ordered by Fraction.</summary>
        public DayKey Evaluate(float fraction)
        {
            DayKey[] k = Keys;
            if (k == null || k.Length == 0) return default;
            if (fraction <= k[0].Fraction || k.Length == 1) return k[0];
            for (int i = 1; i < k.Length; i++)
            {
                if (fraction > k[i].Fraction) continue;
                float t = Mathf.Clamp01((fraction - k[i - 1].Fraction) / Mathf.Max(1e-5f, k[i].Fraction - k[i - 1].Fraction));
                t = t * t * (3f - 2f * t);
                DayKey a = k[i - 1], b = k[i];
                return new DayKey
                {
                    Fraction = fraction,
                    SunElevation = Mathf.Lerp(a.SunElevation, b.SunElevation, t),
                    SunColor = Color.Lerp(a.SunColor, b.SunColor, t),
                    SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t),
                    AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                    AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
                    AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                    Haze = Color.Lerp(a.Haze, b.Haze, t),
                    FogDensityMul = Mathf.Lerp(a.FogDensityMul, b.FogDensityMul, t),
                    SkyExposure = Mathf.Lerp(a.SkyExposure, b.SkyExposure, t),
                    SkyTint = Color.Lerp(a.SkyTint, b.SkyTint, t),
                    ReflectionMul = Mathf.Lerp(a.ReflectionMul, b.ReflectionMul, t),
                    Night = Mathf.Lerp(a.Night, b.Night, t),
                };
            }
            return k[k.Length - 1];
        }
    }
}
