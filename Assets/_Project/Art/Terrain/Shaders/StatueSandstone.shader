Shader "FragileCargo/StatueSandstone"
{
    // COLFACE: the Colossus / ruin sandstone. Same triplanar sandstone photo grain as CanyonWall, but a SANDY palette from _BaseColor (no red strata remap), subtle world-Y strata at statue scale,
    // and baked vertex colour from Tools/blender/props_colossus.py: r = ambient occlusion / cavity (kills the flat look when backlit), g = tone (0.5 neutral, <0.5 darker stripe, >0.5 lighter).
    Properties
    {
        _BaseMap("unused", 2D) = "white" {}
        _RockMap("Rock albedo (triplanar)", 2D) = "gray" {}
        _RockNormal("Rock normal (triplanar)", 2D) = "bump" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Tile("Texture tiles per metre", Float) = 0.21
        _Wrap("Sun light wrap", Range(0,1)) = 0.2
        _BumpScale("Normal strength", Range(0,2)) = 1.0
        _BandScale("Strata bands per metre", Float) = 0.55
        _BandContrast("Strata tone contrast", Range(0,1)) = 0.22
        _AOStrength("AO strength", Range(0,1)) = 0.85
        _Fill("Shade fill (warm bounce)", Range(0,1)) = 0.16
        _VC("Use vertex colour (cavity/varnish/cave)", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
    TEXTURE2D(_RockNormal); SAMPLER(sampler_RockNormal);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        float _Tile;
        half _Wrap;
        half _BumpScale;
        float _BandScale;
        half _BandContrast;
        half _VC;
        half _AOStrength;
        half _Fill;
    CBUFFER_END
    void VegNearFade(float3 positionWS, float4 positionCS) {}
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
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fogFactor : TEXCOORD4;
                half4 vc : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash11(float x) { return frac(sin(x * 12.9898) * 43758.5453); }
            float Hash31(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float VNoise(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash31(i), Hash31(i + float3(1,0,0)), f.x), lerp(Hash31(i + float3(0,1,0)), Hash31(i + float3(1,1,0)), f.x), f.y);
                float b = lerp(lerp(Hash31(i + float3(0,0,1)), Hash31(i + float3(1,0,1)), f.x), lerp(Hash31(i + float3(0,1,1)), Hash31(i + float3(1,1,1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            // six strata colours (linear multipliers on the grey-ed sandstone photo): red, deep maroon, pale buff, cream, brown-red, ochre
            half3 BandColour(float id)
            {   // same three-colour palette and 60/18/22 weights as the terrain strata (TerrainPBRPasses _StrataOn) so wall meshes and terrain walls match
                float h = Hash11(id * 1.7 + 3.1);
                half3 c = h < 0.6 ? half3(0.50h, 0.27h, 0.16h) : (h < 0.78 ? half3(0.58h, 0.40h, 0.26h) : half3(0.29h, 0.145h, 0.09h));
                return c * lerp(0.82h, 1.16h, (half)Hash11(id * 5.3 + 1.9));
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
                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
                o.vc = input.color;
                return o;
            }

            half3 TriNormal(float3 p, float3 w, float3 n, float tile)
            {
                half3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, p.zy * tile), _BumpScale);
                half3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, p.xz * tile), _BumpScale);
                half3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, p.xy * tile), _BumpScale);
                half3 nx = half3(tx.xy + n.zy, abs(tx.z) * n.x);
                half3 ny = half3(ty.xy + n.xz, abs(ty.z) * n.y);
                half3 nz = half3(tz.xy + n.xy, abs(tz.z) * n.z);
                return normalize(nx.zyx * w.x + ny.xzy * w.y + nz.xyz * w.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p = i.positionWS;
                float3 nf = normalize(i.normalWS);
                float3 w = pow(abs(nf), 4.0); w /= (w.x + w.y + w.z);
                float tile = _Tile;
                half3 alb = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.zy * tile).rgb * w.x
                          + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xz * tile).rgb * w.y
                          + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xy * tile).rgb * w.z;
                half3 alb2 = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.zy * tile * 0.31 + 0.37).rgb * w.x
                           + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xz * tile * 0.31 + 0.37).rgb * w.y
                           + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, p.xy * tile * 0.31 + 0.37).rgb * w.z;
                half lum = dot(alb, half3(0.3h, 0.59h, 0.11h)), lum2 = dot(alb2, half3(0.3h, 0.59h, 0.11h));
                half grain = lerp(0.72h, saturate(lum * lerp(0.8h, 1.2h, lum2) * 1.5h), 0.38h);   // COLFACE: low-contrast grain (the full photo contrast read as gravel / bricks at 40 m)   // luminance-only detail: the strata supply the hue
                half3 n = TriNormal(p, w, nf, tile);

                // ---- subtle sedimentary tone bands in world Y (statue scale ~2 m), warped so they never follow the mesh grid; hue stays sandy (from _BaseColor) ----
                float warp = (VNoise(float3(p.x * 0.09, p.y * 0.05, p.z * 0.09)) - 0.5) * 1.1 + (VNoise(float3(p.x * 0.5, p.y * 0.3, p.z * 0.5)) - 0.5) * 0.25;
                float u = (p.y + warp) * _BandScale;
                float id = floor(u), fr = frac(u);
                half t0 = (half)Hash11(id * 1.7 + 3.1), t1 = (half)Hash11((id - 1.0) * 1.7 + 3.1);
                half tone = lerp(t1, t0, smoothstep(0.0, 0.22, fr));
                half mid = VNoise(float3(p.x * 0.33, p.y * 0.21, p.z * 0.33)) * 0.65h + VNoise(float3(p.x * 1.1, p.y * 0.8, p.z * 1.1)) * 0.35h;
                half3 band = lerp(half3(1,1,1), half3(0.80h + 0.4h * tone, 0.84h + 0.3h * tone, 0.9h + 0.1h * tone), _BandContrast * 2.0h);
                band *= lerp(0.92h, 1.08h, mid);
                alb = band * (grain * 1.5h) * _BaseColor.rgb;

                // vertex colour: r = AO / cavity, g = baked tone (stripes, kohl lines)
                half3 vcc = lerp(half3(1.0h, 0.5h, 0.0h), i.vc.rgb, _VC);
                half cav = saturate(vcc.r);
                alb *= lerp(0.55h, 1.45h, saturate(vcc.g));
                half ao = lerp(1.0h, cav, _AOStrength);

                float4 shadowCoord = TransformWorldToShadowCoord(p);
                Light l = GetMainLight(shadowCoord);
                half ndl = dot(n, l.direction);
                half wrap = saturate((ndl + _Wrap) / (1.0h + _Wrap));
                half3 direct = l.color * (wrap * l.shadowAttenuation * l.distanceAttenuation);
                half3 ambient = SampleSH(n) + _Fill * half3(1.0h, 0.82h, 0.62h) * (0.55h + 0.45h * n.y);   // warm sand bounce keeps the shade side readable against the light
                half3 col = alb * (direct * lerp(1.0h, ao, 0.5h) + ambient * ao);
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
