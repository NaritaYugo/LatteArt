using System;
using UnityEngine;

[Serializable]
public class SsfrSettings
{
    [Header("Blur Settings")]
    public float particleScale = 0.03f;
    public float blurWeightScreen = 1.5f;
    public float blurWeightDepth = 0.01f;
    public int depthBlurRange = 5;
    public int thicknessBlurRange = 1;

    public void SetToMaterial(Material mat)
    {
        mat.SetFloat("_Scale", particleScale);
        mat.SetFloat("_SigmaS", blurWeightScreen);
        mat.SetFloat("_SigmaD", blurWeightDepth);
        mat.SetInt("_DepthBlurRange", depthBlurRange);
        mat.SetInt("_ThicknessBlurRange", thicknessBlurRange);
    }
}
