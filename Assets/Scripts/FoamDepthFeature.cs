using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

public class FoamDepthFeature : ScriptableRendererFeature
{
    FoamDepthPass m_ScriptablePass;
    [SerializeField] private Material depthMaterial;
    [SerializeField] private Material thicknessMaterial;
    [SerializeField] private Material uBlurMaterial;
    [SerializeField] private Material vBlurMaterial;
    [SerializeField] private Material debugMaterial;
    [SerializeField] private SsfrSettings ssfrSettings = new();
    
    // パス作成と、描画タイミングの設定
    public override void Create()
    {
        m_ScriptablePass = new FoamDepthPass(){
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents,
            depthMaterial = depthMaterial,
            thicknessMaterial = thicknessMaterial,
            uBlurMaterial = uBlurMaterial,
            vBlurMaterial = vBlurMaterial,
            debugMaterial = debugMaterial
        };

        ssfrSettings.SetToMaterial(depthMaterial);
        ssfrSettings.SetToMaterial(thicknessMaterial);
        ssfrSettings.SetToMaterial(uBlurMaterial);
        ssfrSettings.SetToMaterial(vBlurMaterial);
        ssfrSettings.SetToMaterial(debugMaterial);
    }

    // パスの登録
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (!renderingData.cameraData.camera.CompareTag("MainCamera")) return;
        uBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        vBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        debugMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);

        m_ScriptablePass.ConfigureInput(ScriptableRenderPassInput.Color);
        
        renderer.EnqueuePass(m_ScriptablePass);
    }

    class FoamDepthPass : ScriptableRenderPass
    {
        public Material depthMaterial;
        public Material thicknessMaterial;
        public Material uBlurMaterial;
        public Material vBlurMaterial;
        public Material debugMaterial;
        readonly MaterialPropertyBlock particleProperties = new();
        static readonly int FoamThicknessId = Shader.PropertyToID("_FoamThicknessTexture");

        public class Buf2TexData
        {
            public Mesh mesh;
            public Material material;
            public ComputeBuffer argsBuffer;
            public MaterialPropertyBlock properties;
            public ComputeBuffer particles;
        }

        public class Tex2TexData
        {
            public TextureHandle source;
            public TextureHandle destination;
            public Material material;
        }

        // テクスチャの作成
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            if (MpmManager.Current == null) return;
            particleProperties.SetFloat("_AreaSize", MpmManager.Current.areaSize);

            // 深度テクスチャの作成
            var desc = new TextureDesc(cameraData.cameraTargetDescriptor)
            {
                name = "FoamRawDepth",
                colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R32_SFloat,
                // アンチエイリアスなし
                msaaSamples = MSAASamples.None,
                bindTextureMS = false,
                // カメラ深度でRチャンネルをクリア
                clearBuffer = true,
                clearColor = new Color(cameraData.camera.farClipPlane, 0, 0, 0)
            };
            var rawDepthTex = renderGraph.CreateTexture(desc);

            desc.name = "FoamThickness";
            desc.clearColor = new Color(0, 0, 0, 0);
            var thicknessTex = renderGraph.CreateTexture(desc);

            desc.clearBuffer = false; // Blit用

            desc.name = "FoamUBlurred";
            var foamUBlurredTex = renderGraph.CreateTexture(desc);
            desc.name = "FoamSmoothedDepth";
            var foamSmoothedDepthTex = renderGraph.CreateTexture(desc);

            // 粒子の深度を書く: ParticleBuffer -> FoamRawDepth
            using (var builder = renderGraph.AddRasterRenderPass<Buf2TexData>("DepthPass", out var passData))
            {
                passData.mesh = MpmManager.Current.mesh;
                passData.material = depthMaterial;
                passData.argsBuffer = MpmManager.Current.argsBuffer;
                passData.particles = MpmManager.Current.particles;
                passData.properties = particleProperties;
                
                builder.SetRenderAttachment(rawDepthTex, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(
                    (Buf2TexData data, RasterGraphContext context) => ExecuteBuf2Tex(data, context)
                );
            }

            // 粒子の厚みを書く: ParticleBuffer -> FoamThickness
            using (var builder = renderGraph.AddRasterRenderPass<Buf2TexData>("ThicknessPass", out var passData))
            {
                passData.mesh = MpmManager.Current.mesh;
                passData.material = thicknessMaterial;
                passData.argsBuffer = MpmManager.Current.argsBuffer;
                passData.particles = MpmManager.Current.particles;
                passData.properties = particleProperties;
                
                builder.SetRenderAttachment(thicknessTex, 0, AccessFlags.ReadWrite);
                builder.SetGlobalTextureAfterPass(thicknessTex, FoamThicknessId);
                builder.SetRenderFunc(
                    (Buf2TexData data, RasterGraphContext context) => ExecuteBuf2Tex(data, context)
                );
            }

            // 横ぼかし: FoamRawDepth -> FoamUBlurred
            using (var builder = renderGraph.AddRasterRenderPass<Tex2TexData>("BlurUPass", out var passData))
            {
                passData.source = rawDepthTex;
                passData.destination = foamUBlurredTex;
                passData.material = uBlurMaterial;

                builder.UseTexture(passData.source, AccessFlags.Read);
                builder.UseTexture(passData.source, AccessFlags.Read);
                builder.SetRenderAttachment(passData.destination, 0);
                builder.SetRenderFunc(
                    (Tex2TexData data, RasterGraphContext context) => ExecuteTex2Tex(data, context)
                );
            }

            // 縦ぼかし: FoamUBlurred -> FoamSmoothedDepth
            using (var builder = renderGraph.AddRasterRenderPass<Tex2TexData>("BlurVPass", out var passData))
            {
                passData.source = foamUBlurredTex;
                passData.destination = foamSmoothedDepthTex;
                passData.material = vBlurMaterial;

                builder.UseTexture(passData.source, AccessFlags.Read);
                builder.SetRenderAttachment(passData.destination, 0);
                builder.SetRenderFunc(
                    (Tex2TexData data, RasterGraphContext context) => ExecuteTex2Tex(data, context)
                );
            }

            // 画面にデバッグ表示
            using (var builder = renderGraph.AddRasterRenderPass<Tex2TexData>("DebugPass", out var passData))
            {
                passData.source = foamSmoothedDepthTex;
                passData.material = debugMaterial;

                builder.UseTexture(passData.source, AccessFlags.Read);  // 粒子の深度
                builder.UseGlobalTexture(FoamThicknessId, AccessFlags.Read); // 粒子の厚さ
                builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read); // シーン深度
                builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
                builder.SetRenderFunc(
                    (Tex2TexData data, RasterGraphContext context) => ExecuteTex2Tex(data, context)
                );
            }
        }

        static void ExecuteBuf2Tex(Buf2TexData data, RasterGraphContext context)
        {
            data.properties.SetBuffer("Result", data.particles);
            context.cmd.DrawMeshInstancedIndirect(
                data.mesh, 0, data.material, 0, data.argsBuffer, 0, data.properties);
        }

        static void ExecuteTex2Tex(Tex2TexData data, RasterGraphContext context)
        {
            Blitter.BlitTexture(
                context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, 0);
        }
    }
}
