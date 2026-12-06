Shader "Primordia/BioDroplet"
{
    Properties
    {
        _ToxicColor ("Toxic Tint", Color) = (0.619, 0.541, 0.180, 0.52)
        _AcidRimColor ("Acid Rim", Color) = (0.769, 0.361, 0.149, 1.0)
        _PureColor ("Pure Deep Tint", Color) = (0.047, 0.137, 0.169, 0.34)
        _BioRimColor ("Bio Rim Glow", Color) = (0.098, 0.961, 0.847, 1.0)
        _BioInnerColor ("Bio Subsurface", Color) = (0.302, 1.0, 0.533, 1.0)
        _Purity ("Purity Factor", Range(0, 1)) = 0.0
        _Symbiosis ("Symbiosis Glow", Range(0, 2)) = 0.25
        _FresnelPower ("Fresnel Power", Range(0.5, 6.0)) = 2.6
        _RippleSpeed ("Surface Tension Speed", Float) = 1.6
        _RippleAmp ("Surface Tension Amplitude", Float) = 0.035
        _PulseOrigin ("Pulse World Origin", Vector) = (0, 0, 0, 0)
        _PulseProgress ("Pulse Wave Progress", Float) = -1.0
        _PulseRadius ("Pulse Max Radius", Float) = 6.0
        _SpecPower ("Specular Power", Float) = 72.0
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
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 localPos   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ToxicColor;
                float4 _AcidRimColor;
                float4 _PureColor;
                float4 _BioRimColor;
                float4 _BioInnerColor;
                float _Purity;
                float _Symbiosis;
                float _FresnelPower;
                float _RippleSpeed;
                float _RippleAmp;
                float4 _PulseOrigin;
                float _PulseProgress;
                float _PulseRadius;
                float _SpecPower;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                float3 nrm = normalize(IN.normalOS);

                // Organic surface tension micro-pulsation
                float t = _Time.y * _RippleSpeed;
                float wave1 = sin(pos.x * 2.7 + t) * cos(pos.z * 2.4 - t * 0.8);
                float wave2 = sin(pos.y * 3.5 - t * 1.15) * 0.5;
                float tension = (wave1 + wave2) * _RippleAmp;

                // Keep base contact flat so droplet sits stably on scratched glass
                float heightMask = saturate(pos.y * 1.6 + 0.35);
                pos += nrm * (tension * heightMask);

                float3 posWS = TransformObjectToWorld(pos);

                // Physical ripple from Chemical/Thermal Pulse
                if (_PulseProgress >= 0.0 && _PulseProgress <= 1.0)
                {
                    float dist = distance(posWS, _PulseOrigin.xyz);
                    float front = _PulseProgress * _PulseRadius;
                    float ring = exp(-pow((dist - front) * 1.4, 2.0)) * (1.0 - _PulseProgress);
                    posWS += TransformObjectToWorldNormal(nrm) * (ring * 0.24 * heightMask);
                }

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(nrm);
                OUT.localPos = pos;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                // Transition body & rim colors from toxic amber-acid to clear abyssal cyan
                float4 baseTint = lerp(_ToxicColor, _PureColor, _Purity);
                float3 rimTint = lerp(_AcidRimColor.rgb, _BioRimColor.rgb, saturate(_Purity * 0.85 + 0.15));

                // Subtle caustics / internal convection bands
                float t = _Time.y * 0.7;
                float swirl = sin(IN.localPos.x * 3.1 + t) * sin(IN.localPos.z * 3.3 - t * 0.9) * 0.5 + 0.5;
                float3 innerGlow = lerp(_AcidRimColor.rgb * 0.35, _BioInnerColor.rgb * (0.45 + _Symbiosis * 0.7), _Purity);

                // Crisp laboratory spotlight specular + secondary back-rim glint
                float spec = pow(saturate(dot(N, H)), _SpecPower) * 1.85;
                float rimSpec = pow(fresnel, 1.35) * (0.95 + _Symbiosis * 0.85);

                // Shockwave ring across surface membrane on left click pulse
                float pulseGlow = 0.0;
                if (_PulseProgress >= 0.0 && _PulseProgress <= 1.0)
                {
                    float dist = distance(IN.positionWS, _PulseOrigin.xyz);
                    float front = _PulseProgress * _PulseRadius;
                    pulseGlow = exp(-pow((dist - front) * 1.45, 2.0)) * (1.0 - _PulseProgress * 0.75) * 4.2;
                }

                float3 color = baseTint.rgb + innerGlow * (swirl * 0.14 + 0.03) + rimTint * rimSpec;
                color += mainLight.color * spec;
                color += _BioRimColor.rgb * pulseGlow;

                float alpha = saturate(baseTint.a * lerp(1.0, 0.48, _Purity) + fresnel * 0.62 + spec * 0.25 + pulseGlow * 0.45);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
