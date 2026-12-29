Shader "FragileCargo/RockLit"
{
    // Boulders and outcrops: triplanar world-space rock photo (no UV stretching on the faceted Synty meshes), organic normal warp that breaks the flat facets,
    // radial "rounded" shading, moss on upward faces, soil darkening at the base, per-instance tint. Forward lit with the main light + SH. Instancing-friendly.
    Properties
    {
        _BaseMap("Atlas (unused, kept for compatibility)", 2D) = "white" {}
        _RockMap("Rock albedo (triplanar)", 2D) = "gray" {}
        _RockNormal("Rock normal (triplanar)", 2D) = "bump" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("unused", Range(0,1)) = 0.45
        _Variation("Per-instance colour variation", Range(0,1)) = 0.5
        _Wrap("Sun light wrap", Range(0,1)) = 0.25
        _Tile("Texture tiles per metre", Float) = 0.28
        _Round("Rounded-normal blend", Range(0,1)) = 0.5
        _Warp("Normal noise warp", Range(0,1)) = 0.55
        _Moss("Moss on top faces", Range(0,1)) = 0.55
        _UseVC("Vertex colour: g wet base, b moss streak, a root", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
    TEXTURE2D(_RockNormal); SAMPLER(sampler_RockNormal);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half _Cutoff;
        half _Variation;
        half _Wrap;
        float _Tile;
        half _Round;
        half _Warp;
        half _Moss;
        half _UseVC;
    CBUFFER_END
    float _VegNearFade;
    void VegNearFade(float3 positionWS, float4 positionCS)
    {
        if (_VegNearFade <= 0.0) return;
        float f = saturate((distance(positionWS, _WorldSpaceCameraPos) - _VegNearFade * 0.3) / (_VegNearFade * 0.7));
        float n = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
        clip(f - n);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 originH : TEXCOORD3;   // xyz = instance origin (world), w = per-instance hash
                half fogFactor : TEXCOORD4;
                half ao : TEXCOORD5;
                half4 vc : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p, float2 k) { return frac(sin(dot(p, k)) * 43758.5453); }
            float Hash31(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float VNoise(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash31(i), Hash31(i + float3(1,0,0)), f.x), lerp(Hash31(i + float3(0,1,0)), Hash31(i + float3(1,1,0)), f.x), f.y);
                float b = lerp(lerp(Hash31(i + float3(0,0,1)), Hash31(i + float3(1,0,1)), f.x), lerp(Hash31(i + float3(0,1,1)), Hash31(i + float3(1,1,1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.originH = float4(origin, Hash21(origin.xz, float2(12.9898, 78.233)));
                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
                o.ao = input.color.r;
                o.vc = input.color;
                return o;
            }

            half3 TriNormal(float3 p, float3 w, float3 n, float tile)
            {
                // whiteout-style triplanar normal map blend, returns a world-space normal
                half3 tx = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, p.zy * tile));
                half3 ty = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, p.xz * tile));
                half3 tz = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, p.xy * tile));
                half3 nx = half3(tx.xy + n.zy, abs(tx.z) * n.x);
                half3 ny = half3(ty.xy + n.xz, abs(ty.z) * n.y);
                half3 nz = half3(tz.xy + n.xy, abs(tz.z) * n.z);
                return normalize(nx.zyx * w.x + ny.xzy * w.y + nz.xyz * w.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                VegNearFade(i.positionWS, i.positionCS);
                float3 p = i.positionWS;
                float3 nf = normalize(i.normalWS);
                // soften the flat facets: warp with low-frequency 3D noise, and lean toward a "rounded" radial normal around a point above the pivot
                float3 warp = float3(VNoise(p * 1.7), VNoise(p * 1.7 + 17.3), VNoise(p * 1.7 + 41.9)) * 2.0 - 1.0;
                float3 radial = normalize(p - (i.originH.xyz + float3(0, 0.6, 0)) + 1e-4);
                float3 ns = normalize(nf + warp * _Warp + radial * _Round);
                float3 w = pow(abs(ns), 4.0); w /= (w.x + w.y + w.z);
                float tile = _Tile;
                half3 alb = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.zy * tile).rgb * w.x
                          + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xz * tile).rgb * w.y
                          + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xy * tile).rgb * w.z;
                // a second, coprime scale kills visible tiling
                half3 alb2 = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.zy * tile * 0.37).rgb * w.x
                           + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xz * tile * 0.37).rgb * w.y
                           + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xy * tile * 0.37).rgb * w.z;
                alb = alb * alb2 * 1.9h;
                alb = lerp(dot(alb, half3(0.3h, 0.59h, 0.11h)).xxx, alb, 0.45h);   // the photo is orange: pull it toward grey-brown stone
                half3 n = TriNormal(p, w, ns, tile);

                float hv = i.originH.w;
                half value = 1.0h + (hv - 0.5h) * _Variation * 0.7h;
                half3 hue = lerp(half3(0.9h, 0.95h, 1.05h), half3(1.12h, 1.0h, 0.85h), frac(hv * 7.31));
                alb *= _BaseColor.rgb * value * lerp(half3(1, 1, 1), hue, _Variation);

                // stains: darker streaks in the crevices, moss on top faces, soil at the base
                float cav = VNoise(p * 3.1) * 0.6 + VNoise(p * 7.3) * 0.4;
                alb *= lerp(0.72h, 1.12h, cav);
                half up = saturate(n.y * 1.6h - 0.45h);
                half mossMask = saturate(up * (0.55h + VNoise(p * 2.3 + 9.1) * 0.9h) * _Moss * 2.0h);
                half3 moss = half3(0.12h, 0.15h, 0.075h) * (0.8h + 0.6h * VNoise(p * 9.0));
                alb = lerp(alb, moss, mossMask);
                float below = saturate(1.0 - (p.y - i.originH.y + 0.1) * 0.9);   // within ~1 m of the pivot height
                alb = lerp(alb, half3(0.20h, 0.14h, 0.09h), below * 0.55h * (0.4h + VNoise(p * 4.0)));

                half occMul = 1.0h;
                if (_UseVC > 0.5h)
                {
                    // baked cliff dressing: dark wet base (g), vertical moss/algae streaks (b), hanging roots (a)
                    alb = lerp(alb, alb * half3(0.38h, 0.36h, 0.34h), saturate(i.vc.g) * 0.85h);
                    half streak = saturate(i.vc.b) * (0.5h + 0.5h * VNoise(p * 5.0));
                    alb = lerp(alb, half3(0.12h, 0.19h, 0.07h) * (0.8h + 0.5h * VNoise(p * 11.0)), streak * 0.8h);
                    alb = lerp(alb, half3(0.30h, 0.21h, 0.12h), saturate(i.vc.a));
                    occMul = 0.0h;
                }

                float4 shadowCoord = TransformWorldToShadowCoord(p);
                Light l = GetMainLight(shadowCoord);
                half ndl = dot(n, l.direction);
                half wrap = saturate((ndl + _Wrap) / (1.0h + _Wrap));
                half3 direct = l.color * (wrap * l.shadowAttenuation * l.distanceAttenuation);
                half3 ambient = SampleSH(ns);
                half occ = lerp(lerp(0.55h, 1.0h, saturate((p.y - i.originH.y + 0.5) * 0.8)), 1.0h, occMul < 0.5h ? 1.0h : 0.0h);  // contact darkening near the ground
                half3 col = alb * (direct + ambient) * i.ao * occ;
                {   // wet rock: damp base / algae streaks get a glossy sheen (probe/sky reflection + a sun glint); dry stone keeps a faint satin
                    half wetM = saturate(below * 0.55h + (_UseVC > 0.5h ? i.vc.g * 0.9h + i.vc.b * 0.5h : 0.0h) + 0.12h * VNoise(p * 1.3));
                    half rough = lerp(0.62h, 0.12h, wetM);
                    half3 V = normalize(GetCameraPositionWS() - p);
                    half3 R = reflect(-V, n);
                    half4 enc = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, R, rough * 6.0h);
                    half3 env = DecodeHDREnvironment(enc, unity_SpecCube0_HDR);
                    half fres = 0.035h + 0.965h * pow(1.0h - saturate(dot(n, V)), 5.0h);
                    half3 hv2 = normalize(l.direction + V);
                    half sp = pow(saturate(dot(n, hv2)), lerp(14.0h, 220.0h, wetM)) * (0.04h + 0.9h * wetM);
                    col += env * fres * (1.0h - rough) * (0.35h + wetM) * i.ao + l.color * sp * l.shadowAttenuation * saturate(ndl * 4.0h);
                }
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                VegNearFade(i.positionWS, i.positionCS);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void frag(Varyings i, out half4 outNormalWS : SV_Target0)
            {
                VegNearFade(i.positionWS, i.positionCS);
                float3 normalWS = normalize(i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octN = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(octN * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
