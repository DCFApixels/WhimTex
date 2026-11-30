using System;
using System.Collections.Generic;
using UnityEditor;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using DCFApixels.WhimTex.TiledPaint;

namespace DCFApixels.WhimTex
{
    [Serializable]
    public sealed partial class DrawingLayerBehaviour : LayerBehaviour
    {
        private const int MinimumRepeatCount = 2;
        private const int MaximumRepeatCount = 64;
        private const float DefaultBrushSpacing = 0.16f;
        internal const float MinimumBrushSpacing = 0.01f;
        internal const float MaximumBrushSpacing = 4f;

        [SerializeField] private Texture2D pixels;
        [SerializeField, HideInInspector] private bool hasBakedPixelFrame;
        [SerializeField, HideInInspector] private ProjectiveMatrix bakedCanvasToLayer;
        [SerializeField, HideInInspector] private bool hasBakedFxFrame;
        [SerializeField, HideInInspector] private ProjectiveMatrix bakedLayerToFx;
        [SerializeField, HideInInspector] private bool processorSnapshot;
        [SerializeField, HideInInspector] private bool processorNormalBlend;
        internal bool IsProcessorSnapshot => processorSnapshot;
        internal bool UsesPremultipliedOverwrite => processorSnapshot && processorNormalBlend && blendMode == BlendMode.Overwrite;
        internal void SetProcessorSnapshot(bool normalBlend)
        {
            processorSnapshot = true;
            processorNormalBlend = normalBlend;
            if (normalBlend) blendMode = BlendMode.Overwrite;
            // Processor does not participate in clipping chains, even if an old flag was set.
            clippingMask = false;
        }
        internal bool HasBakedPixelFrame => hasBakedPixelFrame;
        internal bool HasBakedFxFrame => hasBakedFxFrame;
        internal ProjectiveMatrix GetBakedFxInverse(int width, int height)
        {
            Owner.CanvasTransform.ToMatrix(width, height).TryInverse(out var inverse);
            return bakedLayerToFx * inverse;
        }
        internal void SetBakedFxFrame(ProjectiveMatrix layerToFx)
        {
            hasBakedFxFrame = true;
            bakedLayerToFx = layerToFx;
        }
        internal TextureTransform GetPixelTransform(TextureTransform canvasTransform)
        {
            if (!hasBakedPixelFrame) return canvasTransform;
            var document = Owner.transformCache?.document;
            canvasTransform.matrix = canvasTransform.ToMatrix(document != null ? document.width : pixels != null ? pixels.width : 1,
                document != null ? document.height : pixels != null ? pixels.height : 1) * bakedCanvasToLayer;
            canvasTransform.storage = TransformStorage.Projective;
            return canvasTransform;
        }
        internal void SetBakedPixelFrame(ProjectiveMatrix canvasToLayer)
        {
            hasBakedPixelFrame = true;
            bakedCanvasToLayer = canvasToLayer;
        }
        [NonSerialized] private TextureStorageRecord.DeferredTextureInfo? deferredTexture;

        public PaintToolMode tool = PaintToolMode.Brush;
        public Color brushColor = Color.white;
        public Color secondaryBrushColor = Color.black;
        public float brushSize = 32f;
        [Range(0f, 1f)] public float brushHardness = 0.8f;
        [Range(MinimumBrushSpacing, MaximumBrushSpacing)] public float brushSpacing = DefaultBrushSpacing;
        [SerializeField, HideInInspector] internal BrushDynamics brushDynamics;
        public FillSampleMode fillSampleMode = FillSampleMode.CurrentLayer;
        public bool fillContiguous = true;
        [Range(0, 255)] public int fillTolerance = 32;
        public bool fillAntialias = true;
        [Range(0, 32)] public int fillExpand;

        public bool mirrorAcrossVerticalAxis;
        public bool mirrorAcrossHorizontalAxis;
        [Range(0f, 360f)] public float mirrorAngle;
        public Vector2 patternCenter = new Vector2(0.5f, 0.5f);

        public PaintRepeatMode repeatMode;
        public PaintRepeatElementMode repeatElementMode;
        public PaintRepeatBoundaryMode repeatBoundaryMode;
        public int repeatCount = 8;
        public int repeatSecondaryCount = 4;
        [Range(0f, 360f)] public float radialStartAngle;

        [NonSerialized] private RenderTexture paintSurface;
        [NonSerialized] private bool paintSurfaceDirty;
        [NonSerialized] private ulong paintSurfaceRevision;
        internal ulong PaintSurfaceRevision => paintSurfaceRevision;

        // Stamps advance paintSurfaceRevision when their pixels are submitted, also for
        // pending tiled strokes. Brush options describe the next stroke, not this image.
        internal ulong StampDrawingInput(ulong hash)
        {
            hash = RenderFingerprint.Mix(hash, PaintGpuRecoveryVersion);
            hash = RenderFingerprint.Mix(hash, (uint)TiledSourceWidth);
            hash = RenderFingerprint.Mix(hash, (uint)TiledSourceHeight);
            hash = RenderFingerprint.Mix(hash, (ulong)((tiledSourceEnabled ? 1 : 0) | (tiledBaseEmpty ? 2 : 0) |
                (processorSnapshot ? 4 : 0) | (processorNormalBlend ? 8 : 0) | (hasBakedPixelFrame ? 16 : 0) |
                (hasBakedFxFrame ? 32 : 0) | (preserveStraightPaintRgb ? 64 : 0)));
            if (hasBakedPixelFrame) hash = RenderFingerprint.Matrix(hash, bakedCanvasToLayer);
            if (hasBakedFxFrame) hash = RenderFingerprint.Matrix(hash, bakedLayerToFx);
            return hash;
        }
        [NonSerialized] private List<Vector2> symmetryPoints;
        [NonSerialized] private List<PaintStamp> patternStamps;
        [NonSerialized] private HashSet<PaintStamp> patternStampSet;
        [NonSerialized] private List<PaintStamp> segmentStamps;
        [NonSerialized] private bool clipStrokeToInitialShape;
        [NonSerialized] private Vector2 strokeRepeatShapeAnchor;
        [NonSerialized] private bool strokeWrapCanvas;

        internal Texture2D StoredTexture { get { EnsureDeferredTexture(); return pixels; } }
        internal bool HasJsonOmittedPixels => HasTiledSource || pixels != null || deferredTexture.HasValue || paintSurfaceDirty;
        internal long DocumentPixelBytes
        {
            get
            {
                EnsureDeferredTexture();
                return paintSurface != null && (paintSurfaceDirty || pixels == null)
                    ? (long)paintSurface.width * paintSurface.height * (colorRange == LayerColorRange.HDR ? 8 : 4)
                    : pixels == null ? 0 : WhimTexDocumentLimits.ExpectedBytes(pixels.width, pixels.height, pixels.format, pixels.mipmapCount, !pixels.isDataSRGB);
            }
        }
        internal bool UsesMirrorPattern => repeatMode == PaintRepeatMode.Mirror;
        internal bool UsesRepeatedPattern => repeatMode != PaintRepeatMode.None && !UsesMirrorPattern;
        internal float RadialStartAngleRadians => -Mathf.PI + Mathf.Repeat(radialStartAngle, 360f) * Mathf.Deg2Rad;

        internal static DrawingLayerBehaviour FromRasterizedLayer(Layer source, Texture2D texture, bool applyTransform,
            bool preserveGroupBlend = false)
        {
            DrawingLayerBehaviour result = source?.Behaviour is DrawingLayerBehaviour drawing
                ? JsonUtility.FromJson<DrawingLayerBehaviour>(JsonUtility.ToJson(drawing))
                : new DrawingLayerBehaviour();
            result.CopyRasterizedIdentityFrom(source);
            if (source.ReadsCompositeBelow && !source.clippingMask) result.SetProcessorSnapshot(false);
            result.transform = applyTransform ? TextureTransform.Default : source.transform;
            if (applyTransform || source.IsGroup)
            {
                result.hasBakedPixelFrame = false;
                result.hasBakedFxFrame = false;
            }
            if (source.IsGroup)
            {
                result.transform = TextureTransform.Default;
                result.opacity = preserveGroupBlend ? source.opacity : 1f;
                result.blendMode = preserveGroupBlend ? ((Layer)source).EffectiveBlendMode : BlendMode.Normal;
                if (((Layer)source).IsPassThrough)
                    result.colorRange = LayerColorRange.HDR;
                result.channelMapping = default;
                result.fx.Clear();
            }
            if ((applyTransform || source.IsGroup) && source.transformCache?.parent != null)
                result.transform.TrySetMatrix(source.transformCache.parentInverse);
            result.tiledPixels = null; result.tiledPixelMap = null;
            result.tiledSourceEnabled = result.tiledBaseEmpty = false;
            result.tiledSourceWidth = result.tiledSourceHeight = 0;
            result.pixels = texture;
            // Source settings must survive conversion from a File layer to owned pixels.
            Texture samplingSource = source.SamplingSource;
            texture.filterMode = source.ResolveFilterMode();
            texture.wrapModeU = samplingSource != null ? samplingSource.wrapModeU : TextureWrapMode.Clamp;
            texture.wrapModeV = samplingSource != null ? samplingSource.wrapModeV : TextureWrapMode.Clamp;
            texture.name = result.GetTextureName();
            return result;
        }

        internal static DrawingLayerBehaviour FromMergedTexture(Texture2D texture)
        {
            var result = new DrawingLayerBehaviour { pixels = texture, colorRange = LayerColorRange.HDR };
            result.AssignNewId();
            return result;
        }

        public override Texture2D GetPreviewTexture(int size)
        {
            return StoredTexture;
        }

        internal override RenderTexture Render(in LayerRenderContext context)
        {
            try { return RenderPaint(context); }
            catch (TiledPaintResourceLostException) when (PaintGpuResourcesLost())
            {
                RecoverPaintGpuResources();
                return RenderPaint(context);
            }
        }

        private RenderTexture RenderPaint(in LayerRenderContext context)
        {
            ValidateWorkingPaintResources();
            if (HasTiledSource) return RenderTiledSource(context);
            RenderTexture surface = EnsurePaintSurface(context.activeDocument.width, context.activeDocument.height);
            if (surface == null)
                return null;

            // This is an owned transient surface, never the imported source texture.
            surface.filterMode = ResolveFilterMode();

            if (advancedStroke != null)
            {
                if (TryRenderBrushViewport(context, out var preview) || TryRenderBrushInspector(context, out preview))
                {
                    try { Owner.ApplyFx(ref preview, context, preview.filterMode); return preview; }
                    catch { if (preview != null) ProfiledRenderTexture.ReleaseTemporary(preview); throw; }
                }
                // Full-input consumers retain the source-resolution path. An inspector
                // fallback must not evict the canvas cache or consume its pending tiles.
                if (!context.activeDocument.CapturingInspectorFX)
                    return ApplyTransformAndFx(GetBrushPreviewSurface(), context);
            }

            if (advancedStroke == null && (context.activeDocument.RenderingViewport || context.activeDocument.CapturingInspectorFX))
                return Owner.ApplyTransformAndFx(surface, context, premultipliedSource: true,
                    straightFallback: hasBakedPixelFrame || preserveStraightPaintRgb ? pixels : null,
                    decodeFallback: pixels != null && !HdrUtility.IsHdr(pixels));

            // Unpremultiply at source resolution. Resampling to the output size before
            // the transform loses details that a magnified/cropped layer still needs.
            RenderTexture straight = ProfiledRenderTexture.GetTemporary(
                surface.width,
                surface.height,
                0,
                RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Linear);
            straight.filterMode = ResolveFilterMode();
            straight.wrapMode = TextureWrapMode.Clamp;

            try
            {
                BlitStraightSurface(straight, 1f);

                return ApplyTransformAndFx(straight, context);
            }
            finally
            {
                ProfiledRenderTexture.ReleaseTemporary(straight);
            }
        }

        internal void NormalizeSettings()
        {
            brushSize = Mathf.Max(1f, brushSize);
            brushHardness = Mathf.Clamp01(brushHardness);
            if (brushSpacing <= 0f)
                brushSpacing = DefaultBrushSpacing;
            brushSpacing = Mathf.Clamp(brushSpacing, MinimumBrushSpacing, MaximumBrushSpacing);
            patternCenter.x = Mathf.Clamp01(patternCenter.x);
            patternCenter.y = Mathf.Clamp01(patternCenter.y);
            repeatCount = Mathf.Clamp(repeatCount, MinimumRepeatCount, MaximumRepeatCount);
            repeatSecondaryCount = Mathf.Clamp(repeatSecondaryCount, MinimumRepeatCount, MaximumRepeatCount);
            radialStartAngle = Mathf.Clamp(radialStartAngle, 0f, 360f);
            mirrorAngle = Mathf.Clamp(mirrorAngle, 0f, 360f);
            fillTolerance = Mathf.Clamp(fillTolerance, 0, 255);
            fillExpand = Mathf.Clamp(fillExpand, 0, 32);
        }

        internal void ApplyFillPixels(NativeArray<Color32> output, int width, int height, string undoName)
        {
            using var linear = new NativeArray<Color>(output.Length, Allocator.TempJob);
            var values = linear;
            for (int i = 0; i < output.Length; i++) values[i] = HdrUtility.Decode(output[i]);
            ApplyFillPixels(linear, width, height, undoName);
        }

        internal void InitializeCanvas(int width, int height)
        {
            EnsureDeferredTexture();
            if (pixels != null)
                return;
            if (paintSurface != null)
            {
                SyncSurfaceToTexture();
                return;
            }
            var size = Owner.GetSourceCanvasSize(width, height);
            // Clear storage directly: no working surface, conversion or GPU readback.
            pixels = new Texture2D(Mathf.Max(1, size.x), Mathf.Max(1, size.y), colorRange == LayerColorRange.HDR ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, false, colorRange == LayerColorRange.HDR)
            {
                name = GetTextureName(),
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            unsafe
            {
                var data = pixels.GetRawTextureData<byte>();
                UnsafeUtility.MemClear(data.GetUnsafePtr(), data.Length);
            }
            pixels.Apply(false, false);
            tiledBaseEmpty = true;
        }

        internal void PrepareBufferedStroke(int width, int height, string undoName)
        {
            PreparePaintGpuResources();
            EnsureTiledSource(width, height);
            EnsureTiledStorage(TiledSourceWidth, TiledSourceHeight);
            pixelUndoLabel = undoName;
        }
        internal void PrepareStroke(int width, int height, string undoName)
        {
            PreparePaintGpuResources();
            if (HasTiledSource) { PrepareTiledDenseEdit(width, height, undoName); return; }
            using var profile = WhimTexProfiler.Measure("brush.prepare", layer: Owner, detail: undoName);
            EnsureHdrStorage();
            EnsurePaintSurface(width, height);
            if (pixels == null)
                SyncSurfaceToTexture();
            pixelUndoLabel = PaintTileTransfer.SupportsPixels(pixels) ? undoName : null;
            if (pixelUndoLabel != null)
            {
                var history = DrawingPixelHistory.Find(pixels, true);
                history.BindDocument(Owner);
            }
            if (pixels != null && pixelUndoLabel == null)
            {
                PaintTileTransfer.Drain();
                Undo.RegisterCompleteObjectUndo(pixels, undoName);
            }
        }

        internal void BeginStroke(Vector2 sourceUv)
        {
            brushSpacingState = default;
            brushRandomState = 0;
            brushStampIndex = 0;
            hasBrushPressure = false;
            SetInitialBrushDelta(Vector2.zero);
            initialDirectionKnown = false;
            brushTintPrepared = false;
            dynamicStrokeStarted = false;
            dynamicHasPreviousStamp = false;
            dynamicPreviousStampPoint = Vector2.zero;
            brushDistance = 0d;
            strokeWrapCanvas = false;
            strokeRepeatShapeAnchor = sourceUv;
            clipStrokeToInitialShape =
                repeatBoundaryMode == PaintRepeatBoundaryMode.Clip &&
                (UsesRepeatedPattern || UsesMirrorPattern && (mirrorAcrossVerticalAxis || mirrorAcrossHorizontalAxis));
        }

        internal void BeginTiledStroke(Vector2 sourceUv, int width, int height)
        {
            BeginStroke(TiledCanvasUtility.CanonicalSource(sourceUv, Owner.PixelCanvasTransform, width, height));
            strokeWrapCanvas = true;
        }

        private Vector2 StrokeShapePoint(Vector2 sourceUv, int width, int height) => strokeWrapCanvas
            ? TiledCanvasUtility.CanonicalSource(sourceUv, Owner.PixelCanvasTransform, width, height)
            : sourceUv;

        internal void EndStroke()
        {
            try
            {
                if (HasBufferedStroke || tiledDenseEdit || !ReferenceEquals(paintWriteBefore, null)) ValidateWorkingPaintResources();
                CommitBrushStroke(); CommitPixelEdit();
            }
            catch (TiledPaintResourceLostException) { RecoverPaintGpuResources(); throw; }
            catch { CancelStroke(); throw; }
            ReleaseStrokeResources();
        }

        private void ReleaseStrokeResources()
        {
            ReleaseRegionEdit();
            pixelUndoLabel = null;
            ReleasePaintWriteProtection();
            ReleaseAdvancedStroke();
            ReleaseSmudgeStroke();
            clipStrokeToInitialShape = false;
            strokeWrapCanvas = false;
        }

        internal bool IsStrokePointInsideRepeatShape(
            Vector2 sourceUv,
            int outputWidth,
            int outputHeight)
        {
            return !clipStrokeToInitialShape ||
                   IsInSameRepeatShape(
                       strokeRepeatShapeAnchor,
                       StrokeShapePoint(sourceUv, outputWidth, outputHeight),
                       outputWidth,
                       outputHeight);
        }

        internal bool TryClipStrokeSegmentToRepeatShape(
            Vector2 fromSourceUv,
            Vector2 toSourceUv,
            int outputWidth,
            int outputHeight,
            out Vector2 clippedSourceUv)
        {
            clippedSourceUv = toSourceUv;
            if (!clipStrokeToInitialShape ||
                !IsInSameRepeatShape(
                    strokeRepeatShapeAnchor,
                    StrokeShapePoint(fromSourceUv, outputWidth, outputHeight),
                    outputWidth,
                    outputHeight))
            {
                return false;
            }

            if (IsInSameRepeatShape(
                    strokeRepeatShapeAnchor,
                    StrokeShapePoint(toSourceUv, outputWidth, outputHeight),
                    outputWidth,
                    outputHeight))
            {
                return true;
            }

            float inside = 0f;
            float outside = 1f;
            for (int iteration = 0; iteration < 16; iteration++)
            {
                float midpoint = (inside + outside) * 0.5f;
                Vector2 candidate = Vector2.Lerp(fromSourceUv, toSourceUv, midpoint);
                if (IsInSameRepeatShape(
                        strokeRepeatShapeAnchor,
                        StrokeShapePoint(candidate, outputWidth, outputHeight),
                        outputWidth,
                        outputHeight))
                {
                    inside = midpoint;
                }
                else
                {
                    outside = midpoint;
                }
            }

            clippedSourceUv = Vector2.Lerp(fromSourceUv, toSourceUv, inside);
            return true;
        }

        internal void SwapBrushColors()
        {
            Color previousPrimary = brushColor;
            brushColor = secondaryBrushColor;
            secondaryBrushColor = previousPrimary;
        }

        internal PaintStrokeParameters GetStrokeParameters(bool erase)
            => GetScaledStrokeParameters(erase, Owner.GetPixelScale());

        internal PaintStrokeParameters GetScaledStrokeParameters(bool erase, float pixelScale)
        {
            NormalizeSettings();
            brushDynamics?.Normalize();
            return new PaintStrokeParameters(brushColor, brushSize, brushHardness, brushSpacing, erase,
                dynamics: brushDynamics, pixelScale: pixelScale);
        }

        internal void PaintPoint(Vector2 sourceUv, int outputWidth, int outputHeight, PaintStrokeParameters parameters)
        {
            PaintSegment(sourceUv, sourceUv, outputWidth, outputHeight, true, parameters);
        }

        internal void PaintSegment(
            Vector2 fromSourceUv,
            Vector2 toSourceUv,
            int outputWidth,
            int outputHeight,
            bool includeStart,
            PaintStrokeParameters parameters)
        {
            try { SubmitPaintSegment(fromSourceUv, toSourceUv, outputWidth, outputHeight, includeStart, parameters); }
            catch (TiledPaintResourceLostException) { RecoverPaintGpuResources(); throw; }
        }

        private void SubmitPaintSegment(Vector2 fromSourceUv, Vector2 toSourceUv, int outputWidth, int outputHeight,
            bool includeStart, PaintStrokeParameters parameters)
        {
            using var profile = WhimTexProfiler.Measure("brush.segment", layer: Owner);
            Color color = parameters.Color;
            if (firstBrushPending && TiledCanvasUtility.IsInvertible(Owner.PixelCanvasTransform))
            {
                Vector2 point = Owner.PixelCanvasTransform.Map(toSourceUv, new Vector2(outputWidth, outputHeight));
                if (float.IsFinite(point.x) && float.IsFinite(point.y)) RefineFirstBrush(point);
                if (includeStart) ClearFirstBrush();
            }
            if (parameters.WriteChannels == 0) return;
            if (color.a <= 0f || parameters.Dynamics != null && (parameters.Dynamics.opacity <= 0f || parameters.Dynamics.flow <= 0f))
                return;
            parameters.Dynamics?.EnsureHlsl();
            if (!TiledCanvasUtility.IsInvertible(Owner.PixelCanvasTransform)) return;
            var canvasSize = new Vector2(outputWidth, outputHeight);
            fromSourceUv = Owner.PixelCanvasTransform.Map(fromSourceUv, canvasSize);
            toSourceUv = Owner.PixelCanvasTransform.Map(toSourceUv, canvasSize);
            if (!ProjectiveMatrix.Finite(fromSourceUv.x) || !ProjectiveMatrix.Finite(fromSourceUv.y) ||
                !ProjectiveMatrix.Finite(toSourceUv.x) || !ProjectiveMatrix.Finite(toSourceUv.y)) return;
            RenderTexture surface = renderingBrushTipPreview ? EnsurePaintSurface(outputWidth, outputHeight) : null;
            if (!renderingBrushTipPreview) EnsureTiledSource(outputWidth, outputHeight);
            if (parameters.WriteChannels != 15) preserveStraightPaintRgb = pixels != null;

            NormalizeSettings();
            outputWidth = Mathf.Max(1, outputWidth);
            outputHeight = Mathf.Max(1, outputHeight);
            Vector2 pixelDelta = new Vector2(
                (toSourceUv.x - fromSourceUv.x) * outputWidth,
                (toSourceUv.y - fromSourceUv.y) * outputHeight);
            float distance = pixelDelta.magnitude;
            int steps = distance > 0f ? Mathf.Max(1, Mathf.CeilToInt(distance / parameters.SpacingPixels)) : 0;
            bool rememberFirst = brushStampIndex == 0 && includeStart && distance == 0f &&
                !parameters.PixelPerfect && !initialDirectionKnown && parameters.Dynamics?.NeedsDirection == true;
            int brushBudget = 8192;
            if (parameters.WrapCanvas && steps > 0)
            {
                int copies = UsesRepeatedPattern ? repeatCount : 1;
                if (repeatMode == PaintRepeatMode.Grid) copies *= repeatSecondaryCount;
                if (UsesMirrorPattern && mirrorAcrossVerticalAxis) copies *= 2;
                if (UsesMirrorPattern && mirrorAcrossHorizontalAxis) copies *= 2;
                float maxStampSize = parameters.Size * (1f + (parameters.Dynamics?.sizeJitter ?? 0f));
                if (parameters.Dynamics?.CanRotateTip == true) maxStampSize *= Mathf.Sqrt(2f);
                double coverage = Math.Max(1d, copies * (double)Mathf.Min(maxStampSize, outputWidth) * Mathf.Min(maxStampSize, outputHeight));
                int sampleBudget = Mathf.Clamp((int)Math.Min(8192d, 64000000d / coverage), 1, 8192);
                steps = Mathf.Min(steps, sampleBudget);
                brushBudget = sampleBudget + 1;
            }

            segmentStamps ??= new List<PaintStamp>(256);
            segmentStamps.Clear();
            using (WhimTexProfiler.Measure("brush.build_stamps", layer: Owner))
            {
                if (parameters.PixelPerfect)
                    BuildPencilSegment(fromSourceUv, toSourceUv, outputWidth, outputHeight, includeStart, parameters, steps);
                else BuildBrushSegment(fromSourceUv, toSourceUv, outputWidth, outputHeight, includeStart, parameters,
                    distance, brushBudget);
            }

            BrushDynamics dynamics = parameters.Dynamics;
            bool stampBlend = dynamics != null && dynamics.BlendsEachStamp(parameters.Erase);
            if (segmentStamps.Count > 0)
            {
                if (renderingBrushTipPreview) EnsureAdvancedStroke(surface, stampBlend, dynamics?.PressureOpacity == true);
                else EnsureTiledStroke(parameters, outputWidth, outputHeight);
            }
            if (rememberFirst && segmentStamps.Count > 0) RememberFirstBrush(fromSourceUv, outputWidth, outputHeight, parameters);
            else if (firstBrushPending && segmentStamps.Count > 0) ClearFirstBrush();

            DrawBrushStamps(surface, segmentStamps, outputWidth, outputHeight, parameters);
        }

        private void DrawBrushStamps(RenderTexture surface, List<PaintStamp> stamps, int outputWidth, int outputHeight, PaintStrokeParameters parameters)
        {
            if (stamps.Count == 0) return;
            using var profile = WhimTexProfiler.Measure("brush.submit_batch", layer: Owner);
            WhimTexProfiler.Event("brush.stamp_count", "counter", value: stamps.Count);
            BrushDynamics dynamics = parameters.Dynamics;
            bool stampBlend = dynamics != null && dynamics.BlendsEachStamp(parameters.Erase);
            Color color = parameters.Color;
            color.a *= dynamics != null ? dynamics.flow : 1f;
            brushCompositeParameters = parameters;
            brushCompositeTransform = Owner.PixelCanvasTransform.ToMatrix(outputWidth, outputHeight);

            paintSurfaceDirty = true;
            if (stamps.Count > 0)
            {
                if (brushPreviewRevision != paintSurfaceRevision) brushPreviewValid = false;
                if (brushInspectorRevision != paintSurfaceRevision) brushInspectorValid = false;
                unchecked { paintSurfaceRevision++; }
                brushPreviewRevision = paintSurfaceRevision;
                brushInspectorRevision = paintSurfaceRevision;
            }
            PaintBrushRenderer.Draw(
                surface,
                stamps,
                parameters.Size,
                parameters.Hardness,
                parameters.PixelPerfect,
                parameters.Shape,
                color,
                false,
                outputWidth,
                outputHeight,
                patternCenter,
                parameters.WrapCanvas,
                Owner.PixelCanvasTransform,
                colorRange == LayerColorRange.Standard,
                // Selection clips the assembled change once, so overlapping dabs cannot harden it.
                false, null, dynamics, parameters.StandardColorInputs,
                stampBlend, blendRange == LayerBlendRange.HDR, strokeBase: paintSurface, tiledStroke: advancedStroke, raster: tiledSurface);
            if (tiledSurface != null) IncludeTiledBrushBounds(PaintBrushRenderer.DrawBounds);
            else IncludeBrushBounds(PaintBrushRenderer.DrawBounds);
            WhimTexProfiler.Event("brush.stroke_page_bytes", "counter", value: tiledSurface?.AllocatedBytes ?? advancedStroke.Bytes);
            WhimTexProfiler.Event("brush.stroke_pool_bytes", "counter", value: PaintStrokeBuffer.PooledBytes);
            WhimTexProfiler.Event("brush.dirty_bounds_pixels", "counter", value: (double)brushDirtyBounds.width * brushDirtyBounds.height);
        }

        private void BuildPencilSegment(Vector2 from, Vector2 to, int width, int height,
            bool includeStart, PaintStrokeParameters parameters, int maxSteps)
        {
            bool singleStamp = repeatMode == PaintRepeatMode.None;
            var plainStamp = new PaintStamp { clipRect = new Vector4(0f, 0f, 1f, 1f) };
            from = PaintStrokeParameters.SnapPencilCenter(from, width, height, parameters.Size);
            to = PaintStrokeParameters.SnapPencilCenter(to, width, height, parameters.Size);
            float offset = ((Mathf.RoundToInt(parameters.Size) & 1) == 0) ? 0f : 0.5f;
            int x = Mathf.RoundToInt(from.x * width - offset), y = Mathf.RoundToInt(from.y * height - offset);
            int endX = Mathf.RoundToInt(to.x * width - offset), endY = Mathf.RoundToInt(to.y * height - offset);
            int dx = Mathf.Abs(endX - x), dy = Mathf.Abs(endY - y);
            if (maxSteps > 0 && maxSteps < Mathf.Max(dx, dy))
            {
                for (int step = includeStart ? 0 : 1; step <= maxSteps; step++)
                    AddPoint(Vector2.Lerp(from, to, (float)step / maxSteps));
                return;
            }
            int sx = x < endX ? 1 : -1, sy = y < endY ? 1 : -1;
            int error = dx - dy;
            bool first = true;
            while (true)
            {
                if (!first || includeStart)
                    AddPoint(new Vector2((x + offset) / width, (y + offset) / height));
                if (x == endX && y == endY) break;
                int twice = error * 2;
                if (twice > -dy) { error -= dy; x += sx; }
                if (twice < dx) { error += dx; y += sy; }
                first = false;
            }

            void AddPoint(Vector2 point)
            {
                if (parameters.WrapCanvas)
                    point = TiledCanvasUtility.Wrap(point);
                point = PaintStrokeParameters.SnapPencilCenter(point, width, height, parameters.Size);
                if (tiledSurface == null && !parameters.OverlapsCanvas(point, width, height)) return;
                // With no pattern there is exactly one stamp; no symmetry lists or deduplication are needed.
                if (singleStamp)
                {
                    plainStamp.center = PaintStrokeParameters.SnapPencilCenter(point, width, height, parameters.Size);
                    segmentStamps.Add(plainStamp);
                    return;
                }
                BuildPatternStamps(point, width, height);
                patternStampSet.Clear();
                for (int i = 0; i < patternStamps.Count; i++)
                {
                    PaintStamp stamp = patternStamps[i];
                    stamp.center = PaintStrokeParameters.SnapPencilCenter(stamp.center, width, height, parameters.Size);
                    if (patternStampSet.Add(stamp)) segmentStamps.Add(stamp);
                }
            }
        }

        internal void ClearSurface(int width, int height)
        {
            if (HasTiledSource) { ClearTiledSource(width, height); return; }
            InvalidateAlphaCoverage();
            unchecked { paintSurfaceRevision++; }
            ReleaseAdvancedStroke();
            RenderTexture surface = EnsurePaintSurface(width, height);
            if (surface == null)
                return;

            CapturePixelEdit(new RectInt(0, 0, surface.width, surface.height));
            paintSurfaceDirty = true;
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = surface;
                using var profile = WhimTexProfiler.Measure("brush.clear", layer: Owner);
                using (profile.Gpu()) GL.Clear(true, true, Color.clear);
            }
            finally
            {
                RenderTexture.active = previous;
            }
            SyncSurfaceToTexture();
        }

        internal void SyncPendingSurfaceToTexture()
        {
            if (HasTiledSource)
            {
                try { CommitTiledStroke(); }
                catch (TiledPaintResourceLostException) { RecoverPaintGpuResources(); throw; }
                PaintTileTransfer.DrainFor(pixels);
                return;
            }
            PaintTileTransfer.DrainFor(pixels);
            EnsureDeferredTexture();
            // A surface created for preview is only a derived copy. Reading it back
            // can quantize otherwise untouched source pixels and invalidate save caches.
            if (paintSurfaceDirty || pixels == null)
                SyncSurfaceToTexture();
        }

        internal void SyncSurfaceToTexture()
        {
            try
            {
                ValidateWorkingPaintResources();
                if (HasTiledSource && !tiledDenseEdit) { CommitTiledStroke(); PaintTileTransfer.DrainFor(pixels); return; }
                CommitBrushStroke();
                CommitPixelEdit();
            }
            catch (TiledPaintResourceLostException) { RecoverPaintGpuResources(); throw; }
            PaintTileTransfer.DrainFor(pixels);
            if (partialStorageCurrent && !paintSurfaceDirty) return;
            ClearFirstBrush();
            EnsureDeferredTexture();
            if (paintSurface == null)
                return;
            using var profile = WhimTexProfiler.Measure("transfer.drawing_readback", layer: Owner);

            if (pixels == null || pixels.width != paintSurface.width || pixels.height != paintSurface.height)
            {
                if (pixels != null && !AssetDatabase.Contains(pixels))
                { DrawingPixelHistory.ReleaseForTexture(pixels); UnityEngine.Object.DestroyImmediate(pixels); }
                pixels = new Texture2D(paintSurface.width, paintSurface.height, colorRange == LayerColorRange.HDR ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, false, colorRange == LayerColorRange.HDR)
                {
                    name = GetTextureName(),
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            bool hdrStorage = HdrUtility.IsHdr(pixels);
            // Match the readback staging format to storage. The working paint surface
            // stays half precision; standard storage is encoded to 8-bit on the GPU.
            RenderTexture straight = ProfiledRenderTexture.GetTemporary(
                paintSurface.width,
                paintSurface.height,
                0,
                hdrStorage ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            try
            {
                BlitStraightSurface(straight, hdrStorage ? 3f : 2f);

                RenderTexture.active = straight;
                using (WhimTexProfiler.Measure("transfer.texture_readback", layer: Owner))
                    WhimTexProfiler.ReadPixels(pixels, new Rect(0f, 0f, straight.width, straight.height), 0, 0, false);
                using (WhimTexProfiler.Measure("transfer.texture_upload", layer: Owner))
                    pixels.Apply(false, false);
                tiledBaseEmpty = false;
                paintSurfaceDirty = false;
                pixels.name = GetTextureName();
                if (AssetDatabase.Contains(pixels))
                    EditorUtility.SetDirty(pixels);
            }
            finally
            {
                RenderTexture.active = previous;
                ProfiledRenderTexture.ReleaseTemporary(straight);
            }
        }

        private void BlitStraightSurface(RenderTexture target, float mode)
        {
            if (HasTiledSource && !tiledDenseEdit) { BlitTiledStraight(target, mode); return; }
            ConvertStraightSurface(target, mode, null);
        }

        private void ConvertStraightSurface(RenderTexture target, float mode, PaintTileSet tiles)
        {
            Material conversion = WhimTexMaterials.AlphaConversion;
            using var profile = WhimTexProfiler.Measure("layer.drawing_convert", layer: Owner);
            using var gpu = profile.Gpu();
            WhimTexProfiler.Event("layer.drawing_convert_pixels", "counter", value: tiles != null ? tiles.PixelCount : (double)target.width * target.height);
            if (conversion == null || !conversion.shader.isSupported)
                throw new InvalidOperationException("Drawing source conversion shader is unavailable.");
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                conversion.SetFloat("_Mode", mode);
                conversion.SetFloat("_StraightFallback", (hasBakedPixelFrame || preserveStraightPaintRgb) && pixels != null ? HdrUtility.IsHdr(pixels) ? 1f : 2f : 0f);
                conversion.SetTexture("_OriginalStraight", pixels);
                ConfigureBrushComposite(conversion);
                using (var blit = WhimTexProfiler.Measure("layer.drawing_convert_blit", layer: Owner))
                using (blit.Gpu())
                {
                    if (advancedStroke != null)
                    {
                        if (tiles == null)
                        {
                            conversion.SetFloat("_PendingBrush", 0);
                            Graphics.Blit(paintSurface, target, conversion);
                        }
                        DrawBrushPreviewTiles(target, conversion, tiles ?? advancedStroke.touched);
                    }
                    else if (tiles == null) Graphics.Blit(paintSurface, target, conversion);
                    else DrawBrushPreviewTiles(target, conversion, tiles);
                }
            }
            finally
            {
                ClearBrushComposite(conversion);
                conversion.SetFloat("_StraightFallback", 0f);
                conversion.SetTexture("_OriginalStraight", null);
                conversion.SetTexture("_MainTex", null);
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
            }
        }

        // Adopts an already decoded image as this layer's own pixels. The texture keeps its source
        // resolution, so callers fit the transform instead of resampling it to the canvas.
        internal void AdoptStoredTexture(Texture2D texture)
        {
            if (HasTiledSource) { FlushTiledStorage(); ReleaseTiledRuntime(); DestroyTiledPixels(false); }
            tiledSourceEnabled = tiledBaseEmpty = false; tiledSourceWidth = tiledSourceHeight = 0;
            PaintTileTransfer.Drain();
            deferredTexture = null;
            if (pixels != null && !AssetDatabase.Contains(pixels))
            { DrawingPixelHistory.ReleaseForTexture(pixels); UnityEngine.Object.DestroyImmediate(pixels); }
            pixels = texture;
            if (pixels == null)
                return;
            pixels.name = GetTextureName();
            pixels.hideFlags = HideFlags.HideAndDontSave;
            ReleasePaintSurface();
        }

        internal void CloneStoredTexture()
        {
            EnsureDeferredTexture();
            SyncPendingSurfaceToTexture();
            if (pixels == null)
                return;

            CloneTiledPixels();
            pixels = UnityEngine.Object.Instantiate(pixels);
            pixels.name = GetTextureName();
            pixels.hideFlags = HideFlags.HideAndDontSave;
            ReleasePaintSurface();
        }

        internal void DestroyStoredTextureWithUndo()
        {
            if (HasTiledSource) { FlushTiledStorage(); ReleaseTiledRuntime(); DestroyTiledPixels(true); }
            EnsureDeferredTexture();
            ReleasePaintSurface();
            if (pixels == null)
                return;

            Undo.DestroyObjectImmediate(pixels);
            pixels = null;
        }

        internal void InvalidateNativePixelUndo()
        {
            restoredPixelUndo = false;
            InvalidatePaintSurface();
        }

        internal void InvalidatePaintSurface()
        {
            if (WhimTexDocument.IsRefreshingUndo && ExactPixelTransferLost) return;
            if (WhimTexDocument.IsRefreshingUndo && restoredPixelUndo) { restoredPixelUndo = false; return; }
            // Native Undo can restore the pre-stroke storage mode before invalidating its live tiles.
            if (HasTiledSource || tiledSurface != null) { FlushTiledStorage(); ReleaseTiledRuntime(); }
            ReleasePaintSurface();
        }

        internal override void ReleaseTransientResources()
        {
            try { ReleasePaintResources(); }
            finally
            {
                DestroyTiledPixels(false);
                if (pixels != null && !AssetDatabase.Contains(pixels) &&
                    (pixels.hideFlags & HideFlags.DontSave) != 0)
                {
                    DrawingPixelHistory.ReleaseForTexture(pixels);
                    UnityEngine.Object.DestroyImmediate(pixels);
                    pixels = null;
                }
            }
        }

        // Detaching does not delete owned pixels: the caller or Undo may still own them.
        internal override void OnDetached() => ReleasePaintResources();

        internal void ReleasePaintResources()
        {
            try
            {
                EndStroke();
                if (paintSurfaceDirty) SyncSurfaceToTexture();
            }
            finally
            {
                visibleBounds = null;
                if (HasTiledSource) { FlushTiledStorage(); ReleaseTiledRuntime(); }
                brushDynamics?.ReleaseHlsl();
                ReleasePaintSurface();
            }
        }

        private RenderTexture EnsurePaintSurface(int fallbackWidth, int fallbackHeight)
        {
            ValidatePaintTexture(paintSurface);
            EnsureDeferredTexture();
            Vector2Int sourceSize = Owner.GetSourceCanvasSize(fallbackWidth, fallbackHeight);
            fallbackWidth = sourceSize.x; fallbackHeight = sourceSize.y;
            int width = pixels != null ? pixels.width : Mathf.Max(1, fallbackWidth);
            int height = pixels != null ? pixels.height : Mathf.Max(1, fallbackHeight);
            if (paintSurface != null && paintSurface.width == width && paintSurface.height == height)
            {
                WhimTexProfiler.TrackTexture(paintSurface, "drawing.surface", existing: true);
                return paintSurface;
            }

            ReleasePaintSurface();
            DrawingPixelHistory.LostTransferOwner(pixels)?.RequireExactPixels();
            paintSurface = new RenderTexture(
                width,
                height,
                0,
                RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Linear)
            {
                name = GetTextureName() + " (Paint Surface)",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                enableRandomWrite = BrushStrokeCompute.Supported
            };
            if (!paintSurface.Create() && paintSurface.enableRandomWrite)
            {
                paintSurface.Release();
                paintSurface.enableRandomWrite = false;
            }
            if (paintSurface.IsCreated() || paintSurface.Create()) WhimTexProfiler.TrackTexture(paintSurface, "drawing.surface");

            using var profile = WhimTexProfiler.Measure("layer.drawing_surface", layer: Owner);
            using var gpu = profile.Gpu();
            if (pixels != null)
            {
                RenderTexture previous = RenderTexture.active;
                try
                {
                    Material conversion = WhimTexMaterials.AlphaConversion;
                    if (conversion == null)
                    {
                        Graphics.Blit(pixels, paintSurface);
                    }
                    else
                    {
                        conversion.SetFloat("_Mode", 0f);
                        conversion.SetFloat("_DecodeSource", HdrUtility.IsHdr(pixels) ? 0f : 1f);
                        Graphics.Blit(pixels, paintSurface, conversion);
                    }
                }
                finally
                {
                    RenderTexture.active = previous;
                }
            }
            else
            {
                RenderTexture previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = paintSurface;
                    GL.Clear(true, true, Color.clear);
                }
                finally
                {
                    RenderTexture.active = previous;
                }
            }
            if (tiledSurface != null) tiledSurface.CopyRegion(new RectInt(0, 0, width, height), paintSurface, false);
            // Rebuild the dense half-precision base before importing any stored tile overrides.
            else RestoreHalfHistory();
            return paintSurface;
        }

        internal bool HasDeferredTexture => deferredTexture.HasValue && pixels == null;

        // Output-only rewrites preserve all Drawing blocks. Advance only a matching source revision;
        // unrelated/external changes must still be rejected when the pixels are materialized.
        internal void RebindDeferredTexture(string path, long oldLength, long oldTicks, long length, long ticks)
        {
            if (!HasDeferredTexture) return;
            var info = deferredTexture.Value;
            if (!string.Equals(info.sourcePath, path, StringComparison.Ordinal) ||
                info.sourceLength != oldLength || info.sourceWriteTicksUtc != oldTicks) return;
            deferredTexture = new TextureStorageRecord.DeferredTextureInfo(info.sourcePath, info.block,
                info.width, info.height, info.format, info.mipCount, info.linear, length, ticks);
        }

        internal void SetDeferredTexture(TextureStorageRecord.DeferredTextureInfo info)
        {
            if (pixels != null && !AssetDatabase.Contains(pixels))
                UnityEngine.Object.DestroyImmediate(pixels);
            pixels = null;
            deferredTexture = info;
            ReleasePaintSurface();
        }

        private void EnsureDeferredTexture()
        {
            if (!deferredTexture.HasValue || pixels != null)
                return;
            Texture2D loaded = TextureStorageRecord.MaterializeDeferredTexture(deferredTexture.Value);
            if (loaded == null)
                return;
            deferredTexture = null;
            pixels = loaded;
            pixels.name = GetTextureName();
            pixels.hideFlags = HideFlags.HideAndDontSave;
        }

        private void BuildPatternStamps(Vector2 sourceUv, int outputWidth, int outputHeight)
        {
            symmetryPoints ??= new List<Vector2>(4);
            patternStamps ??= new List<PaintStamp>(MaximumRepeatCount * 4);
            patternStampSet ??= new HashSet<PaintStamp>();
            symmetryPoints.Clear();
            patternStamps.Clear();
            patternStampSet.Clear();

            if (UsesMirrorPattern && repeatBoundaryMode == PaintRepeatBoundaryMode.Clip &&
                (mirrorAcrossVerticalAxis || mirrorAcrossHorizontalAxis))
            {
                int region = GetMirrorRegion(clipStrokeToInitialShape ? Owner.PixelCanvasTransform.Map(strokeRepeatShapeAnchor,new Vector2(outputWidth,outputHeight)) : sourceUv, outputWidth, outputHeight);
                AddMirrorClippedStamp(sourceUv, region);
                if (mirrorAcrossVerticalAxis)
                    AddMirrorClippedStamp(ReflectPoint(sourceUv, true, outputWidth, outputHeight), region ^ 1);
                if (mirrorAcrossHorizontalAxis)
                    AddMirrorClippedStamp(ReflectPoint(sourceUv, false, outputWidth, outputHeight), region ^ 2);
                if (mirrorAcrossVerticalAxis && mirrorAcrossHorizontalAxis)
                    AddMirrorClippedStamp(patternCenter * 2f - sourceUv, region ^ 3);
                return;
            }

            AddSymmetryPoint(sourceUv);
            if (UsesMirrorPattern && mirrorAcrossVerticalAxis)
                AddSymmetryPoint(ReflectPoint(sourceUv, true, outputWidth, outputHeight));
            if (UsesMirrorPattern && mirrorAcrossHorizontalAxis)
                AddSymmetryPoint(ReflectPoint(sourceUv, false, outputWidth, outputHeight));
            if (UsesMirrorPattern && mirrorAcrossVerticalAxis && mirrorAcrossHorizontalAxis)
            {
                AddSymmetryPoint(new Vector2(
                    patternCenter.x * 2f - sourceUv.x,
                    patternCenter.y * 2f - sourceUv.y));
            }

            for (int i = 0; i < symmetryPoints.Count; i++)
                AddRepeatedStamps(symmetryPoints[i], outputWidth, outputHeight);
        }

        private void AddSymmetryPoint(Vector2 point)
        {
            for (int i = 0; i < symmetryPoints.Count; i++)
            {
                if ((symmetryPoints[i] - point).sqrMagnitude < 0.00000001f)
                    return;
            }
            symmetryPoints.Add(point);
        }

        internal Vector2 GetMirrorAxisDirection(bool vertical)
        {
            float angle = Mathf.Repeat(mirrorAngle, 360f) * Mathf.Deg2Rad;
            float sine = Mathf.Sin(angle);
            float cosine = Mathf.Cos(angle);
            return vertical ? new Vector2(-sine, cosine) : new Vector2(cosine, sine);
        }

        private Vector2 ReflectPoint(Vector2 sourceUv, bool vertical, int width, int height)
        {
            Vector2 size = new Vector2(Mathf.Max(1, width), Mathf.Max(1, height));
            Vector2 delta = Vector2.Scale(sourceUv - patternCenter, size);
            Vector2 axis = GetMirrorAxisDirection(vertical);
            Vector2 reflected = 2f * Vector2.Dot(delta, axis) * axis - delta;
            return patternCenter + new Vector2(reflected.x / size.x, reflected.y / size.y);
        }

        private int GetMirrorRegion(Vector2 pointUv, int width, int height)
        {
            Vector2 delta = Vector2.Scale(pointUv - patternCenter, new Vector2(Mathf.Max(1, width), Mathf.Max(1, height)));
            Vector2 horizontal = GetMirrorAxisDirection(false);
            Vector2 vertical = new Vector2(-horizontal.y, horizontal.x);
            return (mirrorAcrossVerticalAxis && Vector2.Dot(delta, horizontal) >= 0f ? 1 : 0) |
                   (mirrorAcrossHorizontalAxis && Vector2.Dot(delta, vertical) >= 0f ? 2 : 0);
        }

        private void AddMirrorClippedStamp(Vector2 point, int region)
        {
            Vector2 horizontal = GetMirrorAxisDirection(false);
            AddStamp(point, 3, new Vector4(horizontal.x, horizontal.y,
                mirrorAcrossVerticalAxis ? ((region & 1) != 0 ? 1f : -1f) : 0f,
                mirrorAcrossHorizontalAxis ? ((region & 2) != 0 ? 1f : -1f) : 0f), 0f, 0f);
        }

        private void AddRepeatedStamps(Vector2 point, int outputWidth, int outputHeight)
        {
            int primaryCount = Mathf.Clamp(repeatCount, MinimumRepeatCount, MaximumRepeatCount);
            int secondaryCount = Mathf.Clamp(repeatSecondaryCount, MinimumRepeatCount, MaximumRepeatCount);
            bool clip = repeatBoundaryMode == PaintRepeatBoundaryMode.Clip;
            bool alternate = repeatElementMode == PaintRepeatElementMode.AlternateMirror;

            switch (repeatMode)
            {
                case PaintRepeatMode.Horizontal:
                {
                    GetRepeatedAxisCoordinate(point.x, primaryCount, out int sourceX, out float localX);
                    if (alternate && (sourceX & 1) != 0)
                        localX = 1f - localX;
                    for (int x = 0; x < primaryCount; x++)
                    {
                        float repeatedX = (x + (alternate && (x & 1) != 0 ? 1f - localX : localX)) /
                                          primaryCount;
                        Vector4 clipRect = new Vector4(
                            (float)x / primaryCount,
                            0f,
                            (float)(x + 1) / primaryCount,
                            1f);
                        AddStamp(new Vector2(repeatedX, point.y), clip ? 1 : 0, clipRect, 0f, 0f);
                    }
                    break;
                }

                case PaintRepeatMode.Vertical:
                {
                    GetRepeatedAxisCoordinate(point.y, primaryCount, out int sourceY, out float localY);
                    if (alternate && (sourceY & 1) != 0)
                        localY = 1f - localY;
                    for (int y = 0; y < primaryCount; y++)
                    {
                        float repeatedY = (y + (alternate && (y & 1) != 0 ? 1f - localY : localY)) /
                                          primaryCount;
                        Vector4 clipRect = new Vector4(
                            0f,
                            (float)y / primaryCount,
                            1f,
                            (float)(y + 1) / primaryCount);
                        AddStamp(new Vector2(point.x, repeatedY), clip ? 1 : 0, clipRect, 0f, 0f);
                    }
                    break;
                }

                case PaintRepeatMode.Grid:
                {
                    GetRepeatedAxisCoordinate(point.x, primaryCount, out int sourceX, out float localX);
                    GetRepeatedAxisCoordinate(point.y, secondaryCount, out int sourceY, out float localY);
                    if (alternate && ((sourceX + sourceY) & 1) != 0)
                        localX = 1f - localX;
                    for (int y = 0; y < secondaryCount; y++)
                    {
                        for (int x = 0; x < primaryCount; x++)
                        {
                            bool mirrored = alternate && ((x + y) & 1) != 0;
                            float repeatedX = (x + (mirrored ? 1f - localX : localX)) / primaryCount;
                            float repeatedY = (y + localY) / secondaryCount;
                            Vector4 clipRect = new Vector4(
                                (float)x / primaryCount,
                                (float)y / secondaryCount,
                                (float)(x + 1) / primaryCount,
                                (float)(y + 1) / secondaryCount);
                            AddStamp(new Vector2(repeatedX, repeatedY), clip ? 1 : 0, clipRect, 0f, 0f);
                        }
                    }
                    break;
                }

                case PaintRepeatMode.Radial:
                {
                    Vector2 canvasSize = new Vector2(Mathf.Max(1, outputWidth), Mathf.Max(1, outputHeight));
                    Vector2 deltaPixels = Vector2.Scale(point - patternCenter, canvasSize);
                    float radius = deltaPixels.magnitude;
                    float angle = Mathf.Atan2(deltaPixels.y, deltaPixels.x);
                    float sectorWidth = Mathf.PI * 2f / primaryCount;
                    float startAngle = RadialStartAngleRadians;
                    float sourceSectorPosition = (angle - startAngle) / sectorWidth;
                    int sourceSector = PositiveModulo(
                        Mathf.FloorToInt(sourceSectorPosition),
                        primaryCount);
                    float localAngle = Mathf.Repeat(angle - startAngle, sectorWidth);
                    if (alternate && (sourceSector & 1) != 0)
                        localAngle = sectorWidth - localAngle;
                    for (int sector = 0; sector < primaryCount; sector++)
                    {
                        bool mirrored = alternate && (sector & 1) != 0;
                        float repeatedAngle = startAngle + sector * sectorWidth +
                                              (mirrored ? sectorWidth - localAngle : localAngle);
                        Vector2 repeatedPixels = new Vector2(
                            Mathf.Cos(repeatedAngle) * radius,
                            Mathf.Sin(repeatedAngle) * radius);
                        Vector2 repeatedUv = patternCenter + new Vector2(
                            repeatedPixels.x / canvasSize.x,
                            repeatedPixels.y / canvasSize.y);
                        float clipCenter = startAngle + (sector + 0.5f) * sectorWidth;
                        AddStamp(
                            repeatedUv,
                            clip ? 2 : 0,
                            new Vector4(0f, 0f, 1f, 1f),
                            clipCenter,
                            sectorWidth * 0.5f);
                    }
                    break;
                }

                default:
                    AddStamp(point, 0, new Vector4(0f, 0f, 1f, 1f), 0f, 0f);
                    break;
            }
        }

        private static void GetRepeatedAxisCoordinate(
            float coordinate,
            int count,
            out int cell,
            out float local)
        {
            float repeatedCoordinate = coordinate * count;
            int unwrappedCell = Mathf.FloorToInt(repeatedCoordinate);
            cell = PositiveModulo(unwrappedCell, count);
            local = Mathf.Repeat(repeatedCoordinate, 1f);
        }

        private bool IsInSameRepeatShape(
            Vector2 anchorUv,
            Vector2 pointUv,
            int outputWidth,
            int outputHeight)
        {
            anchorUv=Owner.PixelCanvasTransform.Map(anchorUv,new Vector2(outputWidth,outputHeight));
            pointUv=Owner.PixelCanvasTransform.Map(pointUv,new Vector2(outputWidth,outputHeight));
            int primaryCount = Mathf.Clamp(repeatCount, MinimumRepeatCount, MaximumRepeatCount);
            int secondaryCount = Mathf.Clamp(repeatSecondaryCount, MinimumRepeatCount, MaximumRepeatCount);

            switch (repeatMode)
            {
                case PaintRepeatMode.Mirror:
                    return GetMirrorRegion(anchorUv, outputWidth, outputHeight) ==
                           GetMirrorRegion(pointUv, outputWidth, outputHeight);

                case PaintRepeatMode.Horizontal:
                    return GetCanvasRepeatCell(anchorUv.x, primaryCount) ==
                           GetCanvasRepeatCell(pointUv.x, primaryCount);

                case PaintRepeatMode.Vertical:
                    return GetCanvasRepeatCell(anchorUv.y, primaryCount) ==
                           GetCanvasRepeatCell(pointUv.y, primaryCount);

                case PaintRepeatMode.Grid:
                    return GetCanvasRepeatCell(anchorUv.x, primaryCount) ==
                           GetCanvasRepeatCell(pointUv.x, primaryCount) &&
                           GetCanvasRepeatCell(anchorUv.y, secondaryCount) ==
                           GetCanvasRepeatCell(pointUv.y, secondaryCount);

                case PaintRepeatMode.Radial:
                    return GetRadialRepeatSector(anchorUv, primaryCount, outputWidth, outputHeight) ==
                           GetRadialRepeatSector(pointUv, primaryCount, outputWidth, outputHeight);

                default:
                    return true;
            }
        }

        private static int GetCanvasRepeatCell(float coordinate, int count)
        {
            float clamped = Mathf.Clamp(coordinate, 0f, 1f - Mathf.Epsilon);
            return Mathf.Clamp(Mathf.FloorToInt(clamped * count), 0, count - 1);
        }

        private int GetRadialRepeatSector(
            Vector2 pointUv,
            int count,
            int outputWidth,
            int outputHeight)
        {
            Vector2 canvasSize = new Vector2(Mathf.Max(1, outputWidth), Mathf.Max(1, outputHeight));
            Vector2 deltaPixels = Vector2.Scale(pointUv - patternCenter, canvasSize);
            float angle = Mathf.Atan2(deltaPixels.y, deltaPixels.x);
            float sectorWidth = Mathf.PI * 2f / count;
            float startAngle = RadialStartAngleRadians;
            return PositiveModulo(Mathf.FloorToInt((angle - startAngle) / sectorWidth), count);
        }

        private static int PositiveModulo(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }

        private void AddStamp(
            Vector2 center,
            int clipMode,
            Vector4 clipRect,
            float clipAngleCenter,
            float clipAngleHalfWidth)
        {
            PaintStamp stamp = new PaintStamp
            {
                center = center,
                clipMode = clipMode,
                clipRect = clipRect,
                clipAngleCenter = clipAngleCenter,
                clipAngleHalfWidth = clipAngleHalfWidth
            };
            if (patternStampSet.Add(stamp))
                patternStamps.Add(stamp);
        }

        private void ReleasePaintSurface()
        {
            ReleasePixelEdit();
            alphaCoverage?.Dispose(); alphaCoverage = null;
            unchecked { paintSurfaceRevision++; }
            PaintTileTransfer.Drain();
            partialStorageCurrent = false;
            pixelUndoLabel = null;
            preserveStraightPaintRgb = false;
            ReleasePaintWriteProtection();
            ReleaseAdvancedStroke();
            ReleaseSmudgeStroke();
            paintSurfaceDirty = false;
            if (paintSurface != null)
            {
                paintSurface.Release();
                WhimTexProfiler.ReleaseTexture(paintSurface);
                UnityEngine.Object.DestroyImmediate(paintSurface);
            }
            // Unity compares a destroyed texture to null while its managed reference still exists.
            paintSurface = null;
        }

        private string GetTextureName()
        {
            return (string.IsNullOrWhiteSpace(layerName) ? "Drawing Layer" : layerName) + " Pixels";
        }

        internal struct PaintStamp : IEquatable<PaintStamp>
        {
            public BrushStampContext dynamicContext;
            public float size;
            public float rotation;
            public int flip;
            public Color color;
            public float opacityPressure;
            public Vector2 center;
            public int clipMode;
            public Vector4 clipRect;
            public float clipAngleCenter;
            public float clipAngleHalfWidth;

            public bool Equals(PaintStamp other)
            {
                return center.Equals(other.center) &&
                       clipMode == other.clipMode &&
                       clipRect.Equals(other.clipRect) &&
                       clipAngleCenter.Equals(other.clipAngleCenter) &&
                       clipAngleHalfWidth.Equals(other.clipAngleHalfWidth);
            }

            public override bool Equals(object obj)
            {
                return obj is PaintStamp other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hashCode = center.GetHashCode();
                    hashCode = (hashCode * 397) ^ clipMode;
                    hashCode = (hashCode * 397) ^ clipRect.GetHashCode();
                    hashCode = (hashCode * 397) ^ clipAngleCenter.GetHashCode();
                    hashCode = (hashCode * 397) ^ clipAngleHalfWidth.GetHashCode();
                    return hashCode;
                }
            }
        }

        private static partial class PaintBrushRenderer
        {
            // UV bounds of geometry actually submitted by the last Draw, including wrap/projective fallback.
            public static Rect DrawBounds { get; private set; }
            internal static readonly PaintTileSet DrawTiles = new PaintTileSet();
            private static readonly int ColorId = Shader.PropertyToID("_Color");
            private static readonly int HardnessId = Shader.PropertyToID("_Hardness");
            private static readonly int CanvasSizeId = Shader.PropertyToID("_CanvasSize");
            private static readonly int PatternCenterId = Shader.PropertyToID("_PatternCenter");
            private static readonly int SourceBlendId = Shader.PropertyToID("_SrcBlend");
            private static readonly int DestinationBlendId = Shader.PropertyToID("_DstBlend");

            public static void Draw(
                RenderTexture target,
                List<PaintStamp> stamps,
                float sizePixels,
                float hardness,
                bool pixelPerfect,
                PencilShape shape,
                Color color,
                bool erase,
                int outputWidth,
                int outputHeight,
                Vector2 patternCenter,
                bool wrapCanvas,
                TextureTransform transform, bool standard, bool hdrStorage, Texture selectionMask = null, BrushDynamics dynamics = null,
                bool standardColorInputs = false, bool stampBlend = false, bool hdrBlend = false,
                ProjectiveMatrix? maskCanvasToSource = null, Texture strokeBase = null, PaintStrokeBuffer tiledStroke = null,
                TiledPaintSurface raster = null, Rect? sourceRegion = null)
            {
                DrawBounds = default;
                if (target != null) DrawTiles.Reset(target.width, target.height);
                else if (raster != null) DrawTiles.Reset(raster.Frame.SourceWidth, raster.Frame.SourceHeight);
                if ((target == null && raster == null) || stamps == null || stamps.Count == 0)
                    return;

                bool dynamic = dynamics?.DynamicTip == true;
                Material material = dynamic ? dynamics.hlslProgram.DynamicMaterial : WhimTexMaterials.PaintBrush;
                if (material == null)
                    return;

                bool variation = dynamics != null && dynamics.PerStamp;
                bool pressureOpacity = dynamics?.PressureOpacity == true && !maskCanvasToSource.HasValue;
                bool sequential = stampBlend || pressureOpacity;
                material.SetVector("_BackdropTransform", new Vector4(1f, 1f, 0f, 0f));
                material.SetVector("_StrokeBaseTransform", new Vector4(1f, 1f, 0f, 0f));
                material.SetFloat("_CoverageMask", maskCanvasToSource.HasValue ? 1f : 0f);
                material.SetFloat("_BlendOperation", maskCanvasToSource.HasValue
                    ? (float)UnityEngine.Rendering.BlendOp.Max : (float)UnityEngine.Rendering.BlendOp.Add);
                if (maskCanvasToSource.HasValue) maskCanvasToSource.Value.SetShader(material, "_MaskRow");
                Texture2D tip = dynamics?.tip;
                bool textured = tip != null || dynamic;
                meshSequence = dynamic && dynamics.hlslProgram.UsesSequence;
                meshMotion = dynamic && dynamics.hlslProgram.UsesMotion;
                if (meshSequence) material.SetVector("_WhimTex_StrokeSequence", stamps[0].dynamicContext.StrokeUniform);
                if (meshMotion) material.SetFloat("_WhimTex_BrushStrokeDirection", dynamics.rotationMode == BrushRotationMode.StrokeDirection ? 1f : 0f);
                if (!dynamic)
                {
                    if (variation && !textured) material.EnableKeyword("BRUSH_DYNAMICS");
                    else material.DisableKeyword("BRUSH_DYNAMICS");
                    if (textured) material.EnableKeyword("BRUSH_TEXTURE");
                    else material.DisableKeyword("BRUSH_TEXTURE");
                }
                material.SetTexture("_BrushTip", textured ? tip : Texture2D.whiteTexture);
                material.SetFloat("_TipChannel", dynamics != null ? (int)dynamics.tipChannel : 0f);
                bool sdfGradient = !pixelPerfect && dynamics != null && dynamics.UsesSdfGradient;
                material.SetFloat("_TipSdf", sdfGradient ? 1f : 0f);
                material.SetTexture("_BrushSdfGradient", sdfGradient
                    ? GetBrushSdfGradient(dynamics, standardColorInputs) : Texture2D.whiteTexture);
                material.SetFloat("_TipStandard", standard ? 1f : 0f);
                material.SetFloat("_StampBlendEnabled", stampBlend ? 1f : 0f);
                material.SetFloat("_PressureOpacity", pressureOpacity ? 1f : 0f);
                // Ordinary accumulation never samples the source. Binding a full-size UAV
                // anyway adds an unnecessary GPU resource dependency to every stamp batch.
                material.SetTexture("_StrokeBase", sequential ? strokeBase : null);
                material.SetFloat("_StampBlendMode", dynamics != null ? (int)dynamics.blend : 0f);
                material.SetFloat("_HdrBlend", hdrBlend ? 1f : 0f);
                float tipExtent = tip != null ? Mathf.Max(tip.width, tip.height) : 1f;
                material.SetVector("_TipAspect", tip != null ? new Vector4(tip.width / tipExtent, tip.height / tipExtent, 0f, 0f) : Vector4.one);
                material.SetFloat("_TipDecode", tip != null && tip.isDataSRGB && QualitySettings.activeColorSpace == ColorSpace.Gamma ? 1f : 0f);
                material.SetFloat("_TipEncodeMask", tip != null && tip.isDataSRGB && QualitySettings.activeColorSpace == ColorSpace.Linear ? 1f : 0f);

                float radiusX = sizePixels / Mathf.Max(1f, outputWidth) * 0.5f;
                float radiusY = sizePixels / Mathf.Max(1f, outputHeight) * 0.5f;
                color = HdrUtility.DecodePaintColor(color);
                if (standard) color = HdrUtility.Saturate(color);
                material.SetVector(ColorId, (Vector4)color);
                material.SetFloat(HardnessId, Mathf.Clamp01(hardness));
                material.SetFloat("_PencilShape", pixelPerfect ? (int)shape + 1f : 0f);
                material.SetVector(CanvasSizeId, new Vector4(outputWidth, outputHeight, 0f, 0f));
                material.SetVector(PatternCenterId, new Vector4(patternCenter.x, patternCenter.y, 0f, 0f));
                material.SetTexture("_SelectionMask", selectionMask != null ? selectionMask : Texture2D.whiteTexture);
                material.SetFloat("_UseSelection", selectionMask != null ? 1f : 0f);
                material.SetFloat("_SelectionWrap", wrapCanvas ? 1f : 0f);
                var sourceToCanvas = transform.ToMatrix(outputWidth, outputHeight);
                if (!sourceToCanvas.TryInverse(out var canvasToSource)) return;
                sourceToCanvas.SetShader(material, "_PaintRow");
                material.SetFloat("_BrushSize", sizePixels);
                material.SetFloat("_CanvasWrap", wrapCanvas ? 1 : 0);
                material.SetFloat(
                    SourceBlendId,
                    erase
                        ? (float)UnityEngine.Rendering.BlendMode.Zero
                        : (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat(
                    DestinationBlendId,
                    (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

                RenderTexture previous = RenderTexture.active;
                RenderTexture snapshot = null;
                rasterTarget = raster;
                meshRegion = sourceRegion ?? new Rect(0, 0, 1, 1);
                try
                {
                    // Timestamp only the drawing batch after material/LUT/transform preparation.
                    // Mesh submission gaps remain part of the elapsed GPU marker interval.
                    using var profile = WhimTexProfiler.Measure("brush.draw_batch");
                    using var gpu = profile.Gpu();
                    if (!sequential && standard && hdrStorage && !erase)
                    {
                        snapshot = HdrUtility.Temporary(target.width, target.height);
                        Graphics.Blit(target, snapshot);
                        material.SetTexture("_Backdrop", snapshot);
                    }
                    RenderTexture.active = target;
                    GL.PushMatrix();
                    try
                    {
                        GL.LoadOrtho();
                        for (int pass = snapshot != null && !sequential ? 0 : 1; pass < 2; pass++)
                        {
                            material.SetFloat("_PrepareStandard", pass == 0 ? 1f : 0f);
                            material.SetFloat(SourceBlendId, pass == 0 || !erase ? 1f : 0f);
                            material.SetFloat(DestinationBlendId, pass == 0 || sequential ? 0f : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                            if (!material.SetPass(0))
                                return;

                            if (!sequential) BeginBrushMesh();
                            try
                            {
                                for (int i = 0; i < stamps.Count; i++)
                                {
                                    PaintStamp stamp = stamps[i];
                                    float dabSize = variation ? stamp.size : sizePixels;
                                    {
                                        Color dabColor = color;
                                        if (variation)
                                        {
                                            Color encoded = stamp.color;
                                            dabColor = HdrUtility.DecodePaintColor(encoded);
                                            if (standard) dabColor = HdrUtility.Saturate(dabColor);
                                        }
                                        meshColor = new Vector3(dabColor.r, dabColor.g, dabColor.b);
                                        meshStamp = new Vector4(dabSize, dabColor.a, stamp.rotation, stamp.flip);
                                    }
                                    float dabRadiusX = variation ? dabSize / outputWidth * .5f : radiusX;
                                    float dabRadiusY = variation ? dabSize / outputHeight * .5f : radiusY;
                                    if (textured && stamp.rotation != 0f)
                                    {
                                        float extent = Mathf.Abs(Mathf.Cos(stamp.rotation)) + Mathf.Abs(Mathf.Sin(stamp.rotation));
                                        dabRadiusX *= extent;
                                        dabRadiusY *= extent;
                                    }
                                    if (!pixelPerfect && !textured && !sdfGradient)
                                    {
                                        // Reserve the outer half-pixel AA fringe, also after a layer transform.
                                        float canvasPadding = CanvasPixelPadding(stamp.center, canvasToSource, sourceToCanvas, outputWidth, outputHeight,
                                            raster != null ? 1d / raster.Frame.SourceWidth : meshRegion.width / target.width,
                                            raster != null ? 1d / raster.Frame.SourceHeight : meshRegion.height / target.height);
                                        dabRadiusX += canvasPadding / outputWidth;
                                        dabRadiusY += canvasPadding / outputHeight;
                                    }
                                    if (sequential) BeginBrushMesh();
                                    try
                                    {
                                        DrawCanvasStamp(stamp, dabRadiusX, dabRadiusY, canvasToSource, wrapCanvas);
                                    }
                                    finally
                                    {
                                        if (sequential)
                                        {
                                            if (tiledStroke == null && raster == null) CopyStampBackdrop(target, material, ref snapshot);
                                            EndBrushMesh(target, material, tiledStroke, true);
                                        }
                                    }
                                }
                            }
                            finally
                            {
                                if (!sequential) EndBrushMesh(target, material, tiledStroke);
                            }
                        }
                    }
                    finally
                    {
                        GL.PopMatrix();
                    }
                }
                finally
                {
                    RenderTexture.active = previous;
                    rasterTarget = null;
                    material.SetFloat("_PrepareStandard", 0f);
                    material.SetFloat("_CoverageMask", 0f);
                    material.SetFloat("_BlendOperation", (float)UnityEngine.Rendering.BlendOp.Add);
                    material.SetFloat("_StampBlendEnabled", 0f);
                    material.SetFloat("_PressureOpacity", 0f);
                    material.SetTexture("_StrokeBase", null);
                    material.SetTexture("_Backdrop", null);
                    if (snapshot != null) ProfiledRenderTexture.ReleaseTemporary(snapshot);
                }
            }

            internal static float CanvasPixelPadding(Vector2 center, ProjectiveMatrix toSource, ProjectiveMatrix toCanvas,
                int width, int height, double pixelX, double pixelY)
            {
                if (toSource.TryPoint(center, out var source) &&
                    toCanvas.TryPoint(new Double2(source.x + pixelX, source.y), out var x) &&
                    toCanvas.TryPoint(new Double2(source.x, source.y + pixelY), out var y))
                    return Mathf.Max(1, Vector2.Scale((Vector2)x - center, new Vector2(width, height)).magnitude +
                        Vector2.Scale((Vector2)y - center, new Vector2(width, height)).magnitude);
                return 1;
            }

            private static void DrawCanvasStamp(in PaintStamp stamp, float rx, float ry, ProjectiveMatrix inverse, bool wrap)
            {
                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                int first=wrap?-1:0, last=wrap?1:0;
                for(int tx=first;tx<=last;tx++)
                for(int ty=first;ty<=last;ty++)
                {
                    double x0=stamp.center.x+tx-rx,x1=stamp.center.x+tx+rx;
                    double y0=stamp.center.y+ty-ry,y1=stamp.center.y+ty+ry;
                    if(wrap) { x0=Math.Max(0,x0);y0=Math.Max(0,y0);x1=Math.Min(1,x1);y1=Math.Min(1,y1); }
                    if(x1<=x0 || y1<=y0)continue;
                    var a = new Double2(x0,y0);
                    var b = new Double2(x1,y0);
                    var c = new Double2(x1,y1);
                    var d = new Double2(x0,y1);
                    double wa=inverse.m20*a.x+inverse.m21*a.y+inverse.m22;
                    double wb=inverse.m20*b.x+inverse.m21*b.y+inverse.m22;
                    double wc=inverse.m20*c.x+inverse.m21*c.y+inverse.m22;
                    double wd=inverse.m20*d.x+inverse.m21*d.y+inverse.m22;
                    if (wa*wb>0 && wa*wc>0 && wa*wd>0 &&
                        inverse.TryPoint(a,out var pa) && inverse.TryPoint(b,out var pb) &&
                        inverse.TryPoint(c,out var pc) && inverse.TryPoint(d,out var pd))
                    {
                        var lo = Vector2.Min(Vector2.Min(pa,pb),Vector2.Min(pc,pd));
                        var hi = Vector2.Max(Vector2.Max(pa,pb),Vector2.Max(pc,pd));
                        min = Vector2.Min(min, rasterDrawing ? lo : Vector2.Max(meshRegion.min,lo));
                        max = Vector2.Max(max, rasterDrawing ? hi : Vector2.Min(meshRegion.max,hi));
                    }
                    else { min=meshRegion.min;max=meshRegion.max; }
                }
                if (max.x<=min.x || max.y<=min.y) return;
                // Native Raster bins the actual quads into its signed tiles in Append.
                if (!rasterDrawing)
                {
                    DrawTiles.IncludeUv(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
                    meshDrawTiles.IncludeUv(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
                }
                DrawBounds = DrawBounds.width <= 0f ? Rect.MinMaxRect(min.x, min.y, max.x, max.y)
                    : Rect.MinMaxRect(Mathf.Min(DrawBounds.xMin, min.x), Mathf.Min(DrawBounds.yMin, min.y),
                        Mathf.Max(DrawBounds.xMax, max.x), Mathf.Max(DrawBounds.yMax, max.y));
                AddBrushMeshVertex(min.x,min.y,0,0,in stamp,0);
                AddBrushMeshVertex(min.x,max.y,0,1,in stamp,0);
                AddBrushMeshVertex(max.x,max.y,1,1,in stamp,0);
                AddBrushMeshVertex(max.x,min.y,1,0,in stamp,0);
            }
        }
    }
}
