Shader "Primordia/MycelialVein"
{
    Properties
    {
        _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _HdrScale ("Glow Scale", Range(0.2, 3.0)) = 1.25
        _MaxHdr ("Max HDR Cap", Range(0.5, 2.5)) = 1.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-30"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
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

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _HdrScale;
                float _MaxHdr;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Smooth soft-feathered cross-section along uv.y (zero circle/bubble ring artifacts)
                float crossSin = sin(saturate(IN.uv.y) * 3.14159265);
                float bodyMask = pow(max(0.0, crossSin), 1.35);
                float coreMask = pow(max(0.0, crossSin), 3.4);

                // Taper ends softly so branches melt naturally into earth and nodes
                float endFade = smoothstep(0.0, 0.06, IN.uv.x) * smoothstep(1.0, 0.94, IN.uv.x);

                // Gentle organic bioluminescent wave traveling along the filament
                float wave = 0.80 + 0.24 * sin(IN.uv.x * 16.0 - _Time.y * 2.8);

                float3 col = IN.color.rgb * _BaseColor.rgb * (_HdrScale * wave + coreMask * 0.55);
                col = min(col, _MaxHdr);
                col = MixFog(col, IN.fogFactor);

                float alpha = saturate(IN.color.a * _BaseColor.a * (bodyMask * 0.82 + coreMask * 0.35) * endFade);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
