Shader "Ssfr/DepthShader"
{
    Properties
    {}

    SubShader
    {
        Tags {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend One One
        BlendOp Min
        ZWrite Off
        ZTest Always

        Pass
        {
            Tags { "LightMode" = "FoamParticle" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"


            struct Particle{
                float3 position;
                float coffeeStain;
                float3 velocity;
                float3x3 C;
                float3x3 F;
                float3x3 S;
            };

            struct Attributes
            {
                float4 positionOS : POSITION;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float depth : TEXCOORD1;
            };

            // 粒子の位置・速度データの受け取り
            StructuredBuffer<Particle> Result;
            float _Scale;

            CBUFFER_START(UnityPerMaterial)
                float _AreaSize;
            CBUFFER_END

        
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
    
                Particle p = Result[IN.instanceID];

                float3 simulationOrigin = float3(_AreaSize * 0.5, 0, _AreaSize * 0.5);

                // 中心をカメラ座標に変換
                float3 viewPos = TransformWorldToView(p.position - simulationOrigin);
                // 変換した中心を使って、Quadを展開
                viewPos.xy += IN.positionOS.xy * (_Scale * _AreaSize);

                // ワールド座標->スクリーン座標
                OUT.position = TransformWViewToHClip(viewPos);

                OUT.uv = IN.positionOS.xy + 0.5;
                OUT.depth = -viewPos.z;

                return OUT;
            }


            float frag(Varyings IN) : SV_Target
            {
                float r = length(IN.uv - float2(0.5, 0.5));
                if (r > 0.5) discard;

                float2 coord = 2 * IN.uv - 1;

                float r2 = dot(coord, coord);
                return IN.depth - 0.5 * _Scale * _AreaSize * sqrt(max(0.0, 1.0 - r2)); // 深度の最小値を取る
            }
            
            ENDHLSL
        }
    }
}
