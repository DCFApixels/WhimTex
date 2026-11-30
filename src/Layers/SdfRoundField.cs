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
            using var translated = resample ? new NativeArray<float>(queryWidth * queryHeight, Allocator.TempJob, NativeArrayOptions.UninitializedMemory) : default;
            var field = resample ? translated : output;
            int lineCapacity = math.max(width, height) + 2;
            int threads = JobsUtility.ThreadIndexCount;
            using (var seeds = new NativeArray<float>(math.max(queryWidth * height, queryHeight * width), Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            using (var boundaries = new NativeArray<float>(lineCapacity * threads, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            using (var vertices = new NativeArray<int>(lineCapacity * threads, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            using (var coverage = new NativeArray<byte>(math.max(width, height), Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            {
                var crossings = new Crossings
                {
                    source = source, positions = boundaries, seeds = seeds, lineCapacity = lineCapacity,
                    coverage = coverage, collectCoverage = true,
                    channel = channel, threshold = threshold, edges = edges,
                    length = width, sourceStride = 1, sourceLineStride = width, queryStart = left, queryLength = queryWidth
                };
                crossings.Schedule(height, 1).Complete();
                // The first source scan also classifies uniform masks. Transparent
                // borders still produce real crossings around a fully covered image.
                int classes = edges == Edges.Transparent ? 1 : 0;
                for (int row = 0; row < height && classes != 3; row++) classes |= coverage[row];
                if (classes != 3)
                {
                    new FillDistanceJob { output = output, value = classes == 1 ? 1e10f : -1e10f }.Schedule(output.Length, 128).Complete();
                    return;
                }
                var transform = new Transform
                {
                    seeds = seeds, field = field, vertices = vertices, boundaries = boundaries,
                    source = source, width = width, height = height, channel = channel, threshold = threshold, edges = edges,
                    lineCapacity = lineCapacity, seedStride = queryWidth, length = height, queryStart = bottom, queryLength = queryHeight,
                    fieldLineStride = 1, fieldStride = queryWidth, fieldRowOrigin = bottom
                };
                transform.Schedule(queryWidth, 1).Complete();
                crossings.length = height; crossings.sourceStride = width; crossings.sourceLineStride = 1;
                crossings.collectCoverage = false;
                crossings.queryStart = bottom; crossings.queryLength = queryHeight;
                crossings.Schedule(width, 1).Complete();
                transform.seedStride = queryHeight; transform.length = width; transform.queryStart = left; transform.queryLength = queryWidth;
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

        [BurstCompile]
        private struct Crossings : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Color32> source;
            [NativeDisableParallelForRestriction] public NativeArray<float> positions, seeds;
            [WriteOnly] public NativeArray<byte> coverage;
            [NativeSetThreadIndex] private int threadIndex;
            public int length, sourceStride, sourceLineStride, queryStart, queryLength, lineCapacity;
            public int channel;
            public byte threshold;
            public Edges edges;
            public bool collectCoverage;

            public void Execute(int line)
            {
                int start = line * sourceLineStride, data = threadIndex * lineCapacity, count = 0;
                float first = DistanceFieldSource.Value(source[start], channel);
                float a = first;
                if (edges == Edges.Transparent && first > threshold)
                    positions[data + count++] = -1f + threshold / first;
                int initialCrossings = count;
                for (int i = 1; i < length; i++)
                {
                    float b = DistanceFieldSource.Value(source[start + i * sourceStride], channel);
                    if ((a > threshold) != (b > threshold))
                        positions[data + count++] = i - 1 + (threshold - a) / (b - a);
                    a = b;
                }
                if (collectCoverage) coverage[line] = (byte)(count != initialCrossings ? 3 : first > threshold ? 2 : 1);
                float next = edges == Edges.Transparent ? 0 : edges == Edges.Repeat ? first : a;
                if ((a > threshold) != (next > threshold))
                    positions[data + count++] = length - 1 + (threshold - a) / (next - a);

                int dest = line * queryLength;
                if (count == 0)
                {
                    for (int i = 0; i < queryLength; i++) seeds[dest + i] = NoDistanceSquared;
                    return;
                }
                float previous = edges == Edges.Repeat ? positions[data + count - 1] - length : positions[data];
                float nextPeriod = edges == Edges.Repeat ? positions[data] + length : positions[data + count - 1];
                int cursor = 0;
                float crossing = positions[data];
                for (int i = 0; i < queryLength; i++)
                {
                    int q = queryStart + i;
                    while (cursor < count && crossing < q)
                    {
                        previous = crossing;
                        crossing = ++cursor < count ? positions[data + cursor] : nextPeriod;
                    }
                    float d = math.min(math.abs(q - previous), math.abs(q - crossing));
                    seeds[dest + i] = d * d;
                }
            }
        }

        // Lower envelope of squared-distance parabolas along the other axis.
        [BurstCompile]
        private struct Transform : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float> seeds;
            [ReadOnly] public NativeArray<Color32> source;
            [NativeDisableParallelForRestriction] public NativeArray<float> field, boundaries;
            [NativeDisableParallelForRestriction] public NativeArray<int> vertices;
            [NativeSetThreadIndex] private int threadIndex;
            public int lineCapacity, seedStride, length, queryStart, queryLength, fieldStride, fieldLineStride, fieldRowOrigin;
            public int width, height, channel;
            public byte threshold;
            public Edges edges;
            public bool signResult;

            float Evaluate(int q, int data, int count, int line, ref int cursor)
            {
                while (cursor + 1 < count && boundaries[data + cursor + 1] < q) cursor++;
                int center = vertices[data + cursor];
                float d = q - center;
                return d * d + seeds[center * seedStride + line];
            }

            public void Execute(int line)
            {
                int data = threadIndex * lineCapacity, count = 0;
                for (int center = 0; center < length; center++)
                {
                    float cost = seeds[center * seedStride + line];
                    if (cost == NoDistanceSquared) continue;
                    float intersection = 0;
                    while (count > 0)
                    {
                        int p = vertices[data + count - 1];
                        // Difference of squares avoids loss of precision at the far end of an 8K row.
                        intersection = .5f * (center + p) + .5f * ((cost - seeds[p * seedStride + line]) / (center - p));
                        if (intersection > boundaries[data + count - 1]) break;
                        count--;
                    }
                    vertices[data + count] = center;
                    boundaries[data + count] = count == 0 ? float.NegativeInfinity : intersection;
                    count++;
                }
                int cursor = 0, previousPeriod = 0, nextPeriod = 0;
                for (int i = 0; i < queryLength; i++)
                {
                    int q = queryStart + i;
                    float distance = NoDistanceSquared;
                    if (count > 0)
                    {
                        distance = Evaluate(q, data, count, line, ref cursor);
                        if (edges == Edges.Repeat)
                        {
                            // Neighboring periods use this same envelope with a shifted query.
                            // Even their nearest possible center must be able to beat the local result.
                            float left = q + 1, right = length - q;
                            if (left * left < distance) distance = math.min(distance, Evaluate(q + length, data, count, line, ref previousPeriod));
                            if (right * right < distance) distance = math.min(distance, Evaluate(q - length, data, count, line, ref nextPeriod));
                        }
                        // Clamping repeats the boundary row/column along the exterior half-line.
                        if (edges == Edges.Clamp && (q < 0 || q >= length))
                            distance = math.min(distance, seeds[(q < 0 ? 0 : length - 1) * seedStride + line]);
                    }
                    int index = line * fieldLineStride + i * fieldStride;
                    if (signResult)
                    {
                        float absolute = math.sqrt(math.min(distance, field[index]));
                        int y = fieldRowOrigin + line;
                        bool transparent = edges == Edges.Transparent && (q < 0 || q >= width || y < 0 || y >= height);
                        bool inside = !transparent && DistanceFieldSource.IsObject(source[math.clamp(y, 0, height - 1) * width + math.clamp(q, 0, width - 1)], channel, threshold);
                        field[index] = inside ? -absolute : absolute;
                    }
                    else field[index] = distance;
                }
            }
        }
    }
}
