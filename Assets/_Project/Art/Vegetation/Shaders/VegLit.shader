Shader "FragileCargo/VegLit"
{
    // Cheap forward-lit foliage/rock shader for the instanced jungle: alpha-cut, two-sided, wrapped sun light, SH ambient, vertex-colour AO,
    // and a per-instance colour variation derived from the instance's world position (no per-instance data needed, so Graphics.RenderMeshInstanced works).
    Properties
    {
        _BaseMap("Albedo (A = cutout)", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Alpha cutoff", Range(0,1)) = 0.45
        _Variation("Per-instance colour variation", Range(0,1)) = 0.5
        _Wrap("Sun light wrap", Range(0,1)) = 0.35
        _WindAmp("Wind sway (m at full height)", Range(0,1.5)) = 0
        _WindHeight("Wind full-height (m)", Float) = 10
        _GradHeight("Under-canopy darkening height (m, 0 = off)", Float) = 0
        _Trans("Leaf translucency", Range(0,2)) = 0
        _Rim("Sky rim light", Range(0,1)) = 0
        _Gloss("Leaf sheen (sun glint + sky reflection)", Range(0,1)) = 0.3
        _Relief("Leaf relief (vein/bark bump from albedo)", Range(0,4)) = 1.2
        [Normal] _BumpMap("Normal map (leaf clusters)", 2D) = "bump" {}
        _BumpScale("Normal map strength (0 = use albedo relief)", Range(0,2)) = 0
        _Palette("Per-instance palette spread (0 = old two-tone; 1 = blue-green / olive / mid / dry-tip tree palette, wider per-card hue bias)", Range(0,1)) = 0
        _MossColor("Moss colour", Color) = (0.11,0.19,0.06,1)
        [HideInInspector] _LodFade("LOD cross-fade role (z: -1 fading out / +1 fading in; 0 = off)", Vector) = (0,0,0,0)
        [HideInInspector] _LodStarts("LOD switch distances xyz, band half-width fraction w", Vector) = (6,16,40,0.12)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half _Cutoff;
        half _Variation;
        half _Wrap;
        half _WindAmp;
        float _WindHeight;
        float _GradHeight;
        half _Trans;
        half _Rim;
        half _Gloss;
        half _Relief;
        half _BumpScale;
        half4 _MossColor;
        half _Palette;
        float4 _LodFade;
        float4 _LodStarts;
    CBUFFER_END
    // Dithered LOD cross-fade. VegInstancer draws instances inside a switch band twice, with clones of this material: _LodFade.z = -1 (level fading out) / +1 (fading in).
    // Complementary interleaved-gradient dither, so the swap never pops; the same code runs in the shadow/depth passes so shadows agree. The band is found from the distance.
    float VegLodT(float3 originWS)
    {
        float d = distance(originWS, _WorldSpaceCameraPos);
        float c = _LodStarts.x;
        if (abs(d - _LodStarts.y) < abs(d - c)) c = _LodStarts.y;
        if (abs(d - _LodStarts.z) < abs(d - c)) c = _LodStarts.z;
        float w = max(c * _LodStarts.w, 1e-3);
        return saturate((d - (c - w)) / (2.0 * w));
    }
    // Shadow-caster variant: bands beyond 25 m cast the incoming level's full shadow (the outgoing level draws none), so no dither there.
    float VegLodTShadow(float3 originWS)
    {
        float d = distance(originWS, _WorldSpaceCameraPos);
        float c = _LodStarts.x;
        if (abs(d - _LodStarts.y) < abs(d - c)) c = _LodStarts.y;
        if (abs(d - _LodStarts.z) < abs(d - c)) c = _LodStarts.z;
        return c > 25.0 ? -1.0 : VegLodT(originWS);
    }
    void VegLodClip(float t, float4 positionCS)
    {
        if (_LodFade.z == 0.0 || t < 0.0) return;
        float n = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
        n = n * 0.998 + 0.001;
        clip(_LodFade.z < 0.0 ? n - t : t - n);
    }
    // Vertex wind: a slow gust plus a faster flutter, phase per instance (from its world origin), weighted by height squared so trunks/bases stay put.
    float3 VegWind(float3 posOS)
    {
        if (_WindAmp <= 0.0) return posOS;
        float3 origin = TransformObjectToWorld(float3(0, 0, 0));
        float ph = dot(origin.xz, float2(0.37, 0.23));
        float h = saturate(posOS.y / max(_WindHeight, 0.01));
        float gust = sin(_Time.y * 1.1 + ph) * 0.65 + sin(_Time.y * 2.9 + ph * 1.7 + posOS.x * 1.3 + posOS.z) * 0.35;
        float3 d = TransformWorldToObjectDir(float3(0.8, 0, 0.6) * (gust * _WindAmp * h * h), false);
        return posOS + d;
    }
    // Set globally by PlayerCameraRig: instances closer than this to the camera dither away (0 = off), so a camera inside foliage sees through it.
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
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask On // soft, anti-aliased leaf edges with MSAA (no-op without it: the clip below keeps a hard cutout)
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
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3 tint : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                half ao : TEXCOORD5;
                half hgt : TEXCOORD6;
                half2 gb : TEXCOORD7; // vertex colour g = per-card hue bias (0.5 neutral), b = moss amount
                float lodT : TEXCOORD8;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p, float2 k) { return frac(sin(dot(p, k)) * 43758.5453); }

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs vp = GetVertexPositionInputs(VegWind(input.positionOS.xyz));
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float h1 = Hash21(origin.xz, float2(12.9898, 78.233));
                float h2 = Hash21(origin.xz, float2(39.346, 11.135));
                // Slow patch variation over ~60 m (stands of lighter / darker / drier trees) on top of the per-instance hash.
                float patch = sin(origin.x * 0.021 + 1.3) * sin(origin.z * 0.017 + 4.1) + 0.5 * sin((origin.x + origin.z) * 0.047);
                h2 = saturate(h2 + patch * 0.28);
                half value = 1.0h + (h1 - 0.5h) * _Variation * 0.8h - patch * 0.08h;
                half3 hue = lerp(half3(0.86h, 0.98h, 0.84h), half3(1.04h, 1.0h, 0.80h), h2); // deep blue-green to mild olive (never lime or gold)
                if (_Palette > 0.0h)
                {
                    // Whole-tree palette from the instance hash: deep blue-green, mid green, olive, and (rarely) a dried yellow-brown tree, instead of one lime.
                    half pp = (half)frac(h1 * 7.31 + h2 * 3.7);
                    pp = pow(pp, 1.35h);
                    half3 cA = half3(0.80h, 0.95h, 0.90h), cC = half3(0.92h, 1.0h, 0.80h), cB = half3(1.0h, 0.94h, 0.66h), cD = half3(1.14h, 0.88h, 0.60h);
                    half3 pal = lerp(cA, cC, saturate(pp * 2.5h));
                    pal = lerp(pal, cB, saturate((pp - 0.4h) * 3.0h));
                    pal = lerp(pal, cD, saturate((pp - 0.86h) * 6.0h));
                    hue = lerp(hue, pal, _Palette);
                }
                o.tint = _BaseColor.rgb * value * lerp(half3(1, 1, 1), hue, _Variation);
                o.lodT = _LodFade.z == 0.0 ? 0.0 : VegLodT(origin);
                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
                o.ao = input.color.r;
                o.gb = (half2)input.color.gb;
                half hb = (half)(input.color.g - 0.5) * 2.0h; // per-card hue bias: -1 deep teal-green, +1 olive
                half hk = 1.0h + _Palette * 1.6h; // per-card hue bias is stronger on palette-enabled trees
                o.tint *= half3(1.0h + hb * 0.10h * hk, 1.0h - abs(hb) * 0.05h * hk, 1.0h - hb * 0.13h * hk);
                o.hgt = (half)(_GradHeight > 0.0 ? saturate((vp.positionWS.y - origin.y) / _GradHeight) : 1.0);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                VegNearFade(i.positionWS, i.positionCS);
                VegLodClip(i.lodT, i.positionCS);
                // Far foliage (lod1): beyond ~45 m the leaf cut-out is the shimmer source (sparse simplified cards, sharp alpha, high-contrast sprig). Ease in a softer mip,
                // a lower cutoff (fuller crown mass) and the sprig's average colour, so the far treeline is a stable, coherent mass instead of dithered speckle.
                half far = (half)saturate((distance(i.positionWS, _WorldSpaceCameraPos) - 45.0) / 70.0);
                half4 tex = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, lerp(-0.7h, 1.2h, far)); // negative mip bias near: canopy cards keep their leaf detail
                half3 avgRgb = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, 9.0).rgb;
                tex.rgb = lerp(tex.rgb, avgRgb, far * 0.65h);
                half cutoff = lerp(_Cutoff, _Cutoff * 0.45h, far);
                // Sharpened alpha: coverage ramps over about one pixel around the cutoff, so mips/minification do not shimmer and edges anti-alias.
                half cov = saturate((tex.a - cutoff) / max(fwidth(tex.a), 1e-4h) + 0.5h);
                clip(cov - 0.002h);
                half3 n = normalize(i.normalWS);
                // Tangent-space normal map (leaf clusters): cotangent frame from screen derivatives (the generated cards carry no tangents).
                if (_BumpScale > 0.001h)
                {
                    float3 dp1 = ddx(i.positionWS), dp2 = ddy(i.positionWS);
                    float2 du1 = ddx(i.uv), du2 = ddy(i.uv);
                    float3 dp2perp = cross(dp2, n), dp1perp = cross(n, dp1);
                    float3 T = dp2perp * du1.x + dp1perp * du2.x, B = dp2perp * du1.y + dp1perp * du2.y;
                    float invmax = rsqrt(max(dot(T, T), dot(B, B)) + 1e-12);
                    half3 tn = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                    tn.xy *= _BumpScale;
                    float3 nw = normalize(T * invmax * tn.x + B * invmax * tn.y + n * tn.z);
                    n = (half3)(dot(nw, n) > 0.2 ? nw : n);
                }
                // Relief: perturb the normal by the screen-space gradient of the albedo luminance, so veins, leaf edges and bark ridges catch light instead of reading flat.
                half lum0 = dot(tex.rgb, half3(0.3h, 0.59h, 0.11h));
                half lum = lum0;
                if (_BumpScale > 0.001h) lum = 0.5h; // the normal map already carries the detail
                float3 dpx = ddx(i.positionWS), dpy = ddy(i.positionWS);
                float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
                float det = dot(dpx, r1);
                float3 grad = sign(det) * (ddx(lum) * r1 + ddy(lum) * r2);
                n = (half3)normalize(abs(det) * (float3)n - _Relief * (1.0h - far) * 0.02 * grad);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light l = GetMainLight(shadowCoord);
                half ndl = dot(n, l.direction);
                half wrap = saturate((ndl + _Wrap) / (1.0h + _Wrap));
                half3 direct = l.color * (wrap * l.shadowAttenuation * l.distanceAttenuation);
                half3 ambient = SampleSH(n);
                // The day cycle lifts the sky ambient colour to a saturated blue (x1.4): foliage lit mostly by that read teal in the player (the editor stills run no day cycle).
                // Keep the ambient's brightness but mostly drop its blue cast, with a slight warm-green lean, so leaves stay green in shade.
                half ambLum = dot(ambient, half3(0.3h, 0.59h, 0.11h));
                ambient = lerp(ambLum * half3(1.06h, 1.0h, 0.82h), ambient, 0.25h);
                half3 albedo = tex.rgb * i.tint;
                // Moss on trunks and buttress roots (vertex colour b): damp green fur that follows the bark's own luminance.
                half moss = saturate(i.gb.y * (0.55h + lum0 * 1.2h) * 1.6h - 0.15h);
                albedo = lerp(albedo, _MossColor.rgb * (0.55h + lum0 * 1.1h), moss * 0.85h);
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                // Darker, cooler under-canopy toward the base, and a sky-coloured rim so silhouettes lift off the haze.
                half under = lerp(0.42h, 1.0h, i.hgt * i.hgt * (3.0h - 2.0h * i.hgt));
                half3 lit = (direct + ambient * lerp(half3(0.92h, 1.0h, 0.94h), half3(1, 1, 1), i.hgt)) * under;
                // Leaf translucency: sun behind the leaf (looking toward the light) glows yellow-green through it.
                half back = pow(saturate(dot(-V, l.direction)), 3.0h);
                // Light filtered twice through the leaf: albedo squared keeps backlit leaves deep green instead of lime.
                half3 trans = albedo * albedo * half3(2.2h, 2.4h, 1.1h) * l.color * (back * l.shadowAttenuation * _Trans * (1.0h - 0.5h * saturate(ndl)));
                half rim = pow(1.0h - saturate(abs(dot(n, V))), 3.0h) * _Rim;
                // Sheen: waxy sun glint (Blinn) plus a sky-environment reflection that strengthens at grazing angles; occluded under the canopy.
                half3 H = normalize(l.direction + V);
                half spec = pow(saturate(dot(n, H)), 48.0h) * saturate(ndl * 4.0h) * l.shadowAttenuation;
                half fres = pow(1.0h - saturate(abs(dot(n, V))), 4.0h);
                half3 env = GlossyEnvironmentReflection(reflect(-V, n), 0.55h, 1.0h);
                half3 sheen = (l.color * spec * 0.9h + env * fres * 0.5h) * _Gloss * i.hgt * i.ao;
                half3 col = (albedo * lit + trans + albedo * ambient * rim) * i.ao + sheen;
                col = MixFog(col, i.fogFactor);
                return half4(col, cov);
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float lodT : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(VegWind(input.positionOS.xyz));
                o.lodT = _LodFade.z == 0.0 ? 0.0 : VegLodTShadow(TransformObjectToWorld(float3(0, 0, 0)));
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
                VegLodClip(i.lodT, i.positionCS);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float lodT : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(VegWind(input.positionOS.xyz));
                o.lodT = _LodFade.z == 0.0 ? 0.0 : VegLodT(TransformObjectToWorld(float3(0, 0, 0)));
                o.positionCS = TransformObjectToHClip(VegWind(input.positionOS.xyz));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                VegNearFade(i.positionWS, i.positionCS);
                VegLodClip(i.lodT, i.positionCS);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float lodT : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(VegWind(input.positionOS.xyz));
                o.lodT = _LodFade.z == 0.0 ? 0.0 : VegLodT(TransformObjectToWorld(float3(0, 0, 0)));
                o.positionCS = TransformObjectToHClip(VegWind(input.positionOS.xyz));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void frag(Varyings i, out half4 outNormalWS : SV_Target0)
            {
                VegNearFade(i.positionWS, i.positionCS);
                VegLodClip(i.lodT, i.positionCS);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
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
