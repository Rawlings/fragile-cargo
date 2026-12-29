// Skin for the realistic rider avatar (URP forward). Standard URP PBR plus a cheap subsurface look: wrapped diffuse that bleeds a warm red past the terminator,
// plus a soft fresnel rim from the sky. Shadow/depth passes reuse URP Lit's (same property names), so shadows, SSAO and depth normals just work.
Shader "FragileCargo/CharacterSkin"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal scale", Float) = 1
        _RoughMap("Roughness", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0,1)) = 0.42
        _SSSColor("Scatter colour", Color) = (0.85,0.22,0.10,1)
        _SSSWrap("Scatter wrap", Range(0,1)) = 0.55
        _SSSStrength("Scatter strength", Range(0,2)) = 0.7
        _RimColor("Rim colour", Color) = (0.62,0.72,0.9,1)
        _RimPower("Rim power", Range(1,8)) = 3.2
        _RimStrength("Rim strength", Range(0,1)) = 0.22
        _Warm("Albedo warmth", Range(0,1)) = 0.5
        _Sat("Albedo saturation", Range(0,2)) = 0.85
        _SpecSoft("Soft specular", Range(0,1)) = 0.35
        _AmbSSS("Ambient scatter", Range(0,1)) = 0.5
        _Cutoff("Cutoff (unused)", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_RoughMap); SAMPLER(sampler_RoughMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Smoothness;
                half4 _SSSColor;
                half _SSSWrap, _SSSStrength;
                half4 _RimColor;
                half _RimPower, _RimStrength;
                half _Warm, _Sat, _SpecSoft, _AmbSSS;
                half _Cutoff;
            CBUFFER_END

            struct Attr { float4 pos : POSITION; float3 nrm : NORMAL; float4 tan : TANGENT; float2 uv : TEXCOORD0; };
            struct Vary
            {
                float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1;
                half3 nrmWS : TEXCOORD2; half4 tanWS : TEXCOORD3; half4 fogVert : TEXCOORD4;
            };

            Vary Vert(Attr i)
            {
                Vary o;
                VertexPositionInputs vp = GetVertexPositionInputs(i.pos.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(i.nrm, i.tan);
                o.posCS = vp.positionCS; o.posWS = vp.positionWS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.nrmWS = vn.normalWS;
                o.tanWS = half4(vn.tangentWS, i.tan.w * GetOddNegativeScale());
                half3 vl = 0;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    vl = VertexLighting(vp.positionWS, vn.normalWS);
                #endif
                o.fogVert = half4(ComputeFogFactor(vp.positionCS.z), vl);
                return o;
            }

            half4 Frag(Vary i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                // grade the pack's olive-yellow skin toward warm: pull green down against red, then restore luminance
                half lum0 = dot(albedo.rgb, half3(0.299h, 0.587h, 0.114h));
                half3 warm = albedo.rgb * half3(1.10h, 0.86h, 0.80h);
                warm *= lum0 / max(0.001h, dot(warm, half3(0.299h, 0.587h, 0.114h)));
                albedo.rgb = lerp(albedo.rgb, warm, _Warm);
                half lum1 = dot(albedo.rgb, half3(0.299h, 0.587h, 0.114h));
                albedo.rgb = max(0, lerp(lum1.xxx, albedo.rgb, _Sat));
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 bit = cross(i.nrmWS, i.tanWS.xyz) * i.tanWS.w;
                half3 N = normalize(TransformTangentToWorld(nTS, half3x3(i.tanWS.xyz, bit, i.nrmWS)));
                half rough = SAMPLE_TEXTURE2D(_RoughMap, sampler_RoughMap, i.uv).r;
                float3 V = normalize(GetWorldSpaceViewDir(i.posWS));

                InputData id = (InputData)0;
                id.positionWS = i.posWS; id.normalWS = N; id.viewDirectionWS = V;
                id.shadowCoord = TransformWorldToShadowCoord(i.posWS);
                id.fogCoord = i.fogVert.x; id.vertexLighting = i.fogVert.yzw;
                id.bakedGI = SampleSH(N);
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.posCS);
                id.shadowMask = half4(1,1,1,1);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = albedo.rgb; sd.alpha = 1; sd.metallic = 0; sd.specular = 0;
                sd.smoothness = saturate(_Smoothness * (1.25h - rough * 0.6h)); sd.normalTS = nTS; sd.occlusion = 1;
                half4 col = UniversalFragmentPBR(id, sd);

                // subsurface: light wrapped past the terminator picks up the warm scatter colour; only where the surface is turning away from the sun
                Light L = GetMainLight(id.shadowCoord);
                half ndl = dot(N, L.direction);
                half wrap = saturate((ndl + _SSSWrap) / (1 + _SSSWrap));
                half bleed = saturate(wrap - saturate(ndl));
                half3 sss = albedo.rgb * _SSSColor.rgb * L.color * (L.distanceAttenuation * L.shadowAttenuation) * bleed * _SSSStrength;
                // soft sky rim
                half fres = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half3 rim = _RimColor.rgb * fres * _RimStrength * (id.bakedGI + 0.15h * L.color * L.shadowAttenuation);
                // soft broad specular (oily skin sheen) and warm ambient scatter that fills the shaded side so it stops reading flat and grey
                half3 H = normalize(L.direction + V);
                half spec = pow(saturate(dot(N, H)), 14.0h) * (0.25h + 0.75h * (1.0h - rough)) * saturate(ndl + 0.2h);
                half3 softSpec = L.color * spec * _SpecSoft * 0.18h * (L.distanceAttenuation * L.shadowAttenuation);
                half3 ambSSS = albedo.rgb * _SSSColor.rgb * id.bakedGI * _AmbSSS * 0.6h;
                col.rgb += sss + rim * albedo.rgb + softSpec + ambSSS;
                col.rgb = MixFog(col.rgb, id.fogCoord);
                col.a = 1;
                return col;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}
