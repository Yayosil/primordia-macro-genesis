Shader "Primordia/PuddleWater"
{
    Properties
    {
        _ToxicWaterColor ("Toxic Water", Color) = (0.14, 0.20, 0.12, 0.86)
        _ClearWaterColor ("Pure Turquoise Water", Color) = (0.055, 0.26, 0.31, 0.82)
        _ToxicZoneTint ("Outer Toxic Amber Tint", Color) = (0.42, 0.28, 0.08, 0.90)
        _AlgaeGlowColor ("Algae Bioluminescence", Color) = (0.20, 0.82, 0.48, 1.0)
        _RingColorSafe ("Zone 1/2 Ring", Color) = (0.098, 0.961, 0.847, 1.0)
        _RingColorToxic ("Zone 2/3 Ring", Color) = (0.769, 0.361, 0.149, 1.0)
        _Purity ("Purity Factor", Range(0, 1)) = 0.35
        _Symbiosis ("Symbiosis Factor", Range(0, 2)) = 0.25
        _Zone1Radius ("Zone 1 Radius", Float) = 14.0
        _Zone2Radius ("Zone 2 Radius", Float) = 25.5
        _MaxRadius ("Max Puddle Radius", Float) = 36.0
        _ResistanceFactor ("Resistance Factor", Range(0, 1)) = 0.0
        _PulseOrigin ("Pulse World Origin", Vector) = (0, 0, 0, 0)
        _PulseProgress ("Pulse Progress", Float) = -1.0
        _PulseRadius ("Pulse Max Radius", Float) = 18.0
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
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ToxicWaterColor;
                float4 _ClearWaterColor;
                float4 _ToxicZoneTint;
                float4 _AlgaeGlowColor;
                float4 _RingColorSafe;
                float4 _RingColorToxic;
                float _Purity;
                float _Symbiosis;
                float _Zone1Radius;
                float _Zone2Radius;
                float _MaxRadius;
                float _ResistanceFactor;
                float4 _PulseOrigin;
                float _PulseProgress;
                float _PulseRadius;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                float t = _Time.y;

                float r = length(pos.xz);
                float ripple = sin(pos.x * 0.55 + t * 0.9) * cos(pos.z * 0.62 - t * 0.8) * 0.025;
                pos.y += ripple;

                OUT.positionOS = pos;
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
                float t = _Time.y * 0.7;
                float nx = cos(IN.positionOS.x * 0.7 + t) * 0.045 + cos(IN.positionOS.z * 1.4 - t * 1.1) * 0.025;
                float nz = sin(IN.positionOS.z * 0.75 - t * 0.8) * 0.045 + sin(IN.positionOS.x * 1.3 + t * 0.9) * 0.025;
                float3 N = normalize(float3(nx, 1.0, nz));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);
                float spec = pow(saturate(dot(N, H)), 110.0) * 0.45;

                // Tres zonas radiales en el charco: Centro seguro -> Medio denso -> Perimetro toxico ambar
                float r = length(IN.positionOS.xz);
                float midBlend = smoothstep(_Zone1Radius - 1.6, _Zone1Radius + 1.6, r);
                float toxicBlend = smoothstep(_Zone2Radius - 1.6, _Zone2Radius + 1.6, r);

                float4 baseCenter = lerp(_ToxicWaterColor, _ClearWaterColor, _Purity);
                float4 zoneWater = lerp(baseCenter, lerp(baseCenter, _AlgaeGlowColor * 0.35, 0.35), midBlend);
                float4 outerAmber = lerp(_ToxicZoneTint, baseCenter, _ResistanceFactor * 0.35);
                zoneWater = lerp(zoneWater, outerAmber, toxicBlend);

                // Vetillas organicas contenidas sin quemar a blanco
                float2 wp = IN.positionOS.xz;
                float w1 = sin(wp.x * 0.25 + wp.y * 0.18 + t * 0.32);
                float w2 = sin(wp.x * -0.34 + wp.y * 0.41 - t * 0.24 + w1 * 1.1);
                float algaeMask = smoothstep(0.55, 0.96, w2 * 0.5 + 0.5) * 0.22 * (1.0 - toxicBlend * 0.7);

                // Anillos de delimitacion de zonas
                float ring1 = exp(-pow((r - _Zone1Radius) * 3.8, 2.0));
                float ring2 = exp(-pow((r - _Zone2Radius) * 3.6, 2.0));

                float pulseGlow = 0.0;
                if (_PulseProgress >= 0.0 && _PulseProgress <= 1.0)
                {
                    float dist = distance(IN.positionWS, _PulseOrigin.xyz);
                    float front = _PulseProgress * _PulseRadius;
                    pulseGlow = exp(-pow((dist - front) * 0.55, 2.0)) * (1.0 - _PulseProgress * 0.75) * 1.45;
                }

                float edgeAlpha = smoothstep(_MaxRadius + 1.5, _MaxRadius - 2.2, r);

                float3 color = zoneWater.rgb * (0.68 + fresnel * 0.55);
                color += _AlgaeGlowColor.rgb * algaeMask * (0.45 + _Symbiosis * 0.25);
                color += _RingColorSafe.rgb * (ring1 * 0.42);
                color += _RingColorToxic.rgb * (ring2 * 0.50);
                color += mainLight.color * spec;
                color += _RingColorSafe.rgb * pulseGlow;

                color = min(color, float3(1.55, 1.55, 1.55));
                float alpha = saturate(zoneWater.a * edgeAlpha + fresnel * 0.22 + pulseGlow * 0.25);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
