Shader "Primordia/SoftParticle"
{
    Properties
    {
        _BaseMap ("Radial Glow Texture", 2D) = "white" {}
        _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _HdrScale ("HDR Multiplier", Range(0.2, 2.2)) = 1.2
        _MaxHdr ("Max RGB Cap", Range(0.5, 2.5)) = 1.75
        _Softness ("Edge Falloff", Range(1.5, 8.0)) = 3.8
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                float  fogFactor  : TEXCOORD1;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _HdrScale;
                float _MaxHdr;
                float _Softness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);

                // Caida gaussiana analitica suavizada con AA por derivadas (cero bordes cuadrados o banding)
                float2 centered = IN.uv * 2.0 - 1.0;
                float d = length(centered);
                float dAa = max(0.015, fwidth(d) * 1.4);
                float radialMask = exp(-d * d * _Softness) * smoothstep(1.0, 0.68 - dAa, d);

                float4 col = tex * _BaseColor * IN.color;
                float alpha = saturate(col.a * radialMask);
                if (alpha <= 0.002)
                    discard;

                float3 rgb = min(col.rgb * _HdrScale, float3(_MaxHdr, _MaxHdr, _MaxHdr));
                rgb = MixFog(rgb, IN.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
