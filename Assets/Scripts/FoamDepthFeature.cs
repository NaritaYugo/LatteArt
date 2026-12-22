using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

public class FoamDepthFeature : ScriptableRendererFeature
{
    FoamDepthPass scriptablePass;
    [SerializeField] private Material depthMaterial;
    [SerializeField] private Material thicknessMaterial;
    [SerializeField] private Material depthUBlurMaterial;
    [SerializeField] private Material depthVBlurMaterial;
    [SerializeField] private Material thicknessUBlurMaterial;
    [SerializeField] private Material thicknessVBlurMaterial;
    [SerializeField] private Material reconstructMaterial;
    [SerializeField] private ComputeShader rayCastShader;
    [SerializeField] private SsfrSettings ssfrSettings = new();
    
    // パス作成と、描画タイミングの設定
    public override void Create()
    {
        scriptablePass = new FoamDepthPass(){
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents,
            depthMaterial = depthMaterial,
            thicknessMaterial = thicknessMaterial,
            depthUBlurMaterial = depthUBlurMaterial,
            depthVBlurMaterial = depthVBlurMaterial,
            thicknessUBlurMaterial = thicknessUBlurMaterial,
            thicknessVBlurMaterial = thicknessVBlurMaterial,
            reconstructMaterial = reconstructMaterial,
            rayCastShader = rayCastShader,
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

        scriptablePass.binding = renderingData.cameraData.camera.GetComponent<FoamCameraBinding>();

        depthUBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        depthVBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        thicknessUBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        thicknessVBlurMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        reconstructMaterial.SetFloat("_FarClip", renderingData.cameraData.camera.farClipPlane);
        scriptablePass.farClip = renderingData.cameraData.camera.farClipPlane;

        scriptablePass.ConfigureInput(ScriptableRenderPassInput.Color);
        
        renderer.EnqueuePass(scriptablePass);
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
        public MpmManager.DrawData drawData;
        public Vector2 mouseUV;
        public float farClip;
        public FoamCameraBinding binding;
        readonly MaterialPropertyBlock particleProperties = new();
        static readonly int FoamThicknessId = Shader.PropertyToID("_FoamThicknessTexture");
        private bool hasMouseUV;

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
            public TextureHandle paint;
            public TextureHandle deltaPos;
            public float areaSize;
            public int resolution;
        }

        public class ComputeData
        {
            public TextureHandle source;
            public BufferHandle destination;
            public ComputeShader shader;
            public float farClip;
            public Vector2 mouseUV;
            public int viewVersion;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (!binding.MpmManager.TryGetDrawData(out drawData)) return;
            hasMouseUV = binding.FoamInteraction.TryGetMouseUV(out mouseUV, out int viewVersion);

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            particleProperties.SetFloat("_AreaSize", drawData.areaSize);

            // テクスチャの作成
            var depthRawTex = CreateTexture("FoamDepthRaw", 2, new Color(cameraData.camera.farClipPlane, 0, 0, 0));
            var depthTempTex = CreateTexture("FoamDepthTemp", 2);
            var depthSmoothedTex = CreateTexture("FoamDepthSmoothed", 2);

            var thicknessRawTex = CreateTexture("FoamThicknessRaw", 2, Color.clear, GraphicsFormat.R32G32_SFloat);
            var thicknessTempTex = CreateTexture("FoamThicknessTemp", 2, format: GraphicsFormat.R32G32_SFloat);
            var thicknessSmoothedTex = CreateTexture("FoamThicknessSmoothed", 2, format: GraphicsFormat.R32G32_SFloat);

            // 粒子の深度を書く
            using (var builder = renderGraph.AddRasterRenderPass<Buf2TexData>("DepthPass", out var passData))
            {
                passData.mesh = drawData.mesh;
                passData.material = depthMaterial;
                passData.argsBuffer = drawData.argsBuffer;
                passData.particles = drawData.particles;
                passData.properties = particleProperties;
                
                builder.SetRenderAttachment(depthRawTex, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(
                    (Buf2TexData data, RasterGraphContext context) => ExecuteBuf2Tex(data, context)
                );
            }

            // 粒子の厚みを書く
            using (var builder = renderGraph.AddRasterRenderPass<Buf2TexData>("ThicknessPass", out var passData))
            {
                passData.mesh = drawData.mesh;
                passData.material = thicknessMaterial;
                passData.argsBuffer = drawData.argsBuffer;
                passData.particles = drawData.particles;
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

            if (hasMouseUV) {
                using var builder = renderGraph.AddComputePass("RayCastPass", out ComputeData passData);

                passData.source = depthSmoothedTex;
                passData.destination = renderGraph.ImportBuffer(binding.FoamInteraction.rayCastBuffer);
                passData.shader = rayCastShader;
                passData.farClip = farClip;
                passData.mouseUV = mouseUV;
                passData.viewVersion = viewVersion;

                builder.UseTexture(passData.source, AccessFlags.Read);
                builder.UseBuffer(passData.destination, AccessFlags.Write);
                builder.SetRenderFunc((ComputeData data, ComputeGraphContext context) => ExecuteComputePass(data, context));
            }

            // 法線再構築と画面表示
            using (var builder = renderGraph.AddRasterRenderPass<Tex2TexData>("ReconstructPass", out var passData))
            {
                passData.source = depthSmoothedTex;
                passData.material = reconstructMaterial;
                passData.paint = renderGraph.ImportTexture(drawData.paintHandle);
                passData.deltaPos = renderGraph.ImportTexture(drawData.deltaPosHandle);
                passData.areaSize = drawData.areaSize;
                passData.resolution = drawData.resolution;
                
                builder.UseTexture(passData.paint, AccessFlags.Read);
                builder.UseTexture(passData.deltaPos, AccessFlags.Read);
                builder.UseTexture(passData.source, AccessFlags.Read);  // 粒子の深度
                builder.UseGlobalTexture(FoamThicknessId, AccessFlags.Read); // 粒子の厚さ
                builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read); // シーン深度
                builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
                builder.SetRenderFunc(static (Tex2TexData data, RasterGraphContext context) =>
                {
                    data.material.SetTexture("_FoamPaint", (Texture)data.paint);
                    data.material.SetTexture("_FoamDeltaPos", (Texture)data.deltaPos);
                    data.material.SetFloat("_AreaSize", data.areaSize);
                    data.material.SetInt("_GridNodes", data.resolution + 3);
                    data.material.SetFloat("_Dx", data.areaSize / data.resolution);
                    ExecuteTex2Tex(data, context);
                });
            }

            TextureHandle CreateTexture(string name, int cellSize, Color? clearColor = null,
                GraphicsFormat format = GraphicsFormat.R32_SFloat)
            {
                var desc = new TextureDesc(cameraData.cameraTargetDescriptor)
                {
                    name = name,
                    colorFormat = format,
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
            context.cmd.SetComputeIntParam(data.shader, "_ViewVersion", data.viewVersion);
            context.cmd.SetComputeFloatParam(data.shader, "_FarClip", data.farClip);
            context.cmd.SetComputeTextureParam(data.shader, kernel, "_Depth", data.source);
            context.cmd.SetComputeBufferParam(data.shader, kernel, "_Output", data.destination);
            context.cmd.DispatchCompute(data.shader, kernel, 1, 1, 1);
        }
    }
}
