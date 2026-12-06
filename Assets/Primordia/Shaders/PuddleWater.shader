Shader "Primordia/PuddleWater"
{
    Properties
    {
        _ToxicWaterColor ("Toxic Water", Color) = (0.227, 0.302, 0.176, 0.86)
        _ClearWaterColor ("Pure Turquoise Water", Color) = (0.110, 0.659, 0.722, 0.72)
        _AlgaeGlowColor ("Algae Bioluminescence", Color) = (0.337, 1.0, 0.624, 1.0)
        _Purity ("Purity Factor", Range(0, 1)) = 0.0
        _Symbiosis ("Symbiosis Factor", Range(0, 2)) = 0.3
        _PulseOrigin ("Pulse World Origin", Vector) = (0, 0, 0, 0)
        _PulseProgress ("Pulse Progress", Float) = -1.0
        _PulseRadius ("Pulse Max Radius", Float) = 16.0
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
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ToxicWaterColor;
                float4 _ClearWaterColor;
                float4 _AlgaeGlowColor;
                float _Purity;
                float _Symbiosis;
                float4 _PulseOrigin;
                float _PulseProgress;
                float _PulseRadius;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                float t = _Time.y;

                // Gentle stagnant ripple micro-displacement
                float r = length(pos.xz);
                float ripple = sin(pos.x * 1.3 + t * 1.1) * cos(pos.z * 1.5 - t * 0.9) * 0.025;
                ripple += sin(r * 2.2 - t * 1.4) * 0.015;
                pos.y += ripple;

                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * 0.85;
                // Analytic wave normal for glassy puddle reflections
                float nx = cos(IN.positionWS.x * 1.1 + t) * 0.06 + cos(IN.positionWS.z * 2.3 - t * 1.3) * 0.035;
                float nz = sin(IN.positionWS.z * 1.2 - t * 0.9) * 0.06 + sin(IN.positionWS.x * 2.1 + t * 1.1) * 0.035;
                float3 N = normalize(float3(nx, 1.0, nz));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);
                float spec = pow(saturate(dot(N, H)), 96.0) * (1.2 + _Purity * 0.8);

                float4 waterCol = lerp(_ToxicWaterColor, _ClearWaterColor, _Purity);

                // Patron organico rotado multi-octava sin cuadricula repetitiva
                float2 centered = IN.uv - 0.5;
                float distCenter = length(centered) * 2.0;
                float2 wp = IN.positionWS.xz;
                float w1 = sin(wp.x * 0.42 + wp.y * 0.31 + t * 0.35);
                float w2 = sin(wp.x * -0.58 + wp.y * 0.67 - t * 0.28 + w1 * 1.2);
                float w3 = sin(wp.x * 0.95 + wp.y * -0.82 + t * 0.42 + w2 * 0.9);
                float bioVein = saturate((w2 * 0.5 + w3 * 0.5) * 0.5 + 0.35);
                float algaeMask = smoothstep(0.58, 0.96, bioVein) * (0.14 + _Purity * 0.36);

                // Anillo sutil bioluminiscente cerca de la orilla de hormigon y placa central
                float edgeBand = exp(-pow((distCenter - 0.68) * 3.8, 2.0)) * (0.18 + _Symbiosis * 0.25);

                // Expanding shockwave pulse in puddle water
                float pulseGlow = 0.0;
                if (_PulseProgress >= 0.0 && _PulseProgress <= 1.0)
                {
                    float dist = distance(IN.positionWS, _PulseOrigin.xyz);
                    float front = _PulseProgress * _PulseRadius;
                    pulseGlow = exp(-pow((dist - front) * 0.55, 2.0)) * (1.0 - _PulseProgress * 0.7) * 4.0;
                }

                // Soft ragged shoreline falloff
                float edgeAlpha = smoothstep(1.0, 0.72, distCenter);

                float3 color = waterCol.rgb * (0.48 + fresnel * 0.82);
                color += _AlgaeGlowColor.rgb * (algaeMask + edgeBand) * (0.30 + _Symbiosis * 0.55);
                color += mainLight.color * spec;
                color += _AlgaeGlowColor.rgb * pulseGlow;

                float alpha = saturate(waterCol.a * edgeAlpha + fresnel * 0.38 + pulseGlow * 0.4);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
