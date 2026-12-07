Shader "Primordia/ZoneArenaFloor"
{
    Properties
    {
        _BaseMap ("Substrate Texture", 2D) = "white" {}
        _SafeColor ("Zone 1 Safe Color", Color) = (0.042, 0.105, 0.135, 1)
        _CausticColor ("Caustics Color", Color) = (0.098, 0.880, 0.820, 1)
        _MidColor ("Zone 2 Mid Color", Color) = (0.045, 0.185, 0.140, 1)
        _ToxicAmber ("Zone 3 Amber Stain", Color) = (0.420, 0.310, 0.075, 1)
        _ToxicAcid ("Zone 3 Corrosive Rust", Color) = (0.580, 0.235, 0.085, 1)
        _Zone1Radius ("Zone 1 Radius", Float) = 10.5
        _Zone2Radius ("Zone 2 Radius", Float) = 18.5
        _LethalRadius ("Lethal Outer Radius", Float) = 26.0
        _MaxRadius ("Max Arena Radius", Float) = 62.0
        _ResistanceFactor ("Resistance Factor", Range(0, 1)) = 0.0
        _MasteryProgress ("Mastery Progress", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-100"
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _SafeColor;
                float4 _CausticColor;
                float4 _MidColor;
                float4 _ToxicAmber;
                float4 _ToxicAcid;
                float _Zone1Radius;
                float _Zone2Radius;
                float _LethalRadius;
                float _MaxRadius;
                float _ResistanceFactor;
                float _MasteryProgress;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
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

            float fbm3(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    sum += amp * vnoise(p);
                    p = p * 2.03 + float2(13.1, 7.7);
                    amp *= 0.5;
                }
                return sum;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                float2 wp = IN.positionOS.xz;
                float t = _Time.y;

                // Deformacion organica FBM (elimina anillos geometricos tipo radar 2D)
                float fbmWarp = fbm3(wp * 0.11 + float2(t * 0.035, -t * 0.028));
                float fbmDetail = fbm3(wp * 0.24 - float2(t * 0.05, t * 0.04));
                float rBase = length(wp);
                float rOrg = rBase + (fbmWarp - 0.5) * 5.2 + (fbmDetail - 0.5) * 2.1;

                float midBlend = smoothstep(_Zone1Radius - 2.6, _Zone1Radius + 2.8, rOrg);
                float toxicBlend = smoothstep(_Zone2Radius - 2.8, _Zone2Radius + 3.4, rOrg);
                float lethalBlend = smoothstep(_LethalRadius - 2.2, _LethalRadius + 4.8, rOrg);

                // Causticas liquidas animadas sutiles en zona central y media
                float2 cUv1 = wp * 0.26 + float2(t * 0.14, t * 0.09);
                float2 cUv2 = wp * 0.31 + float2(-t * 0.11, t * 0.16);
                float c1 = abs(sin(cUv1.x + fbm3(cUv1) * 3.2) * cos(cUv1.y + fbmDetail * 2.8));
                float c2 = abs(cos(cUv2.x * 1.2 - fbmDetail * 2.6) * sin(cUv2.y + fbmWarp * 2.4));
                float caustics = pow(saturate(1.0 - min(c1, c2)), 4.0) * (1.0 - toxicBlend * 0.85);

                // Mancha toxica ambar borboteante en periferia + borde de desecacion / radiacion UV exterior
                float bubbleField = fbm3(wp * 0.36 + float2(0.0, t * 0.18));
                float bubbleHighlight = smoothstep(0.54, 0.88, bubbleField) * toxicBlend * (1.0 - _ResistanceFactor * 0.35);
                float3 toxicBase = lerp(_ToxicAmber.rgb, _ToxicAcid.rgb, fbmDetail);
                toxicBase = lerp(toxicBase, _MidColor.rgb * 0.9, _ResistanceFactor * 0.28);

                float3 desiccationDry = lerp(float3(0.32, 0.06, 0.05), float3(0.58, 0.14, 0.08), fbmDetail);
                float uvShimmer = smoothstep(0.48, 0.88, fbm3(wp * 0.42 - float2(t * 0.22, t * 0.16)));

                float3 safeClear = lerp(_SafeColor.rgb, _SafeColor.rgb * float3(1.10, 1.32, 1.36), _MasteryProgress);
                float3 midClear = lerp(_MidColor.rgb, _MidColor.rgb * float3(1.08, 1.30, 1.24), _MasteryProgress);
                float3 zoneCol = lerp(safeClear, midClear, midBlend);
                zoneCol = lerp(zoneCol, toxicBase, toxicBlend);
                zoneCol = lerp(zoneCol, desiccationDry, lethalBlend);

                float texShade = 0.72 + 0.56 * dot(tex.rgb, float3(0.33, 0.34, 0.33));
                float3 col = zoneCol * texShade;

                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(normalize(IN.normalWS), normalize(mainLight.direction)));
                col *= (0.76 + 0.30 * ndotl);

                col += _CausticColor.rgb * (caustics * lerp(0.24, 0.36, _MasteryProgress));
                col += _ToxicAcid.rgb * (bubbleHighlight * 0.36 * (1.0 - lethalBlend * 0.5));
                col += float3(0.86, 0.22, 0.12) * (uvShimmer * lethalBlend * 0.48);

                // Transparencia equilibrada y degradado continuo exterior (cero corte de skybox)
                float edgeFade = smoothstep(_MaxRadius + 0.5, _MaxRadius - 14.0, rBase);
                float alpha = saturate(lerp(0.62, 0.88, saturate(midBlend * 0.40 + toxicBlend * 0.55 + lethalBlend * 0.85)) * edgeFade);

                col = min(col, float3(1.38, 1.38, 1.38));
                col = MixFog(col, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
