// REALISM3 heat shimmer: a camera-following screen quad that ripples the picture only where the scene is far away (> _Near m) and the view grazes the ground (just below the horizon).
Shader "FragileCargo/HeatHaze"
{
    Properties { _Near ("Start distance (m)", Float) = 180 _Amount ("Distortion (uv)", Float) = 0.0035 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Near;
                half _Amount;
            CBUFFER_END
            struct A { float4 p : POSITION; };
            struct V { float4 pos : SV_POSITION; float4 sp : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.p.xyz); o.sp = ComputeScreenPos(o.pos); o.w = TransformObjectToWorld(i.p.xyz); return o; }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float2 uv = i.sp.xy / i.sp.w;
                float raw = SampleSceneDepth(uv);
                float eye = LinearEyeDepth(raw, _ZBufferParams);
                float far = step(0.00001, raw) * smoothstep(_Near, _Near * 3.0, eye);
                float3 dir = normalize(i.w - _WorldSpaceCameraPos);
                float band = smoothstep(0.0, -0.01, dir.y) * smoothstep(-0.16, -0.05, dir.y);   // below the horizon only, fading with steeper view
                float t = _Time.y;
                float2 q = float2(uv.x * 38.0, uv.y * 120.0 - t * 1.6);
                float2 d = float2(N(q) - 0.5, N(q + 17.3 + float2(t * 0.4, 0)) - 0.5);
                float2 off = d * _Amount * far * band * (1.0 + 0.02 * eye / _Near);
                return half4(SampleSceneColor(uv + off), saturate(far * band * 6.0));
            }
            ENDHLSL
        }
    }
}
