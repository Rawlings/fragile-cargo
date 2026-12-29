// REVEAL4: lit, two-sided foliage with vertex-shader wind sway (palm fronds, reeds, dry grass, scrub). No textures: colour = _BaseColor (the role colour) with a little per-plant tint.
// Sway weight: _Radial = 1 -> grows with distance from the plant's trunk axis (palm fronds flutter, the crown stays on the trunk); _Radial = 0 -> grows with height above the pivot (grass bends).
// Gusts travel across the map (phase from the pivot's world position), so a grove moves as a wave rather than in lock-step. Supports GPU instancing (ScatterInstancer draws it with RenderMeshInstanced).
Shader "FragileCargo/WindFoliage"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.30, 0.42, 0.14, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.18
        _WindAmp ("Sway amplitude (m)", Float) = 0.35
        _WindSpeed ("Sway speed", Float) = 1.3
        _Radial ("Radial weight (palms)", Range(0, 1)) = 1
        _Reach ("Weight reference length (m)", Float) = 3.5
        _WindDir ("Wind direction (xz)", Vector) = (0.82, 0.57, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor; half _Smoothness; float _WindAmp, _WindSpeed, _Radial, _Reach; float4 _WindDir;
        CBUFFER_END

        float _FcWindPhase;   // global, 0 in the game; the look-shots set it to freeze two different moments of the sway
        float3 Sway(float3 posWS)
        {
            float3 pivot = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float2 wd = normalize(_WindDir.xy + 1e-4);
            float rad = length(posWS.xz - pivot.xz), hgt = max(posWS.y - pivot.y, 0);
            float wr = saturate(rad / _Reach), wh = saturate(hgt / _Reach);
            float w = lerp(wh * wh, wr * wr * (0.4 + 0.6 * wh), _Radial);
            float ph = dot(pivot.xz, wd) * 0.045 + dot(pivot.xz, float2(-wd.y, wd.x)) * 0.02 + frac(sin(dot(pivot.xz, float2(12.9898, 78.233))) * 43758.5) * 6.2831;
            float tt = _Time.y + _FcWindPhase; float t = tt * _WindSpeed;
            float gust = 0.55 + 0.45 * sin(dot(pivot.xz, wd) * 0.03 - tt * 0.45);          // travelling gust front
            float s = (sin(t + ph) * 0.62 + sin(t * 2.31 + ph * 1.7 + posWS.x * 0.4) * 0.28 + sin(t * 4.7 + posWS.z * 1.3) * 0.10) * gust;
            float3 d = float3(wd.x, 0, wd.y) * (0.45 + 0.55 * s) * _WindAmp * w;
            d.y = -abs(s) * _WindAmp * w * 0.22;                                                 // fronds dip as they lean
            d += float3(-wd.y, 0, wd.x) * sin(t * 1.7 + ph) * _WindAmp * w * 0.25;
            return posWS + d;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP   // Unity 6.3 URP keyword (was _FORWARD_PLUS: no matching variant in a Forward+ player = magenta)
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; float tint : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 w = Sway(TransformObjectToWorld(i.p.xyz));
                o.w = w; o.n = TransformObjectToWorldNormal(i.n); o.pos = TransformWorldToHClip(w); o.fog = ComputeFogFactor(o.pos.z);
                o.tint = frac(sin(dot(UNITY_MATRIX_M._m03_m23, float2(3.7, 9.1))) * 917.3);
                return o;
            }
            half4 frag(V i, bool face : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                SurfaceData s = (SurfaceData)0;
                s.albedo = _BaseColor.rgb * (0.86 + 0.28 * i.tint); s.smoothness = _Smoothness; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0;
                d.positionWS = i.w; float3 n = normalize(i.n); n = face ? n : -n; n = normalize(lerp(n, float3(0, 1, 0), 0.55));   // foliage: lean the normal up so cards read lit from any side
                d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.w);
                d.shadowCoord = TransformWorldToShadowCoord(i.w);
                d.fogCoord = i.fog; d.bakedGI = SampleSH(d.normalWS); d.shadowMask = half4(1, 1, 1, 1);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                half4 c = UniversalFragmentPBR(d, s);
                Light l = GetMainLight(d.shadowCoord);
                c.rgb += s.albedo * l.color * l.shadowAttenuation * (saturate(-dot(normalize(i.n), l.direction)) * 0.5 + 0.10);   // light shining through the leaf
                c.rgb = MixFog(c.rgb, i.fog); c.a = 1;
                return c;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 w = Sway(TransformObjectToWorld(i.p.xyz)); float3 n = TransformObjectToWorldNormal(i.n);
                o.pos = TransformWorldToHClip(ApplyShadowBias(w, n, _LightDirection));
                #if UNITY_REVERSED_Z
                o.pos.z = min(o.pos.z, UNITY_NEAR_CLIP_VALUE * o.pos.w);
                #else
                o.pos.z = max(o.pos.z, UNITY_NEAR_CLIP_VALUE * o.pos.w);
                #endif
                return o;
            }
            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.pos = TransformWorldToHClip(Sway(TransformObjectToWorld(i.p.xyz))); return o; }
            half frag(V i) : SV_Target { return i.pos.z; }
            ENDHLSL
        }
    }
}
