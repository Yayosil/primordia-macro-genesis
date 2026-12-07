Shader "Primordia/LeviathanOrganicArea"
{
    Properties
    {
        _CoreColor ("Bioelectric Core", Color) = (1.0, 0.28, 0.85, 1.0)
        _VeinColor ("Tendril Vein", Color) = (0.35, 0.96, 1.0, 1.0)
        _ChargeProgress ("Charge Progress", Range(0, 1)) = 0.0
        _DetonateFlash ("Detonate Flash", Range(0, 1)) = 0.0
        _Alpha ("Master Alpha", Range(0, 1)) = 0.0
        _Seed ("Organic Seed", Float) = 0.0
        _MaxHdr ("Max HDR Cap", Float) = 1.65
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+4"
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
                float4 _CoreColor;
                float4 _VeinColor;
                float _ChargeProgress;
                float _DetonateFlash;
                float _Alpha;
                float _Seed;
                float _MaxHdr;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 hash22(float2 p)
            {
                float3 a = frac(p.xyx * float3(123.34, 234.34, 345.65));
                a += dot(a, a + 34.45);
                return frac(float2(a.x * a.y, a.y * a.z));
            }

            float noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    v += amp * noise2(p);
                    p = mul(rot, p) * 2.06 + float2(1.7, 9.2);
                    amp *= 0.5;
                }
                return v;
            }

            float voronoiEdge(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float md1 = 8.0;
                float md2 = 8.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = hash22(n + g);
                        o = 0.5 + 0.42 * sin(_Time.y * 1.85 + 6.2831 * o);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md1)
                        {
                            md2 = md1;
                            md1 = d;
                        }
                        else if (d < md2)
                        {
                            md2 = d;
                        }
                    }
                }
                return sqrt(md2) - sqrt(md1);
            }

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
                float t = _Time.y + _Seed * 3.17;

                // Rotacion diferencial fluida para evitar simetria circular rigida
                float ang = atan2(p.y, p.x);
                float swirl = 0.55 * (1.0 - saturate(r)) * (0.6 + _ChargeProgress * 1.8);
                float2 sp = float2(
                    p.x * cos(swirl) - p.y * sin(swirl),
                    p.x * sin(swirl) + p.y * cos(swirl)
                );

                float n1 = fbm(sp * 2.6 + float2(t * 0.36, -t * 0.28));
                float n2 = fbm(sp * 5.2 - float2(t * 0.64, t * 0.44));

                // Frontera amiboide organica alineada exactamente al radio de dano (0.82 * areaRadius)
                float organicR = r * 1.16
                    + (n1 - 0.5) * 0.34
                    + (n2 - 0.5) * 0.16
                    + sin(ang * 3.0 + n1 * 4.2 + t * 1.1) * 0.045;

                if (organicR > 0.99)
                    discard;

                float aaR = max(0.015, fwidth(organicR) * 1.3);
                float bodyMask = 1.0 - smoothstep(0.18, 0.98 - aaR, organicR);
                float edgeWisps = smoothstep(0.45, 0.88, n1) * (1.0 - smoothstep(0.52, 0.98 - aaR, organicR));

                // Red Voronoi bioelectrica que palpita desde el nucleo hacia los bordes irregulares
                float vor = voronoiEdge(sp * (3.6 + _ChargeProgress * 1.6) + float2(n1, n2) * 0.72);
                float veins = pow(1.0 - saturate(vor * 3.4), 2.15) * (0.45 + 0.55 * n2);
                float pulseWave = 0.5 + 0.5 * sin(organicR * 12.0 - t * (3.6 + _ChargeProgress * 5.4) + n1 * 3.5);

                float chargeGlow = lerp(0.25, 1.0, _ChargeProgress) * (0.72 + 0.28 * pulseWave);
                float detonateBoost = _DetonateFlash * (1.45 * bodyMask + 0.95 * veins);

                float cloudDensity = (bodyMask * (0.28 + 0.52 * n1) + edgeWisps * 0.42) * chargeGlow;
                float filamentGlow = veins * bodyMask * (0.45 + 1.15 * _ChargeProgress + _DetonateFlash * 1.5);

                float3 col = lerp(_CoreColor.rgb, _VeinColor.rgb, saturate(veins * 1.15 + n2 * 0.35));
                col = col * (0.75 + filamentGlow * 0.95 + detonateBoost);
                col = min(col, float3(_MaxHdr, _MaxHdr, _MaxHdr));

                float alpha = saturate((cloudDensity * 0.72 + filamentGlow * 0.65 + detonateBoost * 0.55) * _Alpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
