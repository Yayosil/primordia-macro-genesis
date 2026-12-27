Shader "Primordia/MicrobeOrganism"
{
    Properties
    {
        _MembraneColor ("Membrane Color", Color) = (0.06, 0.18, 0.22, 0.85)
        _RimColor ("Membrane Fresnel", Color) = (0.098, 0.961, 0.847, 1.0)
        _CoreColor ("Core Emission", Color) = (0.098, 0.961, 0.847, 1.0)
        _WingTipColor ("Wing Tip Gradient", Color) = (0, 0, 0, 0)
        _TintStrength ("Instance Tint Strength", Range(0, 1)) = 0.92
        _EmissionGain ("Emission Gain (HDR)", Range(0, 3)) = 1.15
        _MaxHdr ("Max HDR Cap", Range(0.5, 2.5)) = 1.65
        _MitosisPinch ("Mitosis Pinch", Range(0, 1)) = 0.0
        _WobbleAmp ("Organic Wobble", Float) = 0.04
        _PulseBoost ("Pulse Boost", Range(0, 2)) = 0.0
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
                float4 _WingTipColor;
                float _TintStrength;
                float _EmissionGain;
                float _MaxHdr;
                float _MitosisPinch;
                float _WobbleAmp;
                float _PulseBoost;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTint)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceMitosis)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceBoost)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstanceFade)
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

                if (mitosis > 0.001)
                {
                    float waist = exp(-pos.z * pos.z * 7.5);
                    pos.xy *= (1.0 - waist * mitosis * 0.72);
                    pos.z *= (1.0 + mitosis * 0.65);
                }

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

                float boost = _PulseBoost + UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceBoost);
                float4 tCol = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceTint);
                float hasInstTint = step(0.01, tCol.a);
                float3 tintRgb = lerp(_MembraneColor.rgb, tCol.rgb, hasInstTint);

                float radialDist = length(IN.localPos * float3(2.2, 2.2, 1.0));
                float coreMask = exp(-radialDist * radialDist * 6.5);

                // Tinte dominante por especie sin lavado blanco cuando no hay _InstanceTint
                float3 tintedMembrane = lerp(_MembraneColor.rgb, _MembraneColor.rgb * 0.25 + tintRgb * 0.78, hasInstTint);
                float3 bodyTint = lerp(_MembraneColor.rgb, tintedMembrane, saturate(_TintStrength));
                float wingGrad = smoothstep(0.10, 0.44, abs(IN.localPos.x)) * saturate(_WingTipColor.a);
                bodyTint = lerp(bodyTint, _WingTipColor.rgb, wingGrad);
                float3 coreCol = lerp(_CoreColor.rgb, tintRgb, hasInstTint * 0.35 * saturate(_TintStrength));
                float hdrGain = (_EmissionGain * 0.85) + boost * 0.40;

                // Sombreado tridimensional real con luz direccional principal + especular + retroiluminacion
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float halfLambert = saturate(dot(N, L) * 0.55 + 0.45);
                float spec = pow(saturate(dot(N, H)), 24.0) * 0.26;
                float backScatter = pow(saturate(dot(-L, V)), 2.5) * (1.0 - ndotv) * 0.18;

                float3 color = bodyTint * (0.28 + 0.62 * halfLambert + 0.18 * ndotv)
                    + lerp(tintRgb, float3(1.0, 1.0, 1.0), 0.45) * spec
                    + bodyTint * backScatter;
                color += lerp(_RimColor.rgb, tintRgb, hasInstTint * 0.65 * saturate(_TintStrength) * (1.0 - wingGrad)) * fresnel * (0.58 + boost * 0.22);
                color += _WingTipColor.rgb * wingGrad * 0.45;
                color += coreCol * coreMask * (hdrGain * 0.52);

                // Compresion suave preservando matiz (evita recortar canales por separado a blanco plano)
                float maxHdr = max(0.75, _MaxHdr);
                float softCap = min(maxHdr, 1.08);
                float peak = max(color.r, max(color.g, color.b));
                if (peak > 0.72)
                {
                    float compressed = 0.72 + (softCap - 0.72) * (1.0 - exp(-(peak - 0.72) / max(0.15, softCap - 0.72)));
                    color *= compressed / peak;
                }

                float coreOpacity = saturate(dot(_CoreColor.rgb, float3(1.0, 1.0, 1.0)));
                float alpha = saturate(_MembraneColor.a * 0.94 + fresnel * 0.35 + coreMask * 0.25 * coreOpacity);
                float instFade = saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceFade));
                alpha *= (1.0 - instFade);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
