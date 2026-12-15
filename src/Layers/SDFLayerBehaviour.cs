using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public enum SharpDistanceMode { Unrestricted, GuardedSharp }

    [Serializable]
    public sealed partial class SDFLayerBehaviour : DistanceFieldLayerBehaviour
    {
        public enum OutputEncoding { LinearData, Gradient, MultiChannelData }
        public DistanceMetric metric = DistanceMetric.EuclideanAntialiased;
        public SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted;
        public float miterLimit = 4f;
        public float contourMergeDistance = 0f;
        public SourceChannel sourceChannel = SourceChannel.Alpha;
        [Range(0, 255)] public byte threshold = 128;
        public DistancePosition distancePosition = DistancePosition.Signed;
        public bool inverted;
        public float maxDistanceNormalization;
        public Vector2 sourceOffset;
        public SourceEdges sourceEdges = SourceEdges.Transparent;
        public float contourOffset;
        public float insideDistance;
        public float outsideDistance;
        public AnimationCurve profile = AnimationCurve.Linear(0, 0, 1, 1);
        public OutputEncoding encoding = OutputEncoding.Gradient;
        public WhimTexGradient gradient = new WhimTexGradient();

        [NonSerialized] private WhimTexGradientTexture gradientLut;
        [NonSerialized] private WhimTexCurveTexture profileLut;
        internal override bool RequiresColorInput => sourceChannel != SourceChannel.Alpha;
        internal override string TimingName => "render.sdf";

        internal override DistanceFieldSpec Describe(float unit)
        {
            if (encoding == OutputEncoding.MultiChannelData && metric != DistanceMetric.MTSDF)
                throw new InvalidOperationException("Multi Channel Data output requires the MTSDF distance algorithm.");
            return new DistanceFieldSpec(metric, (int)sourceChannel, threshold, sourceOffset * unit,
                sourceEdges, sharpMode, miterLimit, contourMergeDistance * unit, metric == DistanceMetric.MTSDF);
        }

        internal override void ConfigurePresentation(Material shader, int width, int height, float unit)
        {
            shader.SetInt("_MultiChannel", metric == DistanceMetric.MTSDF ? 1 : 0);
            shader.SetInt("_DataOutput", encoding == OutputEncoding.MultiChannelData ? 1 : 0);
            bool applyGradient = encoding == OutputEncoding.Gradient;
            shader.SetInt("_UseGradient", applyGradient ? 1 : 0);
            if (applyGradient)
            {
                gradient ??= new WhimTexGradient();
                gradientLut ??= new WhimTexGradientTexture();
                shader.SetTexture("_GradientLut", gradientLut.GetTexture(gradient, ColorSpace.Gamma));
                shader.SetInt("_GradientWrapMode", (int)gradient.WrapMode);
            }
            float range = maxDistanceNormalization > 0 ? Mathf.Max(.0001f, maxDistanceNormalization * unit) :
                metric == DistanceMetric.Diamond ? width + height :
                metric == DistanceMetric.Square ? Mathf.Max(width, height) : Mathf.Sqrt((float)width * width + (float)height * height);
            shader.SetFloat("_MaxDistance", range);
            shader.SetFloat("_InsideDistance", insideDistance > 0 ? insideDistance * unit : range);
            shader.SetFloat("_OutsideDistance", outsideDistance > 0 ? outsideDistance * unit : range);
            shader.SetFloat("_ContourOffset", contourOffset * unit);
            profileLut ??= new WhimTexCurveTexture();
            shader.SetTexture("_ProfileLut", profileLut.GetNormalizedTexture(profile));
            shader.SetInt("_Position", (int)distancePosition);
            shader.SetInt("_Inverted", inverted ? 1 : 0);
        }

        internal override void ReleaseTransientResources()
        {
            gradientLut?.Dispose(); gradientLut = null;
            profileLut?.Dispose(); profileLut = null;
            base.ReleaseTransientResources();
        }

        public override string ToString() => "SDF";

        public enum SourceChannel
        {
            Alpha,
            Red,
            Green,
            Blue,
            Luminance
        }

        public enum SourceEdges { Transparent, Clamp, Repeat, Mirror }

        internal static void ComputeSourceDistance(NativeArray<Color32> source, NativeArray<float> output,
            int width, int height, byte threshold, int channel, DistanceMetric metric, Vector2 offset, SourceEdges edges)
            => ComputeSourceField(source, output, width, height, threshold, channel, metric, offset, edges, 4f, default);

        internal static void ComputeSourceField(NativeArray<Color32> source, NativeArray<float> output,
            int width, int height, byte threshold, int channel, DistanceMetric metric, Vector2 offset, SourceEdges edges,
            float miterLimit, NativeArray<float4> multiChannel, float contourMergeDistance = 0f)
            => ComputeCachedSourceField(source, output, width, height, threshold, channel, metric, offset, edges,
                miterLimit, multiChannel, contourMergeDistance, null);

        internal static void ComputeCachedSourceField(NativeArray<Color32> source, NativeArray<float> output,
            int width, int height, byte threshold, int channel, DistanceMetric metric, Vector2 offset, SourceEdges edges,
            float miterLimit, NativeArray<float4> multiChannel, float contourMergeDistance, ReconstructedDistanceCache cache,
            SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted)
        {
            DistanceFieldUtility.Validate(source.Length, output.Length, width, height, channel, metric, miterLimit, contourMergeDistance);
            ComputeCachedSourceFieldCore(source, output, width, height, threshold, channel, metric, offset, edges,
                miterLimit, multiChannel, contourMergeDistance, cache, sharpMode);
        }

        internal static void ValidateSourceFieldSize(int width, int height, DistanceMetric metric, Vector2 offset, SourceEdges edges)
        {
            if (!float.IsFinite(offset.x) || !float.IsFinite(offset.y))
                throw new InvalidOperationException("SDF source offset must be finite.");
            if (width < 1 || height < 1 || (long)width * height > 67108864 ||
                ((edges == SourceEdges.Transparent || edges == SourceEdges.Clamp) &&
                 (Mathf.Abs(offset.x) > 67108860f || Mathf.Abs(offset.y) > 67108860f)))
                throw new InvalidOperationException("SDF source offset/edge expansion exceeds 64 million pixels. Reduce the source offset or canvas resolution.");
            if (metric == DistanceMetric.EuclideanAntialiased) return;
            var rect = ExpandedFieldRect(width, height, offset, edges);
            if ((long)rect.width * rect.height > 67108864)
                throw new InvalidOperationException("SDF source offset/edge expansion exceeds 64 million pixels. Reduce the source offset or canvas resolution.");
            if ((metric == DistanceMetric.Rbf || metric == DistanceMetric.RbfDual) &&
                (2L * rect.width - 1) * (2L * rect.height - 1) > 16777216)
                throw new InvalidOperationException("Experimental RBF reconstruction exceeds 16 million refinement samples. Reduce source resolution.");
        }

        private static RectInt ExpandedFieldRect(int width, int height, Vector2 offset, SourceEdges edges)
        {
            if (edges == SourceEdges.Mirror) return new RectInt(-1, -1, width + 2, height + 2);
            int left = edges == SourceEdges.Repeat ? -width : Mathf.Min(-1, Mathf.FloorToInt(-offset.x) - 1);
            int bottom = edges == SourceEdges.Repeat ? -height : Mathf.Min(-1, Mathf.FloorToInt(-offset.y) - 1);
            int right = edges == SourceEdges.Repeat ? width * 2 : Mathf.Max(width, Mathf.CeilToInt(width - 1 - offset.x) + 1);
            int top = edges == SourceEdges.Repeat ? height * 2 : Mathf.Max(height, Mathf.CeilToInt(height - 1 - offset.y) + 1);
            return new RectInt(left, bottom, right - left + 1, top - bottom + 1);
        }

        internal static void ComputeCachedSourceFieldCore(NativeArray<Color32> source, NativeArray<float> output,
            int width, int height, byte threshold, int channel, DistanceMetric metric, Vector2 offset, SourceEdges edges,
            float miterLimit, NativeArray<float4> multiChannel, float contourMergeDistance, ReconstructedDistanceCache cache, SharpDistanceMode sharpMode)
        {
            using var timing = DistanceFieldTiming.Measure("field.total");
            ValidateSourceFieldSize(width, height, metric, offset, edges);
            DistanceFieldUtility.ValidatePhysical(source.Length, output.Length, width, height, channel, metric, miterLimit, contourMergeDistance);
            DistanceFieldUtility.ValidateSharpMode(sharpMode);
            if (edges == SourceEdges.Repeat || edges == SourceEdges.Mirror)
            {
                int period = edges == SourceEdges.Mirror ? 2 : 1;
                offset.x = Mathf.Repeat(offset.x, width * period);
                offset.y = Mathf.Repeat(offset.y, height * period);
            }
            var rect = ExpandedFieldRect(width, height, offset, edges);
            int left = rect.x, bottom = rect.y, w = rect.width, h = rect.height;
            if (metric == DistanceMetric.EuclideanAntialiased &&
                (cache == null || (long)w * h * 8 > ReconstructedDistanceCache.BudgetBytes))
            {
                cache?.Dispose();
                SdfRoundField.Compute(source, output, width, height, threshold, channel, offset, edges);
                return;
            }
            using var extended = new NativeArray<Color32>(w * h, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var distances = new NativeArray<float>(w * h, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using (DistanceFieldTiming.Measure("source.extend"))
            new SdfExtendSourceJob { source = source, output = extended, width = width, height = height,
                extendedWidth = w, left = left, bottom = bottom, edges = (int)edges }.Schedule(extended.Length, 128).Complete();
            if (multiChannel.IsCreated)
            {
                using var channels = new NativeArray<float4>(w * h, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                if (cache != null)
                    cache.ComputeField(extended, distances, channels, w, h, threshold, channel, metric, miterLimit, contourMergeDistance, sharpMode);
                else DistanceFieldUtility.ComputeMtsdfDistancePhysical(extended, channels, w, h, threshold, channel, contourMergeDistance, sharpMode);
                using (DistanceFieldTiming.Measure("source.sample"))
                new SdfSampleMultiSourceJob { source = channels, output = multiChannel, scalar = output,
                    width = width, height = height, extendedWidth = w, extendedHeight = h,
                    left = left, bottom = bottom, offset = offset, edges = (int)edges
                }.Schedule(output.Length, 128).Complete();
                return;
            }
            if (cache != null)
                cache.ComputeField(extended, distances, default, w, h, threshold, channel, metric, miterLimit, contourMergeDistance, sharpMode);
            else DistanceFieldUtility.ComputeArtisticDistancePhysical(extended, distances, w, h, threshold, channel, metric, miterLimit, contourMergeDistance, sharpMode);
            using (DistanceFieldTiming.Measure("source.sample"))
            new SdfSampleSourceJob { source = distances, output = output, width = width, height = height,
                extendedWidth = w, extendedHeight = h, left = left, bottom = bottom,
                offset = offset, edges = (int)edges }.Schedule(output.Length, 128).Complete();
        }

        public enum DistancePosition
        {
            Outside,
            Inside,
            Center,
            Signed
        }
    }

    [BurstCompile]
    internal struct SdfExtendSourceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> source;
        [WriteOnly] public NativeArray<Color32> output;
        public int width, height, extendedWidth, left, bottom, edges;
        public void Execute(int i)
        {
            int x = i % extendedWidth + left, y = i / extendedWidth + bottom;
            if (edges == 0 && (x < 0 || y < 0 || x >= width || y >= height)) { output[i] = default; return; }
            if (edges == 2) { x = ((x % width) + width) % width; y = ((y % height) + height) % height; }
            else { x = math.clamp(x, 0, width - 1); y = math.clamp(y, 0, height - 1); }
            output[i] = source[y * width + x];
        }
    }

    [BurstCompile]
    internal struct SdfSampleSourceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> source;
        [WriteOnly] public NativeArray<float> output;
        public int width, height, extendedWidth, extendedHeight, left, bottom, edges;
        public Vector2 offset;
        internal static float Fold(float x, int size)
        {
            float p = x + .5f;
            p -= math.floor(p / (2 * size)) * (2 * size);
            return math.clamp(math.min(p, 2 * size - p) - .5f, 0, size - 1);
        }
        public void Execute(int i)
        {
            float x = i % width - offset.x, y = i / width - offset.y;
            if (edges == 2) { x -= math.floor(x / width) * width; y -= math.floor(y / height) * height; }
            if (edges == 3) { x = Fold(x, width); y = Fold(y, height); }
            x -= left; y -= bottom;
            int x0 = math.clamp((int)math.floor(x), 0, extendedWidth - 1), y0 = math.clamp((int)math.floor(y), 0, extendedHeight - 1);
            int x1 = math.min(x0 + 1, extendedWidth - 1), y1 = math.min(y0 + 1, extendedHeight - 1);
            if (edges == 2 && extendedWidth == width)
            {
                // A tiny negative coordinate can wrap to exactly width/height in float.
                if (x >= width) x0 = 0;
                if (y >= height) y0 = 0;
                x1 = x0 + 1 == width ? 0 : x0 + 1;
                y1 = y0 + 1 == height ? 0 : y0 + 1;
            }
            output[i] = math.lerp(math.lerp(source[y0 * extendedWidth + x0], source[y0 * extendedWidth + x1], math.frac(x)),
                math.lerp(source[y1 * extendedWidth + x0], source[y1 * extendedWidth + x1], math.frac(x)), math.frac(y));
        }
    }

    [BurstCompile]
    internal struct SdfSampleMultiSourceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float4> source;
        [WriteOnly] public NativeArray<float4> output;
        [WriteOnly] public NativeArray<float> scalar;
        public int width, height, extendedWidth, extendedHeight, left, bottom, edges;
        public Vector2 offset;
        public void Execute(int i)
        {
            float x = i % width - offset.x, y = i / width - offset.y;
            if (edges == 2) { x -= math.floor(x / width) * width; y -= math.floor(y / height) * height; }
            if (edges == 3) { x = SdfSampleSourceJob.Fold(x, width); y = SdfSampleSourceJob.Fold(y, height); }
            x -= left; y -= bottom;
            int x0 = math.clamp((int)math.floor(x), 0, extendedWidth - 1), y0 = math.clamp((int)math.floor(y), 0, extendedHeight - 1);
            int x1 = math.min(x0 + 1, extendedWidth - 1), y1 = math.min(y0 + 1, extendedHeight - 1);
            float4 value = math.lerp(math.lerp(source[y0 * extendedWidth + x0], source[y0 * extendedWidth + x1], math.frac(x)),
                math.lerp(source[y1 * extendedWidth + x0], source[y1 * extendedWidth + x1], math.frac(x)), math.frac(y));
            output[i] = value;
            scalar[i] = ArtisticDistanceField.Median(value.xyz);
        }
    }

    [BurstCompile]
    internal struct SdfTwoColorOutputJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> signedDistances;
        [WriteOnly] public NativeArray<Color> output;
        public float4 left;
        public float4 right;
        public float maxDistance;
        public int distancePosition;
        public bool inverted;

        public void Execute(int index)
        {
            float distance = signedDistances[index];
            switch (distancePosition)
            {
                case (int)SDFLayerBehaviour.DistancePosition.Outside:
                    distance = math.max(distance, 0f);
                    break;
                case (int)SDFLayerBehaviour.DistancePosition.Inside:
                    distance = math.max(-distance, 0f);
                    break;
                case (int)SDFLayerBehaviour.DistancePosition.Center:
                    distance = math.abs(distance);
                    break;
            }

            float normalized = distancePosition == (int)SDFLayerBehaviour.DistancePosition.Signed
                ? (distance + maxDistance) / (2f * maxDistance)
                : distance / maxDistance;
            normalized = math.saturate(normalized);
            if (inverted)
                normalized = 1f - normalized;

            float4 color = math.lerp(left, right, normalized);
            output[index] = HdrUtility.Decode(new Color(color.x, color.y, color.z, color.w));
        }

        private static byte ToByte(float value)
        {
            return (byte)math.round(value * 255f);
        }
    }

    internal static class DistanceFieldUtility
    {
        public static void ComputeSignedDistance(
            NativeArray<Color32> input, NativeArray<float> output, int width, int height,
            byte threshold, int sourceChannel, DistanceMetric metric)
            => ComputeArtisticDistance(input, output, width, height, threshold, sourceChannel, metric, 4f);

        public static void ComputeArtisticDistance(
            NativeArray<Color32> input, NativeArray<float> output, int width, int height,
            byte threshold, int sourceChannel, DistanceMetric metric, float miterLimit, float contourMergeDistance = 0f,
            SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted)
        {
            Validate(input.Length, output.Length, width, height, sourceChannel, metric, miterLimit, contourMergeDistance);
            ComputeArtisticDistancePhysical(input, output, width, height, threshold, sourceChannel, metric, miterLimit, contourMergeDistance, sharpMode);
        }

        internal static void ComputeArtisticDistancePhysical(
            NativeArray<Color32> input, NativeArray<float> output, int width, int height,
            byte threshold, int sourceChannel, DistanceMetric metric, float miterLimit, float contourMergeDistance,
            SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted)
        {
            ValidatePhysical(input.Length, output.Length, width, height, sourceChannel, metric, miterLimit, contourMergeDistance);
            ValidateSharpMode(sharpMode);
            if (metric == DistanceMetric.Rbf || metric == DistanceMetric.RbfDual)
            {
                RbfDistanceField.Compute(input, output, width, height, threshold, sourceChannel, miterLimit, sharpMode,
                    dualContouring: metric == DistanceMetric.RbfDual);
                return;
            }
            if (metric == DistanceMetric.AAEDT)
            {
                AaedtDistanceField.Compute(input, output, width, height, threshold, sourceChannel);
                return;
            }
            if (metric != DistanceMetric.EuclideanAntialiased && width > 1 && height > 1)
            {
                if (metric == DistanceMetric.Contour)
                {
                    ArtisticDistanceField.ComputeContour(input, output, width, height, threshold, sourceChannel);
                    return;
                }
                ArtisticDistanceField.Compute(input, output, width, height, threshold, sourceChannel, metric, miterLimit,
                    metric == DistanceMetric.Sharp || metric == DistanceMetric.MTSDF ? contourMergeDistance : 0f, sharpMode);
                return;
            }
            using var background = new NativeArray<float>(input.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            ComputeAntialiasedSignedDistance(input, output, background, width, height, threshold, sourceChannel);
        }

        public static void ComputeMtsdfDistance(
            NativeArray<Color32> input, NativeArray<float4> output, int width, int height, byte threshold, int sourceChannel,
            float contourMergeDistance = 0f, SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted)
        {
            Validate(input.Length, output.Length, width, height, sourceChannel, DistanceMetric.MTSDF, 4f, contourMergeDistance);
            ComputeMtsdfDistancePhysical(input, output, width, height, threshold, sourceChannel, contourMergeDistance, sharpMode);
        }

        internal static void ComputeMtsdfDistancePhysical(
            NativeArray<Color32> input, NativeArray<float4> output, int width, int height, byte threshold, int sourceChannel,
            float contourMergeDistance, SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted)
        {
            ValidatePhysical(input.Length, output.Length, width, height, sourceChannel, DistanceMetric.MTSDF, 4f, contourMergeDistance);
            ValidateSharpMode(sharpMode);
            if (width > 1 && height > 1)
            {
                ArtisticDistanceField.ComputeMultiChannel(input, output, width, height, threshold, sourceChannel, contourMergeDistance, sharpMode);
                return;
            }
            using var scalar = new NativeArray<float>(input.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            ComputeSignedDistance(input, scalar, width, height, threshold, sourceChannel, DistanceMetric.EuclideanAntialiased);
            for (int i = 0; i < output.Length; i++) output[i] = new float4(scalar[i]);
        }

        internal static void ValidateSharpMode(SharpDistanceMode mode)
        {
            if (mode != SharpDistanceMode.Unrestricted && mode != SharpDistanceMode.GuardedSharp)
                throw new ArgumentOutOfRangeException(nameof(mode));
        }

        internal static void Validate(int inputLength, int outputLength, int width, int height,
            int channel, DistanceMetric metric, float miterLimit, float contourMergeDistance)
        {
            if (width <= 0 || height <= 0 || (long)width * height != inputLength || outputLength != inputLength)
                throw new ArgumentException("Distance field dimensions do not match the pixel buffers.");
            if (channel < 0 || channel > 4) throw new ArgumentOutOfRangeException(nameof(channel));
            if (!Enum.IsDefined(typeof(DistanceMetric), metric)) throw new ArgumentOutOfRangeException(nameof(metric));
            if (!float.IsFinite(miterLimit) || miterLimit < 1f || miterLimit > 64f) throw new ArgumentOutOfRangeException(nameof(miterLimit));
            if (!float.IsFinite(contourMergeDistance) || contourMergeDistance < 0f || contourMergeDistance > 2f)
                throw new ArgumentOutOfRangeException(nameof(contourMergeDistance));
        }

        internal static void ValidatePhysical(int inputLength, int outputLength, int width, int height,
            int channel, DistanceMetric metric, float miterLimit, float contourMergeDistance)
        {
            Validate(inputLength, outputLength, width, height, channel, metric, miterLimit, 0f);
            if (!float.IsFinite(contourMergeDistance) || contourMergeDistance < 0f || contourMergeDistance > 2f * WhimTexDocument.MaximumPixelScale)
                throw new ArgumentOutOfRangeException(nameof(contourMergeDistance));
        }

        private static void ComputeAntialiasedSignedDistance(
            NativeArray<Color32> input, NativeArray<float> output, NativeArray<float> other,
            int width, int height, byte threshold, int sourceChannel)
        {
            int threadCount = JobsUtility.ThreadIndexCount;
            int maximumLineLength = math.max(width, height);
            using var temporary = new NativeArray<float>(input.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var coverageFlags = new NativeArray<byte>(threadCount * 2, Allocator.TempJob, NativeArrayOptions.ClearMemory);
            ContourCrossingsJob crossings = new ContourCrossingsJob
            {
                input = input, output = temporary, threshold = threshold, sourceChannel = sourceChannel,
                lineLength = width, lineStride = 1, lineStartStride = width,
                coverageFlags = coverageFlags, collectCoverage = true,
                largeValue = ((float)width * width + (float)height * height) * 4f + 1f
            };
            // The seed scan already visits every source texel. Detect uniform masks
            // there instead of scheduling another full-image coverage pass.
            JobHandle horizontalSeeds = crossings.Schedule(height, 1);
            horizontalSeeds.Complete();
            bool hasObject = false, hasBackground = false;
            for (int i = 0; i < threadCount; i++)
            {
                hasObject |= coverageFlags[i * 2] != 0;
                hasBackground |= coverageFlags[i * 2 + 1] != 0;
            }
            if (!hasObject || !hasBackground)
            {
                new FillDistanceJob { output = output, value = hasObject ? -1e10f : 1e10f }.Schedule(output.Length, 128).Complete();
                return;
            }
            using var vertices = new NativeArray<int>(maximumLineLength * threadCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var boundaries = new NativeArray<float>((maximumLineLength + 1) * threadCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            ExactDistanceTransformPassJob transform = new ExactDistanceTransformPassJob
            {
                input = temporary, output = output, vertices = vertices, boundaries = boundaries,
                scratchLineLength = maximumLineLength,
                lineLength = height, lineStride = width, lineStartStride = 1
            };
            JobHandle horizontalField = transform.Schedule(width, 1, horizontalSeeds);
            crossings.lineLength = height; crossings.lineStride = width; crossings.lineStartStride = 1;
            crossings.collectCoverage = false;
            JobHandle verticalSeeds = crossings.Schedule(width, 1, horizontalField);
            transform.output = other; transform.lineLength = width; transform.lineStride = 1; transform.lineStartStride = width;
            JobHandle verticalField = transform.Schedule(height, 1, verticalSeeds);
            new FinalizeContourDistanceJob
            {
                input = input, output = output, other = other, threshold = threshold, sourceChannel = sourceChannel
            }.Schedule(output.Length, 128, verticalField).Complete();
        }
    }

    [BurstCompile]
    internal struct DistanceCoverageJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> input;
        [NativeDisableParallelForRestriction] public NativeArray<byte> coverageFlags;
        public byte threshold;
        public int sourceChannel;
        [NativeSetThreadIndex] private int threadIndex;
        public void Execute(int index)
        {
            bool isObject = DistanceFieldSource.IsObject(input[index], sourceChannel, threshold);
            coverageFlags[threadIndex * 2 + (isObject ? 0 : 1)] = 1;
        }
    }

    [BurstCompile]
    internal struct ContourCrossingsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> input;
        [NativeDisableParallelForRestriction] public NativeArray<float> output;
        public int lineLength, lineStride, lineStartStride;
        [NativeDisableParallelForRestriction] public NativeArray<byte> coverageFlags;
        public bool collectCoverage;
        [NativeSetThreadIndex] private int threadIndex;
        public int sourceChannel;
        public byte threshold;
        public float largeValue;

        public void Execute(int lineIndex)
        {
            var samples = input.AsReadOnlySpan();
            var result = output.AsSpan();
            int start = lineIndex * lineStartStride;
            for (int direction = 0; direction < 2; direction++)
            {
                int step = direction == 0 ? 1 : -1;
                int first = direction == 0 ? 0 : lineLength - 1;
                float nearest = -1e10f;
                float previousValue = 0;
                bool hasObject = false, hasBackground = false;
                for (int q = first; q >= 0 && q < lineLength; q += step)
                {
                    int index = start + q * lineStride;
                    int previous = q - step;
                    float b = DistanceFieldSource.Value(samples[index], sourceChannel);
                    if (collectCoverage && direction == 0)
                    { hasObject |= b > threshold; hasBackground |= b <= threshold; }
                    if (previous >= 0 && previous < lineLength)
                    {
                        float a = previousValue;
                        if ((a > threshold) != (b > threshold))
                            nearest = previous + step * (threshold - a) / (b - a);
                    }
                    previousValue = b;
                    float delta = q - nearest;
                    float squared = math.min(largeValue, delta * delta);
                    result[index] = direction == 0 ? squared : math.min(result[index], squared);
                }
                if (collectCoverage && direction == 0)
                {
                    if (hasObject) coverageFlags[threadIndex * 2] = 1;
                    if (hasBackground) coverageFlags[threadIndex * 2 + 1] = 1;
                }
            }
        }
    }

    [BurstCompile]
    internal struct FinalizeContourDistanceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> input;
        [ReadOnly] public NativeArray<float> other;
        public NativeArray<float> output;
        public int sourceChannel;
        public byte threshold;

        public void Execute(int index)
        {
            float distance = math.sqrt(math.min(output[index], other[index]));
            output[index] = DistanceFieldSource.IsObject(input[index], sourceChannel, threshold) ? -distance : distance;
        }
    }

    [BurstCompile]
    internal struct FillDistanceJob : IJobParallelFor
    {
        [WriteOnly] public NativeArray<float> output;
        public float value;

        public void Execute(int index)
        {
            output[index] = value;
        }
    }

    [BurstCompile]
    internal struct ExactDistanceTransformPassJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> input;
        [NativeDisableParallelForRestriction] public NativeArray<float> output;
        [NativeDisableParallelForRestriction] public NativeArray<int> vertices;
        [NativeDisableParallelForRestriction] public NativeArray<float> boundaries;
        public int lineLength;
        public int lineStride;
        public int lineStartStride;
        public int scratchLineLength;
        [NativeSetThreadIndex] private int threadIndex;

        public void Execute(int lineIndex)
        {
            int lineStart = lineIndex * lineStartStride;
            var samples = input.AsReadOnlySpan().Slice(lineStart);
            var result = output.AsSpan().Slice(lineStart);
            var centers = vertices.AsSpan().Slice(threadIndex * scratchLineLength, lineLength);
            var cuts = boundaries.AsSpan().Slice(threadIndex * (scratchLineLength + 1), lineLength + 1);
            int envelopeSize = 0;
            centers[0] = 0;
            cuts[0] = -1e20f;
            cuts[1] = 1e20f;

            for (int q = 1; q < lineLength; q++)
            {
                float intersection;
                float qValue = samples[q * lineStride];
                while (true)
                {
                    int p = centers[envelopeSize];
                    float pValue = samples[p * lineStride];
                    intersection = ((qValue + q * q) - (pValue + p * p)) / (2f * (q - p));
                    if (intersection > cuts[envelopeSize])
                        break;
                    envelopeSize--;
                }

                envelopeSize++;
                centers[envelopeSize] = q;
                cuts[envelopeSize] = intersection;
                cuts[envelopeSize + 1] = 1e20f;
            }

            envelopeSize = 0;
            for (int q = 0; q < lineLength; q++)
            {
                while (cuts[envelopeSize + 1] < q)
                    envelopeSize++;
                int p = centers[envelopeSize];
                float delta = q - p;
                result[q * lineStride] =
                    delta * delta + samples[p * lineStride];
            }
        }
    }



    [BurstCompile]
    internal static class DistanceFieldSource
    {
        public static bool IsObject(Color32 color, int sourceChannel, byte threshold)
        {
            return Value(color, sourceChannel) > threshold;
        }

        public static float Value(Color32 color, int sourceChannel)
        {
            float value;
            switch (sourceChannel)
            {
                case 1:
                    value = color.r;
                    break;
                case 2:
                    value = color.g;
                    break;
                case 3:
                    value = color.b;
                    break;
                case 4:
                    value = 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
                    break;
                default:
                    value = color.a;
                    break;
            }
            return value;
        }
    }
}
