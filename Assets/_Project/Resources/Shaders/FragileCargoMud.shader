// Vertex-coloured matt bank skirt (wet mud / sand along the waterline): simple sun + ambient lighting, fog, with a cheap noise mottling so it is never a flat colour.
Shader "FragileCargo/Mud"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+2" "RenderType" = "Transparent" }
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha   // vertex alpha: the water-side edge of the skirt fades out, so no flat shelf with a cut-out outline pokes into the river
        ZWrite Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float4 c : COLOR; float fog : TEXCOORD2; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.p.xyz); o.w = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; o.fog = ComputeFogFactor(o.pos.z); return o; }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float m = N(i.w.xz * 1.7) * 0.6 + N(i.w.xz * 6.3) * 0.4;
                half3 c = i.c.rgb * (0.7 + 0.6 * m);
                Light l = GetMainLight();
                float3 n = normalize(i.n); if (n.y < 0) n = -n;
                half3 lit = c * (SampleSH(n) + l.color * saturate(dot(n, l.direction)));
                return half4(MixFog(lit, i.fog), i.c.a);
            }
            ENDHLSL
        }
    }
}
