using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class DrawingLayerBehaviour
    {
        // Only preset thumbnails need a bounded, disposable accumulation buffer.
        [System.NonSerialized] private PaintStrokeBuffer tipStroke;

        internal void RenderBrushPreview(RenderTexture target, PaintStrokeParameters parameters, Material display, float marginScale = 1f)
        {
            EndStroke();
            // Preview the tip itself; write locks depend on existing document pixels.
            parameters = parameters.WithWriteProtection(15);
            if (parameters.Dynamics != null)
            {
                var preview = JsonUtility.FromJson<BrushDynamics>(JsonUtility.ToJson(parameters.Dynamics));
                preview.tip = parameters.Dynamics.tip;
                preview.BorrowHlsl(parameters.Dynamics);
                preview.Normalize();
                parameters = parameters.WithDynamics(preview);
            }
            int width = target.width, height = target.height;
            RenderTexture previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            RenderTexture straight = null;
            try
            {
                // Paint and retouch buffers store linear values. Encode only when displaying the result.
                GL.sRGBWrite = false;
                // Tip thumbnails are bounded disposable images, without document history.
                RenderTexture surface = EnsurePaintSurface(width, height);
                RenderTexture.active = surface;
                GL.Clear(false, true, parameters.Erase ? HdrUtility.Decode(new Color(.65f, .65f, .65f, 1f)) : Color.clear);
                var recipe = parameters.PreviewRecipe;
                bool roundRetouch = recipe is BrushRecipe.Blur or BrushRecipe.Smudge;
                if (!roundRetouch)
                {
                    tipStroke = new PaintStrokeBuffer(surface);
                    tipStroke.Reset(parameters.StampBlend, parameters.PressureOpacity);
                }
                if (parameters.Mix?.Samples == true)
                {
                    // A few hard transitions make sampling and dragging visible even with zero paint.
                    var bands = new Texture2D(12, 1, TextureFormat.RGBA32, false, true)
                        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                    try
                    {
                        for (int x = 0; x < bands.width; x++)
                            bands.SetPixel(x, 0, x % 3 == 0 ? new Color(.05f, .26f, .39f) :
                                x % 3 == 1 ? new Color(.035f, .043f, .06f) : new Color(.85f, .36f, .09f));
                        bands.Apply();
                        Graphics.Blit(bands, surface);
                        if (!roundRetouch) BeginBrushSample(null, parameters.Mix.blur > 0, false);
                    }
                    finally { Object.DestroyImmediate(bands); }
                }
                Vector2 from = BrushPreviewPoint(0f, width, height, marginScale);
                BeginStroke(from);
                const int segments = 96;
                if (recipe == BrushRecipe.Blur)
                    PreviewBlur(surface, parameters, marginScale, segments);
                else if (recipe == BrushRecipe.Smudge)
                {
                    BeginSmudgeStroke(from, width, height, parameters.Size, mixing: parameters.Mix.mixing);
                    for (int i = 1; i <= segments; i++)
                    {
                        float t = i / (float)segments;
                        Vector2 to = BrushPreviewPoint(t, width, height, marginScale);
                        SmudgeSegment(from, to, width, height, parameters.Hardness, parameters.Mix.smudge,
                            parameters.Dynamics.RetouchFlow(BrushPreviewPressure(t)));
                        from = to;
                    }
                }
                else
                {
                    SetKnownBrushDirection(Vector2.Scale(BrushPreviewPoint(1f / segments, width, height, marginScale) - from,
                        new Vector2(width, height)));
                    PaintPoint(from, width, height, parameters.WithPressure(BrushPreviewPressure(0f)));
                    for (int i = 1; i <= segments; i++)
                    {
                        float t = i / (float)segments;
                        Vector2 to = BrushPreviewPoint(t, width, height, marginScale);
                        PaintSegment(from, to, width, height, false, parameters.WithPressure(BrushPreviewPressure(t)));
                        from = to;
                    }
                }
                straight = HdrUtility.Temporary(width, height);
                ConvertStraightSurface(straight, 1f, parameters);
                GL.sRGBWrite = target.sRGB;
                Graphics.Blit(straight, target, display);
            }
            finally
            {
                tipStroke?.Dispose();
                tipStroke = null;
                paintSurfaceDirty = false;
                ReleaseStrokeResources();
                parameters.Dynamics?.ReleaseHlsl();
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
                if (straight != null) ProfiledRenderTexture.ReleaseTemporary(straight);
            }
        }

        // The thumbnail has a dense, opaque source. Reuse the canvas kernel, mask and
        // composite, with one frozen Gaussian sample for all segments and no history.
        private void PreviewBlur(RenderTexture surface, PaintStrokeParameters parameters, float margin, int segments)
        {
            int w = surface.width, h = surface.height;
            var blur = ConfigureBlurKernel(parameters.Size, 1f);
            var composite = WhimTexMaterials.BlurBrush;
            RenderTexture scratch = null, blurred = null, mask = null;
            try
            {
                scratch = HdrUtility.Temporary(w, h);
                blurred = HdrUtility.Temporary(w, h);
                mask = ProfiledRenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
                blur.SetVector("_RegionFrame", Vector4.zero);
                blur.SetVector("_Direction", new Vector4(1f / w, 0, 0, 0));
                Graphics.Blit(surface, scratch, blur, 2);
                blur.SetVector("_Direction", new Vector4(0, 1f / h, 0, 0));
                Graphics.Blit(scratch, blurred, blur, 2);
                composite.SetTexture("_BlurTex", blurred);
                composite.SetTexture("_MaskTex", mask);
                var frame = new Vector4(0, 0, 1, 1);
                composite.SetVector("_BlurClamp", frame);
                composite.SetVector("_MaskMap", frame);
                composite.SetVector("_BlurMap", frame);
                composite.SetVector("_Channels", Vector4.one);
                composite.SetFloat("_UseSelection", 0);
                var brush = new PaintStrokeParameters(parameters.Size, parameters.Hardness, false);
                var canvas = new Vector2Int(w, h);
                var stamps = segmentStamps ??= new System.Collections.Generic.List<PaintStamp>();
                var from = BrushPreviewPoint(0, w, h, margin);
                var current = surface;
                var output = scratch;
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    var to = BrushPreviewPoint(t, w, h, margin);
                    int count = BlurIntervals(Vector2.Scale(to - from, canvas).magnitude, parameters.Size);
                    stamps.Clear();
                    for (int j = 0; j <= count; j++)
                        stamps.Add(new PaintStamp { center = Vector2.Lerp(from, to, j / (float)count), size = parameters.Size, color = Color.white });
                    Clear(mask);
                    PaintBrushRenderer.Draw(mask, stamps, brush, canvas, patternCenter, Owner.PixelCanvasTransform);
                    composite.SetFloat("_Strength", parameters.Mix.blur * parameters.Dynamics.RetouchFlow(BrushPreviewPressure(t)));
                    Graphics.Blit(current, output, composite, 0);
                    (current, output) = (output, current);
                    from = to;
                }
                if (current != surface) Graphics.Blit(current, surface);
            }
            finally
            {
                composite.SetTexture("_BlurTex", null);
                composite.SetTexture("_MaskTex", null);
                composite.SetTexture("_MainTex", null);
                if (mask != null) ProfiledRenderTexture.ReleaseTemporary(mask);
                if (blurred != null) ProfiledRenderTexture.ReleaseTemporary(blurred);
                if (scratch != null) ProfiledRenderTexture.ReleaseTemporary(scratch);
            }
        }

        private void DrawTipPreview(RenderTexture target, Material material, PaintStrokeParameters parameters)
        {
            var dynamics = parameters.Dynamics;
            material.SetVector("_BrushDirtyRect", new Vector4(0, 0, 1, 1));
            material.SetFloat("_StrokeOpacity", dynamics?.opacity ?? 1f);
            material.SetFloat("_StrokeMode", (int)(dynamics?.blend ?? BlendMode.Normal));
            material.SetFloat("_HdrBlend", blendRange == LayerBlendRange.HDR ? 1f : 0f);
            material.SetFloat("_BrushErase", parameters.Erase ? 1f : 0f);
            material.SetFloat("_BrushStandard", colorRange == LayerColorRange.Standard ? 1f : 0f);
            material.SetFloat("_BrushStampAccumulation", parameters.StampBlend ? 1f : 0f);
            material.SetFloat("_BrushPressureOpacity", parameters.PressureOpacity ? 1f : 0f);
            material.SetFloat("_BrushUseSelection", 0f);
            material.SetVector("_BrushWriteChannels", Vector4.one);
            for (int i = 0; i < tipStroke.touched.Count; i++)
            {
                var tile = tipStroke.touched[i];
                tipStroke.Bind(material, tile);
                var uv = new Rect(tile.x / (float)target.width, tile.y / (float)target.height,
                    tile.width / (float)target.width, tile.height / (float)target.height);
                DrawBrushRegion(paintSurface, target, material, 0, uv, uv);
            }
        }

        internal static Vector2 BrushPreviewPoint(float t, int width, int height, float marginScale = 1f)
        {
            float margin = Mathf.Min(height * .45f, width * .2f) / width * marginScale;
            // Short straight tails follow the curve's endpoint tangents, within the same preview margins.
            const float tail = .12f;
            float phase = t * (1f + 2f * tail) - tail;
            float curvePhase = Mathf.Clamp01(phase);
            float wave = Mathf.Sin(curvePhase * Mathf.PI * 2f) + (phase - curvePhase) * Mathf.PI * 2f;
            return new Vector2(Mathf.Lerp(margin, 1f - margin, t), .5f + .18f * wave);
        }

        internal static float BrushPreviewPressure(float t) => Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01(Mathf.Min(t, 1f - t) / .3f));
    }
}
