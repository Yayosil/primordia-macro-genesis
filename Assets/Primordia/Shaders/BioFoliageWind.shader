Shader "Primordia/BioFoliageWind"
{
    Properties
    {
        _BaseColor ("Base Frond Color", Color) = (0.14, 0.28, 0.17, 1)
        _TipColor ("Tip Frond Color", Color) = (0.28, 0.46, 0.26, 1)
        _GlowColor ("Micro Bio Tip Glow", Color) = (0.16, 0.90, 0.78, 1)
        _GlowStrength ("Micro Bio Strength", Range(0, 0.8)) = 0.16
        _WindSpeed ("Wind Speed", Range(0.2, 4.0)) = 1.45
        _WindStrength ("Wind Strength", Range(0, 0.35)) = 0.14
        _WindPhase ("Wind Phase", Float) = 0.0
        _Cutoff ("Alpha Clip Cutoff", Range(0.1, 0.9)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float _WindSpeed;
                float _WindStrength;
                float _Cutoff;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _BaseColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TipColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _GlowColor)
                UNITY_DEFINE_INSTANCED_PROP(float,  _WindPhase)
                UNITY_DEFINE_INSTANCED_PROP(float,  _GlowStrength)
            UNITY_INSTANCING_BUFFER_END(Props)

            float4 _PrimordiaBendActor0;
            float4 _PrimordiaHeightFogParams;
            float4 _PrimordiaWorldCenter;

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.23);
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

            // SDF analitico de fronda pinnada de helecho organico (cero bordes rectangulares)
            float EvalFernFrondAlpha(float2 uv, float frondVar, out float veinMask)
            {
                float v = saturate(uv.y);
                float swayCenter = sin(v * 3.14159 * 1.1 + frondVar * 6.2831) * 0.032 * v;
                float x = (uv.x - 0.5) * 2.0 - swayCenter; // -1..1
                float ax = abs(x);

                // Silueta envolvente puntiaguda (estrecha en tallo, ancha abajo-medio, aguda en punta)
                float baseTaper = smoothstep(0.01, 0.16, v);
                float tipTaper = pow(saturate(1.0 - v), 0.72);
                float envelope = 0.94 * baseTaper * tipTaper;

                // Nervadura central delgada
                float rachisWidth = lerp(0.036, 0.010, v);
                float rachis = 1.0 - smoothstep(rachisWidth * 0.65, rachisWidth * 1.25, ax);
                rachis *= smoothstep(0.0, 0.04, v) * (1.0 - smoothstep(0.96, 1.0, v));

                // 7-9 pares de pinnas nitidas y bien separadas (cero aliasing a distancia, silueta plumosa en primer plano)
                float pinnaFreq = lerp(6.8, 8.8, frondVar);
                float pCoord = v * pinnaFreq - ax * (1.85 + frondVar * 0.35) + frondVar * 0.25;
                float pCell = frac(pCoord);
                float pinnaDist = abs(pCell - 0.5) * 2.0; // 0 centro de hoja, 1 hueco

                // Ancho del foliolo decrece hacia el borde exterior y la punta
                float leafletSpan = max(0.02, envelope);
                float relOut = saturate(ax / leafletSpan);
                float leafletShape = sin(clamp(relOut, 0.0, 1.0) * 3.14159265);
                // Serrado secundario fino
                float serrate = 0.86 + 0.14 * sin(relOut * 21.0 + pCoord * 3.0);
                float pinnaHalfW = lerp(0.44, 0.16, relOut) * (0.26 + 0.74 * leafletShape) * serrate;

                // Huecos profundos y limpios entre pinnas (recorte organico real)
                float pinnaBody = 1.0 - smoothstep(pinnaHalfW - 0.08, pinnaHalfW + 0.04, pinnaDist);
                float insideEnv = 1.0 - smoothstep(envelope - 0.05, envelope + 0.02, ax);
                float leaflets = pinnaBody * insideEnv * smoothstep(0.08, 0.16, v);

                // Punta apical aguda (corona del helecho)
                float apex = (1.0 - smoothstep(0.0, max(0.025, (1.0 - v) * 0.88), ax)) * smoothstep(0.80, 0.90, v);

                float silhouette = max(max(rachis, leaflets), apex);
                float sideVein = (1.0 - smoothstep(0.04, 0.18, pinnaDist)) * insideEnv * smoothstep(0.12, 0.20, v);
                veinMask = saturate(rachis * 0.95 + sideVein * 0.45);
                return silhouette;
            }

            float3 ApplyWindAndBend(float3 posOS, float2 uv, float phase, out float3 posWS)
            {
                float bendMask = saturate(uv.y);
                bendMask *= bendMask;

                float3 baseWS = TransformObjectToWorld(posOS);
                float t = _Time.y * _WindSpeed + phase;
                float gust = sin(t + baseWS.x * 0.34 + baseWS.z * 0.27) * 0.72
                           + cos(t * 1.53 + baseWS.z * 0.49 - baseWS.x * 0.22) * 0.28;
                float side = sin(t * 0.87 + baseWS.z * 0.41 + phase * 1.7) * 0.55;

                float3 dispWS = float3(gust, -abs(gust) * 0.12, side) * (_WindStrength * bendMask);

                // Empuje suave al pasar el jugador (cero costo si esta lejos)
                if (_PrimordiaBendActor0.z > 0.1)
                {
                    float2 dXZ = baseWS.xz - _PrimordiaBendActor0.xy;
                    float rad = _PrimordiaBendActor0.z * 0.85;
                    float dSq = dot(dXZ, dXZ);
                    if (dSq < rad * rad && dSq > 0.0001)
                    {
                        float d = sqrt(dSq);
                        float push = (1.0 - d / rad) * _PrimordiaBendActor0.w * 0.55 * bendMask;
                        float2 dir = dXZ / d;
                        dispWS.xz += dir * push;
                        dispWS.y -= push * 0.35;
                    }
                }

                posWS = baseWS + dispWS;
                return posWS;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float phase = UNITY_ACCESS_INSTANCED_PROP(Props, _WindPhase);
                float3 posWS;
                ApplyWindAndBend(IN.positionOS.xyz, IN.uv, phase, posWS);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float veinMask;
                float alpha = EvalFernFrondAlpha(IN.uv, IN.color.r, veinMask);
                clip(alpha - _Cutoff);

                float4 baseCol = UNITY_ACCESS_INSTANCED_PROP(Props, _BaseColor);
                float4 tipCol  = UNITY_ACCESS_INSTANCED_PROP(Props, _TipColor);
                float4 glowCol = UNITY_ACCESS_INSTANCED_PROP(Props, _GlowColor);
                float glowStr  = UNITY_ACCESS_INSTANCED_PROP(Props, _GlowStrength);

                float v = saturate(IN.uv.y);
                float3 albedo = lerp(baseCol.rgb, tipCol.rgb, smoothstep(0.10, 0.88, v));
                albedo *= lerp(0.88, 1.16, IN.color.g); // leve variacion entre frondas de la misma mata
                albedo = lerp(albedo, albedo * 1.32, veinMask * 0.42);

                float3 N = normalize(isFrontFace ? IN.normalWS : -IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                float ndotl = saturate(dot(N, L) * 0.72 + 0.28);
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Canopy Gobo barato sin llamadas vnoise
                float2 wp = IN.positionWS.xz;
                float canopyGobo = 0.84 + 0.16 * sin(wp.x * 0.08 + wp.y * 0.06 + _Time.y * 0.05);

                // Auto-AO en la base de la roseta + translucidez lunar suave
                float rootAO = lerp(0.46, 1.06, smoothstep(0.0, 0.55, v));
                float hemi = N.y * 0.5 + 0.5;
                float3 amb = max(lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, hemi) * 1.75, float3(0.13, 0.19, 0.19)) * rootAO;
                float backLit = pow(saturate(dot(-L, V)), 2.4) * smoothstep(0.25, 0.95, v) * 0.42 * atten;

                float3 lit = albedo * (amb + mainLight.color * (ndotl * atten * canopyGobo + backLit));

                // Micro-bioluminiscencia contenida en puntas y nervadura central
                float bioMask = (smoothstep(0.62, 0.98, v) * 0.72 + veinMask * 0.40) * glowStr;
                lit += glowCol.rgb * bioMask;

                // Height Fog en hondonadas (igual que terreno, <= 0.22)
                float hfStrength = _PrimordiaHeightFogParams.w;
                if (hfStrength > 0.001)
                {
                    float hBelow = max(0.0, _PrimordiaHeightFogParams.x - IN.positionWS.y);
                    float heightFactor = smoothstep(0.0, 1.0, saturate(hBelow * _PrimordiaHeightFogParams.y));
                    float heightFog = min(0.22, heightFactor * _PrimordiaHeightFogParams.z);
                    float3 deepTealFog = lerp(float3(0.07, 0.22, 0.27), unity_FogColor.rgb, 0.36);
                    lit = lerp(lit, deepTealFog, heightFog);
                }

                lit = MixFog(lit, IN.fogFactor);

                bool chunkWorld = _PrimordiaWorldCenter.z > 0.5;
                if (chunkWorld)
                {
                    float playerDist = length(wp - _PrimordiaWorldCenter.xy);
                    float outerFog = saturate(smoothstep(74.0, 168.0, playerDist));
                    float3 horizonFogCol = dot(unity_FogColor.rgb, 1.0) > 0.02 ? unity_FogColor.rgb : float3(0.18, 0.38, 0.42);
                    lit = lerp(lit, horizonFogCol, outerFog);
                }

                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float _WindSpeed;
                float _WindStrength;
                float _Cutoff;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _BaseColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TipColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _GlowColor)
                UNITY_DEFINE_INSTANCED_PROP(float,  _WindPhase)
                UNITY_DEFINE_INSTANCED_PROP(float,  _GlowStrength)
            UNITY_INSTANCING_BUFFER_END(Props)

            float4 _PrimordiaBendActor0;

            float EvalFernFrondAlphaDepth(float2 uv, float frondVar)
            {
                float v = saturate(uv.y);
                float swayCenter = sin(v * 3.14159 * 1.1 + frondVar * 6.2831) * 0.032 * v;
                float x = (uv.x - 0.5) * 2.0 - swayCenter;
                float ax = abs(x);
                float baseTaper = smoothstep(0.01, 0.16, v);
                float tipTaper = pow(saturate(1.0 - v), 0.72);
                float envelope = 0.94 * baseTaper * tipTaper;
                float rachisWidth = lerp(0.036, 0.010, v);
                float rachis = 1.0 - smoothstep(rachisWidth * 0.65, rachisWidth * 1.25, ax);
                rachis *= smoothstep(0.0, 0.04, v) * (1.0 - smoothstep(0.96, 1.0, v));
                float pinnaFreq = lerp(6.8, 8.8, frondVar);
                float pCoord = v * pinnaFreq - ax * (1.85 + frondVar * 0.35) + frondVar * 0.25;
                float pinnaDist = abs(frac(pCoord) - 0.5) * 2.0;
                float leafletSpan = max(0.02, envelope);
                float relOut = saturate(ax / leafletSpan);
                float leafletShape = sin(clamp(relOut, 0.0, 1.0) * 3.14159265);
                float serrate = 0.86 + 0.14 * sin(relOut * 21.0 + pCoord * 3.0);
                float pinnaHalfW = lerp(0.44, 0.16, relOut) * (0.26 + 0.74 * leafletShape) * serrate;
                float pinnaBody = 1.0 - smoothstep(pinnaHalfW - 0.08, pinnaHalfW + 0.04, pinnaDist);
                float insideEnv = 1.0 - smoothstep(envelope - 0.05, envelope + 0.02, ax);
                float leaflets = pinnaBody * insideEnv * smoothstep(0.08, 0.16, v);
                float apex = (1.0 - smoothstep(0.0, max(0.025, (1.0 - v) * 0.88), ax)) * smoothstep(0.80, 0.90, v);
                return max(max(rachis, leaflets), apex);
            }

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float phase = UNITY_ACCESS_INSTANCED_PROP(Props, _WindPhase);
                float bendMask = saturate(IN.uv.y);
                bendMask *= bendMask;
                float3 baseWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WindSpeed + phase;
                float gust = sin(t + baseWS.x * 0.34 + baseWS.z * 0.27) * 0.72
                           + cos(t * 1.53 + baseWS.z * 0.49 - baseWS.x * 0.22) * 0.28;
                float side = sin(t * 0.87 + baseWS.z * 0.41 + phase * 1.7) * 0.55;
                float3 dispWS = float3(gust, -abs(gust) * 0.12, side) * (_WindStrength * bendMask);
                if (_PrimordiaBendActor0.z > 0.1)
                {
                    float2 dXZ = baseWS.xz - _PrimordiaBendActor0.xy;
                    float rad = _PrimordiaBendActor0.z * 0.85;
                    float dSq = dot(dXZ, dXZ);
                    if (dSq < rad * rad && dSq > 0.0001)
                    {
                        float d = sqrt(dSq);
                        float push = (1.0 - d / rad) * _PrimordiaBendActor0.w * 0.55 * bendMask;
                        dispWS.xz += (dXZ / d) * push;
                        dispWS.y -= push * 0.35;
                    }
                }
                OUT.positionCS = TransformWorldToHClip(baseWS + dispWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float alpha = EvalFernFrondAlphaDepth(IN.uv, IN.color.r);
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
