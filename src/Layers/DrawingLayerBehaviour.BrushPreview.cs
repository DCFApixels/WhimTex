using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class DrawingLayerBehaviour
    {
        internal enum PanelBackground { Clear, Solid, Grid }
        [System.NonSerialized] private PanelBackground panelBackdrop;

        internal bool MatchesPanel(int w, int h, PanelBackground backdrop) =>
            pixels != null && pixels.width == w && pixels.height == h && panelBackdrop == backdrop;

        internal static PanelBackground PreviewBackground(BrushMix mix) =>
            mix.Samples ? PanelBackground.Grid : mix.erase > 0 ? PanelBackground.Solid : PanelBackground.Clear;

        // Only used by private Drawings in brush settings and the library.
        // Keep the source tiles between edits and discard each stroke after rendering it.
        internal void InitializePanel(int width, int height, PanelBackground backdrop, bool libraryThumbnail = false)
        {
            panelBackdrop = backdrop;
            InitializeCanvas(width, height);
            if (backdrop != PanelBackground.Clear)
            {
                var data = pixels.GetRawTextureData<Color32>();
                int step = Mathf.Max(8, height / 5);
                int bandWidth = libraryThumbnail ? Mathf.Max(1, width / 6) : 2 * step;
                int inset = height * 3 / 8;
                var line = new Color32(208, 218, 226, 255);
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    // In thumbnails, band edges already show horizontal displacement.
                    var c = new Color32(159, 159, 159, 255);
                    if (backdrop == PanelBackground.Grid)
                    {
                        int band = x / bandWidth % 3;
                        c = band == 0 ? new Color32(39, 125, 157, 255) :
                            band == 1 ? new Color32(48, 57, 76, 255) : new Color32(227, 143, 64, 255);
                        if (libraryThumbnail)
                        {
                            if (y == inset || y == height - 1 - inset) c = Color32.Lerp(c, line, .22f);
                        }
                        else if (x % step < Mathf.Max(1, step / 10) || Mathf.Abs(y - height / 2) % step < Mathf.Max(1, step / 15))
                            c = line;
                    }
                    data[y * width + x] = c;
                }
                pixels.Apply(false, false);
                tiledBaseEmpty = false;
            }
            EnsureTiledSource(width, height);
        }

        // Settings consume the whole stroke immediately. Library rows may pause between
        // inputs and dispose the iterator when recycled, cancelling even a partial stroke.
        internal System.Collections.Generic.IEnumerator<object> RenderPanelStroke(RenderTexture target, Material display,
            BrushRecipe recipe, BrushMix mix, PaintStrokeParameters brush, bool simulatePressure, AnimationCurve curve)
        {
            RenderTexture straight = null, sample = null;
            var dynamics = brush.Dynamics.SnapshotForStroke();
            brush = brush.WithDynamics(dynamics);
            int w = target.width, h = target.height;
            try
            {
                Vector2 from = BrushPreviewPoint(0, w, h);
                BeginStroke(from);
                if (mix.Samples && mix.sample != BlurBrushSampleMode.CurrentLayer)
                {
                    sample = HdrUtility.Temporary(w, h);
                    BlitTiledStraight(sample, 1f);
                }
                if (recipe == BrushRecipe.Smudge)
                {
                    var surface = EnsurePaintSurface(w, h);
                    tiledSurface.CopyRegion(new RectInt(0, 0, w, h), surface, false);
                    tiledDenseEdit = true;
                    ConfigureStrokeWriteProtection(brush.WriteChannels);
                    BeginSmudgeStroke(from, w, h, brush.Size, sample, false, mix.mixing);
                }
                else if (recipe == BrushRecipe.Blur)
                {
                    // The native blur can accumulate into the same feedback buffer
                    // as mixed strokes, avoiding tile imports for each pointer event.
                    EnsurePaintSurface(w, h);
                    retouchReference = SmudgeTemporary(w, h);
                    tiledSurface.CopyRegion(new RectInt(0, 0, w, h), retouchReference, false);
                    ConfigureStrokeWriteProtection(brush.WriteChannels);
                }
                else if (mix.Samples)
                {
                    BeginBrushSample(sample, mix.blur > 0, false);
                    BeginMixedRetouch(brush);
                }

                yield return null;
                // Input events only. Brush spacing still controls the individual dabs.
                const int segments = 16;
                SetKnownBrushDirection(Vector2.Scale(BrushPreviewPoint(1f / segments, w, h) - from, new Vector2(w, h)));
                for (int i = recipe == BrushRecipe.Smudge ? 1 : 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    Vector2 to = BrushPreviewPoint(t, w, h);
                    float pressure = dynamics.pressure ? BrushPressureBinding.EvaluateCurve(curve,
                        simulatePressure ? BrushPreviewPressure(t) : 1f) : 1f;
                    DrawBrushInput(from, to, w, h, i == 0, recipe, mix, brush.WithPressure(pressure), sample);
                    from = to;
                    yield return null;
                }

                if (recipe == BrushRecipe.Blur)
                {
                    Graphics.CopyTexture(retouchReference, paintSurface);
                    tiledDenseEdit = true;
                }
                straight = HdrUtility.Temporary(w, h);
                BlitStraightSurface(straight, 1f);
                GL.sRGBWrite = target.sRGB;
                Graphics.Blit(straight, target, display);
            }
            finally
            {
                try
                {
                    // The dense surface is scratch. Its base is restored on the next drag.
                    tiledDenseEdit = false;
                    CancelStroke();
                }
                finally
                {
                    dynamics.ReleaseHlsl();
                    if (sample != null) ProfiledRenderTexture.ReleaseTemporary(sample);
                    if (straight != null) ProfiledRenderTexture.ReleaseTemporary(straight);
                }
            }
        }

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
                if (parameters.Modulation?.Samples == true)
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
                        if (!roundRetouch)
                        {
                            BeginBrushSample(null, parameters.Modulation.blur > 0, false);
                            BeginMixedRetouch(parameters);
                        }
                    }
                    finally { Object.DestroyImmediate(bands); }
                }
                Vector2 from = BrushPreviewPoint(0f, width, height, marginScale);
                BeginStroke(from);
                const int segments = 96;
                var retouch = retouchReference == null ? recipe : referenceSmudge ? BrushRecipe.Smudge : BrushRecipe.Blur;
                if (retouch == BrushRecipe.Blur)
                    PreviewBlur(retouchReference ?? surface, parameters, marginScale, segments);
                else if (retouch == BrushRecipe.Smudge)
                {
                    BeginSmudgeStroke(from, width, height, parameters.Size, mixing: parameters.Mix.mixing);
                    for (int i = 1; i <= segments; i++)
                    {
                        float t = i / (float)segments;
                        Vector2 to = BrushPreviewPoint(t, width, height, marginScale);
                        SmudgeSegment(from, to, width, height, parameters.Hardness, parameters.Mix.smudge,
                            parameters.Mix.RetouchFlow(parameters.Dynamics, BrushPreviewPressure(t), true));
                        from = to;
                    }
                    from = BrushPreviewPoint(0f, width, height, marginScale);
                }
                if (!roundRetouch)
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
                    composite.SetFloat("_Strength", parameters.Mix.blur * parameters.Mix.RetouchFlow(parameters.Dynamics, BrushPreviewPressure(t), false));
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
            material.SetTexture("_RetouchReference", retouchReference);
            material.SetTexture("_RetouchMask", retouchMask);
            material.SetFloat("_RetouchWeight", retouchMask == null ? retouchWeight : -1f);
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
