using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using DCFApixels.WhimTex.ThirdParty.Clipper2Lib;

namespace DCFApixels.WhimTex
{
    internal static partial class ArtisticDistanceField
    {
        const float CleanupTolerance = .05f;
        const int CleanupBatchVertices = 65536;

        // The last point repeats the first for a loop. Both callers use the
        // same split, strict error comparison and first-wins rule for ties.
        static void SelectVertices(ReadOnlySpan<float2> points, Span<byte> keep, Span<int2> pending, float tolerance)
        {
            int last = points.Length - 1, opposite = points.Length / 2;
            keep[0] = keep[opposite] = keep[last] = 1;
            int count = 0;
            pending[count++] = new int2(0, opposite);
            pending[count++] = new int2(opposite, last);
            while (count > 0)
            {
                int2 range = pending[--count];
                float2 a = points[range.x], delta = points[range.y] - a;
                float length = EdgeDot(delta, delta), best = tolerance * tolerance;
                int selected = -1;
                for (int i = range.x + 1; i < range.y; i++)
                {
                    float2 p = points[i] - a;
                    float t = length > 1e-12f ? math.saturate(EdgeDot(p, delta) / length) : 0;
                    float2 residual = p - t * delta;
                    float error = EdgeDot(residual, residual);
                    if (error > best) { best = error; selected = i; }
                }
                if (selected < 0) continue;
                keep[selected] = 1;
                pending[count++] = new int2(range.x, selected);
                pending[count++] = new int2(selected, range.y);
            }
        }

        static List<float2> CollectVertices(List<float2> original, List<float2> points, ReadOnlySpan<byte> keep, bool closed)
        {
            var result = new List<float2>(points.Count);
            for (int i = 0; i < points.Count; i++) if (keep[i] != 0) result.Add(points[i]);
            if (closed)
            {
                float originalArea = SignedArea(original), simplifiedArea = SignedArea(result);
                if (result.Count < 3 || math.abs(simplifiedArea) < 1e-8f || originalArea * simplifiedArea <= 0 ||
                    math.abs(simplifiedArea) < .8f * math.abs(originalArea))
                    return new List<float2>(original);
            }
            return result;
        }

        // Keep loops intact across batches. A single large loop can exceed
        // the scratch budget, but never needs more than one slot per point.
        static bool SimplifyBatch(List<List<float2>> input, List<List<float2>> output, bool forceJob)
        {
            bool changed = false;
            int first = 0;
            while (first < input.Count)
            {
                int end = first, length = 0;
                do { length += input[end++].Count + 1; }
                while (end < input.Count && length + input[end].Count + 1 <= CleanupBatchVertices);

                if (length < 128 && !forceJob)
                {
                    for (; first < end; first++)
                    {
                        var ring = input[first];
                        var reduced = Simplify(ring, true, DistanceMetric.Bevel, false, CleanupTolerance);
                        output.Add(reduced);
                        changed |= ring.Count != reduced.Count;
                    }
                    continue;
                }

                using var offsets = new NativeArray<int>(end - first + 1, Allocator.TempJob);
                using var points = new NativeArray<float2>(length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                using var pending = new NativeArray<int2>(length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                using var keep = new NativeArray<byte>(length, Allocator.TempJob);
                var starts = offsets.AsSpan();
                var packed = points.AsSpan();
                int cursor = 0;
                for (int i = first; i < end; i++)
                {
                    var ring = input[i];
                    foreach (var p in ring) packed[cursor++] = p;
                    packed[cursor++] = ring[0];
                    starts[i - first + 1] = cursor;
                }
                new SimplifyContoursJob { offsets = offsets, points = points, pending = pending, keep = keep }
                    .Schedule(end - first, 8).Complete();

                var selected = keep.AsReadOnlySpan();
                for (int i = first; i < end; i++)
                {
                    var ring = input[i];
                    var flags = selected.Slice(starts[i - first], ring.Count);
                    var reduced = flags[0] == 0 ? ring : CollectVertices(ring, ring, flags, true);
                    output.Add(reduced);
                    changed |= ring.Count != reduced.Count;
                }
                first = end;
            }
            return changed;
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct SimplifyContoursJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<int> offsets;
            [ReadOnly] public NativeArray<float2> points;
            // Adjacent offsets give each iteration disjoint scratch and output.
            [NativeDisableParallelForRestriction] public NativeArray<int2> pending;
            [NativeDisableParallelForRestriction] public NativeArray<byte> keep;

            public void Execute(int index)
            {
                int start = offsets[index], length = offsets[index + 1] - start;
                if (length <= 4) return;
                var path = points.AsReadOnlySpan().Slice(start, length);
                float perimeter = 0;
                for (int i = 1; i < length; i++) perimeter += EdgeLength(path[i] - path[i - 1]);
                if (perimeter < 4) return;
                SelectVertices(path, keep.AsSpan().Slice(start, length), pending.AsSpan().Slice(start, length), CleanupTolerance);
            }
        }

        struct CleanupRange
        {
            public int start, original, reduced;
            public bool sourceHorizontal, targetHorizontal;
        }

        struct CleanupEdge
        {
            public Point64 a, b;
            public int ring;
            public bool removed;

            public (float2 min, float2 max) Bounds()
            {
                float2 p = new float2(a.X, a.Y), q = new float2(b.X, b.Y);
                return (math.min(p, q), math.max(p, q));
            }
        }

        // One index contains the original edges followed by all replacement
        // chords. The reduced ring consists of the retained edges and its chords.
        static bool CleanupPreservesTopology(List<List<float2>> original, List<List<float2>> cleaned)
        {
            using var timing = DistanceFieldTiming.Measure("contour.topologyGuard");
            if (original.Count != cleaned.Count) return false;
            if (original.Count == 0) return true;
            using var ranges = new NativeArray<CleanupRange>(original.Count, Allocator.TempJob);
            var layout = ranges.AsSpan();
            int length = 0, edgeCount = 0, capacity = 0;
            for (int i = 0; i < original.Count; i++)
            {
                int n = original[i].Count, m = cleaned[i].Count;
                if (m != n && (m < 3 || m > n)) return false;
                layout[i] = new CleanupRange { start = length, original = n, reduced = m };
                length += n + (n == m ? 0 : m);
                edgeCount += n;
                // Each chord removes at least one vertex.
                capacity += math.min(m, n - m);
            }

            const NativeArrayOptions raw = NativeArrayOptions.UninitializedMemory;
            using var points = new NativeArray<float2>(length, Allocator.TempJob, raw);
            var packed = points.AsSpan();
            int cursor = 0;
            for (int i = 0; i < original.Count; i++)
            {
                foreach (var p in original[i]) packed[cursor++] = p;
                if (original[i].Count != cleaned[i].Count)
                    foreach (var p in cleaned[i]) packed[cursor++] = p;
            }
            using var edges = new NativeArray<CleanupEdge>(edgeCount + capacity, Allocator.TempJob, raw);
            using var arcs = new NativeArray<int2>(capacity, Allocator.TempJob, raw);
            using var nodes = new NativeArray<Node>(LocalNodeCount(edges.Length), Allocator.TempJob, raw);
            using var count = new NativeReference<int>(Allocator.TempJob);
            using (DistanceFieldTiming.Measure("contour.cleanupIndex"))
                new BuildCleanupIndexJob { points = points, ranges = ranges, edges = edges, arcs = arcs,
                    nodes = nodes, edgeCount = edgeCount, count = count }.Run();
            int chords = count.Value;
            if (chords <= 0) return chords == 0;

            using var rejected = new NativeArray<byte>(chords, Allocator.TempJob);
            using (DistanceFieldTiming.Measure("contour.cleanupChords"))
                new CheckChordsJob { edges = edges, edgeCount = edgeCount, ranges = ranges,
                    nodes = nodes, arcs = arcs, rejected = rejected }.Schedule(chords, 32).Complete();
            foreach (byte invalid in rejected.AsReadOnlySpan())
                if (invalid != 0) return false;
            return true;
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct BuildCleanupIndexJob : IJob, BoundsIndex.IBounds
        {
            [ReadOnly] public NativeArray<float2> points;
            public NativeArray<CleanupRange> ranges;
            public NativeArray<CleanupEdge> edges;
            public NativeArray<int2> arcs;
            public NativeArray<Node> nodes;
            public int edgeCount;
            public NativeReference<int> count;

            public (float2 min, float2 max) Leaf(int first, int end)
            {
                var box = edges[first].Bounds();
                for (int i = first + 1; i < end; i++)
                {
                    var next = edges[i].Bounds();
                    box.min = math.min(box.min, next.min);
                    box.max = math.max(box.max, next.max);
                }
                return box;
            }

            static bool HasDuplicate(ReadOnlySpan<float2> ring)
            {
                // Compare the original floats, before micropixel quantization.
                if (ring.Length <= 16)
                {
                    for (int i = 1; i < ring.Length; i++)
                        for (int j = 0; j < i; j++)
                            if (math.all(ring[i] == ring[j])) return true;
                    return false;
                }
                // Pixel-aligned floats share low bits. Mix the high bits into
                // the bucket index bijectively, preserving exact equality.
                using var seen = new NativeHashSet<uint2>(ring.Length, Allocator.Temp);
                for (int i = 0; i < ring.Length; i++)
                {
                    uint2 key = math.asuint(math.select(ring[i], float2.zero, ring[i] == 0)) * 0x9E3779B9u;
                    if (!seen.Add(key ^ (key >> 16))) return true;
                }
                return false;
            }

            public void Execute()
            {
                count.Value = -1; // Any ambiguous ring vetoes simplification of the entire batch.
                int offset = 0, queued = 0;
                var data = points.AsReadOnlySpan();
                var packed = edges.AsSpan();
                for (int c = 0; c < ranges.Length; c++)
                {
                    var range = ranges[c];
                    int n = range.original, m = range.reduced;
                    var ring = data.Slice(range.start, n);
                    if (HasDuplicate(ring)) return;
                    if (n == 0) continue;

                    int start = offset;
                    offset += n;
                    var source = packed.Slice(start, n);
                    Point64 firstPoint = QuantizePoint(ring[0]), a = firstPoint;
                    range.sourceHorizontal = range.targetHorizontal = true;
                    for (int i = 0; i < n; i++)
                    {
                        var b = i + 1 == n ? firstPoint : QuantizePoint(ring[i + 1]);
                        source[i] = new CleanupEdge { a = a, b = b, ring = c };
                        range.sourceHorizontal &= b.Y == firstPoint.Y;
                        a = b;
                    }
                    if (n == m) continue;

                    // The simplifier retains vertex zero and walks in order.
                    var reduced = data.Slice(range.start + n, m);
                    if (math.any(ring[0] != reduced[0])) return;
                    int cursor = 0;
                    for (int i = 0; i < m; i++)
                    {
                        int first = cursor;
                        range.targetHorizontal &= source[first].a.Y == firstPoint.Y;
                        if (i + 1 == m) cursor = n;
                        else
                        {
                            cursor++;
                            while (cursor < n && math.any(ring[cursor] != reduced[i + 1])) cursor++;
                            if (cursor == n) return;
                        }
                        if (cursor == first + 1) continue;
                        for (int j = first; j < cursor; j++) source[j].removed = true;
                        arcs[queued] = new int2(start + first, start + cursor);
                        packed[edgeCount + queued++] = new CleanupEdge { a = source[first].a, b = source[cursor - 1].b, ring = c };
                    }
                    ranges[c] = range;
                }
                count.Value = queued;
                if (queued == 0) return;
                int next = 0;
                BoundsIndex.Build(nodes.AsSpan(), this, 0, edgeCount + queued, ref next);
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct CheckChordsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<CleanupEdge> edges;
            [ReadOnly] public NativeArray<CleanupRange> ranges;
            [ReadOnly] public NativeArray<Node> nodes;
            [ReadOnly] public NativeArray<int2> arcs;
            public int edgeCount;
            public NativeArray<byte> rejected;

            public void Execute(int index)
            {
                int own = edgeCount + index;
                var chord = edges[own];
                var arc = arcs[index];
                // The changed region is bounded by the chord and its original
                // arc. Check containment even if no edge crosses the chord.
                long left = chord.b.X, right = left, top = chord.b.Y, bottom = top;
                for (int i = arc.x; i < arc.y; i++)
                {
                    var p = edges[i].a;
                    left = Math.Min(left, p.X); right = Math.Max(right, p.X);
                    top = Math.Min(top, p.Y); bottom = Math.Max(bottom, p.Y);
                }
                var hits = new BoundsIndex.Query { nodes = nodes.AsReadOnlySpan(),
                    min = new float2(left, top), max = new float2(right, bottom) };
                while (hits.Next(out int i))
                {
                    if (i == own || (i >= arc.x && i < arc.y)) continue;
                    var edge = edges[i];
                    var p = edge.a;
                    if (Meets(chord.a, chord.b, p, edge.b) ||
                        (i < edgeCount && edge.ring != chord.ring &&
                         p.X >= left && p.X <= right && p.Y >= top && p.Y <= bottom &&
                         !SameLocation(chord.ring, p)))
                    {
                        rejected[index] = 1;
                        return;
                    }
                }
            }

            bool SameLocation(int ring, Point64 p)
            {
                var range = ranges[ring];
                var before = PointInPolygonResult.IsOutside;
                var after = PointInPolygonResult.IsOutside;
                var ray = new BoundsIndex.Query { nodes = nodes.AsReadOnlySpan(),
                    min = new float2(long.MinValue, p.Y), max = new float2(p.X, p.Y) };
                while (ray.Next(out int i))
                {
                    var edge = edges[i];
                    if (edge.ring != ring) continue;
                    if (i < edgeCount && !range.sourceHorizontal)
                        AccumulateCrossing(edge.a, edge.b, p, ref before);
                    if (!edge.removed && !range.targetHorizontal)
                        AccumulateCrossing(edge.a, edge.b, p, ref after);
                }
                return before == after;
            }
        }

        static bool Meets(Point64 aa, Point64 bb, Point64 cc, Point64 dd)
        {
            // Robust integer predicates at the same precision as the union.
            if (Math.Max(aa.X, bb.X) < Math.Min(cc.X, dd.X) || Math.Max(cc.X, dd.X) < Math.Min(aa.X, bb.X) ||
                Math.Max(aa.Y, bb.Y) < Math.Min(cc.Y, dd.Y) || Math.Max(cc.Y, dd.Y) < Math.Min(aa.Y, bb.Y)) return false;
            int ac = InternalClipper.CrossProductSign(aa, bb, cc), ad = InternalClipper.CrossProductSign(aa, bb, dd);
            int ca = InternalClipper.CrossProductSign(cc, dd, aa), cb = InternalClipper.CrossProductSign(cc, dd, bb);
            if (ac * ad < 0 && ca * cb < 0) return true;
            bool On(Point64 p, Point64 x, Point64 y) => p.X >= Math.Min(x.X, y.X) && p.X <= Math.Max(x.X, y.X) &&
                p.Y >= Math.Min(x.Y, y.Y) && p.Y <= Math.Max(x.Y, y.Y);
            bool Endpoint(Point64 p, Point64 x, Point64 y) => p == x || p == y;
            if (ac == 0 && On(cc, aa, bb) && !Endpoint(cc, aa, bb) ||
                ad == 0 && On(dd, aa, bb) && !Endpoint(dd, aa, bb) ||
                ca == 0 && On(aa, cc, dd) && !Endpoint(aa, cc, dd) ||
                cb == 0 && On(bb, cc, dd) && !Endpoint(bb, cc, dd)) return true;
            // Coincident endpoints are existing point contacts, not a new join.
            return ac == 0 && ad == 0 && (aa == cc && bb == dd || aa == dd && bb == cc);
        }
    }
}
