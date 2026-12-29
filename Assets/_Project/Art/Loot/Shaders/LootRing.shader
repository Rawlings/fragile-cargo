// Soft additive ground glow for loot piles: a radial falloff plus a faint ring, on a flat quad (no texture, no hard edge, fades to 0 well inside the quad).
Shader "FragileCargo/LootRing"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1.0, 0.78, 0.32, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Ring"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.uv * 2.0 - 1.0);
                float body = pow(saturate(1.0 - d), 2.2) * 0.45;                 // soft pool of light
                float ring = exp(-pow((d - 0.62) * 7.0, 2.0)) * 0.55;            // faint ring so it reads as a marker, not a blob
                float edge = 1.0 - smoothstep(0.80, 0.98, d);                    // hard zero before the quad edge
                return half4(_Color.rgb, saturate((body + ring) * edge * _Intensity));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
