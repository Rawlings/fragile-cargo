// Soft additive light shaft for loot piles. Put it on a single quad (Loot_Beam.asset: x -0.5..0.5, y 0..1, scaled to width x height).
// The quad turns about its own Y axis to face the camera, so one quad reads as a round shaft from every side.
// Brightest at the foot, fading out at the top and over the last few cm at the bottom; soft gaussian sides; fades out when the camera is close (never a white-out).
Shader "FragileCargo/LootBeam"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1.0, 0.80, 0.38, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.6
        _Sides ("Side softness", Range(1, 12)) = 4.5
        _FootFade ("Foot fade (fraction of height)", Range(0.001, 0.3)) = 0.06
        _TopStart ("Top fade starts at", Range(0, 0.95)) = 0.15
        _NearFade ("Fade out when closer than (m)", Range(0, 8)) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Beam"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity, _Sides, _FootFade, _TopStart, _NearFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float camDist : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float sx = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float sy = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                float3 toCam = _WorldSpaceCameraPos - origin;
                float3 flat = float3(toCam.x, 0, toCam.z);
                float3 right = normalize(cross(float3(0, 1, 0), flat + float3(1e-4, 0, 1e-4)));
                float3 world = origin + right * (i.positionOS.x * sx) + float3(0, 1, 0) * (i.positionOS.y * sy);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = i.uv;
                o.camDist = length(toCam);
                return o;
            }

            float H21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 f = frac(p), c = floor(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(H21(c), H21(c + float2(1, 0)), f.x), lerp(H21(c + float2(0, 1)), H21(c + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float u = i.uv.x * 2.0 - 1.0, v = saturate(i.uv.y);
                float side = exp(-u * u * _Sides);                                   // soft gaussian cross-section
                float foot = smoothstep(0.0, _FootFade, v);                          // no hard line where it meets the ground
                float top = 1.0 - smoothstep(_TopStart, 1.0, v);                     // long fade to nothing at the top
                float near = saturate((i.camDist - 1.0) / max(_NearFade, 0.01));     // never fills the screen when you stand in it
                // God-ray life: slow vertical streaks drifting upward, a pulsing breath, and a few rising dust motes; the core runs hotter (whiter) than the edges.
                float t = _Time.y;
                float streak = VNoise(float2(u * 5.0 + 3.0, v * 2.2 - t * 0.35)) * 0.6 + VNoise(float2(u * 11.0, v * 4.0 - t * 0.6)) * 0.4;
                float breath = 0.88 + 0.12 * sin(t * 1.7 + H21(float2(unity_ObjectToWorld._m03, unity_ObjectToWorld._m23)) * 6.28);
                float2 mc = float2(u * 9.0, v * 14.0 - t * 0.8);
                float mote = smoothstep(0.93, 1.0, H21(floor(mc))) * smoothstep(0.35, 0.0, length(frac(mc) - 0.5));
                float a = side * foot * top * top * near * _Intensity * lerp(0.55, 1.25, streak) * breath;
                a += mote * side * top * near * _Intensity * 1.5;
                half3 hot = lerp(_Color.rgb, half3(1.0h, 0.96h, 0.85h), saturate(side * side * (1.0 - v) * 0.6));
                return half4(hot, saturate(a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
