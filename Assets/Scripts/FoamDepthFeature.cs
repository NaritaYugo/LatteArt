using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using Unity.Mathematics;
using System.Runtime.InteropServices;

public class FoamDepthFeature : ScriptableRendererFeature
{
    FoamDepthPass m_ScriptablePass;
    [SerializeField] private Material depthMaterial;
    [SerializeField] private Material thicknessMaterial;
    [SerializeField] private Material depthUBlurMaterial;
    [SerializeField] private Material depthVBlurMaterial;
    [SerializeField] private Material thicknessUBlurMaterial;
    [SerializeField] private Material thicknessVBlurMaterial;
    [SerializeField] private Material reconstructMaterial;
    [SerializeField] private ComputeShader rayCastShader;
    [SerializeField] private SsfrSettings ssfrSettings = new();

    public GraphicsBuffer rayCastBuffer;
    
    // パス作成と、描画タイミングの設定
    public override void Create()
    {
        rayCastBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf(typeof(Vector4)));

        m_ScriptablePass = new FoamDepthPass(){
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents,
            depthMaterial = depthMaterial,
            thicknessMaterial = thicknessMaterial,
            depthUBlurMaterial = depthUBlurMaterial,
            depthVBlurMaterial = depthVBlurMaterial,
            thicknessUBlurMaterial = thicknessUBlurMaterial,
            thicknessVBlurMaterial = thicknessVBlurMaterial,
            reconstructMaterial = reconstructMaterial,
            rayCastShader = rayCastShader,
            rayCastBuffer = rayCastBuffer
        };

        ssfrSettings.SetToMaterial(depthMaterial);
        ssfrSettings.SetToMaterial(thicknessMaterial);
        ssfrSettings.SetToMaterial(depthUBlurMaterial);
        ssfrSettings.SetToMaterial(depthVBlurMaterial);
        ssfrSettings.SetToMaterial(thicknessUBlurMaterial);
        ssfrSettings.SetToMaterial(thicknessVBlurMaterial);
        ssfrSettings.SetToMaterial(reconstructMaterial);

    }

    // パスの登録
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (!renderingData.cameraData.camera.CompareTag("MainCamera")) return;
        depthUBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        depthVBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        thicknessUBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        thicknessVBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        reconstructMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        m_ScriptablePass.farClip = renderingData.cameraData.camera.farClipPlane;

        m_ScriptablePass.ConfigureInput(ScriptableRenderPassInput.Color);
        
        renderer.EnqueuePass(m_ScriptablePass);
    }

    void OnDestroy()
    {
        rayCastBuffer?.Release();
    }

    class FoamDepthPass : ScriptableRenderPass
    {
        public Material depthMaterial;
        public Material thicknessMaterial;
        public Material depthUBlurMaterial;
        public Material depthVBlurMaterial;
        public Material thicknessUBlurMaterial;
        public Material thicknessVBlurMaterial;
        public Material reconstructMaterial;
        public ComputeShader rayCastShader;
        public GraphicsBuffer rayCastBuffer;
        public float farClip;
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

        public class ComputeData
        {
            public TextureHandle source;
            public BufferHandle destination;
            public ComputeShader shader;
            public float farClip;
            public Vector2 mouseUV;
        }

        // テクスチャの作成
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            if (MpmManager.Current == null) return;
            particleProperties.SetFloat("_AreaSize", MpmManager.Current.areaSize);
            MpmManager.Current.rayCastBuffer = rayCastBuffer;

            var depthRawTex = CreateTexture("FoamDepthRaw", 2, new Color(cameraData.camera.farClipPlane, 0, 0, 0));
            var depthTempTex = CreateTexture("FoamDepthTemp", 2);
            var depthSmoothedTex = CreateTexture("FoamDepthSmoothed", 2);

            var thicknessRawTex = CreateTexture("FoamThicknessRaw", 2, new Color(0, 0, 0, 0));
            var thicknessTempTex = CreateTexture("FoamThicknessTemp", 2);
            var thicknessSmoothedTex = CreateTexture("FoamThicknessSmoothed", 2);


            // 粒子の深度を書く
            using (var builder = renderGraph.AddRasterRenderPass<Buf2TexData>("DepthPass", out var passData))
            {
                passData.mesh = MpmManager.Current.mesh;
                passData.material = depthMaterial;
                passData.argsBuffer = MpmManager.Current.argsBuffer;
                passData.particles = MpmManager.Current.particles;
                passData.properties = particleProperties;
                
                builder.SetRenderAttachment(depthRawTex, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(
                    (Buf2TexData data, RasterGraphContext context) => ExecuteBuf2Tex(data, context)
                );
            }

            // 粒子の厚みを書く
            using (var builder = renderGraph.AddRasterRenderPass<Buf2TexData>("ThicknessPass", out var passData))
            {
                passData.mesh = MpmManager.Current.mesh;
                passData.material = thicknessMaterial;
                passData.argsBuffer = MpmManager.Current.argsBuffer;
                passData.particles = MpmManager.Current.particles;
                passData.properties = particleProperties;
                
                builder.SetRenderAttachment(thicknessRawTex, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(
                    (Buf2TexData data, RasterGraphContext context) => ExecuteBuf2Tex(data, context)
                );
            }

            // ぼかし
            Tex2TexPath("DepthBlurUPass", depthRawTex, depthTempTex, depthUBlurMaterial);
            Tex2TexPath("DepthBlurVPass", depthTempTex, depthSmoothedTex, depthVBlurMaterial);

            Tex2TexPath("ThicknessBlurUPass", thicknessRawTex, thicknessTempTex, thicknessUBlurMaterial);
            Tex2TexPath("ThicknessBlurVPass", thicknessTempTex, thicknessSmoothedTex, thicknessVBlurMaterial, true);

            // マウス座標の読み戻し
            using (var builder = renderGraph.AddComputePass("RayCastPass", out ComputeData passData))
            {
                passData.source = depthSmoothedTex;
                passData.destination = renderGraph.ImportBuffer(rayCastBuffer);
                passData.shader = rayCastShader;
                passData.farClip = farClip;
                passData.mouseUV = MpmManager.Current.MouseUV;

                builder.UseTexture(passData.source, AccessFlags.Read);
                builder.UseBuffer(passData.destination, AccessFlags.Write);
                builder.SetRenderFunc((ComputeData data, ComputeGraphContext context) => ExecuteComputePass(data, context));
            }

            // 法線再構築と画面表示
            using (var builder = renderGraph.AddRasterRenderPass<Tex2TexData>("ReconstructPass", out var passData))
            {
                passData.source = depthSmoothedTex;
                passData.material = reconstructMaterial;

                builder.UseTexture(passData.source, AccessFlags.Read);  // 粒子の深度
                builder.UseGlobalTexture(FoamThicknessId, AccessFlags.Read); // 粒子の厚さ
                builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read); // シーン深度
                builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
                builder.SetRenderFunc(
                    (Tex2TexData data, RasterGraphContext context) => ExecuteTex2Tex(data, context)
                );
            }

            TextureHandle CreateTexture(string name, int cellSize, Color? clearColor = null)
            {
                var desc = new TextureDesc(cameraData.cameraTargetDescriptor)
                {
                    name = name,
                    colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R32_SFloat,
                    msaaSamples = MSAASamples.None,
                    bindTextureMS = false,
                    clearBuffer = clearColor != null,
                    clearColor = clearColor.GetValueOrDefault(Color.white)
                };
                if (cellSize == 2) {
                    desc.width  = (desc.width  + 1) / cellSize;
                    desc.height = (desc.height + 1) / cellSize;
                }
                return renderGraph.CreateTexture(desc);
            }

            void Tex2TexPath(string name, TextureHandle src, TextureHandle dst, Material mat, bool useGlobal=false)
            {
                using var builder = renderGraph.AddRasterRenderPass<Tex2TexData>(name, out var passData);
                
                passData.source = src;
                passData.destination = dst;
                passData.material = mat;

                builder.UseTexture(passData.source, AccessFlags.Read);
                builder.SetRenderAttachment(passData.destination, 0);
                if (useGlobal) builder.SetGlobalTextureAfterPass(passData.destination, FoamThicknessId);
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

        static void ExecuteComputePass(ComputeData data, ComputeGraphContext context)
        {
            int kernel = data.shader.FindKernel("Main");
            context.cmd.SetComputeFloatParams(data.shader, "_MouseUV", data.mouseUV.x, data.mouseUV.y);
            context.cmd.SetComputeFloatParam(data.shader, "_FarClip", data.farClip);
            context.cmd.SetComputeTextureParam(data.shader, kernel, "_Depth", data.source);
            context.cmd.SetComputeBufferParam(data.shader, kernel, "_Output", data.destination);
            context.cmd.DispatchCompute(data.shader, kernel, 1, 1, 1);
        }
    }
}
