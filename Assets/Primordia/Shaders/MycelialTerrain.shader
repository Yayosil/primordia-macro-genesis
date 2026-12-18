Shader "Primordia/MycelialTerrain"
{
    Properties
    {
        _BaseMap ("Fallback Soil Albedo", 2D) = "white" {}
        _BumpMap ("Fallback Soil Normal", 2D) = "bump" {}
        _SoilAlbedo ("Soil Albedo", 2D) = "white" {}
        _SoilNormal ("Soil Normal", 2D) = "bump" {}
        _SoilRoughness ("Soil Roughness", 2D) = "gray" {}
        _MossAlbedo ("Moss Albedo", 2D) = "white" {}
        _MossNormal ("Moss Normal", 2D) = "bump" {}
        _MossRoughness ("Moss Roughness", 2D) = "gray" {}
        _AcidAlbedo ("Acid Mud Albedo", 2D) = "white" {}
        _AcidNormal ("Acid Mud Normal", 2D) = "bump" {}
        _AcidRoughness ("Acid Mud Roughness", 2D) = "gray" {}
        _AshAlbedo ("Ash Rock Albedo", 2D) = "white" {}
        _AshNormal ("Ash Rock Normal", 2D) = "bump" {}
        _AshRoughness ("Ash Rock Roughness", 2D) = "gray" {}

        _BarrenColor ("Barren Soil Tint", Color) = (0.62, 0.50, 0.36, 1)
        _EarthColor ("Moist Organic Loam Tint", Color) = (0.56, 0.45, 0.31, 1)
        _MossColor ("Living Mycelial Moss Tint", Color) = (0.34, 0.54, 0.25, 1)
        _VeinGlowColor ("Subterranean Vein Glow", Color) = (0.16, 0.86, 0.62, 1)
        _AmberCrackColor ("Amber Cracked Veins", Color) = (0.88, 0.58, 0.18, 1)
        _AcidMudColor ("Sterile Acid Mud Tint", Color) = (0.58, 0.62, 0.20, 1)
        _AcidCrustColor ("Sterile Acid Crust Tint", Color) = (0.76, 0.78, 0.60, 1)
        _AshColor ("Outer Dry Ash Rock Tint", Color) = (0.50, 0.45, 0.40, 1)
        _AshCrackColor ("Ash Crevice Tint", Color) = (0.28, 0.23, 0.20, 1)

        _Zone1Radius ("Zone 1 Radius", Float) = 11.5
        _Zone2Radius ("Zone 2 Radius", Float) = 24.5
        _LethalRadius ("Lethal Outer Radius", Float) = 39.0
        _TileScale ("Legacy Tile Scale", Float) = 16.0
        _MicroTileScale ("Micro UV Scale", Float) = 0.28
        _MacroTileScale ("Macro UV Scale", Float) = 0.11
        _BumpScale ("Normal Relief", Range(0, 2.5)) = 1.65
        _HeightBlendDepth ("Splat Height Blend", Range(0.04, 0.65)) = 0.14
        _OuterFogStart ("Outer Distance Fog Start", Float) = 44.0
        _OuterFogEnd ("Outer Distance Fog End", Float) = 135.0
        _OuterFogColor ("Outer Horizon Mist Color", Color) = (0.18, 0.38, 0.42, 1)
        _TerraformProgress ("Terraforming Progress", Range(0, 1)) = 0.0
        _ActiveNodeRatio ("Mycorrhizal Network Ratio", Range(0, 1)) = 0.0
        _MaxHdr ("Max HDR Cap", Range(0.5, 2.5)) = 1.38
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            TEXTURE2D(_SoilAlbedo);    SAMPLER(sampler_SoilAlbedo);
            TEXTURE2D(_SoilNormal);    SAMPLER(sampler_SoilNormal);
            TEXTURE2D(_SoilRoughness); SAMPLER(sampler_SoilRoughness);

            TEXTURE2D(_MossAlbedo);    SAMPLER(sampler_MossAlbedo);
            TEXTURE2D(_MossNormal);    SAMPLER(sampler_MossNormal);
            TEXTURE2D(_MossRoughness); SAMPLER(sampler_MossRoughness);

            TEXTURE2D(_AcidAlbedo);    SAMPLER(sampler_AcidAlbedo);
            TEXTURE2D(_AcidNormal);    SAMPLER(sampler_AcidNormal);
            TEXTURE2D(_AcidRoughness); SAMPLER(sampler_AcidRoughness);

            TEXTURE2D(_AshAlbedo);     SAMPLER(sampler_AshAlbedo);
            TEXTURE2D(_AshNormal);     SAMPLER(sampler_AshNormal);
            TEXTURE2D(_AshRoughness);  SAMPLER(sampler_AshRoughness);

            float4 _PrimordiaHeightFogParams; // x = fogStartY, y = fogFalloff, z = maxWeight, w = era3Strength
            float4 _PrimordiaActiveVeinSegs[24];
            float _PrimordiaActiveVeinPowers[24];
            int _PrimordiaActiveVeinCount;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                float4 _BarrenColor;
                float4 _EarthColor;
                float4 _MossColor;
                float4 _VeinGlowColor;
                float4 _AmberCrackColor;
                float4 _AcidMudColor;
                float4 _AcidCrustColor;
                float4 _AshColor;
                float4 _AshCrackColor;
                float _Zone1Radius;
                float _Zone2Radius;
                float _LethalRadius;
                float _TileScale;
                float _MicroTileScale;
                float _MacroTileScale;
                float _BumpScale;
                float _HeightBlendDepth;
                float _OuterFogStart;
                float _OuterFogEnd;
                float4 _OuterFogColor;
                float _TerraformProgress;
                float _ActiveNodeRatio;
                float _MaxHdr;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.23);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(hash21(i + float2(0.0, 1.0)), hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float fbm3(float2 p)
            {
                float sum = 0.0;
                sum += vnoise(p) * 0.55;
                sum += vnoise(p * 2.13 + float2(5.1, 2.7)) * 0.30;
                sum += vnoise(p * 4.29 + float2(9.3, 6.4)) * 0.15;
                return sum;
            }

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Retorna (edgeDist, cellId, gradDir.x, gradDir.y) para grietas y costra mineral
            float4 voronoiCrack(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);

                float2 mg = 0.0;
                float2 mr = 0.0;
                float md = 8.0;

                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = hash22(n + g);
                        float2 r = g + (0.04 + 0.92 * o) - f;
                        float d = dot(r, r);
                        if (d < md)
                        {
                            md = d;
                            mr = r;
                            mg = g;
                        }
                    }
                }

                float edgeD = 8.0;
                float2 edgeDir = float2(0.0, 0.0);
                [unroll]
                for (int j2 = -1; j2 <= 1; j2++)
                {
                    [unroll]
                    for (int i2 = -1; i2 <= 1; i2++)
                    {
                        float2 g = mg + float2((float)i2, (float)j2);
                        float2 o = hash22(n + g);
                        float2 r = g + (0.04 + 0.92 * o) - f;
                        float2 diff = r - mr;
                        float lenSq = dot(diff, diff);
                        if (lenSq > 1e-5)
                        {
                            float2 dir = diff * rsqrt(lenSq);
                            float d = dot(0.5 * (mr + r), dir);
                            if (d < edgeD)
                            {
                                edgeD = d;
                                edgeDir = dir;
                            }
                        }
                    }
                }

                float cellId = hash21(n + mg);
                return float4(edgeD, cellId, edgeDir.x, edgeDir.y);
            }

            float DistPointToSegSq(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float lenSq = dot(ab, ab);
                if (lenSq < 1e-4) return dot(p - a, p - a);
                float t = saturate(dot(p - a, ab) / lenSq);
                float2 proj = a + ab * t;
                float2 d = p - proj;
                return dot(d, d);
            }

            // Dual-scale anti-tiling sampling preservando 100% del microrrelieve normal (estilo UDN)
            void SamplePbrLayer(
                TEXTURE2D_PARAM(albedoTex, albedoSamp),
                TEXTURE2D_PARAM(normalTex, normalSamp),
                TEXTURE2D_PARAM(roughTex, roughSamp),
                float2 uvMicro,
                float2 uvMacro,
                float macroMix,
                float normalBoost,
                out float3 outAlbedo,
                out float3 outNormalTS,
                out float outRoughness,
                out float outHeight)
            {
                float3 a1 = SAMPLE_TEXTURE2D(albedoTex, albedoSamp, uvMicro).rgb;
                float3 a2 = SAMPLE_TEXTURE2D(albedoTex, albedoSamp, uvMacro).rgb;
                outAlbedo = lerp(a1, a2, macroMix * 0.52);

                float scale = _BumpScale * normalBoost;
                float3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, normalSamp, uvMicro), scale);
                float3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, normalSamp, uvMacro), scale * 0.70);
                // Rotacion inversa aproximada de la normal macro para mantener coherencia de luz
                const float cR = 0.7986355;
                const float sR = 0.6018150;
                float2 n2Rot = float2(n2.x * cR + n2.y * sR, -n2.x * sR + n2.y * cR);
                outNormalTS = normalize(float3(n1.xy + n2Rot * (macroMix * 0.55), n1.z));

                float r1 = SAMPLE_TEXTURE2D(roughTex, roughSamp, uvMicro).r;
                float r2 = SAMPLE_TEXTURE2D(roughTex, roughSamp, uvMacro).r;
                outRoughness = lerp(r1, r2, macroMix * 0.45);

                float lum = dot(outAlbedo, float3(0.30, 0.59, 0.11));
                outHeight = saturate((lum - 0.12) * 2.2 * 0.65 + (1.0 - outRoughness) * 0.35);
            }

            float3 TerrainTangentToWorld(float3 nTS, float3 geoN)
            {
                float3 upN = normalize(geoN);
                float3 approxRight = abs(upN.x) < 0.99 ? float3(1.0, 0.0, 0.0) : float3(0.0, 0.0, 1.0);
                float3 B = normalize(cross(upN, approxRight));
                float3 T = normalize(cross(B, upN));
                return normalize(T * nTS.x + B * nTS.y + upN * nTS.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 wp = IN.positionWS.xz;
                float3 geoN = normalize(IN.normalWS);
                float dist = length(wp);

                float3 horizonFogCol = dot(unity_FogColor.rgb, 1.0) > 0.02 ? unity_FogColor.rgb : _OuterFogColor.rgb;
                if (dist > _OuterFogEnd + 4.0)
                    return half4(horizonFogCol, 1.0);

                // Rotated macro UVs (~37 deg) + offset to eliminate any grid repetition
                float2 uvMicro = wp * _MicroTileScale;
                float2 wpRot = float2(wp.x * 0.7986355 - wp.y * 0.6018150, wp.x * 0.6018150 + wp.y * 0.7986355);
                float2 uvMacro = wpRot * _MacroTileScale + float2(11.3, 5.7);

                float macroNoise = fbm3(wp * 0.075);
                float fineNoise = fbm3(wp * 0.31);
                float macroHumid = fbm3(wp * 0.036 + float2(14.2, -7.8));
                float macroWarm = fbm3(wp * 0.048 + float2(-9.1, 12.6));
                float macroMix = smoothstep(0.24, 0.76, fbm3(wp * 0.052 + float2(3.4, 8.9))) * 0.16 + 0.12;
                float lifeFactor = saturate(_TerraformProgress * 0.72 + _ActiveNodeRatio * 0.45);

                // Mascaras zonales organicas ANTES del sampleo PBR para omitir texturas y Voronoi en pixeles fuera de cada capa
                float organicJitter = (macroNoise - 0.5) * 5.8 + (fineNoise - 0.5) * 2.2;
                float dMod = dist + organicJitter;

                float ashZone = smoothstep(_LethalRadius - 3.8, _LethalRadius + 6.5, dMod);
                float slopeMask = smoothstep(0.10, 0.32, 1.0 - saturate(geoN.y));
                float highRidgeMask = smoothstep(0.68, 1.15, IN.positionWS.y - 0.70);

                float acidRadialWarp = (fbm3(wp * 0.055 + float2(2.1, 6.4)) - 0.5) * 11.5 + (fineNoise - 0.5) * 3.8;
                float dAcid = dist + acidRadialWarp;
                float acidWarpN = fbm3(wp * 0.15 + float2(fbm3(wp * 0.28 + _Time.y * 0.03), fbm3(wp * 0.28 - _Time.y * 0.025)) * 0.45);
                float acidBand = smoothstep(_Zone2Radius - 3.0, _Zone2Radius + 3.8, dAcid) * (1.0 - smoothstep(_LethalRadius - 1.5, _LethalRadius + 7.5, dAcid) * 0.94);
                float acidPatch = smoothstep(0.28, 0.60, acidWarpN * 0.70 + fineNoise * 0.30) * acidBand;

                float mossThresholdLo = lerp(0.58, 0.22, lifeFactor);
                float mossThresholdHi = lerp(0.82, 0.50, lifeFactor);
                float hollowMask = saturate(1.0 - smoothstep(0.12, 0.78, IN.positionWS.y - 0.70));
                float outerMossMask = saturate(1.0 - ashZone * 0.28) * (1.0 - slopeMask * 0.76);
                float mossScore = (macroNoise * 0.58 + fineNoise * 0.24 + hollowMask * 0.22) * (1.0 - slopeMask * 0.68);
                float mossWeightTarget = smoothstep(mossThresholdLo, mossThresholdHi, mossScore) * outerMossMask * (1.0 - acidPatch * 0.90);
                float ashWeightTarget = saturate(ashZone * (0.72 + slopeMask * 0.28) + slopeMask * 0.48 + highRidgeMask * 0.30 * (1.0 - mossWeightTarget));
                float acidWeightTarget = acidPatch * (1.0 - ashZone * 0.85);
                float soilWeightTarget = max(0.08, 1.0 - mossWeightTarget * 0.82 - acidWeightTarget * 0.86 - ashWeightTarget * 0.88);

                float3 soilAlb, soilN;
                float soilRgh, soilH;
                SamplePbrLayer(TEXTURE2D_ARGS(_SoilAlbedo, sampler_SoilAlbedo), TEXTURE2D_ARGS(_SoilNormal, sampler_SoilNormal), TEXTURE2D_ARGS(_SoilRoughness, sampler_SoilRoughness),
                    uvMicro, uvMacro, macroMix, 1.00, soilAlb, soilN, soilRgh, soilH);

                // Variacion macro de humedad/albedo en Soil
                float3 soilTint = lerp(float3(1.38, 1.32, 1.24), float3(1.74, 1.60, 1.44), saturate(lifeFactor * 0.55 + macroWarm * 0.45));
                soilTint *= lerp(float3(0.76, 0.84, 0.82), float3(1.08, 1.02, 0.95), macroHumid);
                soilAlb *= soilTint;
                soilRgh = saturate(soilRgh - (1.0 - macroHumid) * 0.14);

                float3 mossAlb = float3(0.0, 0.0, 0.0);
                float3 mossN = float3(0.0, 0.0, 1.0);
                float mossRgh = 0.75;
                float mossH = 0.0;
                if (mossWeightTarget > 0.005)
                {
                    SamplePbrLayer(TEXTURE2D_ARGS(_MossAlbedo, sampler_MossAlbedo), TEXTURE2D_ARGS(_MossNormal, sampler_MossNormal), TEXTURE2D_ARGS(_MossRoughness, sampler_MossRoughness),
                        uvMicro * 1.15, uvMacro * 1.10, macroMix, 1.22, mossAlb, mossN, mossRgh, mossH);
                    mossAlb = pow(max(mossAlb, 1e-4), 1.12);
                    float3 mossTint = lerp(float3(0.96, 1.20, 0.88), float3(1.18, 1.42, 1.02), saturate(lifeFactor * 0.75 + macroHumid * 0.25));
                    mossTint *= lerp(float3(0.84, 0.94, 0.92), float3(1.12, 1.04, 0.82), macroWarm);
                    mossAlb *= mossTint;
                    mossRgh = saturate(mossRgh - (1.0 - macroHumid) * 0.10);
                }

                float3 acidAlb = float3(0.0, 0.0, 0.0);
                float3 acidN = float3(0.0, 0.0, 1.0);
                float acidRgh = 0.5;
                float acidH = 0.0;
                float acidPoolMask = 0.0;
                float deepCrack = 0.0;
                if (acidWeightTarget > 0.005)
                {
                    SamplePbrLayer(TEXTURE2D_ARGS(_AcidAlbedo, sampler_AcidAlbedo), TEXTURE2D_ARGS(_AcidNormal, sampler_AcidNormal), TEXTURE2D_ARGS(_AcidRoughness, sampler_AcidRoughness),
                        uvMicro * 1.05, uvMacro * 0.96, macroMix, 1.85, acidAlb, acidN, acidRgh, acidH);

                    // Calibracion PBR de Suelo Acido (grietas organicas Voronoi, costra mineral, charcos humedos contenidos, cero pastel)
                    float2 acidWarp = float2(fbm3(wp * 0.24 + float2(2.3, 7.1)), fbm3(wp * 0.24 + float2(8.7, 1.9))) - 0.5;
                    float2 acidWarpJagged = float2(fbm3(wp * 1.45 + float2(5.1, 3.2)), fbm3(wp * 1.45 + float2(1.4, 9.6))) - 0.5;
                    float2 acidWarpMicro = float2(vnoise(wp * 3.4 + float2(9.2, 1.7)), vnoise(wp * 3.4 + float2(3.8, 7.5))) - 0.5;
                    float4 vorLarge = voronoiCrack(wp * 0.46 + acidWarp * 1.45 + acidWarpJagged * 0.44 + acidWarpMicro * 0.14);
                    float4 vorFine  = voronoiCrack(wp * 1.28 - acidWarp * 0.85 + acidWarpJagged * 0.36 + acidWarpMicro * 0.16);
                    float crackBreakup = smoothstep(0.18, 0.72, fineNoise * 0.60 + macroNoise * 0.40);
                    float crackLarge = (1.0 - smoothstep(0.012, 0.095, vorLarge.x)) * lerp(0.55, 1.0, crackBreakup);
                    float crackFine  = 1.0 - smoothstep(0.010, 0.080, vorFine.x);
                    float crackMask  = saturate(crackLarge * 0.90 + crackFine * 0.52);
                    deepCrack  = 1.0 - smoothstep(0.004, 0.042, min(vorLarge.x, vorFine.x * 1.20));
                    float crustRim   = smoothstep(0.06, 0.14, vorLarge.x) * (1.0 - smoothstep(0.14, 0.25, vorLarge.x));
                    float crustPlate = saturate(1.0 - crackMask);
                    acidPoolMask = smoothstep(0.60, 0.82, macroHumid * 0.55 + fineNoise * 0.45) * (1.0 - crackMask * 0.55);

                    float mineralGrit = vnoise(wp * 4.8) * 0.62 + vnoise(wp * 9.5 + float2(3.1, 6.4)) * 0.38;
                    float gritDx = vnoise((wp + float2(0.06, 0.0)) * 4.8) - vnoise((wp - float2(0.06, 0.0)) * 4.8);
                    float gritDz = vnoise((wp + float2(0.0, 0.06)) * 4.8) - vnoise((wp - float2(0.0, 0.06)) * 4.8);

                    acidAlb = pow(max(acidAlb, 1e-4), 1.12) * lerp(float3(1.12, 1.20, 0.78), float3(1.34, 1.36, 0.90), vorLarge.y * 0.55 + fineNoise * 0.45);
                    acidAlb *= lerp(0.84, 1.16, mineralGrit);
                    acidAlb = lerp(acidAlb, _AcidCrustColor.rgb * 1.15, crustRim * 0.68);
                    acidAlb = lerp(acidAlb, _AcidMudColor.rgb * 0.54, acidPoolMask * 0.48);
                    acidAlb = lerp(acidAlb, float3(0.022, 0.032, 0.012), crackMask * 0.94);

                    float edgeSlopeL = smoothstep(0.005, 0.11, vorLarge.x) * (1.0 - smoothstep(0.11, 0.19, vorLarge.x));
                    float edgeSlopeF = smoothstep(0.005, 0.09, vorFine.x) * (1.0 - smoothstep(0.09, 0.16, vorFine.x));
                    float2 crackNormalOffset = vorLarge.zw * (edgeSlopeL * 1.15) + vorFine.zw * (edgeSlopeF * 0.72) - float2(gritDx, gritDz) * 0.65;
                    acidN = normalize(float3(acidN.xy + crackNormalOffset, acidN.z));
                    acidN = normalize(lerp(acidN, float3(0.0, 0.0, 1.0), acidPoolMask * 0.45));

                    acidRgh = lerp(0.76, 0.14, max(crackMask * 0.92, acidPoolMask * 0.88));
                    acidH = saturate(acidH * 0.45 + crustPlate * 0.55 - crackMask * 0.45);
                }

                float3 ashAlb = float3(0.0, 0.0, 0.0);
                float3 ashN = float3(0.0, 0.0, 1.0);
                float ashRgh = 0.7;
                float ashH = 0.0;
                if (ashWeightTarget > 0.005)
                {
                    SamplePbrLayer(TEXTURE2D_ARGS(_AshAlbedo, sampler_AshAlbedo), TEXTURE2D_ARGS(_AshNormal, sampler_AshNormal), TEXTURE2D_ARGS(_AshRoughness, sampler_AshRoughness),
                        uvMicro * 0.88, uvMacro * 0.85, macroMix, 1.08, ashAlb, ashN, ashRgh, ashH);
                    // Levantar respuesta lineal de AshRock para que taludes exteriores muestren relieve rocoso sin hundirse a negro
                    ashAlb = pow(max(ashAlb, 1e-4), 0.62) * lerp(float3(1.48, 1.46, 1.42), float3(1.72, 1.66, 1.56), macroWarm);
                }

                // Height-Based Splat Blending real (bordes quebrados y organicos por altura derivada de textura + FBM)
                float hDetail = (fineNoise - 0.5) * 0.22;
                float hSoil = soilWeightTarget + saturate(soilH + hDetail) * 0.58;
                float hMoss = mossWeightTarget > 0.005 ? (mossWeightTarget + saturate(mossH + hDetail) * 0.62) : -1.0;
                float hAcid = acidWeightTarget > 0.005 ? (acidWeightTarget + saturate(acidH + hDetail * 0.65) * 0.66) : -1.0;
                float hAsh  = ashWeightTarget  > 0.005 ? (ashWeightTarget  + saturate(ashH + hDetail) * 0.68) : -1.0;

                float maxH = max(max(hSoil, hMoss), max(hAcid, hAsh));
                float blendDepth = max(0.04, _HeightBlendDepth);
                float wSoil = pow(max(0.0, hSoil - (maxH - blendDepth)), 1.35);
                float wMoss = hMoss > 0.0 ? pow(max(0.0, hMoss - (maxH - blendDepth)), 1.35) : 0.0;
                float wAcid = hAcid > 0.0 ? pow(max(0.0, hAcid - (maxH - blendDepth)), 1.35) : 0.0;
                float wAsh  = hAsh  > 0.0 ? pow(max(0.0, hAsh  - (maxH - blendDepth)), 1.35) : 0.0;
                float invWSum = 1.0 / max(1e-4, wSoil + wMoss + wAcid + wAsh);
                wSoil *= invWSum; wMoss *= invWSum; wAcid *= invWSum; wAsh *= invWSum;

                float3 surfaceAlbedo = soilAlb * wSoil + mossAlb * wMoss + acidAlb * wAcid + ashAlb * wAsh;
                float3 nTS = normalize(soilN * wSoil + mossN * wMoss + acidN * wAcid + ashN * wAsh);
                float roughness = saturate(soilRgh * wSoil + mossRgh * wMoss + acidRgh * wAcid + ashRgh * wAsh);

                // Charcos especulares sutiles solo en hondonadas de tierra (sin aplanar normales de musgo)
                float puddleMask = smoothstep(0.76, 0.88, macroNoise * 0.7 + fineNoise * 0.3) * (1.0 - ashZone) * (1.0 - acidPatch) * hollowMask * (1.0 - wMoss * 0.85);
                surfaceAlbedo = lerp(surfaceAlbedo, surfaceAlbedo * float3(0.72, 0.85, 0.80), puddleMask * 0.36);
                roughness = lerp(roughness, 0.24, puddleMask * 0.62);
                nTS = normalize(lerp(nTS, float3(0.0, 0.0, 1.0), puddleMask * 0.28));

                // Humedad sutil y brillo tenue en el suelo inmediato bajo filamentos micorrizicos activos
                float veinUnderGlow = 0.0;
                if (_PrimordiaActiveVeinCount > 0 && dist < 46.0)
                {
                    float2 veinWp = wp + (float2(fineNoise, macroNoise) - 0.5) * 0.32;
                    int segCount = min(_PrimordiaActiveVeinCount, 24);
                    for (int vi = 0; vi < segCount; vi++)
                    {
                        float4 seg = _PrimordiaActiveVeinSegs[vi];
                        float d2 = DistPointToSegSq(veinWp, seg.xy, seg.zw);
                        float g = exp(-d2 * 1.45) * _PrimordiaActiveVeinPowers[vi];
                        veinUnderGlow = max(veinUnderGlow, g);
                    }
                }
                surfaceAlbedo = lerp(surfaceAlbedo, surfaceAlbedo * float3(0.80, 0.90, 0.85), veinUnderGlow * 0.28);
                roughness = lerp(roughness, 0.18, veinUnderGlow * 0.62);

                float3 N = TerrainTangentToWorld(nTS, geoN);
                float3 viewVec = _WorldSpaceCameraPos - IN.positionWS;
                float3 V = normalize(viewVec);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float ndotl = saturate(dot(N, L));
                float atten = lerp(0.28, 1.0, mainLight.shadowAttenuation) * mainLight.distanceAttenuation;

                // URP SSAO real + AO de cavidad de textura sin ennegrecer suelo
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(IN.positionCS));
                float texCavityAO = lerp(0.84, 1.0, saturate(soilH * wSoil + mossH * wMoss + acidH * wAcid + ashH * wAsh));
                float indirectAO = lerp(0.55, 1.0, aoFactor.indirectAmbientOcclusion) * texCavityAO;
                float directAO = lerp(0.75, 1.0, aoFactor.directAmbientOcclusion);

                // Luz ambiental hemisferica legible (bosque humedo oliva-azulado, nunca #000000)
                float hemi = N.y * 0.5 + 0.5;
                float3 trilightAmb = lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, hemi);
                float3 ambient = max(trilightAmb * 1.28, float3(0.085, 0.115, 0.105)) * indirectAO;

                float3 lit = surfaceAlbedo * (ambient + mainLight.color * (ndotl * atten * directAO));

                // Conversion acotada Roughness -> Smoothness (0.18..0.82) para humedad natural en suelo y charcos acidos
                float baseSmooth = clamp(1.0 - roughness, 0.18, 0.78);
                float smoothness = clamp(baseSmooth + puddleMask * 0.16 + acidPoolMask * wAcid * 0.12 + veinUnderGlow * 0.14, 0.18, 0.82);
                float specPow = lerp(12.0, 82.0, smoothness);
                float specStrength = lerp(0.04, 0.30, smoothness);
                float spec = pow(max(0.0, dot(N, H)), specPow) * specStrength * atten * directAO;
                lit += mainLight.color * spec;

                // Venas micorrizicas tenues y brillo humedo bajo filamentos activos
                float crackPattern = abs(vnoise(wp * 0.24) - 0.5) * 2.0;
                float veinLine = smoothstep(0.075, 0.015, crackPattern) * (1.0 - ashZone) * (1.0 - acidBand * 0.85);
                float pulse = 0.5 + 0.5 * sin(_Time.y * 2.1 + dist * 0.28);
                float3 veinCol = lerp(_AmberCrackColor.rgb, _VeinGlowColor.rgb, 0.45 + 0.35 * pulse);
                lit += veinCol * (veinLine * (0.06 + lifeFactor * 0.36)) * indirectAO;
                if (veinUnderGlow > 0.001)
                {
                    lit += lerp(_AmberCrackColor.rgb, _VeinGlowColor.rgb, 0.55 + 0.30 * pulse)
                        * (veinUnderGlow * (0.06 + 0.09 * (1.0 - soilH))) * indirectAO;
                }

                // Hervor contenido estrictamente dentro de las grietas profundas del Suelo Acido (sin lavado pastel plano)
                if (wAcid > 0.005)
                {
                    float acidBubble = smoothstep(0.76, 0.94, vnoise(wp * 1.35 + float2(0.0, _Time.y * 0.32))) * wAcid;
                    lit += float3(0.16, 0.26, 0.04) * (deepCrack * 0.16 * wAcid + acidBubble * 0.10);
                }

                // Niebla de altura sutil en depresiones exteriores (Era III)
                float hfStrength = _PrimordiaHeightFogParams.w;
                if (hfStrength > 0.001)
                {
                    float hBelow = max(0.0, _PrimordiaHeightFogParams.x - IN.positionWS.y);
                    float distFade = smoothstep(26.0, 56.0, dist);
                    float heightFog = saturate(hBelow * _PrimordiaHeightFogParams.y + distFade * 0.10) * _PrimordiaHeightFogParams.z;
                    lit = lerp(lit, unity_FogColor.rgb, saturate(heightFog));
                }

                lit = min(lit, _MaxHdr);
                lit = MixFog(lit, IN.fogFactor);

                // Niebla de distancia progresiva sobre el terreno extendido (r ~ 58m..165m) hacia el turquesa-abisal del horizonte
                float outerDistT = smoothstep(_OuterFogStart, _OuterFogEnd, dist);
                float mistDrift = 0.88 + 0.24 * macroNoise;
                float outerFog = saturate(outerDistT * mistDrift);
                outerFog = max(outerFog, smoothstep(_OuterFogEnd - 10.0, _OuterFogEnd + 4.0, dist));
                lit = lerp(lit, horizonFogCol, outerFog);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DepthNormalsVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(Varyings IN) : SV_Target
            {
                float3 n = NormalizeNormalPerPixel(IN.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octN = PackNormalOctQuadEncode(n);
                    half3 packedN = PackFloat2To888(saturate(octN * 0.5 + 0.5));
                    return half4(packedN, 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
}
