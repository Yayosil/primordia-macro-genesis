Shader "Primordia/BioInteractiveRing"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.14, 0.96, 0.88, 1.0)
        _SecondaryColor ("Secondary Color", Color) = (0.06, 0.56, 0.62, 1.0)
        _Intensity ("Intensity", Float) = 1.45
        _PulseSpeed ("Pulse Speed", Float) = 2.2
        _AwakeFactor ("Awake Factor", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+15"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BioInteractiveRingForward"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _BaseColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _SecondaryColor)
                UNITY_DEFINE_INSTANCED_PROP(float,  _Intensity)
                UNITY_DEFINE_INSTANCED_PROP(float,  _PulseSpeed)
                UNITY_DEFINE_INSTANCED_PROP(float,  _AwakeFactor)
            UNITY_INSTANCING_BUFFER_END(Props)

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(hash21(i + float2(0.0, 1.0)), hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float fbm2(float2 p)
            {
                float s = vnoise(p) * 0.65;
                s += vnoise(p * 2.17 + float2(4.3, 1.9)) * 0.35;
                return s;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float4 baseCol = UNITY_ACCESS_INSTANCED_PROP(Props, _BaseColor);
                float4 secCol  = UNITY_ACCESS_INSTANCED_PROP(Props, _SecondaryColor);
                float intensity  = UNITY_ACCESS_INSTANCED_PROP(Props, _Intensity);
                float pulseSpeed = UNITY_ACCESS_INSTANCED_PROP(Props, _PulseSpeed);
                float awakeFac   = UNITY_ACCESS_INSTANCED_PROP(Props, _AwakeFactor);

                float ang = IN.uv.x * 6.28318530718;
                float v = IN.uv.y; // 0 = inner edge, 1 = outer edge
                float t = _Time.y;

                // Seamless polar noise coordinates (zero seam at u=0/1)
                float cA = cos(ang);
                float sA = sin(ang);
                float2 pCW = float2(
                    cA * cos(t * 0.32) - sA * sin(t * 0.32),
                    cA * sin(t * 0.32) + sA * cos(t * 0.32));
                float2 pCCW = float2(
                    cA * cos(-t * 0.48) - sA * sin(-t * 0.48),
                    cA * sin(-t * 0.48) + sA * cos(-t * 0.48));

                float nWarp = fbm2(pCW * 2.6 + float2(t * 0.14, -t * 0.09)) - 0.5;
                float nFilA = fbm2(pCW * 5.4 + float2(1.7, 3.1));
                float nFilB = fbm2(pCCW * 6.8 + float2(-2.9, 4.4));

                // Soft radial envelope guaranteeing zero hard borders at v=0 or v=1
                float edgeMask = smoothstep(0.0, 0.16, v) * (1.0 - smoothstep(0.84, 1.0, v));

                // Primary thin glowing core near v=0.64 with subtle organic undulation
                float coreCenter = 0.64 + nWarp * 0.055;
                float dCore = v - coreCenter;
                float coreSharp = exp(-(dCore * dCore) / 0.00145);
                float coreSoft  = exp(-(dCore * dCore) / 0.0185) * 0.58;

                // Wide hazy ambient mist halo around the primary ring
                float haloWide = exp(-((v - 0.58) * (v - 0.58)) / 0.075) * 0.28;

                // Secondary delicate concentric filament rotating opposite direction near v=0.44
                float secCenter = 0.44 - nWarp * 0.048 + sin(ang * 3.0 - t * 1.1) * 0.016;
                float dSec = v - secCenter;
                float secRing = exp(-(dSec * dSec) / 0.0019) * (0.38 + 0.55 * nFilB);

                // Counter-rotating energy wisps hugging the ring band
                float wispBand = exp(-((v - 0.56) * (v - 0.56)) / 0.022);
                float wisps = (smoothstep(0.42, 0.82, nFilA) * 0.55 + smoothstep(0.46, 0.84, nFilB) * 0.45) * wispBand;

                // Soft breathing pulse
                float pulse = 0.84 + 0.16 * sin(t * pulseSpeed);
                float energy = (coreSharp * (0.90 + 0.25 * nFilA) + coreSoft + haloWide + secRing + wisps * 0.62) * edgeMask * pulse;
                energy *= lerp(1.0, 1.24, awakeFac);

                float3 colMix = lerp(secCol.rgb, baseCol.rgb, saturate(coreSharp * 0.95 + coreSoft * 0.55 + secRing * 0.65));
                // Hot delicate white-tinted crest right inside the thinnest core
                colMix += baseCol.rgb * coreSharp * 0.55;
                colMix *= intensity;

                float alpha = saturate(energy * baseCol.a);
                // Attenuate slightly with scene exponential fog so far rings sit inside the atmosphere
                float fogMix = saturate(1.0 - IN.fogFactor);
                colMix *= lerp(1.0, 0.22, fogMix);
                alpha *= lerp(1.0, 0.35, fogMix);

                return half4(colMix, alpha);
            }
            ENDHLSL
        }
    }
}
