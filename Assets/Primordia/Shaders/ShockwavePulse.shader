Shader "Primordia/ShockwavePulse"
{
    Properties
    {
        _Color ("Wave Color", Color) = (0.098, 0.961, 0.847, 1.0)
        _Alpha ("Global Alpha", Range(0, 1)) = 1.0
        _MaxHdr ("Max HDR Cap", Float) = 1.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+5"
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
                float4 _Color;
                float _Alpha;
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
                if (r > 1.0)
                    discard;

                float ang = atan2(p.y, p.x);
                float shimmer = 0.86 + 0.14 * sin(ang * 12.0 + _Time.y * 4.5);

                // Degradado radial suave: centro muy tenue, cresta fina eterea y anillo secundario
                float innerHaze = smoothstep(0.32, 0.90, r) * 0.12;
                float leadingRim = exp(-pow((r - 0.90) * 26.0, 2.0)) * 0.78;
                float trailingRim = exp(-pow((r - 0.72) * 18.0, 2.0)) * 0.24;
                float outerFade = smoothstep(1.0, 0.94, r);

                float energy = (innerHaze + leadingRim + trailingRim) * shimmer * outerFade;
                float alpha = saturate(energy * _Alpha);
                float3 rgb = min(_Color.rgb * (0.95 + leadingRim * 0.55), float3(_MaxHdr, _MaxHdr, _MaxHdr));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
