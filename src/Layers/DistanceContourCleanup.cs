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

        enum CleanupScope : byte { AllContours, OwnContour, Verified }

        // Cleanup only removes vertices. Every chord and the entire region it
        // sweeps lie inside the source box. Even a single shared endpoint must
        // keep both paths in the full contact and containment checks.
        static bool IsIsolated(ContourIndex source, int path)
        {
            Rect64 box = source.bounds[path];
            var nearby = source.Overlaps(box, box);
            while (nearby.Next(out int other))
            {
                if (other == path) continue;
                Rect64 bounds = source.bounds[other];
                if (bounds.right >= box.left && bounds.left <= box.right &&
                    bounds.bottom >= box.top && bounds.top <= box.bottom) return false;
            }
            return true;
        }

        struct CleanupRange
        {
            public int path, start, original, reduced;
            public bool verified;
        }

        struct CleanupPoint
        {
            public float2 point;
            public Point64 quantized;
        }

        static CleanupScope[] CheckIsolatedContours(List<List<float2>> original, List<List<float2>> reduced,
            ContourIndex source, ContourIndex target)
        {
            const int maxRingSize = 64;
            var scope = new CleanupScope[original.Count];
            var batch = new List<CleanupRange>();
            int length = 0;
            for (int i = 0; i < original.Count; i++)
            {
                int n = original[i].Count, m = reduced[i].Count;
                if (n == m || !IsIsolated(source, i)) continue;
                scope[i] = CleanupScope.OwnContour;
                // Use the existing edge index for long rings. The short-ring
                // job compares all non-replaced edges and needs bounded work.
                if (n > maxRingSize || m < 3 || m > n) continue;
                if (length + n + m > CleanupBatchVertices) Flush();
                batch.Add(new CleanupRange { path = i, start = length, original = n, reduced = m });
                length += n + m;
            }
            if (length != 0) Flush();
            return scope;

            void Flush()
            {
                using var ranges = new NativeArray<CleanupRange>(batch.ToArray(), Allocator.TempJob);
                using var vertices = new NativeArray<CleanupPoint>(length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                var packed = vertices.AsSpan();
                int cursor = 0;
                foreach (var range in batch)
                {
                    int i = range.path;
                    for (int j = 0; j < range.original; j++)
                        packed[cursor++] = new CleanupPoint { point = original[i][j], quantized = source.paths[i][j] };
                    for (int j = 0; j < range.reduced; j++)
                        packed[cursor++] = new CleanupPoint { point = reduced[i][j], quantized = target.paths[i][j] };
                }

                new CheckIsolatedJob { ranges = ranges, vertices = vertices }.Schedule(batch.Count, 8).Complete();
                foreach (var range in ranges.AsReadOnlySpan())
                    if (range.verified) scope[range.path] = CleanupScope.Verified;
                batch.Clear();
                length = 0;
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct CheckIsolatedJob : IJobParallelFor
        {
            public NativeArray<CleanupRange> ranges;
            [ReadOnly] public NativeArray<CleanupPoint> vertices;

            public void Execute(int index)
            {
                CleanupRange range = ranges[index];
                var points = vertices.AsReadOnlySpan();
                var original = points.Slice(range.start, range.original);
                var reduced = points.Slice(range.start + range.original, range.reduced);
                // Match the managed duplicate check before mapping
                // the ordered subsequence. Leave ambiguous cases to that path.
                for (int i = 0; i < original.Length; i++)
                    for (int j = 0; j < i; j++)
                        if (math.all(original[i].point == original[j].point)) return;

                var indices = new FixedList128Bytes<byte>();
                int cursor = 0;
                for (int i = 0; i < reduced.Length; i++)
                {
                    while (cursor < original.Length && math.any(original[cursor].point != reduced[i].point)) cursor++;
                    if (cursor == original.Length) return;
                    indices.Add((byte)cursor++);
                }
                for (int i = 0; i < reduced.Length; i++)
                {
                    int next = (i + 1) % reduced.Length;
                    int first = indices[i], span = (indices[next] - first + original.Length) % original.Length;
                    if (span == 1) continue;
                    Point64 a = reduced[i].quantized, b = reduced[next].quantized;
                    if (!Clear(a, b, original, first, span) || !Clear(a, b, reduced, i, 1)) return;
                }
                range.verified = true;
                ranges[index] = range;
            }

            static bool Clear(Point64 a, Point64 b, ReadOnlySpan<CleanupPoint> ring, int first, int span)
            {
                for (int i = 0; i < ring.Length; i++)
                {
                    if ((i - first + ring.Length) % ring.Length < span) continue;
                    if (Meets(a, b, ring[i].quantized, ring[(i + 1) % ring.Length].quantized)) return false;
                }
                return true;
            }
        }

        struct CleanupEdge
        {
            public Point64 a, b;

            public (float2 min, float2 max) Bounds()
            {
                float2 p = new float2(a.X, a.Y), q = new float2(b.X, b.Y);
                return (math.min(p, q), math.max(p, q));
            }
        }

        // The reduced boundary contains only original edges and replacement
        // chords. Index their union once. Verified islands cannot touch any
        // other ring, so their original edges alone suffice.
        static bool CheckChords(List<Path64> paths, int originalCount, NativeArray<int2> arcs, int count)
        {
            using var edges = new NativeArray<CleanupEdge>(originalCount + count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var packed = edges.AsSpan();
            int cursor = 0;
            foreach (var path in paths)
                for (int i = 0; i < path.Count; i++)
                    packed[cursor++] = new CleanupEdge { a = path[i], b = path[(i + 1) % path.Count] };
            foreach (var arc in arcs.AsReadOnlySpan().Slice(0, count))
                packed[cursor++] = new CleanupEdge { a = packed[arc.x].a, b = packed[arc.y - 1].b };

            using var nodes = new NativeArray<Node>(LocalNodeCount(edges.Length), Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var rejected = new NativeArray<byte>(count, Allocator.TempJob);
            new BuildCleanupIndexJob { edges = edges, nodes = nodes }.Run();
            new CheckChordsJob { edges = edges, nodes = nodes, arcs = arcs, rejected = rejected }
                .Schedule(count, 32).Complete();
            foreach (byte invalid in rejected.AsReadOnlySpan())
                if (invalid != 0) return false;
            return true;
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct BuildCleanupIndexJob : IJob, BoundsIndex.IBounds
        {
            [ReadOnly] public NativeArray<CleanupEdge> edges;
            public NativeArray<Node> nodes;

            public (float2 min, float2 max) Leaf(int first, int end)
            {
                // This array mixes rings and replacement chords. Each edge needs both endpoints.
                var box = edges[first].Bounds();
                for (int i = first + 1; i < end; i++)
                {
                    var next = edges[i].Bounds();
                    box.min = math.min(box.min, next.min);
                    box.max = math.max(box.max, next.max);
                }
                return box;
            }

            public void Execute()
            {
                int cursor = 0;
                BoundsIndex.Build(nodes.AsSpan(), this, 0, edges.Length, ref cursor);
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct CheckChordsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<CleanupEdge> edges;
            [ReadOnly] public NativeArray<Node> nodes;
            [ReadOnly] public NativeArray<int2> arcs;
            public NativeArray<byte> rejected;

            public void Execute(int index)
            {
                int own = edges.Length - rejected.Length + index;
                var chord = edges[own];
                var arc = arcs[index];
                var box = chord.Bounds();
                var hits = new BoundsIndex.Query { nodes = nodes.AsReadOnlySpan(), min = box.min, max = box.max };
                while (hits.Next(out int i))
                {
                    if (i == own || (i >= arc.x && i < arc.y)) continue;
                    var edge = edges[i];
                    if (!Meets(chord.a, chord.b, edge.a, edge.b)) continue;
                    rejected[index] = 1;
                    return;
                }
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
