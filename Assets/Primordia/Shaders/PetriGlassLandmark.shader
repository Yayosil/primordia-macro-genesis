Shader "Primordia/PetriGlassLandmark"
{
    Properties
    {
        _GlassTint ("Glass Body Tint", Color) = (0.10, 0.34, 0.40, 0.34)
        _RimColor ("Glass Fresnel Rim", Color) = (0.65, 0.96, 1.0, 1.0)
        _FresnelPower ("Fresnel Sharpness", Float) = 2.2
        _SpecStrength ("Specular Highlight", Float) = 0.78
        _MaxHdr ("Max HDR Cap", Float) = 1.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-20"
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
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _GlassTint;
                float4 _RimColor;
                float _FresnelPower;
                float _SpecStrength;
                float _MaxHdr;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                if (dot(N, V) < 0.0)
                    N = -N;

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                float fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower);
                float topEdge = smoothstep(0.55, 0.98, IN.uv.y);
                float spec = pow(saturate(dot(N, H)), 120.0) * _SpecStrength;

                float3 color = _GlassTint.rgb + _RimColor.rgb * (fresnel * 0.78 + topEdge * 0.42);
                color += mainLight.color * spec;
                color = min(color, float3(_MaxHdr, _MaxHdr, _MaxHdr));

                float alpha = saturate(_GlassTint.a + fresnel * 0.56 + topEdge * 0.25 + spec * 0.35);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
