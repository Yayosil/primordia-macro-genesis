Shader "Primordia/EraBackdropSilhouette"
{
    Properties
    {
        _BaseMap ("Panorama Map", 2D) = "black" {}
        _HasPanoramaTex ("Has Panorama Texture", Float) = 0.0
        _PanoramaMode ("Mode (0=3D Silhouette, 1=360 Dome)", Float) = 0.0
        _PanoramaRepeats ("Panorama Repeats", Float) = 2.0
        _UseMirrorU ("Use Mirrored U", Float) = 1.0
        _SilhouetteColor ("Silhouette Base Color", Color) = (0.045, 0.095, 0.11, 1)
        _FogColor ("Horizon Mist Color", Color) = (0.17, 0.36, 0.40, 1)
        _ZenithColor ("Zenith Abyss Color", Color) = (0.085, 0.195, 0.225, 1)
        _RimColor ("Rim Glow Color", Color) = (0.28, 0.85, 0.78, 1)
        _RimPower ("Rim Power", Range(1.0, 6.0)) = 2.8
        _RimStrength ("Rim Strength", Range(0.0, 1.5)) = 0.42
        _UnderGlowColor ("Under-Gill Glow Color", Color) = (0.98, 0.64, 0.22, 1)
        _UnderGlowStrength ("Under-Gill Glow Strength", Range(0.0, 1.2)) = 0.38
        _FogStartDist ("Fog Start Distance", Float) = 56.0
        _FogEndDist ("Fog End Distance", Float) = 148.0
        _MaxHdr ("Max HDR Cap", Range(0.5, 2.0)) = 1.22
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+5"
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                float3 positionOS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _HasPanoramaTex;
                float _PanoramaMode;
                float _PanoramaRepeats;
                float _UseMirrorU;
                float4 _SilhouetteColor;
                float4 _FogColor;
                float4 _ZenithColor;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float4 _UnderGlowColor;
                float _UnderGlowStrength;
                float _FogStartDist;
                float _FogEndDist;
                float _MaxHdr;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTint)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceGlow)
            UNITY_INSTANCING_BUFFER_END(Props)

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float vnoise1(float x)
            {
                float i = floor(x);
                float f = frac(x);
                float u = f * f * (3.0 - 2.0 * f);
                return lerp(hash11(i), hash11(i + 1.0), u);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                if (_PanoramaMode > 0.5)
                {
                    // Layer 2: 360-degree enclosing panorama dome framed for orbital camera pitch (36-55 deg)
                    float angle01 = atan2(IN.positionOS.x, IN.positionOS.z) / (2.0 * PI) + 0.5;
                    float repU = angle01 * max(1.0, _PanoramaRepeats);
                    float uRaw = frac(repU);

                    float texV = saturate((IN.positionWS.y + 6.0) / 72.0);
                    float3 skyGrad = lerp(_FogColor.rgb, _ZenithColor.rgb * 1.28, smoothstep(0.42, 0.92, texV));

                    float3 domeCol = skyGrad;
                    if (_HasPanoramaTex > 0.5)
                    {
                        float3 panoA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(uRaw, texV)).rgb;
                        float3 panoB = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(frac(uRaw + 0.5), texV)).rgb;
                        float seamW = smoothstep(0.08, 0.0, min(uRaw, 1.0 - uRaw));
                        float3 panoSample = lerp(panoA, panoB, seamW * 0.75);
                        // Compensate ACES filmic curve so mist/horizon band reads clearly without crushing to black
                        float3 panoLifted = panoSample * 2.45 + _FogColor.rgb * 0.55;
                        float bandMask = smoothstep(0.06, 0.24, texV) * smoothstep(0.96, 0.72, texV);
                        domeCol = lerp(skyGrad, panoLifted, bandMask);
                    }
                    else
                    {
                        float waveFar = 0.28 + 0.14 * vnoise1(angle01 * 18.0) + 0.06 * sin(angle01 * 42.0);
                        float waveMid = 0.20 + 0.10 * vnoise1(angle01 * 29.0 + 7.2);
                        float silFar = 1.0 - smoothstep(waveFar - 0.02, waveFar + 0.02, texV);
                        float silMid = 1.0 - smoothstep(waveMid - 0.015, waveMid + 0.015, texV);
                        domeCol = lerp(domeCol, _SilhouetteColor.rgb * 1.25, silFar * 0.65);
                        domeCol = lerp(domeCol, _SilhouetteColor.rgb * 0.90, silMid * 0.85);
                    }

                    // Empalme continuo con la niebla del terreno extendido (r=165m) sin cortes negros
                    float horizonMatch = 1.0 - smoothstep(2.0, 16.0, IN.positionWS.y);
                    domeCol = lerp(domeCol, _FogColor.rgb, horizonMatch);
                    domeCol = min(domeCol, _MaxHdr);
                    return half4(domeCol, 1.0);
                }

                // Layer 1: 3D colossal horizon silhouettes with clear cyan-amber rim & mist layer separation
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float ndotv = saturate(dot(N, V));

                float4 instTint = float4(1.0, 1.0, 1.0, 1.0);
                float instGlow = 1.0;
                #ifdef UNITY_INSTANCING_ENABLED
                    float4 it = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceTint);
                    if (it.a > 0.001) instTint = it;
                    float ig = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceGlow);
                    if (ig > 0.001) instGlow = ig;
                #endif

                float radialDist = length(IN.positionWS.xz);
                float distFog = smoothstep(_FogStartDist, _FogEndDist, radialDist);

                float3 baseCol = _SilhouetteColor.rgb * instTint.rgb;
                float rim = pow(max(0.0, 1.0 - ndotv), _RimPower) * _RimStrength * (1.0 - distFog * 0.75);
                float underMask = saturate(-N.y * 0.85 + 0.15) * smoothstep(-4.0, 7.0, IN.positionWS.y + 4.0);
                float3 glowCol = _RimColor.rgb * rim + _UnderGlowColor.rgb * (underMask * _UnderGlowStrength * instGlow);

                float3 silCol = baseCol + glowCol;

                float lowFog = 1.0 - smoothstep(1.0, 16.0, IN.positionWS.y);
                float fogBlend = saturate(max(distFog * 0.84, lowFog * 0.42));

                float3 finalCol = lerp(silCol, _FogColor.rgb, fogBlend);
                finalCol = min(finalCol, _MaxHdr);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
