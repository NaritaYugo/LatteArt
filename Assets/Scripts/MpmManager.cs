using UnityEngine;
using System.Runtime.InteropServices;

public class MpmManager : MonoBehaviour
{
    [SerializeField] private ComputeShader cs;
    [SerializeField] private Mesh mesh;
    [SerializeField] private Material mat;

    public struct Particle{
        public Vector3 position;
        public Vector3 velocity;
        public Vector3 C1, C2, C3;
        public Vector3 F1, F2, F3;
        public Vector3 S1, S2, S3;
    }

    private int ClearGrid, P2G, UpdateGrid, G2P;
    private ComputeBuffer particles, argsBuffer;
    private RenderTexture scaledMomentumX, scaledMomentumY, scaledMomentumZ, scaledMass, velocity;
    private MouseRayCast mouseRayCast;
    [SerializeField] private SimlationSettings setting = new();

    void Start()
    {   
        mouseRayCast = gameObject.AddComponent<MouseRayCast>();

        ClearGrid = cs.FindKernel("ClearGrid");
        P2G = cs.FindKernel("P2G");
        UpdateGrid = cs.FindKernel("UpdateGrid");
        G2P = cs.FindKernel("G2P");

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
        particles = new ComputeBuffer(setting.numParticles, Marshal.SizeOf(typeof(Particle)));

        Particle[] data = new Particle[setting.numParticles];
        for (int i = 0; i < setting.numParticles; i++)
        {
            Vector2 randXZ = 0.4f * setting.areaSize * Random.insideUnitCircle;
            randXZ += 0.5f * new Vector2(setting.areaSize, setting.areaSize);
            float randY = setting.areaSize * Random.Range(0.1f, 0.4f);
            data[i].position = new Vector3(randXZ.x, randY, randXZ.y);
            data[i].velocity = Random.insideUnitSphere;
            data[i].F1 = new Vector3(1, 0, 0);
            data[i].F2 = new Vector3(0, 1, 0);
            data[i].F3 = new Vector3(0, 0, 1);
            // C = S = 0
        }
        particles.SetData(data);
    }

    void InitializeArgsBuffer()
    {
        uint[] args = new uint[5];
        args[0] = mesh.GetIndexCount(0);
        args[1] = (uint)setting.numParticles;
        args[2] = mesh.GetIndexStart(0);
        args[3] = mesh.GetBaseVertex(0);
        args[4] = 0;

        argsBuffer = new ComputeBuffer(1, args.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
        argsBuffer.SetData(args);
    }
    

    void Update()
    {        
        cs.SetFloats("_MousePositionXZ", mouseRayCast.MousePos.x, mouseRayCast.MousePos.y);
        cs.SetFloats("_MouseVelocityXZ", mouseRayCast.MouseVel.x, mouseRayCast.MouseVel.y);

        cs.SetFloat("_Dt", Time.deltaTime / setting.substeps);

        for (int i = 0; i < setting.substeps; ++i)
        {
            SetScaledTextures(ClearGrid);
            RunGrid(ClearGrid);

            cs.SetBuffer(P2G, "_Particles", particles);
            SetScaledTextures(P2G);
            RunParticle(P2G);

            SetScaledTextures(UpdateGrid);
            cs.SetTexture(UpdateGrid, "_Velocity", velocity);
            RunGrid(UpdateGrid);

            cs.SetBuffer(G2P, "_Particles", particles);
            cs.SetTexture(G2P, "_Velocity", velocity);
            RunParticle(G2P);
        }

        if (mat != null && mesh != null)
        {
            mat.SetBuffer("Result", particles);

            Bounds bbox = new(transform.position, new Vector3(setting.areaSize, setting.areaSize, setting.areaSize));
            Graphics.DrawMeshInstancedIndirect(mesh, 0, mat, bbox, argsBuffer);
        }
    }

    void SetScaledTextures(int kernelID)
    {
        cs.SetTexture(kernelID, "_ScaledMomentumX", scaledMomentumX);
        cs.SetTexture(kernelID, "_ScaledMomentumY", scaledMomentumY);
        cs.SetTexture(kernelID, "_ScaledMomentumZ", scaledMomentumZ);
        cs.SetTexture(kernelID, "_ScaledMass", scaledMass);
    }

    void RunParticle(int kernelID)
    {
        cs.Dispatch(kernelID, (setting.numParticles + 64 - 1)/64, 1, 1);
    }

    void RunGrid(int kernelID)
    {
        int tg = (setting.resolution + 3 + 8 - 1)/8;
        cs.Dispatch(kernelID, tg, tg, tg);
    }


    void OnDestroy()
    {
        scaledMomentumX?.Release();
        scaledMomentumY?.Release();
        scaledMomentumZ?.Release();
        scaledMass?.Release();
        velocity?.Release();
        particles?.Release();
        argsBuffer?.Release();
    }
}