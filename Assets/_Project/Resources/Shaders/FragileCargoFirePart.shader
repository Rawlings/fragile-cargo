// Unlit soft particle shader for campfire flames/embers/smoke. Lives in Resources so a player build never strips it.
// _SrcB/_DstB: additive = One/One, smoke = SrcAlpha/OneMinusSrcAlpha. Output is tex * vertex colour * tint, alpha-weighted.
Shader "FragileCargo/FirePart"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcB ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstB ("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "FirePart"
            Blend [_SrcB] [_DstB]
            ZWrite Off
            Cull Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
            CBUFFER_END
            struct A { float4 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            V vert(A a) { V v; v.pos = TransformObjectToHClip(a.pos.xyz); v.col = a.col; v.uv = TRANSFORM_TEX(a.uv, _MainTex); return v; }
            half4 frag(V v) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv);
                half4 c = t * v.col * _Tint;
                half a = c.a;
                return half4(c.rgb * a, a);
            }
            ENDHLSL
        }
    }
}
