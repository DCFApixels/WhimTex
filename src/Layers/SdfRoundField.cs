using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using Edges = DCFApixels.WhimTex.SDFLayerBehaviour.SourceEdges;

namespace DCFApixels.WhimTex
{
    // The Round AA contour consists of threshold crossings of adjacent texel centers.
    // Evaluate its horizontal and vertical crossings separately, then take their nearest distance.
    internal static class SdfRoundField
    {
        private const float NoDistanceSquared = 1e20f;

        internal static void Compute(NativeArray<Color32> source, NativeArray<float> output,
            int width, int height, byte threshold, int channel, Vector2 offset, Edges edges)
            => ComputeRegion(source.Reinterpret<byte>(4), output, width, height, threshold, channel, offset, edges, default, default, null);

        internal sealed class Workspace : IDisposable
        {
            internal NativeArray<float> seeds, boundaries;
            internal NativeArray<int> vertices;
            internal NativeArray<byte> coverage;

            internal void Prepare(int pixels, int line, Allocator allocator)
            {
                int entries = checked(line * JobsUtility.ThreadIndexCount);
                Reserve(ref seeds, pixels, allocator);
                Reserve(ref boundaries, entries, allocator);
                Reserve(ref vertices, entries, allocator);
                Reserve(ref coverage, line, allocator);
            }

            static void Reserve<T>(ref NativeArray<T> data, int count, Allocator allocator) where T : struct
            {
                if (data.IsCreated && data.Length >= count) return;
                if (data.IsCreated) data.Dispose();
                data = new NativeArray<T>(count, allocator, NativeArrayOptions.UninitializedMemory);
            }

            public void Dispose()
            {
                if (seeds.IsCreated) seeds.Dispose();
                if (vertices.IsCreated) vertices.Dispose();
                if (boundaries.IsCreated) boundaries.Dispose();
                if (coverage.IsCreated) coverage.Dispose();
            }
        }

        internal static void ComputeRegion(NativeArray<byte> source, NativeArray<float> output,
            int width, int height, byte threshold, int channel, Vector2 offset, Edges edges,
            Vector2Int origin, RectInt window, Workspace workspace)
        {
            using var timing = DistanceFieldTiming.Measure("field.prepare");
            bool folded = edges == Edges.Repeat || edges == Edges.Mirror;
            // Translation samples the finished signed field. For fractional translations
            // compute the additional neighbor at each far edge for bilinear interpolation.
            int left = folded ? 0 : Mathf.FloorToInt(-offset.x);
            int bottom = folded ? 0 : Mathf.FloorToInt(-offset.y);
            int queryWidth = width + (!folded && -offset.x != left ? 1 : 0);
            int queryHeight = height + (!folded && -offset.y != bottom ? 1 : 0);
            bool resample = folded ? offset.x != 0 || offset.y != 0 : queryWidth != width || queryHeight != height;
            if (window.width > 0)
            {
                // The support includes all candidate crossings. Only solve queries
                // for the output window and upload exactly those pixels.
                left = window.x - origin.x; bottom = window.y - origin.y;
                queryWidth = window.width; queryHeight = window.height;
            }
            using var translated = resample ? new NativeArray<float>(queryWidth * queryHeight, Allocator.TempJob, NativeArrayOptions.UninitializedMemory) : default;
            var field = resample ? translated : output;
            // A cached paint mask already has one byte per pixel.
            int stride = channel < 0 ? 1 : 4;
            int start = channel >= 4 || channel < 0 ? 0 : channel == 0 ? 3 : channel - 1;
            int lineCapacity = math.max(width, height) + 2;
            using var temporary = workspace == null ? new Workspace() : null;
            var buffers = workspace ?? temporary;
            buffers.Prepare(math.max(queryWidth * height, queryHeight * width), lineCapacity,
                workspace == null ? Allocator.TempJob : Allocator.Persistent);
            {
                // Crossing positions and envelope cuts must round at the same coordinates
                // as the native full-field transform, even for a small window near 8K.
                var crossings = new Crossings
                {
                    source = source, positions = buffers.boundaries, seeds = buffers.seeds, origin = origin.x, lineCapacity = lineCapacity,
                    coverage = buffers.coverage, collectCoverage = true,
                    start = start, luminance = channel == 4, threshold = threshold, edges = edges,
                    length = width, sourceStride = stride, sourceLineStride = width * stride, queryStart = left, queryLength = queryWidth
                };
                crossings.Schedule(height, 1).Complete();
                // The first source scan also classifies uniform masks. Transparent
                // borders still produce real crossings around a fully covered image.
                int classes = edges == Edges.Transparent ? 1 : 0;
                for (int row = 0; row < height && classes != 3; row++) classes |= buffers.coverage[row];
                if (classes != 3)
                {
                    new FillDistanceJob { output = output, value = classes == 1 ? 1e10f : -1e10f }.Schedule(output.Length, 128).Complete();
                    return;
                }
                var transform = new Transform
                {
                    seeds = buffers.seeds, field = field, vertices = buffers.vertices, boundaries = buffers.boundaries, origin = origin.y,
                    source = source, width = width, height = height, stride = stride, start = start, luminance = channel == 4, threshold = threshold, edges = edges,
                    lineCapacity = lineCapacity, seedStride = queryWidth, length = height, queryStart = bottom, queryLength = queryHeight,
                    fieldLineStride = 1, fieldStride = queryWidth, fieldRowOrigin = bottom
                };
                transform.Schedule(queryWidth, 1).Complete();
                crossings.origin = origin.y; crossings.length = height; crossings.sourceStride = width * stride; crossings.sourceLineStride = stride;
                crossings.collectCoverage = false;
                crossings.queryStart = bottom; crossings.queryLength = queryHeight;
                crossings.Schedule(width, 1).Complete();
                transform.origin = origin.x; transform.seedStride = queryHeight; transform.length = width; transform.queryStart = left; transform.queryLength = queryWidth;
                transform.fieldLineStride = queryWidth; transform.fieldStride = 1; transform.signResult = true;
                transform.Schedule(queryHeight, 1).Complete();
            }
            if (resample)
            {
                using var sample = DistanceFieldTiming.Measure("source.sample");
                new SdfSampleSourceJob { source = field, output = output, width = width, height = height,
                    extendedWidth = queryWidth, extendedHeight = queryHeight, left = left, bottom = bottom, offset = offset, edges = (int)edges
                }.Schedule(output.Length, 128).Complete();
            }
        }

        static float Sample(ReadOnlySpan<byte> pixels, int i, bool luminance) =>
            luminance ? DistanceFieldSource.Value(new Color32(pixels[i], pixels[i + 1], pixels[i + 2], 0), 4) : pixels[i];

        [BurstCompile]
        private struct Crossings : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> source;
            [NativeDisableParallelForRestriction] public NativeArray<float> positions, seeds;
            [WriteOnly] public NativeArray<byte> coverage;
            [NativeSetThreadIndex] private int threadIndex;
            public int origin, length, sourceStride, sourceLineStride, queryStart, queryLength, lineCapacity;
            public int start;
            public bool luminance;
            public byte threshold;
            public Edges edges;
            public bool collectCoverage;

            public void Execute(int line)
            {
                var samples = source.AsReadOnlySpan();
                var crossings = positions.AsSpan().Slice(threadIndex * lineCapacity, lineCapacity);
                var row = seeds.AsSpan().Slice(line * queryLength, queryLength);
                int firstIndex = start + line * sourceLineStride, count = 0;
                float first = Sample(samples, firstIndex, luminance);
                float a = first;
                if (edges == Edges.Transparent && first > threshold)
                    crossings[count++] = origin - 1f + threshold / first;
                int initialCrossings = count;
                for (int i = 1; i < length; i++)
                {
                    float b = Sample(samples, firstIndex + i * sourceStride, luminance);
                    if ((a > threshold) != (b > threshold))
                        crossings[count++] = origin + i - 1 + (threshold - a) / (b - a);
                    a = b;
                }
                if (collectCoverage) coverage[line] = (byte)(count != initialCrossings ? 3 : first > threshold ? 2 : 1);
                float next = edges == Edges.Transparent ? 0 : edges == Edges.Repeat ? first : a;
                if ((a > threshold) != (next > threshold))
                    crossings[count++] = origin + length - 1 + (threshold - a) / (next - a);

                if (count == 0)
                {
                    for (int i = 0; i < row.Length; i++) row[i] = NoDistanceSquared;
                    return;
                }
                float previous = edges == Edges.Repeat ? crossings[count - 1] - length : crossings[0];
                float nextPeriod = edges == Edges.Repeat ? crossings[0] + length : crossings[count - 1];
                int cursor = 0;
                float crossing = crossings[0];
                for (int i = 0; i < queryLength; i++)
                {
                    int q = origin + queryStart + i;
                    while (cursor < count && crossing < q)
                    {
                        previous = crossing;
                        crossing = ++cursor < count ? crossings[cursor] : nextPeriod;
                    }
                    float d = math.min(math.abs(q - previous), math.abs(q - crossing));
                    row[i] = d * d;
                }
            }
        }

        // Lower envelope of squared-distance parabolas along the other axis.
        [BurstCompile]
        private struct Transform : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float> seeds;
            [ReadOnly] public NativeArray<byte> source;
            [NativeDisableParallelForRestriction] public NativeArray<float> field, boundaries;
            [NativeDisableParallelForRestriction] public NativeArray<int> vertices;
            [NativeSetThreadIndex] private int threadIndex;
            public int origin, lineCapacity, seedStride, length, queryStart, queryLength, fieldStride, fieldLineStride, fieldRowOrigin;
            public int width, height, start, stride;
            public bool luminance;
            public byte threshold;
            public Edges edges;
            public bool signResult;

            float Evaluate(int q, ReadOnlySpan<int> centers, ReadOnlySpan<float> cuts, ReadOnlySpan<float> column, ref int cursor)
            {
                while (cursor + 1 < centers.Length && cuts[cursor + 1] < q + origin) cursor++;
                int center = centers[cursor];
                float d = q - center;
                return d * d + column[center * seedStride];
            }

            public void Execute(int line)
            {
                var centers = vertices.AsSpan().Slice(threadIndex * lineCapacity, lineCapacity);
                var cuts = boundaries.AsSpan().Slice(threadIndex * lineCapacity, lineCapacity);
                var column = seeds.AsReadOnlySpan().Slice(line);
                var result = field.AsSpan();
                var samples = source.AsReadOnlySpan();
                int count = 0;
                for (int center = 0; center < length; center++)
                {
                    float cost = column[center * seedStride];
                    if (cost == NoDistanceSquared) continue;
                    float intersection = 0;
                    while (count > 0)
                    {
                        int p = centers[count - 1];
                        // Difference of squares avoids loss of precision at the far end of an 8K row.
                        intersection = .5f * (center + p + 2 * origin) + .5f * ((cost - column[p * seedStride]) / (center - p));
                        if (intersection > cuts[count - 1]) break;
                        count--;
                    }
                    centers[count] = center;
                    cuts[count] = count == 0 ? float.NegativeInfinity : intersection;
                    count++;
                }
                centers = centers.Slice(0, count);
                int cursor = 0, previousPeriod = 0, nextPeriod = 0;
                for (int i = 0; i < queryLength; i++)
                {
                    int q = queryStart + i;
                    float distance = NoDistanceSquared;
                    if (count > 0)
                    {
                        distance = Evaluate(q, centers, cuts, column, ref cursor);
                        if (edges == Edges.Repeat)
                        {
                            // Neighboring periods use this same envelope with a shifted query.
                            // Even their nearest possible center must be able to beat the local result.
                            float left = q + 1, right = length - q;
                            if (left * left < distance) distance = math.min(distance, Evaluate(q + length, centers, cuts, column, ref previousPeriod));
                            if (right * right < distance) distance = math.min(distance, Evaluate(q - length, centers, cuts, column, ref nextPeriod));
                        }
                        // Clamping repeats the boundary row/column along the exterior half-line.
                        if (edges == Edges.Clamp && (q < 0 || q >= length))
                            distance = math.min(distance, column[(q < 0 ? 0 : length - 1) * seedStride]);
                    }
                    int index = line * fieldLineStride + i * fieldStride;
                    if (signResult)
                    {
                        float absolute = math.sqrt(math.min(distance, result[index]));
                        int y = fieldRowOrigin + line;
                        bool transparent = edges == Edges.Transparent && (q < 0 || q >= width || y < 0 || y >= height);
                        int pixel = math.clamp(y, 0, height - 1) * width + math.clamp(q, 0, width - 1);
                        bool inside = !transparent && Sample(samples, start + pixel * stride, luminance) > threshold;
                        result[index] = inside ? -absolute : absolute;
                    }
                    else result[index] = distance;
                }
            }
        }
    }
}
