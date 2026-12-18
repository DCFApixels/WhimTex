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
        // Independent support lengths must agree before a corner can be fitted.
        struct AdaptiveCorner
        {
            public int index, radius, support;
            public float2 point, left, right;
            public float score;
        }

        static int2 CornerKey(float2 p) => (int2)math.round(p * 4096);

        static List<List<float2>> ImproveSharpContours(List<List<float2>> contours, HashSet<int2> reliable)
            => FitSharpContours(contours, reliable, null);

        static List<List<float2>> FitSharpContours(List<List<float2>> contours, HashSet<int2> reliable, ContourCache history)
        {
            using var timing = DistanceFieldTiming.Measure("contour.adaptiveSharp");
            var result = new List<List<float2>>(contours);
            var filled = new List<Path64>();
            var holes = new List<Path64>();
            var isHole = new bool[contours.Count];
            bool hasHoles = false;
            for (int i = 0; i < contours.Count; i++)
                hasHoles |= isHole[i] = SignedArea(contours[i]) < 0;
            // Without holes there is no opposite-winding geometry to index.
            var quantized = hasHoles ? contours.ConvertAll(QuantizeContour) : null;
            if (hasHoles)
                for (int i = 0; i < contours.Count; i++)
                    (isHole[i] ? holes : filled).Add(quantized[i]);
            var holeIndex = new ContourIndex(holes);
            var filledIndex = new ContourIndex(filled);
            var fits = history?.MatchFits(contours, isHole);
            // Keep one complete ring per range. Very long rings run alone;
            // small rings share the same job chain and temporary storage.
            const int batchSamples = 32768;
            var ranges = new List<FitRange>();
            var arcs = new List<float[]>();
            int total = 0, vertices = 0;
            for (int i = 0; i < contours.Count; i++)
            {
                var raw = contours[i];
                if (fits != null && fits[i].result != null)
                {
                    result[i] = fits[i].result;
                    if (fits[i].corners != null) reliable.UnionWith(fits[i].corners);
                    continue;
                }
                float perimeter = 0;
                var arc = new float[raw.Count + 1];
                for (int j = 0; j < raw.Count; j++) arc[j + 1] = perimeter += math.distance(raw[j], raw[(j + 1) % raw.Count]);
                if (perimeter < 8) continue;
                int count = (int)Math.Ceiling(perimeter / .5f);
                if (count > 131072) continue;
                float step = perimeter / count;
                var range = new FitRange { contour = i, count = count, step = step,
                    maxGap = (int)Math.Ceiling(3 / step) };
                for (int length = 2; length <= 16; length *= 2)
                {
                    int span = (int)Math.Ceiling(length / step);
                    if (2 * (span + range.maxGap) >= count) break;
                    range.spans[range.scales++] = span;
                }
                // An accepted corner needs two independent sizes of support.
                if (range.scales < 2) continue;
                if (total > 0 && total + count > batchSamples) Flush();
                range.start = total;
                range.firstVertex = vertices;
                range.vertices = raw.Count;
                vertices += raw.Count + 1;
                total += count;
                ranges.Add(range);
                arcs.Add(arc);
            }
            if (total > 0) Flush();

            void Flush()
            {
                using var paths = new NativeArray<FitRange>(ranges.ToArray(), Allocator.TempJob);
                using var samples = new NativeArray<float2>(total, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                using var corners = new NativeArray<AdaptiveCorner>(total, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                using var points = new NativeArray<float3>(vertices, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                var packed = points.AsSpan();
                for (int p = 0; p < ranges.Count; p++)
                {
                    var path = contours[ranges[p].contour];
                    int start = ranges[p].firstVertex;
                    float[] arc = arcs[p];
                    for (int j = 0; j < path.Count; j++) packed[start + j] = new float3(path[j], arc[j]);
                    packed[start + path.Count] = new float3(path[0], arc[path.Count]);
                }
                FitBatch(paths, points, samples, corners);

                // Preserve the original proposal and contour order for topology
                // checks, including the independent comparison budget per ring.
                var fittedCorners = corners.AsReadOnlySpan();
                var local = new HashSet<int2>();
                var proposals = new List<AdaptiveCorner>();
                var changes = hasHoles ? new List<Rect64>() : null;
                for (int p = 0; p < ranges.Count; p++)
                {
                    FitRange range = ranges[p];
                    int i = range.contour;
                    proposals.Clear();
                    for (int j = range.start; j < range.start + range.count; j++)
                        if (fittedCorners[j].support > 0) proposals.Add(fittedCorners[j]);
                    if (proposals.Count == 0) continue;
                    local.Clear();
                    var obstacles = isHole[i] ? filledIndex : holeIndex;
                    changes?.Clear();
                    var fitted = ApplyCorners(contours[i], arcs[p], samples, range, proposals, local, obstacles, changes);
                    // Same-winding overlaps are resolved by NonZero union. A fit
                    // must still preserve opposite-winding holes and islands.
                    if (ReferenceEquals(fitted, contours[i]) || obstacles.paths.Count != 0 &&
                        !FitIsSafe(quantized[i], QuantizeContour(fitted), obstacles, changes)) continue;
                    result[i] = fitted;
                    reliable.UnionWith(local);
                    if (fits != null && local.Count != 0)
                    {
                        fits[i].corners = new int2[local.Count];
                        local.CopyTo(fits[i].corners);
                    }
                }
                ranges.Clear();
                arcs.Clear();
                total = vertices = 0;
            }
            history?.SaveFits(fits, result);
            result = history == null ? NormalizeContours(result) : NormalizeIncremental(result, history, ref history.afterFit);
            // Construct uncertain joins once in geometry. Pixel-by-pixel rejection
            // of a miter is not a substitute for a continuous boundary.
            var rounded = new List<List<float2>>(result.Count);
            var previous = history?.caps;
            if (history != null) history.caps = new Dictionary<int2, ContourCache.Cap>();
            var obstacles = new ContourIndex(result.ConvertAll(QuantizeContour));
            for (int i = 0; i < result.Count; i++)
            {
                var path = result[i];
                var cap = history == null ? RoundUncertainCorners(path, reliable) : history.Round(path, reliable, previous);
                rounded.Add(ReferenceEquals(path, cap) || FitIsSafe(obstacles.paths[i], QuantizeContour(cap), obstacles) ? cap : path);
            }
            return rounded;
        }

        struct FitRange
        {
            public int contour, firstVertex, vertices, start, count, maxGap, scales;
            public int4 spans;
            public float step;
            public int Sample(int i) => start + (i < 0 ? i + count : i >= count ? i - count : i);
            public int Window(int i, int scale) => Sample(i) * 4 + scale;
        }

        static void FitBatch(NativeArray<FitRange> paths, NativeArray<float3> points,
            NativeArray<float2> samples, NativeArray<AdaptiveCorner> corners)
        {
            using var timing = DistanceFieldTiming.Measure("contour.fitBatch");
            int count = samples.Length;
            using var owners = new NativeArray<int>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var candidates = new NativeArray<byte>(count, Allocator.TempJob);
            using var windows = new NativeArray<byte>(4 * count, Allocator.TempJob);
            using var stats = new NativeArray<DistanceContourFit.Statistics>(4 * count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var lines = new NativeArray<DistanceContourFit.Line>(4 * count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            JobHandle pending = default;
            try
            {
                pending = new MarkWindowsJob { paths = paths, points = points, samples = samples, owners = owners,
                    candidates = candidates, windows = windows }.Schedule(paths.Length, 1);
                pending = new WindowStatisticsJob { paths = paths, samples = samples, owners = owners,
                    windows = windows, stats = stats }.Schedule(windows.Length, 128, pending);
                pending = new DirectionsJob { windows = windows, stats = stats, lines = lines }
                    .Schedule(windows.Length, 256, pending);
                pending = new ResidualsJob { paths = paths, samples = samples, owners = owners,
                    windows = windows, stats = stats, lines = lines }.Schedule(windows.Length, 128, pending);
                pending = new AdaptiveProposalsJob { paths = paths, samples = samples, owners = owners,
                    candidates = candidates, lines = lines, corners = corners }.Schedule(count, 32, pending);
            }
            finally { pending.Complete(); }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct MarkWindowsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<FitRange> paths;
            [ReadOnly] public NativeArray<float3> points;
            // A worker owns the disjoint sample and window intervals of one ring.
            [NativeDisableParallelForRestriction] public NativeArray<float2> samples;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<int> owners;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<byte> candidates, windows;

            public void Execute(int index)
            {
                FitRange path = paths[index];
                int segment = path.firstVertex;
                for (int i = 0; i < path.count; i++)
                {
                    float s = i * path.step;
                    while (segment + 1 < path.firstVertex + path.vertices && points[segment + 1].z < s) segment++;
                    float3 a = points[segment], b = points[segment + 1];
                    samples[path.start + i] = math.lerp(a.xy, b.xy, (s - a.z) / math.max(1e-10f, b.z - a.z));
                }
                int probe = path.spans.x;
                for (int i = 0; i < path.count; i++)
                {
                    int pos = path.start + i;
                    owners[pos] = index;
                    float2 a = samples[pos] - samples[path.Sample(i - probe)];
                    float2 b = samples[path.Sample(i + probe)] - samples[pos];
                    if (!(math.dot(math.normalizesafe(a), math.normalizesafe(b)) < .94f)) continue;
                    candidates[pos] = 1;
                    for (int scale = 0; scale < path.scales; scale++)
                    for (int gap = 1; gap <= path.maxGap; gap++)
                    {
                        windows[path.Window(i - gap - path.spans[scale], scale)] = 1;
                        windows[path.Window(i + gap, scale)] = 1;
                    }
                }
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct WindowStatisticsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<FitRange> paths;
            [ReadOnly] public NativeArray<float2> samples;
            [ReadOnly] public NativeArray<int> owners;
            [ReadOnly] public NativeArray<byte> windows;
            [WriteOnly] public NativeArray<DistanceContourFit.Statistics> stats;

            public void Execute(int slot)
            {
                if (windows[slot] == 0) return;
                FitRange path = paths[owners[slot / 4]];
                stats[slot] = DistanceContourFit.MeasureWindow(samples, path.start, path.count,
                    slot / 4 - path.start, path.spans[slot % 4]);
            }
        }

        // Keep the original managed trigonometry on worker threads. Substituting
        // Burst's trig functions here can change the final float rounding.
        struct DirectionsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> windows;
            [ReadOnly] public NativeArray<DistanceContourFit.Statistics> stats;
            [WriteOnly] public NativeArray<DistanceContourFit.Line> lines;

            public void Execute(int slot)
            {
                if (windows[slot] != 0)
                    lines[slot] = new DistanceContourFit.Line { direction = DistanceContourFit.Direction(stats[slot]) };
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct ResidualsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<FitRange> paths;
            [ReadOnly] public NativeArray<float2> samples;
            [ReadOnly] public NativeArray<int> owners;
            [ReadOnly] public NativeArray<byte> windows;
            [ReadOnly] public NativeArray<DistanceContourFit.Statistics> stats;
            public NativeArray<DistanceContourFit.Line> lines;

            public void Execute(int slot)
            {
                if (windows[slot] == 0) return;
                FitRange path = paths[owners[slot / 4]];
                lines[slot] = DistanceContourFit.Fit(samples.AsReadOnlySpan().Slice(path.start, path.count), slot / 4 - path.start,
                    path.spans[slot % 4], stats[slot], lines[slot].direction);
            }
        }

        // Evaluate candidates in parallel but retain managed float evaluation:
        // even strict Burst can change support selection at near-tied scores.
        struct AdaptiveProposalsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<FitRange> paths;
            [ReadOnly] public NativeArray<float2> samples;
            [ReadOnly] public NativeArray<int> owners;
            [ReadOnly] public NativeArray<byte> candidates;
            [ReadOnly] public NativeArray<DistanceContourFit.Line> lines;
            [WriteOnly] public NativeArray<AdaptiveCorner> corners;

            public void Execute(int index)
            {
                if (candidates[index] == 0) { corners[index] = default; return; }
                FitRange path = paths[owners[index]];
                int i = index - path.start;
                float step = path.step;
                AdaptiveCorner best = new AdaptiveCorner { score = float.MaxValue };
                // Longer accepted supports always win. Preserve gap order for ties.
                for (int scale = path.scales - 1; scale > 0 && best.support == 0; scale--)
                for (int gap = 1; gap <= path.maxGap; gap++)
                {
                    int shorter = path.spans[scale - 1], longer = path.spans[scale];
                    var l0 = lines[path.Window(i - gap - shorter, scale - 1)];
                    var r0 = lines[path.Window(i + gap, scale - 1)];
                    var l1 = lines[path.Window(i - gap - longer, scale)];
                    var r1 = lines[path.Window(i + gap, scale)];
                    if (!l0.valid || !r0.valid || !l1.valid || !r1.valid) continue;
                    if (math.dot(l0.direction, l1.direction) < .995f || math.dot(r0.direction, r1.direction) < .995f) continue;
                    if (!IntersectAdaptive(l0, r0, out float2 p0) || !IntersectAdaptive(l1, r1, out float2 point)) continue;
                    // AA uncertainty is measured ACROSS the two observed walls.
                    // Testing only Euclidean tip displacement unfairly rejects
                    // acute intersections: a small normal error is amplified
                    // along their bisector. Still bound longitudinal ambiguity
                    // by the actually observed support, not by display distance.
                    float2 shift = p0 - point;
                    float agreement = math.max(math.abs(CrossAdaptive(shift, l1.direction)), math.abs(CrossAdaptive(shift, r1.direction)));
                    if (agreement > .2f || math.length(shift) > math.min(2, longer * step * .25f)) continue;
                    float cosine = math.length(l1.direction + r1.direction) * .5f;
                    float turn = CrossAdaptive(l1.direction, r1.direction);
                    // Reject smooth, locally straight fits; no artistic minimum angle.
                    if (math.dot(l1.direction, r1.direction) > .94f || math.abs(turn) < 1e-5f) continue;
                    int radius = gap + math.max(1, (int)Math.Ceiling(1 / step));
                    float2 left = l1.center + math.dot(samples[path.Sample(i - radius)] - l1.center, l1.direction) * l1.direction;
                    float2 right = r1.center + math.dot(samples[path.Sample(i + radius)] - r1.center, r1.direction) * r1.direction;
                    if (math.dot(point - left, l1.direction) <= .2f || math.dot(right - point, r1.direction) <= .2f) continue;
                    float residual = math.sqrt(l1.error + r1.error);
                    if (agreement + residual + .025f * gap - .005f * longer >= best.score) continue;
                    float error = 0;
                    var first = new FitSegment(left, point);
                    var second = new FitSegment(point, right);
                    for (int k = -radius; k <= radius && error <= .55f * .55f; k++)
                    {
                        float2 sample = samples[path.Sample(i + k)];
                        error = math.max(error, math.min(first.DistanceSq(sample), second.DistanceSq(sample)));
                    }
                    if (error > .55f * .55f) continue;
                    float capDistance = float.MaxValue;
                    for (int k = -gap; k < gap; k++)
                        capDistance = math.min(capDistance, SquaredSegmentDistance(point,
                            samples[path.Sample(i + k)], samples[path.Sample(i + k + 1)]));
                    float extrapolation = math.min(longer * step * .5f, .75f / math.max(.05f, cosine));
                    if (capDistance > extrapolation * extrapolation) continue;
                    // Among fits passing every acceptance check, longer observed
                    // walls reduce the directional bias of a short raster cap.
                    // Agreement and residual choose between equal supports.
                    float score = agreement + math.sqrt(error) + residual + .025f * gap - .005f * longer;
                    if (score >= best.score) continue;
                    best = new AdaptiveCorner { index = i, radius = radius, support = longer, point = point, left = left, right = right, score = score };
                }
                corners[index] = best.score < float.MaxValue ? best : default;
            }
        }

        static Rect64 CornerBounds(List<float2> raw, int first, int end, List<float2> fitted, int start)
        {
            // Include both unchanged anchors. Interpolated endpoints can differ
            // from the original segment after rounding to integer coordinates.
            float2 min = raw[(first + raw.Count - 1) % raw.Count], max = min;
            void Include(float2 p) { min = math.min(min, p); max = math.max(max, p); }
            for (int i = first; i <= end; i++) Include(raw[i % raw.Count]);
            for (int i = start; i < fitted.Count; i++) Include(fitted[i]);
            Point64 a = QuantizePoint(min), b = QuantizePoint(max);
            return new Rect64(a.X, a.Y, b.X, b.Y);
        }

        static List<float2> ApplyCorners(List<float2> raw, float[] arc, NativeArray<float2> samples, FitRange path,
            List<AdaptiveCorner> proposals, HashSet<int2> reliable, ContourIndex obstacles, List<Rect64> changes)
        {
            int count = path.count;
            float perimeter = arc[raw.Count], step = path.step;
            int Wrap(int i) => path.Sample(i) - path.start;
            float2 At(int i) => samples[path.Sample(i)];
            proposals.Sort((a, b) =>
            {
                int supportOrder = b.support.CompareTo(a.support);
                if (supportOrder != 0) return supportOrder;
                int order = a.score.CompareTo(b.score); return order != 0 ? order : a.index.CompareTo(b.index);
            });
            var edges = BoundsIndex.Edges(raw);
            var occupied = new bool[count];
            var selected = new List<AdaptiveCorner>();
            int comparisons = 2000000;
            foreach (var proposal in proposals)
            {
                if (comparisons <= 0) break;
                bool blocked = false;
                for (int k = -proposal.radius - 1; k <= proposal.radius + 1; k++) blocked |= occupied[Wrap(proposal.index + k)];
                if (blocked || !AdaptivePatchSafe(raw, edges, arc, perimeter, proposal, step, ref comparisons)) continue;
                if (!AdaptivePatchPreservesComponents(raw, arc, perimeter, proposal, step,
                    At(proposal.index - proposal.radius), At(proposal.index + proposal.radius), obstacles, ref comparisons)) continue;
                for (int k = -proposal.radius; k <= proposal.radius; k++) occupied[Wrap(proposal.index + k)] = true;
                selected.Add(proposal);
            }
            if (selected.Count == 0) return raw;
            // Begin at a gap so a replacement never straddles the traversal origin.
            int origin = 0;
            while (origin < count && occupied[origin]) origin++;
            if (origin == count) return raw;
            float startArc = origin * step;
            selected.Sort((a, b) => Wrap(a.index - origin).CompareTo(Wrap(b.index - origin)));
            var output = new List<float2>(raw.Count);
            int rawIndex = 0;
            while (rawIndex < raw.Count && arc[rawIndex] < startArc) rawIndex++;
            int cursor = rawIndex, firstChange = -1, previousEnd = -1;
            float RawArc(int k) => arc[k % raw.Count] + (k / raw.Count) * perimeter;
            foreach (var corner in selected)
            {
                float center = startArc + Wrap(corner.index - origin) * step;
                float from = center - corner.radius * step, to = center + corner.radius * step;
                while (cursor < rawIndex + raw.Count && RawArc(cursor) < from) output.Add(raw[cursor++ % raw.Count]);
                int first = cursor, start = output.Count;
                output.Add(At(corner.index - corner.radius));
                if (math.distancesq(output[output.Count - 1], corner.left) > 1e-10f) output.Add(corner.left);
                output.Add(corner.point); reliable.Add(CornerKey(corner.point));
                output.Add(corner.right);
                if (math.distancesq(corner.right, At(corner.index + corner.radius)) > 1e-10f) output.Add(At(corner.index + corner.radius));
                while (cursor < rawIndex + raw.Count && RawArc(cursor) <= to) cursor++;
                if (changes == null) continue;
                // Without a retained vertex between replacements their connecting
                // edge may leave both boxes. Fall back to checking the entire ring.
                if (first == previousEnd)
                {
                    changes.Clear();
                    changes = null;
                    continue;
                }
                if (firstChange < 0) firstChange = first;
                previousEnd = cursor;
                changes.Add(CornerBounds(raw, first, cursor, output, start));
            }
            if (firstChange + raw.Count <= previousEnd) changes?.Clear();
            while (cursor < rawIndex + raw.Count) output.Add(raw[cursor++ % raw.Count]);
            if (output.Count < 3 || SignedArea(output) * SignedArea(raw) <= 0) { reliable.Clear(); return raw; }
            return output;
        }

        // Same projection and rounding as SquaredSegmentDistance for every sample.
        readonly struct FitSegment
        {
            readonly float2 start, delta;
            readonly float length;
            public FitSegment(float2 a, float2 b)
            {
                start = a; delta = b - a; length = math.lengthsq(delta);
            }
            public float DistanceSq(float2 p)
            {
                float x = p.x - start.x, y = p.y - start.y;
                float t = length > 1e-12f ? math.saturate((x * delta.x + y * delta.y) / length) : 0;
                x -= t * delta.x;
                y -= t * delta.y;
                return x * x + y * y;
            }
        }

        static float CrossAdaptive(float2 a, float2 b) => a.x * b.y - a.y * b.x;
        static bool IntersectAdaptive(DistanceContourFit.Line a, DistanceContourFit.Line b, out float2 point)
        {
            float cross = CrossAdaptive(a.direction, b.direction);
            point = math.abs(cross) > 1e-5f ? a.center + CrossAdaptive(b.center - a.center, b.direction) / cross * a.direction : default;
            return math.abs(cross) > 1e-5f && math.all(math.isfinite(point));
        }

        static bool CrossesAdaptive(float2 a, float2 b, float2 c, float2 d)
        {
            if (math.any(math.max(a, b) < math.min(c, d)) || math.any(math.max(c, d) < math.min(a, b))) return false;
            return CrossAdaptive(b - a, c - a) * CrossAdaptive(b - a, d - a) < -1e-9f &&
                CrossAdaptive(d - c, a - c) * CrossAdaptive(d - c, b - c) < -1e-9f;
        }

        static bool AdaptivePatchSafe(List<float2> raw, BoundsIndex edges, float[] arc, float perimeter, AdaptiveCorner corner, float step, ref int comparisons)
        {
            float from = (corner.index - corner.radius) * step, to = (corner.index + corner.radius) * step;
            var query = edges.Overlaps(math.min(corner.left, math.min(corner.point, corner.right)),
                math.max(corner.left, math.max(corner.point, corner.right)));
            // Skipped edges still consume the original budget, including on early rejection.
            int previous = -1;
            while (query.Next(out int i))
            {
                comparisons -= i - previous;
                previous = i;
                if (comparisons < 0) return false;
                float start = arc[i];
                while (start < from - perimeter * .5f) start += perimeter;
                while (start > to + perimeter * .5f) start -= perimeter;
                float end = start + arc[i + 1] - arc[i];
                if (start <= to && end >= from) continue;
                float2 a = raw[i], b = raw[(i + 1) % raw.Count];
                if (CrossesAdaptive(corner.left, corner.point, a, b) || CrossesAdaptive(corner.point, corner.right, a, b)) return false;
            }
            comparisons -= raw.Count - previous - 1;
            return comparisons >= 0;
        }

        static bool AdaptivePatchPreservesComponents(List<float2> raw, float[] arc, float perimeter,
            AdaptiveCorner corner, float step, float2 start, float2 end, ContourIndex obstacles, ref int comparisons)
        {
            if (obstacles.paths.Count == 0) return true;
            // Trace the replaced raw arc, then the fitted arc in reverse. Only
            // this swept region can change another contour's ownership. Reject
            // its candidate before occupancy, not every fitted corner in the ring.
            float from = (corner.index - corner.radius) * step, to = (corner.index + corner.radius) * step;
            var patch = new List<float2> { start };
            int cycle = (int)Math.Floor(from / perimeter);
            int index = Array.BinarySearch(arc, from - cycle * perimeter);
            index = index < 0 ? ~index : index + 1;
            if (index >= raw.Count) { index = 0; cycle++; }
            while (arc[index] + cycle * perimeter < to)
            {
                if (--comparisons < 0) return false;
                patch.Add(raw[index]);
                if (++index == raw.Count) { index = 0; cycle++; }
            }
            patch.Add(end); patch.Add(corner.right); patch.Add(corner.point); patch.Add(corner.left);
            var swept = QuantizeContour(patch);
            Rect64 bounds = InternalClipper.GetBounds(swept);
            var sweptRing = new RingIndex(swept);
            var query = obstacles.Overlaps(bounds, bounds);
            int previous = -1;
            while (query.Next(out int i))
            {
                comparisons -= i - previous;
                previous = i;
                if (comparisons < 0) return false;
                var obstacle = obstacles.paths[i];
                Rect64 other = obstacles.bounds[i];
                if (other.right < bounds.left || other.left > bounds.right ||
                    other.bottom < bounds.top || other.top > bounds.bottom) continue;
                long work = 2L * swept.Count * obstacle.Count;
                if (work > comparisons) { comparisons = 0; return false; }
                comparisons -= (int)work;
                if (ContoursCross(swept, obstacle, bounds, other, ref sweptRing, ref obstacles.rings[i])) return false;
                var vertices = obstacles.rings[i].Query(bounds);
                while (vertices.Next(out int j))
                    if (sweptRing.Locate(obstacle[j]) != PointInPolygonResult.IsOutside) return false;
            }
            comparisons -= obstacles.paths.Count - previous - 1;
            return comparisons >= 0;
        }

        static List<float2> RoundUncertainCorners(List<float2> path, HashSet<int2> reliable)
        {
            float perimeter = 0;
            for (int i = 0; i < path.Count; i++) perimeter += math.distance(path[i], path[(i + 1) % path.Count]);
            // Match Simplify's tiny-ring protection: geometric caps would move
            // the original subpixel crossings even when topology is unchanged.
            // Unsupported endpoints already retain finite distance evaluation.
            if (perimeter < 4) return path;
            var result = new List<float2>(path.Count);
            BoundsIndex? edges = null;
            int comparisons = 2000000;
            for (int i = 0; i < path.Count; i++)
            {
                float2 p = path[i], a = path[(i + path.Count - 1) % path.Count], b = path[(i + 1) % path.Count];
                float2 incoming = math.normalizesafe(p - a), outgoing = math.normalizesafe(b - p);
                if (reliable.Contains(CornerKey(p)) || math.dot(incoming, outgoing) > .94f) { result.Add(p); continue; }
                // After union a subpixel island can be part of a large loop.
                // Preserve its short edges after the union's simplification pass.
                float shorter = math.min(math.distance(p, a), math.distance(p, b));
                if (shorter < 1) { result.Add(p); continue; }
                // Quadratic cap, tangent to both existing sides. Its maximum
                // displacement is <= .15px; it never extrapolates a new point.
                float trim = math.min(.3f, .24f * shorter);
                float2 start = p - incoming * trim, end = p + outgoing * trim;
                bool safe = true;
                edges ??= BoundsIndex.Edges(path);
                var query = edges.Value.Overlaps(math.min(start, end), math.max(start, end));
                int previous = -1;
                while (safe && query.Next(out int j))
                {
                    // No partial acceptance when topology validation runs out
                    // of work budget; finite original geometry is the fallback.
                    comparisons -= j - previous;
                    previous = j;
                    if (comparisons < 0) return path;
                    if (j == i || (j + 1) % path.Count == i) continue;
                    safe = !CrossesAdaptive(start, end, path[j], path[(j + 1) % path.Count]);
                }
                if (!safe) { result.Add(p); continue; }
                comparisons -= path.Count - previous - 1;
                if (comparisons < 0) return path;
                for (int k = 0; k <= 4; k++)
                {
                    float t = k * .25f;
                    result.Add((1 - t) * (1 - t) * start + 2 * t * (1 - t) * p + t * t * end);
                }
            }
            return edges.HasValue ? result : path;
        }
    }
}
