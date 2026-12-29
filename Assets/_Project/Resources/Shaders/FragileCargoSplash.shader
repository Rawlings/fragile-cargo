// Unlit soft particle for water spray and wake: texture alpha x vertex colour, alpha blend, no depth write. Lives in Resources so a player build keeps it
// (the stock URP particle shader is not referenced by any asset and was stripped, which is why the splash was never seen).
Shader "FragileCargo/Splash"
{
    Properties { _MainTex ("Sprite", 2D) = "white" {} _Tint ("Light tint", Color) = (1,1,1,1) [HideInInspector] _DstBlend ("Dst blend (10 alpha, 1 additive)", Float) = 10 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha [_DstBlend]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            half4 _Tint;
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return half4(i.color.rgb * _Tint.rgb, c.a * i.color.a * _Tint.a);
            }
            ENDHLSL
        }
    }
}
