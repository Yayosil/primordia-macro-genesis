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
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+6" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha One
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

                // Espiral logaritmica implosionando hacia el centro
                float spiralPhase = angle * _Arms - dist * 9.5 + phase;
                float arms = pow(saturate(sin(spiralPhase) * 0.5 + 0.5), 1.65);

                // Anillo fino exterior que contrae hacia el centro conforme avanza _Progress
                float contractRadius = lerp(0.84, 0.08, _Progress);
                float ringMask = exp(-pow((dist - contractRadius) * 14.0, 2.0));

                // Atenuacion suave en el nucleo para no quemar a blanco ni tapar al avatar
                float centerHole = smoothstep(0.06, 0.22, dist);
                float outerFade = 1.0 - smoothstep(0.76, 1.0, dist);
                float envelope = sin(saturate(_Progress) * 3.14159265);

                float intensity = (arms * 0.85 + ringMask * 1.10) * centerHole * outerFade * max(0.35, envelope);
                float3 col = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, saturate(arms * 0.72 + dist * 0.30));
                col = min(col * (1.05 + ringMask * 0.55), float3(1.55, 1.55, 1.55));

                float alpha = saturate(intensity * _Opacity);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
