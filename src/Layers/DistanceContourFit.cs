using System;
using DCFApixels.WhimTex.ThirdParty.Clipper2Lib;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace DCFApixels.WhimTex
{
    // Per-construction work only. Nothing survives the owning contour's build.
    internal static class DistanceContourFit
    {
        internal struct Line
        {
            public float2 center, direction;
            public float error;
            public bool valid;
        }

        internal struct Proposal
        {
            public int index, gap;
            public float2 point;
            public Line left, right;
            public float score;
            public bool stableFlanks;
        }

        internal static Proposal[] Propose(float2[] samples, Line[] lines, List<int> candidates, int flank, float step, bool encloseCaps)
        {
            int n = samples.Length;
            bool[] required = null;
            int Wrap(int i) => (i % n + n) % n;
            foreach (int i in candidates)
                for (int gap = 1; gap * step <= 4; gap++)
                {
                    Line left = lines[Wrap(i - gap - flank)], right = lines[Wrap(i + gap)];
                    if (!left.valid || !right.valid || math.dot(left.direction, right.direction) >= -.8660254f) continue;
                    required ??= new bool[n];
                    required[Wrap(i - gap - 2 * flank)] = required[Wrap(i + gap)] = true;
                }
            Line[] extended = required != null ? Compute(samples, 2 * flank, required) : Array.Empty<Line>();
            using var points = new NativeArray<float2>(samples, Allocator.TempJob);
            using var fitted = new NativeArray<Line>(lines, Allocator.TempJob);
            using var longFitted = new NativeArray<Line>(extended, Allocator.TempJob);
            using var indices = new NativeArray<int>(candidates.ToArray(), Allocator.TempJob);
            using var output = new NativeArray<Proposal>(candidates.Count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using (DistanceFieldTiming.Measure("contour.fitProposalJobs"))
                new ProposalsJob { samples = points, lines = fitted, longLines = longFitted, indices = indices, output = output,
                    flank = flank, step = step, encloseCaps = encloseCaps }.Schedule(candidates.Count, 8).Complete();
            return output.ToArray();
        }

        internal struct Statistics
        {
            public float2 origin, center;
            public double xx, xy, yy;
        }

        internal static Line[] Compute(float2[] samples, int flank, bool[] required)
        {
            var result = new Line[samples.Length];
            int count = 0;
            for (int i = 0; i < required.Length; i++) if (required[i]) count++;
            if (count == 0) return result;
            using var points = new NativeArray<float2>(samples, Allocator.TempJob);
            using var starts = new NativeArray<int>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var statistics = new NativeArray<Statistics>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var writableStarts = starts;
            for (int i = 0, j = 0; i < required.Length; i++) if (required[i]) writableStarts[j++] = i;
            using (DistanceFieldTiming.Measure("contour.fitStatisticsJobs"))
                new StatisticsJob { samples = points, starts = starts, output = statistics, flank = flank }
                    .Schedule(count, 8).Complete();
            // Keep the original managed trig and residual arithmetic. Strict Burst
            // alone does not promise bit-identical Math trig/float-returning expressions.
            using var residualTiming = DistanceFieldTiming.Measure("contour.fitResiduals");
            for (int i = 0; i < count; i++)
                result[starts[i]] = Fit(samples, starts[i], flank, statistics[i], Direction(statistics[i]));
            return result;
        }

        // Both fitting paths deliberately use the same double-precision Math
        // calls outside Burst, including conversion of the results to float.
        internal static float2 Direction(Statistics s)
        {
            double angle = .5 * Math.Atan2(2 * s.xy, s.xx - s.yy);
            return new float2((float)Math.Cos(angle), (float)Math.Sin(angle));
        }

        internal static Line Fit(ReadOnlySpan<float2> samples, int first, int flank,
            Statistics s, float2 direction)
        {
            int windowCount = flank + 1;
            int n = samples.Length;
            if (math.dot(direction, samples[(first + flank) % n] - samples[first]) < 0) direction = -direction;
            float2 normal = new float2(-direction.y, direction.x);
            float error = 0;
            double squares = 0;
            for (int k = first; k <= first + flank; k++)
            {
                float e = math.abs(math.dot(samples[k % n] - s.origin - s.center, normal));
                error = math.max(error, e); squares += e * e;
            }
            return new Line { center = s.origin + s.center, direction = direction,
                error = (float)(squares / windowCount), valid = error <= .35f && squares / windowCount <= .025 };
        }

        internal static Statistics MeasureWindow(NativeArray<float2> samples, int offset, int n, int first, int flank)
        {
            int count = flank + 1;
            float2 origin = samples[offset + first];
            double x = 0, y = 0;
            for (int k = first; k <= first + flank; k++)
            {
                float2 p = samples[offset + k % n] - origin;
                x += p.x; y += p.y;
            }
            float2 center = new float2((float)(x / count), (float)(y / count));
            double xx = 0, xy = 0, yy = 0;
            for (int k = first; k <= first + flank; k++)
            {
                float2 p = samples[offset + k % n] - origin - center;
                xx += (double)p.x * p.x; xy += (double)p.x * p.y; yy += (double)p.y * p.y;
            }
            return new Statistics { origin = origin, center = center, xx = xx, xy = xy, yy = yy };
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct StatisticsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float2> samples;
            [ReadOnly] public NativeArray<int> starts;
            [WriteOnly] public NativeArray<Statistics> output;
            public int flank;
            public void Execute(int index)
            {
                output[index] = MeasureWindow(samples, 0, samples.Length, starts[index], flank);
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct ProposalsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float2> samples;
            [ReadOnly] public NativeArray<Line> lines;
            [ReadOnly] public NativeArray<Line> longLines;
            [ReadOnly] public NativeArray<int> indices;
            [WriteOnly] public NativeArray<Proposal> output;
            public int flank;
            public float step;
            public bool encloseCaps;
            int Wrap(int i) => (i % samples.Length + samples.Length) % samples.Length;
            float2 At(int i) => samples[Wrap(i)];
            // Retain the wider intermediate arithmetic of the original managed
            // float-returning helpers, then round at their return boundaries.
            static float Dot(float2 a, float2 b) => (float)((double)a.x * b.x + (double)a.y * b.y);
            static float Cross(float2 a, float2 b) => (float)((double)a.x * b.y - (double)a.y * b.x);
            static float SquaredDistance(float2 p, float2 a, float2 b)
            {
                float2 delta = b - a;
                float length = Dot(delta, delta);
                float t = length > 1e-12f ? math.saturate(Dot(p - a, delta) / length) : 0;
                float2 gap = p - a - t * delta;
                return Dot(gap, gap);
            }
            static float2 Project(float2 p, Line line) => line.center + Dot(p - line.center, line.direction) * line.direction;
            public void Execute(int slot)
            {
                int i = indices[slot];
                var best = new Proposal { score = float.MaxValue };
                const float normalBudget = .6f;
                for (int gap = 1; gap * step <= 4; gap++)
                {
                    Line left = lines[Wrap(i - gap - flank)], right = lines[Wrap(i + gap)];
                    if (!left.valid || !right.valid) continue;
                    int measuredFlank = flank;
                    if (longLines.Length > 0 && Dot(left.direction, right.direction) < -.8660254f)
                    {
                        Line longerLeft = longLines[Wrap(i - gap - 2 * flank)], longerRight = longLines[Wrap(i + gap)];
                        // Long, independently straight flanks reduce the angle bias
                        // of the few AA samples nearest a narrow raster cap.
                        if (longerLeft.valid && longerRight.valid && Dot(longerLeft.direction, longerRight.direction) < -.8660254f &&
                            Dot(left.direction, longerLeft.direction) > .995f && Dot(right.direction, longerRight.direction) > .995f)
                        { left = longerLeft; right = longerRight; measuredFlank *= 2; }
                    }
                    float dot = Dot(left.direction, right.direction), cross = Cross(left.direction, right.direction);
                    if (dot > .7071068f || math.abs(cross) < .05f) continue;
                    float2 point = left.center + Cross(right.center - left.center, right.direction) / cross * left.direction;
                    if (encloseCaps && measuredFlank > flank && cross > .05f)
                    {
                        // Validate finite replacement against an enclosing corner,
                        // not an unconstrained intersection behind a merged AA tip.
                        // Exact unsampled vertices are checked again by the caller.
                        float2 nl = new float2(left.direction.y,-left.direction.x), nr = new float2(right.direction.y,-right.direction.x);
                        float leftExcess = 0, rightExcess = 0;
                        for (int k=i-gap-measuredFlank;k<=i+gap+measuredFlank;k++)
                        {
                            leftExcess = math.max(leftExcess,Dot(At(k)-left.center,nl));
                            rightExcess = math.max(rightExcess,Dot(At(k)-right.center,nr));
                        }
                        left.center += leftExcess*nl; right.center += rightExcess*nr;
                        point = left.center+Cross(right.center-left.center,right.direction)/cross*left.direction;
                    }
                    if (Dot(point - At(i - gap), left.direction) < 0 || Dot(point - At(i + gap), right.direction) > 0) continue;
                    float cosine = (float)Math.Sqrt(math.max(.0001f, (float)((1.0 + dot) * .5f)));
                    float2 a = Project(At(i - gap - measuredFlank), left), b = Project(At(i + gap + measuredFlank), right);
                    float error = 0, capError = 0, tipDistance = float.MaxValue;
                    for (int k = i - gap - measuredFlank; k <= i + gap + measuredFlank; k++)
                    {
                        float deviation = math.min(SquaredDistance(At(k), a, point), SquaredDistance(At(k), point, b));
                        if (measuredFlank > flank && k >= i-gap && k <= i+gap) capError = math.max(capError,deviation);
                        else error = math.max(error,deviation);
                        if (k >= i - gap && k < i + gap)
                            tipDistance = math.min(tipDistance, SquaredDistance(point, At(k), At(k + 1)));
                    }
                    // Normal uncertainty is amplified along an acute bisector.
                    // Only independently straight extended flanks can justify
                    // more than the original local two-pixel allowance. A thin
                    // smooth cap can otherwise imitate an acute intersection.
                    float amplifiedUncertainty = normalBudget / cosine;
                    bool stableFlanks = measuredFlank > flank;
                    // The tiny AA cap can deviate by a half-pixel diagonal even
                    // when both extended sides are independently straight. This
                    // engineering allowance is cap-only: flank fits and their
                    // .6px envelope are unchanged; resolved facets stay guarded.
                    const float capBudget = .7071068f;
                    float amplifiedCap = capBudget / cosine;
                    float tipLimit = stableFlanks && amplifiedCap <= flank * step
                        ? flank * step : math.min(2, amplifiedUncertainty);
                    if (error > (double)normalBudget * normalBudget || capError > (double)capBudget * capBudget ||
                        tipDistance > (double)tipLimit * tipLimit) continue;
                    float score = (float)((double)left.error + right.error + (double).001f * gap + (double).01f * math.max(error,capError));
                    if (stableFlanks && !best.stableFlanks || stableFlanks == best.stableFlanks && score < best.score)
                        best = new Proposal { index = i, gap = gap, point = point,
                            left = left, right = right, score = score, stableFlanks = stableFlanks };
                }
                output[slot] = best;
            }
        }
    }

    internal static partial class ArtisticDistanceField
    {
        static List<float2> Simplify(List<float2> points, bool closed, DistanceMetric metric,
            bool recoverCorners = true, float tolerance = .25f)
        {
            if (points.Count < 4) return points;
            if (closed)
            {
                float perimeter = 0;
                for (int i = 0; i < points.Count; i++) perimeter += math.distance(points[i], points[(i + 1) % points.Count]);
                // Do not spend a fixed simplification budget on an entire tiny island.
                // Even a small lost cap can move a positive sample onto the boundary.
                if (perimeter < 4) return points;
            }
            List<float2> original = points;
            if (closed && recoverCorners && metric != DistanceMetric.EuclideanAntialiased)
                points = RecoverCorners(points);
            var ordered = new float2[points.Count + (closed ? 1 : 0)];
            points.CopyTo(ordered);
            if (closed) ordered[points.Count] = points[0];
            var keep = new byte[ordered.Length];
            SelectVertices(ordered, keep, new int2[ordered.Length], tolerance);
            return CollectVertices(original, points, keep, closed);
        }

        static List<List<float2>> FitContours(List<List<float2>> contours, DistanceMetric metric, bool encloseCaps = false)
        {
            var holes = new List<Path64>();
            foreach (var path in contours)
                if (SignedArea(path) < 0) holes.Add(QuantizeContour(path));
            if (holes.Count > 0)
            {
                var outer = new List<Path64>();
                foreach (var path in contours)
                    if (SignedArea(path) > 0) outer.Add(QuantizeContour(path));
                // A negative ring outside every filled outline is a separate
                // component under NonZero union, not an enclosed hole. Raster
                // saddle/tip tracing can give such a component either winding.
                holes.RemoveAll(hole => !outer.Exists(path =>
                    InternalClipper.PointInPolygon(hole[0], path) != PointInPolygonResult.IsOutside));
            }
            var result = new List<List<float2>>(contours.Count);
            foreach (var path in contours)
            {
                if (encloseCaps && SignedArea(path) <= 0) { result.Add(path); continue; }
                if (holes.Count == 0 && !encloseCaps) { result.Add(Simplify(path, true, metric)); continue; }
                var protectedHoles = new List<Path64>(holes.Count);
                var own = QuantizeContour(path);
                foreach (var hole in holes)
                {
                    bool same = hole.Count == own.Count;
                    for (int i = 0; same && i < hole.Count; i++) same = hole[i] == own[i];
                    if (!same) protectedHoles.Add(hole);
                }
                var recovered = metric != DistanceMetric.EuclideanAntialiased
                    ? RecoverCorners(path, protectedHoles, encloseCaps) : path;
                if (protectedHoles.Count > 0 && !ReferenceEquals(path, recovered) && !FittingPreservesHoles(path, recovered, protectedHoles)) recovered = path;
                var fitted = encloseCaps ? recovered : Simplify(recovered, true, metric, false);
                // An enclosing fitted tip must not sweep across an independent
                // hole before the region union. Cleanup after union is too late.
                if (protectedHoles.Count > 0 && !FittingPreservesHoles(path, fitted, protectedHoles)) fitted = recovered;
                result.Add(fitted);
            }
            return result;
        }

        // Fit the raw isocontour, before RDP chooses individual edges. Arc-length
        // weighting and orthogonal least squares avoid grid-axis and short-edge bias.
        // The budgets describe raster uncertainty, not a promise to recover vectors.
        static List<float2> RecoverCorners(List<float2> raw, List<Path64> holes = null, bool encloseCaps = false)
        {
            using var timing = DistanceFieldTiming.Measure("contour.cornerFit");
            const float spacing = .5f, support = 8f;
            float perimeter = 0;
            var arc = new float[raw.Count + 1];
            for (int i = 0; i < raw.Count; i++) arc[i + 1] = perimeter += math.distance(raw[i], raw[(i + 1) % raw.Count]);
            if (perimeter < support * 4) return raw;
            int n = (int)Math.Ceiling(perimeter / spacing);
            float step = perimeter / n;
            var samples = new float2[n];
            int segment = 0;
            for (int i = 0; i < n; i++)
            {
                float s = i * step;
                while (segment + 1 < raw.Count && arc[segment + 1] < s) segment++;
                samples[i] = math.lerp(raw[segment], raw[(segment + 1) % raw.Count],
                    (s - arc[segment]) / (arc[segment + 1] - arc[segment]));
            }
            float2 At(int i) => samples[(i % n + n) % n];
            float2 Project(float2 p, DistanceContourFit.Line line) => line.center + math.dot(p - line.center, line.direction) * line.direction;
            int flank = (int)Math.Ceiling(support / step);
            var candidates = new List<int>();
            bool[] required = null;
            for (int i = 0; i < n; i++)
            {
                // Cheap curvature gate before repeated fits. A smooth arc's two
                // nearby chords cannot establish a hard turn supported by both flanks.
                float2 incoming = math.normalizesafe(At(i) - At(i - flank));
                float2 outgoing = math.normalizesafe(At(i + flank) - At(i));
                if (math.dot(incoming, outgoing) > .8f) continue;
                candidates.Add(i);
                required ??= new bool[n];
                for (int gap = 1; gap * step <= 4; gap++)
                {
                    required[((i - gap - flank) % n + n) % n] = true;
                    required[(i + gap) % n] = true;
                }
            }
            if (candidates.Count == 0) return raw;
            var fitted = DistanceContourFit.Compute(samples, flank, required);
            var proposals = new List<DistanceContourFit.Proposal>();
            foreach (var candidate in DistanceContourFit.Propose(samples, fitted, candidates, flank, step, encloseCaps))
            {
                if (candidate.score >= float.MaxValue) continue;
                var corner = candidate;
                if (encloseCaps)
                {
                    float Cross(float2 a,float2 b) => a.x*b.y-a.y*b.x;
                    float cross = Cross(corner.left.direction,corner.right.direction);
                    if (!corner.stableFlanks || cross <= .05f) continue;
                    int start=corner.index-corner.gap-flank, end=corner.index+corner.gap+flank;
                    float from=start*step,to=end*step;
                    var exact = new List<float2> { At(start) };
                    var positions = new List<float> { from };
                    int cycle=(int)Math.Floor(from/perimeter), index=Array.BinarySearch(arc,from-cycle*perimeter);
                    index=index<0?~index:index+1;
                    if(index>=raw.Count){index=0;cycle++;}
                    while(arc[index]+cycle*perimeter<to)
                    {
                        exact.Add(raw[index]);positions.Add(arc[index]+cycle*perimeter);
                        if(++index==raw.Count){index=0;cycle++;}
                    }
                    exact.Add(At(end));positions.Add(to);
                    float2 nl=new float2(corner.left.direction.y,-corner.left.direction.x),nr=new float2(corner.right.direction.y,-corner.right.direction.x);
                    float leftExcess=0,rightExcess=0;
                    foreach(float2 p in exact)
                    {
                        leftExcess=math.max(leftExcess,math.dot(p-corner.left.center,nl));
                        rightExcess=math.max(rightExcess,math.dot(p-corner.right.center,nr));
                    }
                    // Use actual unsampled union vertices, not only arc samples.
                    // Shift supported convex walls outward minimally; never shave
                    // a covered AA fragment to obtain a cleaner offset join.
                    corner.left.center += leftExcess*nl; corner.right.center += rightExcess*nr;
                    corner.point=corner.left.center+Cross(corner.right.center-corner.left.center,corner.right.direction)/cross*corner.left.direction;
                    float2 a=Project(At(start),corner.left),b=Project(At(end),corner.right);
                    bool valid=true;
                    for(int k=0;k<exact.Count;k++)
                    {
                        float budget=positions[k]>=(corner.index-corner.gap)*step&&positions[k]<=(corner.index+corner.gap)*step ? .7071068f : .6f;
                        if(math.min(SquaredSegmentDistance(exact[k],a,corner.point),SquaredSegmentDistance(exact[k],corner.point,b))>budget*budget) valid=false;
                    }
                    float tipDistance=float.MaxValue;
                    for(int k=corner.index-corner.gap;k<corner.index+corner.gap;k++)
                        tipDistance=math.min(tipDistance,SquaredSegmentDistance(corner.point,At(k),At(k+1)));
                    if(!valid||tipDistance>flank*step*flank*step) continue;
                }
                proposals.Add(corner);
            }
            proposals.Sort((a, b) => {
                int supportOrder = b.stableFlanks.CompareTo(a.stableFlanks);
                if (supportOrder != 0) return supportOrder;
                int order = a.score.CompareTo(b.score); return order != 0 ? order : a.index.CompareTo(b.index);
            });
            var selected = new List<DistanceContourFit.Proposal>();
            var occupied = new bool[n];
            foreach (DistanceContourFit.Proposal proposal in proposals)
            {
                DistanceContourFit.Proposal candidate = proposal;
                bool overlap = false;
                for (int k = -candidate.gap; k <= candidate.gap; k++) overlap |= occupied[(candidate.index + k + n) % n];
                if (overlap) continue;
                if (holes != null && holes.Count > 0)
                {
                    int start = candidate.index - candidate.gap - flank, end = candidate.index + candidate.gap + flank;
                    var patch = new List<float2> { At(start) };
                    float from = start * step, to = end * step;
                    int cycle = (int)Math.Floor(from / perimeter);
                    int index = Array.BinarySearch(arc, from - cycle * perimeter);
                    index = index < 0 ? ~index : index + 1;
                    if (index >= raw.Count) { index = 0; cycle++; }
                    while (arc[index] + cycle * perimeter < to)
                    {
                        patch.Add(raw[index]);
                        if (++index == raw.Count) { index = 0; cycle++; }
                    }
                    patch.Add(At(end));
                    int rawCount = patch.Count;
                    void UpdatePatch()
                    {
                        if (patch.Count > rawCount) patch.RemoveRange(rawCount,patch.Count-rawCount);
                        patch.Add(Project(At(end),candidate.right)); patch.Add(candidate.point);
                        patch.Add(Project(At(start),candidate.left));
                    }
                    UpdatePatch();
                    // The local swept region must not contain or touch another
                    // hole. Reject this corner only, not unrelated fitted tips.
                    var swept = QuantizeContour(patch);
                    Rect64 bounds = InternalClipper.GetBounds(swept);
                    var conflicts = new List<Path64>();
                    foreach (var hole in holes)
                    {
                        Rect64 holeBounds = InternalClipper.GetBounds(hole);
                        if (holeBounds.right < bounds.left || holeBounds.left > bounds.right ||
                            holeBounds.bottom < bounds.top || holeBounds.top > bounds.bottom) continue;
                        bool touches = ContoursCross(swept,hole);
                        foreach (Point64 p in hole)
                            touches |= InternalClipper.PointInPolygon(p,swept) != PointInPolygonResult.IsOutside;
                        if (touches) conflicts.Add(hole);
                    }
                    overlap = conflicts.Count > 0;
                    float cross = candidate.left.direction.x*candidate.right.direction.y-candidate.left.direction.y*candidate.right.direction.x;
                    if (overlap && cross < -.05f && SignedArea(raw) > 0)
                    {
                        // A supported concave corner need not become a raster cap
                        // merely because its unconstrained walls cut a nearby hole.
                        // Move the cheaper wall outward, within the same .6px
                        // envelope, to keep the entire hole on its filled side.
                        var original = QuantizeContour(raw);
                        bool valid = true;
                        foreach (var hole in conflicts)
                        {
                            float2 nl = new float2(candidate.left.direction.y,-candidate.left.direction.x);
                            float2 nr = new float2(candidate.right.direction.y,-candidate.right.direction.x);
                            float left = float.MinValue, right = float.MinValue;
                            foreach (Point64 p in hole)
                            {
                                if (InternalClipper.PointInPolygon(p,original) != PointInPolygonResult.IsInside) valid = false;
                                float2 q = new float2((float)(p.X*.000001),(float)(p.Y*.000001));
                                left = math.max(left,math.dot(q-candidate.left.center,nl));
                                right = math.max(right,math.dot(q-candidate.right.center,nr));
                            }
                            const float clearance = .001f;
                            if (left <= right) candidate.left.center += math.max(0,left+clearance)*nl;
                            else candidate.right.center += math.max(0,right+clearance)*nr;
                        }
                        candidate.point = candidate.left.center +
                            ((candidate.right.center.x-candidate.left.center.x)*candidate.right.direction.y-
                             (candidate.right.center.y-candidate.left.center.y)*candidate.right.direction.x)/cross*candidate.left.direction;
                        float2 a = Project(At(start),candidate.left), b = Project(At(end),candidate.right);
                        for (int k=0;k<rawCount;k++)
                            if (math.min(SquaredSegmentDistance(patch[k],a,candidate.point),SquaredSegmentDistance(patch[k],candidate.point,b)) > .6f*.6f) valid = false;
                        float cosine = math.sqrt(math.max(.0001f,(1+math.dot(candidate.left.direction,candidate.right.direction))*.5f));
                        float tipLimit = candidate.stableFlanks && .7071068f/cosine <= flank*step ? flank*step : math.min(2,.6f/cosine);
                        float tipDistance = float.MaxValue;
                        for (int k=candidate.index-candidate.gap;k<candidate.index+candidate.gap;k++)
                            tipDistance = math.min(tipDistance,SquaredSegmentDistance(candidate.point,At(k),At(k+1)));
                        if (tipDistance > tipLimit*tipLimit) valid = false;
                        if (valid)
                        {
                            UpdatePatch(); swept = QuantizeContour(patch);
                            overlap = false;
                            foreach (var hole in holes)
                            {
                                foreach (Point64 p in hole)
                                    overlap |= InternalClipper.PointInPolygon(p,swept) != PointInPolygonResult.IsOutside;
                                overlap |= ContoursCross(swept,hole);
                            }
                        }
                    }
                    if (overlap) continue;
                }
                selected.Add(candidate);
                for (int k = -candidate.gap - 2; k <= candidate.gap + 2; k++) occupied[(candidate.index + k + n) % n] = true;
            }
            if (selected.Count == 0) return raw;
            selected.Sort((a, b) => a.index.CompareTo(b.index));
            var result = new List<float2>();
            for (int c = 0; c < selected.Count; c++)
            {
                DistanceContourFit.Proposal current = selected[c], next = selected[(c + 1) % selected.Count], previous = selected[(c + selected.Count - 1) % selected.Count];
                int before = (current.index - previous.index + n) % n, after = (next.index - current.index + n) % n;
                if (selected.Count == 1) before = after = n;
                int start = current.index - Math.Min(current.gap + flank, before / 2);
                int end = current.index + Math.Min(current.gap + flank, after / 2);
                result.Add(Project(At(start), current.left)); result.Add(current.point); result.Add(Project(At(end), current.right));
                int nextStart = next.index + (c + 1 == selected.Count ? n : 0) - Math.Min(next.gap + flank, after / 2);
                // Preserve unsampled details outside fitted regions. Resampling is
                // only a weighting device; it must not replace the remaining contour.
                float from = end * step, to = nextStart * step;
                int cycle = (int)Math.Floor(from / perimeter);
                int index = Array.BinarySearch(arc, from - cycle * perimeter);
                index = index < 0 ? ~index : index + 1;
                if (index >= raw.Count) { index = 0; cycle++; }
                while (arc[index] + cycle * perimeter < to)
                {
                    result.Add(raw[index]);
                    if (++index == raw.Count) { index = 0; cycle++; }
                }
            }
            return result;
        }

        static float SquaredSegmentDistance(float2 p, float2 a, float2 b)
        {
            float2 delta = b - a;
            float length = math.lengthsq(delta);
            float t = length > 1e-12f ? math.saturate(math.dot(p - a, delta) / length) : 0;
            return math.lengthsq(p - a - t * delta);
        }
    }
}
