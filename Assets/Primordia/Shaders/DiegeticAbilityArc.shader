Shader "Primordia/DiegeticAbilityArc"
{
    Properties
    {
        _Color ("Active Arc Color", Color) = (0.12, 0.96, 0.72, 1.0)
        _TrackColor ("Background Track Color", Color) = (0.08, 0.20, 0.24, 0.45)
        _FillAmount ("Fill Amount", Range(0, 1)) = 1.0
        _ArcCenterDeg ("Arc Center Deg", Float) = 222.0
        _ArcHalfSpanDeg ("Arc Half Span Deg", Float) = 42.0
        _InnerRadius ("Inner Radius", Range(0.2, 0.95)) = 0.76
        _OuterRadius ("Outer Radius", Range(0.25, 1.0)) = 0.88
        _ReadyGlint ("Ready Glint", Range(0, 1)) = 0.0
        _Alpha ("Master Alpha", Range(0, 1)) = 0.85
        _MaxHdr ("Max HDR Cap", Float) = 1.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+6"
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
                float4 _TrackColor;
                float _FillAmount;
                float _ArcCenterDeg;
                float _ArcHalfSpanDeg;
                float _InnerRadius;
                float _OuterRadius;
                float _ReadyGlint;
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
                if (r > 0.99 || r < 0.25)
                    discard;

                float angDeg = degrees(atan2(p.y, p.x));
                float delta = angDeg - _ArcCenterDeg;
                delta = delta - 360.0 * round(delta / 360.0);

                float halfSpan = max(1.0, _ArcHalfSpanDeg);
                float uSpan = (delta + halfSpan) / (2.0 * halfSpan);
                if (uSpan < -0.05 || uSpan > 1.05)
                    discard;

                float spanAa = max(0.025, fwidth(uSpan) * 1.5);
                float arcMask = smoothstep(-spanAa, spanAa + 0.03, uSpan) * smoothstep(1.0 + spanAa, 0.97 - spanAa, uSpan);
                float endTaper = max(0.0, sin(saturate(uSpan) * 3.14159265));
                float midR = (_InnerRadius + _OuterRadius) * 0.5;
                float rAa = max(0.008, fwidth(r) * 1.35);
                float halfW = (_OuterRadius - _InnerRadius) * 0.5 * lerp(0.32, 1.0, pow(endTaper, 0.55)) + rAa;

                float bandDist = abs(r - midR) / max(0.004, halfW);
                float bandMask = exp(-bandDist * bandDist * 2.65) * arcMask;

                float fillEdge = smoothstep(_FillAmount + spanAa, _FillAmount - spanAa, uSpan) * step(0.005, _FillAmount);
                float flow = 0.86 + 0.14 * sin(uSpan * 18.0 - _Time.y * 4.5);
                float dTip = (uSpan - _FillAmount) * 18.0;
                float tipSpark = exp(-(dTip * dTip)) * step(0.02, _FillAmount) * (1.0 - step(0.985, _FillAmount));

                float glintPos = 1.0 - _ReadyGlint;
                float dGlint = (uSpan - glintPos) * 7.5;
                float glintSweep = exp(-(dGlint * dGlint)) * _ReadyGlint * 1.45;
                float glintFlash = _ReadyGlint * 0.55;

                float3 col = lerp(_TrackColor.rgb, _Color.rgb * flow, fillEdge);
                col += lerp(_Color.rgb, float3(1.0, 1.0, 1.0), 0.35) * (tipSpark * 0.65 + glintSweep + glintFlash);
                col = min(col, float3(_MaxHdr, _MaxHdr, _MaxHdr));

                float trackAlpha = 0.24 * bandMask;
                float fillAlpha = (0.85 * fillEdge + tipSpark * 0.55 + glintSweep * 0.85) * bandMask;
                float alpha = saturate(max(trackAlpha, fillAlpha) * _Alpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
