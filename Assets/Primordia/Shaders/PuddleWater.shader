Shader "Primordia/PuddleWater"
{
    Properties
    {
        _ToxicWaterColor ("Toxic Water", Color) = (0.06, 0.13, 0.14, 0.80)
        _ClearWaterColor ("Pure Turquoise Water", Color) = (0.03, 0.25, 0.35, 0.68)
        _ToxicZoneTint ("Outer Toxic Amber Stain", Color) = (0.44, 0.28, 0.06, 0.84)
        _ToxicAcidTint ("Outer Acid Rust", Color) = (0.52, 0.21, 0.08, 0.86)
        _AlgaeGlowColor ("Algae Bioluminescence", Color) = (0.18, 0.76, 0.44, 1.0)
        _CausticColor ("Water Caustics", Color) = (0.11, 0.72, 0.80, 1.0)
        _Purity ("Purity Factor", Range(0, 1)) = 0.35
        _Symbiosis ("Symbiosis Factor", Range(0, 2)) = 0.25
        _Zone1Radius ("Zone 1 Radius", Float) = 12.5
        _Zone2Radius ("Zone 2 Radius", Float) = 23.0
        _LethalRadius ("Lethal Outer Radius", Float) = 33.5
        _MaxRadius ("Max Puddle Radius", Float) = 112.0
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

            CBUFFER_START(UnityPerMaterial)
                float4 _ToxicWaterColor;
                float4 _ClearWaterColor;
                float4 _ToxicZoneTint;
                float4 _ToxicAcidTint;
                float4 _AlgaeGlowColor;
                float4 _CausticColor;
                float _Purity;
                float _Symbiosis;
                float _Zone1Radius;
                float _Zone2Radius;
                float _LethalRadius;
                float _MaxRadius;
                float _ResistanceFactor;
                float _MasteryProgress;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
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
                    p = p * 2.05 + float2(9.2, 17.4);
                    amp *= 0.5;
                }
                return sum;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                float t = _Time.y;
                float ripple = sin(pos.x * 0.55 + t * 0.9) * cos(pos.z * 0.62 - t * 0.8) * 0.03;
                pos.y += ripple;

                OUT.positionOS = pos;
                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float dripRipple(float2 wp, float2 center, float t, float period, out float2 grad)
            {
                float phase = frac(t / period);
                float radius = phase * 7.8;
                float2 delta = wp - center;
                float d = length(delta) + 0.001;
                float band = exp(-pow((d - radius) * 1.45, 2.0));
                float wave = sin((d - radius) * 7.5);
                float atten = (1.0 - phase) * (1.0 - phase) * band;
                grad = (delta / d) * (wave * atten * 0.22);
                return saturate(wave * 0.5 + 0.5) * atten;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * 0.72;
                float2 wp = IN.positionOS.xz;

                // Gotas periodicas cayendo desde el techo del laboratorio con ondas concentricas
                float2 g0, g1, g2, g3;
                float r0 = dripRipple(wp, float2(-7.0, 5.5), _Time.y + 0.4, 3.4, g0);
                float r1 = dripRipple(wp, float2(9.2, -4.3), _Time.y + 1.9, 4.1, g1);
                float r2 = dripRipple(wp, float2(-4.5, -10.5), _Time.y + 2.8, 3.8, g2);
                float r3 = dripRipple(wp, float2(11.0, 8.2), _Time.y + 0.9, 4.6, g3);
                float2 dripGrad = g0 + g1 + g2 + g3;
                float dripGlow = saturate(r0 + r1 + r2 + r3);

                float nx = cos(wp.x * 0.68 + t) * 0.05 + cos(wp.y * 1.3 - t * 1.1) * 0.025 + dripGrad.x;
                float nz = sin(wp.y * 0.72 - t * 0.8) * 0.05 + sin(wp.x * 1.2 + t * 0.9) * 0.025 + dripGrad.y;
                float3 N = normalize(float3(nx, 1.0, nz));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);
                float spec = pow(saturate(dot(N, H)), 96.0) * (0.46 + dripGlow * 0.55);

                // Deformacion organica sin anillos vectoriales
                float fbmWarp = fbm3(wp * 0.08 + float2(t * 0.04, -t * 0.03));
                float fbmDetail = fbm3(wp * 0.21 - float2(t * 0.06, t * 0.05));
                float rBase = length(wp);
                float rOrg = rBase + (fbmWarp - 0.5) * 6.8 + (fbmDetail - 0.5) * 2.6;

                float midBlend = smoothstep(_Zone1Radius - 3.2, _Zone1Radius + 3.4, rOrg);
                float toxicBlend = smoothstep(_Zone2Radius - 3.4, _Zone2Radius + 3.8, rOrg);
                float lethalBlend = smoothstep(_LethalRadius - 2.6, _LethalRadius + 5.2, rOrg);

                // Transformacion progresiva del agua segun Maestria (0 -> 1): turbio a turquesa cristalino
                float clearFactor = saturate(_Purity * 0.45 + _MasteryProgress * 0.72);
                float4 baseCenter = lerp(_ToxicWaterColor, _ClearWaterColor, clearFactor);
                float4 midCol = lerp(baseCenter, float4(0.045, 0.27, 0.23, 0.74), 0.74);

                // Derrame quimico/oleoso iridiscente ambar-cobre en la periferia
                float3 slickWave = sin(fbmDetail * 9.0 + fresnel * 5.0 + float3(0.0, 2.0, 4.1)) * 0.5 + 0.5;
                float3 copper = float3(0.58, 0.25, 0.07);
                float3 amberGold = float3(0.68, 0.44, 0.11);
                float3 oilViolet = float3(0.22, 0.11, 0.24);
                float3 oilTint = lerp(copper, amberGold, slickWave.x);
                oilTint = lerp(oilTint, oilViolet, slickWave.z * 0.42);
                float4 outerAmber = float4(lerp(oilTint, midCol.rgb, _ResistanceFactor * 0.25), 0.85);

                // Zona anoxica / corrosion quimica letal exterior (rojo-violeta opresivo)
                float4 anoxicSludge = float4(lerp(float3(0.22, 0.04, 0.12), float3(0.42, 0.08, 0.18), fbmDetail), 0.92);
                float anoxicVein = smoothstep(0.52, 0.86, fbm3(wp * 0.34 - float2(t * 0.20, t * 0.15)));

                float4 zoneWater = lerp(baseCenter, midCol, midBlend);
                zoneWater = lerp(zoneWater, outerAmber, toxicBlend);
                zoneWater = lerp(zoneWater, anoxicSludge, lethalBlend);

                // Causticas acuaticas en el centro y corrientes algales en zona media
                float c1 = abs(sin(wp.x * 0.24 + fbm3(wp * 0.19 + t * 0.14) * 3.0) * cos(wp.y * 0.24 - fbmDetail * 2.5));
                float caustics = pow(saturate(1.0 - c1), 4.2) * (1.0 - toxicBlend * 0.85);

                float algaeVeins = smoothstep(0.56, 0.90, fbmDetail) * midBlend * (1.0 - toxicBlend * 0.75);
                float toxicBubble = smoothstep(0.56, 0.88, fbm3(wp * 0.30 + float2(0.0, t * 0.22))) * toxicBlend * (1.0 - _ResistanceFactor * 0.35);

                float edgeAlpha = smoothstep(_MaxRadius + 1.5, _MaxRadius - 16.0, rBase + (fbmWarp - 0.5) * 2.5);

                float3 color = zoneWater.rgb * (0.68 + fresnel * 0.58);
                color += _CausticColor.rgb * (caustics * lerp(0.22, 0.36, _MasteryProgress));
                color += _CausticColor.rgb * (dripGlow * 0.34);
                color += _AlgaeGlowColor.rgb * (algaeVeins * (0.28 + _Symbiosis * 0.15 + _MasteryProgress * 0.16));
                color += oilTint * (toxicBubble * 0.42 * (1.0 - lethalBlend * 0.5));
                color += float3(0.68, 0.11, 0.26) * (anoxicVein * lethalBlend * 0.55);
                color += mainLight.color * spec;

                color = min(color, float3(1.40, 1.40, 1.40));
                float alpha = saturate((zoneWater.a + fresnel * 0.18 + dripGlow * 0.08) * edgeAlpha);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
