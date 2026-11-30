Shader "Topiaire/VertexLit3D"
{
    Properties
    {
        _Smoothness("Smoothness", Range(0, 1)) = 0.55
        _EmissionBoost("Emission Boost", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _Smoothness;
            half _EmissionBoost;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4 color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = p.positionCS;
                OUT.positionWS = p.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 N = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half diff = saturate((dot(N, mainLight.direction) + 0.3) / 1.3);
                float3 H = normalize(mainLight.direction + V);
                half spec = pow(saturate(dot(N, H)), exp2(4.0 + _Smoothness * 6.0)) * _Smoothness * 0.5 * shadow;
                half3 ambient = SampleSH(N) * 0.8 + half3(0.08, 0.14, 0.18);
                half3 lit = IN.color.rgb * (mainLight.color * (diff * shadow) + ambient + _EmissionBoost) + mainLight.color * spec;
                return half4(lit, IN.color.a);
            }
            ENDHLSL
        }
    }
}
