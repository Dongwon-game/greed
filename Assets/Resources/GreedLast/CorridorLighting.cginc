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
    float vaultDepth = frac(course.z / 96.0) * 96.0;
    float gallery = smoothstep(16.0, 20.5, vaultDepth) * (1.0 - smoothstep(44.0, 48.0, vaultDepth));
    float skylight = gallery * (0.42 + 0.58 * upperFill) / (1.0 + course.x * course.x * 0.28);
    float sanctuary = smoothstep(39.0, 45.4, vaultDepth) * (1.0 - smoothstep(47.0, 53.0, vaultDepth));
    return float3(0.47, 0.52, 0.55) + upperFill * float3(0.25, 0.25, 0.24) + torches
        + skylight * float3(0.18, 0.27, 0.37) + sanctuary * float3(0.28, 0.20, 0.13);
}

float3 GreedCorridorAir(float3 color, float distance)
{
    float haze = smoothstep(13.0, 59.0, distance);
    float3 air = lerp(float3(0.20, 0.28, 0.29), float3(0.067, 0.110, 0.125), haze * haze);
    return lerp(color, air, haze);
}

#endif
