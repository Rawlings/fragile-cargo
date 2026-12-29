// POLISH6: soft camera-facing dust puff. Alpha-blended billboard with a procedural noisy radial falloff (no texture, so no cut-out edge),
// depth-faded against the scene (soft particles: no hard intersection line with ground or rock) and faded out near the camera (the rig can pass through).
// Used by the Sunken City dust bank. Unlit, tinted warm, ZWrite off.
// DUSTFX: the bank now moves and has volume. Noise scrolls and the puff outline breathes (slow billow), the sample space swirls (faster near the core), and each puff is lit
// as if it were a soft sphere: a pseudo-normal (screen uv + noise gradient) against the main light gives a bright sun side with a warm rim, a cool dark underside, and a
// thin silver lining where the sun is behind the puff. Still one alpha-blended quad per puff, no extra passes or textures (overdraw unchanged).
Shader "FragileCargo/DustPuff"
{
    Properties
    {
        _Tint("Tint", Color) = (0.84, 0.68, 0.50, 1)
        _Density("Peak alpha", Range(0, 1)) = 0.55
        _SoftDist("Depth fade distance (m)", Float) = 7
        _NearFade("Camera fade distance (m)", Float) = 14
        _Billow("Noise billow", Range(0, 1)) = 0.55
        _Swirl("Swirl (rad)", Range(0, 2)) = 0.7
        _Speed("Animation speed", Range(0, 2)) = 0.35
        _Shade("Lit/shadow contrast", Range(0, 1)) = 0.85
        _ShadowTint("Shadow side colour", Color) = (0.36, 0.30, 0.30, 1)
        _SunTint("Sun side colour", Color) = (1.0, 0.86, 0.66, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "DustPuff"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; half _Density; float _SoftDist; float _NearFade; half _Billow; half _Swirl; half _Speed; half _Shade; half4 _ShadowTint; half4 _SunTint;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; float3 lightVS : TEXCOORD2; };

            float H(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float VN(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 centre = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float sx = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float sy = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                float3 camRight = normalize(float3(UNITY_MATRIX_V._m00, UNITY_MATRIX_V._m01, UNITY_MATRIX_V._m02));
                float3 camUp = normalize(float3(UNITY_MATRIX_V._m10, UNITY_MATRIX_V._m11, UNITY_MATRIX_V._m12));
                float3 wp = centre + camRight * v.positionOS.x * sx + camUp * v.positionOS.y * sy;
                o.positionCS = TransformWorldToHClip(wp);
                o.uv = v.uv * 2.0 - 1.0;
                // main light direction in camera space (x right, y up, z toward the viewer), so a pseudo-normal built from the billboard uv can be lit without any real normals
                o.lightVS = mul((float3x3)UNITY_MATRIX_V, _MainLightPosition.xyz);
                o.seed = float4(H(centre.xz * 0.137) * 40.0, H(centre.zx * 0.211 + 3.0) * 40.0, H(centre.xz * 0.071 + 9.0), 0);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float r = length(uv);
                if (r >= 1.0) discard;
                float t = _Time.y * _Speed;
                float phase = i.seed.z * 6.2831853;
                // swirl: the sample space winds about the puff centre, more at the core than the rim, and the whole thing turns slowly (direction per puff)
                float dir = (i.seed.z > 0.5) ? 1.0 : -1.0;
                float ang = phase + dir * (t * 0.35 + _Swirl * (1.0 - r) * (1.0 - r) * (0.8 + 0.4 * sin(t * 0.6 + phase)));
                float cs = cos(ang), sn = sin(ang);
                float2 ruv = float2(uv.x * cs - uv.y * sn, uv.x * sn + uv.y * cs);
                // billowy fbm edge as before, but the noise field drifts (two layers at different speeds, opposite ways) so the outline boils slowly
                float2 np = ruv * 2.6 + i.seed.xy;
                float2 drift = float2(t * 0.21, t * 0.13);
                float n = VN(np + drift) * 0.55 + VN(np * 2.1 + 7.0 - drift * 1.7) * 0.30 + VN(np * 4.3 + 13.0 + drift * 2.6) * 0.15;
                float nx = VN(np + drift + float2(0.35, 0)) * 0.55 + VN((np + float2(0.35, 0)) * 2.1 + 7.0 - drift * 1.7) * 0.30;
                float ny = VN(np + drift + float2(0, 0.35)) * 0.55 + VN((np + float2(0, 0.35)) * 2.1 + 7.0 - drift * 1.7) * 0.30;
                float breathe = 1.0 + 0.10 * sin(t * 0.8 + phase * 3.0);   // the puff swells and shrinks a little
                float edge = saturate(1.0 - r * breathe);
                float body = saturate(edge * 1.9 - (1.0 - n) * _Billow * 1.15);
                float a = body * body * (3.0 - 2.0 * body);
                // soft depth fade against opaque geometry
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float myZ = i.positionCS.w;
                float soft = saturate((sceneZ - myZ) / max(_SoftDist, 0.01));
                float nearF = saturate((myZ - 2.0) / max(_NearFade, 0.01));
                // pseudo-normal of a lumpy ball: dome from the uv, tilted by the noise gradient (rotated back into screen space)
                float2 g = float2(n - nx * 0.75, n - ny * 0.75);   // cheap gradient of the first two octaves
                float2 gs = float2(g.x * cs + g.y * sn, -g.x * sn + g.y * cs) * 1.6;
                float3 nrm = normalize(float3(uv * 0.9 + gs, sqrt(saturate(1.0 - r * r * 0.8))));
                float3 L = normalize(i.lightVS);
                float ndl = dot(nrm, L);
                float lit = saturate(ndl * 0.5 + 0.5);
                lit = lit * lit * (3.0 - 2.0 * lit);
                // dark underside: the lower half (screen down, roughly world down for a level camera) loses sun and gains the cool ambient
                float under = saturate(-nrm.y * 0.8) * (1.0 - saturate(L.y * 0.5));
                lit = saturate(lit - under * 0.5 * _Shade);
                float3 shadowCol = _Tint.rgb * _ShadowTint.rgb * 1.6;
                float3 sunCol = _Tint.rgb * _SunTint.rgb * 1.25;
                half3 col = lerp(shadowCol, sunCol, lerp(0.5, lit, _Shade));
                col *= lerp(0.82, 1.1, n);
                // silver lining: where the sun is behind the puff, its rim glows (thin edge, thinner body = more transmitted light)
                float behind = saturate(-L.z);
                float rim = pow(saturate(1.0 - nrm.z), 2.5) * saturate(dot(normalize(uv + 1e-4), normalize(-L.xy + 1e-4)) * 0.5 + 0.5);
                col += _SunTint.rgb * rim * behind * 0.55 * _Shade * _MainLightColor.rgb;
                // thicker core, thinner rim: denser puffs read heavier and make the shaded side visible; the rim stays wispy
                a *= soft * nearF * _Density * lerp(0.8, 1.15, saturate(1.0 - r));
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
