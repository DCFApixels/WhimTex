using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace DCFApixels.WhimTex
{
    internal static partial class ArtisticDistanceField
    {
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
                using var corners = new NativeHashSet<uint2>(reliable.Count, Allocator.TempJob);
                foreach (var key in reliable) corners.Add(SpatialKey((uint2)key));
                var packed = points.AsSpan();
                var ranges = paths.AsSpan();
                if (offset != 0) ranges[0] = new EdgeRange { featureCount = isolated.Count };
                int start = 0;
                for (int i = 0; i < contours.Count; i++)
                {
                    var (path, closed) = contours[i];
                    bool fitted = i >= firstFitted;
                    ranges[i + offset] = new EdgeRange { start = start, count = path.Count, closed = closed, fitted = fitted };
                    foreach (var p in path) packed[start++] = new EdgePoint { p = p };
                }
                if (contours.Count > 0)
                    new PrepareEdgesJob { points = points, paths = paths, corners = corners, unrestricted = unrestricted, multi = multi }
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
            result.history?.RestoreTrees(contours, offset, layout, points.AsReadOnlySpan(), result.features.AsSpan(), local.AsSpan());
            if (multi)
                using (DistanceFieldTiming.Measure("geometry.edgeColors"))
                    new ColorContoursJob { paths = paths, points = points }.Schedule(paths.Length, 8).Complete();
            using (DistanceFieldTiming.Measure("geometry.localTrees"))
                new LocalTreesJob { paths = paths, points = points, features = result.features, nodes = local,
                    multi = multi, unrestricted = unrestricted }.Schedule(paths.Length, 4).Complete();
            result.history?.SaveTrees(contours, offset, paths.AsReadOnlySpan(), points.AsReadOnlySpan(),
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

        // The contour list defines the order of roots, including ties between islands.
        // A preparation pass counts valid edges before assigning disjoint output ranges.
        internal struct EdgePoint
        {
            public float2 p, direction;
            public bool supported;
            public int mask;
        }

        internal struct EdgeRange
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

        // Grid-aligned coordinates share low bits. Both operations are bijections,
        // so mixing them for the native hash buckets preserves exact equality.
        static uint2 SpatialKey(uint2 bits)
        {
            uint2 key = bits * 0x9E3779B9u;
            return key ^ (key >> 16);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct PrepareEdgesJob : IJobParallelFor
        {
            public NativeArray<EdgeRange> paths;
            [ReadOnly] public NativeHashSet<uint2> corners;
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
                    p.supported = !path.fitted || corners.Contains(SpatialKey((uint2)CornerKey(p.p)));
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

        // One traversal per tile. The farthest corner of any nonempty contour
        // box bounds its finite distance everywhere in the tile. A segment
        // covers at least two RGB channels, so this also bounds the median.
        // Keep an outward margin for float arithmetic and channel tie tolerance.
        static void SelectRoots(int index, int width, int height, NativeArray<Node> nodes,
            int tree, NativeArray<int> roots, NativeArray<Feature> features,
            out int2 min, out int2 end, ref FixedList512Bytes<int> slots)
        {
            int columns = (width + TileSize - 1) / TileSize;
            min = new int2(index % columns, index / columns) * TileSize;
            end = math.min(min + TileSize, new int2(width, height));
            if (tree < 0) return;
            int2 max = end - 1;
            float upper = EmptyDistance * EmptyDistance;
            Span<int> stack = stackalloc int[32];
            int top = 0;
            stack[top++] = tree;
            while (top > 0)
            {
                int id = stack[--top];
                Node node = nodes[id];
                float factor = node.lowerScale;
                if (math.lengthsq(node.Gap(min, max)) * factor * factor > upper) continue;
                if (node.count == 0)
                {
                    PushChildren(min, max, nodes, id, node.right, stack, ref top);
                    continue;
                }

                float2 far = math.max(node.maximum - min, max - node.minimum);
                upper = math.min(upper, math.lengthsq(far) * 1.0001f + .0001f);
                if (slots.Length == 0)
                    upper = TightenTileBound(nodes, roots[node.start], features, min, max, upper);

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

        // A real endpoint bounds every pixel in the tile more tightly than a
        // large contour box. Descend just once, for the first spatial leaf.
        // Picking a suboptimal leaf only affects how many roots we can reject.
        static float TightenTileBound(NativeArray<Node> nodes, int id, NativeArray<Feature> features,
            int2 min, int2 max, float upper)
        {
            Node node = nodes[id];
            while (node.count == 0)
            {
                int left = id + 1, right = node.right;
                id = math.lengthsq(nodes[left].Gap(min, max)) < math.lengthsq(nodes[right].Gap(min, max)) ? left : right;
                node = nodes[id];
            }
            for (int i = node.start; i < node.start + node.count; i++)
            {
                Feature f = features[i];
                // Join helpers are not finite segments. For the median we
                // need an isolated point or an edge covering at least two channels.
                if (f.vertex != 4 && (f.vertex != 0 || math.countbits(f.color & 7) < 2)) continue;
                float2 far = math.max(f.a - min, max - f.a);
                upper = math.min(upper, math.lengthsq(far) * 1.0001f + .0001f);
            }
            return upper;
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
            indices = new NativeArray<int2>(map, allocator);
            corners = new NativeArray<CornerParameters>(count, allocator);
            if (count > 0) new CornerParametersJob { features = features, indices = indices, corners = corners }
                .Schedule(features.Length, 64).Complete();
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

    }
}
