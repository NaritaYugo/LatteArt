using UnityEngine;
using System.Runtime.InteropServices;

public class MpmManager : MonoBehaviour
{
    [SerializeField] private ComputeShader compute;
    [SerializeField] private Mesh mesh;
    [SerializeField] private Material mat;
    [SerializeField] private int m_ParticleCount = 10000;
    [SerializeField] private Vector3 m_AreaSize = new (20f, 15f, 10f);

    public struct Particle{
        public Vector3 position;
        public Vector3 velocity;
    }

    private int CSMain;
    private ComputeBuffer computeBuffer, argsBuffer;


    void Start()
    {   
        CSMain = compute.FindKernel("CSMain");

        InitializeComputeBuffer();
        InitializeArgsBuffer();

        compute.SetBuffer(CSMain, "Result", computeBuffer);
    }
    
    void InitializeComputeBuffer()
    {
        computeBuffer = new ComputeBuffer(m_ParticleCount, Marshal.SizeOf(typeof(Particle)));

        Particle[] data = new Particle[m_ParticleCount];
        for (int i = 0; i < m_ParticleCount; i++)
        {
            float randX = Random.Range(-m_AreaSize.x, m_AreaSize.x) * 0.5f;
            float randY = Random.Range(-m_AreaSize.y, m_AreaSize.y) * 0.5f;
            float randZ = Random.Range(-m_AreaSize.z, m_AreaSize.z) * 0.5f;
            data[i].position = new Vector3(randX, randY, randZ);
            data[i].velocity = Random.insideUnitSphere;
        }
        computeBuffer.SetData(data);
    }

    void InitializeArgsBuffer()
    {
        uint[] args = new uint[5];
        args[0] = (uint)mesh.GetIndexCount(0); // 描画するメッシュ1つあたりのインデックス数
        args[1] = (uint)m_ParticleCount;         // 描画するパーティクルの総数
        args[2] = (uint)mesh.GetIndexStart(0); // インデックスバッファ内の描画開始オフセット
        args[3] = (uint)mesh.GetBaseVertex(0); // 頂点バッファ内のベース頂点オフセット
        args[4] = 0;                           // インスタンスIDの開始オフセット

        argsBuffer = new ComputeBuffer(1, args.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
        argsBuffer.SetData(args);
    }
    

    void Update()
    {
        // 変数の送信
        compute.SetInt("_ParticleCount", m_ParticleCount);
        compute.SetFloat("t", Time.time);
        compute.SetFloat("dt", Time.deltaTime);
        compute.SetFloats("_AreaSize", m_AreaSize.x, m_AreaSize.y, m_AreaSize.z);

        // カーネルの実行
        Run(compute, CSMain, m_ParticleCount, 1, 1);

        // 描画指示
        if (mat != null && mesh != null)
        {
            mat.SetBuffer("Result", computeBuffer);

            Bounds bbox = new(transform.position, m_AreaSize);
            Graphics.DrawMeshInstancedIndirect(
                mesh,      // 1つ1つの3Dモデル
                0,         // 描画対象のサブメッシュ番号(単一マテリアルなら0)
                mat,       // 描画用マテリアル
                bbox,      // パーティクルが存在する範囲; これがカメラ外に出たら描画が省略される
                argsBuffer // 引数バッファ
            );
        }
    }

    void Run(ComputeShader cs, int kernelID, int sizeX, int sizeY, int sizeZ)
    {
        cs.GetKernelThreadGroupSizes(kernelID, out uint x, out uint y, out uint z);
        cs.Dispatch(kernelID, (int)((sizeX + x - 1)/x), (int)((sizeY + y - 1)/y), (int)((sizeZ + z - 1)/z));
    }


    void OnDestroy()
    {
        computeBuffer?.Release();
        argsBuffer?.Release();
    }
}