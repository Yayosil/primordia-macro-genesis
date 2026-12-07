Shader "Primordia/DiatomCrystal"
{
    Properties
    {
        _BaseCrystal ("Crystal Aqua Body", Color) = (0.08, 0.24, 0.30, 0.78)
        _RimCyan ("Primary Cyan Rim", Color) = (0.14, 0.95, 0.88, 1.0)
        _IridescenceTint ("Pearl Magenta Shift", Color) = (0.72, 0.48, 0.98, 1.0)
        _MaxHdr ("Max HDR Cap", Float) = 1.65
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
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
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseCrystal;
                float4 _RimCyan;
                float4 _IridescenceTint;
                float _MaxHdr;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, 2.0);

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), 96.0) * 0.85;

                float3 prismWave = sin(fresnel * 7.0 + _Time.y * 1.6 + float3(0.0, 2.1, 4.2)) * 0.5 + 0.5;
                float3 irid = lerp(_RimCyan.rgb, _IridescenceTint.rgb, prismWave.z * 0.65);

                float3 color = _BaseCrystal.rgb * (0.65 + 0.45 * ndotv);
                color += irid * (fresnel * 0.95);
                color += mainLight.color * spec;
                color = min(color, float3(_MaxHdr, _MaxHdr, _MaxHdr));

                float alpha = saturate(_BaseCrystal.a + fresnel * 0.35 + spec * 0.25);
                color = MixFog(color, IN.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
