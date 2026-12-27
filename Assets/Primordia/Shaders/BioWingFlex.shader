Shader "Primordia/BioWingFlex"
{
    Properties
    {
        _BaseMap ("Albedo (Tripo)", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.0
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _Metallic ("Metallic Multiplier", Range(0, 1)) = 1.0
        _Smoothness ("Smoothness Multiplier", Range(0, 1)) = 1.0
        _EmissionMap ("Emission Mask", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Base Color", Color) = (0.35, 1.45, 1.38, 1)

        _WingRootPosOS ("Wing Root Pos OS (xyz) & InvSpan (w)", Vector) = (0, 0, 0, 1)
        _WingAxisOS ("Wing Span Axis OS (root->tip)", Vector) = (1, 0, 0, 0)
        _WingUpOS ("Wing Dorsal Up OS", Vector) = (0, 1, 0, 0)
        _WingChordOS ("Wing Chord Axis OS (leading->trailing)", Vector) = (0, 0, -1, 0)
        _FlexAmount ("Flap Whip Flex", Float) = 0.0
        _FlapPhase ("Flap Phase", Float) = 0.0
        _GlideFlutter ("Glide Flutter 0-1", Range(0, 1)) = 0.0
        _SweepBack ("Sweep Back 0-1", Range(0, 1)) = 0.0
        _VeinTint ("Branch Vein Tint", Color) = (0.18, 0.96, 0.86, 1)
        _VeinPulse ("Vein Pulse Gain", Float) = 1.6
        _ApexAmount ("Apex Silver/Gold Amount", Range(0, 1)) = 0.0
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

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _Metallic;
                half   _Smoothness;
                half4  _EmissionColor;
                float4 _WingRootPosOS;
                float4 _WingAxisOS;
                float4 _WingUpOS;
                float4 _WingChordOS;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float,  _FlexAmount)
                UNITY_DEFINE_INSTANCED_PROP(float,  _FlapPhase)
                UNITY_DEFINE_INSTANCED_PROP(float,  _GlideFlutter)
                UNITY_DEFINE_INSTANCED_PROP(float,  _SweepBack)
                UNITY_DEFINE_INSTANCED_PROP(float4, _VeinTint)
                UNITY_DEFINE_INSTANCED_PROP(float,  _VeinPulse)
                UNITY_DEFINE_INSTANCED_PROP(float,  _ApexAmount)
            UNITY_INSTANCING_BUFFER_END(Props)

            float4 _PrimordiaWorldCenter;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 tangentWS   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                float  spanT       : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                float  chordT      : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float flexAmt = UNITY_ACCESS_INSTANCED_PROP(Props, _FlexAmount);
                float flapPhase = UNITY_ACCESS_INSTANCED_PROP(Props, _FlapPhase);
                float glideFlutter = UNITY_ACCESS_INSTANCED_PROP(Props, _GlideFlutter);
                float sweepBack = UNITY_ACCESS_INSTANCED_PROP(Props, _SweepBack);

                float3 rel = IN.positionOS.xyz - _WingRootPosOS.xyz;
                float invSpan = max(0.001, _WingRootPosOS.w);
                float3 axisDir = normalize(_WingAxisOS.xyz + float3(1e-5, 0, 0));
                float3 upDir = normalize(_WingUpOS.xyz + float3(0, 1e-5, 0));
                float3 chordDir = normalize(_WingChordOS.xyz + float3(0, 0, -1e-5));

                float spanT = saturate(dot(rel, axisDir) * invSpan);
                float flexMask = pow(spanT, 1.6);

                // Retraso de fase desde la raiz hacia la punta (efecto latigo/organico) + leve arqueo
                float whip = sin(flapPhase - spanT * 1.55) * flexAmt * flexMask;
                float archDrop = -0.08 * abs(flexAmt) * flexMask;

                // Ondulacion aerodinamica sutil en el borde posterior al planear
                float chordSigned = dot(rel, chordDir) * invSpan;
                float chordT = saturate(chordSigned + 0.5);
                float flutter = sin(_Time.y * 10.5 - spanT * 4.8 + chordT * 2.8)
                                * (0.048 * glideFlutter * flexMask * (0.35 + 0.65 * chordT));

                // Barrido organico hacia atras en planeo o pliegue
                float sweep = sweepBack * flexMask * (0.28 / invSpan);

                float3 displacedOS = IN.positionOS.xyz
                    + upDir * (whip + archDrop + flutter)
                    + chordDir * sweep;

                float3 posWS = TransformObjectToWorld(displacedOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                float sign = IN.tangentOS.w * GetOddNegativeScale();

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.spanT = spanT;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                OUT.chordT = chordT;
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                float rawLum = dot(baseSample.rgb, float3(0.299, 0.587, 0.114));

                half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half metallic = saturate(mg.r * _Metallic);
                half smoothness = saturate(max(0.24h, mg.a * _Smoothness));

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 Nbase = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = normalize(cross(Nbase, T) * IN.tangentWS.w);
                float3 N = normalize(T * normalTS.x + B * normalTS.y + Nbase * normalTS.z);
                if (!isFrontFace) N = -N;

                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                float ndotl = saturate(dot(N, L));
                float ndotv = saturate(dot(N, V));
                float3 H = normalize(L + V);
                float ndoth = saturate(dot(N, H));

                float4 veinTint = UNITY_ACCESS_INSTANCED_PROP(Props, _VeinTint);
                float veinPulse = UNITY_ACCESS_INSTANCED_PROP(Props, _VeinPulse);
                float apexAmt = saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _ApexAmount));

                // FIX 3 — Alas en Forma Apice: conservar membrana oscura original de Tripo + plata bruñida solo en borde de ataque y articulacion
                float apexArmorZone = 0.0;
                if (apexAmt > 0.001)
                {
                    apexArmorZone = saturate(max(smoothstep(0.45, 0.82, mg.r), max(smoothstep(0.68, 0.92, 1.0 - IN.chordT), (1.0 - smoothstep(0.0, 0.20, IN.spanT)) * smoothstep(0.35, 0.75, 1.0 - IN.chordT))));
                    float shade = saturate(pow(saturate(rawLum * 1.45 + 0.16), 0.80));
                    half3 armorCol = lerp(half3(0.54h, 0.58h, 0.66h), half3(0.88h, 0.92h, 0.97h), (half)shade);
                    albedo = lerp(albedo, armorCol, (half)(apexArmorZone * 0.85 * apexAmt));
                    metallic = lerp(metallic, 0.90h, (half)(apexArmorZone * apexAmt));
                    smoothness = lerp(smoothness, 0.86h, (half)(apexArmorZone * apexAmt));
                }

                // Aisla unicamente las finas lineas de venas luminosas (evita manchas gruesas y elimina cian residual)
                half3 emMaskTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;
                float emPeak = max(emMaskTex.r, max(emMaskTex.g, emMaskTex.b));
                float sharpEm = smoothstep(0.30, 0.72, emPeak);
                float chromaCyan = max(0.0, min(baseSample.g, baseSample.b) - baseSample.r * 1.16);
                float sharpChroma = smoothstep(0.13, 0.32, chromaCyan) * smoothstep(0.24, 0.58, max(baseSample.g, baseSample.b));
                float veinMask = max(sharpEm, sharpChroma);

                // Retintar pigmento cian bajo las venas para Ambar/Verde/Oro puro
                float baseLum = dot(albedo, float3(0.299, 0.587, 0.114));
                albedo = lerp(albedo, baseLum * veinTint.rgb * 0.50, veinMask * 0.88);
                half3 diffuseCol = albedo * (1.0h - metallic * 0.72h);
                half3 specCol = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
                float specPow = exp2(10.0 * smoothness + 1.0);
                float specNorm = (specPow + 2.0) * 0.045;
                half3 specular = specCol * pow(ndoth, specPow) * specNorm * ndotl * mainLight.color * atten;

                float hemi = N.y * 0.5 + 0.5;
                half3 ambient = max(lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, hemi) * 1.55h, half3(0.14h, 0.16h, 0.18h));
                half3 baseRim = veinTint.rgb * pow(1.0 - ndotv, 3.4) * (0.20 + 0.14 * IN.spanT);
                half3 apexRim = lerp(half3(0.86h, 0.90h, 0.98h), (half3)veinTint.rgb, 0.52h) * pow(1.0 - ndotv, 3.4) * (0.24 + 0.14 * IN.spanT);
                half3 rim = lerp(baseRim, apexRim, (half)apexAmt);

                half3 color = diffuseCol * (ambient + mainLight.color * (ndotl * atten * 0.94 + 0.14)) + specular + rim;

                // Reflexion metalica estrictamente en la columna/articulacion plateada
                if (apexAmt > 0.001)
                {
                    float3 R = reflect(-V, N);
                    half3 envSky = lerp(half3(0.22h, 0.26h, 0.32h), half3(0.78h, 0.88h, 0.99h), (half)saturate(R.y * 0.5 + 0.5));
                    envSky += half3(0.30h, 0.24h, 0.12h) * (half)exp(-abs(R.y) * 5.2);
                    float fresnel = pow(1.0 - ndotv, 4.0);
                    half3 envSpec = specCol * envSky * (half)(lerp(0.34, 1.15, fresnel) * (0.45 + 0.55 * smoothness));
                    color += envSpec * ((half)apexArmorZone * metallic * (half)apexAmt);
                }

                // Emision pura por rama (sin doble multiplicacion por _EmissionColor)
                float wave = 0.88 + 0.12 * sin(_Time.y * 3.1 - IN.spanT * 3.4);
                color += veinTint.rgb * (veinMask * veinPulse * wave);

                color = MixFog(color, IN.fogFactor);

                if (_PrimordiaWorldCenter.z > 0.5)
                {
                    float playerDist = length(IN.positionWS.xz - _PrimordiaWorldCenter.xy);
                    float outerFog = saturate(smoothstep(74.0, 168.0, playerDist));
                    float3 horizonFogCol = dot(unity_FogColor.rgb, 1.0) > 0.02 ? unity_FogColor.rgb : float3(0.18, 0.38, 0.42);
                    color = lerp(color, horizonFogCol, outerFog);
                }

                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
