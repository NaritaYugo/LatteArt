using System;
using UnityEngine;

[Serializable]
public class SimlationSettings
{
    [Header("Simulation Size")]
    public int particleCapacity = 10000;
    public float areaSize = 1f;
    public int resolution = 32;
    public int substeps = 20;
    public int paintResolution = 128;
    [Header("Behaviour")]
    public float particleMass = 0.1f;
    public float particleVolume = 0.1f;
    public float bulkModulus = 20f;
    public float shearModulus = 5.0f;
    public float yieldStress = 0.5f;
    public float plasticViscosity = 0.25f;
    public float frictionSensitivity = 3f;
    [Min(0f)] public float coffeeStainRate = 0.75f;
    [Header("Interaction")]
    public float mouseSensitivity = 20f;
    public float mouseRadius = 0.5f;
    public int particleGenerationRate = 300;
    public float particleGenerationRadius = 0.1f;

    public float ContainerRadius => 0.45f * areaSize;

    public void SetToComputeShader(ComputeShader cs)
    {
        cs.SetInt("_ParticleCapacity", particleCapacity);
        cs.SetInt("_GridNodes", resolution + 3);
        cs.SetFloat("_Dx", areaSize / resolution);
        cs.SetFloat("_AreaSize", areaSize);
        cs.SetFloat("_ContainerRadius", ContainerRadius);
        cs.SetFloat("_ParticleMass", particleMass);
        cs.SetFloat("_ParticleVolume", particleVolume);
        cs.SetFloat("_BulkModulus", bulkModulus);
        cs.SetFloat("_ShearModulus", shearModulus);
        cs.SetFloat("_YieldStress", yieldStress);
        cs.SetFloat("_PlasticViscosity", plasticViscosity);
        cs.SetFloat("_FrictionSensitivity", frictionSensitivity);
        cs.SetFloat("_CoffeeStainRate", coffeeStainRate);
        cs.SetFloat("_MouseSensitivity", mouseSensitivity);
        cs.SetFloat("_MouseRadius", mouseRadius);
        cs.SetFloat("_PaintTexResolution", paintResolution);
    }
}
