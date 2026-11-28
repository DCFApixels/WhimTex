float2 GraphHalftoneRotate(float2 pixel, float angleDegrees)
{
    float angle = radians(angleDegrees);
    float sine, cosine;
    sincos(angle, sine, cosine);
    return float2(cosine * pixel.x - sine * pixel.y,
                  sine * pixel.x + cosine * pixel.y);
}

float2 GraphHalftoneScreenPosition(float2 pixel, float size, float angleDegrees)
{
    return GraphHalftoneRotate(pixel, angleDegrees) / max(size, 1.0);
}

float2 GraphHalftoneCellCenter(float2 screen, float size, float angleDegrees)
{
    float2 center = (floor(screen) + 0.5) * max(size, 1.0);
    return GraphHalftoneRotate(center, -angleDegrees);
}

float GraphHalftoneCircleCoverage(float radius)
{
    float radiusSq = radius * radius;
    float cornerReach = sqrt(max(radiusSq - 0.25, 0.0));
    float cornerAngle = atan2(cornerReach, 0.5);
    return radiusSq * (3.14159265 - 4.0 * cornerAngle) + 2.0 * cornerReach;
}

float GraphHalftoneThreshold(float2 screen, float shape)
{
    float2 cell = frac(screen) - 0.5;
    if (shape < 0.5)
        return GraphHalftoneCircleCoverage(length(cell));
    if (shape < 1.5)
    {
        float squareRadius = max(abs(cell.x), abs(cell.y));
        return 4.0 * squareRadius * squareRadius;
    }
    return 2.0 * abs(cell.y);
}

float GraphHalftoneScreenMask(float threshold, float coverage, float edge)
{
    return 1.0 - smoothstep(coverage - edge, coverage + edge, threshold);
}

float GraphHalftoneCoverage(float ink, float2 range)
{
    return lerp(saturate(range.x), saturate(range.y), saturate(ink));
}

float GraphHalftoneMask(float threshold, float coverage, float footprint, float softness, bool inverted)
{
    if (coverage <= 0.0) return 0.0;
    if (coverage >= 1.0) return 1.0;
    float edge = max(footprint, 1e-4) + saturate(softness);
    return inverted ? 1.0 - GraphHalftoneScreenMask(threshold, 1.0 - coverage, edge)
                    : GraphHalftoneScreenMask(threshold, coverage, edge);
}
