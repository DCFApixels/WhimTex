using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // One current source and unnormalized distance field per owner.
    // Presentation settings never enter the preparation key. Old revisions are
    // replaced, not accumulated. All retained native allocations share a budget.
    internal sealed class ReconstructedDistanceCache : IDisposable
    {
        internal const long BudgetBytes = 64L * 1024 * 1024;
        static readonly LinkedList<ReconstructedDistanceCache> retained = new LinkedList<ReconstructedDistanceCache>();
        static long totalBytes;
        readonly LinkedListNode<ReconstructedDistanceCache> entry;
        public ReconstructedDistanceCache() => entry = new LinkedListNode<ReconstructedDistanceCache>(this);
        NativeArray<Color32> input;
        NativeArray<float> distances;
        NativeArray<float4> channels;
        SharpJoinMap joins;
        int width, height, channel;
        byte threshold;
        DistanceMetric metric;
        SharpDistanceMode sharpMode;
        float miter;
        float merge;
        internal int DistanceCount { get; private set; }
        internal long RetainedBytes { get; private set; }

        internal static bool Supports(DistanceMetric algorithm) =>
            algorithm >= DistanceMetric.EuclideanAntialiased && algorithm <= DistanceMetric.MTSDF;

        internal SharpJoinMap ComputeField(NativeArray<Color32> source, NativeArray<float> output, NativeArray<float4> multiChannel,
            int w, int h, byte boundary, int sourceChannel, DistanceMetric algorithm, float miterLimit,
            float contourMergeDistance, SharpDistanceMode mode)
        {
            DistanceFieldUtility.ValidatePhysical(source.Length, output.Length, w, h, sourceChannel, algorithm, miterLimit, contourMergeDistance);
            DistanceFieldUtility.ValidateSharpMode(mode);
            if (!Supports(algorithm)) throw new ArgumentOutOfRangeException(nameof(algorithm));
            bool multi = algorithm == DistanceMetric.MTSDF;
            if (multiChannel.IsCreated && (!multi || multiChannel.Length != source.Length))
                throw new ArgumentException("Multi-channel output must match the MTSDF source.");
            if (algorithm != DistanceMetric.Sharp && !multi) mode = SharpDistanceMode.Unrestricted;
            if (algorithm != DistanceMetric.Sharp || mode == SharpDistanceMode.Unrestricted) miterLimit = 4;
            if (algorithm != DistanceMetric.Sharp && !multi) contourMergeDistance = 0;
            bool sharp = algorithm == DistanceMetric.Sharp;
            long bytes = (long)source.Length * (multi ? 20 : 8);
            if (bytes > BudgetBytes)
            {
                WhimTexProfiler.Event("sdf.cache", "cache", "bypass:budget", bytes);
                Dispose();
                var temporary = sharp ? new SharpJoinMap(w, h) : null;
                if (multiChannel.IsCreated)
                {
                    DistanceFieldUtility.ComputeMtsdfDistancePhysical(source, multiChannel, w, h, boundary, sourceChannel, contourMergeDistance, mode);
                    ArtisticDistanceField.CopyMedian(multiChannel, output);
                }
                else DistanceFieldUtility.ComputeArtisticDistancePhysical(source, output, w, h, boundary, sourceChannel, algorithm, miterLimit, contourMergeDistance, mode, temporary);
                DistanceCount++;
                return temporary;
            }
            bool same = entry.List != null && input.IsCreated && width == w && height == h && channel == sourceChannel &&
                threshold == boundary && metric == algorithm && sharpMode == mode && miter == miterLimit && merge == contourMergeDistance;
            string miss = same ? "miss:source_pixels" : "miss:not_ready_or_settings";
            using (DistanceFieldTiming.Measure("reconstruction.match"))
                same = same && input.Reinterpret<byte>(4).AsReadOnlySpan().SequenceEqual(source.Reinterpret<byte>(4).AsReadOnlySpan());
            WhimTexProfiler.Event("sdf.cache", "cache", same ? "hit" : miss, RetainedBytes);
            if (!same)
            {
                Dispose();
                MakeRoom(bytes);
                try
                {
                    using var timing = DistanceFieldTiming.Measure("field.prepare");
                    input = new NativeArray<Color32>(source, Allocator.Persistent);
                    if (multi)
                    {
                        channels = new NativeArray<float4>(source.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                        DistanceFieldUtility.ComputeMtsdfDistancePhysical(input, channels, w, h, boundary, sourceChannel, contourMergeDistance, mode);
                    }
                    else
                    {
                        distances = new NativeArray<float>(source.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                        if (sharp) joins = new SharpJoinMap(w, h);
                        DistanceFieldUtility.ComputeArtisticDistancePhysical(input, distances, w, h, boundary, sourceChannel, algorithm, miterLimit, contourMergeDistance, mode, joins);
                        if (joins != null)
                        {
                            bytes += joins.Bytes;
                            if (bytes > BudgetBytes)
                            {
                                var temporary = joins;
                                NativeArray<float>.Copy(distances, output);
                                Dispose(); DistanceCount++;
                                return temporary;
                            }
                            MakeRoom(bytes);
                        }
                    }
                    width = w; height = h; channel = sourceChannel; threshold = boundary; metric = algorithm;
                    sharpMode = mode; miter = miterLimit; merge = contourMergeDistance;
                    DistanceCount++;
                    RetainedBytes = bytes; totalBytes += bytes;
                }
                catch { Dispose(); throw; }
            }
            else retained.Remove(entry);
            retained.AddLast(entry);
            WhimTexProfiler.NativeCacheBytes(this, RetainedBytes);
            using (DistanceFieldTiming.Measure("reconstruction.copy"))
            {
                if (multi)
                {
                    if (multiChannel.IsCreated) NativeArray<float4>.Copy(channels, multiChannel);
                    ArtisticDistanceField.CopyMedian(channels, output);
                }
                else NativeArray<float>.Copy(distances, output);
            }
            return joins;
        }

        static ReconstructedDistanceCache()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseAll;
            UnityEditor.EditorApplication.quitting += ReleaseAll;
        }

        static void ReleaseAll()
        {
            while (retained.Count > 0) retained.First.Value.Dispose();
        }

        static void MakeRoom(long needed)
        {
            while (retained.Count > 0 && totalBytes + needed > BudgetBytes) retained.First.Value.Dispose();
        }

        public void Dispose()
        {
            WhimTexProfiler.NativeCacheBytes(this, 0);
            if (entry.List != null) { retained.Remove(entry); totalBytes -= RetainedBytes; }
            if (input.IsCreated) input.Dispose(); input = default;
            if (distances.IsCreated) distances.Dispose(); distances = default;
            if (channels.IsCreated) channels.Dispose(); channels = default;
            joins = null; RetainedBytes = 0;
        }
    }
}
