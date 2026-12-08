Shader "Primordia/MycelialTerrain"
{
    Properties
    {
        _BaseMap ("Soil & Asphalt Texture", 2D) = "white" {}
        _BumpMap ("Soil Normal Map", 2D) = "bump" {}
        _BarrenColor ("Barren Cracked Soil", Color) = (0.58, 0.44, 0.30, 1)
        _EarthColor ("Moist Organic Loam", Color) = (0.52, 0.40, 0.25, 1)
        _MossColor ("Living Mycelial Moss", Color) = (0.26, 0.58, 0.24, 1)
        _VeinGlowColor ("Subterranean Vein Glow", Color) = (0.18, 0.94, 0.66, 1)
        _AmberCrackColor ("Amber Cracked Veins", Color) = (0.96, 0.66, 0.20, 1)
        _AcidMudColor ("Sterile Acid Mud", Color) = (0.68, 0.74, 0.14, 1)
        _AcidCrustColor ("Sterile Acid Crust", Color) = (0.86, 0.88, 0.70, 1)
        _AshColor ("Outer Dry Ash Desert", Color) = (0.54, 0.47, 0.40, 1)
        _AshCrackColor ("Ash Embers & Fissures", Color) = (0.76, 0.30, 0.14, 1)
        _Zone1Radius ("Zone 1 Radius", Float) = 15.0
        _Zone2Radius ("Zone 2 Radius", Float) = 28.0
        _LethalRadius ("Lethal Outer Radius", Float) = 39.0
        _TileScale ("Terrain Tile Scale", Float) = 16.0
        _BumpScale ("Normal Relief", Range(0, 2.5)) = 1.15
        _TerraformProgress ("Terraforming Progress", Range(0, 1)) = 0.0
        _ActiveNodeRatio ("Mycorrhizal Network Ratio", Range(0, 1)) = 0.0
        _MaxHdr ("Max HDR Cap", Range(0.5, 2.5)) = 1.45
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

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
                float _BumpScale;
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

            float3 PerturbTerrainNormal(float3 N, float3 V, float2 uv)
            {
                float3 nMap = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv).xyz * 2.0 - 1.0;
                nMap.xy *= _BumpScale;
                nMap = normalize(nMap);

                float3 dp1 = ddx(V);
                float3 dp2 = ddy(V);
                float2 duv1 = ddx(uv);
                float2 duv2 = ddy(uv);
                float3 dp2perp = cross(dp2, N);
                float3 dp1perp = cross(N, dp1);
                float3 T = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 B = dp2perp * duv1.y + dp1perp * duv2.y;
                float invMax = rsqrt(max(dot(T, T), dot(B, B)) + 1e-6);
                float3x3 tbn = float3x3(T * invMax, B * invMax, N);
                return normalize(mul(nMap, tbn));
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
                float dist = length(wp);
                float2 worldUv = wp * (0.045 * _TileScale * 0.15);

                float4 soilTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, worldUv);
                float macroNoise = fbm3(wp * 0.085);
                float fineNoise = fbm3(wp * 0.34);

                float organicJitter = (macroNoise - 0.5) * 4.5 + (fineNoise - 0.5) * 1.6;
                float dMod = dist + organicJitter;

                float ashMask = smoothstep(_LethalRadius - 3.6, _LethalRadius + 5.0, dMod);
                float acidBand = smoothstep(_Zone2Radius - 1.5, _Zone2Radius + 2.2, dMod) * (1.0 - ashMask * 0.92);
                float lifeFactor = saturate(_TerraformProgress * 0.72 + _ActiveNodeRatio * 0.45);

                // Charcos residuales humedos especulares en grietas bajas (solo en zonas fertiles)
                float puddleMask = smoothstep(0.68, 0.78, macroNoise * 0.7 + fineNoise * 0.3) * (1.0 - ashMask) * (1.0 - acidBand * 0.85);

                // Expansión viva del musgo según progreso + densidad de la red micorrízica
                float mossSpread = smoothstep(lerp(0.68, 0.26, lifeFactor), lerp(0.86, 0.50, lifeFactor), macroNoise * 0.68 + fineNoise * 0.32);
                mossSpread *= (1.0 - ashMask * 0.94) * (1.0 - acidBand * 0.88);

                // Red de grietas/venas subterranas (se encienden en ambar-cian al terraformar)
                float crackPattern = abs(vnoise(wp * 0.24) - 0.5) * 2.0;
                float veinLine = smoothstep(0.085, 0.015, crackPattern) * (1.0 - ashMask * 0.85) * (1.0 - acidBand * 0.75);
                float pulse = 0.5 + 0.5 * sin(_Time.y * 2.4 + dist * 0.32);

                // Tierra húmeda iluminada con hojarasca siena/ocre y guijarros cálidos (Linear-safe, nunca negra)
                float soilGrain = dot(soilTex.rgb, float3(0.35, 0.45, 0.20));
                float microVar = lerp(0.84, 1.24, saturate(soilGrain * 1.65));
                float pebbleDots = smoothstep(0.62, 0.78, vnoise(wp * 2.15 + fineNoise * 0.8));
                float leafLitter = smoothstep(0.54, 0.74, fbm3(wp * 0.55 + float2(7.3, 2.1)));
                float3 soilBase = lerp(_BarrenColor.rgb, _EarthColor.rgb, saturate(lifeFactor * 0.75 + macroNoise * 0.35));
                soilBase *= microVar;
                soilBase = lerp(soilBase, float3(0.42, 0.26, 0.12), leafLitter * 0.48);
                soilBase = lerp(soilBase, float3(0.48, 0.41, 0.32), pebbleDots * 0.44);
                soilBase = lerp(soilBase, _MossColor.rgb * (0.85 + 0.35 * fineNoise), mossSpread);

                // Agua en charcos residuales
                float3 puddleCol = lerp(float3(0.11, 0.23, 0.22), float3(0.12, 0.34, 0.29), lifeFactor);
                soilBase = lerp(soilBase, puddleCol, puddleMask * 0.78);

                // Suelo Ácido Estéril (Zona 3 ralentizante): lodo ocre-lima orgánico con costra mineral irregular y hervor turbulento
                float2 acidWarp = float2(fbm3(wp * 0.38 + _Time.y * 0.08), fbm3(wp * 0.38 + float2(5.2, 8.7) - _Time.y * 0.07));
                float acidPatch = smoothstep(0.26, 0.54, fbm3(wp * 0.20 + acidWarp * 0.55) * 0.75 + fineNoise * 0.25) * acidBand;
                float acidRim = smoothstep(0.10, 0.24, abs(acidPatch - 0.30)) * acidBand;
                float bubbleNoiseA = vnoise(wp * 1.05 + acidWarp * 2.4 + float2(0.0, _Time.y * 0.42));
                float bubbleNoiseB = vnoise(wp * 2.15 - acidWarp * 1.9 + float2(_Time.y * 0.35, -_Time.y * 0.28));
                float acidBoil = smoothstep(0.64, 0.86, bubbleNoiseA * 0.62 + bubbleNoiseB * 0.38) * acidPatch;
                float causticSeam = smoothstep(0.08, 0.015, abs(bubbleNoiseA - 0.52) * 2.0) * acidPatch;
                float3 acidCol = lerp(_AcidMudColor.rgb * (0.82 + 0.30 * fineNoise), _AcidCrustColor.rgb, saturate(crackPattern * 0.42 + (1.0 - acidRim) * 0.46));
                acidCol = lerp(acidCol, float3(0.68, 0.86, 0.12), acidBoil * 0.72);
                acidCol = lerp(acidCol, float3(0.92, 0.96, 0.48), causticSeam * 0.55);
                soilBase = lerp(soilBase, acidCol, saturate(acidPatch * 0.94 + acidBand * 0.32));

                // Zona exterior letal: Desierto de Ceniza Seca cuarteado
                float ashFissure = smoothstep(0.09, 0.015, abs(vnoise(wp * 0.30 + 3.1) - 0.5) * 2.0);
                float3 ashCol = lerp(_AshColor.rgb * microVar, _AshCrackColor.rgb, ashFissure * 0.72);
                float3 surfaceAlbedo = lerp(soilBase, ashCol, ashMask);

                float3 viewVec = _WorldSpaceCameraPos - IN.positionWS;
                float3 V = normalize(viewVec);
                float3 flatN = normalize(IN.normalWS);
                float3 N = PerturbTerrainNormal(flatN, -viewVec, worldUv);
                N = normalize(lerp(N, flatN, saturate(puddleMask * 0.85 + acidPatch * 0.45)));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float ndotl = saturate(dot(N, L));
                float atten = lerp(0.38, 1.0, mainLight.shadowAttenuation) * mainLight.distanceAttenuation;

                float3 ambient = lerp(float3(0.44, 0.46, 0.36), float3(0.48, 0.54, 0.40), lifeFactor);
                float3 lit = surfaceAlbedo * (ambient + mainLight.color * (ndotl * atten * 0.94));

                // Brillo especular sobre charcos, lodo ácido húmedo y tierra húmeda
                float wetness = saturate(puddleMask * 0.92 + acidPatch * 0.55 + (1.0 - mossSpread) * (1.0 - ashMask) * 0.20);
                float specPow = lerp(14.0, 84.0, wetness);
                float spec = pow(max(0.0, dot(N, H)), specPow) * wetness * atten * 0.82;
                lit += mainLight.color * spec;

                // Emisivo sutil de venas subterráneas + brillo ácido burbujeante
                float3 veinCol = lerp(_AmberCrackColor.rgb, _VeinGlowColor.rgb, 0.45 + 0.35 * pulse);
                lit += veinCol * (veinLine * (0.14 + lifeFactor * 0.74));
                lit += float3(0.44, 0.58, 0.08) * (acidPatch * 0.20 + acidBoil * 0.24 + causticSeam * 0.22);

                lit = min(lit, _MaxHdr);
                lit = MixFog(lit, IN.fogFactor);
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
    }
}
