using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>
    /// GRADE: data-driven per-zone light for the desert (it has no DayCycle). One row per <see cref="DesertBiomes.Zone"/>; the grade at a route arc blends the two nearest
    /// zone rows over <see cref="BlendRun"/> m around each shared edge so the light never pops. Pure and deterministic (Tests/EditMode/Core/DesertZoneGradeTests); the runtime
    /// driver is Game.Art.DesertZoneGrade. Values are DELTAS on the baked grade (VisualSetup: ACES, sun 1.9, bloom 0.16) so a zero row is "the base look".
    /// </summary>
    [global::FragileCargo.Core.AllowStatic("Pure zone grade table.")]
    public static class DesertZoneGradeTable
    {
        public struct Grade
        {
            public float Exposure;      // EV added to the volume's post exposure
            public float Saturation;    // added to ColorAdjustments saturation (-100..100)
            public float Temperature;   // added to WhiteBalance temperature
            public float SunScale;      // multiplier on the baked sun intensity
            public float Bloom;         // multiplier on the baked bloom intensity
            public float HazeWarmth;    // -1 cool blue haze .. +1 warm dust haze (fog colour shift)
            public float ShadowCool;    // multiplier on the cool ambient sky fill (more = bluer, deeper shade)
        }

        /// <summary>Blend window (m of route) centred on each zone edge.</summary>
        public const float BlendRun = 260f;

        private static readonly Grade[] Rows =
        {
            /* Pyramid    */ new Grade { Exposure =  0.00f, Saturation = -10f, Temperature =  4f, SunScale = 1.00f, Bloom = 1.0f, HazeWarmth =  0.0f, ShadowCool = 1.00f },   // plateau / spiral: clear, high, crisp
            /* SaltFlat   */ new Grade { Exposure = -0.30f, Saturation = -18f, Temperature =  1f, SunScale = 0.82f, Bloom = 0.6f, HazeWarmth = -0.2f, ShadowCool = 1.10f },   // white ground bounces: pull exposure and bloom so it does not clip
            /* DuneSea    */ new Grade { Exposure = -0.05f, Saturation =  -8f, Temperature =  8f, SunScale = 1.00f, Bloom = 0.9f, HazeWarmth =  0.5f, ShadowCool = 1.05f },   // warm gold dunes, long blue-violet shade
            /* Wadi       */ new Grade { Exposure = -0.05f, Saturation =  -6f, Temperature =  1f, SunScale = 0.95f, Bloom = 0.8f, HazeWarmth =  0.0f, ShadowCool = 1.10f },   // valley: cooler, a touch greener
            /* Badlands   */ new Grade { Exposure =  0.00f, Saturation = -10f, Temperature =  6f, SunScale = 1.00f, Bloom = 0.9f, HazeWarmth =  0.4f, ShadowCool = 1.00f },   // dry, dusty, flat light
            /* Canyon     */ new Grade { Exposure =  0.18f, Saturation = -22f, Temperature = -3f, SunScale = 0.75f, Bloom = 0.5f, HazeWarmth =  0.1f, ShadowCool = 1.35f },   // red walls are the saturation problem: bounce light is the story, sun is partial
            /* SunkenCity */ new Grade { Exposure =  0.05f, Saturation = -14f, Temperature =  5f, SunScale = 0.90f, Bloom = 0.7f, HazeWarmth =  0.6f, ShadowCool = 1.10f },   // dusty basin haze
            /* SaltPan    */ new Grade { Exposure = -0.35f, Saturation = -12f, Temperature = -2f, SunScale = 0.80f, Bloom = 0.5f, HazeWarmth = -0.4f, ShadowCool = 1.15f },   // dry-lake glare: cool white, restrained
            /* Oasis      */ new Grade { Exposure = -0.05f, Saturation =  -2f, Temperature =  3f, SunScale = 0.95f, Bloom = 0.20f, HazeWarmth = -0.1f, ShadowCool = 1.10f },   // fresh green gorge, softer light; OASIS: bloom 0.8 -> 0.20 (the sun disc was a large white haze in g9)
        };

        public static Grade Row(DesertBiomes.Zone z) => Rows[(int)z];

        /// <summary>Zone index weights at route arc <paramref name="s"/>: returns the lower zone, and t in 0..1 toward the next one (smoothstep over <see cref="BlendRun"/>).</summary>
        public static void Locate(float s, out int zone, out float t)
        {
            zone = 0; t = 0f;
            for (int e = 0; e < DesertBiomes.EdgeControl.Length; e++)
            {
                float edge = DesertBiomes.Edge(e);
                if (s < edge - BlendRun * 0.5f) { zone = e; t = 0f; return; }
                if (s < edge + BlendRun * 0.5f)
                {
                    float x = (s - (edge - BlendRun * 0.5f)) / BlendRun;
                    zone = e; t = x * x * (3f - 2f * x); return;
                }
            }
            zone = DesertBiomes.EdgeControl.Length; t = 0f;
        }

        public static Grade At(float s)
        {
            Locate(s, out int z, out float t);
            Grade a = Rows[z];
            if (t <= 0f || z + 1 >= Rows.Length) return a;
            return Lerp(a, Rows[z + 1], t);
        }

        public static Grade Lerp(Grade a, Grade b, float t) => new Grade
        {
            Exposure = Mathf.Lerp(a.Exposure, b.Exposure, t), Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t), Temperature = Mathf.Lerp(a.Temperature, b.Temperature, t),
            SunScale = Mathf.Lerp(a.SunScale, b.SunScale, t), Bloom = Mathf.Lerp(a.Bloom, b.Bloom, t), HazeWarmth = Mathf.Lerp(a.HazeWarmth, b.HazeWarmth, t), ShadowCool = Mathf.Lerp(a.ShadowCool, b.ShadowCool, t),
        };
    }
}
