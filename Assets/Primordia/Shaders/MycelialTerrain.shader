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
        _VeinGlowColor ("Subterranean Vein Glow", Color) = (0.12, 0.78, 1.00, 1)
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
        _ParallaxScale ("Parallax Depth", Range(0, 0.08)) = 0.040
        _ParallaxFadeStart ("Parallax Fade Start", Float) = 12.0
        _ParallaxFadeEnd ("Parallax Fade End", Float) = 28.0
        _CanopyGoboMin ("Canopy Gobo Min", Range(0.5, 1.0)) = 0.74
        _CanopyGoboMax ("Canopy Gobo Max", Range(1.0, 1.4)) = 1.16
        _PuddleSmoothness ("Puddle Smoothness", Range(0.85, 0.98)) = 0.94
        _HeightFogTint ("Height Fog Deep Tint", Color) = (0.07, 0.22, 0.27, 1)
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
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
            float4 _PrimordiaWorldCenter;     // xy = player XZ, z = 1.0 when Era III 7x7 chunks active, w = soft border (156m)
            float4 _PrimordiaRuinZones[6];    // xy = ruin world XZ, z = ruin radius, w = 1.0 active
            float4 _PrimordiaMotherNodes[7];  // xyz = world pos, w = 0 inactive / 1 dormant / 2 awake
            int _PrimordiaMotherNodeCount;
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
                float _ParallaxScale;
                float _ParallaxFadeStart;
                float _ParallaxFadeEnd;
                float _CanopyGoboMin;
                float _CanopyGoboMax;
                float _PuddleSmoothness;
                float4 _HeightFogTint;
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

            float2 DistAndTPointToSeg(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float lenSq = dot(ab, ab);
                if (lenSq < 1e-4) return float2(dot(p - a, p - a), 0.0);
                float t = saturate(dot(p - a, ab) / lenSq);
                float2 proj = a + ab * t;
                float2 d = p - proj;
                return float2(dot(d, d), t);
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

            void SamplePbrLayerFast(
                TEXTURE2D_PARAM(albedoTex, albedoSamp),
                TEXTURE2D_PARAM(normalTex, normalSamp),
                TEXTURE2D_PARAM(roughTex, roughSamp),
                float2 uv,
                float normalBoost,
                out float3 outAlbedo,
                out float3 outNormalTS,
                out float outRoughness,
                out float outHeight)
            {
                outAlbedo = SAMPLE_TEXTURE2D(albedoTex, albedoSamp, uv).rgb;
                outNormalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, normalSamp, uv), _BumpScale * normalBoost);
                outRoughness = SAMPLE_TEXTURE2D(roughTex, roughSamp, uv).r;
                float lum = dot(outAlbedo, float3(0.30, 0.59, 0.11));
                outHeight = saturate((lum - 0.12) * 2.2 * 0.65 + (1.0 - outRoughness) * 0.35);
            }

            void GetTerrainBasis(float3 geoN, out float3 T, out float3 B, out float3 upN)
            {
                upN = normalize(geoN);
                float3 approxRight = abs(upN.x) < 0.99 ? float3(1.0, 0.0, 0.0) : float3(0.0, 0.0, 1.0);
                // Match OpenGL NormalGL Y+ to world +Z so uv = wp.xz pops relief outward instead of inverting G
                B = normalize(cross(approxRight, upN));
                T = normalize(cross(upN, B));
            }

            float3 TerrainTangentToWorld(float3 nTS, float3 T, float3 B, float3 upN)
            {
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
                bool chunkWorld = _PrimordiaWorldCenter.z > 0.5;
                float playerDist = chunkWorld ? length(wp - _PrimordiaWorldCenter.xy) : dist;
                float boxDist = max(abs(wp.x), abs(wp.y));
                float softBorder = chunkWorld ? max(64.0, _PrimordiaWorldCenter.w) : _LethalRadius;

                float3 horizonFogCol = dot(unity_FogColor.rgb, 1.0) > 0.02 ? unity_FogColor.rgb : _OuterFogColor.rgb;
                if ((!chunkWorld && dist > _OuterFogEnd + 4.0) || (chunkWorld && playerDist > 225.0))
                    return half4(horizonFogCol, 1.0);

                // Rotated macro UVs (~37 deg) + offset to eliminate any grid repetition
                float2 uvMicro = wp * _MicroTileScale;
                float2 wpRot = float2(wp.x * 0.7986355 - wp.y * 0.6018150, wp.x * 0.6018150 + wp.y * 0.7986355);
                float2 uvMacro = wpRot * _MacroTileScale + float2(11.3, 5.7);

                float3 viewVec = _WorldSpaceCameraPos - IN.positionWS;
                float camDist = length(viewVec);
                float3 V = viewVec / max(1e-4, camDist);
                float3 basisT, basisB, basisN;
                GetTerrainBasis(geoN, basisT, basisB, basisN);

                // Parallax Offset ligero (2 pasos, atenuado por distancia para ahorrar GPU lejos)
                float parallaxFade = 1.0 - smoothstep(_ParallaxFadeStart, _ParallaxFadeEnd, camDist);
                if (parallaxFade > 0.01 && _ParallaxScale > 0.0001)
                {
                    float3 viewDirTS = float3(dot(V, basisT), dot(V, basisB), max(0.30, dot(V, basisN)));
                    float2 pDir = (viewDirTS.xy / viewDirTS.z) * (_ParallaxScale * parallaxFade);
                    float h1 = 1.0 - SAMPLE_TEXTURE2D_LOD(_SoilRoughness, sampler_SoilRoughness, uvMicro, 0).r;
                    float2 uvP = uvMicro - pDir * ((0.5 - h1) * 0.5);
                    float h2 = 1.0 - SAMPLE_TEXTURE2D_LOD(_SoilRoughness, sampler_SoilRoughness, uvP, 0).r;
                    float2 uvOff = -pDir * (0.5 - (h1 * 0.4 + h2 * 0.6));
                    uvMicro += uvOff;
                    uvMacro += uvOff * (_MacroTileScale / max(0.01, _MicroTileScale));
                }

                float localH = IN.positionWS.y - 0.70;
                float macroNoise = fbm3(wp * 0.075);
                float fineNoise = fbm3(wp * 0.31);
                float macroHumid = fbm3(wp * 0.036 + float2(14.2, -7.8));
                float macroWarm = fbm3(wp * 0.048 + float2(-9.1, 12.6));
                float macroMix = smoothstep(0.24, 0.76, fbm3(wp * 0.052 + float2(3.4, 8.9))) * 0.16 + 0.12;
                float lifeFactor = saturate(_TerraformProgress * 0.72 + _ActiveNodeRatio * 0.45);

                // Mascaras zonales organicas ANTES del sampleo PBR para omitir texturas y Voronoi en pixeles fuera de cada capa
                float organicJitter = (macroNoise - 0.5) * 5.8 + (fineNoise - 0.5) * 2.2;
                float dMod = (chunkWorld ? boxDist : dist) + organicJitter;

                float ashZone = chunkWorld
                    ? smoothstep(softBorder + 24.0, softBorder + 92.0, dMod) * 0.35
                    : smoothstep(_LethalRadius - 3.8, _LethalRadius + 6.5, dMod);
                float slopeMask = smoothstep(0.013, 0.050, 1.0 - saturate(geoN.y));
                float highRidgeMask = smoothstep(0.92, 1.48, localH);

                float acidPatch = 0.0;
                float naturalMudMask = 0.0;
                float sanctuaryMossBoost = 0.0;
                if (chunkWorld)
                {
                    float ruinInfluence = 0.0;
                    [unroll]
                    for (int rz = 0; rz < 6; rz++)
                    {
                        float4 rZone = _PrimordiaRuinZones[rz];
                        if (rZone.w > 0.5)
                        {
                            float2 rel = wp - rZone.xy;
                            float maxR = rZone.z * 1.45;
                            if (dot(rel, rel) < maxR * maxR)
                            {
                                float2 warpA = float2(fbm3(wp * 0.11 + float2(3.7, 9.2)), fbm3(wp * 0.11 + float2(-6.4, 2.8))) - 0.5;
                                float2 warpB = float2(fbm3(wp * 0.27 + float2(11.1, -4.3)), fbm3(wp * 0.27 + float2(-2.9, 8.6))) - 0.5;
                                float2 warpedRel = rel + warpA * 7.8 + warpB * 2.8;
                                float angN = fbm3(float2(atan2(rel.y, rel.x) * 1.65 + rz * 2.13, length(rel) * 0.085));
                                float rd = length(warpedRel) + (angN - 0.5) * 5.4 + (fineNoise - 0.5) * 2.4;
                                float rm = 1.0 - smoothstep(rZone.z * 0.22, rZone.z * 1.15, rd);
                                float breakup = smoothstep(0.16, 0.78, fbm3(wp * 0.16 + float2(rz * 3.1, -rz * 2.7)) * 0.72 + fineNoise * 0.36);
                                ruinInfluence = max(ruinInfluence, rm * lerp(0.32, 1.0, breakup));
                            }
                        }
                    }

                    // Natural damp mud in low hollows & winding forest paths (fast vnoise saves ALU)
                    float hollowMaskEarly = saturate(1.0 - smoothstep(-0.68, 0.22, localH));
                    float mudStream = vnoise(wp * 0.044 + float2(-4.2, 7.6)) * 0.65 + vnoise(wp * 0.095 + float2(1.3, -3.1)) * 0.35;
                    float mudDetail = vnoise(wp * 0.14 + float2(2.7, -5.3));
                    naturalMudMask = smoothstep(0.46, 0.72, mudStream * 0.58 + hollowMaskEarly * 0.42 + (mudDetail - 0.5) * 0.26) * 0.88;

                    // Extra living moss ring hugging Mother Node sanctuaries
                    if (_PrimordiaMotherNodeCount > 0)
                    {
                        [unroll]
                        for (int mn = 0; mn < 7; mn++)
                        {
                            float4 mnd = _PrimordiaMotherNodes[mn];
                            if (mnd.w > 0.5)
                            {
                                float2 md = wp - mnd.xz;
                                float d2 = dot(md, md);
                                if (d2 < 289.0) // 17m
                                    sanctuaryMossBoost = max(sanctuaryMossBoost, (1.0 - smoothstep(4.5, 16.5, sqrt(d2))) * (mnd.w > 1.5 ? 0.52 : 0.34));
                            }
                        }
                    }

                    acidPatch = saturate(ruinInfluence * 0.94);
                }
                else
                {
                    float acidRadialWarp = (fbm3(wp * 0.055 + float2(2.1, 6.4)) - 0.5) * 11.5 + (fineNoise - 0.5) * 3.8;
                    float dAcid = dist + acidRadialWarp;
                    float acidWarpN = fbm3(wp * 0.15 + float2(fbm3(wp * 0.28 + _Time.y * 0.03), fbm3(wp * 0.28 - _Time.y * 0.025)) * 0.45);
                    float acidBand = smoothstep(_Zone2Radius - 3.0, _Zone2Radius + 3.8, dAcid) * (1.0 - smoothstep(_LethalRadius - 1.5, _LethalRadius + 7.5, dAcid) * 0.94);
                    acidPatch = smoothstep(0.28, 0.60, acidWarpN * 0.70 + fineNoise * 0.30) * acidBand;
                }

                // Restringir dark rock (_Ash*) ESTRICTAMENTE a pendientes reales y crestas elevadas (0 manchas grises en piso llano)
                float rockBreakup = smoothstep(0.32, 0.76, vnoise(wp * 0.068 + float2(8.1, -11.4)) * 0.65 + vnoise(wp * 0.14 - float2(3.4, 5.2)) * 0.35);
                float sanctuaryClear = 1.0 - saturate(sanctuaryMossBoost * 2.2);
                float reliefRockMask = saturate((slopeMask * 0.88 + highRidgeMask * 0.62 * sanctuaryClear) * lerp(0.55, 1.0, rockBreakup));

                float mossThresholdLo = lerp(0.46, 0.20, lifeFactor);
                float mossThresholdHi = lerp(0.72, 0.46, lifeFactor);
                float hollowMask = saturate(1.0 - smoothstep(-0.66, 0.30, localH));
                float outerMossMask = saturate(1.0 - ashZone * 0.28) * (1.0 - slopeMask * 0.72);
                float mossScore = (macroNoise * 0.58 + fineNoise * 0.24 + hollowMask * 0.18 + sanctuaryMossBoost) * (1.0 - slopeMask * 0.58);
                float mossWeightTarget = smoothstep(mossThresholdLo, mossThresholdHi, mossScore) * outerMossMask * (1.0 - acidPatch * 0.85) * (1.0 - reliefRockMask * 0.58);
                float ashWeightTarget = saturate(ashZone * (0.72 + slopeMask * 0.28) + reliefRockMask * sanctuaryClear);
                float mudWeightTarget = saturate(max(acidPatch, naturalMudMask) * (1.0 - ashZone * 0.78) * (1.0 - highRidgeMask * 0.65));
                float soilWeightTarget = max(0.10, 1.0 - mossWeightTarget * 0.74 - mudWeightTarget * 0.80 - ashWeightTarget * 0.82);

                float3 soilAlb, soilN;
                float soilRgh, soilH;
                SamplePbrLayer(TEXTURE2D_ARGS(_SoilAlbedo, sampler_SoilAlbedo), TEXTURE2D_ARGS(_SoilNormal, sampler_SoilNormal), TEXTURE2D_ARGS(_SoilRoughness, sampler_SoilRoughness),
                    uvMicro, uvMacro, macroMix, 1.12, soilAlb, soilN, soilRgh, soilH);
                soilH = saturate(soilH + length(soilN.xy) * 0.28);

                // Warm earthy forest humus readable in nocturnal lighting without washing out pine needles
                float3 soilTint = lerp(float3(2.25, 2.08, 1.88), float3(2.72, 2.48, 2.15), saturate(lifeFactor * 0.55 + macroWarm * 0.45));
                soilTint *= lerp(float3(0.80, 0.88, 0.86), float3(1.10, 1.04, 0.96), macroHumid);
                soilAlb *= soilTint;
                soilRgh = saturate(soilRgh - (1.0 - macroHumid) * 0.16);

                float3 mossAlb = float3(0.0, 0.0, 0.0);
                float3 mossN = float3(0.0, 0.0, 1.0);
                float mossRgh = 0.75;
                float mossH = 0.0;
                if (mossWeightTarget > 0.045)
                {
                    SamplePbrLayerFast(TEXTURE2D_ARGS(_MossAlbedo, sampler_MossAlbedo), TEXTURE2D_ARGS(_MossNormal, sampler_MossNormal), TEXTURE2D_ARGS(_MossRoughness, sampler_MossRoughness),
                        uvMicro * 1.12, 1.32, mossAlb, mossN, mossRgh, mossH);
                    mossAlb = pow(max(mossAlb, 1e-4), 0.94);
                    float3 mossTint = lerp(float3(1.52, 1.92, 1.34), float3(1.88, 2.34, 1.58), saturate(lifeFactor * 0.70 + macroHumid * 0.30));
                    mossTint *= lerp(float3(0.86, 0.96, 0.94), float3(1.14, 1.06, 0.86), macroWarm);
                    mossAlb *= mossTint;
                    mossRgh = saturate(mossRgh - (1.0 - macroHumid) * 0.14);
                    mossH = saturate(mossH + length(mossN.xy) * 0.30);
                }

                float3 acidAlb = float3(0.0, 0.0, 0.0);
                float3 acidN = float3(0.0, 0.0, 1.0);
                float acidRgh = 0.5;
                float acidH = 0.0;
                float acidPoolMask = 0.0;
                float deepCrack = 0.0;
                if (mudWeightTarget > 0.045)
                {
                    SamplePbrLayerFast(TEXTURE2D_ARGS(_AcidAlbedo, sampler_AcidAlbedo), TEXTURE2D_ARGS(_AcidNormal, sampler_AcidNormal), TEXTURE2D_ARGS(_AcidRoughness, sampler_AcidRoughness),
                        uvMicro * 1.04, 1.48, acidAlb, acidN, acidRgh, acidH);

                    float ruinToxic01 = saturate(acidPatch);
                    acidPoolMask = smoothstep(0.46, 0.78, macroHumid * 0.52 + hollowMask * 0.32 + fineNoise * 0.28);

                    // Rich damp dark forest mud baseline
                    float3 dampMudAlb = pow(max(acidAlb, 1e-4), 1.02) * lerp(float3(0.95, 0.88, 0.76), float3(1.24, 1.12, 0.92), fineNoise);
                    float dampMudRgh = clamp(acidRgh * 0.62 - acidPoolMask * 0.24, 0.10, 0.38);

                    if (ruinToxic01 > 0.01)
                    {
                        float2 acidWarp = float2(fbm3(wp * 0.24 + float2(2.3, 7.1)), fbm3(wp * 0.24 + float2(8.7, 1.9))) - 0.5;
                        float2 acidWarpJagged = float2(fbm3(wp * 1.45 + float2(5.1, 3.2)), fbm3(wp * 1.45 + float2(1.4, 9.6))) - 0.5;
                        float4 vorLarge = voronoiCrack(wp * 0.46 + acidWarp * 1.45 + acidWarpJagged * 0.42);
                        float4 vorFine  = voronoiCrack(wp * 1.28 - acidWarp * 0.85 + acidWarpJagged * 0.34);
                        float crackBreakup = smoothstep(0.18, 0.72, fineNoise * 0.60 + macroNoise * 0.40);
                        float crackLarge = (1.0 - smoothstep(0.012, 0.095, vorLarge.x)) * lerp(0.55, 1.0, crackBreakup);
                        float crackFine  = 1.0 - smoothstep(0.010, 0.080, vorFine.x);
                        float crackMask  = saturate(crackLarge * 0.90 + crackFine * 0.52);
                        deepCrack  = (1.0 - smoothstep(0.004, 0.042, min(vorLarge.x, vorFine.x * 1.20))) * ruinToxic01;
                        float crustRim   = smoothstep(0.06, 0.14, vorLarge.x) * (1.0 - smoothstep(0.14, 0.25, vorLarge.x));
                        float mineralGrit = vnoise(wp * 4.8) * 0.62 + vnoise(wp * 9.5 + float2(3.1, 6.4)) * 0.38;

                        float3 toxicAlb = pow(max(acidAlb, 1e-4), 1.08) * lerp(float3(1.58, 1.68, 1.08), float3(1.88, 1.90, 1.24), vorLarge.y * 0.55 + fineNoise * 0.45);
                        toxicAlb *= lerp(0.86, 1.18, mineralGrit);
                        toxicAlb = lerp(toxicAlb, _AcidCrustColor.rgb * 1.15, crustRim * 0.68);
                        toxicAlb = lerp(toxicAlb, _AcidMudColor.rgb * 0.54, acidPoolMask * 0.48);
                        toxicAlb = lerp(toxicAlb, float3(0.022, 0.032, 0.012), crackMask * 0.94);

                        float edgeSlopeL = smoothstep(0.005, 0.11, vorLarge.x) * (1.0 - smoothstep(0.11, 0.19, vorLarge.x));
                        float edgeSlopeF = smoothstep(0.005, 0.09, vorFine.x) * (1.0 - smoothstep(0.09, 0.16, vorFine.x));
                        float2 crackNormalOffset = vorLarge.zw * (edgeSlopeL * 1.10) + vorFine.zw * (edgeSlopeF * 0.68);
                        acidN = normalize(float3(acidN.xy + crackNormalOffset * ruinToxic01, acidN.z));
                        acidAlb = lerp(dampMudAlb, toxicAlb, ruinToxic01);
                        acidRgh = lerp(dampMudRgh, lerp(0.70, 0.12, max(crackMask * 0.92, acidPoolMask * 0.88)), ruinToxic01);
                        acidH = saturate(acidH * 0.45 + (1.0 - crackMask * ruinToxic01) * 0.55 - crackMask * 0.40 * ruinToxic01);
                    }
                    else
                    {
                        acidAlb = dampMudAlb;
                        acidRgh = dampMudRgh;
                        acidH = saturate(acidH * 0.55 + length(acidN.xy) * 0.28 + (1.0 - acidPoolMask) * 0.24);
                    }
                    acidN = normalize(lerp(acidN, float3(0.0, 0.0, 1.0), acidPoolMask * 0.50));
                }

                float3 ashAlb = float3(0.0, 0.0, 0.0);
                float3 ashN = float3(0.0, 0.0, 1.0);
                float ashRgh = 0.7;
                float ashH = 0.0;
                if (ashWeightTarget > 0.045)
                {
                    SamplePbrLayerFast(TEXTURE2D_ARGS(_AshAlbedo, sampler_AshAlbedo), TEXTURE2D_ARGS(_AshNormal, sampler_AshNormal), TEXTURE2D_ARGS(_AshRoughness, sampler_AshRoughness),
                        uvMicro * 0.90, 1.24, ashAlb, ashN, ashRgh, ashH);
                    // Lift linear rock albedo so stratified dark stone catches crisp cool moonlight bevels
                    ashAlb = pow(max(ashAlb, 1e-4), 0.58) * lerp(float3(1.58, 1.62, 1.66), float3(1.82, 1.80, 1.74), macroWarm);
                    ashRgh = clamp(ashRgh * 0.86, 0.26, 0.74);
                    ashH = saturate(ashH + length(ashN.xy) * 0.32);
                }

                // Sharp Height-Based Splat Blending (organic crisp transitions from height/normal/luminance)
                float hDetail = (fineNoise - 0.5) * 0.16;
                float hSoil = soilWeightTarget + saturate(soilH + hDetail) * 0.62;
                float hMoss = mossWeightTarget > 0.045 ? (mossWeightTarget + saturate(mossH + hDetail) * 0.66) : -1.0;
                float hAcid = mudWeightTarget  > 0.045 ? (mudWeightTarget  + saturate(acidH + hDetail * 0.65) * 0.68) : -1.0;
                float hAsh  = ashWeightTarget  > 0.045 ? (ashWeightTarget  + saturate(ashH + hDetail) * 0.70) : -1.0;

                float maxH = max(max(hSoil, hMoss), max(hAcid, hAsh));
                float blendDepth = max(0.04, _HeightBlendDepth);
                float wSoil = pow(max(0.0, hSoil - (maxH - blendDepth)), 1.75);
                float wMoss = hMoss > 0.0 ? pow(max(0.0, hMoss - (maxH - blendDepth)), 1.75) : 0.0;
                float wAcid = hAcid > 0.0 ? pow(max(0.0, hAcid - (maxH - blendDepth)), 1.75) : 0.0;
                float wAsh  = hAsh  > 0.0 ? pow(max(0.0, hAsh  - (maxH - blendDepth)), 1.75) : 0.0;
                float invWSum = 1.0 / max(1e-4, wSoil + wMoss + wAcid + wAsh);
                wSoil *= invWSum; wMoss *= invWSum; wAcid *= invWSum; wAsh *= invWSum;

                float3 surfaceAlbedo = soilAlb * wSoil + mossAlb * wMoss + acidAlb * wAcid + ashAlb * wAsh;
                float3 nTS = normalize(soilN * wSoil + mossN * wMoss + acidN * wAcid + ashN * wAsh);
                float roughness = saturate(soilRgh * wSoil + mossRgh * wMoss + acidRgh * wAcid + ashRgh * wAsh);

                // Charcos espejados oscuros estrictamente en hondonadas bajas + crestas mas secas y fibrosas
                float depressionFactor = saturate(1.0 - smoothstep(-0.84, -0.24, localH));
                float flatPoolMask = 1.0 - smoothstep(0.008, 0.032, 1.0 - saturate(geoN.y));
                float puddleNoise = macroNoise * 0.60 + macroHumid * 0.25 + fineNoise * 0.15;
                float puddleMask = smoothstep(0.40, 0.62, depressionFactor * 0.86 + (puddleNoise - 0.5) * 0.44)
                    * depressionFactor * flatPoolMask * (1.0 - ashZone) * (1.0 - wAsh * 0.92) * (1.0 - wMoss * 0.62) * (1.0 - acidPatch * 0.48);
                float ridgeDryMask = smoothstep(0.32, 1.15, localH);
                float wetness = saturate(max(wAcid * (0.55 + 0.35 * acidPoolMask) * (1.0 - ridgeDryMask * 0.65), puddleMask));

                // Agua profunda oscura reflectante en depresiones (sin aspecto lechoso)
                surfaceAlbedo = lerp(surfaceAlbedo, surfaceAlbedo * float3(0.18, 0.24, 0.28), puddleMask * 0.88);
                roughness = lerp(roughness, 0.14, wAcid * acidPoolMask * 0.48 * (1.0 - ridgeDryMask * 0.6));

                float3 N = TerrainTangentToWorld(nTS, basisT, basisB, basisN);
                // Aplanar superficie de agua hacia la horizontal real (con minimas ondas de brisa)
                float2 ripple = float2(
                    sin(wp.x * 2.4 + _Time.y * 0.95) * cos(wp.y * 1.9 - _Time.y * 0.65),
                    cos(wp.x * 1.8 - _Time.y * 0.72) * sin(wp.y * 2.6 + _Time.y * 0.88)) * 0.012;
                float3 waterN = normalize(float3(ripple.x, 1.0, ripple.y));
                N = normalize(lerp(N, waterN, puddleMask * 0.90));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                // Luz lunar filtrada por el dosel (Canopy Gobo procedural suave y lento)
                float2 goboDrift = float2(_Time.y * 0.075, _Time.y * 0.048);
                float goboN = vnoise((wp + goboDrift) * 0.042) * 0.66 + vnoise(wp * 0.095 - goboDrift * 1.45 + float2(7.3, -4.1)) * 0.34;
                float goboT = smoothstep(0.22, 0.80, goboN);
                float canopyGobo = lerp(_CanopyGoboMin, _CanopyGoboMax, goboT);
                canopyGobo = lerp(canopyGobo, 1.08, saturate(sanctuaryMossBoost * 1.2));

                float ndotl = saturate(dot(N, L));
                // URP ya aplica shadowStrength dentro de shadowAttenuation (evitar doble piso)
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // URP SSAO real + tex cavity AO without crushing nocturnal soil
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(IN.positionCS));
                float texCavityAO = lerp(0.84, 1.0, saturate(soilH * wSoil + mossH * wMoss + acidH * wAcid + ashH * wAsh));
                float indirectAO = lerp(0.50, 1.0, aoFactor.indirectAmbientOcclusion) * texCavityAO;
                float directAO = lerp(0.70, 1.0, aoFactor.directAmbientOcclusion);

                // Readable nocturnal hemisphere ambient (shadows remain visibly crisp without crushing to black)
                float hemi = N.y * 0.5 + 0.5;
                float3 trilightAmb = lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, hemi);
                float3 ambient = max(trilightAmb * 1.18, float3(0.10, 0.14, 0.16)) * indirectAO * lerp(0.92, 1.05, goboT);

                float3 lit = surfaceAlbedo * (ambient + mainLight.color * (ndotl * atten * directAO * canopyGobo));

                // Smoothness real: lomas altas secas/fibrosas, charcos en hondonadas espejados (0.92-0.96)
                float baseSmooth = clamp(1.0 - roughness, 0.18, 0.78) * lerp(1.0, 0.62, ridgeDryMask);
                float smoothness = lerp(clamp(baseSmooth + wetness * 0.10, 0.18, 0.84), _PuddleSmoothness, puddleMask);
                float specPow = lerp(18.0, 240.0, smoothness);
                float specStrength = lerp(0.04, 0.88, smoothness * smoothness);
                float spec = pow(max(0.0, dot(N, H)), specPow) * specStrength * atten * directAO * canopyGobo;
                lit += mainLight.color * spec;

                // Reflejo Fresnel nitido de cielo nocturno profundo sobre charcos oscuros
                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, lerp(4.0, 4.4, puddleMask));
                float3 R = reflect(-V, N);
                float skyElev = saturate(R.y * 0.85 + 0.15);
                float3 skyGrad = lerp(float3(0.05, 0.14, 0.20), float3(0.28, 0.54, 0.72), skyElev);
                float canopyBreak = lerp(0.75, 1.25, goboT);
                float shadowReflFade = lerp(0.42, 1.0, mainLight.shadowAttenuation);
                float3 skyRefl = skyGrad * canopyBreak * shadowReflFade * (fresnel * lerp(0.05, 0.96, smoothness) * (0.25 + 0.75 * max(wetness, puddleMask)) * indirectAO);
                lit += skyRefl;

                // Bioluminescent light bounce & crisp puddle reflection from the 7 Mother Nodes (0 PointLights)
                if (chunkWorld && _PrimordiaMotherNodeCount > 0)
                {
                    float pulseB = 0.90 + 0.10 * sin(_Time.y * 2.1);
                    [unroll]
                    for (int mni = 0; mni < 7; mni++)
                    {
                        float4 mn = _PrimordiaMotherNodes[mni];
                        if (mn.w < 0.5) continue;
                        float2 dXZ = wp - mn.xz;
                        float d2 = dot(dXZ, dXZ);
                        float maxMnDistSq = puddleMask > 0.05 ? 484.0 : 256.0; // 22m reflejo en charcos, 16m difuso
                        if (d2 < maxMnDistSq)
                        {
                            float3 lPos = mn.xyz + float3(0.0, 3.8, 0.0);
                            float3 toL = lPos - IN.positionWS;
                            float dL = max(0.5, length(toL));
                            float3 lDir = toL / dL;
                            float distMN = sqrt(d2);
                            float attMN = 1.0 - smoothstep(2.0, puddleMask > 0.05 ? 21.8 : 15.6, distMN);
                            attMN = attMN * attMN;
                            float wrapNdotL = saturate(dot(N, lDir) * 0.65 + 0.35);
                            float3 mnCol = mn.w >= 1.5
                                ? float3(0.24, 1.00, 0.72)
                                : float3(0.14, 0.95, 0.88);
                            float mnStrength = (mn.w >= 1.5 ? 1.55 : 1.10) * attMN * pulseB;
                            lit += surfaceAlbedo * mnCol * (wrapNdotL * mnStrength * 0.80 * (1.0 - puddleMask * 0.35));
                            float3 mnH = normalize(lDir + V);
                            float mnSpecPow = lerp(14.0, 180.0, smoothness);
                            float mnSpec = pow(max(0.0, dot(N, mnH)), mnSpecPow) * lerp(0.28 + 0.72 * wetness, 1.55, puddleMask);
                            lit += mnCol * (mnSpec * mnStrength * lerp(0.58, 1.35, puddleMask));
                        }
                    }
                }

                // Contained toxic crack simmer strictly inside ruin patches
                if (wAcid > 0.005 && deepCrack > 0.002)
                {
                    float acidBubble = smoothstep(0.76, 0.94, vnoise(wp * 1.35 + float2(0.0, _Time.y * 0.32))) * wAcid * saturate(acidPatch);
                    lit += float3(0.16, 0.26, 0.04) * (deepCrack * 0.18 * wAcid + acidBubble * 0.10);
                }

                // Niebla rasante dependiente de altura en hondonadas (<= 0.22 en area jugable, crestas limpias)
                float hfStrength = _PrimordiaHeightFogParams.w;
                if (hfStrength > 0.001)
                {
                    float hBelow = max(0.0, _PrimordiaHeightFogParams.x - IN.positionWS.y);
                    float heightFactor = smoothstep(0.0, 1.0, saturate(hBelow * _PrimordiaHeightFogParams.y));
                    float fogWisp = 0.84 + 0.16 * macroNoise;
                    float heightFog = min(0.22, heightFactor * _PrimordiaHeightFogParams.z * fogWisp);
                    float3 deepTealFog = lerp(_HeightFogTint.rgb, unity_FogColor.rgb, 0.36);
                    lit = lerp(lit, deepTealFog, heightFog);
                }

                lit = min(lit, _MaxHdr);
                lit = MixFog(lit, IN.fogFactor);

                // Niebla de distancia progresiva centrada en jugador (chunkWorld) y borde del mapa 7x7 (±170m..214m)
                float outerDistT = chunkWorld
                    ? smoothstep(lerp(68.0, 88.0, lifeFactor), lerp(158.0, 192.0, lifeFactor), playerDist)
                    : smoothstep(_OuterFogStart, _OuterFogEnd, dist);
                float mistDrift = 0.88 + 0.24 * macroNoise;
                float outerFog = saturate(outerDistT * mistDrift);
                if (chunkWorld)
                {
                    float borderMist = smoothstep(166.0, 212.0, boxDist) * 0.85;
                    outerFog = max(outerFog, borderMist);
                }
                else
                {
                    outerFog = max(outerFog, smoothstep(_OuterFogEnd - 10.0, _OuterFogEnd + 4.0, dist));
                }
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
