Shader "Primordia/MicrobeOrganism"
{
    Properties
    {
        _MembraneColor ("Membrane Color", Color) = (0.071, 0.137, 0.169, 0.78)
        _RimColor ("Membrane Fresnel", Color) = (0.098, 0.961, 0.847, 1.0)
        _CoreColor ("Core Emission", Color) = (0.098, 0.961, 0.847, 1.0)
        _EmissionGain ("Emission Gain (HDR)", Range(0, 6)) = 2.2
        _MitosisPinch ("Mitosis Pinch", Range(0, 1)) = 0.0
        _WobbleAmp ("Organic Wobble", Float) = 0.05
        _PulseBoost ("Pulse Boost", Range(0, 3)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 localPos   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _MembraneColor;
                float4 _RimColor;
                float4 _CoreColor;
                float _EmissionGain;
                float _MitosisPinch;
                float _WobbleAmp;
                float _PulseBoost;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTint)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceMitosis)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceBoost)
            UNITY_INSTANCING_BUFFER_END(Props)

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 pos = IN.positionOS.xyz;
                float3 nrm = normalize(IN.normalOS);

                float mitosis = saturate(_MitosisPinch);
                #ifdef UNITY_INSTANCING_ENABLED
                    mitosis = max(mitosis, UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceMitosis));
                #endif

                // Visual mitosis deformation: elongate along Z and pinch waist at Z=0
                if (mitosis > 0.001)
                {
                    float waist = exp(-pos.z * pos.z * 7.5);
                    pos.xy *= (1.0 - waist * mitosis * 0.72);
                    pos.z *= (1.0 + mitosis * 0.65);
                }

                // Subtle organic swimming undulation along body axis
                float t = _Time.y * 5.2;
                pos.x += sin(t + pos.z * 3.8) * _WobbleAmp * saturate(abs(pos.z) + 0.25);

                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(nrm);
                OUT.localPos = pos;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, 2.2);

                float boost = _PulseBoost;
                float4 instTint = float4(1, 1, 1, 1);
                #ifdef UNITY_INSTANCING_ENABLED
                    boost += UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceBoost);
                    float4 tCol = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceTint);
                    if (tCol.a > 0.01) instTint = tCol;
                #endif

                // Nucleo interno localizado y definido (evita saturacion blanca al agruparse celulas)
                float radialDist = length(IN.localPos * float3(2.1, 2.1, 0.95));
                float coreMask = exp(-radialDist * radialDist * 6.5);

                float3 coreCol = _CoreColor.rgb * instTint.rgb;
                float hdrGain = (_EmissionGain * 0.72) + boost * 0.85;

                float3 color = _MembraneColor.rgb * (0.55 + 0.65 * ndotv);
                color += _RimColor.rgb * fresnel * (1.05 + boost * 0.45);
                color += coreCol * coreMask * hdrGain;

                float alpha = saturate(_MembraneColor.a * 0.82 + fresnel * 0.48 + coreMask * 0.35);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
