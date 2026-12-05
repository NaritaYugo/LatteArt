#ifndef BLUR_HLSL
#define BLUR_HLSL

float GaussianWeight(int offsetS, float centerDepth, float targetDepth, float sigmaS, float sigmaD) {
    float screen = (float)(offsetS * offsetS) / (2 * sigmaS * sigmaS);

    float offsetD = targetDepth - centerDepth;
    float depth = (float)(offsetD * offsetD) / (2 * sigmaD * sigmaD);

    return exp(-(screen + depth));
}

#endif