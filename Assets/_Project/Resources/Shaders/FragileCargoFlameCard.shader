// SUMMITFX: camera-facing (cylindrical billboard) flame card. One quad = one flame tongue: a teardrop mask whose lookup is bent by two scrolling noise octaves and eroded
// toward the tip, then a white-yellow / orange / red ramp. Premultiplied blend with the hot core weighted toward additive so it holds up in daylight. Lives in Resources so a
// player build never strips it. Per-card variety comes from _Seed/_Speed on its own material. Unit quad (built-in Quad, y in -0.5..0.5): the card's base sits on the pivot.
Shader "FragileCargo/FlameCard"
{
    Properties
    {
        _Mask ("Flame mask (R)", 2D) = "white" {}
        _Noise ("Tileable noise (R)", 2D) = "gray" {}
        _Seed ("Seed", Float) = 0
        _Speed ("Scroll speed", Float) = 0.9
        _Core ("Core", Color) = (1.0, 0.93, 0.65, 1)
        _Mid ("Mid", Color) = (1.0, 0.52, 0.10, 1)
        _Edge ("Edge", Color) = (0.75, 0.16, 0.03, 1)
        _Intensity ("Intensity", Float) = 1.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "FlameCard"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                half4 _Core, _Mid, _Edge;
                float _Seed, _Speed, _Intensity;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A a)
            {
                float3 o = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float sx = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float sy = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                float3 right = normalize(float3(UNITY_MATRIX_V._m00, 0, UNITY_MATRIX_V._m02));
                float3 w = o + right * (a.pos.x * sx) + float3(0, 1, 0) * ((a.pos.y + 0.5) * sy);
                V v; v.pos = TransformWorldToHClip(w); v.uv = a.uv; return v;
            }
            half4 frag(V v) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 uv = v.uv;
                float n1 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * float2(0.9, 0.55) + float2(_Seed, -t)).r;
                float n2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * float2(1.7, 1.1) + float2(_Seed * 1.7 + 0.31, -t * 1.8)).r;
                float2 b = uv;
                b.x += (n1 - 0.5) * 0.34 * uv.y + sin(t * 3.0 + _Seed * 6.0 + uv.y * 4.0) * 0.03 * uv.y;   // sway grows toward the tip
                float mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, b).r;
                float heat = saturate(mask * (0.55 + n2 * 0.95) * (1.1 - uv.y * 0.35));
                float flame = smoothstep(0.16, 0.62, heat);
                half3 col = lerp(_Edge.rgb, _Mid.rgb, smoothstep(0.18, 0.5, heat));
                col = lerp(col, _Core.rgb, smoothstep(0.55, 0.92, heat) * (1.0 - uv.y * 0.5));
                float a = flame * (1.0 - smoothstep(0.5, 1.0, heat) * 0.65);   // hot core adds light, the cooler rim occludes
                return half4(col * flame * _Intensity, a);
            }
            ENDHLSL
        }
    }
}
