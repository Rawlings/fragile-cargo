// Vertex-coloured, alpha-blended ground cover (lane WADI): the green carpet of the wadi oasis laid just over the terrain. Colour rgb = tint, alpha = coverage; a noise breaks the edge into
// clumps so the oasis fades into the barren sand without a hard line. Simple sun + ambient lighting and fog; no shadows cast or received.
Shader "FragileCargo/Grass"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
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
                // OASISGROUND: the old two-octave axis-aligned hash lattice (plus an anisotropic 14x3 'blades' term) read as a tiled checker. Now: domain-warped, rotated octaves (no shared axes, no
                // visible repeat), straw / olive hue drift and clumpy density; colour stays desaturated.
                float2 p = i.w.xz; p += 2.3 * (N(p * 0.09 + 3.0) - 0.5) + 0.9 * (N(p * 0.31 + 8.0) - 0.5);
                float2x2 R = float2x2(0.8, -0.6, 0.6, 0.8), R2 = float2x2(0.28, -0.96, 0.96, 0.28);
                float n1 = N(p * 0.33), n2 = N(mul(R, p) * 1.15 + 7.0), n3 = N(mul(R2, p) * 3.9 + 3.0), n4 = N(mul(R, p) * 11.0 + 11.0);
                float m = n1 * 0.34 + n2 * 0.30 + n3 * 0.22 + n4 * 0.14;
                float edge = smoothstep(0.0, 1.0, i.c.a * 1.6 - (1.0 - m) * 0.45);
                if (edge < 0.02) discard;
                float straw = smoothstep(0.42, 0.72, N(mul(R2, p) * 0.17 + 5.0));
                half3 base = lerp(i.c.rgb, i.c.rgb * half3(1.45, 1.22, 0.78), straw * 0.7);
                half3 c = base * (0.50 + 0.85 * m);
                c = lerp(c, dot(c, half3(0.3, 0.5, 0.2)).xxx, 0.18);
                Light l = GetMainLight();
                float3 n = normalize(i.n); if (n.y < 0) n = -n;
                half3 lit = c * (SampleSH(n) + l.color * saturate(dot(n, l.direction)));
                return half4(MixFog(lit, i.fog), saturate(edge));
            }
            ENDHLSL
        }
    }
}
