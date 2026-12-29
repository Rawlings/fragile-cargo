// Tyre-track decal strips (TyreTrackDecals): vertex-colour alpha x tread texture alpha, dark earth tint. Depth-biased toward the camera so the ribbon never
// z-fights or hides inside the terrain mesh; no depth write, double sided. Lives in Resources so a player build keeps it (Shader.Find would strip it).
Shader "FragileCargo/TyreTrack"
{
    Properties { _BaseMap("Tread", 2D) = "white" {} _Tint("Tint", Color) = (0.08, 0.05, 0.035, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -4, -16
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _Tint;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.col = i.col; return o; }
            half4 frag(V i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * i.col.a;
                return half4(_Tint.rgb, a);
            }
            ENDHLSL
        }
    }
}
