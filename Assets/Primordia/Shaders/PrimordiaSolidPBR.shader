Shader "Primordia/SolidPBR"
{
    Properties
    {
        _BaseMap ("Albedo Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BaseColor ("Base Color", Color) = (0.42, 0.52, 0.44, 1)
        _TexScale ("UV Tile Scale", Float) = 1.0
        _BumpScale ("Normal Strength", Range(0, 2.5)) = 1.0
        _Smoothness ("Smoothness", Range(0.02, 0.96)) = 0.58
        _Metallic ("Metallic", Range(0, 1)) = 0.08
        _WetSpecStrength ("Wet Specular Boost", Range(0, 2)) = 0.65
        _SSSStrength ("Subsurface Scattering", Range(0, 2)) = 0.0
        _SSSColor ("SSS Color", Color) = (0.28, 0.96, 0.68, 1)
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionGain ("Emission Gain", Range(0, 2.5)) = 0.0
        _MaxHdr ("Max HDR Cap", Range(0.5, 2.8)) = 1.65
        _GroundAOStrength ("Ground Contact AO", Range(0, 1)) = 0.42
        _GroundY ("Ground Height Y", Float) = 0.70
        _BendStrength ("Foliage Bend Strength", Range(0, 2.5)) = 0.0
        _TintStrength ("Instance Tint Strength", Range(0, 1)) = 0.85
        _WorldVarStrength ("World Color Variation", Range(0, 0.6)) = 0.0
        _OrganicMicroBump ("Organic Micro Bump", Range(0, 2.0)) = 0.0
        _VeinPatternStrength ("Organic Vein Relief", Range(0, 2.0)) = 0.0
        _VeinColor ("Organic Vein Color", Color) = (0.96, 0.68, 0.16, 1)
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
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            float4 _PrimordiaBendActor0;
            float4 _PrimordiaBendActor1;
            float4 _PrimordiaBendActor2;
            float4 _PrimordiaHeightFogParams;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                float4 _BaseColor;
                float _TexScale;
                float _BumpScale;
                float _Smoothness;
                float _Metallic;
                float _WetSpecStrength;
                float _SSSStrength;
                float4 _SSSColor;
                float4 _EmissionColor;
                float _EmissionGain;
                float _MaxHdr;
                float _GroundAOStrength;
                float _GroundY;
                float _BendStrength;
                float _TintStrength;
                float _WorldVarStrength;
                float _OrganicMicroBump;
                float4 _VeinColor;
                float _VeinPatternStrength;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTint)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceBoost)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceEmission)
            UNITY_INSTANCING_BUFFER_END(Props)

            float3 ApplyActorBend(float3 worldPos, float3 localPos)
            {
                if (_BendStrength <= 0.001) return worldPos;
                float heightMask = saturate(localPos.y * 0.9);
                float4 actors[3] = { _PrimordiaBendActor0, _PrimordiaBendActor1, _PrimordiaBendActor2 };
                float2 totalPush = float2(0.0, 0.0);
                for (int i = 0; i < 3; i++)
                {
                    float r = actors[i].z;
                    if (r <= 0.01) continue;
                    float2 diff = worldPos.xz - actors[i].xy;
                    float d = length(diff);
                    if (d < r && d > 0.001)
                    {
                        float w = (1.0 - d / r);
                        totalPush += (diff / d) * (w * w * actors[i].w);
                    }
                }
                worldPos.xz += totalPush * (_BendStrength * heightMask);
                worldPos.y -= min(0.28, length(totalPush) * 0.18) * heightMask;
                return worldPos;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyActorBend(posWS, IN.positionOS.xyz);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv * _TexScale;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n00 = lerp(hash31(i), hash31(i + float3(1, 0, 0)), f.x);
                float n10 = lerp(hash31(i + float3(0, 1, 0)), hash31(i + float3(1, 1, 0)), f.x);
                float n01 = lerp(hash31(i + float3(0, 0, 1)), hash31(i + float3(1, 0, 1)), f.x);
                float n11 = lerp(hash31(i + float3(0, 1, 1)), hash31(i + float3(1, 1, 1)), f.x);
                return lerp(lerp(n00, n10, f.y), lerp(n01, n11, f.y), f.z);
            }

            float3 PerturbNormal(float3 N, float3 V, float2 uv, float3 posWS)
            {
                float3 mapSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv).xyz * 2.0 - 1.0;
                mapSample.xy *= _BumpScale;
                if (_OrganicMicroBump > 0.001)
                {
                    float nA = vnoise3(posWS * 16.0);
                    float nB = vnoise3(posWS * 34.0 + float3(4.1, 7.3, 2.5));
                    mapSample.xy += float2(nA - 0.5, nB - 0.5) * (_OrganicMicroBump * 1.15);
                }
                mapSample = normalize(mapSample);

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
                return normalize(mul(mapSample, tbn));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 geoN = normalize(IN.normalWS);
                float3 viewVec = _WorldSpaceCameraPos - IN.positionWS;
                float3 V = normalize(viewVec);
                float3 N = PerturbNormal(geoN, -viewVec, IN.uv, IN.positionWS);

                float4 instTint = _BaseColor;
                float instBoost = 0.0;
                float instEmit = 0.0;
                #ifdef UNITY_INSTANCING_ENABLED
                    float4 it = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceTint);
                    if (it.a > 0.001)
                        instTint.rgb = lerp(_BaseColor.rgb, it.rgb, _TintStrength);
                    instBoost = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceBoost);
                    instEmit = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceEmission);
                #endif

                float3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                float3 albedo = lerp(float3(1.0, 1.0, 1.0), texCol * 1.85, 0.55) * instTint.rgb;
                if (_WorldVarStrength > 0.001)
                {
                    float wv = vnoise3(IN.positionWS * 1.65);
                    albedo *= lerp(1.0 - _WorldVarStrength * 0.45, 1.0 + _WorldVarStrength * 0.35, wv);
                }

                float veinMask = 0.0;
                if (_VeinPatternStrength > 0.001)
                {
                    float ridgeA = abs(vnoise3(IN.positionWS * 7.5) - 0.5) * 2.0;
                    float ridgeB = vnoise3(IN.positionWS * 15.0 + float3(2.2, 5.1, 1.7));
                    veinMask = smoothstep(0.24, 0.02, ridgeA) * saturate(0.45 + ridgeB * 0.65);
                    albedo = lerp(albedo * lerp(0.76, 1.08, ridgeB), _VeinColor.rgb * 0.72, veinMask * 0.45);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float ndotl = saturate(dot(N, L));
                float wrapDiffuse = saturate((dot(N, L) + 0.35) / 1.35);
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Ground contact AO near playPlane floor + URP SSAO (solo Era III)
                float era3Blend = saturate(_PrimordiaHeightFogParams.w);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(IN.positionCS));
                float heightAboveGround = max(0.0, IN.positionWS.y - _GroundY);
                float rawGroundAO = lerp(1.0 - _GroundAOStrength * 0.65, 1.0, saturate(heightAboveGround / 0.85)) * aoFactor.indirectAmbientOcclusion;
                float groundAO = lerp(1.0, rawGroundAO, era3Blend);
                float directAO = lerp(1.0, aoFactor.directAmbientOcclusion, 0.55 * era3Blend);

                float3 defaultSky = float3(0.40, 0.44, 0.48);
                float3 defaultGround = float3(0.24, 0.26, 0.28);
                float3 skyAmbient = lerp(defaultSky, unity_AmbientSky.rgb * 1.15, era3Blend);
                float3 groundBounce = lerp(defaultGround, unity_AmbientGround.rgb * 1.15, era3Blend);
                float hemi = geoN.y * 0.5 + 0.5;
                float3 ambient = lerp(groundBounce, skyAmbient, hemi) * groundAO;

                float3 diffuse = albedo * (ambient + mainLight.color * (ndotl * atten * directAO * 0.92));

                // Diferenciacion de rugosidad/especularidad: quitina humeda vs musgo mate
                float glossPower = lerp(8.0, 96.0, _Smoothness);
                float spec = pow(max(0.0, dot(N, H)), glossPower) * (0.15 + _Smoothness * 0.85 + _WetSpecStrength * 0.45);
                float3 specColor = lerp(float3(0.04, 0.04, 0.04), albedo, _Metallic);
                float3 specular = lerp(specColor, mainLight.color, 0.65) * spec * atten * directAO * (0.35 + _Smoothness * 0.65);

                // Rim ambiental sutil para recortar siluetas sobre el terreno oscuro
                float ndotv = saturate(dot(N, V));
                float rim = pow(max(0.0, 1.0 - ndotv), 3.0) * 0.22;
                float3 rimLit = lerp(albedo, float3(0.32, 0.78, 0.68), 0.55) * rim * groundAO;

                // Subsurface Scattering cálido-bioluminiscente en sombreros fungicos
                float3 sss = float3(0.0, 0.0, 0.0);
                if (_SSSStrength > 0.001)
                {
                    float backScatter = pow(max(0.0, saturate(dot(V, -L))), 2.2) * 0.65 + (1.0 - ndotl) * 0.35;
                    sss = _SSSColor.rgb * (_SSSStrength * wrapDiffuse * (0.45 + 0.55 * backScatter));
                }

                float3 emission = _EmissionColor.rgb * (_EmissionGain + instBoost * 0.45) + albedo * (instEmit + instBoost * 0.35);
                if (_VeinPatternStrength > 0.001)
                    emission += _VeinColor.rgb * (veinMask * _VeinPatternStrength * (0.35 + instBoost * 0.45));

                float3 finalCol = diffuse + specular + rimLit + sss + emission;
                if (era3Blend > 0.001)
                {
                    float hBelow = max(0.0, _PrimordiaHeightFogParams.x - IN.positionWS.y);
                    float heightFog = saturate(hBelow * _PrimordiaHeightFogParams.y) * _PrimordiaHeightFogParams.z * 0.65;
                    finalCol = lerp(finalCol, unity_FogColor.rgb, heightFog);
                }
                finalCol = min(finalCol, _MaxHdr);
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 _LightDirection;
            float4 _PrimordiaBendActor0;
            float4 _PrimordiaBendActor1;
            float4 _PrimordiaBendActor2;
            float4 _PrimordiaHeightFogParams;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                float4 _BaseColor;
                float _TexScale;
                float _BumpScale;
                float _Smoothness;
                float _Metallic;
                float _WetSpecStrength;
                float _SSSStrength;
                float4 _SSSColor;
                float4 _EmissionColor;
                float _EmissionGain;
                float _MaxHdr;
                float _GroundAOStrength;
                float _GroundY;
                float _BendStrength;
                float _TintStrength;
                float _WorldVarStrength;
                float _OrganicMicroBump;
                float4 _VeinColor;
                float _VeinPatternStrength;
            CBUFFER_END

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                if (_BendStrength > 0.001)
                {
                    float heightMask = saturate(IN.positionOS.y * 0.9);
                    float4 actors[3] = { _PrimordiaBendActor0, _PrimordiaBendActor1, _PrimordiaBendActor2 };
                    float2 totalPush = float2(0.0, 0.0);
                    for (int i = 0; i < 3; i++)
                    {
                        float r = actors[i].z;
                        if (r <= 0.01) continue;
                        float2 diff = posWS.xz - actors[i].xy;
                        float d = length(diff);
                        if (d < r && d > 0.001)
                        {
                            float w = (1.0 - d / r);
                            totalPush += (diff / d) * (w * w * actors[i].w);
                        }
                    }
                    posWS.xz += totalPush * (_BendStrength * heightMask);
                }

                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, _LightDirection));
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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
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
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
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
