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
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _PathwayGlowColor)
                UNITY_DEFINE_INSTANCED_PROP(float,  _PathwayGlowGain)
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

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
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                half4 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv);
                float emMask = saturate(max(emTex.r, max(emTex.g, emTex.b)));

                // Captura venas/crestas cian pintadas en el albedo original para que no quede azul residual en Ambar/Verde
                float chromaCyan = max(0.0, min(baseSample.g, baseSample.b) - baseSample.r * 1.15);
                float autoMask = smoothstep(0.10, 0.30, chromaCyan) * smoothstep(0.22, 0.55, max(baseSample.g, baseSample.b));
                emMask = max(emMask, autoMask);

                float4 glowCol = UNITY_ACCESS_INSTANCED_PROP(Props, _PathwayGlowColor);
                float glowGain = UNITY_ACCESS_INSTANCED_PROP(Props, _PathwayGlowGain);
                if (glowGain <= 0.001) glowGain = 2.0;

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
                half3 rim = glowCol.rgb * pow(1.0 - ndotv, 3.6) * 0.22;

                half3 color = diffuseCol * (ambient + mainLight.color * (ndotl * atten * 0.92 + 0.12)) + specular + rim;

                // Emision monocroma pura x _PathwayGlowColor (cero contaminacion cian)
                float pulse = 0.90 + 0.10 * sin(_Time.y * 2.8);
                color += glowCol.rgb * (emMask * glowGain * pulse);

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
