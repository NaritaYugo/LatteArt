#ifndef HASH_HLSL
#define HASH_HLSL


inline float3 Hash33(float3 p) {
    p = frac(p * float3(.1031, .1030, .0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yzz) * p.zyx);
}

inline float3 HashInsideSphere(float p, float R) {
    float3 rand = Hash33(p);
    float r = R * pow(rand[0], 0.3333);
    float a = 1 - 2 * rand[1];
    float b = sqrt(1 - a*a);
    float phi = 2 * PI * rand[2];

    return r * float3(b * cos(phi), a, b * sin(phi));
}

inline float3 Hash13(float p) { return Hash33(p.xxx); }

#endif