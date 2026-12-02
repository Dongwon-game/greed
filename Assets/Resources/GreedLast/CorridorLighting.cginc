#ifndef GREED_CORRIDOR_LIGHTING
#define GREED_CORRIDOR_LIGHTING

float3 GreedTorchLight(float3 course, float3 normal, float3 lamp)
{
    float3 delta = lamp - course;
    float squaredDistance = dot(delta, delta);
    float facing = saturate(dot(normal, delta) * rsqrt(max(0.01, squaredDistance)));
    float falloff = 1.0 / (1.0 + squaredDistance * 0.37);
    return float3(1.38, 0.87, 0.48) * (0.13 + facing * 0.87) * falloff;
}

float GreedGalleryTorch(float distance, float side)
{
    float phase = frac(distance / 96.0) * 96.0;
    float gallery = step(16.0, phase) * (1.0 - step(48.0, phase));
    float leftSide = 1.0 - step(0.5, frac((distance - 1.0) / 8.0));
    return lerp(1.0, side < 0.0 ? leftSide : 1.0 - leftSide, gallery);
}

float GreedVaultLight(float3 course)
{
    float depth = frac(course.z / 96.0) * 96.0;
    float drop = 7.90 - clamp(course.y, 0.0, 7.90);
    float width = 0.36 + drop * 0.105;
    float across = 1.0 - smoothstep(width * 0.44, width, abs(course.x + 0.16 - drop * 0.25));
    float centerZ = 34.3 - drop * 0.73;
    float first = 1.0 - smoothstep(0.65 + drop * 0.12, 1.55 + drop * 0.24, abs(depth - centerZ));
    float second = (1.0 - smoothstep(0.65 + drop * 0.12, 1.55 + drop * 0.24, abs(depth - (centerZ + 7.8)))) * 0.68;
    return across * max(first, second);
}

float3 GreedCorridorLight(float3 course, float3 normal)
{
    float behind = floor((course.z - 1.0) * 0.25) * 4.0 + 1.0;
    float ahead = behind + 4.0;
    float between = smoothstep(0.0, 1.0, (course.z - behind) * 0.25);
    float3 leftBehind = GreedTorchLight(course, normal, float3(-3.00, 2.96, behind)) * GreedGalleryTorch(behind, -1.0);
    float3 rightBehind = GreedTorchLight(course, normal, float3(3.00, 2.96, behind)) * GreedGalleryTorch(behind, 1.0);
    float3 leftAhead = GreedTorchLight(course, normal, float3(-3.00, 2.96, ahead)) * GreedGalleryTorch(ahead, -1.0);
    float3 rightAhead = GreedTorchLight(course, normal, float3(3.00, 2.96, ahead)) * GreedGalleryTorch(ahead, 1.0);
    float3 torches = lerp(leftBehind + rightBehind, leftAhead + rightAhead, between);
    float upperFill = saturate(normal.y * 0.60 + 0.40);
    float vaultDepth = frac(course.z / 96.0) * 96.0;
    float gallery = smoothstep(16.0, 20.5, vaultDepth) * (1.0 - smoothstep(44.0, 48.0, vaultDepth));
    float skylight = gallery * (0.36 + 0.64 * upperFill) / (1.0 + course.x * course.x * 0.54);
    float beam = GreedVaultLight(course) * saturate(normal.y * 0.65 + 0.35);
    float sanctuary = smoothstep(38.0, 44.2, vaultDepth) * (1.0 - smoothstep(48.7, 55.0, vaultDepth));
    return float3(0.37, 0.32, 0.31) + upperFill * float3(0.22, 0.20, 0.20) + torches
        + skylight * float3(0.12, 0.16, 0.24) + beam * float3(0.21, 0.28, 0.40)
        + sanctuary * float3(0.32, 0.23, 0.14);
}

float3 GreedCorridorAir(float3 color, float distance)
{
    float haze = smoothstep(11.0, 60.0, distance) * 0.90;
    float3 air = lerp(float3(0.24, 0.26, 0.28), float3(0.104, 0.136, 0.151), haze);
    return lerp(color, air, haze);
}

float GreedShaftFog(float3 position, float3 towardEye)
{
    float distance = length(towardEye);
    float volume = 0.0;
    [unroll] for (int i = 0; i < 8; ++i)
    {
        float3 samplePoint = position + towardEye * ((i + 0.5) / 8.0);
        volume += GreedVaultLight(samplePoint) * smoothstep(0.13, 1.0, samplePoint.y);
    }
    return 1.0 - exp(-volume * min(distance, 37.0) * 0.007);
}

#endif
