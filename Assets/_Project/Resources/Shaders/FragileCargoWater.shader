// Water surface: the hidden reflection camera's picture (planar, so the dock, barge and sky are really mirrored), rippled by a few travelling
// waves, stronger at a glancing angle, over a deep-to-shallow tint, with a sun glint.
// Lives in Resources so a player build always includes it.
Shader "FragileCargo/Water"
{
    Properties
    {
        _ReflectionTex ("Reflection", 2D) = "black" {}
        _Deep ("Deep colour", Color) = (0.09, 0.08, 0.03, 1)
        _Shallow ("Shallow colour", Color) = (0.26, 0.19, 0.07, 1)
        _Silt ("Silt colour (muddy patches)", Color) = (0.34, 0.22, 0.09, 1)
        _Foam ("Foam colour", Color) = (0.85, 0.86, 0.78, 1)
        _Flow ("Flow (m/s, xz)", Vector) = (0.5, 0.0, 0, 0)
        _Mirror ("1 = use the reflection picture, 0 = sky tint", Float) = 1
        _FoamSoft ("1 = broken, animated, flow-streaked foam that also hugs whatever pokes through the surface (depth contact): river jams, not flat decals", Float) = 0
        _VertexColor ("1 = read shoreline fade/foam from vertex colour", Float) = 0
        _FoamOnly ("1 = draw only shoreline foam (vertex colour r = 1 - foam, a = fade; a mesh without colours is plain water)", Float) = 0
        _Opacity ("Opacity facing down", Range(0, 1)) = 0.92
        _Debug ("Show only the reflection (diagnostic)", Float) = 0
        _Desert ("1 = clear desert water: skybox reflection, neutral bed tint, no leaves", Range(0, 1)) = 0
        _Refract ("Refraction strength (needs the camera opaque texture)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Shallow;
                half4 _Silt;
                half4 _Foam;
                float4 _Flow;
                half _Mirror;
                half _FoamOnly;
                half _FoamSoft;
                half _VertexColor;
                half _Opacity;
                half _Debug;
                half _Refract;
                half _Desert;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; float3 posWS : TEXCOORD1; float fog : TEXCOORD2; float4 color : COLOR; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.color = input.color;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // Slope of a sum of travelling sine waves: the surface normal is (-dx, 1, -dz) normalised.
            float2 WaveSlope(float2 p, float t)
            {
                float2 d = 0;
                d += float2(0.9, 0.4) * 0.030 * cos(dot(p, float2(0.9, 0.4)) * 1.9 + t * 1.3);
                d += float2(-0.5, 0.85) * 0.022 * cos(dot(p, float2(-0.5, 0.85)) * 3.1 + t * 1.7);
                d += float2(0.2, -0.95) * 0.014 * cos(dot(p, float2(0.2, -0.95)) * 5.7 + t * 2.3);
                return d;
            }

            // Small-ripple slope from two scrolling noise octaves (a procedural normal map; no texture needed, fades out with distance to avoid shimmer).
            float2 RippleSlope(float2 p, float t, float fade)
            {
                float2 e = float2(0.31, 0.0);
                float2 q1 = p * 3.3;
                float2 q2 = p * 8.7 + float2(t * 0.15, 0);
                float h1 = VNoise(q1), h2 = VNoise(q2);
                float2 s1 = float2(VNoise(q1 + e.xy) - h1, VNoise(q1 + e.yx) - h1);
                float2 s2 = float2(VNoise(q2 + e.xy) - h2, VNoise(q2 + e.yx) - h2);
                return (s1 * 0.16 + s2 * 0.09) * fade;
            }

            // Animated caustic web: the bright ridges where two drifting ridged-noise layers cross (original, not copied from anywhere), ~0..1.
            float Ridge(float2 p) { return 1.0 - abs(2.0 * VNoise(p) - 1.0); }
            float Caustic(float2 p, float t)
            {
                float a = Ridge(p * 1.1 + float2(t * 0.21, t * 0.13));
                float b = Ridge(p * 1.7 + float2(-t * 0.27, t * 0.19) + 5.3);
                return saturate(pow(a * b, 5.0) * 2.2);
            }

            half3 SampleMirror(float2 uv, float radius)
            {
                // 9-tap rotated disc over a mip-mapped picture: hides the low-resolution mirror's blockiness and gives a soft, rippled reflection.
                static const float2 taps[8] = { float2(0.71, 0.0), float2(-0.71, 0.0), float2(0.0, 0.71), float2(0.0, -0.71), float2(0.5, 0.5), float2(-0.5, 0.5), float2(0.5, -0.5), float2(-0.5, -0.5) };
                half3 acc = SAMPLE_TEXTURE2D_LOD(_ReflectionTex, sampler_ReflectionTex, uv, 1.0).rgb * 2.0;
                [unroll] for (int k = 0; k < 8; k++)
                    acc += SAMPLE_TEXTURE2D_LOD(_ReflectionTex, sampler_ReflectionTex, uv + taps[k] * radius * float2(0.56, 1.0), 1.0 + radius * 90.0).rgb;
                return acc * (1.0 / 10.0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float4 vcol = lerp(float4(1, 1, 1, 1), i.color, _VertexColor);
                float t = _Time.y;
                float2 flowDir = normalize(_Flow.xy + float2(1e-4, 0));
                float2 fperp = float2(-flowDir.y, flowDir.x);
                float2 pw = i.posWS.xz - _Flow.xy * t * 2.5; // fast, so the current is visible: ripples, flecks and debris all slide downstream
                float2 p = i.posWS.xz - _Flow.xy * t;
                float2 pf = float2(dot(pw, flowDir), dot(pw, fperp)); // along / across the current
                float dist = length(_WorldSpaceCameraPos - i.posWS);
                float foamNoise = VNoise(p * 2.2 + float2(0, t * 0.15)) * 0.6 + VNoise(p * 6.0 - float2(t * 0.2, 0)) * 0.4;

                float2 suv = i.screenPos.xy / i.screenPos.w;
                float3 view = normalize(_WorldSpaceCameraPos - i.posWS);
                float facing = saturate(view.y);
                // Water depth under this pixel (metres, vertical) from the camera depth texture: shallows, shorelines and objects standing in the water.
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float depthV = max(sceneEye - i.screenPos.w, 0.0) * facing;
                float depthOk = step(0.0001, SampleSceneDepth(suv)); // 0 on pure sky (reversed-z): treat as deep

                if (_Debug > 1.5) return half4(saturate(depthV / 4.0), depthOk, frac(sceneEye * 0.1), 1);
                float shoreFoam = (1.0 - saturate(depthV / 0.35)) * depthOk;
                if (_FoamOnly > 0.5)
                {
                    if (_FoamSoft > 0.5)
                    {
                        // streaks stretched along the current (pf = along/across), sliding downstream; fine lace on top; breaks up the vertex-colour mask so no outline of the mesh shows
                        float mask = saturate(1.0 - vcol.r);
                        float streak = VNoise(float2(pf.x * 0.9, pf.y * 3.4)) * 0.6 + VNoise(float2(pf.x * 2.3 + 7.0, pf.y * 8.0)) * 0.4;
                        float lace = VNoise(p * 7.0 + float2(0, t * 0.35)) * 0.6 + VNoise(p * 15.0 - float2(t * 0.3, 3.0)) * 0.4;
                        float core = mask * (0.30 + 1.15 * streak) + (lace - 0.5) * 0.40;
                        float broken = smoothstep(0.20, 0.62, core);
                        float contact = (1.0 - saturate(depthV / 0.45)) * depthOk * smoothstep(0.25, 0.75, lace + 0.25 * mask);   // wets the logs' waterline
                        float a = saturate(max(broken * 0.9, contact * 0.85)) * vcol.a * smoothstep(0.0, 0.12, mask + contact);
                        half3 fc = _Foam.rgb * half3(0.80, 0.78, 0.70) * (0.78 + 0.22 * lace);   // silty river: grey-tan foam, never paper white
                        return half4(fc, a);
                    }
                    float f = saturate((1.0 - vcol.r) * (0.35 + foamNoise * 1.3) - 0.15);
                    return half4(_Foam.rgb, saturate(f * 1.6) * vcol.a);
                }

                float detailFade = saturate(1.0 - dist / 70.0);
                float2 slope = WaveSlope(p, t);
                // fine ripples + long flow-aligned swirls so the current is visible from above
                float2 q = pf * float2(0.7, 1.4);
                float2 sw = float2(VNoise(q) - VNoise(q + float2(1.7, 0)), VNoise(q * 1.7 + 4.0) - VNoise(q * 1.7 + float2(0, 1.7) + 4.0)) * 0.09;
                slope += sw.x * flowDir + sw.y * fperp;
                float2 rs = RippleSlope(pf * float2(0.85, 1.0), t, detailFade); // stretched along the flow: streaks, not blobs
                slope += rs.x * flowDir + rs.y * fperp;
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                float nv = saturate(dot(view, n));
                float fresnel = 0.02 + 0.98 * pow(1.0 - nv, 5.0);

                // What the surface mirrors at a glancing angle is the dark jungle wall and a deep sky, not a bright haze: keep the horizon tint low.
                half3 skyCol = lerp(half3(0.30, 0.42, 0.55), half3(0.20, 0.25, 0.25), pow(1.0 - facing, 1.5));
                if (_Desert > 0.5)
                {
                    float3 rv = reflect(-view, n);
                    rv.y = abs(rv.y);   // never mirror the (dark) ground half of the probe
                    skyCol = GlossyEnvironmentReflection(rv, 0.06, 1.0);
                }
                half3 reflected;
                if (_Mirror > 0.5)
                {
                    float2 uv = suv;
                    uv.x = 1.0 - uv.x;
                    uv += n.xz * (0.04 + 0.12 * (1.0 - facing));
                    float blur = 0.0035 + 0.012 * (1.0 - facing) + 0.003 * saturate(dist / 120.0);
                    reflected = SampleMirror(uv, blur);
                    reflected = lerp(skyCol * 0.8, reflected, 0.88);
                    reflected *= lerp(1.0, 0.72, 1.0 - facing); // the mirror camera has no fog/haze of its own: do not let it out-glow the real scene
                }
                else
                {
                    reflected = skyCol * (0.7 + 0.3 * dot(n, float3(0, 1, 0)));
                }

                if (_Debug > 0.5) return half4(reflected * half3(1.0, 0.3, 1.0) + half3(0.25, 0.0, 0.0), 1);

                // Murky Amazon body: tea-coloured, drifting silt patches, lighter streaks along the current.
                half3 bodyDeep = _Deep.rgb;
                half3 bodyShallow = _Shallow.rgb;
                float silt = VNoise(p * 0.07 + 3.1) * 0.6 + VNoise(p * float2(0.12, 0.6)) * 0.4;
                float streak = VNoise(pf * float2(0.25, 2.4) + float2(0, 7.0)) * 0.6 + VNoise(pf * float2(0.9, 5.0)) * 0.4;
                float depthK = lerp(6.0, depthV, depthOk); // sky behind = bottomless
                depthK = lerp(depthK, depthK * (0.45 + 1.1 * VNoise(p * 0.045 + 21.0)), depthOk * 0.7); // channel / shoal variation
                // Deeper water slowly turns from the shallow tea to the dark deep colour; large soft patches break up the flat tone.
                half3 body = lerp(bodyShallow, bodyDeep, saturate(depthK / 5.0));
                body = lerp(body, bodyDeep, saturate(0.5 - facing * 0.5) * 0.4);
                body = lerp(body, _Silt.rgb, smoothstep(0.3, 0.75, silt) * 0.55);
                body *= lerp(0.7 + streak * 0.72, 0.9 + streak * 0.2, _Desert);   // visible flow streaks
                body = lerp(body, bodyDeep * 0.8, smoothstep(2.5, 6.0, depthK) * 0.45 * depthOk);   // deeper channel reads darker
                // near the banks: shallow silt and algae tint, irregular (noise-warped) so no tidy band follows the waterline
                float bankK = (1.0 - saturate(depthV / (1.2 + 2.2 * VNoise(p * 0.3 + 9.0)))) * depthOk;
                body = lerp(body, lerp(_Silt.rgb, half3(0.17, 0.2, 0.07), VNoise(p * 0.5 + 2.0)), bankK * 0.5);
                // DESERT SHALLOWS (dressing 2026-12-19): the first ~0.8 m of depth shows the sandy bed (warm olive-tan, noise-patched) instead of the same saturated turquoise as the channel, so the water reads shallow-to-deep: sand -> green-teal -> dark teal.
                float sandK = (1.0 - smoothstep(0.0, 0.85 + 0.5 * VNoise(p * 0.35 + 4.0), depthV)) * depthOk * _Desert;
                body = lerp(body, half3(0.34, 0.30, 0.17) * (0.8 + 0.4 * streak), sandK * 0.62);
                Light sun = GetMainLight();
                body *= 0.55 + 0.7 * sun.color;

                // Refraction: the bed seen through the surface is the opaque picture shifted by the ripple slope (more with depth, none beside objects
                // that stand in front of the water). Falls back to the plain body where the camera made no opaque texture.
                float2 refr = n.xz * (0.06 + 0.16 * saturate(depthV * 0.7)) * _Refract * depthOk;
                float2 ruv = suv + refr;
                float sceneAt = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (sceneAt < i.screenPos.w) ruv = suv; // something nearer than the surface: do not drag it into the water
                half3 bed = SampleSceneColor(ruv);
                float bedOk = step(0.003, dot(bed, half3(1, 1, 1))) * depthOk * step(0.01, _Refract);
                // Light reaching the bed and back: red survives longest in tea water, blue is gone within a metre or two.
                float3 trans = exp(-depthV * lerp(float3(1.1, 1.6, 2.6), float3(0.9, 0.45, 0.35), _Desert)) * bedOk * 0.75;
                bed *= lerp(half3(0.62, 0.5, 0.32), half3(0.88, 0.84, 0.74), _Desert); // tea-stained: even a bright mud bed reads brown through the water
                // Sunlit caustics on the bed: strongest in the first metre of water.
                float caus = Caustic(p, t) * saturate(1.25 - depthK) * depthOk * detailFade;
                bed += sun.color * half3(1.0, 0.95, 0.7) * caus * 0.4;
                // Wet edge: the last few tens of centimetres of water over the bank are darker (soaked mud, shadowed by the waterline).
                float wet = (1.0 - saturate(depthV / 0.45)) * depthOk;
                bed *= 1.0 - 0.45 * wet;
                half3 under = bed * trans + body * (1.0 - trans);
                under += sun.color * half3(1.0, 0.95, 0.7) * caus * 0.18 * (1.0 - bedOk);

                // Schlick fresnel: head-on you look into the water, at a glancing angle it is a dark mirror (capped, tea water never mirrors fully).
                half3 colour = lerp(under, reflected, min(saturate(fresnel * 1.1 + 0.09 + 0.12 * _Desert), lerp(0.85, 0.96, _Desert)));

                float3 h = normalize(sun.direction + view);
                float spec = pow(saturate(dot(n, h)), 260.0);
                float glint = pow(saturate(dot(n, h)), 40.0);
                colour += sun.color * (spec * 2.4 + glint * 0.12);

                // Floating leaves and twigs drifting with the current (cell hash, two scales; only near the camera).
                float2 lc = pf * 0.21;
                float2 lid = floor(lc), lf = frac(lc) - 0.5;
                float lh = Hash(lid);
                float2 loff = (float2(Hash(lid + 7.1), Hash(lid + 3.3)) - 0.5) * 0.5;
                float la = Hash(lid + 1.7) * 6.2831;
                float2 ld = lf - loff;
                float2 lr = float2(ld.x * cos(la) + ld.y * sin(la), -ld.x * sin(la) + ld.y * cos(la));
                float leaf = (1.0 - smoothstep(0.55, 1.0, length(lr / float2(0.075, 0.032)))) * step(0.72, lh) * detailFade;
                float twig = (1.0 - smoothstep(0.55, 1.0, length(lr / float2(0.16, 0.007)))) * step(0.9, Hash(lid + 9.9)) * detailFade;
                half3 leafCol = lerp(half3(0.16, 0.20, 0.05), half3(0.26, 0.15, 0.05), Hash(lid + 5.5));
                colour = lerp(colour, leafCol * (0.5 + 0.5 * sun.color), saturate(leaf * 0.9 + twig * 0.85) * depthOk * (1.0 - _Desert));

                // Foam: along the shore (vertex colour), where the water thins out around objects, plus drifting flecks.
                float foam = saturate((1.0 - vcol.r) * (0.3 + foamNoise * 1.4) - 0.1);
                float fpatch = smoothstep(0.52, 0.8, VNoise(i.posWS.xz * 0.11 + 13.0)); // foam only in drifting patches, never a continuous line
                float contact = saturate(shoreFoam * (foamNoise * 2.0 - 0.75) * fpatch * 1.3);
                // SHORE (desert water): a soft broken foam rim over the last ~0.25 m of depth so the sheet melts into the sand instead of cutting it with a hard line (wet-sand blend: foam fades in as depth -> 0, alpha eases out below)
                float rim = (1.0 - smoothstep(0.0, 0.26, depthV)) * smoothstep(0.0, 0.03, depthV + 0.02) * depthOk * (0.30 + 0.70 * foamNoise) * 0.5 * _Desert;
                contact = max(contact, rim);
                float fleck = smoothstep(0.78, 0.9, VNoise(p * 4.5 + float2(t * 0.3, 0.0)) * VNoise(p * 0.8 - t * 0.1) * 1.6) * 0.3 * saturate(1.0 - depthV / 1.5) * depthOk;
                // Convergence seams: thin broken foam lines that run with the current (eddy lines on a real river), in patches, fading with distance.
                float seamR = Ridge(pf * float2(0.16, 0.95) + float2(VNoise(pf * float2(0.05, 0.4)) * 3.0, 4.0));
                float seamMask = smoothstep(0.45, 0.7, VNoise(pf * float2(0.04, 0.25) + 11.0)) * smoothstep(0.3, 0.8, VNoise(pf * float2(0.35, 3.0) + 2.0));
                float seam = smoothstep(0.9, 0.975, seamR) * seamMask * saturate(1.0 - dist / 90.0) * 0.55;
                // Wavelet crests: short bright ridges that catch the sky, so the surface reads as moving water and not a smeared texture.
                float crestR = Ridge(pf * float2(1.3, 2.6) + float2(t * 0.35, 0.0));
                colour += skyCol * smoothstep(0.93, 0.99, crestR) * 0.22 * detailFade * (0.4 + 0.6 * fresnel);
                foam = saturate(max(foam, max(contact, max(fleck, seam))));
                colour = lerp(colour, _Foam.rgb * (0.75 + 0.25 * sun.color), foam);
                colour = MixFog(colour, lerp(ComputeFogFactorZ0ToFar(dist), 1.0, 0.35)); // per fragment: the sheet is 800 m wide; thinner haze over water

                // With the bed refracted in, only the last few centimetres blend out (the mesh edge meets the bank); without it thin water is see-through.
                float softOld = lerp(1.0, saturate(1.0 - exp(-depthV * 3.2)) * 0.9 + 0.1, depthOk);
                float softNew = lerp(1.0, smoothstep(0.0, lerp(0.07, 0.38, _Desert), depthV) * 0.95 + 0.05, depthOk);   // desert: a 0.38 m eased fade (was a 0.07 m ramp = a hard cut)
                float soft = lerp(softOld, softNew, bedOk);
                float alpha = saturate(max(lerp(bedOk > 0.5 ? 1.0 : _Opacity, 1.0, fresnel), foam)) * vcol.a * lerp(soft, 1.0, foam);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
