Shader "Topiaire/Leaf3D"
{
    Properties
    {
        [MainColor] _BaseColor("Leaf Base Color", Color) = (0.34, 0.78, 0.26, 1)
        _TipColor("Leaf Sunlit Tip", Color) = (0.72, 0.96, 0.32, 1)
        _SubsurfaceColor("Translucent Glow", Color) = (0.58, 0.92, 0.24, 1)
        _WindSpeed("Flutter Speed", Float) = 2.4
        _WindSway("Flutter Amplitude", Range(0.0, 0.25)) = 0.055
        _Smoothness("Waxiness", Range(0.0, 1.0)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+5" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TipColor;
            half4 _SubsurfaceColor;
            half _WindSpeed;
            half _WindSway;
            half _Smoothness;
        CBUFFER_END

        float3 ApplyLeafFlutter(float3 posOS, float2 uv)
        {
            // uv.y = 0 à la tige (ancrée dans le buisson), uv.y = 1 à la pointe (ondule au vent).
            float flex = uv.y * uv.y;
            float phase = _Time.y * _WindSpeed + posOS.x * 2.1 + posOS.y * 1.7 + posOS.z * 3.3;
            float swayX = sin(phase) * _WindSway * flex;
            float swayY = cos(phase * 0.87) * _WindSway * 0.65 * flex;
            float swayZ = sin(phase * 1.31) * _WindSway * 0.55 * flex;
            return posOS + float3(swayX, swayY, swayZ);
        }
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                half4 color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 movedOS = ApplyLeafFlutter(IN.positionOS.xyz, IN.uv);
                VertexPositionInputs posInputs = GetVertexPositionInputs(movedOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 N = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Éclairage macro sphérique cohérent avec le dôme 3D du buisson (haut-gauche ensoleillé, bas-droite ombragé).
                float macroSun = saturate(dot(IN.positionOS.xy * 0.16, float2(-0.62, 0.78)) * 0.5 + 0.55);
                half macroShade = lerp(0.36, 1.18, macroSun);

                half midrib = 1.0 - smoothstep(0.0, 0.14, abs(IN.uv.x - 0.5));
                half3 leafBase = lerp(_BaseColor.rgb, _TipColor.rgb, saturate(IN.uv.y * 0.85 * (0.45 + 0.55 * macroSun))) * IN.color.rgb;
                leafBase = lerp(leafBase, _TipColor.rgb * 1.05, midrib * 0.22);
                half stemAO = lerp(0.45, 1.0, smoothstep(0.0, 0.55, IN.uv.y));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half ao = stemAO;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    ao *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(IN.positionCS)).indirectAmbientOcclusion;
                #endif

                float3 keyDir = normalize(mainLight.direction + float3(-0.38, 0.42, 0.0));
                float NdotL = dot(N, keyDir);
                half diff = saturate((NdotL + 0.35) / 1.35);
                half backLit = saturate(-NdotL) * 0.5 + 0.2;

                float3 H = normalize(keyDir + viewDirWS);
                half spec = pow(saturate(dot(N, H)), exp2(4.0 + _Smoothness * 5.0)) * (_Smoothness * 0.38) * shadow * macroSun;

                half3 ambient = lerp(half3(0.05, 0.14, 0.19), SampleSH(N) * 0.85 + half3(0.07, 0.16, 0.12), macroSun) * ao;
                half3 sss = _SubsurfaceColor.rgb * mainLight.color * (backLit * (0.15 + 0.45 * IN.uv.y) * macroSun * (0.4 + 0.6 * shadow));

                half3 color = (leafBase * (mainLight.color * (diff * shadow) + ambient) + sss) * macroShade + mainLight.color * spec;
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT;
                float3 movedOS = ApplyLeafFlutter(IN.positionOS.xyz, IN.uv);
                float3 posWS = TransformObjectToWorld(movedOS);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                return OUT;
            }

            half4 fragShadow(Varyings IN) : SV_Target { return 0; }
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
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vertDepth(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(ApplyLeafFlutter(IN.positionOS.xyz, IN.uv));
                return OUT;
            }

            half4 fragDepth(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings vertDN(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(ApplyLeafFlutter(IN.positionOS.xyz, IN.uv));
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 fragDN(Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 n = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                return half4(NormalizeNormalPerPixel(n), 0.0);
            }
            ENDHLSL
        }
    }
}
