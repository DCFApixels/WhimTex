using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // All modes use the same subpixel contour. Joins change offset geometry, not coverage.
    internal static partial class ArtisticDistanceField
    {
        internal const float EmptyDistance = 1e10f;
        const int UnresolvedContour = 8;
        const int NoStartExtension = 16, NoEndExtension = 32;
        const float RasterMiterLimit = 4;
        const float TexelDiagonal = 1.41421356f;

        internal static bool UnrestrictedCorners(DistanceMetric metric) =>
            metric == DistanceMetric.Sharp || metric == DistanceMetric.MTSDF;

        internal struct Feature
        {
            public float2 a, b, previousDirection, nextDirection;
            public int color;
            public int vertex;
            public float2 Minimum => math.min(a, b);
            public float2 Maximum => math.max(a, b);
        }

        internal struct Node
        {
            public float2 minimum, maximum;
            public int start, count, right;
            public float lowerScale;
            // Local MTSDF trees keep the channel mask in the unused index.
            // Cache relocation adjusts only the other index (branch right or leaf start).
            public int ChannelMask
            {
                get => count == 0 ? start : right;
                set { if (count == 0) start = value; else right = value; }
            }
            // Only in the top-level root list. A group precedes all its children.
            public int GroupSize => count < 0 ? -count : 0;
            public float2 Gap(float2 min, float2 max) => math.max(math.max(minimum - max, min - maximum), 0);
        }

        internal struct CornerParameters
        {
            public float2 incoming, outgoing, normal1, normal2, bisector;
            public float cosine, miterRatio;
            public int valid, inside;
        }

        internal struct SegmentParameters
        {
            public float2 delta, direction, turns, cosines;
            public float lengthSquared;
        }

        internal sealed class Geometry : IDisposable
        {
            public SharpJoinMap joins;
            public ContourCache history;
            public int spatialTree;
            public NativeArray<Feature> features;
            public NativeArray<Node> nodes;
            public NativeArray<int> roots;
            public NativeArray<float> rootCosines;
            public NativeArray<byte> signChanges;
            public NativeArray<int2> cornerIndices;
            public NativeArray<CornerParameters> corners;
            public NativeArray<SegmentParameters> segments;
            public void Dispose()
            {
                if (features.IsCreated) features.Dispose();
                if (nodes.IsCreated) nodes.Dispose();
                if (roots.IsCreated) roots.Dispose();
                if (rootCosines.IsCreated) rootCosines.Dispose();
                if (signChanges.IsCreated) signChanges.Dispose();
                if (cornerIndices.IsCreated) cornerIndices.Dispose();
                if (corners.IsCreated) corners.Dispose();
                if (segments.IsCreated) segments.Dispose();
            }
        }

        public static void Compute(NativeArray<Color32> input, NativeArray<float> output,
            int width, int height, byte threshold, int channel, DistanceMetric metric, float miterLimit,
            float contourMergeDistance = 0, SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted,
            SharpJoinMap joins = null, ContourCache history = null)
        {
            if (metric == DistanceMetric.MTSDF)
            {
                using var field = new NativeArray<float4>(output.Length,Allocator.TempJob);
                ComputeMultiChannel(input,field,width,height,threshold,channel,contourMergeDistance,sharpMode,history);
                CopyMedian(field, output);
                return;
            }
            using var geometry = BuildGeometry(input, width, height, threshold, channel, metric, contourMergeDistance, sharpMode, joins, history);
            using var timing = DistanceFieldTiming.Measure("distance.jobs");
            if (metric == DistanceMetric.Bevel || metric == DistanceMetric.Diamond || metric == DistanceMetric.Square)
            {
                new SimpleMetricJob { input = input, output = output, features = geometry.features,
                    nodes = geometry.nodes, width = width,
                    threshold = threshold, channel = channel, metric = metric }
                    .Schedule(output.Length, 64).Complete();
                return;
            }
            float minimumCosine = 1;
            foreach (var corner in geometry.corners)
                if (corner.valid != 0) minimumCosine = math.min(minimumCosine, corner.cosine);
            new SharpJob { input = input, output = output, features = geometry.features,
                nodes = geometry.nodes, roots = geometry.roots,
                signChanges = geometry.signChanges,
                cornerIndices = geometry.cornerIndices, corners = geometry.corners,
                width = width, threshold = threshold, channel = channel,
                height = height, spatialTree = geometry.spatialTree,
                minimumCosine = minimumCosine, unrestricted = sharpMode == SharpDistanceMode.Unrestricted,
                miterLimit = math.max(1, miterLimit) }.Schedule(TileCount(width, height), 1).Complete();
        }

        public static void ComputeMultiChannel(NativeArray<Color32> input, NativeArray<float4> output,
            int width, int height, byte threshold, int channel, float contourMergeDistance = 0,
            SharpDistanceMode sharpMode = SharpDistanceMode.Unrestricted, ContourCache history = null)
        {
            using var geometry = BuildGeometry(input, width, height, threshold, channel, DistanceMetric.MTSDF, contourMergeDistance, sharpMode, null, history);
            using (DistanceFieldTiming.Measure("distance.jobs"))
                new MultiJob { input = input, output = output, features = geometry.features,
                    segments = geometry.segments, height = height, spatialTree = geometry.spatialTree,
                    nodes = geometry.nodes, roots = geometry.roots, rootCosines = geometry.rootCosines,
                    signChanges = geometry.signChanges,
                    width = width, threshold = threshold, channel = channel, unrestricted = sharpMode == SharpDistanceMode.Unrestricted
                }.Schedule(TileCount(width, height), 1).Complete();
            if (sharpMode == SharpDistanceMode.GuardedSharp)
            {
                using (DistanceFieldTiming.Measure("mtsdf.correct"))
                    CorrectMtsdfQuality(output, geometry, width, height);
            }
        }

        static Geometry BuildGeometry(NativeArray<Color32> input, int width, int height, byte threshold, int channel,
            DistanceMetric metric, float contourMergeDistance, SharpDistanceMode sharpMode, SharpJoinMap joins, ContourCache history)
        {
            const Allocator allocator = Allocator.TempJob;
            bool adaptiveSharp = UnrestrictedCorners(metric);
            bool unrestricted = adaptiveSharp && sharpMode == SharpDistanceMode.Unrestricted;
            var reliableSharp = adaptiveSharp ? new HashSet<int2>() : null;
            using var timing = DistanceFieldTiming.Measure("geometry.total");
            var features = new List<Feature>();
            var paths = adaptiveSharp ? new List<(List<float2> points, bool closed)>() : null;
            int firstFitted = int.MaxValue;
            var fittedContours = TraceContours(input, width, height, threshold, channel, metric, history,
                features, paths, out bool useAdaptiveSharp);

            // Fitting separate raster components can make their reconstructed regions
            // overlap. Only the boundary of the filled union may generate joins.
            byte[] signChanges = null;
            using (DistanceFieldTiming.Measure("contour.normalizeFeatures"))
            {
                var normalizedContours = useAdaptiveSharp && history != null
                    ? NormalizeIncremental(fittedContours, history, ref history.beforeFit)
                    : NormalizeContours(fittedContours);
                if (!adaptiveSharp && normalizedContours.Count < fittedContours.Count && metric != DistanceMetric.EuclideanAntialiased)
                {
                    // Merging a detached AA tip can leave a tiny cap between its
                    // supported flanks. Stabilize that joined boundary once, with
                    // convex cap enclosure rather than erasing covered samples.
                    normalizedContours = NormalizeContours(FitContours(normalizedContours, metric, true));
                }
                if (contourMergeDistance > 0 && adaptiveSharp)
                {
                    // Only an explicit merge edits coverage. Fitting the flanks of a
                    // corner can move a threshold sample across the line by a fraction of a pixel.
                    var beforeMerge = normalizedContours;
                    normalizedContours = MergeCloseVerticesPhysical(normalizedContours, contourMergeDistance);
                    if (useAdaptiveSharp && beforeMerge != normalizedContours)
                        signChanges = ReconstructedSignChanges(beforeMerge, normalizedContours, width, height);
                }
                if (useAdaptiveSharp)
                {
                    firstFitted = paths.Count;
                    normalizedContours = FitSharpContours(normalizedContours, reliableSharp, history);
                }
                foreach (var path in normalizedContours)
                    if (adaptiveSharp) paths.Add((path, true));
                    else AddSimpleFeatures(path, true, metric, features);
            }
            using var uploadTiming = DistanceFieldTiming.Measure("geometry.bvhUpload");
            var result = new Geometry { spatialTree = -1, joins = joins, history = history };
            try
            {
                var nodes = new List<Node>();
                var roots = new List<int>(); var cosines = new List<float>();
                if (adaptiveSharp)
                {
                    BuildContourTrees(result, features, paths, firstFitted, reliableSharp,
                        metric == DistanceMetric.MTSDF, unrestricted, nodes, roots, cosines);
                    int count = roots.Count;
                    if (count >= 8) GroupRoots(nodes, ref roots, ref cosines);
                    if (metric == DistanceMetric.MTSDF || unrestricted)
                        result.spatialTree = BuildSpatialTree(nodes, roots, cosines, count);
                }
                else
                {
                    var array = features.ToArray();
                    if (array.Length > 0) BuildTree(array, 0, array.Length, nodes);
                    result.features = new NativeArray<Feature>(array, allocator);
                }
                result.nodes = new NativeArray<Node>(nodes.ToArray(), allocator);
                result.roots = new NativeArray<int>(roots.ToArray(), allocator);
                result.rootCosines = new NativeArray<float>(cosines.ToArray(), allocator);
                result.signChanges = signChanges != null
                    ? new NativeArray<byte>(signChanges, allocator)
                    : new NativeArray<byte>(0, allocator);
                PrepareCornerParameters(result.features, metric == DistanceMetric.Sharp,
                    allocator, out result.cornerIndices, out result.corners);
                result.segments = new NativeArray<SegmentParameters>(metric == DistanceMetric.MTSDF ? result.features.Length : 0,
                    allocator, NativeArrayOptions.UninitializedMemory);
                if (result.segments.Length > 0)
                    new SegmentParametersJob { features = result.features, output = result.segments }.Schedule(result.segments.Length, 64).Complete();
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        static void AddSimpleFeatures(List<float2> path, bool closed, DistanceMetric metric, List<Feature> features)
        {
            int n = path.Count, edgeCount = closed ? n : n - 1;
            float perimeter = 0;
            for (int i = 0; i < edgeCount; i++) perimeter += math.distance(path[i], path[(i + 1) % n]);
            bool unresolved = closed && perimeter < 4;
            for (int i = 0; i < edgeCount; i++)
            {
                int j = (i + 1) % n;
                float2 direction = math.normalizesafe(path[j] - path[i]);
                if (math.lengthsq(direction) < .5f) continue;
                float2 previous = i > 0 || closed ? math.normalizesafe(path[i] - path[(i + n - 1) % n]) : direction;
                float2 next = j + 1 < n || closed ? math.normalizesafe(path[(j + 1) % n] - path[j]) : direction;
                features.Add(new Feature { a = path[i], b = path[j], previousDirection = previous, nextDirection = next,
                    color = unresolved ? 7 | UnresolvedContour : 7 });
                if (metric == DistanceMetric.Bevel)
                    features.Add(new Feature { a = path[i], b = path[i], previousDirection = previous, nextDirection = direction,
                        color = unresolved ? UnresolvedContour : 0, vertex = !closed && i == 0 ? 2 : 1 });
            }
            if (!closed && metric == DistanceMetric.Bevel)
            {
                float2 direction = math.normalizesafe(path[n - 1] - path[n - 2]);
                features.Add(new Feature { a = path[n - 1], b = path[n - 1], previousDirection = direction, nextDirection = direction, vertex = 3 });
            }
        }

        internal static float Median(float3 v) => math.max(math.min(v.x, v.y), math.min(math.max(v.x, v.y), v.z));

        internal static void CopyMedian(NativeArray<float4> field, NativeArray<float> output) =>
            new MedianJob { field = field, output = output }.Schedule(output.Length, 128).Complete();

        [BurstCompile]
        struct MedianJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float4> field;
            [WriteOnly] public NativeArray<float> output;
            public void Execute(int index) => output[index]=Median(field[index].xyz);
        }

        // Constant metric call sites let Burst eliminate multi-channel/corner-only
        // branches without changing the shared evaluator's arithmetic or traversal.
        [BurstCompile]
        struct SimpleMetricJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Color32> input;
            [ReadOnly] public NativeArray<Feature> features;
            [ReadOnly] public NativeArray<Node> nodes;
            [WriteOnly] public NativeArray<float> output;
            public int width, channel;
            public byte threshold;
            public DistanceMetric metric;
            public void Execute(int index)
            {
                bool inside = DistanceFieldSource.IsObject(input[index], channel, threshold);
                float2 point = new float2(index % width, index / width);
                output[index] = metric == DistanceMetric.Bevel
                    ? Evaluate(point, features, nodes, DistanceMetric.Bevel, inside).x
                    : metric == DistanceMetric.Diamond
                        ? Evaluate(point, features, nodes, DistanceMetric.Diamond, inside).x
                        : Evaluate(point, features, nodes, DistanceMetric.Square, inside).x;
            }
        }

        [BurstCompile]
        struct SharpJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Color32> input;
            [ReadOnly] public NativeArray<byte> signChanges;
            [ReadOnly] public NativeArray<Feature> features;
            [ReadOnly] public NativeArray<Node> nodes;
            [ReadOnly] public NativeArray<int> roots;
            [ReadOnly] public NativeArray<int2> cornerIndices;
            [ReadOnly] public NativeArray<CornerParameters> corners;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float> output;
            public int width, height, channel, spatialTree;
            public byte threshold;
            public float miterLimit;
            public float minimumCosine;
            public bool unrestricted;
            public void Execute(int tile)
            {
                var slots = new FixedList512Bytes<int>();
                SelectRoots(tile, width, height, nodes, spatialTree, roots, features, out int2 min, out int2 end, ref slots);
                // Each scheduled tile owns a disjoint rectangle of the output.
                for (int y = min.y; y < end.y; y++)
                for (int x = min.x; x < end.x; x++)
                {
                    int index = y * width + x;
                    bool inside = DistanceFieldSource.IsObject(input[index], channel, threshold);
                    if (signChanges.Length > 0 && signChanges[index] != 0) inside = !inside;
                    float2 point = new float2(x, y);
                    // Keep both calls constant so Burst can drop the unused traversal and projection rules.
                    float distance = unrestricted
                        ? EvaluateSharp(point, features, nodes, roots, cornerIndices, corners, inside, minimumCosine, miterLimit, true, ref slots)
                        : EvaluateSharp(point, features, nodes, roots, cornerIndices, corners, inside, minimumCosine, miterLimit, false, ref slots);
                    output[index] = (inside ? -1 : 1) * distance;
                }
            }
        }

        [BurstCompile]
        struct MultiJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Color32> input;
            [ReadOnly] public NativeArray<byte> signChanges;
            [ReadOnly] public NativeArray<Feature> features;
            [ReadOnly] public NativeArray<SegmentParameters> segments;
            [ReadOnly] public NativeArray<Node> nodes;
            [ReadOnly] public NativeArray<int> roots;
            [ReadOnly] public NativeArray<float> rootCosines;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float4> output;
            public int width, height, channel, spatialTree;
            public byte threshold;
            public bool unrestricted;
            public void Execute(int tile)
            {
                var slots = new FixedList512Bytes<int>();
                SelectRoots(tile, width, height, nodes, spatialTree, roots, features, out int2 min, out int2 end, ref slots);
                // Each scheduled tile owns a disjoint rectangle of the output.
                for (int y = min.y; y < end.y; y++)
                for (int x = min.x; x < end.x; x++)
                {
                    int index = y * width + x;
                    bool inside = DistanceFieldSource.IsObject(input[index], channel, threshold);
                    if (signChanges.Length > 0 && signChanges[index] != 0) inside = !inside;
                    output[index] = EvaluateContours(new float2(x, y), features, nodes,
                        roots, rootCosines, inside, unrestricted, segments, ref slots);
                }
            }
        }

        static float4 EvaluateContours(float2 p, NativeArray<Feature> features, NativeArray<Node> nodes,
            NativeArray<int> roots, NativeArray<float> cosines, bool inside, bool unrestricted,
            NativeArray<SegmentParameters> segments, ref FixedList512Bytes<int> slots)
        {
            float sign = inside ? -1 : 1;
            float4 best = new float4(sign * EmptyDistance);
            float bestScalar = EmptyDistance, trueDistance = EmptyDistance;
            int count = slots.Length == 0 ? roots.Length : slots.Length;
            for (int k = 0; k < count; k++)
            {
                int i = slots.Length == 0 ? k : slots[k];
                Node node = nodes[roots[i]];
                float bound = math.length(node.Gap(p, p));
                if (bound > trueDistance && bound * cosines[i] > bestScalar) { k += node.GroupSize; continue; }
                if (node.GroupSize != 0) continue;
                // Keep a contour's color channels together. Mixing channels of unrelated
                // contours before resolving the median makes their Voronoi switch pop.
                float4 value = Evaluate(p, features, nodes, DistanceMetric.MTSDF, inside, roots[i], unrestricted, segments);
                trueDistance = math.min(trueDistance, math.abs(value.w));
                float scalar = math.abs(Median(value.xyz));
                if (scalar < bestScalar) { bestScalar = scalar; best = value; }
            }
            best.w = sign * trueDistance;
            return best;
        }

        static float4 Evaluate(float2 p, NativeArray<Feature> features, NativeArray<Node> nodes,
            DistanceMetric metric, bool inside, int root = 0, bool unrestricted = true,
            NativeArray<SegmentParameters> segments = default)
        {
            if (nodes.Length == 0) return new float4(inside ? -EmptyDistance : EmptyDistance);
            float best = EmptyDistance, trueDistance = EmptyDistance;
            float3 channelDistance = new float3(EmptyDistance), pseudo = new float3(EmptyDistance), alignment = new float3(-1);
            Span<int> stack = stackalloc int[32];
            int top = 0;
            stack[top++] = root;
            while (top > 0)
            {
                int nodeId = stack[--top];
                Node node = nodes[nodeId];
                float2 gap = node.Gap(p, p);
                float bound = metric == DistanceMetric.Diamond ? gap.x + gap.y
                    : metric == DistanceMetric.Square ? math.cmax(gap) : math.length(gap);
                float limit = best;
                if (metric == DistanceMetric.MTSDF)
                {
                    // Missing channels must not hold this branch open. Every edge
                    // still competes for alpha, including edges with no RGB bits.
                    bool3 channels = (new int3(1, 2, 4) & node.ChannelMask) != 0;
                    limit = math.max(trueDistance, math.cmax(math.select(new float3(0), channelDistance, channels)));
                }
                if (bound > limit + .00001f) continue;
                if (node.count == 0)
                {
                    PushChildren(p, p, nodes, nodeId, node.right, stack, ref top);
                    continue;
                }
                for (int i = node.start; i < node.start + node.count; i++)
                {
                    Feature f = features[i];
                    float2 r = p - f.a;
                    if (f.vertex != 0)
                    {
                        if ((f.color & UnresolvedContour) != 0)
                        {
                            best = math.min(best,math.length(r));
                            continue;
                        }
                        if (f.vertex == 4)
                        {
                            float pointDistance = math.length(r);
                            if (metric == DistanceMetric.MTSDF)
                            {
                                trueDistance = math.min(trueDistance, pointDistance);
                                bool3 closer = pointDistance < channelDistance;
                                channelDistance = math.select(channelDistance, pointDistance, closer);
                                pseudo = math.select(pseudo, (inside ? -1 : 1) * pointDistance, closer);
                                alignment = math.select(alignment, 1f, closer);
                            }
                            else best = math.min(best, metric == DistanceMetric.Diamond || metric == DistanceMetric.Square ? Norm(r, metric) : pointDistance);
                            continue;
                        }
                        if (f.vertex != 2 && math.dot(r, f.previousDirection) < 0 || f.vertex != 3 && math.dot(r, f.nextDirection) > 0) continue;
                        float2 n1 = new float2(f.previousDirection.y, -f.previousDirection.x), n2 = new float2(f.nextDirection.y, -f.nextDirection.x);
                        float turn = f.previousDirection.x * f.nextDirection.y - f.previousDirection.y * f.nextDirection.x;
                        // Convex joins expand the outside; concave joins contract the inside.
                        // An acute join's valid fan also includes points behind ONE support line.
                        if (f.vertex == 1 && math.abs(turn) > .00001f && inside != (turn < 0)) continue;
                        float2 bisector = math.normalizesafe(n1 + n2);
                        float cosine = math.dot(n1, bisector);
                        // Only Bevel emits explicit join features in this evaluator.
                        float distance = cosine < .0001f || math.dot(f.previousDirection, f.nextDirection) > .99999f
                            ? math.length(r) : math.abs(math.dot(r, bisector)) / cosine;
                        best = math.min(best, distance);
                        continue;
                    }
                    if (metric == DistanceMetric.Diamond || metric == DistanceMetric.Square)
                    {
                        best = math.min(best, SegmentMetric(r, f.b - f.a, metric));
                        continue;
                    }
                    SegmentParameters parameters = metric == DistanceMetric.MTSDF ? segments[i] : default;
                    float2 delta = metric == DistanceMetric.MTSDF ? parameters.delta : f.b - f.a;
                    float len2 = metric == DistanceMetric.MTSDF ? parameters.lengthSquared : math.lengthsq(delta);
                    float t = math.dot(r, delta) / len2;
                    if (metric == DistanceMetric.MTSDF)
                    {
                        float2 direction = parameters.direction;
                        // Use the shared endpoint exactly. Reconstructing B as A+delta gives
                        // adjacent edges different rounding errors far from the contour.
                        float euclidean = FiniteDistance(r, p - f.b, delta, t);
                        trueDistance = math.min(trueDistance, euclidean);
                        // Preserve per-channel ties and the true-distance update even
                        // when this segment cannot contribute any color channel.
                        bool3 colors = (new int3(1, 2, 4) & f.color) != 0;
                        bool3 closer = euclidean < channelDistance - .00001f;
                        bool3 tied = math.abs(euclidean - channelDistance) <= .00001f;
                        if (!math.any(colors & (closer | tied))) continue;
                        float2 normal = new float2(direction.y, -direction.x);
                        float signed = math.dot(r, normal);
                        // Perpendicular extension belongs only to this endpoint's corner fan.
                        // Else retain finite endpoint distance: an infinite supporting line
                        // must not invent a remote contour in two shared color channels.
                        float perp = signed;
                        if (t < 0 || t > 1)
                        {
                            float2 incoming = t < 0 ? f.previousDirection : direction;
                            float2 outgoing = t < 0 ? direction : f.nextDirection;
                            float2 endpointDelta = t < 0 ? r : p - f.b;
                            float turn = t < 0 ? parameters.turns.x : parameters.turns.y;
                            float cosine = t < 0 ? parameters.cosines.x : parameters.cosines.y;
                            int endpointFlag = t < 0 ? NoStartExtension : NoEndExtension;
                            bool cornerFan = (f.color & (UnresolvedContour | endpointFlag)) == 0 && cosine >= 1e-6f &&
                                turn != 0 && inside == (turn < 0) &&
                                math.dot(endpointDelta, incoming) >= 0 && math.dot(endpointDelta, outgoing) <= 0;
                            // At a bend within one colored flank, a sample across the
                            // opposite flank can be outside the shape but behind this
                            // edge. Keep the finite length and orient it at the joint.
                            if (!cornerFan)
                            {
                                bool negative = inside;
                                if (euclidean <= TexelDiagonal && (f.color & 7) != 7)
                                {
                                    // Smooth edges share one normal at the endpoint.
                                    // A colored corner keeps each flank's own normal.
                                    float2 tangent = (f.color & endpointFlag) != 0 ? incoming + outgoing : direction;
                                    float side = endpointDelta.x * tangent.y - endpointDelta.y * tangent.x;
                                    if (side != 0) negative = side < 0;
                                }
                                perp = negative ? -euclidean : euclidean;
                            }
                            else if (!unrestricted) perp = GuardProjection(perp, inside ? -euclidean : euclidean, cosine);
                        }
                        // Shared endpoint ties select the support plane on the source's
                        // signed side, not the plane with the largest absolute projection.
                        float edgeAlignment = euclidean > .00001f ? (inside ? -1 : 1) * perp / euclidean : 1;
                        bool3 wins = colors & (closer | (tied & (edgeAlignment > alignment)));
                        channelDistance = math.select(channelDistance, euclidean, wins);
                        pseudo = math.select(pseudo, perp, wins);
                        alignment = math.select(alignment, edgeAlignment, wins);
                    }
                    else if (t >= 0 && t <= 1)
                        best = math.min(best, FiniteDistance(r, p - f.b, delta, t));
                }
            }
            float sign = inside ? -1 : 1;
            if (metric != DistanceMetric.MTSDF) return new float4(sign * best);
            pseudo = math.select(pseudo, sign * trueDistance, channelDistance == EmptyDistance);
            // Neither mode permits the median to reverse the silhouette when
            // competing edges contribute channels from different branches.
            float median = Median(pseudo);
            if (median * sign < 0 || (!unrestricted && median == 0 && trueDistance > .5f))
            {
                // A fitted edge can cross a partially covered sample. Snapping
                // all three channels to alpha erases the opposite flank of a
                // narrow tip. Only constrain the two nearest channels there.
                bool3 nearest = channelDistance <= trueDistance + .00001f;
                if (trueDistance < .5f && math.cmax(channelDistance) <= TexelDiagonal &&
                    math.csum(math.select(new int3(0), new int3(1), nearest)) == 2)
                {
                    float limit = math.any(!nearest & (pseudo * sign < 0)) ? 0 : sign * trueDistance;
                    pseudo = math.select(pseudo, limit, nearest);
                }
                else pseudo = new float3(sign * trueDistance);
            }
            return new float4(pseudo, sign * trueDistance);
        }

        // Each tree halves a range at every split. Even int.MaxValue fits in 32 stack slots.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void PushChildren(float2 min, float2 max, NativeArray<Node> nodes, int parent, int right, Span<int> stack, ref int top)
        {
            int left = parent + 1;
            bool nearLeft = math.lengthsq(nodes[left].Gap(min, max)) < math.lengthsq(nodes[right].Gap(min, max));
            stack[top++] = nearLeft ? right : left;
            stack[top++] = nearLeft ? left : right;
        }

        static float FiniteDistance(float2 fromA, float2 fromB, float2 direction, float t) =>
            math.length(t <= 0 ? fromA : t >= 1 ? fromB : fromA - t * direction);

        // An acute tip amplifies raster error. Fade the excess reach over
        // one raster pixel at the supported ratio, equally on both incident edges.
        static float GuardProjection(float projection, float finite, float cosine)
        {
            // A requested bevel increases distance. Fading it back to finite
            // would make the distance decrease along the bisector.
            if (cosine * RasterMiterLimit >= 1 || math.abs(projection) >= math.abs(finite)) return projection;
            float excess = math.abs(finite) * (1 - RasterMiterLimit * cosine);
            return math.lerp(projection, finite, math.smoothstep(0, RasterMiterLimit, excess));
        }

        // Both modes project the same corner fan. Guarded mode first resolves finite
        // ownership within each contour, so a remote support line cannot win a tie.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float EvaluateSharp(float2 p, NativeArray<Feature> features, NativeArray<Node> nodes,
            NativeArray<int> roots, NativeArray<int2> indices, NativeArray<CornerParameters> corners,
            bool inside, float minimumCosine, float miterLimit, bool unrestricted, ref FixedList512Bytes<int> slots)
        {
            float best = EmptyDistance, safetyLimit = 1 / minimumCosine;
            Span<int> stack = stackalloc int[32];
            int count = slots.Length == 0 ? roots.Length : slots.Length;
            for (int k = 0; k < count; k++)
            {
                int root = roots[slots.Length == 0 ? k : slots[k]];
                Node group = nodes[root];
                if (group.GroupSize != 0 || !unrestricted)
                {
                    float bound = math.length(group.Gap(p, p));
                    if ((unrestricted ? bound * minimumCosine : bound / safetyLimit) > best)
                    {
                        k += group.GroupSize;
                        continue;
                    }
                    if (group.GroupSize != 0) continue;
                }
                float nearest = EmptyDistance, result = EmptyDistance;
                int top = 0;
                stack[top++] = root;
                while (top > 0)
                {
                    int id = stack[--top];
                    Node node = nodes[id];
                    float bound = math.length(node.Gap(p, p));
                    if (unrestricted ? bound * math.max(minimumCosine, node.lowerScale) > best : bound > nearest + .00001f) continue;
                    if (node.count == 0)
                    {
                        if (unrestricted) PushChildren(p, p, nodes, id, node.right, stack, ref top);
                        else { stack[top++] = node.right; stack[top++] = id + 1; }
                        continue;
                    }
                    for (int i = node.start; i < node.start + node.count; i++)
                    {
                        Feature f = features[i];
                        if (f.vertex != 0 && f.vertex != 4) continue;
                        float2 d = f.b - f.a, r = p - f.a;
                        float len2 = math.lengthsq(d), t = len2 > 1e-12f ? math.dot(r, d) / len2 : 0;
                        float finite = FiniteDistance(r, p - f.b, d, t);
                        if (!unrestricted && finite > nearest + .00001f) continue;
                        float candidate = ProjectSharp(p, f, r, t, finite, i, indices, corners, inside, miterLimit, unrestricted);
                        if (unrestricted) best = math.min(best, math.max(0, candidate));
                        else if (finite < nearest - .00001f) { nearest = finite; result = candidate; }
                        else { nearest = math.min(nearest, finite); result = math.max(result, candidate); }
                    }
                }
                if (!unrestricted) best = math.min(best, result);
            }
            return best;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float ProjectSharp(float2 p, Feature f, float2 fromA, float t, float finite, int i,
            NativeArray<int2> indices, NativeArray<CornerParameters> corners, bool inside, float miterLimit, bool unrestricted)
        {
            if (f.vertex != 0 || !(t < 0 || t > 1)) return finite;
            int index = t < 0 ? indices[i].x : indices[i].y;
            if (index < 0) return finite;
            CornerParameters corner = corners[index];
            float2 delta = t < 0 ? fromA : p - f.b;
            if (corner.valid == 0 || corner.inside != (inside ? 1 : 0) ||
                !(math.dot(delta, corner.incoming) >= 0 && math.dot(delta, corner.outgoing) <= 0)) return finite;
            float projection = !unrestricted && corner.miterRatio > miterLimit ? math.abs(math.dot(delta, corner.bisector)) / corner.cosine
                : inside ? math.max(-math.dot(delta, corner.normal1), -math.dot(delta, corner.normal2))
                : math.max(math.dot(delta, corner.normal1), math.dot(delta, corner.normal2));
            return unrestricted ? projection : GuardProjection(projection, finite, corner.cosine);
        }

        static float SegmentMetric(float2 r, float2 delta, DistanceMetric metric)
        {
            float best = math.min(Norm(r, metric), Norm(r - delta, metric));
            if (math.abs(delta.x) > 1e-12f) best = math.min(best, Norm(r - math.saturate(r.x / delta.x) * delta, metric));
            if (math.abs(delta.y) > 1e-12f) best = math.min(best, Norm(r - math.saturate(r.y / delta.y) * delta, metric));
            if (metric == DistanceMetric.Square)
            {
                if (math.abs(delta.x - delta.y) > 1e-12f) best = math.min(best, Norm(r - math.saturate((r.x - r.y) / (delta.x - delta.y)) * delta, metric));
                if (math.abs(delta.x + delta.y) > 1e-12f) best = math.min(best, Norm(r - math.saturate((r.x + r.y) / (delta.x + delta.y)) * delta, metric));
            }
            return best;
        }
        static float Norm(float2 r, DistanceMetric metric) => metric == DistanceMetric.Diamond ? math.csum(math.abs(r)) : math.cmax(math.abs(r));
    }
}
