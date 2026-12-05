using System;
using UnityEngine;

[Serializable]
public class SsfrSettings
{
    [Header("Simulation Size")]
    public float debugNearClipDepth = 1f;
    public float debugFarClipDepth = 3f;
    public float blurWeightScreen = 1.5f;
    public float blurWeightDepth = 0.01f;
    public int blurRange = 3;

    public void SetToMaterial(Material mat)
    {
        mat.SetFloat("_DebugNear", debugNearClipDepth);
        mat.SetFloat("_DebugFar", debugFarClipDepth);
        mat.SetFloat("_SigmaS", blurWeightScreen);
        mat.SetFloat("_SigmaD", blurWeightDepth);
        mat.SetInt("_BlurRange", blurRange);
    }
}
