Shader "Primordia/ZoneArenaFloor"
{
    Properties
    {
        _BaseMap ("Substrate Texture", 2D) = "white" {}
        _SafeColor ("Zone 1 Safe Color", Color) = (0.035, 0.082, 0.105, 1)
        _MidColor ("Zone 2 Mid Color", Color) = (0.045, 0.135, 0.120, 1)
        _ToxicColor ("Zone 3 Toxic Color", Color) = (0.205, 0.155, 0.045, 1)
        _RingColorSafe ("Zone 1/2 Ring Color", Color) = (0.098, 0.961, 0.847, 1)
        _RingColorToxic ("Zone 2/3 Ring Color", Color) = (0.769, 0.361, 0.149, 1)
        _Zone1Radius ("Zone 1 Radius", Float) = 10.5
        _Zone2Radius ("Zone 2 Radius", Float) = 18.5
        _MaxRadius ("Max Arena Radius", Float) = 28.5
        _ResistanceFactor ("Resistance Factor", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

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
                float4 _MidColor;
                float4 _ToxicColor;
                float4 _RingColorSafe;
                float4 _RingColorToxic;
                float _Zone1Radius;
                float _Zone2Radius;
                float _MaxRadius;
                float _ResistanceFactor;
            CBUFFER_END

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
                float r = length(IN.positionOS.xz);

                float midBlend = smoothstep(_Zone1Radius - 1.4, _Zone1Radius + 1.4, r);
                float toxicBlend = smoothstep(_Zone2Radius - 1.4, _Zone2Radius + 1.4, r);

                // Al aumentar Resistencia Extremofila se atenua levemente la turbidez acida sin borrar la zona
                float3 toxicCol = lerp(_ToxicColor.rgb, _MidColor.rgb * 1.1, _ResistanceFactor * 0.35);

                float3 zoneCol = lerp(_SafeColor.rgb, _MidColor.rgb, midBlend);
                zoneCol = lerp(zoneCol, toxicCol, toxicBlend);

                // Textura de laboratorio / rayaduras modulada sobre la zona
                float texShade = 0.65 + 0.70 * dot(tex.rgb, float3(0.33, 0.34, 0.33));
                float3 col = zoneCol * texShade;

                // Iluminacion direccional suave
                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(normalize(IN.normalWS), normalize(mainLight.direction)));
                col *= (0.72 + 0.35 * ndotl);

                // Anillos concentricos finos delimitando Zona 1 -> Zona 2 -> Zona 3 Toxica
                float ring1 = exp(-pow((r - _Zone1Radius) * 9.5, 2.0));
                float ring2 = exp(-pow((r - _Zone2Radius) * 9.0, 2.0));

                // Vetillas ambar organicas suaves dentro de la Zona 3
                float2 wp = IN.positionOS.xz;
                float vein = sin(wp.x * 0.45 + cos(wp.y * 0.52 + _Time.y * 0.25)) * 0.5 + 0.5;
                float toxicVein = smoothstep(0.60, 0.96, vein) * toxicBlend * (1.0 - _ResistanceFactor * 0.35);

                col += _RingColorSafe.rgb * (ring1 * 0.55);
                col += _RingColorToxic.rgb * (ring2 * 0.65 + toxicVein * 0.28);

                col = min(col, float3(1.4, 1.4, 1.4));
                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
