using System;
using UnityEngine;
using UnityEngine.Rendering;
using DCFApixels.WhimTex.TiledPaint;

namespace DCFApixels.WhimTex
{
    public sealed partial class DrawingLayerBehaviour
    {
        [NonSerialized] private BrushSpacingState brushSpacingState;
        [NonSerialized] private uint brushRandomState;
        [NonSerialized] private uint brushStampIndex;
        [NonSerialized] private float brushDirection;
        [NonSerialized] private Vector2 initialBrushDeltaPixels;
        [NonSerialized] private bool brushTintPrepared;
        [NonSerialized] private float previousBrushPressure;
        [NonSerialized] private bool hasBrushPressure;
        [NonSerialized] private BrushStampContext dynamicStroke;
        [NonSerialized] private bool dynamicStrokeStarted;
        [NonSerialized] private double brushDistance, lastLoadDistance;
        [NonSerialized] private float paintLoad;
        [NonSerialized] private PaintToolSettings pickupSlot;
        [NonSerialized] private PickupBuffer pickupBuffer;
        [NonSerialized] private double dynamicStrokeStartDistance;
        [NonSerialized] private Vector2 dynamicPreviousStampPoint;
        [NonSerialized] private bool dynamicHasPreviousStamp;
        [NonSerialized] private RectInt brushDirtyBounds;
        [NonSerialized] private bool initialDirectionKnown;
        [NonSerialized] private bool firstBrushPending;
        [NonSerialized] private Vector2 firstBrushPosition;
        [NonSerialized] private float firstBrushSpacing, firstBrushAngle;
        [NonSerialized] private int firstBrushWidth, firstBrushHeight;
        [NonSerialized] private PaintStrokeParameters firstBrushParameters;
        [NonSerialized] private System.Collections.Generic.List<PaintStamp> firstBrushStamps;

        [NonSerialized] private RenderTexture brushSample, retouchReference, retouchMask;
        [NonSerialized] private float retouchWeight;
        [NonSerialized] private bool referenceSmudge, sampleInCanvasSpace;
        [NonSerialized] private System.Collections.Generic.List<Vector2> pickupCenters;

        internal void AttachPickup(PaintToolSettings slot) => pickupSlot = slot;

        // Carry one 16x16 image across segments. Each array slice preserves the ink at one dab.
        // A preview owns its stroke and never attaches a live slot.
        private sealed class PickupBuffer
        {
            private static readonly Vector4[] data = new Vector4[2 * BrushStrokeCompute.PickupCapacity];
            private RenderTexture ink, next, slices;
            private readonly ComputeShader program;
            private readonly int kernel;
            internal bool Batched => program != null;
            private uint lastIndex;
            internal RenderTexture Ink => ink;

            internal PickupBuffer(ComputeShader candidate)
            {
                if (candidate == null || !candidate.HasKernel("BatchPickup")) return;
                kernel = candidate.FindKernel("BatchPickup");
                if (candidate.IsSupported(kernel)) program = candidate;
            }

            private RenderTexture Rent(int depth = 0)
            {
                bool mips = depth > 0 || !Batched;
                var texture = ProfiledRenderTexture.GetTemporary(new RenderTextureDescriptor(16, 16, RenderTextureFormat.ARGBHalf, 0)
                {
                    dimension = depth > 0 ? TextureDimension.Tex2DArray : TextureDimension.Tex2D,
                    volumeDepth = Mathf.Max(1, depth), enableRandomWrite = Batched, sRGB = false,
                    useMipMap = mips, mipCount = mips ? 5 : 1, autoGenerateMips = false
                });
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                return texture;
            }

            internal void Start(RenderTexture saved)
            {
                lastIndex = uint.MaxValue;
                ink = Rent();
                next = Rent();
                if (saved != null && saved.IsCreated()) Graphics.CopyTexture(saved, 0, 0, ink, 0, 0);
                else Clear(ink);
            }

            // Symmetry copies and direction correction share the original dab's pickup.
            private bool NeedsUpdate(in PaintStamp stamp)
            {
                if (stamp.pickupIndex == lastIndex || stamp.pickup.x <= 0 && stamp.pickup.z >= 1) return false;
                lastIndex = stamp.pickupIndex;
                return true;
            }

            internal void Batch(Material material, System.Collections.Generic.List<PaintStamp> stamps, int start, int count,
                in PaintStrokeParameters brush, Vector2Int canvas)
            {
                var mix = brush.Modulation;
                // Only ink is an input. Unity can defer creation of the two write targets until dispatch.
                if (slices == null || slices.volumeDepth < count)
                {
                    ReleaseSmudgeTexture(ref slices);
                    slices = Rent(Mathf.Max(4, Mathf.NextPowerOfTwo(count)));
                }
                for (int i = 0; i < count; i++)
                {
                    var stamp = stamps[start + i];
                    bool update = NeedsUpdate(stamp);
                    data[2 * i] = new Vector4(stamp.center.x, stamp.center.y, stamp.size * mix.pickupRadius, update ? stamp.pickup.y : -1);
                    data[2 * i + 1].x = update ? stamp.pickup.z : 1;
                }
                program.SetVectorArray("_PickupData", data);
                program.SetVector("_PickupFrame", new Vector4(canvas.x, canvas.y, brush.WrapCanvas ? 1 : 0, count));
                program.SetVector("_MixRow0", material.GetVector("_MixRow0"));
                program.SetVector("_MixRow1", material.GetVector("_MixRow1"));
                program.SetVector("_MixRow2", material.GetVector("_MixRow2"));
                program.SetTexture(kernel, "_PickupSource", brush.Sample);
                program.SetTexture(kernel, "_PreviousInk", ink);
                program.SetTexture(kernel, "_NextInk", next);
                program.SetTexture(kernel, "_PickupSlices", slices);
                program.Dispatch(kernel, 2, 2, 1);
                (ink, next) = (next, ink);
                if (mix.pickupDetail < 1f) slices.GenerateMips();
                material.SetTexture("_PickupBatch", slices);
                material.SetVector("_PickupBlend", new Vector4(0, 4f * (1f - mix.pickupDetail), 0, 0));
            }

            internal void AdvanceSingle(Material material, in PaintStamp stamp, BrushMix mix)
            {
                if (NeedsUpdate(stamp))
                {
                    var previous = RenderTexture.active;
                    try
                    {
                        material.SetVector("_PickupCenter", new Vector4(stamp.center.x, stamp.center.y,
                            stamp.size * mix.pickupRadius, stamp.pickup.y));
                        material.SetFloat("_PickupWash", stamp.pickup.z);
                        Graphics.Blit(ink, next, material, 1);
                        (ink, next) = (next, ink);
                        if (mix.pickupDetail < 1f) ink.GenerateMips();
                    }
                    finally { RenderTexture.active = previous; }
                }
                material.SetTexture("_PickupInk", ink);
                material.SetVector("_PickupBlend", new Vector4(stamp.pickup.x, 4f * (1f - mix.pickupDetail), 0, 0));
            }

            internal void Release()
            {
                ReleaseSmudgeTexture(ref ink);
                ReleaseSmudgeTexture(ref next);
                ReleaseSmudgeTexture(ref slices);
            }
        }

        // A trace of ink must not replace the whole transport or Gaussian stroke.
        // Fade out the round endpoint as the other amounts reach half its strength.
        internal bool BeginMixedRetouch(PaintStrokeParameters brush)
        {
            var mix = brush.Mix;
            if (mix == null || !mix.Samples || !brush.RoundRetouch || UsesRepeatedPattern ||
                UsesMirrorPattern && (mirrorAcrossVerticalAxis || mirrorAcrossHorizontalAxis)) return false;
            referenceSmudge = mix.smudge > mix.blur;
            bool pen = brush.Dynamics.pressure;
            bool variesPaint = mix.paint * brush.PaintAlpha > 0 && (mix.reservoir || pen && mix.pressurePaint.enabled);
            bool variesErase = mix.erase > 0 && pen && mix.pressureErase.enabled;
            bool variesBlur = mix.blur > 0 && pen && mix.pressureBlur.enabled;
            bool variesSmudge = mix.smudge > 0 && pen && mix.pressureSmudge.enabled;
            // Skip the reference when even the largest possible contribution is zero.
            var peak = new Vector4(variesPaint ? 0 : mix.paint * brush.PaintAlpha, variesErase ? 0 : mix.erase,
                variesBlur && referenceSmudge ? 0 : mix.blur, variesSmudge && !referenceSmudge ? 0 : mix.smudge);
            float weight = RetouchFade(peak, referenceSmudge);
            if (weight <= 0) return false;
            // Do not introduce a deformation allocation on sources beyond its native budget.
            if (referenceSmudge && mix.mixing < 1 && ((long)brushSample.width * brushSample.height > SmudgeMaximumCarryPixels ||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat))) return false;
            retouchWeight = weight;
            int w = tipStroke != null ? paintSurface.width : TiledSourceWidth;
            int h = tipStroke != null ? paintSurface.height : TiledSourceHeight;
            if (variesPaint || variesErase || variesBlur || variesSmudge)
            {
                // Only dynamic mixes need a spatial weight. A stroke-wide uniform
                // would recolour earlier pixels every time pressure or load changed.
                retouchMask = SmudgeTemporary(w, h, RenderTextureFormat.R8);
                var first = mix.Amounts(pen, brush.Pressure);
                first.x *= brush.PaintAlpha * (mix.reservoir ? mix.load : 1f);
                Clear(retouchMask, new Color(RetouchFade(first, referenceSmudge), 0, 0, 1));
            }
            retouchReference = SmudgeTemporary(w, h);
            if (sampleInCanvasSpace) tiledSurface.CopyRegion(new RectInt(0, 0, w, h), retouchReference, false);
            else Graphics.CopyTexture(brushSample, 0, 0, retouchReference, 0, 0);
            return true;
        }

        private static float RetouchFade(Vector4 amounts, bool smudge)
        {
            float dominant = smudge ? amounts.w : amounts.z;
            float other = amounts.x + amounts.y + (smudge ? amounts.z : amounts.w);
            if (dominant <= 2f * other) return 0;
            float fade = 1f - 2f * other / dominant;
            return fade * fade;
        }

        // The canvas and the settings panel feed the same drawing commands. Source
        // capture, pointer filtering and publishing the result belong to the caller.
        internal void DrawBrushInput(Vector2 from, Vector2 to, int width, int height, bool start,
            BrushRecipe recipe, BrushMix mix, PaintStrokeParameters brush, RenderTexture sample)
        {
            switch (recipe)
            {
                case BrushRecipe.Smudge:
                    SmudgeSegment(from, to, width, height, brush.Hardness, mix.smudge,
                        mix.RetouchFlow(brush.Dynamics, brush.Pressure, true), brush.SelectionMask);
                    break;
                case BrushRecipe.Blur:
                    BlurSegment(from, to, width, height, brush.Size, brush.Hardness,
                        mix.blur * mix.RetouchFlow(brush.Dynamics, brush.Pressure, false), sample, brush.WrapCanvas, brush.SelectionMask);
                    break;
                default:
                    if (recipe == BrushRecipe.Mix)
                        MixedRetouchSegment(from, to, width, height, start, brush, sample);
                    PaintSegment(from, to, width, height, start, brush);
                    break;
            }
        }

        private void MixedRetouchSegment(Vector2 from, Vector2 to, int width, int height, bool start,
            PaintStrokeParameters brush, RenderTexture sample)
        {
            if (retouchWeight <= 0) return;
            ValidatePaintTexture(retouchReference);
            if (referenceSmudge)
            {
                if (start || smudgeTransport == null && smudgeCarry == null)
                    BeginSmudgeStroke(from, width, height, brush.Size, sample, brush.WrapCanvas, brush.Mix.mixing);
                if (from != to) SmudgeSegment(from, to, width, height, brush.Hardness, brush.Mix.smudge,
                    brush.Mix.RetouchFlow(brush.Dynamics, brush.Pressure, true), brush.SelectionMask);
            }
            else BlurSegment(from, to, width, height, brush.Size, brush.Hardness,
                brush.Mix.blur * brush.Mix.RetouchFlow(brush.Dynamics, brush.Pressure, false),
                sample, brush.WrapCanvas, brush.SelectionMask);
        }

        // Capture once, before any writes. The layer is premultiplied, external canvas samples are straight.
        internal void BeginBrushSample(RenderTexture canvas, bool blur, bool wrap)
        {
            ValidatePaintTexture(canvas);
            int width = canvas != null ? canvas.width : tipStroke != null ? paintSurface.width : TiledSourceWidth;
            int height = canvas != null ? canvas.height : tipStroke != null ? paintSurface.height : TiledSourceHeight;
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                sampleInCanvasSpace = canvas != null;
                brushSample = ProfiledRenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGBHalf, 0)
                    { sRGB = false, useMipMap = blur, autoGenerateMips = false });
                brushSample.filterMode = blur ? FilterMode.Trilinear : FilterMode.Bilinear;
                brushSample.wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (canvas != null)
                {
                    var conversion = WhimTexMaterials.AlphaConversion;
                    conversion.SetFloat("_Mode", 0);
                    conversion.SetFloat("_DecodeSource", 0);
                    Graphics.Blit(canvas, brushSample, conversion);
                }
                else if (tipStroke != null) Graphics.Blit(paintSurface, brushSample);
                else tiledSurface.CopyRegion(new RectInt(0, 0, width, height), brushSample, false);
                if (blur) brushSample.GenerateMips();
            }
            finally { RenderTexture.active = previous; GL.sRGBWrite = srgb; }
        }

        // Track the pickup point independently for each symmetry copy. Keep it in unwrapped
        // canvas space so dragging across the seam never pulls from the opposite direction.
        private Vector2 BrushDrag(int index, Vector2 point, PaintStrokeParameters brush, float retention, float size, int width, int height)
        {
            pickupCenters ??= new System.Collections.Generic.List<Vector2>();
            if (index == pickupCenters.Count) pickupCenters.Add(point);
            var delta = point - pickupCenters[index];
            if (brush.WrapCanvas) delta -= new Vector2(Mathf.Round(delta.x), Mathf.Round(delta.y));
            float distance = Vector2.Scale(delta, new Vector2(width, height)).magnitude;
            float reach = size * .5f * retention / Mathf.Max(.0001f, 1f - retention);
            if (distance > reach) delta *= reach / distance;
            pickupCenters[index] = point - delta;
            return delta;
        }

        // Interactive variation belongs to the stroke. Presets, previews and scripted strokes keep their seed.
        internal void RandomizeBrushStamps() => brushRandomState = unchecked((uint)Environment.TickCount);

        // Known paths (API/preview/Shift lines) do not borrow pointer history or need a provisional dab.
        internal void SetKnownBrushDirection(Vector2 deltaPixels)
        {
            SetInitialBrushDelta(deltaPixels);
            initialDirectionKnown = initialBrushDeltaPixels.sqrMagnitude > .000001f;
        }

        internal void SetInitialBrushDelta(Vector2 deltaPixels)
        {
            initialBrushDeltaPixels = float.IsFinite(deltaPixels.x) && float.IsFinite(deltaPixels.y)
                ? deltaPixels : Vector2.zero;
            brushDirection = BrushDynamics.MovementAngle(initialBrushDeltaPixels.x, initialBrushDeltaPixels.y, 0f);
        }

        internal void SetBrushPressure(float pressure)
        {
            previousBrushPressure = Mathf.Clamp01(pressure);
            hasBrushPressure = true;
        }

        private void BuildBrushSegment(Vector2 from, Vector2 to, int width, int height, bool includeStart,
            PaintStrokeParameters parameters, float distance, int budget)
        {
            BrushDynamics dynamics = parameters.Dynamics;
            float fromPressure = hasBrushPressure && !includeStart ? previousBrushPressure : parameters.Pressure;
            float spacing = parameters.SpacingAtPressure(fromPressure);
            bool pressureSpacing = dynamics?.pressure == true && dynamics.pressureSize?.enabled == true && fromPressure != parameters.Pressure;
            double first;
            int count;
            if (pressureSpacing)
            {
                first = brushSpacingState.BeginSegment(spacing, includeStart);
                // Count without allocating per-stamp storage. The second pass emits only the render budget.
                double next = first;
                count = 0;
                while (next <= distance + .000001d && count < int.MaxValue)
                {
                    count++;
                    next += PressureSpacingAt(next, distance, fromPressure, parameters);
                }
                brushSpacingState.EndSegment(distance, next);
            }
            else count = brushSpacingState.Sample(distance, spacing, includeStart, out first);
            int stride = Mathf.Max(1, Mathf.CeilToInt(count / (float)Mathf.Max(1, budget)));
            previousBrushPressure = parameters.Pressure;
            hasBrushPressure = true;
            bool dynamic = dynamics?.DynamicTip == true;
            if (brushStampIndex == 0 && initialBrushDeltaPixels.sqrMagnitude <= .000001f && distance > .001f)
                SetKnownBrushDirection(Vector2.Scale(to - from, new Vector2(width, height)));
            if (dynamic && !dynamicStrokeStarted)
            {
                dynamicStroke = dynamics.Sequence.Begin(dynamics.seed);
                dynamicStrokeStartDistance = dynamics.Sequence.TotalDistance;
                dynamicStrokeStarted = true;
            }
            if (!brushTintPrepared)
            {
                dynamics?.PrepareTint();
                brushTintPrepared = true;
            }
            bool variation = parameters.VaryStamps;
            float baseRotation = 0f;
            if (dynamics?.HasTip == true && dynamics.rotationMode == BrushRotationMode.StrokeDirection)
            {
                brushDirection = BrushDynamics.MovementAngle((to.x - from.x) * width, (to.y - from.y) * height, brushDirection);
                baseRotation = brushDirection;
            }
            if (dynamics?.HasTip == true) baseRotation += dynamics.angleOffset * Mathf.Deg2Rad;
            float scatterExponent = dynamics != null && dynamics.scatter > 0f ? dynamics.GetScatterExponent() : .5f;
            if (brushRandomState == 0) brushRandomState = unchecked((uint)(dynamics?.seed ?? 1));
            uint firstStamp = brushStampIndex;
            // Advance even for clipped or budget-skipped stamps, not for symmetry copies.
            brushStampIndex = unchecked(brushStampIndex + (uint)count);
            double offset = first, previousOffset = first;
            for (long i = 0; i < count; i += pressureSpacing ? 1 : stride)
            {
                double atOffset = pressureSpacing ? offset : first + i * (double)spacing;
                double priorOffset = pressureSpacing ? previousOffset : first + (i - 1) * (double)spacing;
                if (pressureSpacing)
                {
                    previousOffset = atOffset;
                    offset += PressureSpacingAt(atOffset, distance, fromPressure, parameters);
                    if (i % stride != 0) continue;
                }
                uint stampIndex = unchecked(firstStamp + (uint)i);
                float t = distance <= 0f ? 0f : (float)(atOffset / distance);
                float pressure = Mathf.Lerp(fromPressure, parameters.Pressure, Mathf.Clamp01(t));
                Vector2 point = Vector2.LerpUnclamped(from, to, t);
                Vector2 deltaPixels = initialBrushDeltaPixels.sqrMagnitude > .000001f
                    ? initialBrushDeltaPixels.normalized * parameters.SpacingAtPressure(pressure) : Vector2.zero;
                if (dynamic && (i > 0 || dynamicHasPreviousStamp))
                {
                    // Use the previous logical stamp, even when the render budget skips it.
                    Vector2 previous = i > 0
                        ? Vector2.LerpUnclamped(from, to, distance <= 0f ? 0f :
                            (float)(priorOffset / distance))
                        : dynamicPreviousStampPoint;
                    deltaPixels = Vector2.Scale(point - previous, new Vector2(width, height));
                }
                float size = parameters.Size * (dynamics?.SizePressure(pressure) ?? 1f);
                float rotation = baseRotation;
                int flip = 0;
                Color tint = parameters.Color;
                float opacityPressure = dynamics?.OpacityPressure(pressure) ?? 1f;
                tint.a *= (dynamics?.flow ?? 1f) * (dynamics?.FlowPressure(pressure) ?? 1f);
                if (variation)
                {
                    if (dynamics.scatter > 0f)
                    {
                        float angle = dynamics.SampleRandom(ref brushRandomState, stampIndex, 0) * Mathf.PI * 2f;
                        float radius = BrushDynamics.ScatterRadius(dynamics.SampleRandom(ref brushRandomState, stampIndex, 1), scatterExponent) * dynamics.scatter * size;
                        point += new Vector2(Mathf.Cos(angle) * radius / width, Mathf.Sin(angle) * radius / height);
                    }
                    if (dynamics.sizeJitter > 0f)
                        size *= 1f + dynamics.sizeJitter * (2f * dynamics.SampleRandom(ref brushRandomState, stampIndex, 2) - 1f);
                    if (dynamics.HasTip && dynamics.angleJitter > 0f)
                        rotation += dynamics.angleJitter * Mathf.Deg2Rad * (2f * dynamics.SampleRandom(ref brushRandomState, stampIndex, 3) - 1f);
                    if (dynamics.HasTint)
                        tint *= dynamics.SampleTint(ref brushRandomState, stampIndex);
                    if (dynamics.HasTip)
                    {
                        if (dynamics.SampleFlip(ref brushRandomState, stampIndex, 5, dynamics.flipX)) flip |= 1;
                        if (dynamics.SampleFlip(ref brushRandomState, stampIndex, 6, dynamics.flipY)) flip |= 2;
                    }
                }
                Vector4 amounts = default;
                Vector3 pickup = default;
                if (parameters.Modulation is BrushMix mix)
                {
                    bool pen = dynamics?.pressure == true;
                    if (parameters.Mix != null)
                    {
                        amounts = mix.Amounts(pen, pressure);
                        amounts.x *= parameters.PaintAlpha;
                        tint.a *= opacityPressure;
                    }
                    else if (pen) tint.a *= (parameters.Erase ? mix.pressureErase : mix.pressurePaint).Evaluate(pressure);
                    // Share distance integration across both pigment effects and all symmetry copies.
                    double position = brushDistance + Math.Min(distance, Math.Max(0d, atOffset));
                    float travel = (float)(position - lastLoadDistance) / Mathf.Max(.5f, parameters.Size);
                    lastLoadDistance = position;
                    if (mix.PicksUp)
                    {
                        float contact = stampIndex == 0 ? spacing / Mathf.Max(.5f, parameters.Size) : travel;
                        float amount = mix.pickupAmount * (pen ? mix.pressurePickup.Evaluate(pressure) : 1f);
                        float retain = mix.pickupRetention * (pen ? mix.pressureRetention.Evaluate(pressure) : 1f);
                        pickup = new Vector3(amount, amount > 0 ? 1f - Mathf.Pow(retain, contact) : -1f,
                            mix.reservoir ? Mathf.Exp(-mix.refill * travel) : 1f);
                    }
                    if (mix.reservoir && mix.paint > 0)
                    {
                        if (stampIndex == 0) paintLoad = mix.load;
                        float use = parameters.Mix != null ? amounts.x * tint.a : tint.a * opacityPressure;
                        paintLoad = mix.AdvanceLoad(paintLoad, travel, Mathf.Clamp01(use));
                        if (parameters.Mix != null) amounts.x *= paintLoad;
                        else tint.a *= paintLoad;
                    }
                }
                float extent = rotation != 0f ? Mathf.Abs(Mathf.Cos(rotation)) + Mathf.Abs(Mathf.Sin(rotation)) : 1f;
                // Keep a provisional dab whose corrected rotation can reach the canvas edge.
                if (stampIndex == 0 && includeStart && distance == 0f && !initialDirectionKnown && dynamics?.NeedsDirection == true)
                    extent = Mathf.Sqrt(2f);
                if (size <= .0001f || tint.a <= 0f || opacityPressure <= 0f) continue;
                float padding = dynamics?.HasTip != true && dynamics?.UsesSdfGradient != true ? 1f : 0f;
                if (tiledSurface == null && !parameters.WrapCanvas && (point.x + (size * extent * .5f + padding) / width <= 0f || point.x - (size * extent * .5f + padding) / width >= 1f ||
                    point.y + (size * extent * .5f + padding) / height <= 0f || point.y - (size * extent * .5f + padding) / height >= 1f)) continue;
                if (parameters.WrapCanvas) point = TiledCanvasUtility.Wrap(point);
                BuildPatternStamps(point, width, height);
                if (!variation) segmentStamps.AddRange(patternStamps);
                else for (int j = 0; j < patternStamps.Count; j++)
                {
                    PaintStamp stamp = patternStamps[j];
                    stamp.size = size;
                    stamp.rotation = rotation;
                    stamp.flip = flip;
                    if (parameters.Mix?.smudge > 0)
                        stamp.drag = BrushDrag(j, stamp.center, parameters, amounts.w, size, width, height);
                    stamp.amounts = amounts;
                    stamp.pickup = pickup;
                    stamp.pickupIndex = stampIndex;
                    stamp.color = tint;
                    stamp.opacityPressure = opacityPressure;
                    if (dynamic)
                    {
                        double at = brushDistance + Math.Min(distance, Math.Max(0d, atOffset));
                        stamp.dynamicContext = new BrushStampContext(dynamicStroke.seed, dynamicStroke.strokeIndex, stampIndex,
                            at, dynamicStrokeStartDistance + at, deltaPixels);
                    }
                    segmentStamps.Add(stamp);
                }
            }
            if (dynamic && count > 0)
            {
                // Keep the unscattered, unwrapped position across input events and clipping.
                double lastOffset = pressureSpacing ? previousOffset : first + (count - 1) * (double)spacing;
                float lastT = distance <= 0f ? 0f : (float)(lastOffset / distance);
                dynamicPreviousStampPoint = Vector2.LerpUnclamped(from, to, lastT);
                dynamicHasPreviousStamp = true;
            }
            brushDistance += distance;
            if (dynamic) dynamics.Sequence.Advance(distance);
        }

        private static float PressureSpacingAt(double offset, float distance, float fromPressure, PaintStrokeParameters parameters)
        {
            float t = distance <= 0f ? 0f : Mathf.Clamp01((float)(offset / distance));
            return parameters.SpacingAtPressure(Mathf.Lerp(fromPressure, parameters.Pressure, t));
        }

        private void RememberFirstBrush(Vector2 position, int width, int height, PaintStrokeParameters parameters)
        {
            firstBrushStamps ??= new System.Collections.Generic.List<PaintStamp>();
            firstBrushStamps.Clear();
            firstBrushStamps.AddRange(segmentStamps);
            firstBrushPosition = position;
            firstBrushWidth = width; firstBrushHeight = height;
            firstBrushSpacing = parameters.SpacingAtPressure(parameters.Pressure);
            firstBrushAngle = brushDirection;
            firstBrushParameters = parameters.WithDynamics(parameters.Dynamics.SnapshotForStroke());
            firstBrushPending = true;
        }

        private void ClearFirstBrush()
        {
            firstBrushPending = false;
            firstBrushStamps?.Clear();
            firstBrushParameters = default;
        }

        private void RefineFirstBrush(Vector2 point)
        {
            if (!firstBrushPending || tiledSurface == null) return;
            Vector2 delta = Vector2.Scale(point - firstBrushPosition, new Vector2(firstBrushWidth, firstBrushHeight));
            // Below the minimum logical spacing (half a pixel), so no continuation dab is lost to jitter.
            if (delta.sqrMagnitude < .0625f) return;
            float actual = Mathf.Atan2(delta.y, delta.x);
            float refined = initialBrushDeltaPixels.sqrMagnitude > .000001f
                ? BrushDynamics.RefineStartAngle(firstBrushAngle, actual)
                : actual;
            Vector2 phantomDelta = new Vector2(Mathf.Cos(refined), Mathf.Sin(refined)) * firstBrushSpacing;
            bool rotate = firstBrushParameters.Dynamics.rotationMode == BrushRotationMode.StrokeDirection;
            for (int i = 0; i < firstBrushStamps.Count; i++)
            {
                PaintStamp stamp = firstBrushStamps[i];
                if (rotate) stamp.rotation += refined - firstBrushAngle;
                var context = stamp.dynamicContext;
                stamp.dynamicContext = new BrushStampContext(context.seed, context.strokeIndex, context.stampIndex,
                    context.distance, context.totalDistance, phantomDelta);
                firstBrushStamps[i] = stamp;
            }
            tiledSurface.Cancel();
            EnsureTiledStroke(firstBrushParameters, firstBrushWidth, firstBrushHeight);
            DrawBrushStamps(firstBrushStamps, firstBrushWidth, firstBrushHeight, firstBrushParameters);
            ClearFirstBrush();
        }

        // Discard pending ink or restore the pinned source of a region edit.
        internal void CancelStroke()
        {
            try
            {
                ValidateWorkingPaintResources();
                if (regionBefore != null) tiledSurface.Restore(regionBefore);
                if (tiledSurface != null && !tiledDenseEdit)
                { tiledSurface.Cancel(); paintSurfaceDirty = false; unchecked { paintSurfaceRevision++; } }
                RestorePixelEditBefore();
                if (tiledDenseEdit) { tiledDenseEdit = false; ReleasePaintSurface(); }
            }
            catch (TiledPaintResourceLostException) { RecoverPaintGpuResources(); }
            finally { ReleaseStrokeResources(); }
        }

        internal static void DrawBrushRegion(Texture source, RenderTexture target, Material material, int pass, Rect destination, Rect uv)
        {
            material.SetTexture("_MainTex", source);
            RenderTexture.active = target;
            GL.PushMatrix();
            try
            {
                GL.LoadOrtho();
                if (!material.SetPass(pass)) throw new InvalidOperationException("Cannot render brush region.");
                GL.Begin(GL.QUADS);
                GL.TexCoord2(uv.xMin, uv.yMin); GL.Vertex3(destination.xMin, destination.yMin, 0);
                GL.TexCoord2(uv.xMin, uv.yMax); GL.Vertex3(destination.xMin, destination.yMax, 0);
                GL.TexCoord2(uv.xMax, uv.yMax); GL.Vertex3(destination.xMax, destination.yMax, 0);
                GL.TexCoord2(uv.xMax, uv.yMin); GL.Vertex3(destination.xMax, destination.yMin, 0);
                GL.End();
            }
            finally { GL.PopMatrix(); }
        }
    }
}
