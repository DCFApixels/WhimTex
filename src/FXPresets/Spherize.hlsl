// @whimtex-effect Distortion/Spherize
// @preset("9282c53b6b5744ba9e78053b56e6d67d", 1)
// @control(_Strength)
// @group("Distortion")
// @icon("../Editor/Icons/FX/Distortion.svg")
// @group(Spherize Mode; _Mode)
// @param hidden enum _Mode = 0 {Classic: 0, Sphere: 1} // Classic is the current unbounded radial distortion. Sphere wraps the image over a sphere and clips outside its circular edge.
// @param float _Strength = 0.5 [~-1 .. ~1] // Positive values bulge; negative values pinch. Zero removes distortion but keeps the circular clip in Sphere mode.
// @param transform2D _Area
// @param enum _Tiling = Clamp {Clamp: 0, Repeat: 1, Mirror: 2, Clip: 3} // Sampling outside the input image: extend its edge, repeat, mirror, or return transparency.
// @endgroup

#include "Packages/com.dcfapixels.whimtex/src/Shaders/GraphSpherize.hlsl"

float4 ApplyFX(PinnedUV uv, float4 color)
{
    float2 p = (_Area_ToLocal(uv) - 0.5) * 2.0;
    float4 result = color;

    if (_Mode < 0.5)
    {
        if (_Strength != 0)
        {
            float exponent = exp2(_Strength);
            // The epsilon only protects the center; the radius is not limited to the frame.
            float scale = pow(max(dot(p, p), 1e-12), 0.5 * (exponent - 1.0));
            result = SampleInput(_Area_ToInput(0.5 + p * scale * 0.5), _Tiling);
        }
    }
    else
    {
        float radius = length(p);
        float2 warped = GraphSpherizeWarp(p, radius, _Strength);
        result = SampleInput(_Area_ToInput(0.5 + warped * 0.5), _Tiling);
        result.a *= GraphSpherizeMask(radius, fwidth(radius));
    }

    return result;
}
