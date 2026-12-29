Shader "FragileCargo/HorizonRing"
{
    // HORIZON2: unlit rock colour for the camera-following distant ranges (Own_Desert_HorizonRing). Aerial perspective (haze by layer and height) is applied by Atmosphere.shader, which
    // recognises ring pixels by their horizontal distance (_FcRing); this pass only supplies sandstone strata colour. Opaque + depth-writing so terrain occludes it and the post pass sees real depth.
    Properties { _Low("Foot rock", Color) = (0.62, 0.45, 0.34, 1) _High("Crown rock", Color) = (0.80, 0.60, 0.44, 1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Low; half4 _High;
            CBUFFER_END
            float4 _FcRing;
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            V Vert(A a) { V v; v.ws = TransformObjectToWorld(a.pos.xyz); v.cs = TransformWorldToHClip(v.ws); return v; }
            half4 Frag(V v) : SV_Target
            {
                float y = (v.ws.y - _FcRing.w) / max(_FcRing.y, 1e-3);
                // DUNEMAT: the two sin(y) strata terms aliased into scanlines at ring distance; each now fades to its mean once one pixel spans > ~0.5 rad of its phase
                float fw = fwidth(y);
                float t1 = saturate(1.0 - fw * 0.55 * 2.0), t2 = saturate(1.0 - fw * 1.9 * 2.0);
                float band = 0.5 + 0.5 * sin(y * 0.55) * 0.6 * t1 + 0.2 * sin(y * 1.9 + 1.3) * t2;
                float k = saturate(y / 110.0);
                half3 c = lerp(_Low.rgb, _High.rgb, k) * (0.9 + 0.1 * band);
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; };
            V Vert(A a) { V v; v.cs = TransformObjectToHClip(a.pos.xyz); return v; }
            half Frag(V v) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
