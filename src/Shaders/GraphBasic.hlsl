float4 GraphRangeMask(float4 value, float center, float width, float feather, int falloff)
{
    if (width <= 0) return 0;
    float radius = width * 0.5;
    float edge = clamp(feather, 0, radius);
    float4 distance = abs(value - center);
    float4 mask = saturate((radius - distance) / (edge > 0 ? edge : 1));
    if (falloff == 1) mask = mask * mask * (3 - 2 * mask);
    return edge > 0 ? mask : step(distance, radius);
}
float2 GraphTransform(float2 uv, float2 offset, float2 scale, float rotation, float2 center)
{
    float s, c; sincos(radians(rotation), s, c); float2 p = (uv-center)*scale;
    return float2(c*p.x-s*p.y,s*p.x+c*p.y)+center+offset;
}
float4 GraphGatherFootprint(float2 uv, float2 size, float2 offset)
{
    float2 lower = floor(uv * size - 0.5) + trunc(offset);
    return float4(lower, lower + 1.0);
}
float4 GraphVectorProjection(float4 a, float4 b)
{
    float scale = max(max(abs(b.x), abs(b.y)), max(abs(b.z), abs(b.w)));
    if (scale == 0.0) return 0.0;
    b /= scale;
    return b * (dot(a, b) / dot(b, b));
}
float GraphFresnelEffect(float3 normal, float3 viewDir, float power)
{
    float normalLength2 = dot(normal, normal), viewLength2 = dot(viewDir, viewDir);
    float cosine = dot(normal * rsqrt(max(normalLength2, 1e-20)), viewDir * rsqrt(max(viewLength2, 1e-20)));
    return power <= 0.0 ? 1.0 : pow(1.0 - saturate(cosine), power);
}
float GraphSphereMask(float4 coords, float4 center, float radius, float hardness)
{
    float distanceToCenter = length(coords - center);
    float width = 1.0 - saturate(hardness);
    return width > 0.0 ? 1.0 - saturate((distanceToCenter - radius) / width) : step(distanceToCenter, radius);
}
float2 GraphFlipbook(float2 uv,float columns,float rows,float frame,int rowOrder)
{
    // Integer dimensions in [1,4096]; the product remains exactly representable.
    float2 grid=clamp(floor(float2(columns,rows)),1,4096);
    float count=grid.x*grid.y;
    frame=floor(frame); frame-=floor(frame/count)*count;
    float row=floor(frame/grid.x), column=frame-row*grid.x;
    if(rowOrder==1) row=grid.y-1-row;
    // Row order changes the frame numbering; local UV orientation is preserved.
    return (uv+float2(column,row))/grid;
}

float4 GraphEditChannels(float4 value,int mask,int operation)
{
    [unroll] for(int lane=0;lane<4;lane++)
    {
        bool selected=(mask&(1<<lane))!=0;
        if(operation==0) value[lane]=selected ? value[lane] : 0;
        else if(selected) value[lane]=operation==1 ? -value[lane] : 1-value[lane];
    }
    return value;
}
