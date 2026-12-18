using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexDocument
    {
        private RenderTexture RenderDocumentDistance(DistanceFieldLayerBehaviour layer, in LayerRenderContext context,
            List<Layer> siblings, int index, HashSet<Layer> stack)
        {
            using var timing = DistanceFieldTiming.Measure(layer.TimingName);
            layer.Owner.PrepareShaderPrograms(this);
            float unit = GetPixelScale();
            var spec = layer.Describe(unit);
            if (WhimTexProfiler.Recording) WhimTexProfiler.Event("sdf.algorithm", "counter", spec.metric.ToString(), (int)spec.metric);
            ulong CurrentKey() => morphLocalRoots?.Count > 0 ? 0 : spec.Stamp(DistanceInputStamp(layer), width, height);
            ulong key = CurrentKey();
            int radius = RoundPaintField.Radius(layer, unit);
            Texture2D field = layer.paintField?.Covers(radius) == false ? null : layer.FindField(key);
            bool temporary = false;
            try
            {
                if (field == null)
                {
                    SDFLayerBehaviour.ValidateSourceFieldSize(width, height, spec.metric, spec.offset, spec.edges);
                    var drawing = key == 0 ? null : RoundPaintField.Source(this, layer, spec);
                    try
                    {
                        var paint = layer.paintField;
                        if (drawing != null && paint != null && paint.Plan(drawing, radius, out var read, out var write))
                        {
                            // Reconstruct the prior fingerprint with only the paint revision rolled back.
                            // Any other dependency change invalidates the whole field.
                            ulong prior = distanceInputVersions.DistanceInputStamp(this, layer, drawing, paint.Revision);
                            if (layer.FindField(spec.Stamp(prior, width, height)) != null)
                                field = BuildDocumentDistance(layer, spec, siblings, index, stack, read, write, radius, key);
                        }
                        if (field == null)
                        {
                            if (key == 0 || !ArtisticDistanceField.UnrestrictedCorners(spec.metric)) layer.ForgetField();
                            if (drawing != null) layer.paintField = new RoundPaintField(drawing, width, height, radius);
                            field = BuildDocumentDistance(layer, spec, siblings, index, stack, key: key);
                            if (field == null) { layer.ForgetField(); return null; }
                            temporary = true;
                            // Resource preparation can advance the source revision on first use.
                            temporary = !layer.RetainField(this, field, key == 0 ? 0 : CurrentKey(), spec.multi);
                        }
                    }
                    catch { layer.ForgetField(); throw; }
                }
                return layer.Present(field, context, unit);
            }
            finally
            {
                if (temporary) { layer.ForgetField(); DistanceFieldLayerBehaviour.DestroyField(field); }
            }
        }

        private Texture2D BuildDocumentDistance(DistanceFieldLayerBehaviour layer, DistanceFieldSpec spec,
            List<Layer> siblings, int index, HashSet<Layer> stack, RectInt area = default,
            RectInt write = default, int radius = 0, ulong key = 0)
        {
            bool patch = area.width > 0;
            if (!patch) area = new RectInt(0, 0, width, height);
            const int transferPixels = 2048 * 1024;
            // Cropping changes interpolation rounding on non-power-of-two inputs.
            // Keep their native raster (or original bands) and read just the intersection.
            bool crop = patch && Mathf.IsPowerOfTwo(width) && Mathf.IsPowerOfTwo(height);
            bool bands = !crop && (long)width * height > 2048L * 2048 && CanReadDistanceBands(layer, siblings, index);
            int w = crop ? Mathf.NextPowerOfTwo(area.width) : width;
            int rows = bands ? Mathf.Max(1, transferPixels / width) : crop ? Mathf.NextPowerOfTwo(area.height) : height;
            int x = crop ? Mathf.Min(area.x, width - w) : 0;
            int first = crop ? Mathf.Min(area.y, height - rows) : area.y / rows * rows;
            bool assemble = first + rows < area.yMax;
            Texture2D Finish(NativeArray<Color32> pixels)
            {
                if (!patch)
                {
                    if (key != 0 && ArtisticDistanceField.UnrestrictedCorners(spec.metric))
                    {
                        var prior = layer.PrepareSharpSource(pixels, width, height, spec);
                        if (prior != null) return prior;
                    }
                    return layer.BuildField(pixels, width, height, spec, false);
                }
                using var update = DistanceFieldTiming.Measure("field.patch");
                return layer.PatchField(pixels, area, write, spec, radius, key);
            }

            bool viewport = renderingViewport, interactive = interactiveEffects, publish = publishingLayerPreview;
            bool diagnostics = collectingErrors, inspector = capturingInspectorFX;
            var toCanvas = viewportToCanvas; var fromCanvas = canvasToViewport;
            var limit = viewportFxLimitLayer; int count = viewportFxLimitCount;
            var oldCache = effectCache;
            RenderTexture previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            NativeArray<Color32> assembled = default;
            try
            {
                interactiveEffects = publishingLayerPreview = false;
                // The native input (possibly a stripe) is private preparation.
                // Canvas diagnostics and inspector captures belong to caller-sized visible stages.
                collectingErrors = capturingInspectorFX = false;
                viewportFxLimitLayer = null; viewportFxLimitCount = 0;
                renderingViewport = bands || crop;
                // Input preparation must be identical for Canvas, thumbnails and export.
                // Private stripes do not displace the window's cached region.
                if (bands || patch) effectCache = null;
                if (assemble) assembled = new NativeArray<Color32>(area.width * area.height, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                for (int y = first; y < area.yMax; y += rows)
                {
                    int h = Mathf.Min(rows, height - y);
                    int start = Mathf.Max(y, area.y), end = Mathf.Min(y + h, area.yMax);
                    if (renderingViewport)
                    {
                        viewportToCanvas = ProjectiveMatrix.Translate((double)x / width, (double)y / height) *
                            ProjectiveMatrix.Scale((double)w / width, (double)h / height);
                        viewportToCanvas.TryInverse(out canvasToViewport);
                    }
                    RenderTexture rt = null;
                    Texture2D read = null;
                    try
                    {
                        rt = RenderEffectInput(layer, siblings, index, w, h, 1, stack);
                        if (rt == null) return null;
                        using (DistanceFieldTiming.Measure("input.readback"))
                            read = ReadTextureRegion(rt, new Rect(area.x - x, start - y, area.width, end - start), false);
                        ProfiledRenderTexture.ReleaseTemporary(rt); rt = null;
                        var pixels = read.GetRawTextureData<Color32>();
                        if (!assemble) return Finish(pixels);
                        NativeArray<Color32>.Copy(pixels, 0, assembled, (start - area.y) * area.width, pixels.Length);
                    }
                    finally
                    {
                        if (rt != null) ProfiledRenderTexture.ReleaseTemporary(rt);
                        DistanceFieldLayerBehaviour.DestroyField(read);
                    }
                }
                return Finish(assembled);
            }
            finally
            {
                if (assembled.IsCreated) assembled.Dispose();
                renderingViewport = viewport; interactiveEffects = interactive; publishingLayerPreview = publish;
                collectingErrors = diagnostics; capturingInspectorFX = inspector;
                viewportToCanvas = toCanvas; canvasToViewport = fromCanvas;
                viewportFxLimitLayer = limit; viewportFxLimitCount = count; effectCache = oldCache;
                RenderTexture.active = previous; GL.sRGBWrite = srgb;
            }
        }

        private bool CanReadDistanceBands(DistanceFieldLayerBehaviour layer, List<Layer> siblings, int index)
        {
            bool SupportsBands(Layer input) => input != null && !input.IsGroup && !input.clippingMask &&
                !input.ReadsCompositeBelow && ViewportFullPrefix(input) < 0;
            if (layer.inputMode == EffectInputMode.Specific) return SupportsBands(FindLayer(layer.TargetLayerId));
            if (layer.inputMode == EffectInputMode.Previous)
            {
                int next = NextContentLayer(siblings, index);
                return next < siblings.Count && SupportsBands(siblings[next]);
            }
            for (int i = index + 1; i < siblings.Count; i++)
                if (siblings[i]?.enabled == true && !SupportsBands(siblings[i])) return false;
            return true;
        }
    }
}
