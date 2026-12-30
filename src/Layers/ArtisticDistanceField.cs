using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using DCFApixels.WhimTex.ThirdParty.Clipper2Lib;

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
            public SharpDistanceMode sharpMode;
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
                new MedianJob { field=field,output=output }.Schedule(output.Length,64).Complete();
                return;
            }
            using var geometry = BuildGeometry(input, width, height, threshold, channel, metric, contourMergeDistance, sharpMode, joins, history);
            using var timing = DistanceFieldTiming.Measure("distance.jobs");
            if (metric == DistanceMetric.Bevel || metric == DistanceMetric.Diamond || metric == DistanceMetric.Square)
            {
                new SimpleMetricJob { input = input, output = output, features = geometry.features,
                    nodes = geometry.nodes, signChanges = geometry.signChanges, width = width,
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

        struct Link { public int a, b; }
        // Nearly every contour vertex has two links. Keep those inline instead
        // of allocating a List and backing array for every threshold crossing.
        struct VertexLinks
        {
            int first, second, count;
            List<int> extra;
            public int Count => count;
            public int First => first;
            public int Other(int incoming) => first == incoming ? second : first;
            public void Add(int link)
            {
                if (count == 0) first = link;
                else if (count == 1) second = link;
                else { extra ??= new List<int>(2); extra.Add(link); }
                count++;
            }
            public void Clear() { count = 0; extra?.Clear(); }
            public Enumerator GetEnumerator() => new Enumerator(this);
            public struct Enumerator
            {
                readonly VertexLinks links;
                int index;
                internal Enumerator(VertexLinks links) { this.links = links; index = -1; }
                public bool MoveNext() => ++index < links.count;
                public int Current => index == 0 ? links.first : index == 1 ? links.second : links.extra[index - 2];
            }
        }
        sealed class Vertex
        {
            public float2 point;
            public VertexLinks links;
        }

        static Geometry BuildGeometry(NativeArray<Color32> input, int width, int height, byte threshold, int channel,
            DistanceMetric metric, float contourMergeDistance, SharpDistanceMode sharpMode, SharpJoinMap joins, ContourCache history)
        {
            const Allocator allocator = Allocator.TempJob;
            bool adaptiveSharp = UnrestrictedCorners(metric);
            bool unrestricted = adaptiveSharp && sharpMode == SharpDistanceMode.Unrestricted;
            var reliableSharp = adaptiveSharp ? new HashSet<int2>() : null;
            using var timing = DistanceFieldTiming.Measure("geometry.total");
            var contours = new List<List<float2>>();
            int reusedLinks = history?.Prefix(contours) ?? 0;
            List<Vertex> vertices;
            List<Link> links;
            using (DistanceFieldTiming.Measure("contour.extract"))
            {
                vertices = new List<Vertex>();
                links = new List<Link>();
                int[] crossings = new int[4];
                // Cells arrive in row order. After visiting the top edge of
                // column x its slot is free for the bottom edge, including at
                // batch boundaries. Row stamps avoid clearing sparse rows.
                var horizontal = new (int row, int id)[width];
                var vertical = new (int row, int id)[width];
                Dictionary<int, int> centers = null;
                int VertexAt(ref (int row, int id) edge, int row, float2 point)
                {
                    if (edge.row == row + 1) return edge.id;
                    int id = vertices.Count;
                    // Horizontal and vertical crossings can coincide exactly at a
                    // threshold pixel. All incident edges must share that vertex.
                    if (point.x == math.floor(point.x) && point.y == math.floor(point.y))
                    {
                        centers ??= new Dictionary<int, int>();
                        int key = (int)point.y * width + (int)point.x;
                        if (centers.TryGetValue(key, out int existing)) id = existing;
                        else centers.Add(key, id);
                    }
                    if (id == vertices.Count) vertices.Add(new Vertex { point = point });
                    edge = (row + 1, id);
                    return id;
                }
                void AddLink(int a, int b)
                {
                    if (a == b || math.lengthsq(vertices[a].point - vertices[b].point) < 1e-12f) return;
                    int id = links.Count;
                    links.Add(new Link { a = a, b = b });
                    vertices[a].links.Add(id); vertices[b].links.Add(id);
                }
                int rowsPerBatch = math.max(1, DistanceContourCells.CellsPerBatch / math.max(1, width - 1));
                int end = history?.end ?? height - 1;
                for (int firstRow = history?.first ?? 0; firstRow < end; firstRow += rowsPerBatch)
                {
                    int rowCount = math.min(rowsPerBatch, end - firstRow);
                    using var cells = DistanceContourCells.Extract(input, width, height, threshold, channel, firstRow, rowCount);
                    var reader = cells.AsReader();
                    for (int row = 0; row < rowCount; row++)
                    {
                        int count = reader.BeginForEachIndex(row);
                        if (history?.active != null) history.active[firstRow + row] = count != 0;
                        for (int cellIndex = 0; cellIndex < count; cellIndex++)
                        {
                            var cell = reader.Read<DistanceContourCell>();
                            int x = cell.x, y = cell.y;
                            float a = cell.values.x, b = cell.values.y, c = cell.values.z, d = cell.values.w;
                            int n = 0;
                            if ((a > 0) != (b > 0)) crossings[n++] = VertexAt(ref horizontal[x], y, new float2(x + a / (a - b), y));
                            if ((b > 0) != (c > 0)) crossings[n++] = VertexAt(ref vertical[x + 1], y, new float2(x + 1, y + b / (b - c)));
                            if ((c > 0) != (d > 0)) crossings[n++] = VertexAt(ref horizontal[x], y + 1, new float2(x + d / (d - c), y + 1));
                            if ((d > 0) != (a > 0)) crossings[n++] = VertexAt(ref vertical[x], y, new float2(x, y + a / (a - d)));
                            if (n == 2) AddLink(crossings[0], crossings[1]);
                            else if (n == 4)
                            {
                                // Bilinear asymptotic decider: do not arbitrarily merge diagonal islands.
                                if (a * c - b * d >= 0)
                                { AddLink(crossings[0], crossings[1]); AddLink(crossings[2], crossings[3]); }
                                else
                                { AddLink(crossings[0], crossings[3]); AddLink(crossings[1], crossings[2]); }
                            }
                            if (links.Count + reusedLinks > 2000000)
                                throw new InvalidOperationException("Distance contour exceeds two million segments. Reduce source detail or resolution.");
                        }
                        reader.EndForEachIndex();
                    }
                }
            }
            var features = new List<Feature>();
            var paths = adaptiveSharp ? new List<(List<float2> points, bool closed)>() : null;
            int firstFitted = int.MaxValue;
            bool hasOpenContours = false;
            bool useAdaptiveSharp = false;
            void Append(List<float2> path, bool closed)
            {
                if (adaptiveSharp) paths.Add((path, closed));
                else AddSimpleFeatures(path, closed, metric, features);
            }
            List<List<float2>> fittedContours;
            using (DistanceFieldTiming.Measure("contour.traceFit"))
            {
                // With degree two everywhere, each component is one cycle. Its
                // first visited link also marks the entire vertex as processed.
                bool cycles = vertices.TrueForAll(vertex => vertex.links.Count == 2);
                if (!cycles)
                {
                    SplitTouchingBranches(vertices, links, input, width, height, threshold, channel);
                    foreach (var vertex in vertices)
                        if (vertex.links.Count == 0)
                            features.Add(new Feature { a = vertex.point, b = vertex.point, vertex = 4, color = 7 });
                }
                var visited = new bool[links.Count];
                for (int pass = cycles ? 1 : 0; pass < 2; pass++)
                for (int v = 0; v < vertices.Count; v++)
                {
                    if (cycles ? visited[vertices[v].links.First] : pass == 0 && vertices[v].links.Count != 1) continue;
                    foreach (int firstLink in vertices[v].links)
                    {
                        if (visited[firstLink]) continue;
                        var path = new List<float2>();
                        int current = v, linkId = firstLink;
                        bool closed = false;
                        path.Add(vertices[current].point);
                        while (!visited[linkId])
                        {
                            visited[linkId] = true;
                            var link = links[linkId];
                            current = link.a == current ? link.b : link.a;
                            if (current == v) { closed = true; break; }
                            path.Add(vertices[current].point);
                            if (cycles)
                            {
                                linkId = vertices[current].links.Other(linkId);
                                continue;
                            }
                            linkId = -1;
                            foreach (int candidate in vertices[current].links)
                                if (!visited[candidate]) { linkId = candidate; break; }
                            if (linkId < 0) break;
                        }
                        if (path.Count < 2) continue;
                        Orient(path, input, width, height, channel);
                        if (closed && path.Count >= 3 && math.abs(SignedArea(path)) > 1e-8f) contours.Add(path);
                        // Zero-area threshold contours are lines/point contacts, not filled
                        // polygons. A boolean region operation must not erase their boundary.
                        else
                        {
                            hasOpenContours |= !closed;
                            Append(Simplify(path, closed, metric), closed);
                        }
                    }
                }
                // Closed-loop coverage alone cannot explain an open foreground that
                // crosses the canvas edge. Keep the raw geometry in that case.
                history?.FinishTrace(contours, cycles && paths.Count == 0);
                useAdaptiveSharp = adaptiveSharp && !hasOpenContours;
                if (!useAdaptiveSharp) history?.ClearPrepared();
                fittedContours = useAdaptiveSharp ? contours : FitContours(contours, metric);
                // Fitting separate raster components can make their reconstructed regions
                // overlap. Only the boundary of the filled union may generate joins.
            }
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
                foreach (var path in normalizedContours) Append(path, true);
            }
            using var uploadTiming = DistanceFieldTiming.Measure("geometry.bvhUpload");
            var result = new Geometry { sharpMode = sharpMode, spatialTree = -1, joins = joins, history = history };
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

        // Build a second BVH over contour boxes, not over the segments inside
        // each contour. Leaves store slots in the original, ordered root list.
        static int BuildSpatialTree(List<Node> nodes, List<int> roots, List<float> cosines, int count)
        {
            if (count < 12) return -1;
            using var boxes = new NativeArray<Feature>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var scales = new NativeArray<float>(cosines.ToArray(), Allocator.TempJob);
            using var tree = new NativeArray<Node>(2 * count - 1, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var bounds = boxes.AsSpan();
            for (int i = 0, j = 0; i < roots.Count; i++)
            {
                Node node = nodes[roots[i]];
                if (node.GroupSize != 0) continue;
                bounds[j++] = new Feature { a = node.minimum, b = node.maximum, vertex = i };
            }
            int root = nodes.Count;
            new SpatialTreeJob { boxes = boxes, scales = scales, tree = tree, offset = root }.Run();
            foreach (var node in tree.AsReadOnlySpan()) nodes.Add(node);
            return root;
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct SpatialTreeJob : IJob
        {
            public NativeArray<Feature> boxes;
            [ReadOnly] public NativeArray<float> scales;
            public NativeArray<Node> tree;
            public int offset;

            public void Execute()
            {
                int cursor = 0;
                BuildRange(boxes.AsSpan(), ref cursor);
            }

            float BuildRange(Span<Feature> items, ref int cursor)
            {
                int index = cursor++;
                Node node = PartitionFeatures(items, 1);
                if (items.Length == 1)
                {
                    node.start = items[0].vertex;
                    node.count = 1;
                    node.lowerScale = scales[node.start];
                }
                else
                {
                    int half = items.Length / 2;
                    float left = BuildRange(items.Slice(0, half), ref cursor);
                    node.right = offset + cursor;
                    float right = BuildRange(items.Slice(half), ref cursor);
                    node.lowerScale = math.min(left, right);
                }
                tree[index] = node;
                return node.lowerScale;
            }
        }

        const int TileSize = 8;
        static int TileCount(int width, int height) =>
            ((width + TileSize - 1) / TileSize) * ((height + TileSize - 1) / TileSize);

        static float GapSquared(Node box, int2 min, int2 max) =>
            math.lengthsq(math.max(math.max(box.minimum - max, min - box.maximum), 0));

        // One traversal per tile. The farthest corner of any nonempty contour
        // box bounds its finite distance everywhere in the tile. A segment
        // covers at least two RGB channels, so this also bounds the median.
        // Keep an outward margin for float arithmetic and channel tie tolerance.
        static void SelectRoots(int index, int width, int height, NativeArray<Node> nodes,
            int tree, out int2 min, out int2 end, ref FixedList512Bytes<int> slots)
        {
            int columns = (width + TileSize - 1) / TileSize;
            min = new int2(index % columns, index / columns) * TileSize;
            end = math.min(min + TileSize, new int2(width, height));
            if (tree < 0) return;
            int2 max = end - 1;
            float upper = EmptyDistance * EmptyDistance;
            var stack = new FixedList128Bytes<int>();
            stack.Add(tree);
            while (stack.Length != 0)
            {
                int last = stack.Length - 1, id = stack[last];
                stack.RemoveAt(last);
                Node node = nodes[id];
                float factor = node.lowerScale;
                if (GapSquared(node, min, max) * factor * factor > upper) continue;
                if (node.count == 0)
                {
                    int left = id + 1, right = node.right;
                    bool nearLeft = GapSquared(nodes[left], min, max) < GapSquared(nodes[right], min, max);
                    stack.Add(nearLeft ? right : left);
                    stack.Add(nearLeft ? left : right);
                    continue;
                }

                float2 far = math.max(node.maximum - min, max - node.minimum);
                upper = math.min(upper, math.lengthsq(far) * 1.0001f + .0001f);
                // On dense overlaps use the full ordered traversal. Never truncate.
                if (slots.Length == slots.Capacity) { slots.Clear(); return; }
                int j = slots.Length;
                slots.Add(node.start);
                while (j > 0 && slots[j - 1] > node.start)
                {
                    slots[j] = slots[j - 1];
                    j--;
                }
                slots[j] = node.start;
            }
        }

        // Preserve contour order for equal medians. A group's distance lower bound
        // and minimum cosine can only reject roots the original tests also reject.
        static void GroupRoots(List<Node> nodes, ref List<int> roots, ref List<float> cosines)
        {
            var leaves = roots;
            var factors = cosines;
            var tree = roots = new List<int>(leaves.Count * 2);
            var minima = cosines = new List<float>(leaves.Count * 2);
            Append(0, leaves.Count / 2);
            Append(leaves.Count / 2, leaves.Count - leaves.Count / 2);

            void Append(int first, int count)
            {
                int slot = tree.Count;
                int id = nodes.Count;
                nodes.Add(default);
                tree.Add(id);
                minima.Add(1);
                if (count > 6)
                {
                    Append(first, count / 2);
                    Append(first + count / 2, count - count / 2);
                }
                else
                {
                    for (int i = first; i < first + count; i++)
                    {
                        tree.Add(leaves[i]);
                        minima.Add(factors[i]);
                    }
                }
                var group = new Node { minimum = new float2(float.MaxValue), maximum = new float2(-float.MaxValue),
                    count = -(tree.Count - slot - 1) };
                for (int i = slot + 1; i < tree.Count; i += 1 + nodes[tree[i]].GroupSize)
                {
                    Node child = nodes[tree[i]];
                    group.minimum = math.min(group.minimum, child.minimum);
                    group.maximum = math.max(group.maximum, child.maximum);
                    minima[slot] = math.min(minima[slot], minima[i]);
                }
                nodes[id] = group;
            }
        }

        static void PrepareCornerParameters(NativeArray<Feature> features, bool sharp, Allocator allocator,
            out NativeArray<int2> indices, out NativeArray<CornerParameters> corners)
        {
            indices = default; corners = default;
            using var timing = DistanceFieldTiming.Measure("geometry.cornerParameters");
            var map = new int2[sharp ? features.Length : 0];
            int count = 0;
            for (int i = 0; i < map.Length; i++)
            {
                Feature f = features[i]; int2 pair = new int2(-1);
                if (f.vertex == 0 && (f.color & UnresolvedContour) == 0)
                {
                    if ((f.color & NoStartExtension) == 0) pair.x = count++;
                    if ((f.color & NoEndExtension) == 0) pair.y = count++;
                }
                map[i] = pair;
            }
            try
            {
                indices = new NativeArray<int2>(map, allocator);
                corners = new NativeArray<CornerParameters>(count, allocator);
                if (count > 0) new CornerParametersJob { features = features, indices = indices, corners = corners }
                    .Schedule(features.Length, 64).Complete();
            }
            catch
            {
                if (indices.IsCreated) indices.Dispose(); indices = default;
                if (corners.IsCreated) corners.Dispose(); corners = default;
                throw;
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct SegmentParametersJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Feature> features;
            [WriteOnly] public NativeArray<SegmentParameters> output;
            public void Execute(int index)
            {
                Feature f = features[index];
                if (f.vertex != 0) { output[index] = default; return; }
                float2 delta = f.b - f.a;
                float lengthSquared = math.lengthsq(delta);
                float2 direction = delta * math.rsqrt(lengthSquared);
                output[index] = new SegmentParameters { delta = delta, lengthSquared = lengthSquared, direction = direction,
                    turns = new float2(f.previousDirection.x * direction.y - f.previousDirection.y * direction.x,
                        direction.x * f.nextDirection.y - direction.y * f.nextDirection.x),
                    cosines = new float2(math.length(f.previousDirection + direction) * .5f, math.length(direction + f.nextDirection) * .5f) };
            }
        }

        [BurstCompile]
        struct CornerParametersJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Feature> features;
            [ReadOnly] public NativeArray<int2> indices;
            // Compact indices are distinct for each feature/end; writes cannot overlap.
            [NativeDisableParallelForRestriction]
            public NativeArray<CornerParameters> corners;
            public void Execute(int index)
            {
                int2 pair = indices[index];
                if (pair.x < 0 && pair.y < 0) return;
                Feature f = features[index]; float2 delta = f.b - f.a; float lengthSquared = math.lengthsq(delta);
                if (lengthSquared <= 1e-12f) return;
                float2 direction = delta * math.rsqrt(lengthSquared);
                if (pair.x >= 0) corners[pair.x] = Make(f.previousDirection, direction);
                if (pair.y >= 0) corners[pair.y] = Make(direction, f.nextDirection);
            }
            static CornerParameters Make(float2 incoming, float2 outgoing)
            {
                float turn = incoming.x * outgoing.y - incoming.y * outgoing.x;
                float2 normal1 = new float2(incoming.y, -incoming.x), normal2 = new float2(outgoing.y, -outgoing.x);
                float2 bisector = math.normalizesafe(normal1 + normal2);
                float cosine = math.length(normal1 + normal2) * .5f;
                if (turn == 0 || cosine < 1e-6f) return default;
                return new CornerParameters { incoming = incoming, outgoing = outgoing, normal1 = normal1, normal2 = normal2,
                    bisector = bisector, cosine = cosine, miterRatio = 1 / cosine, valid = 1, inside = turn < 0 ? 1 : 0 };
            }
        }

        // XOR the original and reconstructed closed-region membership. Unchanged
        // open paths at the image boundary retain their original source signs.
        static byte[] ReconstructedSignChanges(List<List<float2>> original, List<List<float2>> fitted, int width, int height)
        {
            var rows = new List<float>[height];
            void Add(List<float2> path)
            {
                for (int i = 0; i < path.Count; i++)
                {
                    float2 a = path[i], b = path[(i + 1) % path.Count];
                    if (a.y == b.y) continue;
                    int first = math.max(0, (int)math.ceil(math.min(a.y, b.y)));
                    int end = math.min(height, (int)math.ceil(math.max(a.y, b.y)));
                    for (int y = first; y < end; y++)
                    {
                        rows[y] ??= new List<float>();
                        rows[y].Add(a.x + (y - a.y) * (b.x - a.x) / (b.y - a.y));
                    }
                }
            }
            // Normalization can merge, split, remove or reorder closed paths.
            // XOR both complete regions, not pairs assumed to share an index.
            // Identical pairs may still be skipped: they cancel in the XOR.
            for (int i = 0; i < original.Count; i++)
                if (i >= fitted.Count || !ReferenceEquals(original[i], fitted[i])) Add(original[i]);
            for (int i = 0; i < fitted.Count; i++)
                if (i >= original.Count || !ReferenceEquals(fitted[i], original[i])) Add(fitted[i]);
            var result = new byte[width * height];
            for (int y = 0; y < height; y++)
            {
                var row = rows[y];
                if (row == null) continue;
                row.Sort();
                for (int i = 0; i + 1 < row.Count; i += 2)
                    for (int x = math.max(0, (int)math.ceil(row[i])); x < math.min(width, (int)math.ceil(row[i + 1])); x++)
                        result[y * width + x] = 1;
            }
            return result;
        }

        static void SplitTouchingBranches(List<Vertex> vertices, List<Link> links,
            NativeArray<Color32> input, int width, int height, byte threshold, int channel)
        {
            for (int v = 0; v < vertices.Count; v++)
            {
                Vertex vertex = vertices[v];
                if (vertex.links.Count <= 2) continue;
                int Other(int link) => links[link].a == v ? links[link].b : links[link].a;
                float2 Direction(int link) => math.normalizesafe(vertices[Other(link)].point - vertex.point);
                var ordered = new List<int>(vertex.links.Count);
                foreach (int link in vertex.links) ordered.Add(link);
                ordered.Sort((a, b) => math.atan2(Direction(a).y, Direction(a).x).CompareTo(math.atan2(Direction(b).y, Direction(b).x)));
                var used = new bool[ordered.Count];
                var pairs = new List<int2>();
                bool PositiveSector(int first, int second)
                {
                    float start = math.atan2(Direction(first).y, Direction(first).x);
                    float end = math.atan2(Direction(second).y, Direction(second).x);
                    float span = end - start;
                    if (span < 0) span += 2 * math.PI;
                    if (span < 1e-6f) return false;
                    int px = (int)vertex.point.x, py = (int)vertex.point.y;
                    if (vertex.point.x == px && vertex.point.y == py)
                    {
                        // At a welded threshold pixel, foreground sectors contain a positive
                        // incident grid ray. A chord bisector can miss a narrow bilinear wedge.
                        for (int ray = 0; ray < 4; ray++)
                        {
                            int x = px + (ray == 0 ? 1 : ray == 2 ? -1 : 0);
                            int y = py + (ray == 1 ? 1 : ray == 3 ? -1 : 0);
                            if (x < 0 || x >= width || y < 0 || y >= height ||
                                DistanceFieldSource.Value(input[y * width + x], channel) <= threshold) continue;
                            float angle = ray * (math.PI * .5f) - start;
                            if (angle < 0) angle += 2 * math.PI;
                            if (angle >= 2 * math.PI) angle -= 2 * math.PI;
                            if (angle > 1e-6f && angle < span - 1e-6f) return true;
                        }
                        return false;
                    }
                    float2 middle = math.normalizesafe(Direction(first) + Direction(second));
                    return Sample(vertex.point + .25f * middle, input, width, height, channel) > threshold;
                }
                for (int k = 0; k < ordered.Count; k++)
                {
                    int next = (k + 1) % ordered.Count;
                    if (used[k] || used[next]) continue;
                    if (!PositiveSector(ordered[k], ordered[next])) continue;
                    used[k] = used[next] = true;
                    pairs.Add(new int2(ordered[k], ordered[next]));
                }
                // Ambiguous/unpaired branches stay open rather than joining unrelated islands.
                for (int k = 0; k < ordered.Count; k++) if (!used[k]) pairs.Add(new int2(ordered[k], -1));
                vertex.links.Clear();
                for (int k = 0; k < pairs.Count; k++)
                {
                    int id = k == 0 ? v : vertices.Count;
                    Vertex target = k == 0 ? vertex : new Vertex { point = vertex.point };
                    if (k != 0) vertices.Add(target);
                    for (int c = 0; c < 2; c++)
                    {
                        int linkId = pairs[k][c];
                        if (linkId < 0) continue;
                        Link link = links[linkId];
                        if (link.a == v) link.a = id; else link.b = id;
                        links[linkId] = link;
                        target.links.Add(linkId);
                    }
                }
            }
        }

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

        // A single exclusive scratch instance across all calls. Bound the
        // retained pool slots, including intersections discarded by Union.
        const int MaxClipperCapacity = 256 * 1024;
        static ClipperD spareClipper;

        static List<List<float2>> NormalizeContours(List<List<float2>> contours)
        {
            using var timing = DistanceFieldTiming.Measure("contour.normalize");
            if (contours.Count == 0) return contours;
            return Cleanup(UnionContours(contours, null));
        }

        static List<List<float2>> UnionContours(List<List<float2>> contours, Normalization plan)
        {
            var subjects = new PathsD(contours.Count);
            foreach (var contour in contours)
            {
                var path = new PathD(contour.Count);
                foreach (float2 p in contour) path.Add(new PointD(p.x, p.y));
                subjects.Add(path);
            }
            // Explicit micropixel quantization, not the library's default .01 px.
            var clipper = System.Threading.Interlocked.Exchange(ref spareClipper, null) ?? new ClipperD(6);
            clipper.AddSubject(subjects);
            plan?.SelectDirty(clipper.SortedMinima());
            clipper.ClosedPathMinima = plan?.origins;
            var union = new PathsD();
            bool succeeded;
            using (DistanceFieldTiming.Measure("contour.union"))
                succeeded = clipper.Execute(ClipType.Union, FillRule.NonZero, union);
            if (!succeeded)
                throw new InvalidOperationException("Distance contour normalization failed.");
            if (plan != null) plan.deferred = clipper.HasDeferredOutput;
            clipper.ClosedPathMinima = null;
            if (clipper.RetainedCapacity <= MaxClipperCapacity)
            {
                clipper.Clear();
                System.Threading.Interlocked.CompareExchange(ref spareClipper, clipper, null);
            }
            var normalized = new List<List<float2>>(union.Count);
            int count = 0;
            foreach (var path in union)
            {
                var contour = new List<float2>(path.Count);
                foreach (PointD p in path) contour.Add(new float2((float)p.x, (float)p.y));
                normalized.Add(contour);
                count += contour.Count;
                if (count > 2000000) throw new InvalidOperationException("Normalized distance contour exceeds two million segments.");
            }
            return normalized;
        }

        static List<List<float2>> Cleanup(List<List<float2>> normalized)
        {
            // Intersections can leave tiny redundant flanks. Remove them with a
            // tighter budget, but never cross another boundary or close a narrow gap.
            var cleaned = new List<List<float2>>(normalized.Count);
            if (!SimplifyBatch(normalized, cleaned, false)) return normalized;
            return CleanupPreservesTopology(normalized, cleaned) ? cleaned : normalized;
        }

        // An opt-in geometric weld, not an extrapolated corner reconstruction.
        // Each original vertex participates at most once: short edge chains must
        // not gradually collapse a whole stroke or move a tip beyond the budget.
        internal static List<List<float2>> MergeCloseVertices(List<List<float2>> contours, float distance)
        {
            if (!float.IsFinite(distance) || distance < 0 || distance > 2)
                throw new ArgumentOutOfRangeException(nameof(distance));
            return MergeCloseVerticesPhysical(contours, distance);
        }

        private static List<List<float2>> MergeCloseVerticesPhysical(List<List<float2>> contours, float distance)
        {
            if (!float.IsFinite(distance) || distance < 0 || distance > 2f * WhimTexDocument.MaximumPixelScale)
                throw new ArgumentOutOfRangeException(nameof(distance));
            if (distance == 0) return contours;
            using var timing = DistanceFieldTiming.Measure("contour.merge");
            var merged = new List<List<float2>>(contours.Count);
            bool changed = false;
            foreach (var path in contours)
            {
                int n = path.Count;
                if (n <= 3) { merged.Add(path); continue; }
                // A repeated vertex is an existing self-contact, not a short
                // detail that this local pair operation may disconnect.
                if (new HashSet<float2>(path).Count != n) { merged.Add(path); continue; }
                var candidates = new List<int>();
                for (int i = 0; i < n; i++)
                    if (math.distancesq(path[i], path[(i + 1) % n]) <= distance * distance) candidates.Add(i);
                // Geometric tie-breaks keep reversal/cyclic rotation of the same
                // contour from selecting a different set of equally short edges.
                candidates.Sort((a, b) => {
                    float2 aa = path[a], ab = path[(a + 1) % n], ba = path[b], bb = path[(b + 1) % n];
                    int order = math.distancesq(aa, ab).CompareTo(math.distancesq(ba, bb));
                    if (order != 0) return order;
                    float2 ac = (aa + ab) * .5f, bc = (ba + bb) * .5f;
                    order = ac.x.CompareTo(bc.x);
                    return order != 0 ? order : ac.y.CompareTo(bc.y);
                });
                var used = new bool[n]; var collapse = new bool[n];
                int remaining = n;
                foreach (int i in candidates)
                {
                    int next = (i + 1) % n;
                    if (remaining <= 3 || used[i] || used[next]) continue;
                    collapse[i] = used[i] = used[next] = true;
                    remaining--;
                }
                if (remaining == n) { merged.Add(path); continue; }
                var result = new List<float2>(remaining);
                for (int i = 0; i < n; i++)
                {
                    if (collapse[(i + n - 1) % n]) continue;
                    result.Add(collapse[i] ? (path[i] + path[(i + 1) % n]) * .5f : path[i]);
                }
                float before = SignedArea(path), after = SignedArea(result);
                if (before * after <= 0 || math.abs(after) < .8f * math.abs(before)) merged.Add(path);
                else { merged.Add(result); changed = true; }
            }
            if (!changed) return contours;
            // Reject the batch if a moved edge creates a contact/crossing or
            // sweeps over another component. Never union away an actual hole.
            return MergePreservesTopology(contours, merged) ? merged : contours;
        }

        static bool MergePreservesTopology(List<List<float2>> original, List<List<float2>> merged)
        {
            var edges = new List<Feature>();
            for (int c = 0; c < merged.Count; c++)
                for (int i = 0; i < merged[c].Count; i++)
                    edges.Add(new Feature { a = merged[c][i], b = merged[c][(i + 1) % merged[c].Count], vertex = c, color = i });
            var array = edges.ToArray(); var nodes = new List<Node>();
            if (array.Length > 0) BuildTree(array, 0, array.Length, nodes);
            Point64 P(float2 p) => new Point64(new PointD(p.x, p.y), 1000000);
            bool On(Point64 p, Point64 a, Point64 b) => p.X >= Math.Min(a.X,b.X) && p.X <= Math.Max(a.X,b.X) &&
                p.Y >= Math.Min(a.Y,b.Y) && p.Y <= Math.Max(a.Y,b.Y);
            bool Meets(float2 a, float2 b, float2 c, float2 d)
            {
                Point64 aa=P(a), bb=P(b), cc=P(c), dd=P(d);
                int ac=InternalClipper.CrossProductSign(aa,bb,cc), ad=InternalClipper.CrossProductSign(aa,bb,dd);
                int ca=InternalClipper.CrossProductSign(cc,dd,aa), cb=InternalClipper.CrossProductSign(cc,dd,bb);
                return ac*ad<0 && ca*cb<0 || ac==0 && On(cc,aa,bb) || ad==0 && On(dd,aa,bb) ||
                    ca==0 && On(aa,cc,dd) || cb==0 && On(bb,cc,dd);
            }
            var pending = new Stack<int>();
            for (int c = 0; c < merged.Count; c++)
            {
                if (ReferenceEquals(original[c], merged[c])) continue;
                var unchanged = new HashSet<(float2, float2)>();
                for (int i=0;i<original[c].Count;i++) unchanged.Add((original[c][i],original[c][(i+1)%original[c].Count]));
                for (int i=0;i<merged[c].Count;i++)
                {
                    float2 a=merged[c][i], b=merged[c][(i+1)%merged[c].Count];
                    if (unchanged.Contains((a,b))) continue;
                    if (math.distancesq(a,b)<1e-12f) return false;
                    float2 min=math.min(a,b), max=math.max(a,b);
                    pending.Clear(); if (nodes.Count>0) pending.Push(0);
                    while (pending.Count>0)
                    {
                        int id=pending.Pop(); Node node=nodes[id];
                        if (math.any(node.maximum<min) || math.any(node.minimum>max)) continue;
                        if (node.count==0) { pending.Push(node.right); pending.Push(id+1); continue; }
                        for (int j=node.start;j<node.start+node.count;j++)
                        {
                            Feature edge=array[j];
                            if (edge.vertex==c && edge.color==i) continue;
                            bool adjacent=edge.vertex==c && ((edge.color+1)%merged[c].Count==i || (i+1)%merged[c].Count==edge.color);
                            if (adjacent)
                            {
                                float2 common=(edge.color+1)%merged[c].Count==i?a:b;
                                float2 other=(edge.color+1)%merged[c].Count==i?edge.a:edge.b;
                                float2 own=(edge.color+1)%merged[c].Count==i?b:a;
                                if (InternalClipper.CrossProductSign(P(common),P(own),P(other))==0 && math.dot(own-common,other-common)>0) return false;
                            }
                            else if (Meets(a,b,edge.a,edge.b)) return false;
                        }
                    }
                }
                var before=QuantizeContour(original[c]); var after=QuantizeContour(merged[c]);
                Rect64 ob=InternalClipper.GetBounds(before), nb=InternalClipper.GetBounds(after);
                for (int other=0;other<original.Count;other++)
                {
                    if (other==c) continue;
                    foreach (float2 point in original[other])
                    {
                        Point64 p=P(point);
                        if (p.X<Math.Min(ob.left,nb.left) || p.X>Math.Max(ob.right,nb.right) ||
                            p.Y<Math.Min(ob.top,nb.top) || p.Y>Math.Max(ob.bottom,nb.bottom)) continue;
                        if (InternalClipper.PointInPolygon(p,before)!=InternalClipper.PointInPolygon(p,after)) return false;
                    }
                }
            }
            return true;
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
                public static Query Single(int index) => new Query { next = index, end = index + 1 };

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
                bool inside = false;
                while (ray.Next(out int i))
                {
                    Point64 a = path[i], b = path[(i + 1) % path.Count];
                    if (a.X > p.X && b.X > p.X) continue;
                    // Test vertex and horizontal contact before the half-open crossing
                    // rule below. A shared vertex then counts once, a tangent twice or zero.
                    if (a.Y == p.Y && (a.X == p.X || (b.Y == p.Y && (p.X < a.X) != (p.X < b.X))))
                        return PointInPolygonResult.IsOn;
                    if ((a.Y < p.Y) == (b.Y < p.Y)) continue;
                    if (a.X >= p.X || b.X >= p.X)
                    {
                        int sign = InternalClipper.CrossProductSign(a, b, p);
                        if (sign == 0) return PointInPolygonResult.IsOn;
                        if ((sign < 0) != (a.Y < p.Y)) continue;
                    }
                    inside = !inside;
                }
                return inside ? PointInPolygonResult.IsInside : PointInPolygonResult.IsOutside;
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
            return FitIsSafe(QuantizeContour(original), QuantizeContour(fitted), new ContourIndex(holes));
        }

        static bool FitIsSafe(Path64 before, Path64 after, ContourIndex holes, List<Rect64> changes = null)
        {
            if (holes.paths.Count == 0) return true;
            Rect64 oldBounds = InternalClipper.GetBounds(before), newBounds = InternalClipper.GetBounds(after);
            var oldRing = new RingIndex(before);
            var newRing = new RingIndex(after);
            var both = new Rect64(Math.Min(oldBounds.left, newBounds.left), Math.Min(oldBounds.top, newBounds.top),
                Math.Max(oldBounds.right, newBounds.right), Math.Max(oldBounds.bottom, newBounds.bottom));
            var candidates = holes.Overlaps(oldBounds, newBounds);
            while (candidates.Next(out int h))
            {
                var hole = holes.paths[h];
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
                // A hole's own outline may be refined; protect other components.
                if (hole.Count == before.Count)
                {
                    bool same = true;
                    for (int i = 0; i < hole.Count; i++) if (hole[i] != before[i]) { same = false; break; }
                    if (same) continue;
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

        static bool CleanupPreservesTopology(List<List<float2>> original, List<List<float2>> cleaned)
        {
            using var timing = DistanceFieldTiming.Measure("contour.topologyGuard");
            // Quantize vertices once. Reuse the same bounds for chord queries and
            // containment checks. No repeated edge sorting or per-query stacks.
            var source = new ContourIndex(original.ConvertAll(QuantizeContour));
            var target = new ContourIndex(cleaned.ConvertAll(QuantizeContour));
            var scope = CheckIsolatedContours(original, cleaned, source, target);

            bool Clear(Point64 aa, Point64 bb, Rect64 box, ContourIndex contours, int path, int first, int last, int n)
            {
                var candidates = scope[path] == CleanupScope.OwnContour
                    ? BoundsIndex.Query.Single(path) : contours.Overlaps(box, box);
                int span = (last - first + n) % n;
                while (candidates.Next(out int c))
                {
                    Rect64 bounds = contours.bounds[c];
                    if (bounds.right < box.left || bounds.left > box.right || bounds.bottom < box.top || bounds.top > box.bottom) continue;
                    var ring = contours.paths[c];
                    var hits = contours.rings[c].Query(box);
                    while (hits.Next(out int i))
                    {
                        if (c == path && (i - first + n) % n < span) continue;
                        if (Meets(aa, bb, ring[i], ring[(i + 1) % ring.Count])) return false;
                    }
                }
                return true;
            }
            // Each replacement removes at least one vertex and adds one chord.
            // Avoid packing all edges for a few changes in otherwise dense input.
            const int minChords = 128, maxEdgesPerChord = 128;
            int edges = 0, capacity = 0;
            for (int c = 0; c < original.Count; c++)
            {
                edges += original[c].Count;
                if (scope[c] != CleanupScope.Verified)
                    capacity += math.min(cleaned[c].Count, original[c].Count - cleaned[c].Count);
            }
            using var arcs = capacity >= minChords && capacity * maxEdgesPerChord >= edges
                ? new NativeArray<int2>(capacity, Allocator.TempJob, NativeArrayOptions.UninitializedMemory) : default;
            var pending = arcs.IsCreated ? arcs.AsSpan() : Span<int2>.Empty;
            int offset = 0, queued = 0;
            var seen = new HashSet<float2>();
            for (int c = 0; c < original.Count; c++)
            {
                int start = offset;
                var ring = original[c];
                int n = ring.Count;
                offset += n;
                if (scope[c] == CleanupScope.Verified) continue;
                // Avoid clearing a large ring's set for every subsequent small island.
                if (seen.Count > 256 && seen.Count > n * 8) seen = new HashSet<float2>();
                else seen.Clear();
                for (int i = 0; i < n; i++)
                    if (!seen.Add(ring[i])) return false;
                var reduced = cleaned[c];
                if (n == reduced.Count) continue;

                // Simplification retains vertex zero and visits the rest in order.
                // Reject the entire cleanup if that subsequence cannot be matched.
                if (reduced.Count < 3 || reduced.Count > n || !ring[0].Equals(reduced[0])) return false;
                int cursor = 0;
                for (int i = 0; i < reduced.Count; i++)
                {
                    int first = cursor, next = i + 1 == reduced.Count ? 0 : i + 1;
                    if (next == 0) cursor = n; // The closing arc ends past the last edge.
                    else
                    {
                        float2 end = reduced[next];
                        cursor++;
                        while (cursor < n && !ring[cursor].Equals(end)) cursor++;
                        if (cursor == n) return false;
                    }
                    if (cursor == first + 1) continue;
                    Point64 aa = target.paths[c][i], bb = target.paths[c][next];
                    var box = new Rect64(Math.Min(aa.X, bb.X), Math.Min(aa.Y, bb.Y), Math.Max(aa.X, bb.X), Math.Max(aa.Y, bb.Y));
                    if (!pending.IsEmpty)
                        pending[queued++] = new int2(start + first, start + cursor);
                    else if (!Clear(aa, bb, box, source, c, first, cursor, n) ||
                             !Clear(aa, bb, box, target, c, i, next, reduced.Count)) return false;

                    // A chord replaces only this arc. Outside their joint bounds
                    // the winding and boundary contact of every vertex are unchanged.
                    if (scope[c] == CleanupScope.OwnContour) continue;
                    for (int j = first + 1; j < cursor; j++)
                    {
                        Point64 p = source.paths[c][j];
                        box.left = Math.Min(box.left, p.X); box.right = Math.Max(box.right, p.X);
                        box.top = Math.Min(box.top, p.Y); box.bottom = Math.Max(box.bottom, p.Y);
                    }
                    var nearby = source.Overlaps(box, box);
                    while (nearby.Next(out int other))
                    {
                        if (other == c) continue;
                        Rect64 bounds = source.bounds[other];
                        if (bounds.right < box.left || bounds.left > box.right || bounds.bottom < box.top || bounds.top > box.bottom) continue;
                        var vertices = source.rings[other].Query(box);
                        while (vertices.Next(out int vertex))
                        {
                            Point64 p = source.paths[other][vertex];
                            if (p.X < box.left || p.X > box.right || p.Y < box.top || p.Y > box.bottom) continue;
                            if (source.rings[c].Locate(p) != target.rings[c].Locate(p)) return false;
                        }
                    }
                }
            }
            return queued == 0 || CheckChords(source.paths, edges, arcs, queued);
        }

        struct FittedLine { public float2 center, direction; public float error; }
        struct FittedCorner
        {
            public int index, gap;
            public float2 point;
            public FittedLine left, right;
            public float score;
            public bool stableFlanks;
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
            float2 Project(float2 p, FittedLine line) => line.center + math.dot(p - line.center, line.direction) * line.direction;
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
            var proposals = new List<FittedCorner>();
            foreach (var candidate in DistanceContourFit.Propose(samples, fitted, candidates, flank, step, encloseCaps))
            {
                if (candidate.score >= float.MaxValue) continue;
                var corner = new FittedCorner {
                    index = candidate.index, gap = candidate.gap, point = candidate.point, score = candidate.score,
                    stableFlanks = candidate.stableFlanks,
                    left = new FittedLine { center = candidate.left.center, direction = candidate.left.direction, error = candidate.left.error },
                    right = new FittedLine { center = candidate.right.center, direction = candidate.right.direction, error = candidate.right.error }
                };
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
            var selected = new List<FittedCorner>();
            var occupied = new bool[n];
            foreach (FittedCorner proposal in proposals)
            {
                FittedCorner candidate = proposal;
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
                FittedCorner current = selected[c], next = selected[(c + 1) % selected.Count], previous = selected[(c + selected.Count - 1) % selected.Count];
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

        static void Orient(List<float2> points, NativeArray<Color32> input, int width, int height, int channel)
        {
            for (int i = 0; i + 1 < points.Count; i++)
            {
                float2 d = math.normalizesafe(points[i + 1] - points[i]);
                float2 normal = new float2(-d.y, d.x), mid = (points[i] + points[i + 1]) * .5f;
                float difference = Sample(mid + .1f * normal, input, width, height, channel) - Sample(mid - .1f * normal, input, width, height, channel);
                if (math.abs(difference) < .001f) continue;
                if (difference < 0) points.Reverse();
                return;
            }
        }

        static float Sample(float2 p, NativeArray<Color32> input, int width, int height, int channel)
        {
            p = math.clamp(p, 0, new float2(width - 1, height - 1));
            int x = (int)p.x, y = (int)p.y, x1 = math.min(x + 1, width - 1), y1 = math.min(y + 1, height - 1);
            return math.lerp(math.lerp(DistanceFieldSource.Value(input[y * width + x], channel), DistanceFieldSource.Value(input[y * width + x1], channel), math.frac(p.x)),
                math.lerp(DistanceFieldSource.Value(input[y1 * width + x], channel), DistanceFieldSource.Value(input[y1 * width + x1], channel), math.frac(p.x)), math.frac(p.y));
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

        static void BuildContourTrees(Geometry result, List<Feature> isolated,
            List<(List<float2> points, bool closed)> contours, int firstFitted, HashSet<int2> reliable,
            bool multi, bool unrestricted, List<Node> nodes, List<int> roots, List<float> cosines)
        {
            int offset = isolated.Count > 0 ? 1 : 0, pointCount = 0;
            foreach (var path in contours) pointCount = checked(pointCount + path.points.Count);
            using var paths = new NativeArray<EdgeRange>(contours.Count + offset, Allocator.TempJob);
            using var points = new NativeArray<EdgePoint>(pointCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using (DistanceFieldTiming.Measure("contour.prepareEdges"))
            {
                var packed = points.AsSpan();
                var ranges = paths.AsSpan();
                if (offset != 0) ranges[0] = new EdgeRange { featureCount = isolated.Count };
                int start = 0;
                for (int i = 0; i < contours.Count; i++)
                {
                    var (path, closed) = contours[i];
                    bool fitted = i >= firstFitted;
                    ranges[i + offset] = new EdgeRange { start = start, count = path.Count, closed = closed, fitted = fitted };
                    if (fitted && reliable.Count == 0)
                    {
                        foreach (var p in path) packed[start++] = new EdgePoint { p = p };
                    }
                    else
                    {
                        foreach (var p in path)
                            packed[start++] = new EdgePoint { p = p, supported = !fitted || reliable.Contains(CornerKey(p)) };
                    }
                }
                if (contours.Count > 0)
                    new PrepareEdgesJob { points = points, paths = paths, unrestricted = unrestricted, multi = multi }
                        .Schedule(paths.Length, 8).Complete();
            }

            int featureCount = 0, nodeCount = 0;
            var layout = paths.AsSpan();
            for (int i = 0; i < layout.Length; i++)
            {
                ref EdgeRange path = ref layout[i];
                if (path.featureCount == 0) continue;
                if (result.joins != null && path.fitted && path.closed)
                    CaptureJoins(result.joins, points.AsReadOnlySpan().Slice(path.start, path.count));
                path.firstFeature = featureCount;
                path.root = nodeCount;
                featureCount = checked(featureCount + path.featureCount);
                nodeCount = checked(nodeCount + LocalNodeCount(path.featureCount));
            }

            result.features = new NativeArray<Feature>(featureCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            if (featureCount == 0)
            {
                if (result.history != null) result.history.trees = null;
                return;
            }
            for (int i = 0; i < isolated.Count; i++) result.features[i] = isolated[i];
            using var local = new NativeArray<Node>(nodeCount, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var previous = result.history?.trees;
            if (previous != null)
            {
                for (int i = offset; i < layout.Length; i++)
                {
                    ref EdgeRange path = ref layout[i];
                    if (!path.CacheTree) continue;
                    var ring = contours[i - offset].points;
                    if (!previous.TryGetValue(ContourCache.Key(ring), out var tree) ||
                        !tree.Matches(ring, points.AsReadOnlySpan().Slice(path.start, path.count))) continue;
                    tree.CopyTo(path.firstFeature, path.root, result.features.AsSpan(), local.AsSpan());
                    path.cosine = tree.cosine;
                    path.reused = true;
                    result.history.reusedTrees++;
                }
            }
            if (multi) ColorContourEdges(contours, offset, layout, points.AsSpan());
            using (DistanceFieldTiming.Measure("geometry.localTrees"))
                new LocalTreesJob { paths = paths, points = points, features = result.features, nodes = local,
                    multi = multi, unrestricted = unrestricted }.Schedule(paths.Length, 4).Complete();
            if (result.history != null)
                SaveTrees(result.history, contours, offset, paths.AsReadOnlySpan(), points.AsReadOnlySpan(),
                    result.features.AsReadOnlySpan(), local.AsReadOnlySpan());
            nodes.Capacity = nodeCount + 3 * paths.Length;
            foreach (var node in local.AsReadOnlySpan()) nodes.Add(node);
            foreach (var path in paths.AsReadOnlySpan())
            {
                if (path.featureCount == 0) continue;
                roots.Add(path.root);
                cosines.Add(path.cosine);
            }
        }

        // The two incident segments are still adjacent here. The BVH reorders them.
        static void CaptureJoins(SharpJoinMap joins, ReadOnlySpan<EdgePoint> loop)
        {
            for (int i = 0; i < loop.Length && !joins.Full; i++)
            {
                var point = loop[i];
                if (!point.supported) continue;
                var prev = loop[i == 0 ? loop.Length - 1 : i - 1];
                var next = loop[i + 1 == loop.Length ? 0 : i + 1];
                float2 a = prev.direction, b = point.direction;
                float turn = a.x * b.y - a.y * b.x;
                // Only well-supported turns. Stop before either finite flank ends.
                if (math.abs(turn) < .02f || math.dot(a, b) > .5f) continue;
                float reach = math.min(math.distance(prev.p, point.p), math.distance(next.p, point.p));
                if (reach < 2) continue;
                joins.Add(point.p, math.min(6, reach - .5f), math.sign(turn), new float4(a.y, -a.x, b.y, -b.x));
            }
        }

        struct ColorWork
        {
            public int start;
            public List<float2> points;
            public List<int> corners;
            public int[] colors;

            public void Run() => colors = ColorDistanceContour(points, corners);
        }

        static void ColorContourEdges(List<(List<float2> points, bool closed)> contours, int offset,
            ReadOnlySpan<EdgeRange> paths, Span<EdgePoint> points)
        {
            // Stage only closed paths with corners. Workers operate on managed
            // inputs. Publish each batch in contour order before building trees.
            ColorWork[] batch = null;
            int count = 0;
            for (int i = offset; i < paths.Length; i++)
            {
                var path = paths[i];
                if (path.reused || !path.hasCorners || path.featureCount == 0) continue;
                batch ??= new ColorWork[math.min(contours.Count, 256)];
                ref var work = ref batch[count++];
                work.points = contours[i - offset].points;
                work.start = path.start;
                work.corners ??= new List<int>();
                work.corners.Clear();
                for (int j = 0; j < path.count; j++)
                    if (points[path.start + j].mask == 0) work.corners.Add(j);
                if (count == batch.Length)
                {
                    ColorBatch(batch, count, points);
                    count = 0;
                }
            }
            if (count > 0) ColorBatch(batch, count, points);
        }

        static void ColorBatch(ColorWork[] batch, int count, Span<EdgePoint> points)
        {
            if (count >= 32)
                System.Threading.Tasks.Parallel.For(0, count,
                    new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i => batch[i].Run());
            else
                for (int i = 0; i < count; i++) batch[i].Run();

            for (int i = 0; i < count; i++)
            {
                ref var work = ref batch[i];
                for (int j = 0; j < work.colors.Length; j++) points[work.start + j].mask = work.colors[j];
            }
        }

        // The contour list defines the order of roots, including ties between islands.
        // A preparation pass counts valid edges before assigning disjoint output ranges.
        internal struct EdgePoint
        {
            public float2 p, direction;
            public bool supported;
            public int mask;
        }

        struct EdgeRange
        {
            const int MaxUncachedFeatures = 64;
            public int start, count, firstFeature, featureCount, root;
            public bool closed, fitted, unresolved, hasCorners, explicitJoins, reused;
            public float cosine;
            public int EdgeCount => closed ? count : count - 1;
            // Rebuilding small trees in Burst is cheaper than copying them, except
            // when reuse also avoids MTSDF corner coloring.
            public bool CacheTree => fitted && closed && featureCount > 0 && (hasCorners || featureCount > MaxUncachedFeatures);
        }

        // The Editor's managed dot rounds once after both products. Rounding
        // each product to float in Burst moves some fitted joins by one ULP.
        static float EdgeDot(float2 a, float2 b) => (float)((double)a.x * b.x + (double)a.y * b.y);
        static float EdgeLength(float2 d) => math.sqrt(EdgeDot(d, d));
        static float2 EdgeDirection(float2 d)
        {
            float lengthSquared = EdgeDot(d, d);
            return lengthSquared > math.FLT_MIN_NORMAL ? d * math.rsqrt(lengthSquared) : default;
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct PrepareEdgesJob : IJobParallelFor
        {
            public NativeArray<EdgeRange> paths;
            // Each path owns its vertices, including the wrap from last to first.
            [NativeDisableParallelForRestriction] public NativeArray<EdgePoint> points;
            public bool unrestricted, multi;

            public void Execute(int index)
            {
                EdgeRange path = paths[index];
                int n = path.count, first = path.start;
                if (n == 0) return; // Isolated threshold samples already have point features.
                float perimeter = 0;
                int edges = 0;
                for (int i = 0; i < path.EdgeCount; i++)
                {
                    var p = points[first + i];
                    float2 d = points[first + (i + 1) % n].p - p.p;
                    p.direction = EdgeDirection(d);
                    if (math.lengthsq(p.direction) >= .5f) edges++;
                    if (!unrestricted && !path.fitted && path.closed) perimeter += EdgeLength(d);
                    points[first + i] = p;
                }

                // Guarded joins require support on the final boundary after union.
                path.unresolved = !unrestricted && !path.fitted && path.closed && perimeter < 4;
                for (int i = 0; i < n; i++)
                {
                    var p = points[first + i];
                    float2 incoming = points[first + (i + n - 1) % n].direction;
                    if (!unrestricted)
                        p.supported = p.supported && !path.unresolved &&
                            HasSupport(path, i, -1, incoming) && HasSupport(path, i, 1, p.direction);
                    bool corner = multi && path.closed && (!path.fitted || p.supported) &&
                        EdgeDot(incoming, p.direction) < .8660254f;
                    path.hasCorners |= corner;
                    p.mask = corner ? 0 : 7;
                    points[first + i] = p;
                }
                // Only fitted loops have redundant joins. Raw paths include coincident
                // zero-area contacts whose distinct pairs of rays must stay explicit.
                path.explicitJoins = !multi && (!unrestricted || !path.closed || !path.fitted);
                path.featureCount = path.explicitJoins ? 2 * edges + (path.closed ? 0 : 1) : edges;
                paths[index] = path;
            }

            bool HasSupport(EdgeRange path, int i, int step, float2 direction)
            {
                float length = 0;
                for (int k = 0; k < path.EdgeCount; k++)
                {
                    int j = i + step;
                    if (!path.closed && (j < 0 || j >= path.count)) return false;
                    j = (j + path.count) % path.count;
                    float2 d = step * (points[path.start + j].p - points[path.start + i].p);
                    float distance = EdgeLength(d);
                    if (distance > .000001f)
                    {
                        if (EdgeDot(d / distance, direction) < .995f) return false;
                        length += distance;
                        if (length >= 2) return true;
                    }
                    i = j;
                }
                return false;
            }
        }

        // At the last full level the groups have eight or more features each.
        // Every group longer than eight splits once more. A full binary tree with
        // L leaves occupies 2L-1 consecutive slots in pre-order.
        static int LocalNodeCount(int count)
        {
            if (count <= 8) return 1;
            int groups = 1 << math.floorlog2(count / 8);
            int leaves = groups + math.min(groups, count - 8 * groups);
            return 2 * leaves - 1;
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct LocalTreesJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<EdgePoint> points;
            public NativeArray<EdgeRange> paths;
            // Prefix sums assign a separate feature slice and subtree to each job.
            [NativeDisableParallelForRestriction] public NativeArray<Feature> features;
            [NativeDisableParallelForRestriction] public NativeArray<Node> nodes;
            public bool unrestricted, multi;

            public void Execute(int index)
            {
                EdgeRange path = paths[index];
                if (path.reused || path.featureCount == 0) return;
                float cosine = 1;
                int first = path.start, n = path.count, write = path.firstFeature;
                if (n != 0)
                {
                    for (int i = 0; i < path.EdgeCount; i++)
                    {
                        int j = (i + 1) % n;
                        EdgePoint a = points[first + i], b = points[first + j];
                        float2 direction = a.direction;
                        if (math.lengthsq(direction) < .5f) continue;
                        float2 prev = i > 0 || path.closed ? points[first + (i + n - 1) % n].direction : direction;
                        float2 next = j + 1 < n || path.closed ? b.direction : direction;
                        int flags = (a.supported ? 0 : NoStartExtension) | (b.supported ? 0 : NoEndExtension);
                        features[write++] = new Feature { a = a.p, b = b.p, previousDirection = prev, nextDirection = next,
                            color = (path.unresolved ? 7 | UnresolvedContour : a.mask) | flags };
                        if (multi)
                        {
                            cosine = math.min(cosine, math.sqrt(math.max(0, (1 + EdgeDot(prev, direction)) * .5f)));
                            cosine = math.min(cosine, math.sqrt(math.max(0, (1 + EdgeDot(direction, next)) * .5f)));
                        }
                        else if (path.explicitJoins)
                            features[write++] = new Feature { a = a.p, b = a.p, previousDirection = prev, nextDirection = direction,
                                color = path.unresolved ? UnresolvedContour : 0, vertex = !path.closed && i == 0 ? 2 : 1 };
                    }
                    if (!multi && !path.closed)
                    {
                        float2 end = points[first + n - 1].p;
                        float2 direction = points[first + n - 2].direction;
                        features[write] = new Feature { a = end, b = end, previousDirection = direction, nextDirection = direction, vertex = 3 };
                    }
                }
                else if (multi) cosine = math.sqrt(.5f);
                int cursor = path.root;
                float lower = BuildLocalTree(path.firstFeature, path.featureCount, ref cursor);
                // Keep the original angular bound when it is tighter than the
                // conservative bound for endpoints that can actually extend.
                path.cosine = multi ? math.max(cosine, lower) : unrestricted ? lower : 1;
                paths[index] = path;
            }

            float BuildLocalTree(int start, int count, ref int cursor)
            {
                int id = cursor++;
                Node node = PartitionFeatures(features.AsSpan().Slice(start, count), 8);
                node.start = start;
                node.count = count;
                if (count > 8)
                {
                    float left = BuildLocalTree(start, count / 2, ref cursor);
                    node.right = cursor;
                    float right = BuildLocalTree(start + count / 2, count - count / 2, ref cursor);
                    node.start = node.count = 0;
                    node.lowerScale = math.min(left, right);
                    if (multi) node.ChannelMask = nodes[id + 1].ChannelMask | nodes[node.right].ChannelMask;
                }
                else if (multi || unrestricted)
                {
                    // Only enabled endpoints can reduce the finite-distance bound.
                    float scale = 1;
                    int mask = 0;
                    for (int i = start; i < start + count; i++)
                    {
                        Feature f = features[i];
                        if (multi) mask |= f.vertex != 0 ? 7 : f.color & 7;
                        if (f.vertex != 0 || (f.color & UnresolvedContour) != 0 ||
                            (f.color & (NoStartExtension | NoEndExtension)) == (NoStartExtension | NoEndExtension)) continue;
                        float2 direction = EdgeDirection(f.b - f.a);
                        if ((f.color & NoStartExtension) == 0)
                            scale = math.min(scale, .5f * EdgeLength(f.previousDirection + direction));
                        if ((f.color & NoEndExtension) == 0)
                            scale = math.min(scale, .5f * EdgeLength(direction + f.nextDirection));
                    }
                    node.lowerScale = math.max(0, scale - .0001f);
                    if (multi) node.ChannelMask = mask;
                }
                nodes[id] = node;
                return node.lowerScale;
            }
        }

        // Both levels must use the same midpoint keys, half splits and tie
        // order as the managed tree. Only the number of features per leaf differs.
        static Node PartitionFeatures(Span<Feature> items, int leafSize)
        {
            float2 min = new float2(float.MaxValue), max = new float2(-float.MaxValue);
            foreach (var f in items)
            {
                min = math.min(min, f.Minimum);
                max = math.max(max, f.Maximum);
            }
            if (items.Length > leafSize)
            {
                var order = new FeatureComparer { axis = max.x - min.x > max.y - min.y ? 0 : 1 };
                SortLocalFeatures(items, order, 2 * (1 + math.floorlog2(items.Length)));
            }
            return new Node { minimum = min, maximum = max };
        }

        // MTSDF resolves close channel distances in traversal order. NativeSort
        // and Array.Sort can permute equal keys differently at the heap cutoff.
        // Match the Editor's range-based depth budget and stop sifting on equality.
        static void SortLocalFeatures(Span<Feature> items, FeatureComparer order, int depth)
        {
            while (items.Length > 16)
            {
                if (depth-- == 0)
                {
                    for (int i = items.Length / 2 - 1; i >= 0; i--) Sift(items, i, order);
                    while (items.Length > 1)
                    {
                        Swap(items, 0, items.Length - 1);
                        items = items.Slice(0, items.Length - 1);
                        Sift(items, 0, order);
                    }
                    return;
                }

                int last = items.Length - 1, mid = last / 2;
                if (order.Compare(items[0], items[mid]) > 0) Swap(items, 0, mid);
                if (order.Compare(items[0], items[last]) > 0) Swap(items, 0, last);
                if (order.Compare(items[mid], items[last]) > 0) Swap(items, mid, last);
                Feature pivot = items[mid];
                Swap(items, mid, last - 1);
                int left = 0, right = last - 1;
                while (true)
                {
                    while (order.Compare(items[++left], pivot) < 0) { }
                    while (order.Compare(pivot, items[--right]) < 0) { }
                    if (left >= right) break;
                    Swap(items, left, right);
                }
                Swap(items, left, last - 1);
                SortLocalFeatures(items.Slice(left + 1), order, depth);
                items = items.Slice(0, left);
            }
            // The three-item sorting network can reorder ties differently from insertion.
            if (items.Length == 3)
            {
                if (order.Compare(items[0], items[1]) > 0) Swap(items, 0, 1);
                if (order.Compare(items[0], items[2]) > 0) Swap(items, 0, 2);
                if (order.Compare(items[1], items[2]) > 0) Swap(items, 1, 2);
                return;
            }
            for (int i = 1; i < items.Length; i++)
            {
                Feature value = items[i];
                int j = i;
                while (j > 0 && order.Compare(value, items[j - 1]) < 0)
                {
                    items[j] = items[j - 1];
                    j--;
                }
                items[j] = value;
            }
        }

        static void Sift(Span<Feature> items, int parent, FeatureComparer order)
        {
            Feature value = items[parent];
            while (parent < items.Length / 2)
            {
                int child = 2 * parent + 1;
                if (child + 1 < items.Length && order.Compare(items[child], items[child + 1]) < 0) child++;
                if (order.Compare(value, items[child]) >= 0) break;
                items[parent] = items[child];
                parent = child;
            }
            items[parent] = value;
        }

        static void Swap(Span<Feature> items, int a, int b)
        {
            Feature temp = items[a];
            items[a] = items[b];
            items[b] = temp;
        }

        struct FeatureComparer : IComparer<Feature>
        {
            public int axis;
            public int Compare(Feature a, Feature b) => (a.a[axis] + a.b[axis]).CompareTo(b.a[axis] + b.b[axis]);
        }
        static readonly IComparer<Feature> CompareFeaturesX = new FeatureComparer { axis = 0 };
        static readonly IComparer<Feature> CompareFeaturesY = new FeatureComparer { axis = 1 };

        static void BuildTree(Feature[] features, int start, int count, List<Node> nodes)
        {
            float2 minimum = new float2(float.MaxValue), maximum = new float2(-float.MaxValue);
            for (int i = start; i < start + count; i++) { minimum = math.min(minimum, features[i].Minimum); maximum = math.max(maximum, features[i].Maximum); }
            int index = nodes.Count;
            nodes.Add(new Node { minimum = minimum, maximum = maximum, start = start, count = count });
            if (count > 8)
            {
                Array.Sort(features, start, count, maximum.x - minimum.x > maximum.y - minimum.y ? CompareFeaturesX : CompareFeaturesY);
                BuildTree(features, start, count / 2, nodes);
                int right = nodes.Count;
                BuildTree(features, start + count / 2, count - count / 2, nodes);
                nodes[index] = new Node { minimum = minimum, maximum = maximum, right = right };
            }
        }

        internal static float Median(float3 v) => math.max(math.min(v.x, v.y), math.min(math.max(v.x, v.y), v.z));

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
            [ReadOnly] public NativeArray<byte> signChanges;
            [ReadOnly] public NativeArray<Feature> features;
            [ReadOnly] public NativeArray<Node> nodes;
            [WriteOnly] public NativeArray<float> output;
            public int width, channel;
            public byte threshold;
            public DistanceMetric metric;
            public void Execute(int index)
            {
                bool inside = DistanceFieldSource.IsObject(input[index], channel, threshold);
                if (signChanges.Length > 0 && signChanges[index] != 0) inside = !inside;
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
                SelectRoots(tile, width, height, nodes, spatialTree, out int2 min, out int2 end, ref slots);
                // Each scheduled tile owns a disjoint rectangle of the output.
                for (int y = min.y; y < end.y; y++)
                for (int x = min.x; x < end.x; x++)
                {
                    int index = y * width + x;
                    bool inside = DistanceFieldSource.IsObject(input[index], channel, threshold);
                    if (signChanges.Length > 0 && signChanges[index] != 0) inside = !inside;
                    float2 point = new float2(x, y);
                    float distance = unrestricted
                        ? EvaluateUnrestrictedSharp(point, features, nodes, roots, cornerIndices, corners, inside, minimumCosine, ref slots)
                        : EvaluateSharpContours(point, features, nodes, roots, miterLimit, inside, 1 / minimumCosine,
                            cornerIndices, corners);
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
                SelectRoots(tile, width, height, nodes, spatialTree, out int2 min, out int2 end, ref slots);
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
                float bound = math.length(math.max(math.max(node.minimum - p, p - node.maximum), 0));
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
            // BuildTree and BuildLocalTree halve ranges down to eight features.
            // Even int.MaxValue takes at most 28 splits plus the current node.
            Span<int> stack = stackalloc int[32];
            int top = 0;
            stack[top++] = root;
            while (top > 0)
            {
                int nodeId = stack[--top];
                Node node = nodes[nodeId];
                float2 gap = math.max(math.max(node.minimum - p, p - node.maximum), 0);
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
                    int left = nodeId + 1, right = node.right;
                    float leftGap = math.lengthsq(math.max(math.max(nodes[left].minimum - p, p - nodes[left].maximum), 0));
                    float rightGap = math.lengthsq(math.max(math.max(nodes[right].minimum - p, p - nodes[right].maximum), 0));
                    stack[top++] = leftGap < rightGap ? right : left;
                    stack[top++] = leftGap < rightGap ? left : right;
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
                        float euclidean = math.length(t <= 0 ? r : t >= 1 ? p - f.b : r - t * delta);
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
                        best = math.min(best, math.length(t <= 0 ? r : t >= 1 ? p - f.b : r - t * delta));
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

        static float EvaluateUnrestrictedSharp(float2 p, NativeArray<Feature> features, NativeArray<Node> nodes,
            NativeArray<int> roots, NativeArray<int2> indices, NativeArray<CornerParameters> corners, bool inside,
            float minimumCosine, ref FixedList512Bytes<int> slots)
        {
            float best = EmptyDistance;
            var stack = new FixedList128Bytes<int>();
            int count = slots.Length == 0 ? roots.Length : slots.Length;
            for (int k = 0; k < count; k++)
            {
                int root = slots.Length == 0 ? k : slots[k];
                Node group = nodes[roots[root]];
                if (group.GroupSize != 0)
                {
                    if (math.length(math.max(math.max(group.minimum - p, p - group.maximum), 0)) * minimumCosine > best)
                        k += group.GroupSize;
                    continue;
                }
                stack.Add(roots[root]);
                while (stack.Length > 0)
                {
                    int last = stack.Length - 1, id = stack[last]; stack.RemoveAt(last);
                    Node node = nodes[id];
                    float scale = math.max(minimumCosine, node.lowerScale);
                    if (math.length(math.max(math.max(node.minimum - p, p - node.maximum), 0)) * scale > best) continue;
                    if (node.count == 0)
                    {
                        int left = id + 1, right = node.right;
                        bool nearLeft = math.lengthsq(math.max(math.max(nodes[left].minimum - p, p - nodes[left].maximum), 0)) <
                            math.lengthsq(math.max(math.max(nodes[right].minimum - p, p - nodes[right].maximum), 0));
                        stack.Add(nearLeft ? right : left);
                        stack.Add(nearLeft ? left : right);
                        continue;
                    }
                    for (int i = node.start; i < node.start + node.count; i++)
                    {
                        Feature f = features[i];
                        if (f.vertex != 0 && f.vertex != 4) continue;
                        float2 d = f.b - f.a, r = p - f.a;
                        float len2 = math.lengthsq(d), t = len2 > 1e-12f ? math.dot(r, d) / len2 : 0;
                        float finite = math.length(t <= 0 ? r : t >= 1 ? p - f.b : r - t * d);
                        float candidate = finite;
                        if (f.vertex == 0 && (t < 0 || t > 1))
                        {
                            int cornerIndex = t < 0 ? indices[i].x : indices[i].y;
                            if (cornerIndex >= 0)
                            {
                                CornerParameters corner = corners[cornerIndex];
                                float2 delta = t < 0 ? r : p - f.b;
                                if (corner.valid != 0 && corner.inside == (inside ? 1 : 0) &&
                                    math.dot(delta, corner.incoming) >= 0 && math.dot(delta, corner.outgoing) <= 0)
                                {
                                    candidate = inside ? math.max(-math.dot(delta, corner.normal1), -math.dot(delta, corner.normal2))
                                        : math.max(math.dot(delta, corner.normal1), math.dot(delta, corner.normal2));
                                }
                            }
                        }
                        best = math.min(best, math.max(0, candidate));
                    }
                }
            }
            return best;
        }

        static float EvaluateSharpContours(float2 p, NativeArray<Feature> features, NativeArray<Node> nodes,
            NativeArray<int> roots, float miterLimit, bool inside, float safetyLimit,
            NativeArray<int2> cornerIndices, NativeArray<CornerParameters> corners)
        {
            float best = EmptyDistance;
            for (int i = 0; i < roots.Length; i++)
            {
                Node node = nodes[roots[i]];
                float bound = math.length(math.max(math.max(node.minimum - p, p - node.maximum), 0));
                if (bound / safetyLimit > best) { i += node.GroupSize; continue; }
                if (node.GroupSize != 0) continue;
                // Resolve finite ownership WITHIN each closed boundary first, then
                // combine its artistic distance. Choosing one Euclidean-nearest island
                // before its join evaluation makes ordinary offset unions discontinuous.
                best = math.min(best, EvaluateSharp(p, features, nodes, miterLimit, inside, roots[i], cornerIndices, corners));
            }
            return best;
        }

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

        // Select by distance to FINITE geometry first. A remote supporting line
        // must not win merely because its angular distance is very small.
        static float EvaluateSharp(float2 p, NativeArray<Feature> features, NativeArray<Node> nodes,
            float miterLimit, bool inside, int root,
            NativeArray<int2> cornerIndices, NativeArray<CornerParameters> corners)
        {
            float nearest = EmptyDistance, result = EmptyDistance;
            var stack = new FixedList128Bytes<int>(); stack.Add(root);
            while (stack.Length > 0)
            {
                int last=stack.Length-1,id=stack[last];stack.RemoveAt(last);
                Node node=nodes[id];
                if (math.length(math.max(math.max(node.minimum-p,p-node.maximum),0)) > nearest+.00001f) continue;
                if (node.count==0) { stack.Add(node.right);stack.Add(id+1);continue; }
                for (int i=node.start;i<node.start+node.count;i++)
                {
                    Feature f=features[i];
                    if (f.vertex!=0 && f.vertex!=4) continue;
                    float2 d=f.b-f.a,r=p-f.a;
                    float len2=math.lengthsq(d),t=len2>1e-12f?math.dot(r,d)/len2:0;
                    float finite=math.length(t<=0?r:t>=1?p-f.b:r-t*d);
                    if (finite > nearest+.00001f) continue;
                    float artistic=finite;
                    if (f.vertex == 0 && (t < 0 || t > 1))
                    {
                        int cornerIndex = t < 0 ? cornerIndices[i].x : cornerIndices[i].y;
                        if (cornerIndex >= 0)
                        {
                            CornerParameters corner = corners[cornerIndex];
                            float2 delta = t < 0 ? r : p - f.b;
                            if (corner.valid != 0 && corner.inside == (inside ? 1 : 0) &&
                                math.dot(delta, corner.incoming) >= 0 && math.dot(delta, corner.outgoing) <= 0)
                            {
                                artistic = corner.miterRatio > miterLimit ? math.abs(math.dot(delta, corner.bisector)) / corner.cosine
                                    : inside ? math.max(-math.dot(delta, corner.normal1), -math.dot(delta, corner.normal2))
                                    : math.max(math.dot(delta, corner.normal1), math.dot(delta, corner.normal2));
                                artistic = GuardProjection(artistic, finite, corner.cosine);
                            }
                        }
                    }
                    // Equal finite distances may involve a separate microcomponent.
                    // Prefer the conservative tie rather than inventing a new ray.
                    if (finite < nearest-.00001f) { nearest=finite;result=artistic; }
                    else { nearest=math.min(nearest,finite);result=math.max(result,artistic); }
                }
            }
            return result;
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
