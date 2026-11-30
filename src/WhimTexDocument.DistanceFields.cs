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
            Texture2D field = layer.FindField(key);
            bool temporary = false;
            try
            {
                if (field == null)
                {
                    SDFLayerBehaviour.ValidateSourceFieldSize(width, height, spec.metric, spec.offset, spec.edges);
                    layer.ForgetField();
                    field = BuildDocumentDistance(layer, spec, siblings, index, stack);
                    if (field == null) return null;
                    temporary = true;
                    // Resource preparation can advance the source revision on first use.
                    temporary = !layer.RetainField(this, field, key == 0 ? 0 : CurrentKey(), spec.multi);
                }
                return layer.Present(field, context, unit);
            }
            finally { if (temporary) DistanceFieldLayerBehaviour.DestroyField(field); }
        }

        private Texture2D BuildDocumentDistance(DistanceFieldLayerBehaviour layer, DistanceFieldSpec spec,
            List<Layer> siblings, int index, HashSet<Layer> stack)
        {
            const int transferPixels = 2048 * 1024;
            bool bands = (long)width * height > 2048L * 2048 && CanReadDistanceBands(layer, siblings, index);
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
                renderingViewport = bands;
                // Input preparation must be identical for Canvas, thumbnails and export.
                // Private stripes do not displace the window's cached region.
                if (bands) effectCache = null;
                int rows = bands ? Mathf.Max(1, transferPixels / width) : height;
                if (bands) assembled = new NativeArray<Color32>(width * height, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                for (int y = 0; y < height; y += rows)
                {
                    int h = Mathf.Min(rows, height - y);
                    if (bands)
                    {
                        viewportToCanvas = ProjectiveMatrix.Translate(0, (double)y / height) * ProjectiveMatrix.Scale(1, (double)h / height);
                        viewportToCanvas.TryInverse(out canvasToViewport);
                    }
                    RenderTexture rt = null;
                    Texture2D read = null;
                    try
                    {
                        rt = RenderEffectInput(layer, siblings, index, width, h, 1, stack);
                        if (rt == null) return null;
                        using (DistanceFieldTiming.Measure("input.readback"))
                            read = CopyToTexture2D(rt, uploadToGpu: false);
                        ProfiledRenderTexture.ReleaseTemporary(rt); rt = null;
                        var pixels = read.GetRawTextureData<Color32>();
                        if (!bands) return layer.BuildField(pixels, width, height, spec, false);
                        NativeArray<Color32>.Copy(pixels, 0, assembled, y * width, pixels.Length);
                    }
                    finally
                    {
                        if (rt != null) ProfiledRenderTexture.ReleaseTemporary(rt);
                        DistanceFieldLayerBehaviour.DestroyField(read);
                    }
                }
                return layer.BuildField(assembled, width, height, spec, false);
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
