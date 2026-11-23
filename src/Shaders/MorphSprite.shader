Shader "WhimTex/Sprites/Baked Morph"
{
    Properties
    {
        [PerRendererData] _MainTex ("Frame A (Sprite)", 2D) = "white" {}
        [NoScaleOffset] _ToTex ("Frame B", 2D) = "white" {}
        [NoScaleOffset] _MorphMap ("Morph Map (A Space)", 2D) = "black" {}
        _Progress ("Progress", Range(0, 1)) = 0
        [Toggle] _ClampEdges ("Extend Opaque Frame Edges", Float) = 0
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex SpriteVert
            #pragma fragment MorphFragment
            #pragma multi_compile_instancing
            #include "UnitySprites.cginc"

            sampler2D _ToTex, _MorphMap;
            float4 _MorphMap_TexelSize, _MainTex_TexelSize, _ToTex_TexelSize;
            float _Progress, _ClampEdges;

            float4 FrameTexel(sampler2D frame, float2 pixel, float4 size)
            {
                if (_ClampEdges < .5 && (any(pixel < 0) || any(pixel >= size.zw))) return 0;
                float2 uv = (clamp(pixel, 0, size.zw - 1) + .5) / size.zw;
                float4 c = tex2Dlod(frame, float4(uv, 0, 0));
                return float4(c.rgb * c.a, c.a);
            }

            float4 SampleFrame(sampler2D frame, float2 uv, float4 size)
            {
                float2 p = uv * size.zw - .5;
                float2 f = frac(p);
                p = floor(p);
                return lerp(lerp(FrameTexel(frame, p, size), FrameTexel(frame, p + float2(1,0), size), f.x),
                            lerp(FrameTexel(frame, p + float2(0,1), size), FrameTexel(frame, p + 1, size), f.x), f.y);
            }

            float4 MorphFragment(v2f input) : SV_Target
            {
                float t = saturate(_Progress);
                float2 uv = input.texcoord;
                float4 color;
                if (t <= 0) color = SampleFrame(_MainTex, uv, _MainTex_TexelSize);
                else if (t >= 1) color = SampleFrame(_ToTex, uv, _ToTex_TexelSize);
                else
                {
                    float bendWeight = 4 * t * (1 - t);
                    float2 source = uv;
                    float best = 1e30;
                    float2 a = uv, b = uv;
                    [loop] for (int i = 0; i < 16; i++)
                    {
                        float4 path = tex2Dlod(_MorphMap, float4(saturate(source), 0, 0));
                        float2 offset = t * path.xy + bendWeight * path.zw;
                        float2 residual = uv - (source + offset);
                        float2 pixels = residual * _MorphMap_TexelSize.zw;
                        float error = dot(pixels, pixels);
                        if (error < best)
                        {
                            best = error;
                            a = uv - offset;
                            b = a + path.xy;
                        }
                        if (error < .0025) break;
                        source += residual * (i == 0 ? 1 : .65);
                    }
                    color = lerp(SampleFrame(_MainTex, a, _MainTex_TexelSize),
                                 SampleFrame(_ToTex, b, _ToTex_TexelSize), t);
                }
                return color * float4(input.color.rgb * input.color.a, input.color.a);
            }
            ENDCG
        }
    }
}
