Shader "Primordia/BioCreaturePathway"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.0
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _Metallic ("Metallic Multiplier", Range(0, 1)) = 1.0
        _Smoothness ("Smoothness Multiplier", Range(0, 1)) = 1.0
        _EmissionMap ("Emission Mask (Luminance)", 2D) = "black" {}
        _PathwayGlowColor ("Pathway Glow Color", Color) = (0.18, 0.90, 0.82, 1)
        _PathwayGlowGain ("Pathway Glow Gain", Float) = 2.0
        _CreatureScale ("Object Space Scale Norm", Float) = 1.0
        _VolcanicAmount ("Volcanic Crust Amount", Range(0, 1)) = 0.0
        _ApexAmount ("Apex Silver/Gold Amount", Range(0, 1)) = 0.0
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
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _Metallic;
                half   _Smoothness;
                float  _CreatureScale;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _PathwayGlowColor)
                UNITY_DEFINE_INSTANCED_PROP(float,  _PathwayGlowGain)
                UNITY_DEFINE_INSTANCED_PROP(float,  _VolcanicAmount)
                UNITY_DEFINE_INSTANCED_PROP(float,  _ApexAmount)
            UNITY_INSTANCING_BUFFER_END(Props)

            float4 _PrimordiaWorldCenter;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                float3 positionOS : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 Hash33(float3 p3)
            {
                p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return frac((p3.xxy + p3.yxx) * p3.zyx);
            }

            // Distancia euclidea real al borde de celda Voronoi 3D (cero texturas, cero costuras UV)
            float VoronoiEdge3D(float3 x, out float cellId)
            {
                float3 n = floor(x);
                float3 f = frac(x);
                float d1 = 8.0;
                float d2 = 8.0;
                float3 bestId = float3(0.0, 0.0, 0.0);

                [unroll]
                for (int k = -1; k <= 1; k++)
                {
                    [unroll]
                    for (int j = -1; j <= 1; j++)
                    {
                        [unroll]
                        for (int i = -1; i <= 1; i++)
                        {
                            float3 g = float3((float)i, (float)j, (float)k);
                            float3 rnd = Hash33(n + g);
                            float3 r = g + rnd - f;
                            float d = dot(r, r);
                            if (d < d1)
                            {
                                d2 = d1;
                                d1 = d;
                                bestId = rnd;
                            }
                            else if (d < d2)
                            {
                                d2 = d;
                            }
                        }
                    }
                }
                cellId = bestId.x;
                return sqrt(max(0.0, d2)) - sqrt(max(0.0, d1));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                float sign = IN.tangentOS.w * GetOddNegativeScale();

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                float rawLum = dot(baseSample.rgb, float3(0.299, 0.587, 0.114));

                half4 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv);
                float emMask = saturate(max(emTex.r, max(emTex.g, emTex.b)));

                // Captura venas/crestas cian pintadas en el albedo original para que no quede azul residual en Ambar/Verde/Oro
                float chromaCyan = max(0.0, min(baseSample.g, baseSample.b) - baseSample.r * 1.15);
                float autoMask = smoothstep(0.10, 0.30, chromaCyan) * smoothstep(0.22, 0.55, max(baseSample.g, baseSample.b));
                emMask = max(emMask, autoMask);

                float4 glowCol = UNITY_ACCESS_INSTANCED_PROP(Props, _PathwayGlowColor);
                float glowGain = UNITY_ACCESS_INSTANCED_PROP(Props, _PathwayGlowGain);
                if (glowGain <= 0.001) glowGain = 2.0;
                float volcanicAmt = saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _VolcanicAmount));
                float apexAmt = saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _ApexAmount));

                // Retinte limpio del pigmento cian subyacente hacia la via activa
                float baseLum = dot(albedo, float3(0.299, 0.587, 0.114));
                albedo = lerp(albedo, baseLum * glowCol.rgb * 0.55, saturate(emMask * 1.15));

                half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half metallic = saturate(mg.r * _Metallic);
                half smoothness = saturate(max(0.26h, mg.a * _Smoothness));

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 Nbase = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = normalize(cross(Nbase, T) * IN.tangentWS.w);
                float3 N = normalize(T * normalTS.x + B * normalTS.y + Nbase * normalTS.z);

                // FIX 2 — Forma Sismica volcanica cicatrizada (basalto oscuro + fisuras Voronoi de magma ambar-naranja)
                float3 magmaEm = float3(0.0, 0.0, 0.0);
                if (volcanicAmt > 0.001)
                {
                    float3 p = IN.positionOS * max(0.1, _CreatureScale) * 3.1;
                    float3 warp = float3(
                        sin(p.y * 2.5 + p.z * 1.9) * 0.28 + cos(p.z * 5.2) * 0.11,
                        sin(p.z * 2.3 + p.x * 2.1) * 0.26 + cos(p.x * 5.6) * 0.10,
                        sin(p.x * 2.6 + p.y * 2.0) * 0.28 + cos(p.y * 5.3) * 0.11);
                    float cellId = 0.0;
                    float edgeDist = VoronoiEdge3D(p + warp, cellId);
                    float crustNoise = 0.5 + 0.5 * sin(p.x * 6.2 + sin(p.y * 4.7 + p.z * 5.5) * 1.8);
                    // Variacion regional para que unas grietas ardan vivas y otras parezcan cicatrices de lava enfriada
                    float scarActivity = smoothstep(0.18, 0.72, 0.5 + 0.5 * sin(p.x * 1.9 - p.z * 1.7 + cellId * 5.2));
                    float heatVar = lerp(0.55, 1.05, scarActivity);

                    float crackMask = (1.0 - smoothstep(0.012, 0.070 * heatVar, edgeDist)) * lerp(0.28, 1.0, scarActivity);
                    float coreMask  = (1.0 - smoothstep(0.003, 0.028 * heatVar, edgeDist)) * scarActivity;
                    float scarLip   = smoothstep(0.036, 0.098, edgeDist) * (1.0 - smoothstep(0.098, 0.22, edgeDist));
                    float lavaPulse = 0.78 + 0.22 * sin(_Time.y * 1.65 + cellId * 6.2831 + p.y * 1.8);

                    half3 basaltCol = lerp(half3(0.045h, 0.038h, 0.036h), half3(0.185h, 0.145h, 0.128h), saturate(baseLum * 1.45 + crustNoise * 0.28));
                    basaltCol *= lerp(1.0h, 0.34h, (half)scarLip);
                    albedo = lerp(albedo, basaltCol, (half)(volcanicAmt * 0.92));
                    smoothness = lerp(smoothness, (half)(lerp(0.20, 0.38, crustNoise) + scarLip * 0.18), (half)(volcanicAmt * 0.88));
                    metallic = lerp(metallic, 0.18h, (half)(volcanicAmt * 0.68));

                    // Perturbacion sutil de normal en pantalla para bisel fisico de cicatrices cuarteadas
                    float hField = smoothstep(0.0, 0.11, edgeDist);
                    float dhx = ddx(hField);
                    float dhy = ddy(hField);
                    float3 dpx = ddx(IN.positionWS);
                    float3 dpy = ddy(IN.positionWS);
                    float3 r1 = cross(dpy, N);
                    float3 r2 = cross(N, dpx);
                    float det = dot(dpx, r1);
                    if (abs(det) > 1e-6)
                    {
                        float3 surfGrad = (r1 * dhx + r2 * dhy) / det;
                        float gradLen = length(surfGrad);
                        if (gradLen > 0.0001)
                            surfGrad *= min(gradLen, 1.5) / gradLen;
                        N = normalize(N - surfGrad * (0.58 * volcanicAmt));
                    }

                    float3 magmaOuter = float3(0.60, 0.17, 0.19);
                    float3 magmaCore  = float3(0.86, 0.36, 0.34);
                    magmaEm = lerp(magmaOuter, magmaCore, coreMask) * (crackMask * (1.18 + 0.62 * coreMask) * lavaPulse * volcanicAmt);
                }

                // FIX 3 — Forma Apice: conservar textura oscura original + detalles plateados metalicos selectivos (~25-30%)
                float apexPlateMask = 0.0;
                if (apexAmt > 0.001)
                {
                    float3 Nup = normalize(IN.normalWS);
                    apexPlateMask = saturate(max(smoothstep(0.32, 0.72, mg.r), smoothstep(0.46, 0.74, rawLum) * smoothstep(0.35, 0.75, Nup.y)) * (1.0 - emMask));
                    albedo = lerp(albedo, half3(0.80h, 0.85h, 0.92h), (half)(apexPlateMask * 0.58 * apexAmt));
                    metallic = lerp(metallic, 0.88h, (half)(apexPlateMask * apexAmt));
                    smoothness = lerp(smoothness, 0.86h, (half)(apexPlateMask * apexAmt));
                }

                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                float ndotl = saturate(dot(N, L));
                float ndotv = saturate(dot(N, V));
                float3 H = normalize(L + V);
                float ndoth = saturate(dot(N, H));

                half3 diffuseCol = albedo * (1.0h - metallic * 0.72h);
                half3 specCol = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
                float specPow = exp2(10.0 * smoothness + 1.0);
                float specNorm = (specPow + 2.0) * 0.045;
                half3 specular = specCol * pow(ndoth, specPow) * specNorm * ndotl * mainLight.color * atten;

                float hemi = N.y * 0.5 + 0.5;
                half3 ambient = max(lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, hemi) * 1.50h, half3(0.11h, 0.14h, 0.15h));
                half3 baseRim = glowCol.rgb * pow(1.0 - ndotv, 3.6) * 0.22;
                half3 apexRim = lerp(half3(0.82h, 0.88h, 0.96h), (half3)glowCol.rgb, 0.55h) * pow(1.0 - ndotv, 3.6) * 0.28h;
                half3 rim = lerp(baseRim, apexRim, (half)apexAmt);

                half3 color = diffuseCol * (ambient + mainLight.color * (ndotl * atten * 0.92 + 0.12)) + specular + rim;

                // Reflexion metalica selectiva sobre placas plateadas de Forma Apice
                if (apexAmt > 0.001)
                {
                    float3 R = reflect(-V, N);
                    half3 envSky = lerp(half3(0.22h, 0.26h, 0.32h), half3(0.78h, 0.88h, 0.99h), (half)saturate(R.y * 0.5 + 0.5));
                    envSky += half3(0.30h, 0.24h, 0.12h) * (half)exp(-abs(R.y) * 5.2);
                    float fresnel = pow(1.0 - ndotv, 4.0);
                    half3 envSpec = specCol * envSky * (half)(lerp(0.34, 1.15, fresnel) * (0.45 + 0.55 * smoothness));
                    color += envSpec * ((half)(apexPlateMask * 0.88 + 0.12) * metallic * (half)apexAmt);
                }

                // Emision monocroma pura x _PathwayGlowColor + fisuras volcanicas de magma
                // En Volcanico moderar cresta (0.30) para que mande el basalto; en Apice mantener neon dorado nitido (0.85)
                float emScale = lerp(1.0, 0.30, volcanicAmt);
                emScale = lerp(emScale, 0.85, apexAmt);
                float pulse = 0.90 + 0.10 * sin(_Time.y * 2.8);
                color += glowCol.rgb * (emMask * glowGain * emScale * pulse) + magmaEm;

                color = MixFog(color, IN.fogFactor);

                if (_PrimordiaWorldCenter.z > 0.5)
                {
                    float playerDist = length(IN.positionWS.xz - _PrimordiaWorldCenter.xy);
                    float outerFog = saturate(smoothstep(74.0, 168.0, playerDist));
                    float3 horizonFogCol = dot(unity_FogColor.rgb, 1.0) > 0.02 ? unity_FogColor.rgb : float3(0.18, 0.38, 0.42);
                    color = lerp(color, horizonFogCol, outerFog);
                }

                return half4(color, 1.0h);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
