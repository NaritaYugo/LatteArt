using UnityEngine;
using System.Runtime.InteropServices;
using UnityEngine.InputSystem;

public class MpmManager : MonoBehaviour
{
    [SerializeField] private ComputeShader cs;
    [SerializeField] private Mesh mesh;
    [SerializeField] private Material mat;
    [Header("Simulation Size")]
    [SerializeField] private int m_NumParticles = 10000;
    [SerializeField] private float m_AreaSize = 1f;
    [SerializeField] private int m_Resolution = 32;
    [SerializeField] private int m_Substeps = 20;
    [Header("Behaviour")]
    [SerializeField] private float m_ParticleMass = 0.1f;
    [SerializeField] private float m_ParticleVolume = 0.1f;
    [SerializeField] private float m_BulkModulus = 20f;
    [SerializeField] private float m_ShearModulus = 5.0f;
    [SerializeField] private float m_YieldStress = 0.5f;
    [SerializeField] private float m_PlasticViscosity = 0.25f;
    [Header("Interaction")]
    [SerializeField] private float m_MouseSensitivity = 20f;
    [SerializeField] private float m_MouseRadius = 0.5f;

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
    private Camera mainCamera;
    private Vector2 prevMousePos;

    void Start()
    {   
        mainCamera = Camera.main;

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

        cs.SetInt("_NumParticles", m_NumParticles);
        cs.SetInt("_GridNodes", m_Resolution + 3);
        cs.SetFloat("_Dx", m_AreaSize / m_Resolution);
        cs.SetFloat("_AreaSize", m_AreaSize);
        cs.SetFloat("_ParticleMass", m_ParticleMass);
        cs.SetFloat("_ParticleVolume", m_ParticleVolume);
        cs.SetFloat("_BulkModulus", m_BulkModulus);
        cs.SetFloat("_ShearModulus", m_ShearModulus);
        cs.SetFloat("_YieldStress", m_YieldStress);
        cs.SetFloat("_PlasticViscosity", m_PlasticViscosity);
        cs.SetFloat("_MouseSensitivity", m_MouseSensitivity);
        cs.SetFloat("_MouseRadius", m_MouseRadius);
    }

    RenderTexture CreateRT(RenderTextureFormat renderTextureFormat)
    {
        // グリッドの頂点に配置し、左右ひとつずつ追加(27点補間のため)
        RenderTexture rt = new (m_Resolution + 3, m_Resolution + 3, 0, renderTextureFormat)
        {
            dimension = UnityEngine.Rendering.TextureDimension.Tex3D,
            volumeDepth = m_Resolution + 3,
            enableRandomWrite = true
        };
        rt.Create();
        return rt;
    }
    
    void InitializeComputeBuffer()
    {
        particles = new ComputeBuffer(m_NumParticles, Marshal.SizeOf(typeof(Particle)));

        Particle[] data = new Particle[m_NumParticles];
        for (int i = 0; i < m_NumParticles; i++)
        {
            float randX = Random.Range(0.1f, 0.8f) * m_AreaSize;
            float randY = Random.Range(0.1f, 0.8f) * m_AreaSize;
            float randZ = Random.Range(0.1f, 0.8f) * m_AreaSize;
            data[i].position = new Vector3(randX, randY, randZ);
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
        args[1] = (uint)m_NumParticles;
        args[2] = mesh.GetIndexStart(0);
        args[3] = mesh.GetBaseVertex(0);
        args[4] = 0;

        argsBuffer = new ComputeBuffer(1, args.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
        argsBuffer.SetData(args);
    }
    

    void Update()
    {
        if (Mouse.current == null) return;

        Vector2 mousePos = new(-1f, -1f);
        Vector2 mouseVel = Vector2.zero;
        if (Mouse.current.leftButton.isPressed)
        {
            Vector2 screenPosition = Mouse.current.position.ReadValue();
            Ray ray = mainCamera.ScreenPointToRay(screenPosition);

            Plane plane = new(Vector3.up, Vector3.zero);

            if (plane.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                mousePos = new Vector2(hit.x, hit.z);
            }

            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                mouseVel = Vector2.zero;
            } else {
                mouseVel = (mousePos - prevMousePos) / Time.deltaTime;
            }

            prevMousePos = mousePos;
        }
        
        cs.SetFloats("_MousePositionXZ", mousePos.x, mousePos.y);
        cs.SetFloats("_MouseVelocityXZ", mouseVel.x, mouseVel.y);

        cs.SetFloat("_Dt", Time.deltaTime / m_Substeps);

        for (int i = 0; i < m_Substeps; ++i)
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

            Bounds bbox = new(transform.position, new Vector3(m_AreaSize, m_AreaSize, m_AreaSize));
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
        cs.Dispatch(kernelID, (m_NumParticles + 64 - 1)/64, 1, 1);
    }

    void RunGrid(int kernelID)
    {
        int tg = (m_Resolution + 3 + 8 - 1)/8;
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