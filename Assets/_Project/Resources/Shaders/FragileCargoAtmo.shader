// REALISM3 desert atmosphere: soft alpha sprite for dust motes / blown sand / dust devils (_Mode 0, radial falloff) and sun shaft cards (_Mode 1, soft across, fading along the length).
// Particle vertex colour tints; fog-aware; no depth write; depth-fades where it meets geometry.
Shader "FragileCargo/Atmo"
{
    Properties
    {
        _Mode ("0 = soft sprite, 1 = light shaft, 2 = dust wall", Float) = 0
        _Soft ("Depth fade distance (m)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" "RenderType" = "Transparent" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Mode;
                half _Soft;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; float4 sp : TEXCOORD1; float3 w : TEXCOORD2; float fog : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.pos = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c; o.sp = ComputeScreenPos(o.pos); o.sp.z = o.pos.w;
                o.w = TransformObjectToWorld(i.p.xyz); o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float2 c = i.uv - 0.5;
                float a;
                half3 col = i.c.rgb;
                Light l = GetMainLight();
                if (_Mode < 0.5)
                {
                    float r = length(c) * 2.0;
                    a = saturate(1.0 - r); a *= a;
                    a *= 0.75 + 0.5 * N(i.w.xz * 0.35 + i.w.y * 0.2);   // billowy, not a perfect disc
                    col *= max(SampleSH(float3(0, 1, 0)) * 0.6 + l.color * 0.55, half3(0.78, 0.74, 0.66));   // never darker than warm sand: the blue ambient + fog tint drew far dust devils as a dark blue smear
                }
                else if (_Mode < 1.5)
                {
                    // shaft: uv.x across, uv.y along. Gaussian across, long fade at both ends, slow streaking so a card never reads as a flat bar
                    float across = exp(-pow(c.x * 3.6, 2.0));
                    float along = smoothstep(0.0, 0.25, i.uv.y) * (1.0 - smoothstep(0.55, 1.0, i.uv.y));
                    float streak = 0.55 + 0.9 * N(float2(i.uv.x * 9.0 + i.w.x * 0.02, i.uv.y * 2.0 + _Time.y * 0.05));
                    a = across * along * streak;
                    col = l.color * half3(1.0, 0.86, 0.62) * 1.1;
                }
                else
                {
                    // dust wall: tall noisy curtain, dense at the foot and ragged on top
                    float h = i.uv.y;
                    float n = N(float2(i.uv.x * 40.0 + _Time.y * 0.02, h * 6.0)) * 0.55 + N(float2(i.uv.x * 110.0, h * 14.0 - _Time.y * 0.05)) * 0.3 + 0.15;
                    a = 0.8 * saturate((n - h * 0.95) * 2.6) * smoothstep(0.0, 0.3, i.uv.x) * (1.0 - smoothstep(0.7, 1.0, i.uv.x));
                    col = lerp(half3(0.95, 0.74, 0.50), half3(1.0, 0.86, 0.68), h) * (SampleSH(float3(0, 1, 0)) * 0.55 + l.color * 0.6);
                }
                // depth fade against geometry (soft contact)
                float2 suv = i.sp.xy / i.sp.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float soft = saturate((sceneEye - i.sp.z) / max(_Soft, 0.01));
                if (_Mode > 1.5) soft = 1.0;   // the wall is 1.5 km off: it sits behind terrain only where the terrain really is nearer
                if (_Mode > 1.5) soft = step(i.sp.z, sceneEye + 0.01) ;
                a *= soft * i.c.a;
                if (_Mode < 0.5) a *= saturate(i.fog * 0.7 + 0.3);   // soft sprites fade with distance instead of tinting toward the (blue) fog colour
                else col = MixFog(col, i.fog);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
