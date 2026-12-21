using UnityEngine;
using System.Runtime.InteropServices;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

public class MpmManager : MonoBehaviour
{
    [SerializeField] private ComputeShader cs;
    [SerializeField] private Mesh mesh;
    [SerializeField] private Material mat;

    public struct Particle {
        public Vector3 position;
        public Vector3 velocity;
        public Vector3 C1, C2, C3;
        public Vector3 F1, F2, F3;
        public Vector3 S1, S2, S3;
    }

    public class DrawData
    {
        public ComputeBuffer particles;
        public ComputeBuffer argsBuffer;
        public Mesh mesh;
        public float areaSize;
        public int resolution;
        public RTHandle paintHandle;
        public RTHandle deltaPosHandle;
    }


    private int activeParticles;
    private uint[] args;
    private int GenerateParticles, ClearGrid, P2G, UpdateGrid, G2P, BeginPaint, DrawToGrid, 
        ClearPaintGrid, DeltaPosP2G, NormalizeDeltaPos, SaveCurrHitOnRefCoord, SetWhiteToDrawTexture;
    private ComputeBuffer particles, fixedPosition, argsBuffer, hitRefA, hitRefB;
    private RenderTexture scaledMomentumX, scaledMomentumY, scaledMomentumZ, scaledMass, velocity,
        scaledDeltaPosX, scaledDeltaPosY, scaledDeltaPosZ, scaledDeltaPosWeight, deltaPos;
    private RenderTexture paint;
    private RTHandle paintHandle, deltaPosHandle;
    [SerializeField] private SimlationSettings setting = new();

    private Color brushColor = Color.black;
    private float brushRadius = 0.1f;

    public bool painting = false;

    private FoamCameraBinding binding;

    void Start()
    {   
        binding = Camera.main.GetComponent<FoamCameraBinding>();

        GenerateParticles = cs.FindKernel("GenerateParticles");
        ClearGrid = cs.FindKernel("ClearGrid");
        P2G = cs.FindKernel("P2G");
        UpdateGrid = cs.FindKernel("UpdateGrid");
        G2P = cs.FindKernel("G2P");
        BeginPaint = cs.FindKernel("BeginPaint");
        ClearPaintGrid = cs.FindKernel("ClearPaintGrid");
        DeltaPosP2G = cs.FindKernel("DeltaPosP2G");
        NormalizeDeltaPos = cs.FindKernel("NormalizeDeltaPos");
        SaveCurrHitOnRefCoord = cs.FindKernel("SaveCurrHitOnRefCoord");
        DrawToGrid = cs.FindKernel("DrawToGrid");
        SetWhiteToDrawTexture = cs.FindKernel("SetWhiteToDrawTexture");

        cs.SetInt("_ActiveParticles", activeParticles);

        scaledMomentumX = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        scaledMomentumY = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        scaledMomentumZ = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        scaledMass = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        velocity = CreateRT(setting.resolution + 3, RenderTextureFormat.ARGBFloat);

        scaledDeltaPosX = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        scaledDeltaPosY = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        scaledDeltaPosZ = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        scaledDeltaPosWeight = CreateRT(setting.resolution + 3, RenderTextureFormat.RInt);
        deltaPos = CreateRT(setting.resolution + 3, RenderTextureFormat.ARGBFloat);

        paint = CreateRT(setting.paintResolution, RenderTextureFormat.ARGBHalf);

        paintHandle = RTHandles.Alloc(paint, transferOwnership: true);
        deltaPosHandle = RTHandles.Alloc(deltaPos, transferOwnership: true);

        InitializeComputeBuffer();
        InitializeArgsBuffer();

        setting.SetToComputeShader(cs);

        cs.SetTexture(SetWhiteToDrawTexture, "_Paint", paint);
        Run3D(SetWhiteToDrawTexture, setting.paintResolution);
    }

    RenderTexture CreateRT(int size, RenderTextureFormat renderTextureFormat)
    {
        // グリッドの頂点に配置し、左右ひとつずつ追加(27点補間のため)
        RenderTexture rt = new (size, size, 0, renderTextureFormat)
        {
            dimension = UnityEngine.Rendering.TextureDimension.Tex3D,
            volumeDepth = size,
            enableRandomWrite = true
        };
        rt.Create();
        return rt;
    }
    
    void InitializeComputeBuffer()
    {
        particles = new ComputeBuffer(setting.particleCapacity, Marshal.SizeOf(typeof(Particle)));

        Particle[] data = new Particle[setting.particleCapacity];
        particles.SetData(data);

        fixedPosition = new ComputeBuffer(setting.particleCapacity, Marshal.SizeOf(typeof(Vector3)));
        hitRefA = new ComputeBuffer(1, Marshal.SizeOf(typeof(Vector3)));
        hitRefB = new ComputeBuffer(1, Marshal.SizeOf(typeof(Vector3)));
    }

    void InitializeArgsBuffer()
    {
        args = new uint[5];
        args[0] = mesh.GetIndexCount(0);
        args[1] = 0;
        args[2] = mesh.GetIndexStart(0);
        args[3] = mesh.GetBaseVertex(0);
        args[4] = 0;

        argsBuffer = new ComputeBuffer(1, args.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
        argsBuffer.SetData(args);
    }

    public void StepSimulation(LatteArtController.Phase phase)
    {   
        cs.SetFloat("_Dt", Time.deltaTime / setting.substeps);

        MouseInteraction(phase);

        if (activeParticles == 0) return;

        for (int i = 0; i < setting.substeps; ++i)
        {
            SetScaledTextures(ClearGrid);
            Run3D(ClearGrid, setting.resolution + 3);

            cs.SetBuffer(P2G, "_Particles", particles);
            SetScaledTextures(P2G);
            Run1D(P2G, activeParticles);

            SetScaledTextures(UpdateGrid);
            cs.SetTexture(UpdateGrid, "_Velocity", velocity);
            Run3D(UpdateGrid, setting.resolution + 3);

            cs.SetBuffer(G2P, "_Particles", particles);
            cs.SetTexture(G2P, "_Velocity", velocity);
            Run1D(G2P, activeParticles);
        }

        SetScaledTexturesPaint(ClearPaintGrid);
        Run3D(ClearPaintGrid, setting.resolution + 3);

        SetScaledTexturesPaint(DeltaPosP2G);
        cs.SetBuffer(DeltaPosP2G, "_Particles", particles);
        cs.SetBuffer(DeltaPosP2G, "_FixedPosition", fixedPosition);
        Run1D(DeltaPosP2G, activeParticles);

        SetScaledTexturesPaint(NormalizeDeltaPos);
        cs.SetTexture(NormalizeDeltaPos, "_DeltaPos", deltaPos);
        Run3D(NormalizeDeltaPos, setting.resolution + 3);

        if (painting) {
            cs.SetBuffer(SaveCurrHitOnRefCoord, "_CurrHitRef", hitRefA);
            cs.SetTexture(SaveCurrHitOnRefCoord, "_DeltaPosRead", deltaPos);
            Run1D(SaveCurrHitOnRefCoord, 1);

            cs.SetVector("_BrushColor", brushColor);
            cs.SetFloat("_BrushRadius", brushRadius);

            cs.SetBuffer(DrawToGrid, "_CurrHitRef", hitRefA);
            cs.SetBuffer(DrawToGrid, "_PrevHitRef", hitRefB);
            cs.SetTexture(DrawToGrid, "_Paint", paint);
            Run3D(DrawToGrid, setting.paintResolution);

            (hitRefA, hitRefB) = (hitRefB, hitRefA);
        }
    }

    public bool TryBeginPaint()
    {
        if (activeParticles == 0) return false;
        cs.SetInt("_IsElasticPhase", 1);
        cs.SetBuffer(BeginPaint, "_Particles", particles);
        cs.SetBuffer(BeginPaint, "_FixedPosition", fixedPosition);
        Run1D(BeginPaint, activeParticles);
        return true;
    }

    public void ResetSimulation()
    {
        activeParticles = 0;
        cs.SetInt("_ActiveParticles", 0);

        args[1] = 0;
        argsBuffer.SetData(args);

        painting = false;
        cs.SetInt("_IsElasticPhase", 0);

        cs.SetTexture(SetWhiteToDrawTexture, "_Paint", paint);
        Run3D(SetWhiteToDrawTexture, setting.paintResolution);
    }

    void MouseInteraction(LatteArtController.Phase phase)
    {
        FoamInteraction.MouseData mouseData;
        bool mouseHit = binding.FoamInteraction.TryGetMouseData(out mouseData);

        bool dragging = mouseHit && mouseData.isLeftButtonPressed;
        cs.SetInt("_MouseDragActive", dragging ? 1 : 0);
        if (dragging)
        {
            Vector2 posXZ = mouseData.mousePosY0Plane + Vector2.one * (setting.areaSize * 0.5f);

            cs.SetFloats("_MousePositionXZ", posXZ.x, posXZ.y);
            cs.SetFloats("_MouseVelocityXZ", mouseData.mouseVelY0Plane.x, mouseData.mouseVelY0Plane.y);
        }

        float size = setting.areaSize;
        Vector2 centerAxis = Vector2.one * (size * 0.5f);

        bool generating = mouseHit && mouseData.isRightButtonPressed;
        if (generating && phase == LatteArtController.Phase.Foam)
        {
            float radius = setting.particleGenerationRadius * size;
            Vector3 spawnCenter = mouseData.mousePosFoamOrY0 + new Vector3(size * 0.5f, radius + 0.05f, size * 0.5f);
            float mouseDist = (new Vector2(spawnCenter.x, spawnCenter.z) - centerAxis).magnitude;
            float spawnLimit = (0.45f - setting.particleGenerationRadius) * size;

            if (mouseDist <= spawnLimit && spawnCenter.y + radius <= size) {
                int particlesToGenerate = (int)(setting.particleGenerationRate * Time.deltaTime);
                particlesToGenerate = Mathf.Min(particlesToGenerate, setting.particleCapacity - activeParticles);

                cs.SetFloats("_FoamHitPos", spawnCenter.x, spawnCenter.y, spawnCenter.z);
                cs.SetInt("_ParticlesToGenerate", particlesToGenerate);
                cs.SetBuffer(GenerateParticles, "_Particles", particles);
                Run1D(GenerateParticles, particlesToGenerate);

                activeParticles += particlesToGenerate;
                cs.SetInt("_ActiveParticles", activeParticles);

                args[1] = (uint)activeParticles;
                argsBuffer.SetData(args);
            }
        }

        if (phase == LatteArtController.Phase.Paint)
        {
            var foamHitWS = new Vector3();
            bool hasFoamHit = binding.FoamInteraction.TryGetFoamHit(out foamHitWS);
            if (hasFoamHit)
            {
                foamHitWS += new Vector3(centerAxis.x, 0, centerAxis.y);
                cs.SetFloats("_BrushHitPosMpm", foamHitWS.x, foamHitWS.y, foamHitWS.z);
            }
            painting = hasFoamHit && mouseData.isRightButtonPressed;
            cs.SetInt("_StartPainting", mouseData.wasRightPressedThisFrame? 1: 0);
        }
    }

    void SetScaledTextures(int kernelID)
    {
        cs.SetTexture(kernelID, "_ScaledMomentumX", scaledMomentumX);
        cs.SetTexture(kernelID, "_ScaledMomentumY", scaledMomentumY);
        cs.SetTexture(kernelID, "_ScaledMomentumZ", scaledMomentumZ);
        cs.SetTexture(kernelID, "_ScaledMass", scaledMass);
    }

    void SetScaledTexturesPaint(int kernelID)
    {
        cs.SetTexture(kernelID, "_ScaledDeltaPosX", scaledDeltaPosX);
        cs.SetTexture(kernelID, "_ScaledDeltaPosY", scaledDeltaPosY);
        cs.SetTexture(kernelID, "_ScaledDeltaPosZ", scaledDeltaPosZ);
        cs.SetTexture(kernelID, "_ScaledDeltaPosWeight", scaledDeltaPosWeight);
    }

    void Run1D(int kernelID, int sizeX) => cs.Dispatch(kernelID, (sizeX + 64 - 1)/64, 1, 1);

    void Run3D(int kernelID, int size)
    {
        int tg = (size + 8 - 1)/8;
        cs.Dispatch(kernelID, tg, tg, tg);
    }

    public bool TryGetDrawData(out DrawData drawData)
    {
        drawData = null;

        if (!isActiveAndEnabled ||
            mesh == null ||
            particles == null || !particles.IsValid() ||
            argsBuffer == null || !argsBuffer.IsValid())
        {
            return false;
        }

        drawData = new DrawData
        {
            particles = particles,
            argsBuffer = argsBuffer,
            mesh = mesh,
            areaSize = setting.areaSize,
            paintHandle = paintHandle,
            deltaPosHandle = deltaPosHandle,
            resolution = setting.resolution
        };
        return true;
    }

    public void SetBrush(Color color, float radius)
    {
        brushColor = color.linear;
        brushRadius = radius;
    }

    void OnDestroy()
    {
        ReleaseTexture(scaledMomentumX, scaledMomentumY, scaledMomentumZ, scaledMass, velocity);
        ReleaseTexture(scaledDeltaPosX, scaledDeltaPosY, scaledDeltaPosZ, scaledDeltaPosWeight);
        paintHandle?.Release();
        deltaPosHandle?.Release();
        particles?.Release();
        fixedPosition?.Release();
        argsBuffer?.Release();
        hitRefA?.Release();
        hitRefB?.Release();
    }

    void ReleaseTexture(params RenderTexture[] renderTextures)
    {
        foreach (var rt in renderTextures)
        {
            if (rt != null) rt.Release();
        }
    }
}