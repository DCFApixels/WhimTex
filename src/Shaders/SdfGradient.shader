Shader "Hidden/WhimTex/SdfGradient"
{
    Properties
    {
        _MainTex ("Distance Field", 2D) = "black" {}
        [HideInInspector] _FieldRegion ("Document region", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma multi_compile_local _ WHIMTEX_OUTLINE
            #pragma multi_compile_local _ WHIMTEX_SHARP_JOINS
            #include "UnityCG.cginc"
            #include "HdrColor.cginc"
            sampler2D _MainTex, _GradientLut, _ProfileLut;
            float4 _MainTex_TexelSize, _OutlineRange, _OutlineColor, _FillColor;
            float2 _ReduceUv, _BoxSpan;
            float4 _FieldRegion;
            float _AveragingColor, _ShadedInput;
            float4 _GradientLut_TexelSize;
            float _MaxDistance, _InsideDistance, _OutsideDistance, _ContourOffset;
            int _Position, _Inverted, _GradientWrapMode, _UseGradient, _MultiChannel, _DataOutput;
            #if defined(WHIMTEX_SHARP_JOINS)
            Texture2D<float4> _SharpJoins;
            float4 _SharpJoins_TexelSize, _SharpSource;
            float4 joinRecord(int index)
            {
                int stride = (int)_SharpJoins_TexelSize.z;
                return _SharpJoins.Load(int3(index % stride, index / stride, 0));
            }
            float2 planes(float2 p, float4 n) { return float2(dot(p, n.xy), dot(p, n.zw)); }
            float wedge(float2 d) { return max(d.x, d.y); }

            // A filtered sample inside a guarded tip can include texels on its
            // bevel. Predict those texels only for the ownership check.
            float cornerTexel(float2 r, float4 normals, float side, float cosine)
            {
                float2 d = planes(r, normals);
                if (side * dot(r, float2(-normals.y, normals.x)) >= 0 &&
                    side * dot(r, float2(-normals.w, normals.z)) <= 0)
                    return abs(d.x + d.y) / max(2 * cosine * cosine, 1e-6);
                return wedge(d);
            }

            // Convex and concave joins share one intersection test after orienting
            // the two planes towards the smaller wedge. Never extend a remote line.
            bool sharpJoin(float2 uv, float scalar, out float2 d, out float4 n, out float side)
            {
                d = 0; n = 0; side = 1;
                float2 size = _MainTex_TexelSize.zw;
                float2 p = floor(uv * size) - _SharpSource.xy;
                if (_SharpSource.z == 2) p -= floor(p / size) * size;
                if (_SharpSource.z == 3)
                {
                    float2 t = p + .5;
                    t -= floor(t / (2 * size)) * (2 * size);
                    p = clamp(min(t, 2 * size - t) - .5, 0, size - 1);
                }
                if (any(p < 0) || any(p >= size)) return false;
                int2 tile = (int2)p / 8;
                float4 ids = joinRecord(tile.y * (int)ceil(size.x / 8) + tile.x);
                bool found = false;
                [loop] for (int i = 0; i < 4 && ids.x > 0; ++i, ids = ids.yzwx)
                {
                    int id = (int)ids.x;
                    float4 vertex = joinRecord(id);
                    float2 r = p - vertex.xy;
                    if (dot(r, r) > vertex.z * vertex.z) continue;
                    float4 normals = vertex.w * joinRecord(id + 1);
                    float2 distances = planes(r, normals);
                    float cosine = .5 * length(normals.xy + normals.zw);
                    bool beveled = _SharpSource.w > 0 && cosine * _SharpSource.w < 1;
                    // A large bevel derivative can otherwise put a halo several
                    // pixels off the bisector in Outline's scalar AA pass.
                    #if defined(WHIMTEX_OUTLINE)
                    if (!beveled && abs(distances.x - distances.y) > 2.83) continue;
                    #else
                    if (abs(distances.x - distances.y) > 2.83) continue;
                    #endif
                    bool guarded = _SharpSource.w > 0 && cosine * min(4, _SharpSource.w) < 1;
                    if (guarded && distances.x + distances.y > 0)
                    {
                        #if defined(WHIMTEX_OUTLINE)
                        // Only the unexpanded boundary is independent of the miter limit.
                        if (all(_OutlineRange.xy != 0)) continue;
                        #else
                        continue;
                        #endif
                    }
                    // Verify that the stored field belongs to these flanks, including
                    // the error introduced by filtering a maximum of two planes.
                    float2 f = frac(p);
                    float2 a = distances - planes(f, normals);
                    float predicted = lerp(lerp(wedge(a), wedge(a + normals.xz), f.x),
                        lerp(wedge(a + normals.yw), wedge(a + normals.xz + normals.yw), f.x), f.y);
                    if (beveled)
                    {
                        float2 base = r - f;
                        predicted = lerp(lerp(cornerTexel(base, normals, vertex.w, cosine),
                            cornerTexel(base + float2(1, 0), normals, vertex.w, cosine), f.x),
                            lerp(cornerTexel(base + float2(0, 1), normals, vertex.w, cosine),
                            cornerTexel(base + 1, normals, vertex.w, cosine), f.x), f.y);
                    }
                    if (abs(predicted - scalar * vertex.w) > .125) continue;
                    if (found) return false;
                    found = true; d = distances; n = normals; side = vertex.w;
                }
                return found;
            }

            #if defined(WHIMTEX_OUTLINE)
            // Intersect the two half-planes with each scanline of a unit pixel.
            // Integrate along the dominant normal so even a very thin tip contributes.
            float2 joinCoverage(float2 d, float4 n, float side)
            {
                if (abs(n.y) + abs(n.w) > abs(n.x) + abs(n.z)) n = n.yxwz;
                float2 inv = rcp(float2(n.x == 0 ? 1e-6 : n.x, n.z == 0 ? 1e-6 : n.z));
                float2 total = 0;
                [loop] for (int i = 0; i < 8; i++)
                {
                    float2 row = d + n.yw * ((i + .5) / 8 - .5);
                    float2 a = (side * _OutlineRange.xy - row.x) * inv.x;
                    float2 b = (side * _OutlineRange.xy - row.y) * inv.y;
                    float2 lo = max(-.5, max(inv.x < 0 ? a : -.5, inv.y < 0 ? b : -.5));
                    float2 hi = min( .5, min(inv.x > 0 ? a :  .5, inv.y > 0 ? b :  .5));
                    total += max(0, hi - lo);
                }
                return side > 0 ? total / 8 : 1 - total / 8;
            }
            #endif
            #endif
            #if !defined(WHIMTEX_OUTLINE)
            float4 distanceColor(float d)
            {
                d -= _ContourOffset;
                if (_Position == 0) d = max(d, 0);
                else if (_Position == 1) d = max(-d, 0);
                else if (_Position == 2) d = abs(d);
                float t = saturate(_Position == 3 ? .5 + .5 * d / max(d < 0 ? _InsideDistance : _OutsideDistance, .0001) : d / _MaxDistance);
                if (_Inverted != 0) t = 1 - t;
                t = saturate(tex2Dlod(_ProfileLut, float4(lerp(.5 / 512, 1 - .5 / 512, t), .5, 0, 0)).r);
                if (_UseGradient == 0) return float4(t.xxx, 1);
                if (_GradientWrapMode == 1) t = frac(t);
                else if (_GradientWrapMode == 2) t = 1 - abs(frac(t * .5) * 2 - 1);
                float u = lerp(.5 * _GradientLut_TexelSize.x, 1 - .5 * _GradientLut_TexelSize.x, t);
                float4 c = tex2Dlod(_GradientLut, float4(u, .5, 0, 0));
                c.rgb = SpriteDecode(c.rgb);
                return c;
            }
            #endif
            float4 shade(float2 uv)
            {
                float4 field = tex2Dlod(_MainTex, float4(uv, 0, 0));
                #if defined(WHIMTEX_OUTLINE)
                float d = field.r;
                float2 texel = _MainTex_TexelSize.xy;
                float dx = max(abs(d - tex2Dlod(_MainTex, float4(uv - float2(texel.x, 0), 0, 0)).r),
                               abs(d - tex2Dlod(_MainTex, float4(uv + float2(texel.x, 0), 0, 0)).r));
                float dy = max(abs(d - tex2Dlod(_MainTex, float4(uv - float2(0, texel.y), 0, 0)).r),
                               abs(d - tex2Dlod(_MainTex, float4(uv + float2(0, texel.y), 0, 0)).r));
                float transition = max(max(1, dx + dy), _OutlineRange.z);
                float2 coverage = 1 - saturate((d - _OutlineRange.xy) / transition + .5);
                #if defined(WHIMTEX_SHARP_JOINS)
                float2 local; float4 normals; float side;
                if (_OutlineRange.z < 2 && min(abs(d - _OutlineRange.x), abs(d - _OutlineRange.y)) < transition &&
                    sharpJoin(uv, d, local, normals, side))
                {
                    float2 amount = saturate(2 - _OutlineRange.z);
                    if (_SharpSource.w > 0 && local.x + local.y > 0 &&
                        length(normals.xy + normals.zw) * min(4, _SharpSource.w) < 2)
                        amount *= float2(_OutlineRange.x == 0, _OutlineRange.y == 0);
                    coverage = lerp(coverage, joinCoverage(local, normals, side), amount);
                    coverage.y = max(coverage.x, coverage.y);
                }
                #endif
                float border = (coverage.y - coverage.x) * _OutlineColor.a;
                float fill = coverage.x * _FillColor.a * _OutlineRange.w;
                float alpha = border + fill;
                return float4(alpha > 0 && _OutlineRange.w > 0 ? (_OutlineColor.rgb * border + _FillColor.rgb * fill) / alpha : _OutlineColor.rgb, alpha);
                #else
                if (_DataOutput != 0) return saturate(.5 + .5 * field / _MaxDistance);
                #if defined(WHIMTEX_SHARP_JOINS)
                float2 local; float4 normals; float side;
                if ((_UseGradient != 0 || any(frac(_SharpSource.xy))) && sharpJoin(uv, field.r, local, normals, side))
                {
                    // Average the mapped colors only where a single pixel sees both flanks.
                    float2 delta = abs(normals.xy - normals.zw);
                    if (_UseGradient != 0 && abs(local.x - local.y) < .5 * (delta.x + delta.y))
                    {
                        float4 sum = 0;
                        float3 rgb = 0;
                        [loop] for (int i = 0; i < 8; i++)
                        {
                            float2 tap = (float2(i, (3 * i) % 8) - 3.5) / 8;
                            float4 c = distanceColor(side * wedge(local + planes(tap, normals)));
                            sum += c;
                            rgb += c.rgb * c.a;
                        }
                        return float4(sum.a > 0 ? rgb / sum.a : sum.rgb / 8, sum.a / 8);
                    }
                    field.r = side * wedge(local);
                }
                #endif
                return distanceColor(_MultiChannel != 0 ? max(min(field.r, field.g), min(max(field.r, field.g), field.b)) : field.r);
                #endif
            }
            float4 sampleOutput(float2 uv)
            {
                if (_ShadedInput > .5) return tex2Dlod(_MainTex, float4(uv, 0, 0));
                return shade(uv);
            }
            float4 boxOutput(float2 uv)
            {
                float2 center = uv * _MainTex_TexelSize.zw;
                // A preserved or magnified axis keeps its original point sample.
                float2 lo = float2(_BoxSpan.x > 0 ? center.x - .5 * _BoxSpan.x : floor(center.x),
                                   _BoxSpan.y > 0 ? center.y - .5 * _BoxSpan.y : floor(center.y));
                float2 span = max(1, _BoxSpan), hi = lo + span, first = floor(lo);
                float3 offsets = float3(0, 1, 2);
                float3 wx = saturate(min(hi.x, first.x + offsets + 1) - max(lo.x, first.x + offsets));
                float3 wy = saturate(min(hi.y, first.y + offsets + 1) - max(lo.y, first.y + offsets));
                float4 sum = 0;
                float3 premultiplied = 0;
                for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                {
                    float weight = wx[x] * wy[y];
                    if (weight > 0)
                    {
                        float2 tap = (first + float2(x + .5, y + .5)) / _MainTex_TexelSize.zw;
                        float4 color = sampleOutput(tap);
                        sum += color * weight;
                        if (_AveragingColor > .5) premultiplied += color.rgb * (color.a * weight);
                    }
                }
                float4 mean = sum / (span.x * span.y);
                if (_AveragingColor > .5 && sum.a > 0) mean.rgb = premultiplied / sum.a;
                return mean;
            }
            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv * _FieldRegion.xy + _FieldRegion.zw;
                if (!any(_ReduceUv)) return sampleOutput(uv);
                if (any(_BoxSpan)) return boxOutput(uv);
                float4 a = sampleOutput(uv - _ReduceUv), b = sampleOutput(uv + _ReduceUv);
                float4 c = sampleOutput(uv + float2(_ReduceUv.x, -_ReduceUv.y));
                float4 d = sampleOutput(uv + float2(-_ReduceUv.x, _ReduceUv.y));
                float4 sum = a + b + c + d;
                float4 mean = .25 * sum;
                if (_AveragingColor > .5 && sum.a > 0)
                    mean.rgb = (a.rgb * a.a + b.rgb * b.a + c.rgb * c.a + d.rgb * d.a) / sum.a;
                return mean;
            }
            ENDCG
        }
    }
}
