#ifndef GREED_CORRIDOR_LIGHTING
#define GREED_CORRIDOR_LIGHTING

float3 GreedTorchLight(float3 course, float3 normal, float3 lamp)
{
    float3 delta = lamp - course;
    float squaredDistance = dot(delta, delta);
    float facing = saturate(dot(normal, delta) * rsqrt(max(0.01, squaredDistance)));
    float falloff = 1.0 / (1.0 + squaredDistance * 0.37);
    return float3(1.57, 0.92, 0.46) * (0.19 + facing * 0.81) * falloff;
}

float3 GreedCorridorLight(float3 course, float3 normal)
{
    float behind = floor((course.z - 1.0) * 0.25) * 4.0 + 1.0;
    float ahead = behind + 4.0;
    float between = smoothstep(0.0, 1.0, (course.z - behind) * 0.25);
    float3 leftBehind = GreedTorchLight(course, normal, float3(-3.00, 2.96, behind));
    float3 rightBehind = GreedTorchLight(course, normal, float3(3.00, 2.96, behind));
    float3 leftAhead = GreedTorchLight(course, normal, float3(-3.00, 2.96, ahead));
    float3 rightAhead = GreedTorchLight(course, normal, float3(3.00, 2.96, ahead));
    float3 torches = lerp(leftBehind + rightBehind, leftAhead + rightAhead, between);
    float upperFill = saturate(normal.y * 0.60 + 0.40);
    float vaultDepth = frac(course.z / 32.0) * 32.0;
    float skylight = smoothstep(16.0, 20.5, vaultDepth) * (1.0 - smoothstep(28.0, 32.0, vaultDepth));
    skylight *= (0.38 + 0.62 * upperFill) / (1.0 + course.x * course.x * 0.16);
    return float3(0.39, 0.49, 0.56) + upperFill * float3(0.26, 0.25, 0.22) + torches
        + skylight * float3(0.18, 0.25, 0.29);
}

float3 GreedCorridorAir(float3 color, float distance)
{
    float haze = smoothstep(7.0, 55.0, distance);
    float3 air = lerp(float3(0.20, 0.28, 0.29), float3(0.067, 0.110, 0.125), haze * haze);
    return lerp(color, air, haze);
}

#endif
