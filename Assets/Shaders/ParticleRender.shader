Shader "Custom/ParticleRender"
{
    Properties
    {
        _Scale("Particle Scale", Range(0.0, 1.0)) = 0.04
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
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"


            struct Particle{
                float3 position;
                float3 velocity;
                float3x3 C;
                float3x3 F;
                float3x3 S;
            };

            // 頂点シェーダーへの入力
            struct Attributes
            {
                float4 positionOS : POSITION;
                uint instanceID : SV_InstanceID;
            };

            // 頂点シェーダーからフラグメントシェーダーへの受け渡し
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // 粒子の位置・速度データの受け取り
            StructuredBuffer<Particle> Result;

            // Propertiesで設定した値をGPUにまとめて送るバッファ
            CBUFFER_START(UnityPerMaterial)
                half4 _FastColor;
                half4 _SlowColor;
                float _SpeedSharpness;
                float _Intensity;
                float _Scale;
            CBUFFER_END

        
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                
                Particle p = Result[IN.instanceID];

                // 中心をカメラ座標に変換
                float3 viewPos = TransformWorldToView(p.position);
                // 変換した中心を使って、Quadを展開
                viewPos.xy += IN.positionOS.xy * _Scale;

                // ワールド座標->スクリーン座標
                OUT.position = TransformWViewToHClip(viewPos);

                OUT.uv = IN.positionOS.xy + 0.5;

                return OUT;
            }


            half4 frag(Varyings IN) : SV_Target
            {
                float r = length(IN.uv - float2(0.5, 0.5));
                if (r > 0.5) discard;

                return half4(1, 1, 1, 1);
            }
            
            ENDHLSL
        }
    }
}