Shader "MarbleCraft/URP/TrackPieceLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.24, 0.72, 0.88, 1.0)
        _BaseMap ("Base Map", 2D) = "white" {}
        _TeamColor ("Team Trim Color", Color) = (0.18, 0.49, 1.0, 1.0)
        _TeamTintStrength ("Team Trim Strength", Range(0.0, 1.0)) = 0.0
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.72
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.12
        _RimColor ("Fresnel Rim Color", Color) = (0.45, 0.96, 1.0, 1.0)
        _RimPower ("Fresnel Rim Power", Range(0.5, 8.0)) = 3.2
        _RimIntensity ("Fresnel Rim Intensity", Range(0.0, 2.0)) = 0.38
        [Toggle] _GhostMode ("Ghost Hologram Mode", Float) = 0.0
        _GhostColor ("Ghost Hologram Color", Color) = (0.18, 0.92, 0.85, 0.42)
        _GhostPulseSpeed ("Ghost Pulse Speed", Float) = 4.2
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1.0
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 0.0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _TeamColor;
                half _TeamTintStrength;
                half _Smoothness;
                half _Metallic;
                half4 _RimColor;
                half _RimPower;
                half _RimIntensity;
                half _GhostMode;
                half4 _GhostColor;
                half _GhostPulseSpeed;
                half _SrcBlend;
                half _DstBlend;
                half _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                half ndotv = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(saturate(1.0h - ndotv), max(_RimPower, 0.5h));

                // Ghost Hologram mode: animated scanline + Fresnel pulse for GhostPreview & ExtensionShadowPool
                if (_GhostMode > 0.5h)
                {
                    half pulse = 0.72h + 0.28h * sin(_Time.y * _GhostPulseSpeed);
                    half scan = 0.85h + 0.15h * sin(input.positionWS.y * 55.0h - _Time.y * 8.0h);
                    half alpha = saturate(_GhostColor.a * (0.65h + 0.55h * fresnel) * pulse * scan);
                    half3 holoRgb = _GhostColor.rgb * (0.90h + 0.85h * fresnel) * pulse;
                    return half4(holoRgb, alpha);
                }

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                // Subtle upward/edge team trim overlay via MaterialPropertyBlock
                half edgeMask = saturate(fresnel * 1.35h + saturate(1.0h - abs(normalWS.y)) * 0.25h);
                albedo = lerp(albedo, _TeamColor.rgb, saturate(_TeamTintStrength * edgeMask));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 lightDir = mainLight.direction;
                half ndotl = saturate(dot(normalWS, lightDir));
                half shadowAtten = mainLight.shadowAttenuation;

                // Crisp stylized PBR-lite direct + specular + ambient SH
                half3 diffuse = albedo * mainLight.color * (ndotl * shadowAtten);
                half3 ambient = albedo * max(SampleSH(normalWS), half3(0.18h, 0.22h, 0.28h));

                half3 halfVec = normalize(lightDir + viewDirWS);
                half specPower = exp2(10.0h * _Smoothness + 1.0h);
                half specTerm = pow(saturate(dot(normalWS, halfVec)), specPower) * _Smoothness * ndotl * shadowAtten;
                half3 specColor = lerp(half3(0.08h, 0.08h, 0.08h), albedo, _Metallic) * 3.5h;
                half3 specular = specColor * mainLight.color * specTerm;

                half3 rim = _RimColor.rgb * (fresnel * _RimIntensity);
                half3 finalColor = diffuse + ambient + specular + rim;
                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, _BaseColor.a);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _TeamColor;
                half _TeamTintStrength;
                half _Smoothness;
                half _Metallic;
                half4 _RimColor;
                half _RimPower;
                half _RimIntensity;
                half _GhostMode;
                half4 _GhostColor;
                half _GhostPulseSpeed;
                half _SrcBlend;
                half _DstBlend;
                half _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                Light mainLight = GetMainLight();
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, mainLight.direction));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
