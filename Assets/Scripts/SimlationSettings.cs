using System;
using UnityEngine;

[Serializable]
public class SimlationSettings
{
    [Header("Simulation Size")]
    public int numParticles = 10000;
    public float areaSize = 1f;
    public int resolution = 32;
    public int substeps = 20;
    [Header("Behaviour")]
    public float particleMass = 0.1f;
    public float particleVolume = 0.1f;
    public float bulkModulus = 20f;
    public float shearModulus = 5.0f;
    public float yieldStress = 0.5f;
    public float plasticViscosity = 0.25f;
    [Header("Interaction")]
    public float mouseSensitivity = 20f;
    public float mouseRadius = 0.5f;

    public void SetToComputeShader(ComputeShader cs)
    {
        cs.SetInt("_numParticles", numParticles);
        cs.SetInt("_GridNodes", resolution + 3);
        cs.SetFloat("_Dx", areaSize / resolution);
        cs.SetFloat("_areaSize", areaSize);
        cs.SetFloat("_particleMass", particleMass);
        cs.SetFloat("_particleVolume", particleVolume);
        cs.SetFloat("_BulkModulus", bulkModulus);
        cs.SetFloat("_ShearModulus", shearModulus);
        cs.SetFloat("_YieldStress", yieldStress);
        cs.SetFloat("_PlasticViscosity", plasticViscosity);
        cs.SetFloat("_MouseSensitivity", mouseSensitivity);
        cs.SetFloat("_MouseRadius", mouseRadius);
    }
}
