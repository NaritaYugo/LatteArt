Shader "Ssfr/BlurVShader"
{
    Properties
    {
        _IsDepth("Is Depth <Depth: 1; Thickness: 0>", int) = 1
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
            int _DepthBlurRange;
            int _ThicknessBlurRange;
            float _FarClip;

            CBUFFER_START(UnityPerMaterial)
                int _IsDepth;
            CBUFFER_END

            // Blit.hlsl Vert

            float2 frag(Varyings IN) : SV_Target
            {
                float2 center = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, IN.texcoord).rg;
                if (center.r >= _FarClip) {
                    return float2(_FarClip, 0);
                }

                float2 sumSamples = 0;
                float sumWeight = 0;

                int blurRange = _IsDepth ? _DepthBlurRange : _ThicknessBlurRange;

                [loop]
                for (int i = -blurRange; i <= blurRange; ++i) {
                    float2 offsetV = float2(0, i) * _BlitTexture_TexelSize.xy;
                    float2 target = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, IN.texcoord + offsetV).rg;
                    if (target.r >= _FarClip) continue;

                    float weight = GaussianWeight(i, center.r, target.r, _SigmaS, _SigmaD);

                    sumSamples += weight * target;
                    sumWeight += weight;
                }

                return sumSamples / sumWeight;
            }
            
            ENDHLSL
        }
    }
}
