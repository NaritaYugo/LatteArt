Shader "Ssfr/BlurVShader"
{
    Properties
    {
    }

    SubShader
    {
        Tags {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Assets/Shaders/BlurWeight.hlsl"

            float _DebugFar;
            float _DebugNear;
            float _SigmaS;
            float _SigmaD;
            int _BlurRange;
            float _FarClip;

            // Blit.hlsl Vert

            float4 frag(Varyings IN) : SV_Target
            {
                float center = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, IN.texcoord).r;
                if (center >= _FarClip) {
                    return float4(_FarClip, _FarClip, _FarClip, 1.0);
                }

                float sumWeightDepth = 0;
                float sumWeight = 0;

                [loop]
                for (int i = -_BlurRange; i <= _BlurRange; ++i) {
                    float2 offsetV = float2(0, i) * _BlitTexture_TexelSize.xy;
                    float target = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, IN.texcoord + offsetV).r;
                    if (target >= _FarClip) continue;

                    float weight = GaussianWeight(i, center, target, _SigmaS, _SigmaD);

                    sumWeightDepth += weight * target;
                    sumWeight += weight;
                }

                return sumWeightDepth / sumWeight;
            }
            
            ENDHLSL
        }
    }
}