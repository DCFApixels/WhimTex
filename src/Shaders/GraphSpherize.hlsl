float2 GraphSpherizeWarp(float2 p, float radius, float strength)
{
    float clampedRadius = saturate(radius);
    float sphericalRadius = strength >= 0.0
        ? asin(clampedRadius) * 0.6366197723675814
        : sin(clampedRadius * 1.5707963267948966);
    float magnitude = abs(strength);
    float sampleRadius = lerp(radius, sphericalRadius, min(magnitude, 1.0));
    float excessStrength = max(magnitude - 1.0, 0.0);
    if (strength >= 0.0)
        sampleRadius *= exp2(-excessStrength * (1.0 - sampleRadius));
    else
        sampleRadius = 1.0 - (1.0 - sampleRadius) * exp2(-excessStrength * sampleRadius);
    return p * (sampleRadius / max(radius, 1e-6));
}

float2 GraphSpherizeUV(float2 uv, float2 center, float radius, float strength)
{
    if (radius <= 0.0 || strength == 0.0) return uv;
    float2 p = (uv - center) / radius;
    return center + GraphSpherizeWarp(p, length(p), strength) * radius;
}

float GraphSpherizeRadius(float2 uv, float2 center, float radius)
{
    return length((uv - center) / (radius > 0.0 ? radius : 1.0));
}

float GraphSpherizeMask(float radius, float footprint)
{
    float edge = max(footprint, 1e-4);
    return 1.0 - smoothstep(1.0 - edge, 1.0 + edge, radius);
}
