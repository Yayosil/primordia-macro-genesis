Shader "Primordia/OrganicAura"
{
    Properties
    {
        _BaseColor ("Aura Cyan Color", Color) = (0.098, 0.961, 0.847, 1.0)
        _ToxicColor ("Toxic Amber Color", Color) = (0.769, 0.361, 0.149, 1.0)
        _ToxicPulse ("Toxic Zone Blend", Range(0, 1)) = 0.0
        _FlowBoost ("Metabolic Flow Boost", Range(0, 1)) = 0.0
        _MaxHdr ("Max HDR Cap", Float) = 1.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-40"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _ToxicColor;
                float _ToxicPulse;
                float _FlowBoost;
                float _MaxHdr;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);
                float t = _Time.y;

                // Borde organico ondulante con finos filamentos sensoriales en la periferia
                float wave1 = sin(ang * 9.0 + t * 2.1) * 0.032;
                float wave2 = cos(ang * 16.0 - t * 1.6) * 0.018;
                float edgeR = 0.90 + wave1 + wave2;

                if (r > 1.0)
                    discard;

                float outerFade = smoothstep(edgeR + 0.075, edgeR - 0.015, r);
                float rimBand = exp(-pow((r - edgeR + 0.02) * 16.0, 2.0));

                // Ondas concentricas muy tenues propagadas hacia fuera
                float rippleWave = sin(r * 22.0 - t * 4.2) * 0.5 + 0.5;
                float rippleMask = rippleWave * smoothstep(edgeR, 0.20, r) * (0.14 + _FlowBoost * 0.16);

                // Filamentos radiales sutiles cerca del borde
                float cilia = pow(saturate(sin(ang * 24.0 + t * 3.0) * 0.5 + 0.5), 3.0) * exp(-pow((r - edgeR) * 12.0, 2.0));

                float toxHeartbeat = _ToxicPulse * (0.72 + 0.28 * sin(t * 6.5));
                float3 tint = lerp(_BaseColor.rgb, _ToxicColor.rgb, saturate(toxHeartbeat));
                tint *= (0.95 + _FlowBoost * 0.35);

                float alpha = saturate((0.035 + rippleMask * 0.28 + rimBand * 0.34 + cilia * 0.26) * outerFade);
                float3 rgb = min(tint * (0.85 + rimBand * 0.55), float3(_MaxHdr, _MaxHdr, _MaxHdr));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
