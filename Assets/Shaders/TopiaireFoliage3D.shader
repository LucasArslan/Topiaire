Shader "Topiaire/Foliage3D"
{
    Properties
    {
        [MainTexture] _BaseMap("Canopy Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Canopy Leaf Color", Color) = (0.34, 0.78, 0.26, 1)
        _DeepColor("Deep Interior Crevice", Color) = (0.04, 0.14, 0.07, 1)
        _MidColor("Mid Canopy Leaf", Color) = (0.17, 0.52, 0.19, 1)
        _SunTipColor("Sunlit Crown Leaf", Color) = (0.66, 0.94, 0.30, 1)
        _SubsurfaceColor("Subsurface Glow", Color) = (0.50, 0.88, 0.22, 1)
        _ShadowTint("Cosmic Shadow Bounce", Color) = (0.07, 0.19, 0.26, 1)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Float) = 1.85
        _ParallaxDepth("Canopy Parallax Depth", Range(0.0, 0.18)) = 0.11
        _DomeStrength("3D Spherical Curvature", Range(0.0, 1.8)) = 1.15
        _Smoothness("Leaf Wax Smoothness", Range(0.0, 1.0)) = 0.50
        _WindSpeed("Wind Ripple Speed", Float) = 1.4
        _WindAmount("Wind Ripple Amount", Range(0.0, 0.05)) = 0.012
        _PlanetCenterRadius("Planet Center XY & Radius Z", Vector) = (0, 0, 5.2, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _DeepColor;
            half4 _MidColor;
            half4 _SunTipColor;
            half4 _SubsurfaceColor;
            half4 _ShadowTint;
            half _BumpScale;
            half _ParallaxDepth;
            half _DomeStrength;
            half _Smoothness;
            half _WindSpeed;
            half _WindAmount;
            float4 _PlanetCenterRadius;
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
                float3 tangentWS  : TEXCOORD4;
                float3 bitangentWS: TEXCOORD5;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = normInputs.tangentWS;
                OUT.bitangentWS = normInputs.bitangentWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 T = normalize(IN.tangentWS);
                float3 B = normalize(IN.bitangentWS);
                float3 Nbase = normalize(IN.normalWS);

                float3 viewTS = float3(dot(viewDirWS, T), dot(viewDirWS, B), max(0.28, dot(viewDirWS, Nbase)));
                float2 parallaxStep = (viewTS.xy / viewTS.z) * _ParallaxDepth;

                float t = _Time.y * _WindSpeed;
                float2 windTop = float2(sin(t + IN.positionOS.x * 0.9 + IN.positionOS.y * 0.6),
                                        cos(t * 0.83 - IN.positionOS.y * 0.8)) * _WindAmount;

                // 3 couches de feuillage décalées en parallaxe (échelle plus généreuse pour des touffes bien lisibles).
                float2 uvDeep = IN.uv * 1.35 - parallaxStep * 1.25 + float2(0.37, 0.61);
                float2 uvMid  = IN.uv * 1.12 - parallaxStep * 0.60 + float2(0.19, 0.43) + windTop * 0.45;
                float2 uvTop  = IN.uv * 0.95 + windTop;

                half3 texDeep = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvDeep).rgb;
                half3 texMid  = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvMid).rgb;
                half3 texTop  = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvTop).rgb;

                // Foliage.png a son canal vert entre ~0.12 (creux) et ~0.48 (pointe de feuille) : normalisation dédiée !
                half hDeep = saturate((texDeep.g - 0.08) * 3.0);
                half hMid  = saturate((texMid.g  - 0.12) * 3.2);
                half hTop  = saturate((texTop.g  - 0.16) * 3.4);

                half maskMid = smoothstep(0.15, 0.55, hMid);
                half maskTop = smoothstep(0.28, 0.72, hTop);

                // Nuances par touffe basses fréquences pour sculpter de gros coussins végétaux dans le buisson.
                float clumpWave = sin(IN.positionOS.x * 1.35 + sin(IN.positionOS.y * 1.1) * 1.4)
                                * cos(IN.positionOS.y * 1.25 - cos(IN.positionOS.x * 0.9) * 1.2);
                half clumpTint = saturate(clumpWave * 0.5 + 0.5);

                half3 deepCol = _DeepColor.rgb * (0.7 + 0.6 * hDeep);
                half3 midCol  = lerp(_MidColor.rgb * 0.85, _BaseColor.rgb, hMid * 0.65);
                half3 topCol  = lerp(_BaseColor.rgb, _SunTipColor.rgb, saturate(hTop * 0.55 + clumpTint * 0.30));

                half3 canopyAlbedo = lerp(deepCol, midCol, maskMid);
                canopyAlbedo = lerp(canopyAlbedo, topCol, maskTop);

                half internalAO = lerp(0.45, 1.08, saturate(maskMid * 0.45 + maskTop * 0.65));

                // Galbe sphérique 3D franc + bosses de coussins végétaux secondaires !
                float radius = max(1.0, _PlanetCenterRadius.z);
                float2 radial = (IN.positionOS.xy - _PlanetCenterRadius.xy) / radius;
                float rLen = saturate(length(radial));
                float2 pillowBump = float2(cos(IN.positionOS.x * 1.35), -sin(IN.positionOS.y * 1.25)) * 0.18;
                float2 domeTilt = radial * (_DomeStrength * (0.45 + 0.75 * rLen * rLen)) + pillowBump;
                float3 domeNormalWS = TransformObjectToWorldNormal(normalize(float3(domeTilt.x, domeTilt.y, -1.0)));

                half3 nTopTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvTop), _BumpScale);
                half3 nMidTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvMid), _BumpScale * 0.75);
                half3 nTS = normalize(lerp(nMidTS, nTopTS, maskTop));

                float3 Td = normalize(T - domeNormalWS * dot(domeNormalWS, T));
                float3 Bd = cross(domeNormalWS, Td);
                float3 N = normalize(nTS.x * Td + nTS.y * Bd + nTS.z * domeNormalWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half ao = internalAO;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    ao *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(IN.positionCS)).indirectAmbientOcclusion;
                #endif

                // Direction solaire 3D accentuée (haut-gauche brillant et chaud, bas-droite profond et bleuté).
                float3 keyDir = normalize(mainLight.direction + float3(-0.38, 0.42, 0.0));
                float NdotL = dot(N, keyDir);
                half crispDiffuse = saturate(NdotL);
                half wrapDiffuse = saturate((NdotL + 0.42) / 1.42);

                // Couronne dorée là où le dôme 3D fait face au soleil.
                half sunCrown = pow(crispDiffuse, 1.4) * shadow * (0.4 + 0.6 * maskTop);
                canopyAlbedo = lerp(canopyAlbedo, _SunTipColor.rgb, sunCrown * 0.42);

                float3 H = normalize(keyDir + viewDirWS);
                half specPower = exp2(3.5 + _Smoothness * 5.5);
                half spec = pow(saturate(dot(N, H)), specPower) * (_Smoothness * 0.45) * (0.3 + 0.7 * maskTop) * shadow;

                half sss = saturate((NdotL + 0.75) * 0.65) * (0.45 + 0.55 * maskTop);
                float fresnel = pow(1.0 - saturate(dot(domeNormalWS, viewDirWS)), 2.4);

                half3 directLight = mainLight.color * (lerp(crispDiffuse, wrapDiffuse, 0.50) * shadow * 1.18);
                half3 sssTerm = _SubsurfaceColor.rgb * mainLight.color * (sss * 0.24 + fresnel * 0.20);
                half3 shadowHemisphere = lerp(_ShadowTint.rgb * 1.4, SampleSH(N) + half3(0.10, 0.20, 0.12), saturate(NdotL * 0.5 + 0.5));
                half3 ambient = shadowHemisphere * ao;

                half3 color = canopyAlbedo * (directLight + ambient) + sssTerm + mainLight.color * spec;

                #ifdef _ADDITIONAL_LIGHTS
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light addLight = GetAdditionalLight(li, IN.positionWS);
                        half addDiff = saturate(dot(N, addLight.direction)) * addLight.distanceAttenuation * addLight.shadowAttenuation;
                        color += canopyAlbedo * addLight.color * addDiff;
                    }
                #endif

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

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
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

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings vertDepth(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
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

            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
            };

            Varyings vertDN(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 fragDN(Varyings IN) : SV_Target
            {
                float radius = max(1.0, _PlanetCenterRadius.z);
                float2 radial = (IN.positionOS.xy - _PlanetCenterRadius.xy) / radius;
                float rLen = saturate(length(radial));
                float2 domeTilt = radial * (_DomeStrength * (0.45 + 0.75 * rLen * rLen));
                float3 domeNormalWS = TransformObjectToWorldNormal(normalize(float3(domeTilt.x, domeTilt.y, -1.0)));
                return half4(NormalizeNormalPerPixel(domeNormalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
