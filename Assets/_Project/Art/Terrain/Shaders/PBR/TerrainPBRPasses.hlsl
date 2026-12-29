
#ifndef UNIVERSAL_TERRAIN_LIT_PASSES_INCLUDED
#define UNIVERSAL_TERRAIN_LIT_PASSES_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

float _FcDbg;   // DUNEMAT debug mask (set by -terrdbg N): 1 no sand skin, 2 no macro variation, 4 no rock/strata triplanar, 8 flat detail normal, 16 no coprime overlay, 32 old wide macro luminance range
float4 _FcFill[8]; float _FcFillCount;
TEXTURE2D(_CliffD); TEXTURE2D(_CliffN); float _CliffOn; float _StrataOn;   // ground4: dedicated cliff rock (Poly Haven aerial_rocks_02) for the triplanar steep-slope path

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 texcoord : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 uvMainAndLM              : TEXCOORD0; // xy: control, zw: lightmap
    #ifndef TERRAIN_SPLAT_BASEPASS
        float4 uvSplat01                : TEXCOORD1; // xy: splat0, zw: splat1
        float4 uvSplat23                : TEXCOORD2; // xy: splat2, zw: splat3
    #endif

    #if defined(_NORMALMAP) && !defined(ENABLE_TERRAIN_PERPIXEL_NORMAL)
        half4 normal                    : TEXCOORD3;    // xyz: normal, w: viewDir.x
        half4 tangent                   : TEXCOORD4;    // xyz: tangent, w: viewDir.y
        half4 bitangent                 : TEXCOORD5;    // xyz: bitangent, w: viewDir.z
    #else
        half3 normal                    : TEXCOORD3;
        half3 vertexSH                  : TEXCOORD4; // SH
    #endif

    #ifdef _ADDITIONAL_LIGHTS_VERTEX
        half4 fogFactorAndVertexLight   : TEXCOORD6; // x: fogFactor, yzw: vertex light
    #else
        half  fogFactor                 : TEXCOORD6;
    #endif

    float3 positionWS               : TEXCOORD7;

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        float4 shadowCoord              : TEXCOORD8;
    #endif

#if defined(DYNAMICLIGHTMAP_ON)
    float2 dynamicLightmapUV        : TEXCOORD9;
#endif

#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion           : TEXCOORD10;
#endif

    float4 clipPos                  : SV_POSITION;
    UNITY_VERTEX_OUTPUT_STEREO
};

void InitializeInputData(Varyings IN, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;

    inputData.positionWS = IN.positionWS;
    inputData.positionCS = IN.clipPos;

    #if defined(_NORMALMAP) && !defined(ENABLE_TERRAIN_PERPIXEL_NORMAL)
        half3 viewDirWS = half3(IN.normal.w, IN.tangent.w, IN.bitangent.w);
        inputData.tangentToWorld = half3x3(-IN.tangent.xyz, IN.bitangent.xyz, IN.normal.xyz);
        inputData.normalWS = TransformTangentToWorld(normalTS, inputData.tangentToWorld);
        half3 SH = 0;
    #elif defined(ENABLE_TERRAIN_PERPIXEL_NORMAL)
        half3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
        float2 sampleCoords = (IN.uvMainAndLM.xy / _TerrainHeightmapRecipSize.zw + 0.5f) * _TerrainHeightmapRecipSize.xy;
        half3 normalWS = TransformObjectToWorldNormal(normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, sampleCoords).rgb * 2 - 1));
        half3 tangentWS = cross(GetObjectToWorldMatrix()._13_23_33, normalWS);
        inputData.normalWS = TransformTangentToWorld(normalTS, half3x3(-tangentWS, cross(normalWS, tangentWS), normalWS));
        half3 SH = IN.vertexSH;
    #else
        half3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
        inputData.normalWS = IN.normal;
        half3 SH = IN.vertexSH;
    #endif

    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
    inputData.viewDirectionWS = viewDirWS;

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        inputData.shadowCoord = IN.shadowCoord;
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
    #else
        inputData.shadowCoord = float4(0, 0, 0, 0);
    #endif

    #ifdef _ADDITIONAL_LIGHTS_VERTEX
        inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactorAndVertexLight.x);
        inputData.vertexLighting = IN.fogFactorAndVertexLight.yzw;
    #else
    inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
    #endif

    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.clipPos);

    #if defined(DEBUG_DISPLAY)
    #if defined(DYNAMICLIGHTMAP_ON)
    inputData.dynamicLightmapUV = IN.dynamicLightmapUV;
    #endif
    #if defined(LIGHTMAP_ON)
    inputData.staticLightmapUV = IN.uvMainAndLM.zw;
    #else
    inputData.vertexSH = SH;
    #endif
    #if defined(USE_APV_PROBE_OCCLUSION)
    inputData.probeOcclusion = IN.probeOcclusion;
    #endif
    #endif
}

void InitializeBakedGIData(Varyings IN, inout InputData inputData)
{
    #if defined(_NORMALMAP) && !defined(ENABLE_TERRAIN_PERPIXEL_NORMAL)
    half3 SH = 0;
    #else
    half3 SH = IN.vertexSH;
    #endif

#if defined(_SCREEN_SPACE_IRRADIANCE)
    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, inputData.positionCS.xy);
#elif defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(IN.uvMainAndLM.zw, IN.dynamicLightmapUV, SH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(IN.uvMainAndLM.zw);
#elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(SH,
        GetAbsolutePositionWS(inputData.positionWS),
        inputData.normalWS,
        inputData.viewDirectionWS,
        inputData.positionCS.xy,
        IN.probeOcclusion,
        inputData.shadowMask);
#else
    inputData.bakedGI = SAMPLE_GI(IN.uvMainAndLM.zw, SH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(IN.uvMainAndLM.zw);
#endif
}

#ifndef TERRAIN_SPLAT_BASEPASS

void NormalMapMix(float4 uvSplat01, float4 uvSplat23, inout half4 splatControl, inout half3 mixedNormal)
{
    #if defined(_NORMALMAP)
        half3 nrm = half(0.0);
        nrm += splatControl.r * UnpackNormalScale(SAMPLE_TEXTURE2D(_Normal0, sampler_Normal0, uvSplat01.xy), _NormalScale0);
        nrm += splatControl.g * UnpackNormalScale(SAMPLE_TEXTURE2D(_Normal1, sampler_Normal0, uvSplat01.zw), _NormalScale1);
        nrm += splatControl.b * UnpackNormalScale(SAMPLE_TEXTURE2D(_Normal2, sampler_Normal0, uvSplat23.xy), _NormalScale2);
        nrm += splatControl.a * UnpackNormalScale(SAMPLE_TEXTURE2D(_Normal3, sampler_Splat0, uvSplat23.zw), _NormalScale3);

        // avoid risk of NaN when normalizing.
        #if !HALF_IS_FLOAT
            nrm.z += half(0.01);
        #else
            nrm.z += 1e-5f;
        #endif

        mixedNormal = normalize(nrm.xyz);
    #endif
}


// ---- FragileCargo: macro variation (kills tiling repetition) ----
float FcHash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float FcVNoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(FcHash(i), FcHash(i + float2(1, 0)), f.x), lerp(FcHash(i + float2(0, 1)), FcHash(i + float2(1, 1)), f.x), f.y);
}
// ROCKSKIN: lateral noise along a vertical face: (lateral coordinate * fx, y) sampled with both wall axes and blended by lw (x weights the z-lateral)
float FcLN(float3 wp, float2 lw, float fx, float y) { return FcVNoise(float2(wp.z * fx, y)) * lw.x + FcVNoise(float2(wp.x * fx, y)) * lw.y; }
void FcMacroVariation(float3 positionWS, inout half3 albedo)
{
    float2 p = positionWS.xz;
    // PYRFIX: the 7 m and 27 m octaves alias into rectangular blotches/streaks in aerial views; fade them out with distance (weights renormalised so the mean tone stays put)
    float fcD = distance(_WorldSpaceCameraPos, positionWS);
    float w2 = 0.2 * (1.0 - smoothstep(50.0, 180.0, fcD)), w1 = 0.3 * (1.0 - 0.7 * smoothstep(150.0, 450.0, fcD));
    float m = (FcVNoise(p * 0.011) * 0.5 + FcVNoise(p * 0.037 + 17.0) * w1 + FcVNoise(p * 0.13 + 5.0) * w2) / (0.5 + w1 + w2);
    float h = FcVNoise(p * 0.019 + 91.0);
    float lum = lerp(0.55, 1.5, saturate((m - 0.25) * 1.9));
    // CREST: desert only. lum up to 1.5 on a sunlit dune face pushes red past the tone-map knee first, so the highlight swings lime-yellow; keep the same mean (~1.0) over a narrower range
    // (-terrdbg bit 32 restores the old range for A/B)
    if (_StrataOn > 0.5 && fmod(floor(_FcDbg / 32.0), 2.0) < 0.5) lum = lerp(0.76, 1.40, saturate((m - 0.25) * 1.9));
    float3 hue = lerp(float3(1.08, 1.0, 0.84), float3(0.93, 1.0, 1.06), h);
    if (_StrataOn > 0.5) hue = lerp(float3(1.05, 0.99, 0.90), float3(0.97, 1.0, 1.03), h);   // DUNEMAT: desert hue swing kept on the warm side (the green end made lime sunlit dune patches)   // GROUNDFIX: narrower hue swing (the blue end turned red rock hot pink)
    // STREAKS: desert far view. The hue swing on a 50 m noise, stretched along a grazing dune face, read as yellow/pink/violet iridescent streaks (tone-map pushes the warm channel
    // differently per hue). Beyond ~60 m the hue swing fades to neutral and the luminance swing narrows; the large soft patches stay (-terrdbg bit 128 restores the old far behaviour)
    if (_StrataOn > 0.5 && fmod(floor(_FcDbg / 128.0), 2.0) < 0.5)
    {
        float fk = smoothstep(15.0, 110.0, fcD);
        hue = lerp(hue, float3(1.04, 0.99, 0.92), 0.95 * fk);   // fades to the warm end of the swing (not grey)
        lum = lerp(lum, 1.0 + (lum - 1.0) * 0.55, fk);
    }
    albedo *= half3(lum * hue);
}

static half gFcFar = 0.0h;   // PYRFIX: far-view factor (0 near .. 1 at ~300 m, desert only) set by the fragment before SplatmapMix: biases the layer albedo mips so aerial views blur instead of aliasing into streaks
void SplatmapMix(float4 uvMainAndLM, float4 uvSplat01, float4 uvSplat23, inout half4 splatControl, out half weight, out half4 mixedDiffuse, out half4 defaultSmoothness, inout half3 mixedNormal)
{
    half4 diffAlbedo[4];

    diffAlbedo[0] = SAMPLE_TEXTURE2D_BIAS(_Splat0, sampler_Splat0, uvSplat01.xy, gFcFar * 2.5);
    diffAlbedo[1] = SAMPLE_TEXTURE2D_BIAS(_Splat1, sampler_Splat0, uvSplat01.zw, gFcFar * 2.5);
    diffAlbedo[2] = SAMPLE_TEXTURE2D_BIAS(_Splat2, sampler_Splat0, uvSplat23.xy, gFcFar * 2.5);
    diffAlbedo[3] = SAMPLE_TEXTURE2D_BIAS(_Splat3, sampler_Splat0, uvSplat23.zw, gFcFar * 2.5);

    // This might be a bit of a gamble -- the assumption here is that if the diffuseMap has no
    // alpha channel, then diffAlbedo[n].a = 1.0 (and _DiffuseHasAlphaN = 0.0)
    // Prior to coming in, _SmoothnessN is actually set to max(_DiffuseHasAlphaN, _SmoothnessN)
    // This means that if we have an alpha channel, _SmoothnessN is locked to 1.0 and
    // otherwise, the true slider value is passed down and diffAlbedo[n].a == 1.0.
    defaultSmoothness = half4(diffAlbedo[0].a, diffAlbedo[1].a, diffAlbedo[2].a, diffAlbedo[3].a);
    defaultSmoothness *= half4(_Smoothness0, _Smoothness1, _Smoothness2, _Smoothness3);

#ifndef _TERRAIN_BLEND_HEIGHT // density blending
    if(_NumLayersCount <= 4)
    {
        // 20.0 is the number of steps in inputAlphaMask (Density mask. We decided 20 empirically)
        half4 opacityAsDensity = saturate((half4(diffAlbedo[0].a, diffAlbedo[1].a, diffAlbedo[2].a, diffAlbedo[3].a) - (1 - splatControl)) * 20.0);
        opacityAsDensity += 0.001h * splatControl;      // if all weights are zero, default to what the blend mask says
        half4 useOpacityAsDensityParam = { _DiffuseRemapScale0.w, _DiffuseRemapScale1.w, _DiffuseRemapScale2.w, _DiffuseRemapScale3.w }; // 1 is off
        splatControl = lerp(opacityAsDensity, splatControl, useOpacityAsDensityParam);
    }
#endif

    // Now that splatControl has changed, we can compute the final weight and normalize
    weight = dot(splatControl, 1.0h);

#ifdef TERRAIN_SPLAT_ADDPASS
    clip(weight <= 0.005h ? -1.0h : 1.0h);
#endif

#ifndef _TERRAIN_BASEMAP_GEN
    // Normalize weights before lighting and restore weights in final modifier functions so that the overal
    // lighting result can be correctly weighted.
    splatControl /= (weight + HALF_MIN);
#endif

    mixedDiffuse = 0.0h;
    mixedDiffuse += diffAlbedo[0] * half4(_DiffuseRemapScale0.rgb * splatControl.rrr, 1.0h);
    mixedDiffuse += diffAlbedo[1] * half4(_DiffuseRemapScale1.rgb * splatControl.ggg, 1.0h);
    mixedDiffuse += diffAlbedo[2] * half4(_DiffuseRemapScale2.rgb * splatControl.bbb, 1.0h);
    mixedDiffuse += diffAlbedo[3] * half4(_DiffuseRemapScale3.rgb * splatControl.aaa, 1.0h);

    NormalMapMix(uvSplat01, uvSplat23, splatControl, mixedNormal);
}

#endif

#ifdef _TERRAIN_BLEND_HEIGHT
void HeightBasedSplatModify(inout half4 splatControl, in half4 masks[4])
{
    // heights are in mask blue channel, we multiply by the splat Control weights to get combined height
    half4 splatHeight = half4(masks[0].b, masks[1].b, masks[2].b, masks[3].b) * splatControl.rgba;
    half maxHeight = max(splatHeight.r, max(splatHeight.g, max(splatHeight.b, splatHeight.a)));

    // Ensure that the transition height is not zero.
    half transition = max(_HeightTransition, 1e-5);

    // This sets the highest splat to "transition", and everything else to a lower value relative to that, clamping to zero
    // Then we clamp this to zero and normalize everything
    half4 weightedHeights = splatHeight + transition - maxHeight.xxxx;
    weightedHeights = max(0, weightedHeights);

    // We need to add an epsilon here for active layers (hence the blendMask again)
    // so that at least a layer shows up if everything's too low.
    weightedHeights = (weightedHeights + 1e-6) * splatControl;

    // Normalize (and clamp to epsilon to keep from dividing by zero)
    half sumHeight = max(dot(weightedHeights, half4(1, 1, 1, 1)), 1e-6);
    splatControl = weightedHeights / sumHeight.xxxx;
}
#endif

void SplatmapFinalColor(inout half4 color, half fogCoord)
{
    color.rgb *= color.a;

    #ifndef TERRAIN_GBUFFER // Technically we don't need fogCoord, but it is still passed from the vertex shader.

    #ifdef TERRAIN_SPLAT_ADDPASS
        color.rgb = MixFogColor(color.rgb, half3(0,0,0), fogCoord);
    #else
        color.rgb = MixFog(color.rgb, fogCoord);
    #endif

    #endif
}

void SetupTerrainDebugTextureData(inout InputData inputData, float2 uv)
{
    #if defined(DEBUG_DISPLAY)
        #if defined(TERRAIN_SPLAT_ADDPASS)
            if (_DebugMipInfoMode != DEBUGMIPINFOMODE_NONE)
            {
                discard; // Layer 4 & beyond are done additively, doesn't make sense for the mipmap streaming debug views -> stop.
            }
        #endif

        switch (_DebugMipMapTerrainTextureMode)
        {
            case DEBUGMIPMAPMODETERRAINTEXTURE_CONTROL:
                SETUP_DEBUG_TEXTURE_DATA_FOR_TEX(inputData, TRANSFORM_TEX(uv, _Control), _Control);
                break;
            case DEBUGMIPMAPMODETERRAINTEXTURE_LAYER0:
                SETUP_DEBUG_TEXTURE_DATA_FOR_TEX(inputData, TRANSFORM_TEX(uv, _Splat0), _Splat0);
                break;
            case DEBUGMIPMAPMODETERRAINTEXTURE_LAYER1:
                SETUP_DEBUG_TEXTURE_DATA_FOR_TEX(inputData, TRANSFORM_TEX(uv, _Splat1), _Splat1);
                break;
            case DEBUGMIPMAPMODETERRAINTEXTURE_LAYER2:
                SETUP_DEBUG_TEXTURE_DATA_FOR_TEX(inputData, TRANSFORM_TEX(uv, _Splat2), _Splat2);
                break;
            case DEBUGMIPMAPMODETERRAINTEXTURE_LAYER3:
                SETUP_DEBUG_TEXTURE_DATA_FOR_TEX(inputData, TRANSFORM_TEX(uv, _Splat3), _Splat3);
                break;
            default:
                break;
        }

        // TERRAIN_STREAM_INFO: no streamInfo will have been set (no MeshRenderer); set status to "6" to reflect in the debug status that this is a terrain
        // also, set the per-material status to "4" to indicate warnings
        inputData.streamInfo = TERRAIN_STREAM_INFO;
    #endif
}

///////////////////////////////////////////////////////////////////////////////
//                  Vertex and Fragment functions                            //
///////////////////////////////////////////////////////////////////////////////

// Used in Standard Terrain shader
Varyings SplatmapVert(Attributes v)
{
    Varyings o = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    TerrainInstancing(v.positionOS, v.normalOS, v.texcoord);

    VertexPositionInputs Attributes = GetVertexPositionInputs(v.positionOS.xyz);

    o.uvMainAndLM.xy = v.texcoord;
    o.uvMainAndLM.zw = v.texcoord * unity_LightmapST.xy + unity_LightmapST.zw;

    #ifndef TERRAIN_SPLAT_BASEPASS
        o.uvSplat01.xy = TRANSFORM_TEX(v.texcoord, _Splat0);
        o.uvSplat01.zw = TRANSFORM_TEX(v.texcoord, _Splat1);
        o.uvSplat23.xy = TRANSFORM_TEX(v.texcoord, _Splat2);
        o.uvSplat23.zw = TRANSFORM_TEX(v.texcoord, _Splat3);
    #endif

#if defined(DYNAMICLIGHTMAP_ON)
    o.dynamicLightmapUV = v.texcoord * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif

    #if defined(_NORMALMAP) && !defined(ENABLE_TERRAIN_PERPIXEL_NORMAL)
        half3 viewDirWS = GetWorldSpaceNormalizeViewDir(Attributes.positionWS);
        float4 vertexTangent = float4(cross(float3(0, 0, 1), v.normalOS), 1.0);
        VertexNormalInputs normalInput = GetVertexNormalInputs(v.normalOS, vertexTangent);

        o.normal = half4(normalInput.normalWS, viewDirWS.x);
        o.tangent = half4(normalInput.tangentWS, viewDirWS.y);
        o.bitangent = half4(normalInput.bitangentWS, viewDirWS.z);
    #else
        o.normal = TransformObjectToWorldNormal(v.normalOS);
        OUTPUT_SH4(Attributes.positionWS, o.normal.xyz, GetWorldSpaceNormalizeViewDir(Attributes.positionWS), o.vertexSH, o.probeOcclusion);
    #endif

    half fogFactor = 0;
    #if !defined(_FOG_FRAGMENT)
        fogFactor = ComputeFogFactor(Attributes.positionCS.z);
    #endif

    #ifdef _ADDITIONAL_LIGHTS_VERTEX
        o.fogFactorAndVertexLight.x = fogFactor;
        o.fogFactorAndVertexLight.yzw = VertexLighting(Attributes.positionWS, o.normal.xyz);
    #else
        o.fogFactor = fogFactor;
    #endif

    o.positionWS = Attributes.positionWS;
    o.clipPos = Attributes.positionCS;

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        o.shadowCoord = GetShadowCoord(Attributes);
    #endif

    return o;
}

void ComputeMasks(out half4 masks[4], half4 hasMask, Varyings IN)
{
    masks[0] = 0.5h;
    masks[1] = 0.5h;
    masks[2] = 0.5h;
    masks[3] = 0.5h;

#ifdef _MASKMAP
    masks[0] = lerp(masks[0], SAMPLE_TEXTURE2D(_Mask0, sampler_Mask0, IN.uvSplat01.xy), hasMask.x);
    masks[1] = lerp(masks[1], SAMPLE_TEXTURE2D(_Mask1, sampler_Mask0, IN.uvSplat01.zw), hasMask.y);
    masks[2] = lerp(masks[2], SAMPLE_TEXTURE2D(_Mask2, sampler_Mask0, IN.uvSplat23.xy), hasMask.z);
    masks[3] = lerp(masks[3], SAMPLE_TEXTURE2D(_Mask3, sampler_Mask0, IN.uvSplat23.zw), hasMask.w);
#endif

    masks[0] *= _MaskMapRemapScale0.rgba;
    masks[0] += _MaskMapRemapOffset0.rgba;
    masks[1] *= _MaskMapRemapScale1.rgba;
    masks[1] += _MaskMapRemapOffset1.rgba;
    masks[2] *= _MaskMapRemapScale2.rgba;
    masks[2] += _MaskMapRemapOffset2.rgba;
    masks[3] *= _MaskMapRemapScale3.rgba;
    masks[3] += _MaskMapRemapOffset3.rgba;
}

// Used in Standard Terrain shader
#ifdef TERRAIN_GBUFFER
GBufferFragOutput SplatmapFragment(Varyings IN)
#else
void SplatmapFragment(
    Varyings IN
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
    )
#endif
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
    clip(fmod(floor(_FcDbg / 64.0), 2.0) > 0.5 ? -1.0 : 1.0);   // debug bit 64: hide the terrain (identify what else draws far scanlines)
#ifdef _ALPHATEST_ON
    ClipHoles(IN.uvMainAndLM.xy);
#endif

    half3 normalTS = half3(0.0h, 0.0h, 1.0h);
#ifdef TERRAIN_SPLAT_BASEPASS
    half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uvMainAndLM.xy).rgb;
    half smoothness = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uvMainAndLM.xy).a;
    half metallic = SAMPLE_TEXTURE2D(_MetallicTex, sampler_MetallicTex, IN.uvMainAndLM.xy).r;
    half alpha = 1;
    half occlusion = 1;
#else

    float2 splatUV = (IN.uvMainAndLM.xy * (_Control_TexelSize.zw - 1.0f) + 0.5f) * _Control_TexelSize.xy;
    half4 splatControl = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
#ifdef TERRAIN_SPLAT_ADDPASS
    // perf: most pixels have none of layers 5-8; leave before the dozen texture reads below (SplatmapMix clips them anyway)
    clip(dot(splatControl, 1.0h) <= 0.005h ? -1.0h : 1.0h);
#endif

    half4 hasMask = half4(_LayerHasMask0, _LayerHasMask1, _LayerHasMask2, _LayerHasMask3);
    half4 masks[4];
    ComputeMasks(masks, hasMask, IN);

    // parallax-lite: the mask maps' height channel (B) shifts each layer's UVs along the view ray, so pebbles and ruts read as relief; fades out by ~30 m
    float3 fcView = GetWorldSpaceNormalizeViewDir(IN.positionWS);
    float fcDist = distance(_WorldSpaceCameraPos, IN.positionWS);
    float2 fcPv = fcView.xz / max(fcView.y, 0.3) * (1.0 - saturate((fcDist - 6.0) / 26.0));
    if (_StrataOn > 0.5) fcPv *= 0.15;   // GROUND4: desert crack plates smeared into gold streaks at grazing view (the wreck-field foreground): near-flat parallax there
    float4 fcUv01 = IN.uvSplat01;
    float4 fcUv23 = IN.uvSplat23;
    fcUv01.xy += fcPv * (masks[0].b - 0.5) * 0.06;
    fcUv01.zw += fcPv * (masks[1].b - 0.5) * 0.05;
    fcUv23.xy += fcPv * (masks[2].b - 0.5) * 0.05;
    fcUv23.zw += fcPv * (masks[3].b - 0.5) * 0.07;
    half fcHeight = dot(half4(masks[0].b, masks[1].b, masks[2].b, masks[3].b), 0.25h);
    float3 fcRockWN = 0; float fcRockW = 0;

    // ground4: steepness from geometry decides rock, not the painted splat (creek/ravine banks were painted wet-mud/sludge and read as tan smooth wall)
    float3 fcGn = normalize(IN.normal.xyz);
    if (_StrataOn > 0.5 && fmod(floor(_FcDbg / 64.0), 2.0) < 0.5)
    {   // CLIFF: the heightmap wall is a 2.4 m-cell staircase, so its per-vertex normal flips cell to cell and every normal-driven term (rock normal, axis blend, band weights) became vertical dark/light columns.
        // On steep pixels only, rebuild the normal from the heightmap normal map averaged over a ~10 m footprint (9 taps), so projection weights and lighting vary smoothly across cells.
        float stp0 = 1.0 - abs(fcGn.y);
        if (stp0 > 0.22)
        {
            float2 nc = (IN.uvMainAndLM.xy / _TerrainHeightmapRecipSize.zw + 0.5f) * _TerrainHeightmapRecipSize.xy;
            float2 tx = _TerrainHeightmapRecipSize.xy;
            float3 na = SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc, 0).rgb * 2 - 1;
            float2 d1 = tx * 2.0, d2 = tx * 4.5;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(d1.x, d1.y), 0).rgb * 2 - 1;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(-d1.x, d1.y), 0).rgb * 2 - 1;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(d1.x, -d1.y), 0).rgb * 2 - 1;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(-d1.x, -d1.y), 0).rgb * 2 - 1;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(d2.x, 0), 0).rgb * 2 - 1;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(-d2.x, 0), 0).rgb * 2 - 1;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(0, d2.y), 0).rgb * 2 - 1;
            na += SAMPLE_TEXTURE2D_LOD(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, nc + float2(0, -d2.y), 0).rgb * 2 - 1;
            float3 sn = TransformObjectToWorldNormal(normalize(na + 1e-4));
            fcGn = normalize(lerp(fcGn, sn, smoothstep(0.22, 0.38, stp0)));
        }
    }
    // POLISH6: the heightmap's smooth normal, not the per-triangle ddx/ddy face normal (coarse LOD triangles on tall walls became translucent ghost pyramids)
    float fcSteepGeo = smoothstep(0.1, 0.24, 1.0 - abs(fcGn.y));
#ifdef TERRAIN_SPLAT_ADDPASS
    splatControl *= (half)(1.0 - fcSteepGeo);
#endif
    half alpha = dot(splatControl, 1.0h);
#ifndef TERRAIN_SPLAT_ADDPASS
    alpha = lerp(alpha, 1.0h, (half)fcSteepGeo);
#endif
#ifdef _TERRAIN_BLEND_HEIGHT
    // disable Height Based blend when there are more than 4 layers (multi-pass breaks the normalization)
    if (_NumLayersCount <= 4)
        HeightBasedSplatModify(splatControl, masks);
#endif

    half weight;
    half4 mixedDiffuse;
    half4 defaultSmoothness;
    gFcFar = _StrataOn > 0.5 ? (half)smoothstep(60.0, 300.0, fcDist) : 0.0h;
    SplatmapMix(IN.uvMainAndLM, fcUv01, fcUv23, splatControl, weight, mixedDiffuse, defaultSmoothness, normalTS);
    half3 albedo = mixedDiffuse.rgb;
    if (_StrataOn > 0.5)
    {
        // PYRFIX: aerial/far views smeared the layer textures and dune-ripple normals into aliased streaks/scanlines. Beyond ~70 m the detail normal fades out
        // and the albedo's per-layer high-frequency contrast relaxes toward its own mean tone (the macro variation below still gives the large patches).
        half fcFar = gFcFar;
        normalTS.xy *= (1.0h - 0.92h * fcFar);
        half fcLum = dot(albedo, half3(0.3h, 0.55h, 0.15h));
        albedo = lerp(albedo, lerp(half3(fcLum, fcLum, fcLum), albedo, 0.6h) * 0.98h, fcFar * 0.55h);
    }
#ifndef TERRAIN_SPLAT_ADDPASS
    {
        // steep slopes: the rock layer (index 3) is projected along world X and Z instead of from above, so cliffs and ravine walls do not smear
        float3 gn = fcGn;
        float steep = smoothstep(0.55, 0.86, 1.0 - abs(gn.y));
        float rw = max(splatControl.a * steep, fcSteepGeo);
        if (rw > 0.01 && fmod(floor(_FcDbg / 4.0), 2.0) < 0.5)
        {
            float3 ap = IN.positionWS * (1.0 / 7.0);
            float3 bw = pow(abs(gn), 4.0); bw /= (bw.x + bw.z + 1e-4);
            float3 ac = IN.positionWS * (1.0 / 5.0);
            half3 tx = SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, ap.zy).rgb;
            half3 tz = SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, ap.xy).rgb;
            half3 tri = (tx * bw.x + tz * bw.z) * _DiffuseRemapScale3.rgb;
            if (_CliffOn > 0.5)
            {
                half3 cx = SAMPLE_TEXTURE2D(_CliffD, sampler_Splat0, ac.zy).rgb;
                half3 cz = SAMPLE_TEXTURE2D(_CliffD, sampler_Splat0, ac.xy).rgb;
                half3 cf = SAMPLE_TEXTURE2D(_CliffD, sampler_Splat0, ac.xz * 0.37 + 0.2).rgb;   // coprime third sample breaks the repeat
                tri = (cx * bw.x + cz * bw.z) * lerp(0.8h, 1.2h, dot(cf, half3(0.33h, 0.33h, 0.33h))) * half3(0.95h, 0.92h, 0.85h);
            }
            if (_StrataOn > 0.5)
            {   // REALISM2 canyon match: world-Y strata (height only: no top-down stretch) in the Blender RedRock palette, only on truly steep faces; slopes keep plain sandstone grain
                half grain = saturate(dot(tri, half3(0.33h, 0.33h, 0.33h)) * 1.5h);
                float3 wp = IN.positionWS;
                float3 lw3 = abs(gn); float2 lw = lw3.xz / (lw3.x + lw3.z + 1e-4); lw = lw * lw; lw /= (lw.x + lw.y + 1e-4);   // ROCKSKIN: soft axis blend; every lateral noise is sampled along BOTH wall axes and blended (no lat coordinate that jumps at the axis switch)
                float warp = (FcLN(wp, lw, 0.045, 0.0) - 0.5) * 1.1 + (FcLN(wp, lw, 0.19, 9.0) - 0.5) * 0.3;   // ROCKSKIN: lateral only, y-independent, low amplitude: beds stay horizontal (the xz warp contoured into woodgrain on vertical faces)
                half stFar = gFcFar;                                                                                                // STRETCH: fade the fine streak noise with distance (it aliased to scanlines)
                float thick = lerp(0.20, 0.60, FcVNoise(float2(floor((wp.y + warp) * 0.07), 4.1)) * 0.6 + FcLN(wp, lw, 0.021, wp.y * 0.05) * 0.4);   // band thickness varies by zone AND along the face
                float rag = (FcLN(wp, lw, 0.23, wp.y * 0.4) - 0.5) * 0.6 + (FcLN(wp, lw, 1.1, wp.y * 1.3) - 0.5) * 0.2;   // ragged, wandering band boundaries
                float yy = (wp.y + warp + rag) * thick;
                float bid = floor(yy), bf = frac(yy);
                half3 cRed = half3(0.50h, 0.27h, 0.16h), cPale = half3(0.58h, 0.40h, 0.26h), cDark = half3(0.29h, 0.145h, 0.09h);   // desaturated: no hot pink band
                // ROCKREAL: the hard colour jump at every band edge turned the terrain's rough iso-height lines into stair-step teeth (the heightmap wall is a 2.4 m-cell mesh); each band now
                // fades from the band below over the lower third of its thickness, so edges are soft gradients instead of saw-tooth cuts
                half3 bcPrev, bc;
                {
                    float hbP = FcHash(float2(bid - 1.0, 7.3)); bcPrev = hbP < 0.6 ? cRed : (hbP < 0.78 ? cPale : cDark);
                    bcPrev *= lerp(0.82h, 1.16h, (half)FcHash(float2(bid - 1.0, 1.7))) * (half)lerp(0.80, 1.18, FcLN(wp, lw, 0.08, (bid - 1.0) * 3.7));
                    float hb = FcHash(float2(bid, 7.3)); bc = hb < 0.6 ? cRed : (hb < 0.78 ? cPale : cDark);
                    bc *= lerp(0.82h, 1.16h, (half)FcHash(float2(bid, 1.7))) * (half)lerp(0.80, 1.18, FcLN(wp, lw, 0.08, bid * 3.7));   // per-band lateral tone drift (no evenly painted stripe)
                    bc = lerp(bcPrev, bc, (half)smoothstep(0.0, 0.38, bf));
                }
                bc = lerp(half3(0.47h, 0.26h, 0.165h) * (half)lerp(0.8, 1.2, FcLN(wp, lw, 0.08, bid * 3.7)), bc, 0.6h);   // ROCKSKIN: less palette contrast
                half ledge = (half)smoothstep(0.0, 0.38, bf);
                float fine = FcLN(wp, lw, 1.7, wp.y * 7.0) * 0.6 + FcLN(wp, lw, 5.0, wp.y * 19.0) * 0.4;   // fine horizontal grain
                fine = lerp(fine, 0.5, stFar);   // DUNEMAT: the 1.7/5.0 m^-1 height-scaled grain aliased into scanlines on far mesas
                half3 banded = bc * (0.40h + grain * 0.8h) * lerp(1.0h, lerp(0.6h, 1.0h, ledge), 1.0h - 0.75h * stFar) * (half)lerp(0.8, 1.2, fine);
                float vs = FcLN(wp, lw, 0.30, wp.y * 0.10) * 0.6 + FcLN(wp, lw, 0.75, wp.y * 0.22) * 0.4;   // STRETCH: was 0.9/0.05 + 2.2/0.13 = 18:1 hairs; now ~3:1 blotches       // vertical erosion streaks (rain runnels down the face)
                banded *= (half)lerp(1.0, lerp(0.74, 1.12, smoothstep(0.30, 0.78, vs)), 1.0 - stFar * 0.8);
                float run = FcLN(wp, lw, 0.45, wp.y * 0.12);   // STRETCH: was 1.6/0.03 (53:1)
                banded = lerp(banded, banded * half3(0.52h, 0.50h, 0.50h), (half)(smoothstep(0.70, 0.9, run) * 0.75 * (1.0 - stFar)));               // dark desert-varnish runnels
                half bl = dot(banded, half3(0.3h, 0.59h, 0.11h));
                banded = lerp(bl.xxx * half3(1.10h, 0.95h, 0.80h), banded, 0.80h);                                                   // pull the chroma down toward warm sandstone
                float streak = FcLN(wp, lw, 0.35, wp.y * 0.30);   // STRETCH: was 0.9/0.12 on x+z                                           // vertical scree / sand streaks
                half3 sandy = half3(0.46h, 0.30h, 0.19h) * (0.45h + grain * 0.8h);
                banded = lerp(banded, sandy, (half)(smoothstep(0.55, 0.85, streak) * 0.55 * (1.0 - stFar)));
                // ROCKSKIN: the heightmap wall is bumpy, so its iso-height contours close into woodgrain rings whenever the bands are strong: keep only ~40% of the band/streak tone variation, the cliff photo grain carries the detail
                half3 flatRock = half3(0.47h, 0.26h, 0.165h) * (0.40h + grain * 0.8h);
                banded = lerp(flatRock, banded, 0.4h * (1.0h - 0.6h * stFar));   // DUNEMAT: far band contrast relaxes (no stripe ladders on distant walls)
                half3 slopeCol = lerp(sandy, banded, 0.5h);
                float stW = smoothstep(0.42, 0.72, 1.0 - abs(gn.y)); /* ROCKSKIN: was 0.32-0.5 */                  // ~48+ deg: real cliff
                tri = lerp(slopeCol, banded, (half)stW);
            }
            half tl = dot(tri, half3(0.3h, 0.59h, 0.11h));
            if (_CliffOn < 0.5)
            {
                tri = lerp(tl.xxx, tri, 0.5h);                                       // photo is sandy: pull toward grey stone
                tri = pow(max(tri, 0.001h), 1.45h) * 1.35h * half3(1.0h, 0.97h, 0.92h); // and add contrast so cracks and ledges read
            }
            // earthen banks (25-55 deg) are mossy leaf soil with rock showing through, not bare strata; only true cliffs (>~55 deg) stay stone
            half fcN = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, IN.positionWS.xz * 0.043 + IN.positionWS.y * 0.02).r;
            half fcMossK = (half)((1.0 - smoothstep(0.34, 0.52, 1.0 - abs(gn.y))) * saturate(0.55 + (fcN - 0.35) * 2.2));
            half3 fcMoss = half3(0.15h, 0.21h, 0.075h) * (0.45h + tl * 2.2h) * lerp(0.8h, 1.2h, fcN);
            tri = lerp(tri, fcMoss, fcMossK * 0.82h * (_StrataOn > 0.5 ? 0.0h : 1.0h));
            albedo = lerp(albedo, tri, rw);
            // proper normal-mapped rock: triplanar whiteout-blended world normal from the rock normal map (applied after InitializeInputData)
            float3 gm = fcGn;
            float3 sg = sign(gm);
            half3 nX = UnpackNormalScale(SAMPLE_TEXTURE2D(_Normal3, sampler_Splat0, ap.zy), _NormalScale3 * 1.4h);
            half3 nZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_Normal3, sampler_Splat0, ap.xy), _NormalScale3 * 1.4h);
            if (_CliffOn > 0.5)
            {
                nX = UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffN, sampler_Splat0, ac.zy), 1.6h);
                nZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffN, sampler_Splat0, ac.xy), 1.6h);
            }
            float3 tX = float3(nX.xy + gm.zy, abs(nX.z) * gm.x); tX.x *= sg.x;
            float3 tZ = float3(nZ.xy + gm.xy, abs(nZ.z) * gm.z); tZ.x *= sg.z;
            fcRockWN = normalize(tX.zyx * bw.x + tZ.xyz * bw.z);
            fcRockW = rw;
            normalTS = lerp(normalTS, half3(0, 0, 1), rw);
        }
    }
#endif
    half3 fcAlbBefore = albedo;
    if (fmod(floor(_FcDbg / 2.0), 2.0) < 0.5) FcMacroVariation(IN.positionWS, albedo);
    albedo = lerp(albedo, lerp(fcAlbBefore, albedo, 0.5h), (half)fcSteepGeo);
    if (_StrataOn > 0.5 && fmod(_FcDbg, 2.0) < 0.5)
    {   // DUNEMAT: desert sand skin. (1) calmer chroma, (2) 290 m / 770 m tone octaves so far dunes read as soft large patches, (3) near-field grain from layer 0 at a 2 m period,
        // (4) three scales of wind ripple (3.2 m / 0.9 m / 0.3 m) as albedo + a detail normal, each faded out by its own distance so nothing aliases or repeats at range
        float2 q = IN.positionWS.xz;
        half lsum = dot(albedo, half3(0.3h, 0.55h, 0.15h));
        albedo = lerp(lsum.xxx, albedo, 0.97h);   // (chroma left essentially alone: the 0.84 version read washed out)
        float mA = FcVNoise(q * 0.0042 + 53.0), mB = FcVNoise(q * 0.0013 + 7.0);
        albedo *= (half)lerp(0.86, 1.14, mA) * lerp(half3(1.04h, 1.0h, 0.93h), half3(0.97h, 1.0h, 1.05h), (half)mB);
        float nearK = 1.0 - smoothstep(6.0, 48.0, fcDist);
        if (nearK > 0.01)
        {
            half gl = dot(SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, IN.uvSplat01.xy * 3.7 + 0.11).rgb, half3(0.3h, 0.55h, 0.15h));
            half glMean = dot(SAMPLE_TEXTURE2D_LOD(_Splat0, sampler_Splat0, IN.uvSplat01.xy, 9.0).rgb, half3(0.3h, 0.55h, 0.15h));   // energy-neutral: detail / its own mean (the first version brightened the sand ~+10)
            albedo *= (half)lerp(1.0, clamp(gl / max(glMean, 0.05h), 0.6h, 1.5h), 0.5 * nearK);
        }
#ifndef TERRAIN_SPLAT_ADDPASS
        float sandW = (splatControl.r + splatControl.g) * (1.0 - fcSteepGeo);
        if (sandW > 0.01 && fcDist < 170.0)
        {
            float2 wd = float2(0.94, -0.34);
            float patchK = smoothstep(0.25, 0.7, FcVNoise(q * 0.045 + 3.0));          // ripple fields vs smooth drifts
            float warp = (FcVNoise(q * 0.035) - 0.5) * 16.0 + (FcVNoise(q * 0.13 + 9.0) - 0.5) * 2.4;
            float s = dot(q, wd) + warp;
            float f1 = 1.0 - smoothstep(35.0, 150.0, fcDist), f2 = 1.0 - smoothstep(14.0, 52.0, fcDist), f3 = 1.0 - smoothstep(4.0, 17.0, fcDist);
            float p1 = s * (6.2832 / 3.2), p2 = (s + (FcVNoise(q * 0.4) - 0.5) * 1.5) * (6.2832 / 0.9), p3 = (dot(q, float2(0.8, -0.6)) + (FcVNoise(q * 1.6) - 0.5) * 0.6) * (6.2832 / 0.3);
            float a1 = 0.034 * f1 * (0.35 + 0.65 * patchK), a2 = 0.013 * f2 * (0.3 + 0.7 * patchK), a3 = 0.0045 * f3;
            float g1 = a1 * cos(p1) * (6.2832 / 3.2), g2 = a2 * cos(p2) * (6.2832 / 0.9), g3 = a3 * cos(p3) * (6.2832 / 0.3);
            float2 rg = -(g1 + g2) * wd - g3 * float2(0.8, -0.6);
            normalTS.xy += (half2)(rg * sandW);
            normalTS = normalize(normalTS);
            albedo *= (half)(1.0 + sandW * (0.07 * f1 * sin(p1) * (0.4 + 0.6 * patchK) + 0.035 * f2 * sin(p2)));
        }
#endif
        albedo *= 0.94h;   // energy: the sand skin measured ~+9 mean luminance over the old terrain, trimmed back to match
    }
    if (fmod(floor(_FcDbg / 16.0), 2.0) < 0.5)
    {   // coprime-scale luminance overlay from layer 0 (~30 m): second, unrelated tiling period over every layer
        half lum = dot(SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, IN.uvSplat01.xy * 0.173 + 0.37).rgb, half3(0.3h, 0.55h, 0.15h));
        albedo *= lerp(1.0h, saturate(lum * 3.3h), 0.55h);
    }

    half4 defaultMetallic = half4(_Metallic0, _Metallic1, _Metallic2, _Metallic3);
    half4 defaultOcclusion = half4(_MaskMapRemapScale0.g, _MaskMapRemapScale1.g, _MaskMapRemapScale2.g, _MaskMapRemapScale3.g) +
                            half4(_MaskMapRemapOffset0.g, _MaskMapRemapOffset1.g, _MaskMapRemapOffset2.g, _MaskMapRemapOffset3.g);

    half4 maskSmoothness = half4(masks[0].a, masks[1].a, masks[2].a, masks[3].a);
    defaultSmoothness = lerp(defaultSmoothness, maskSmoothness, hasMask);
    half smoothness = dot(splatControl, defaultSmoothness);
    smoothness = lerp(smoothness, 0.22h, (half)fcSteepGeo);   // steep = dry rock

    half4 maskMetallic = half4(masks[0].r, masks[1].r, masks[2].r, masks[3].r);
    defaultMetallic = lerp(defaultMetallic, maskMetallic, hasMask);
    half metallic = dot(splatControl, defaultMetallic);
    if (_StrataOn > 0.5) metallic = 0.0h;   // GROUND4: dry earth is never metal

    half4 maskOcclusion = half4(masks[0].g, masks[1].g, masks[2].g, masks[3].g);
    defaultOcclusion = lerp(defaultOcclusion, maskOcclusion, hasMask);
    half occlusion = dot(splatControl, defaultOcclusion);
    if (_StrataOn > 0.5)   // GROUND4: desert ground is dry matte earth. The raw mask-map AO/smoothness (layer remaps are NOT applied to sampled masks) made the cracked-earth layers dark glossy plates with gold glints
    {
        smoothness = min(smoothness, 0.15h);   // MAINCHECK6: 0.10 made sand/rock flat and dull; 0.15 keeps a little sand sparkle, salt stays matte via its own low smoothness
        occlusion = lerp(occlusion, 1.0h, 0.5h);   // MAINCHECK6: 0.7 -> 0.5, a bit of contact AO back on sand and rock
    }

    // ---- wet ground: puddles in the low spots of mud/leaf litter (mirror-smooth + darker, so the skybox/probe reflects), damp sheen on the rest ----
    {
        float2 wp = IN.positionWS.xz;
        float blob = FcVNoise(wp * 0.11 + 3.0) * 0.62 + FcVNoise(wp * 0.37 + 19.0) * 0.38;   // basins ~9 m and ~3 m
        float flat = saturate((IN.normal.y - 0.9) * 12.0);                                  // water only sits on level ground
        float low = 1.0 - smoothstep(0.35, 0.8, fcHeight);                                  // texture low spots: ruts, hollows
        float mudy = saturate(splatControl.r * 1.0 + splatControl.g * 0.6 + splatControl.b * 0.15) * (1.0 - fcSteepGeo) * (_StrataOn > 0.5 ? 0.0 : 1.0);   // SUMMIT2: desert (strata on) is dry: no puddles/wet glints/damp (they made the road a glossy blown-out gold)
        float pud = smoothstep(0.56, 0.63, blob) * flat * mudy * (0.35 + 0.65 * low);
        float damp = mudy * 0.5 * (0.5 + 0.5 * FcVNoise(wp * 0.05 + 41.0));
        albedo *= lerp(1.0h, 0.6h, (half)pud) * lerp(1.0h, 0.9h, (half)damp);
        smoothness = lerp(smoothness, 0.8h, (half)pud);
        smoothness = saturate(smoothness + 0.14h * (half)damp * (half)(1.0 - pud));
        {   // ground4: wet glints, small slick patches in ruts/hollows of mud: darker + glossy so the low sun flashes off them (not a whole-road gloss: that read as concrete)
            float gl = FcVNoise(wp * 0.85 + 7.0) * 0.6 + FcVNoise(wp * 2.3 + 31.0) * 0.4;
            float gm = smoothstep(0.5, 0.68, gl) * mudy * (0.3 + 0.7 * low) * (1.0 - pud);
            albedo *= lerp(1.0h, 0.72h, (half)gm);
            smoothness = lerp(smoothness, 0.7h, (half)gm);
        }
        albedo *= lerp(half3(1, 1, 1), half3(1.22h, 1.0h, 0.78h), (half)(mudy * 0.45));   // warm packed-earth tint (shade was turning it blue-grey)
#ifdef TERRAIN_SPLAT_ADDPASS
        {   // layer 4 = river-bank sludge: dark, saturated and glossy (read as dry tan crackle before)
            half sl = splatControl.r * (_StrataOn > 0.5 ? 0.0h : 1.0h);   // GROUND3: Desert (strata on) has no river sludge: layer 4 there is a normal ground layer
            albedo *= lerp(1.0h, 0.5h, sl) * lerp(half3(1, 1, 1), half3(0.9h, 0.95h, 0.8h), sl);
            smoothness = lerp(smoothness, 0.72h, sl * 0.85h);
            occlusion = lerp(occlusion, 0.7h, sl);
        }
#endif
        normalTS = normalize(lerp(normalTS, half3(0, 0, 1), (half)(pud * 0.9)));
        occlusion = lerp(occlusion, 0.5h, (half)pud);   // puddles under the canopy reflect dark foliage, not the open sky (probe is sky-only)
    }
#endif

    if (fmod(floor(_FcDbg / 8.0), 2.0) > 0.5) normalTS = half3(0, 0, 1);
    InputData inputData;
    InitializeInputData(IN, normalTS, inputData);
#if !defined(TERRAIN_SPLAT_BASEPASS) && !defined(TERRAIN_SPLAT_ADDPASS)
    inputData.normalWS = NormalizeNormalPerPixel(lerp(inputData.normalWS, (half3)fcRockWN, (half)fcRockW));
#endif
    SetupTerrainDebugTextureData(inputData, IN.uvMainAndLM.xy);

#if defined(_DBUFFER)
    half3 specular = half3(0.0h, 0.0h, 0.0h);
    ApplyDecal(IN.clipPos,
        albedo,
        specular,
        inputData.normalWS,
        metallic,
        occlusion,
        smoothness);
#endif

    InitializeBakedGIData(IN, inputData);
#ifndef TERRAIN_SPLAT_ADDPASS
    {   // camp clearings: warm unshadowed fill on the ground (see CampFillZone)
        float fillW = 0;
        for (int fi = 0; fi < 8; fi++)
            if (fi < (int)_FcFillCount) fillW += 1.0 - smoothstep(0.25, 1.0, distance(IN.positionWS.xz, _FcFill[fi].xz) / max(_FcFill[fi].w, 1.0));
        inputData.bakedGI += half3(1.0h, 0.82h, 0.58h) * (half)(saturate(fillW) * 1.5);
    }
#endif

#ifdef TERRAIN_GBUFFER

    BRDFData brdfData;
    InitializeBRDFData(albedo, metallic, /* specular */ half3(0.0h, 0.0h, 0.0h), smoothness, alpha, brdfData);

    // Baked lighting.
    half4 color;
    Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI, inputData.shadowMask);
    color.rgb = GlobalIllumination(brdfData, (BRDFData)0, 0, inputData.bakedGI, occlusion, inputData.positionWS,
                                   inputData.normalWS, inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV);
    color.a = alpha;
    SplatmapFinalColor(color, inputData.fogCoord);

    // Dynamic lighting: emulate SplatmapFinalColor() by scaling gbuffer material properties. This will not give the same results
    // as forward renderer because we apply blending pre-lighting instead of post-lighting.
    // Blending of smoothness and normals is also not correct but close enough?
    brdfData.albedo.rgb *= alpha;
    brdfData.diffuse.rgb *= alpha;
    brdfData.specular.rgb *= alpha;
    brdfData.reflectivity *= alpha;
    inputData.normalWS = inputData.normalWS * alpha;
    smoothness *= alpha;

    return PackGBuffersBRDFData(brdfData, inputData, smoothness, color.rgb, occlusion);
#else

    half4 color = UniversalFragmentPBR(inputData, albedo, metallic, /* specular */ half3(0.0h, 0.0h, 0.0h), smoothness, occlusion, /* emission */ half3(0, 0, 0), alpha);

    SplatmapFinalColor(color, inputData.fogCoord);

    outColor = half4(color.rgb, 1.0h);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
#endif
}

// Shadow pass

// Shadow Casting Light geometric parameters. These variables are used when applying the shadow Normal Bias and are set by UnityEngine.Rendering.Universal.ShadowUtils.SetupShadowCasterConstantBuffer in com.unity.render-pipelines.universal/Runtime/ShadowUtils.cs
// For Directional lights, _LightDirection is used when applying shadow Normal Bias.
// For Spot lights and Point lights, _LightPosition is used to compute the actual light direction because it is different at each shadow caster geometry vertex.
float3 _LightDirection;
float3 _LightPosition;

struct AttributesLean
{
    float4 position     : POSITION;
    float3 normalOS       : NORMAL;
    float2 texcoord     : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct VaryingsLean
{
    float4 clipPos      : SV_POSITION;
    float2 texcoord     : TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
};

VaryingsLean ShadowPassVertex(AttributesLean v)
{
    VaryingsLean o = (VaryingsLean)0;
    UNITY_SETUP_INSTANCE_ID(v);
    TerrainInstancing(v.position, v.normalOS, v.texcoord);

    float3 positionWS = TransformObjectToWorld(v.position.xyz);
    float3 normalWS = TransformObjectToWorldNormal(v.normalOS);

#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif

    float4 clipPos = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));

#if UNITY_REVERSED_Z
    clipPos.z = min(clipPos.z, UNITY_NEAR_CLIP_VALUE);
#else
    clipPos.z = max(clipPos.z, UNITY_NEAR_CLIP_VALUE);
#endif

    o.clipPos = clipPos;

    o.texcoord = v.texcoord;

    return o;
}

half4 ShadowPassFragment(VaryingsLean IN) : SV_TARGET
{
#ifdef _ALPHATEST_ON
    ClipHoles(IN.texcoord);
#endif
    return 0;
}

// Depth pass

VaryingsLean DepthOnlyVertex(AttributesLean v)
{
    VaryingsLean o = (VaryingsLean)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    TerrainInstancing(v.position, v.normalOS);
    o.clipPos = TransformObjectToHClip(v.position.xyz);
    o.texcoord = v.texcoord;
    return o;
}

half4 DepthOnlyFragment(VaryingsLean IN) : SV_TARGET
{
#ifdef _ALPHATEST_ON
    ClipHoles(IN.texcoord);
#endif
#ifdef SCENESELECTIONPASS
    // We use depth prepass for scene selection in the editor, this code allow to output the outline correctly
    return half4(_ObjectId, _PassValue, 1.0, 1.0);
#endif
    return IN.clipPos.z;
}

#endif
