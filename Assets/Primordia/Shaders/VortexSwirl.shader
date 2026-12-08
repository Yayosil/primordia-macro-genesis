Shader "Primordia/VortexSwirl"
{
    Properties
    {
        _PrimaryColor ("Primary Swirl Color", Color) = (0.30, 0.96, 1.0, 1.0)
        _SecondaryColor ("Secondary Swirl Color", Color) = (1.0, 0.38, 0.86, 1.0)
        _Progress ("Contract Progress", Range(0, 1)) = 0.0
        _Opacity ("Master Opacity", Range(0, 1)) = 0.85
        _SwirlSpeed ("Swirl Speed", Float) = 7.5
        _Arms ("Spiral Arms", Float) = 4.0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+6" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VortexSwirlForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _PrimaryColor;
                half4 _SecondaryColor;
                float _Progress;
                float _Opacity;
                float _SwirlSpeed;
                float _Arms;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = (IN.uv - 0.5) * 2.0;
                float dist = length(centered);
                if (dist > 1.0) discard;

                float angle = atan2(centered.y, centered.x);
                float phase = _Time.y * _SwirlSpeed + _Progress * 6.283185;

                // Espiral logaritmica implosionando hacia el centro + contra-espiral sutil
                float spiralPhase = angle * _Arms - dist * 9.5 + phase;
                float arms = pow(max(0.0, saturate(sin(spiralPhase) * 0.5 + 0.5)), 2.0);
                float counterPhase = angle * max(2.0, _Arms - 1.0) + dist * 6.5 - phase * 0.65;
                float counterArms = pow(max(0.0, saturate(sin(counterPhase) * 0.5 + 0.5)), 2.4);

                // Anillo fino exterior que contrae hacia el centro conforme avanza _Progress
                float contractRadius = lerp(0.84, 0.14, _Progress);
                float ringMask = exp(-pow(abs(dist - contractRadius) * 15.0, 2.0));

                // Nucleo hueco y nitido para evitar mancha blanca y mantener al avatar visible
                float centerHole = smoothstep(0.14, 0.34, dist);
                float outerFade = 1.0 - smoothstep(0.74, 0.99, dist);
                float envelope = sin(saturate(_Progress) * 3.14159265);

                float intensity = (arms * 0.78 + counterArms * 0.42 + ringMask * 0.95) * centerHole * outerFade * max(0.32, envelope);
                float3 col = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, saturate(arms * 0.65 + counterArms * 0.35 + dist * 0.25));
                col = min(col * (1.02 + ringMask * 0.42 + arms * 0.22), float3(1.32, 1.32, 1.32));

                float alpha = min(0.82, saturate(intensity * _Opacity));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
