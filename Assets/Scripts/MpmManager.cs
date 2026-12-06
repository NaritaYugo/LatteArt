using UnityEngine;
using System.Runtime.InteropServices;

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
    }

    private int activeParticles;
    private uint[] args;
    private int GenerateParticles, ClearGrid, P2G, UpdateGrid, G2P;
    private ComputeBuffer particles, argsBuffer;
    private RenderTexture scaledMomentumX, scaledMomentumY, scaledMomentumZ, scaledMass, velocity;
    [SerializeField] private SimlationSettings setting = new();

    private FoamCameraBinding binding;

    void Start()
    {   
        binding = Camera.main.GetComponent<FoamCameraBinding>();

        GenerateParticles = cs.FindKernel("GenerateParticles");
        ClearGrid = cs.FindKernel("ClearGrid");
        P2G = cs.FindKernel("P2G");
        UpdateGrid = cs.FindKernel("UpdateGrid");
        G2P = cs.FindKernel("G2P");
        cs.SetInt("_ActiveParticles", activeParticles);

        scaledMomentumX = CreateRT(RenderTextureFormat.RInt);
        scaledMomentumY = CreateRT(RenderTextureFormat.RInt);
        scaledMomentumZ = CreateRT(RenderTextureFormat.RInt);
        scaledMass = CreateRT(RenderTextureFormat.RInt);
        velocity = CreateRT(RenderTextureFormat.ARGBFloat);

        InitializeComputeBuffer();
        InitializeArgsBuffer();

        setting.SetToComputeShader(cs);
    }

    RenderTexture CreateRT(RenderTextureFormat renderTextureFormat)
    {
        // グリッドの頂点に配置し、左右ひとつずつ追加(27点補間のため)
        RenderTexture rt = new (setting.resolution + 3, setting.resolution + 3, 0, renderTextureFormat)
        {
            dimension = UnityEngine.Rendering.TextureDimension.Tex3D,
            volumeDepth = setting.resolution + 3,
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

    void Update()
    {   
        cs.SetFloat("_Dt", Time.deltaTime / setting.substeps);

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

        bool generating = mouseHit && mouseData.isRightButtonPressed;
        if (generating)
        {
            float size = setting.areaSize;
            Vector2 centerAxis = Vector2.one * (size * 0.5f);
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

    }

    void SetScaledTextures(int kernelID)
    {
        cs.SetTexture(kernelID, "_ScaledMomentumX", scaledMomentumX);
        cs.SetTexture(kernelID, "_ScaledMomentumY", scaledMomentumY);
        cs.SetTexture(kernelID, "_ScaledMomentumZ", scaledMomentumZ);
        cs.SetTexture(kernelID, "_ScaledMass", scaledMass);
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
            areaSize = setting.areaSize
        };
        return true;
    }

    void OnDestroy()
    {
        ReleaseTexture(scaledMomentumX, scaledMomentumY, scaledMomentumZ, scaledMass, velocity);
        particles?.Release();
        argsBuffer?.Release();
    }

    void ReleaseTexture(params RenderTexture[] renderTextures)
    {
        foreach (var rt in renderTextures)
        {
            if (rt != null) rt.Release();
        }
    }
}