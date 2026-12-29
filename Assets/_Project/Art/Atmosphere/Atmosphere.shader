Shader "Hidden/FragileCargo/Atmosphere"
{
    // One full-screen pass before post-processing (cost: 1 depth read + ~10 depth taps for shafts, ~0.3 ms on Apple Silicon at 1080p):
    //  - exponential HEIGHT fog (thick in the valleys and the gorge, thin on the ridge) integrated analytically along the view ray
    //  - warm in-scatter toward the sun, cool toward the opposite sky (the "sun-side haze")
    //  - screen-space light shafts: sky visibility sampled along the line to the sun, so light pours through canopy gaps
    Properties
    {
        _HazeColor("Haze colour", Color) = (0.74, 0.80, 0.78, 1)
        _RidgeTint("Far ridge tint (x haze)", Color) = (0.52, 0.66, 0.60, 1)
        _RidgeMix("Far ridge strength", Float) = 1
        _RidgeGrain("Far ridge grain", Float) = 0.16
        _RidgeMode("0 forest ridges, 1 desert mesa backdrop", Float) = 0
        _GroundY("Backdrop ground height", Float) = 5
        _FogBaseY("Fog reference height", Float) = 20
        _FogFalloff("Height falloff (1/m)", Float) = 0.022
        _FogDensity("Density at reference height (1/m)", Float) = 0.0016
        _SunScatter("Sun in-scatter", Float) = 0.9
        _Shafts("Light shaft strength", Float) = 0.55
        _Glow("Sun glow / lens flare", Float) = 0.6
        _WetY("Wet ground max height", Float) = 1.2
        _Wet("Wet sheen strength", Float) = 0.35
        _Lift("Shadow lift", Float) = 0.05
        _Aerial("Aerial perspective (0 off, 1 Amazon): far = lighter, bluer, desaturated", Float) = 0
        _AerialK("Aerial distance coefficient (1/m)", Float) = 0.0011
        _AerialH("Aerial valley contrast (1/m): bigger = troughs denser than crests", Float) = 0.011
        _AerialRefY("Aerial reference height (m)", Float) = 20
        _AerialDust("Aerial dust-cloud modulation 0..1 (desert)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "Atmosphere"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            half4 _HazeColor; half4 _RidgeTint; float _RidgeMix; float _RidgeGrain; float _RidgeMode; float _GroundY;
            half4 _FcHaze; float _FcDusk;
            float4 _FcRing;   // HORIZON2: x = outer ring radius (m), y = height scale, z = ring present (HorizonRing.cs)
            float _Aerial; float _AerialK, _AerialH, _AerialRefY, _AerialDust; float _FogBaseY, _FogFalloff, _FogDensity, _SunScatter, _Shafts, _Glow, _WetY, _Wet, _Lift;

            half3 HazeC() { return lerp(_HazeColor.rgb, _FcHaze.rgb, _FcDusk); }
            half3 haze_fill() { return HazeC(); }

            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                float4 h = frac(sin(float4(dot(i, float2(12.9898, 78.233)), dot(i + float2(1, 0), float2(12.9898, 78.233)), dot(i + float2(0, 1), float2(12.9898, 78.233)), dot(i + float2(1, 1), float2(12.9898, 78.233)))) * 43758.5453);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            float Sky(float2 uv)
            {
                float d = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                return d < 0.00001 ? 1.0 : 0.0;
            #else
                return d > 0.99999 ? 1.0 : 0.0;
            #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float depth = SampleSceneDepth(uv);
                float isSky = Sky(uv);
                float3 camPos = _WorldSpaceCameraPos;
                float3 wp = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 ray = wp - camPos;
                float dist = length(ray);
                float3 v = ray / max(dist, 1e-3);
                if (isSky > 0.5) { dist = 900.0; wp = camPos + v * dist; }
                float3 L = _MainLightPosition.xyz;
                // HORIZON2: pixels of the distant-range ring (real geometry, three concentric walls) are found by their horizontal distance to the camera
                int ringK = -1; float ringHaze = 0.0;
                if (_FcRing.z > 0.5 && isSky < 0.5)
                {
                    float rh = length(wp.xz - camPos.xz);
                    const float Rf[3] = { 1.0, 0.915, 0.83 };
                    const float Hm[3] = { 210.0, 140.0, 85.0 };
                    const float Ht[3] = { 0.42, 0.50, 0.60 };   // haze share at the crest: far range fades most, near foothills read clearest
                    [unroll] for (int k = 0; k < 3; k++)
                        if (abs(rh - _FcRing.x * Rf[k]) < 0.005 * _FcRing.x) { ringK = k; ringHaze = lerp(0.97, Ht[k], smoothstep(0.0, 0.8, saturate((wp.y - _FcRing.w) / (Hm[k] * _FcRing.y)))); }
                }
                float sunDot = saturate(dot(v, L));

                // Height fog, integral of exp(-k (y - base)) along the ray (clamped so deep valleys don't explode).
                float k = _FogFalloff;
                float y0 = clamp(camPos.y - _FogBaseY, -40.0, 300.0), y1 = clamp(wp.y - _FogBaseY, -40.0, 300.0);
                float dy = y1 - y0;
                float e0 = exp(-k * y0), e1 = exp(-k * y1);
                float avg = abs(dy) < 0.05 ? e0 : (e0 - e1) / (k * dy);
                float fog = 1.0 - exp(-_FogDensity * dist * avg);
                fog *= isSky > 0.5 ? saturate(1.0 - v.y * 4.0) : 1.0;
                // AERIAL: terrain/canopy past ~250 m keeps fading to the haze colour (strong only on the far ridge), so the treeline reads as depth, not as a dark band.
                // MIDDEPTH: progressive 1-exp(-d k) scatter, denser in valleys than on crests, so trees at 100-400 m step lighter/cooler layer by layer and ridges stand out of valley mist.
                float aer = 0.0;
                if (isSky < 0.5 && _Aerial > 0.0)
                {
                    float vh = exp(-clamp(wp.y - _AerialRefY, -40.0, 200.0) * _AerialH);
                    // DESERTHAZE: slow dust-cloud modulation (+-_AerialDust) so equal-distance dunes do not fade in one flat sheet
                    float dust = 1.0 + _AerialDust * (VNoise(wp.xz * 0.0045) - 0.5) * 2.0;
                    aer = 1.0 - exp(-dist * _AerialK * (0.6 + 0.8 * vh) * dust);
                    fog = max(fog, _Aerial * 0.7 * aer);
                }
                if (isSky > 0.5 && _FcRing.z > 0.5) fog = max(fog, 0.97 * pow(1.0 - smoothstep(0.0, 0.14, v.y), 1.4));   // HORIZON2: the sky meets the horizon in the SAME haze colour as the far terrain and the ranges' feet, so no silhouette edge or flat band shows at the horizon
                if (_RidgeMode > 0.5 && isSky < 0.5) { float df = smoothstep(380.0, 1500.0, dist); fog = max(fog, df); }   // SUMMIT2: terrain edge reaches full haze (was 0.9 floor: a hard edge against the ground plane)   // HORIZON: seen from height the exponential height-fog thins out and distant terrain stayed a dark slate wall; aerial perspective needs a distance floor

                // Sun-side warm, shade-side cool in-scatter.
                half3 haze = HazeC();
                half3 warm = _MainLightColor.rgb * half3(1.0, 0.82, 0.62);
                half3 fogCol = lerp(haze * half3(0.92, 0.98, 1.04), haze, saturate(sunDot * 2.0)) + warm * (pow(sunDot, 6.0) * _SunScatter * 0.45 + pow(sunDot, 24.0) * _SunScatter * 0.6);
                // HORIZON (desert): the cool blue-grey haze turned distant terrain into a dark slate slab under warm mesas. Warm the in-scatter towards sand so terrain edge, plain and mesas share one haze.
                if (_RidgeMode > 0.5) fogCol = lerp(fogCol, fogCol * _RidgeTint.rgb * 1.22 + _RidgeTint.rgb * 0.06, 0.62);
                if (_RidgeMode > 0.5) fogCol = lerp(fogCol, fogCol * half3(0.84, 0.94, 1.12), saturate(aer * 1.5) * (1.0 - 0.65 * pow(sunDot, 2.0)));   // DESERTHAZE: dusty blue in the shade/away-from-sun half, warm toward the sun
                else fogCol = lerp(fogCol, fogCol * half3(0.90, 0.97, 1.07), saturate(aer * 1.2));   // far haze is cooler
                half3 col = src.rgb;
                // Lift the darkest values toward a warm-green fill so shade keeps colour instead of crushing to black (foliage/canopy).
                half lum = dot(col, half3(0.299, 0.587, 0.114));
                col += (1.0 - saturate(lum * 3.0)) * _Lift * lerp(half3(0.55, 0.7, 0.5), haze_fill(), 0.5) * (isSky > 0.5 ? 0.0 : 1.0);
                // Wet sheen: low ground near the water (mud banks) catches a soft sky reflection at grazing angles.
                if (isSky < 0.5 && _Wet > 0.0 && ringK < 0)
                {
                    float band = saturate((_WetY - wp.y) / max(_WetY + 0.45, 0.1));
                    float graze = pow(saturate(1.0 - abs(v.y) * 2.2), 2.0);
                    float sheen = band * (0.35 + graze) * (0.4 + 0.6 * pow(sunDot, 3.0));
                    col = lerp(col, col * 0.85, band * 0.5) + HazeC() * half3(0.9, 1.0, 1.1) * sheen * _Wet * 0.5 + warm * pow(sunDot, 8.0) * band * graze * _Wet;
                }
                if (ringK >= 0) fog = ringHaze;
                // AERIAL: scattering removes colour before it adds haze: far shapes are paler and less saturated (starts ~60 m, full at ~1.2 km).
                if (isSky < 0.5 && _Aerial > 0.0)
                {
                    float ap = _Aerial * (1.0 - exp(-dist / 380.0));
                    half l2 = dot(col, half3(0.299, 0.587, 0.114));
                    half3 tgt = half3(l2, l2, l2) * half3(0.96, 1.0, 1.06) + 0.03;
                    // DESERTHAZE: desert far sand loses colour toward the (day-cycle) haze, not a fixed +0.03 grey (which glowed at night)
                    if (_RidgeMode > 0.5) tgt = lerp(half3(l2, l2, l2), fogCol, 0.55) ;
                    col = lerp(col, tgt, ap * (_RidgeMode > 0.5 ? 0.45 : 0.5));
                }
                col = lerp(col, fogCol, saturate(fog));
                if (_RidgeMode > 0.5 && isSky > 0.5 && v.y < 0.0) col = fogCol;   // SUMMIT2: everything below the horizon past the far clip IS the haze (same colour as the fogged terrain edge)

                // Below the horizon the panorama is one flat pale colour (seen from any height past the far clip): paint hazy forested ridges there.
                if (isSky > 0.5 && _RidgeMode > 0.5 && v.y < 0.2 && _FcRing.z < 0.5)
                {
                    // BACKDROP (desert): the sky past the far clip is a hazy sand plain with four layers of real mesa silhouettes (flat tops, steep stepped sides) standing on it at 3.6-12 km.
                    // Geometry is camera-height correct: a mesa at distance D, height h spans tan-elevation -camH/D .. (h-camH)/D, so it never floats and the horizon follows the camera.
                    float2 az = normalize(v.xz + float2(1e-5, 0.0));
                    float t = v.y / max(length(v.xz), 1e-4);
                    float camH = max(camPos.y - _GroundY, 2.0);
                    half3 skyCol0 = col;
                    half3 sandHaze = fogCol * lerp(half3(1, 1, 1), _RidgeTint.rgb * 1.12, 0.22);   // the fogged terrain edge is fogCol: the plain beyond it is the same haze with a hint of sand
                    if (t < 0.0)
                    {
                        float gd = camH / max(-t, 1e-5);                                  // distance at which this ray meets the ground plane
                        col = lerp(fogCol, skyCol0, smoothstep(0.0, 1.0, saturate(gd / 30000.0)));             // melts into the horizon haze: no flat grey sea, no seam
                    }
                    const float Ds[4] = { 10000.0, 7200.0, 5200.0, 3800.0 };
                    const float Hs[4] = { 300.0, 270.0, 245.0, 220.0 };   // LVLCHANGE: lower, so the mesas sit on the horizon instead of hanging above it
                    for (int i = 0; i < 4; i++)
                    {
                        float D = Ds[i];
                        float n = VNoise(az * (2.6 + 1.5 * i) + i * 13.1) * 0.95 + VNoise(az * (11.0 + 3.0 * i) + i * 3.7) * 0.05;   // MAINCHECK6: 0.18 -> 0.05, the fast term pushed n across the butte thresholds and notched the flat tops into stair-steps
                        float hq = 0.05 + 0.95 * smoothstep(0.38, 0.58, n) * (0.62 + 0.38 * smoothstep(0.58, 0.70, n));   // buttes: steep sides, flat tops, a second tier on the tallest
                        float h = Hs[i] * (0.18 + 0.82 * hq) + (VNoise(az * 140.0 + i * 9.0) - 0.5) * 6.0;
                        float top = (h - camH) / D, bas = -camH / D;
                        float aa = 0.0035 + 0.0012 * i;   // softer silhouette edge
                        float m = smoothstep(top + aa, top - aa, t) * smoothstep(bas - aa, bas + aa, t);
                        m *= 1.0 - 0.3 * smoothstep(0.86, 1.0, saturate((t - bas) / max(top - bas, 1e-5)));   // tops fade a little into the haze
                        float hh = saturate((t - bas) / max(top - bas, 1e-5));
                        float band = 0.5 + 0.5 * sin(hh * 17.0 + n * 9.0);
                        half3 rock = lerp(fogCol, _RidgeTint.rgb * dot(fogCol, half3(0.299, 0.587, 0.114)) * 0.82, 0.5) * (0.93 + 0.07 * band) * (1.0 + 0.12 * smoothstep(0.9, 1.0, hh));
                        float hz = 0.90 + 0.03 * i;   // MAINCHECK6: 0.80+0.045i -> 0.90+0.03i, the near mesa layer was still a pale stair-stepped plateau at the right of pyr_start
                        //   // GROUND4: mesas are a hint in the haze (rock share 20 % near layer .. 6 % far), not grey slabs                                  // far layers dissolve more into the haze
                        hz = lerp(1.0, hz, smoothstep(0.55, 1.0, hh));   // GROUND4: only the crown reads, the lower 55 % is pure haze                    // the foot dissolves into valley haze (colour, not alpha: no dark smear)
                        col = lerp(col, lerp(rock, col, hz), m);   // haze target = whatever is behind it, so the foot never leaves a seam
                    }
                }
                else if (isSky > 0.5 && v.y < 0.02 && _RidgeMode < 0.5)
                {
                    float2 az = normalize(v.xz + float2(1e-5, 0.0));
                    half3 forest = fogCol * _RidgeTint.rgb;   // GROUNDFIX: tint is per level (Amazon forest green; desert dusty ochre mesas, no green sea)
                    float below = 0.0;
                    for (int i = 0; i < 4; i++)
                    {
                        float top = -0.002 - 0.016 * i * i * 0.6 - 0.012 * i + (VNoise(az * (7.0 + 4.0 * i) + i * 17.0) - 0.5) * 0.024 + (VNoise(az * 70.0 + i * 5.0) - 0.5) * 0.004;
                        float m = smoothstep(top + 0.0012, top - 0.0012, v.y);
                        // LAYERS: crest of each ridge is the darkest, its foot melts into valley mist; farther layers (low i) are paler. No flat blue sea.
                        float foot = smoothstep(0.0, 0.016 + 0.004 * i, top - v.y);
                        half3 fi = lerp(forest, fogCol, (1.0 - i / 3.0) * 0.45 * _Aerial);
                        col = lerp(col, lerp(col, fi, saturate((0.16 + 0.07 * i) * _RidgeMix * lerp(1.0, 0.45, foot))), m);
                        below = max(below, m);
                    }
                    // canopy grain
                    float g = VNoise(az * 260.0 + v.y * float2(410.0, 530.0)) * 0.65 + VNoise(az * 90.0 - v.y * float2(170.0, 150.0)) * 0.35;
                    col *= 1.0 + (g - 0.5) * _RidgeGrain * below;
                }

                // Screen-space light shafts toward the sun (only when the sun is in front of the camera).
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                if (_Shafts > 0.0 && dot(fwd, L) > 0.05)
                {
                    float4 sc = mul(UNITY_MATRIX_VP, float4(camPos + L * 2000.0, 1.0));
                    float2 sunUV = sc.xy / sc.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    sunUV.y = 1.0 - sunUV.y;
                #endif
                    float2 dir = (sunUV - uv);
                    float len = length(dir);
                    float jitter = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                    const int N = 12;
                    float acc = 0.0;
                    [unroll] for (int i = 0; i < N; i++)
                    {
                        float t = (i + jitter) / N * min(0.55, 0.9 / max(len, 0.01) * 0.5);
                        acc += Sky(uv + dir * t) * (1.0 - (float)i / N * 0.7);
                    }
                    acc /= N * 0.65;
                    float falloff = saturate(1.0 - len * 0.9);
                    float shaft = acc * falloff * pow(saturate(dot(v, L)), 2.0) * (isSky > 0.5 ? 0.0 : 1.0);
                    col += warm * shaft * _Shafts;
                }
                // Sun glow + soft lens flare (ghosts mirrored through the screen centre), gated by sun being ahead.
                if (_Glow > 0.0 && dot(fwd, L) > 0.0)
                {
                    float4 sc2 = mul(UNITY_MATRIX_VP, float4(camPos + L * 2000.0, 1.0));
                    float2 s2 = sc2.xy / sc2.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    s2.y = 1.0 - s2.y;
                #endif
                    float asp = _ScreenParams.x / _ScreenParams.y;
                    float2 d = (uv - s2) * float2(asp, 1.0);
                    float r = length(d);
                    float occl = (isSky > 0.5 ? 1.0 : 0.35);
                    half3 sunC = half3(1.0, 0.82, 0.55);
                    half3 g = sunC * (exp(-r * 5.0) * 0.45 + exp(-r * 22.0) * 0.5) * occl;
                    float vis = saturate(dot(fwd, L) * 3.0) * saturate(1.5 - length(s2 - 0.5) * 1.2);
                    col += g * _Glow * vis;
                }
                if (_RidgeMode > 0.5 && isSky < 0.5)
                {
                    // BACKDROP: soft shoulder so sun-lit sand/salt + glow never clip to flat white (desert only)
                    float l2 = dot(col, half3(0.299, 0.587, 0.114)); float ex = max(l2 - 1.05, 0.0);
                    col *= (l2 - ex + ex / (1.0 + ex * 1.6)) / max(l2, 1e-3);
                }
                return half4(col, src.a);
            }
            ENDHLSL
        }
    }
}
