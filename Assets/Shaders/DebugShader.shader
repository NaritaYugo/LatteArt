Shader "Ssfr/DebugShader"
{
    Properties
    {
        _CreamColor("Cream Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_FoamThicknessTexture);

            float _DebugFar;
            float _DebugNear;
            float _FarClip;

            CBUFFER_START(UnityPerMaterial)
                half4 _CreamColor;
            CBUFFER_END

            // Blit.hlsl Vert

            float3 ReconstructVS(float2 uv, float depth)
            {
                float4 clipPos = ComputeClipSpacePosition(uv, UNITY_NEAR_CLIP_VALUE);
                float4 viewPos = mul(UNITY_MATRIX_I_P, clipPos);
                return viewPos.xyz * (depth / -viewPos.z);
            }

            float3 GetPos(Varyings IN, int2 offset) {
                float2 offsetF = offset * _BlitTexture_TexelSize.xy;
                float depth = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, IN.texcoord + offsetF).r;
                return ReconstructVS(IN.texcoord + offsetF, depth);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 粒子が無いor薄い場合の背景透過
                float depthC = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, IN.texcoord).r;
                float thickness = SAMPLE_TEXTURE2D_X(_FoamThicknessTexture, sampler_PointClamp, IN.texcoord).r;
                if (depthC >= _FarClip || thickness <= 1.05) discard;

                // 手前に物がある場合の遮蔽
                float2 screenUV = IN.positionCS.xy / _ScaledScreenParams.xy;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                if (depthC > sceneDepth) discard;

                float3 pC = GetPos(IN, int2(0, 0));
                float3 pL = GetPos(IN, int2(-1, 0));
                float3 pR = GetPos(IN, int2(1, 0));
                float3 pB = GetPos(IN, int2(0, -1));
                float3 pT = GetPos(IN, int2(0, 1));

                float3 tX = abs(pR.z - pC.z) < abs(pC.z - pL.z)
                    ? float3(pR - pC)
                    : float3(pC - pL);

                float3 tY = abs(pT.z - pC.z) < abs(pC.z - pB.z)
                    ? float3(pT - pC)
                    : float3(pC - pB);

                float3 normal = normalize(cross(tX, tY));

                if (dot(normal, -pC) < 0) normal *= -1;

                Light mainLight = GetMainLight();
                float3 lightDir = TransformWorldToViewDir(normalize(mainLight.direction), true);
                float brightness = max(0, dot(normal, lightDir));

                half4 color = _CreamColor * (0.35 + 0.65 * brightness);

                return color;
            }

            
            ENDHLSL
        }
    }
}