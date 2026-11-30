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
                float border = (coverage.y - coverage.x) * _OutlineColor.a;
                float fill = coverage.x * _FillColor.a * _OutlineRange.w;
                float alpha = border + fill;
                return float4(alpha > 0 && _OutlineRange.w > 0 ? (_OutlineColor.rgb * border + _FillColor.rgb * fill) / alpha : _OutlineColor.rgb, alpha);
                #else
                if (_DataOutput != 0) return saturate(.5 + .5 * field / _MaxDistance);
                float d = (_MultiChannel != 0 ? max(min(field.r, field.g), min(max(field.r, field.g), field.b)) : field.r) - _ContourOffset;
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
                [unroll] for (int y = 0; y < 3; y++)
                [unroll] for (int x = 0; x < 3; x++)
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
