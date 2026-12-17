#ifndef MATH_HLSL
#define MATH_HLSL

inline float sq(float a) { return a * a; }
inline float sq(float2 a) { return dot(a, a); }
inline float sq(float3 a) { return dot(a, a); }
inline float sq(float4 a) { return dot(a, a); }

inline float Trace(float3x3 A) {
    return A[0][0] + A[1][1] + A[2][2];
}

inline float SquareSum(float3x3 A) {
    float sum = 0;
    for (int i = 0; i < 3; ++i) {
        sum += sq(A[i]);
    }
    return sum;
}

inline void BSplineWeight(float3 f, out float3 w[3]) {
    w[0] = 0.5 * (1.5 - f) * (1.5 - f);
    w[1] = 0.75 - (f - 1) * (f - 1);
    w[2] = 0.5 * (f - 0.5) * (f - 0.5);
}

#endif