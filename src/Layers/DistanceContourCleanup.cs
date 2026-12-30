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
                using var seen = new NativeHashSet<uint2>(ring.Length, Allocator.Temp);
                for (int i = 0; i < ring.Length; i++)
                {
                    uint2 bits = math.asuint(math.select(ring[i], float2.zero, ring[i] == 0));
                    if (!seen.Add(SpatialKey(bits))) return true;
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

        static bool Meets(Point64 aa, Point64 bb, Point64 cc, Point64 dd, bool includeEndpoints = false)
        {
            // Robust integer predicates at the same precision as the union.
            if (Math.Max(aa.X, bb.X) < Math.Min(cc.X, dd.X) || Math.Max(cc.X, dd.X) < Math.Min(aa.X, bb.X) ||
                Math.Max(aa.Y, bb.Y) < Math.Min(cc.Y, dd.Y) || Math.Max(cc.Y, dd.Y) < Math.Min(aa.Y, bb.Y)) return false;
            int ac = InternalClipper.CrossProductSign(aa, bb, cc), ad = InternalClipper.CrossProductSign(aa, bb, dd);
            int ca = InternalClipper.CrossProductSign(cc, dd, aa), cb = InternalClipper.CrossProductSign(cc, dd, bb);
            if (ac * ad < 0 && ca * cb < 0) return true;
            bool On(Point64 p, Point64 x, Point64 y) => p.X >= Math.Min(x.X, y.X) && p.X <= Math.Max(x.X, y.X) &&
                p.Y >= Math.Min(x.Y, y.Y) && p.Y <= Math.Max(x.Y, y.Y);
            // Cleanup keeps existing point contacts. A weld must reject new ones.
            bool Contact(Point64 p, Point64 x, Point64 y) => On(p, x, y) && (includeEndpoints || p != x && p != y);
            return ac == 0 && Contact(cc, aa, bb) || ad == 0 && Contact(dd, aa, bb) ||
                ca == 0 && Contact(aa, cc, dd) || cb == 0 && Contact(bb, cc, dd) ||
                ac == 0 && ad == 0 && (aa == cc && bb == dd || aa == dd && bb == cc);
        }

        static Point64 QuantizePoint(float2 p) => new Point64(new PointD(p.x, p.y), 1000000);

        static Path64 QuantizeContour(List<float2> path)
        {
            var result = new Path64(path.Count);
            foreach (float2 p in path) result.Add(QuantizePoint(p));
            return result;
        }

        // Edges adjacent in the contour are usually adjacent in space. Index contiguous
        // ranges in linear time. Skip links preserve the original order and tie breaks.
        readonly struct BoundsIndex
        {
            readonly Node[] tree;
            readonly int count;

            public bool Empty => count == 0;

            public interface IBounds
            {
                (float2 min, float2 max) Leaf(int first, int end);
            }

            struct ManagedBounds : IBounds
            {
                public Func<int, (float2 min, float2 max)> bounds;

                public (float2 min, float2 max) Leaf(int first, int end)
                {
                    var box = bounds(first);
                    for (int i = first + 1; i < end; i++)
                    {
                        var next = bounds(i);
                        box.min = math.min(box.min, next.min);
                        box.max = math.max(box.max, next.max);
                    }
                    return box;
                }
            }

            struct RingBounds : IBounds
            {
                public Path64 path;

                public (float2 min, float2 max) Leaf(int first, int end)
                {
                    // Adjacent edges share vertices. Include the last endpoint, wrapping at the closing edge.
                    Point64 min = path[first], max = min;
                    for (int i = first + 1; i <= end; i++)
                    {
                        Point64 p = path[i == path.Count ? 0 : i];
                        if (p.X < min.X) min.X = p.X;
                        if (p.Y < min.Y) min.Y = p.Y;
                        if (p.X > max.X) max.X = p.X;
                        if (p.Y > max.Y) max.Y = p.Y;
                    }
                    return (new float2(min.X, min.Y), new float2(max.X, max.Y));
                }
            }

            BoundsIndex(int count, Node[] tree)
            {
                this.count = count;
                this.tree = tree;
            }

            static BoundsIndex Create<T>(int count, T bounds) where T : struct, IBounds
            {
                if (count <= 8) return new BoundsIndex(count, null);
                var nodes = new Node[LocalNodeCount(count)];
                int cursor = 0;
                Build(nodes, bounds, 0, count, ref cursor);
                return new BoundsIndex(count, nodes);
            }

            public static Node Build<T>(Span<Node> nodes, T bounds, int first, int length, ref int cursor)
                where T : struct, IBounds
            {
                int id = cursor++;
                Node node = new Node { start = first };
                if (length <= 8)
                {
                    node.count = length;
                    (node.minimum, node.maximum) = bounds.Leaf(first, first + length);
                }
                else
                {
                    Node a = Build(nodes, bounds, first, length / 2, ref cursor);
                    Node b = Build(nodes, bounds, first + length / 2, length - length / 2, ref cursor);
                    node.minimum = math.min(a.minimum, b.minimum);
                    node.maximum = math.max(a.maximum, b.maximum);
                }
                node.right = cursor;
                return nodes[id] = node;
            }

            public static BoundsIndex Edges(Path64 path) => Create(path.Count, new RingBounds { path = path });

            public static BoundsIndex Create(int count, Func<int, (float2 min, float2 max)> bounds) =>
                Create(count, new ManagedBounds { bounds = bounds });

            public static BoundsIndex Edges(List<float2> path) => Create(path.Count, i =>
            {
                float2 a = path[i], b = path[(i + 1) % path.Count];
                return (math.min(a, b), math.max(a, b));
            });

            public Query Overlaps(float2 min, float2 max) =>
                new Query { nodes = tree, min = min, max = max, end = tree == null ? count : 0 };

            public ref struct Query
            {
                internal ReadOnlySpan<Node> nodes;
                internal float2 min, max;
                internal int end;
                int cursor, next;

                public bool Next(out int index)
                {
                    while (next >= end)
                    {
                        if (nodes.IsEmpty || cursor >= nodes[0].right) { index = -1; return false; }
                        ref readonly var node = ref nodes[cursor++];
                        if (node.maximum.x < min.x || node.minimum.x > max.x ||
                            node.maximum.y < min.y || node.minimum.y > max.y) { cursor = node.right; continue; }
                        if (node.count == 0) continue;
                        next = node.start;
                        end = next + node.count;
                    }
                    index = next++;
                    return true;
                }
            }
        }

        // Each crossing toggles parity. A point exactly on an edge takes
        // precedence over parity, including horizontal contacts and shared tips.
        static void AccumulateCrossing(Point64 a, Point64 b, Point64 p, ref PointInPolygonResult state)
        {
            if (state == PointInPolygonResult.IsOn || (a.X > p.X && b.X > p.X)) return;
            if (a.Y == p.Y && (a.X == p.X || (b.Y == p.Y && (p.X < a.X) != (p.X < b.X))))
            {
                state = PointInPolygonResult.IsOn;
                return;
            }
            if ((a.Y < p.Y) == (b.Y < p.Y)) return;
            if (a.X >= p.X || b.X >= p.X)
            {
                int sign = InternalClipper.CrossProductSign(a, b, p);
                if (sign == 0) { state = PointInPolygonResult.IsOn; return; }
                if ((sign < 0) != (a.Y < p.Y)) return;
            }
            state = state == PointInPolygonResult.IsOutside ? PointInPolygonResult.IsInside : PointInPolygonResult.IsOutside;
        }

        // Query only the edges hit by the horizontal ray. Float bounds can
        // admit extra edges, but all contact and winding tests use Point64.
        struct RingIndex
        {
            readonly Path64 path;
            readonly bool horizontal;
            BoundsIndex edges;

            public RingIndex(Path64 path)
            {
                this.path = path;
                edges = default;
                // Clipper classifies a wholly horizontal ring as outside, even on its edges.
                int i = 1;
                while (i < path.Count && path[i].Y == path[0].Y) i++;
                horizontal = i == path.Count;
            }

            public BoundsIndex.Query Query(Rect64 box)
            {
                if (path.Count <= 8) return new BoundsIndex.Query { end = path.Count };
                if (edges.Empty) edges = BoundsIndex.Edges(path);
                return edges.Overlaps(new float2(box.left, box.top), new float2(box.right, box.bottom));
            }

            public PointInPolygonResult Locate(Point64 p)
            {
                if (path.Count < 64) return InternalClipper.PointInPolygon(p, path);
                if (horizontal) return PointInPolygonResult.IsOutside;
                var ray = Query(new Rect64(long.MinValue, p.Y, p.X, p.Y));
                var state = PointInPolygonResult.IsOutside;
                while (ray.Next(out int i))
                {
                    AccumulateCrossing(path[i], path[(i + 1) % path.Count], p, ref state);
                    if (state == PointInPolygonResult.IsOn) break;
                }
                return state;
            }
        }

        sealed class ContourIndex
        {
            internal readonly List<Path64> paths;
            internal readonly Rect64[] bounds;
            internal readonly RingIndex[] rings;
            readonly BoundsIndex index;
            public ContourIndex(List<Path64> paths)
            {
                this.paths = paths;
                bounds = new Rect64[paths.Count];
                rings = new RingIndex[paths.Count];
                for (int i = 0; i < paths.Count; i++)
                {
                    bounds[i] = InternalClipper.GetBounds(paths[i]);
                    rings[i] = new RingIndex(paths[i]);
                }
                index = BoundsIndex.Create(paths.Count, i => (Min(bounds[i]), Max(bounds[i])));
            }

            // Both boxes are converted monotonically for rejection only. The
            // exact contact and containment tests still use the integer paths.
            static float2 Min(Rect64 b) => new float2(b.left, b.top);
            static float2 Max(Rect64 b) => new float2(b.right, b.bottom);
            public BoundsIndex.Query Overlaps(Rect64 a, Rect64 b) =>
                index.Overlaps(math.min(Min(a), Min(b)), math.max(Max(a), Max(b)));
        }

        static bool FittingPreservesHoles(List<float2> original, List<float2> fitted, List<Path64> holes)
        {
            if (ReferenceEquals(original, fitted)) return true;
            return FitIsSafe(QuantizeContour(original), fitted, new ContourIndex(holes));
        }

        // Quantization is monotone on each axis. These are the exact bounds
        // of QuantizeContour, including contacts on the rounded boundary.
        static Rect64 QuantizedBounds(List<float2> path)
        {
            if (path.Count == 0) return default;
            float2 min = path[0], max = min;
            for (int i = 1; i < path.Count; i++)
            {
                float2 p = path[i];
                min = math.min(min, p);
                max = math.max(max, p);
            }
            Point64 lo = QuantizePoint(min), hi = QuantizePoint(max);
            return new Rect64(lo.X, lo.Y, hi.X, hi.Y);
        }

        static bool FitIsSafe(Path64 before, List<float2> proposed, ContourIndex holes,
            List<Rect64> changes = null, int self = -1)
        {
            if (holes.paths.Count == 0 || (self >= 0 && holes.paths.Count == 1)) return true;
            Rect64 oldBounds = self >= 0 ? holes.bounds[self] : InternalClipper.GetBounds(before);
            // Fits already have opposite-winding obstacles. Only the rounding
            // pass includes the candidate itself in the index.
            Path64 after = self < 0 ? QuantizeContour(proposed) : null;
            Rect64 newBounds = after == null ? QuantizedBounds(proposed) : InternalClipper.GetBounds(after);
            var oldRing = new RingIndex(before);
            var newRing = after == null ? default : new RingIndex(after);
            var both = new Rect64(Math.Min(oldBounds.left, newBounds.left), Math.Min(oldBounds.top, newBounds.top),
                Math.Max(oldBounds.right, newBounds.right), Math.Max(oldBounds.bottom, newBounds.bottom));
            var candidates = holes.Overlaps(oldBounds, newBounds);
            while (candidates.Next(out int h))
            {
                if (h == self) continue;
                Rect64 holeBounds = holes.bounds[h];
                if (!holeBounds.Intersects(oldBounds) && !holeBounds.Intersects(newBounds)) continue;
                // Only the swept arcs can change winding or crossings. Touching a
                // box still requires the full test, as does an unbounded replacement.
                if (changes != null && changes.Count != 0)
                {
                    int i = 0;
                    while (i < changes.Count && !holeBounds.Intersects(changes[i])) i++;
                    if (i == changes.Count) continue;
                }
                var hole = holes.paths[h];
                // A hole's own outline may be refined; protect other components.
                if (hole.Count == before.Count)
                {
                    bool same = true;
                    for (int i = 0; i < hole.Count; i++) if (hole[i] != before[i]) { same = false; break; }
                    if (same) continue;
                }
                if (after == null)
                {
                    after = QuantizeContour(proposed);
                    newRing = new RingIndex(after);
                }
                ref var obstacle = ref holes.rings[h];
                var vertices = obstacle.Query(both);
                while (vertices.Next(out int vertex))
                {
                    Point64 p = hole[vertex];
                    bool oldInsideBounds = p.X >= oldBounds.left && p.X <= oldBounds.right && p.Y >= oldBounds.top && p.Y <= oldBounds.bottom;
                    bool newInsideBounds = p.X >= newBounds.left && p.X <= newBounds.right && p.Y >= newBounds.top && p.Y <= newBounds.bottom;
                    if (!oldInsideBounds && !newInsideBounds) continue;
                    if (oldRing.Locate(p) != newRing.Locate(p)) return false;
                }
                if (ContoursCross(before, hole, oldBounds, holeBounds, ref oldRing, ref obstacle) !=
                    ContoursCross(after, hole, newBounds, holeBounds, ref newRing, ref obstacle)) return false;
            }
            return true;
        }

        static bool ContoursCross(Path64 a, Path64 b)
        {
            var first = new RingIndex(a);
            var second = new RingIndex(b);
            return ContoursCross(a, b, InternalClipper.GetBounds(a), InternalClipper.GetBounds(b), ref first, ref second);
        }

        static bool ContoursCross(Path64 a, Path64 b, Rect64 ab, Rect64 bb, ref RingIndex first, ref RingIndex second)
        {
            if (ab.right < bb.left || ab.left > bb.right || ab.bottom < bb.top || ab.top > bb.bottom) return false;
            var outer = first.Query(bb);
            while (outer.Next(out int i))
            {
                Point64 p = a[i], q = a[(i + 1) % a.Count];
                if (Math.Max(p.X,q.X)<bb.left || Math.Min(p.X,q.X)>bb.right ||
                    Math.Max(p.Y,q.Y)<bb.top || Math.Min(p.Y,q.Y)>bb.bottom) continue;
                var inner = second.Query(new Rect64(Math.Min(p.X, q.X), Math.Min(p.Y, q.Y), Math.Max(p.X, q.X), Math.Max(p.Y, q.Y)));
                while (inner.Next(out int j))
                {
                    Point64 r = b[j], s = b[(j + 1) % b.Count];
                    if (Math.Max(p.X, q.X) < Math.Min(r.X, s.X) || Math.Max(r.X, s.X) < Math.Min(p.X, q.X) ||
                        Math.Max(p.Y, q.Y) < Math.Min(r.Y, s.Y) || Math.Max(r.Y, s.Y) < Math.Min(p.Y, q.Y)) continue;
                    if (InternalClipper.CrossProductSign(p, q, r) * InternalClipper.CrossProductSign(p, q, s) < 0 &&
                        InternalClipper.CrossProductSign(r, s, p) * InternalClipper.CrossProductSign(r, s, q) < 0) return true;
                }
            }
            return false;
        }

        static float SignedArea(List<float2> points)
        {
            if (points.Count < 3) return 0;
            float sum = 0;
            float2 origin = points[0], a = points[1] - origin;
            for (int i = 2; i < points.Count; i++)
            {
                float2 b = points[i] - origin;
                sum += a.x * b.y - a.y * b.x;
                a = b;
            }
            return sum * .5f;
        }

    }
}
