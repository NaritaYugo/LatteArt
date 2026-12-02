Shader "Custom/ParticleRender"
{
    Properties
    {
        _FastColor("Fast Particle Color", Color) = (1.0, 0.0, 0.5, 1.0)
        _SlowColor("Slow Particle Color", Color) = (1.0, 0.7, 0.0, 1.0)
        _Intensity("Light Intensity", Float) = 30.0
        // 色の変化のしやすさを決めるパラメータ
        _SpeedSharpness("Ease of Color Change by Speed", Float) = 0.5
        _Scale("Particle Scale", Range(0.0, 1.0)) = 0.04
    }

    SubShader
    {
        Tags {
            "RenderType" = "Transparent" // アルファが1でない場合に透過させる
            "Queue" = "Transparent"      // 透明なオブジェクトを描画するタイミングで描画
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend One One // 加算合成
        ZWrite Off    // 深度を計算しない; 透明オブジェクトのちらつきを防ぐため
        Cull Off      // 背面を描画しない設定を無効にする(=背面も描画する)

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"


            struct Particle
            {
                float3 position;
                float3 velocity;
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
                float4 color : COLOR;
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
                // (各頂点の座標) = (原点からメッシュ中心までのベクトル) + (中心から各頂点までのベクトル)
                float3 worldPos = p.position + IN.positionOS.xyz * _Scale;
                // ワールド座標->スクリーン座標
                OUT.position = TransformWorldToHClip(worldPos);

                // 速い粒子と遅い粒子で色を変える例
                // 速いほどFastColorに漸近する
                float speed = length(p.velocity);
                float t = 1.0 - exp(-speed * _SpeedSharpness);
                OUT.color = lerp(_SlowColor, _FastColor, t);

                return OUT;
            }


            half4 frag(Varyings IN) : SV_Target
            {
                return half4(IN.color.xyz * _Intensity, 1.0);
            }
            
            ENDHLSL
        }
    }
}