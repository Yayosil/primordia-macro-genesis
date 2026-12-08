Shader "Primordia/OrganicAura"
{
    Properties
    {
        _BaseColor ("Aura Cyan Color", Color) = (0.098, 0.961, 0.847, 1.0)
        _ToxicColor ("Toxic Amber Color", Color) = (0.769, 0.361, 0.149, 1.0)
        _ToxicPulse ("Toxic Zone Blend", Range(0, 1)) = 0.0
        _FlowBoost ("Metabolic Flow Boost", Range(0, 1)) = 0.0
        _AscensionGlow ("Ascension Ready Glow", Range(0, 1)) = 0.0
        _AlphaScale ("Alpha Scale", Range(0, 2)) = 1.0
        _MaxHdr ("Max HDR Cap", Float) = 1.38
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
                float _AscensionGlow;
                float _AlphaScale;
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

                // Ondas concentricas muy tenues propagadas hacia fuera (baja opacidad interior para no opacar al protagonista)
                float rippleWave = sin(r * 22.0 - t * 4.2) * 0.5 + 0.5;
                float rippleMask = rippleWave * smoothstep(edgeR, 0.28, r) * (0.09 + _FlowBoost * 0.12);

                // Filamentos radiales mas veloces y destellos al superar Flujo x2.0
                float ciliaSpeed = lerp(3.0, 7.2, _FlowBoost);
                float cilia = pow(saturate(sin(ang * 24.0 + t * ciliaSpeed) * 0.5 + 0.5), 2.6) * exp(-pow((r - edgeR) * 11.0, 2.0));
                float overchargeSparks = _FlowBoost * pow(saturate(sin(ang * 14.0 - t * 6.5) * 0.5 + 0.5), 4.0) * rimBand;

                float toxHeartbeat = _ToxicPulse * (0.72 + 0.28 * sin(t * 6.5));
                float3 resonanceTint = lerp(_BaseColor.rgb, float3(0.34, 1.0, 0.62), _AscensionGlow * 0.55);
                float3 tint = lerp(resonanceTint, _ToxicColor.rgb, saturate(toxHeartbeat));
                tint *= (0.95 + _FlowBoost * 0.42 + _AscensionGlow * 0.20);

                float alpha = saturate((0.015 + rippleMask * 0.16 + rimBand * (0.36 + _FlowBoost * 0.18) + cilia * (0.28 + _FlowBoost * 0.16)) * outerFade) * _AlphaScale;
                float3 rgb = min(tint * (0.85 + rimBand * 0.60) + float3(0.30, 0.95, 0.72) * overchargeSparks * 0.45, float3(_MaxHdr, _MaxHdr, _MaxHdr));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
