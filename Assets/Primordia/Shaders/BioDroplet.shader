Shader "Primordia/BioDroplet"
{
    Properties
    {
        _ToxicColor ("Toxic Tint", Color) = (0.45, 0.38, 0.12, 0.22)
        _AcidRimColor ("Acid Rim", Color) = (0.769, 0.361, 0.149, 1.0)
        _PureColor ("Pure Deep Tint", Color) = (0.047, 0.137, 0.169, 0.16)
        _BioRimColor ("Bio Rim Glow", Color) = (0.098, 0.961, 0.847, 1.0)
        _BioInnerColor ("Bio Subsurface", Color) = (0.302, 1.0, 0.533, 1.0)
        _Purity ("Purity Factor", Range(0, 1)) = 0.0
        _Symbiosis ("Symbiosis Glow", Range(0, 2)) = 0.25
        _FresnelPower ("Fresnel Power", Range(0.5, 6.0)) = 3.4
        _RippleSpeed ("Surface Tension Speed", Float) = 1.4
        _RippleAmp ("Surface Tension Amplitude", Float) = 0.03
        _PulseOrigin ("Pulse World Origin", Vector) = (0, 0, 0, 0)
        _PulseProgress ("Pulse Wave Progress", Float) = -1.0
        _PulseRadius ("Pulse Max Radius", Float) = 12.0
        _SpecPower ("Specular Power", Float) = 96.0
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

                float t = _Time.y * _RippleSpeed;
                float wave1 = sin(pos.x * 1.4 + t) * cos(pos.z * 1.3 - t * 0.8);
                float tension = wave1 * _RippleAmp;

                float heightMask = saturate(pos.y * 1.2 + 0.25);
                pos += nrm * (tension * heightMask);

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
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                float4 baseTint = lerp(_ToxicColor, _PureColor, _Purity);
                float3 rimTint = lerp(_AcidRimColor.rgb, _BioRimColor.rgb, saturate(_Purity * 0.75 + 0.25));

                // Especular y borde contenidos (nunca quemar el centro a blanco solido)
                float spec = pow(saturate(dot(N, H)), _SpecPower) * 0.42;
                float rimSpec = pow(fresnel, 1.3) * (0.65 + _Symbiosis * 0.25);

                float pulseGlow = 0.0;
                if (_PulseProgress >= 0.0 && _PulseProgress <= 1.0)
                {
                    float dist = distance(IN.positionWS, _PulseOrigin.xyz);
                    float front = _PulseProgress * _PulseRadius;
                    pulseGlow = exp(-pow((dist - front) * 0.85, 2.0)) * (1.0 - _PulseProgress) * 1.15;
                }

                float3 color = baseTint.rgb * 0.45 + rimTint * rimSpec + mainLight.color * spec + _BioRimColor.rgb * pulseGlow;
                color = min(color, float3(1.55, 1.55, 1.55));

                // Centro ultra-translucido para que se vean con nitidez las zonas y nodos internos
                float alpha = saturate(baseTint.a * 0.35 + fresnel * 0.58 + spec * 0.15 + pulseGlow * 0.25);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
