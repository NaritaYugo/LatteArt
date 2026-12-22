Shader "Ssfr/ReconstructShader"
{
    Properties
    {
        _CreamColor("Cream Color", Color) = (1, 1, 1, 1)
        _CoffeeStainColor("Coffee Stain Color", Color) = (0.76, 0.55, 0.35, 1)
    }

    SubShader
    {
        Tags {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha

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
            TEXTURE3D(_FoamPaint);
            TEXTURE3D(_FoamDeltaPos);

            float _FarClip;
            float _AreaSize;
            float _Dx;
            int _GridNodes;

            CBUFFER_START(UnityPerMaterial)
                half4 _CreamColor;
                half4 _CoffeeStainColor;
            CBUFFER_END

            // Blit.hlsl Vert

            float3 ReconstructVS(float2 uv, float depth)
            {
                float4 clipPos = ComputeClipSpacePosition(uv, UNITY_NEAR_CLIP_VALUE);
                float4 viewPos = mul(UNITY_MATRIX_I_P, clipPos);
                return viewPos.xyz * (depth / -viewPos.z);
            }

            float3 GetPos(Varyings IN, int2 offset, out float depth) {
                float2 offsetF = offset * _BlitTexture_TexelSize.xy;
                depth = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, IN.texcoord + offsetF).r;
                return ReconstructVS(IN.texcoord + offsetF, depth);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float depthC, depthL, depthR, depthB, depthT;
                float3 pC = GetPos(IN, int2(0, 0), depthC);
                float3 pL = GetPos(IN, int2(-1, 0), depthL);
                float3 pR = GetPos(IN, int2(1, 0), depthR);
                float3 pB = GetPos(IN, int2(0, -1), depthB);
                float3 pT = GetPos(IN, int2(0, 1), depthT);

                // 粒子が無い場合の背景透過
                if (depthC >= _FarClip) discard;

                // 手前に物がある場合の遮蔽
                float2 screenUV = IN.positionCS.xy / _ScaledScreenParams.xy;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                if (depthC > sceneDepth) discard;

                float3 tX;
                if (depthL >= _FarClip) tX = pR - pC;
                else if (depthR >= _FarClip) tX = pC - pL;
                else if (abs(pR.z - pC.z) < abs(pC.z - pL.z)) tX = pR - pC;
                else tX = pC - pL;

                float3 tY;
                if (depthB >= _FarClip) tY = pT - pC;
                else if (depthT >= _FarClip) tY = pC - pB;
                else if (abs(pT.z - pC.z) < abs(pC.z - pB.z)) tY = pT - pC;
                else tY = pC - pB;

                float3 normal = normalize(cross(tX, tY));
                if ((depthL >= _FarClip && depthR >= _FarClip) || (depthB >= _FarClip && depthT >= _FarClip))
                    normal = normalize(-pC);

                if (dot(normal, -pC) < 0) normal *= -1;

                Light mainLight = GetMainLight();
                float3 lightDir = TransformWorldToViewDir(normalize(mainLight.direction), true);
                float brightness = max(0, dot(normal, lightDir));

                float2 foam = SAMPLE_TEXTURE2D_X(_FoamThicknessTexture, sampler_PointClamp, IN.texcoord).rg;
                float alpha = smoothstep(1.05, 1.25, foam.r);
                half stain = saturate(foam.g / max(foam.r, 1e-5));
                half3 foamColor = lerp(_CreamColor.rgb, _CoffeeStainColor.rgb, stain);

                float halfArea = 0.5 * _AreaSize;
                float3 posMpm = TransformViewToWorld(pC) + float3(halfArea, 0, halfArea);
                float3 deltaUVW = (posMpm / _Dx + 1.5) / _GridNodes;
                float3 deltaPos = SAMPLE_TEXTURE3D(_FoamDeltaPos, sampler_LinearClamp, deltaUVW).xyz;

                float3 basePos = posMpm - deltaPos;
                half4 paint = SAMPLE_TEXTURE3D(_FoamPaint, sampler_LinearClamp, basePos / _AreaSize);

                half3 shaded = (foamColor * (1 - paint.a) + paint.rgb) * (0.35 + 0.65 * brightness);

                return float4(shaded, alpha);
            }

            
            ENDHLSL
        }
    }
}
