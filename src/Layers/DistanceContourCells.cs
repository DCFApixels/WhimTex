using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal struct DistanceContourCell
    {
        public int x, y;
        public float4 values;
    }

    internal static class DistanceContourCells
    {
        // Bound the temporary stream independently of canvas area. Main-thread
        // welding still consumes cells in the original row/column order.
        internal const int CellsPerBatch = 65536;

        internal static NativeStream Extract(NativeArray<Color32> input, int width, int height,
            byte threshold, int channel, int firstRow, int rowCount)
        {
            if (width < 1 || height < 1 || (long)width * height != input.Length
                || channel < 0 || channel > 4 || firstRow < 0 || rowCount < 1
                || (long)firstRow + rowCount > height - 1)
                throw new ArgumentOutOfRangeException(nameof(rowCount), "Invalid contour row range.");
            var cells = new NativeStream(rowCount, Allocator.TempJob);
            try
            {
                using (DistanceFieldTiming.Measure("contour.scanJobs"))
                    new ExtractRowsJob { input = input, writer = cells.AsWriter(), width = width,
                        firstRow = firstRow, threshold = threshold, channel = channel }
                        .Schedule(rowCount, 1).Complete();
                return cells;
            }
            catch { cells.Dispose(); throw; }
        }

        // No fast-math reassociation: threshold ties and channel values are part
        // of the contour contract. Interpolation/decider/welding stay unchanged.
        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct ExtractRowsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Color32> input;
            public NativeStream.Writer writer;
            public int width, firstRow, channel;
            public byte threshold;
            static float Value(Color32 color, int channel)
            {
                // The managed float-returning luminance expression retains wider
                // intermediates before rounding its return value. Explicit double
                // products preserve that boundary in Burst as well; coefficients
                // remain the original float constants, not new double constants.
                if (channel == 4)
                    return (float)((double)0.2126f * color.r + (double)0.7152f * color.g + (double)0.0722f * color.b);
                return DistanceFieldSource.Value(color, channel);
            }
            public void Execute(int row)
            {
                int y = firstRow + row;
                writer.BeginForEachIndex(row);
                float a = Value(input[y * width], channel) - threshold;
                float d = Value(input[(y + 1) * width], channel) - threshold;
                for (int x = 0; x + 1 < width; x++)
                {
                    float b = Value(input[y * width + x + 1], channel) - threshold;
                    float c = Value(input[(y + 1) * width + x + 1], channel) - threshold;
                    bool side = a > 0;
                    if (side != (b > 0) || side != (c > 0) || side != (d > 0))
                        writer.Write(new DistanceContourCell { x = x, y = y, values = new float4(a, b, c, d) });
                    a = b; d = c;
                }
                writer.EndForEachIndex();
            }
        }
    }

    internal static partial class ArtisticDistanceField
    {
        struct Link { public int a, b; }
        // Keep the two ordinary links inline. Only threshold contacts need a
        // longer list, and splitting replaces them with degree-one/two vertices.
        struct Vertex
        {
            public float2 point;
            public int first, second;
            public List<int> branch;

            public void Add(int link)
            {
                if (first < 0) first = link;
                else if (second < 0) second = link;
                else (branch ??= new List<int>(4) { first, second }).Add(link);
            }
        }

        // Only the trace owns these buffers. No entry escapes into the cached contours.
        sealed class TraceBuffer : IDisposable
        {
            public Vertex[] vertices = new Vertex[256];
            public readonly List<Link> links = new List<Link>();
            public int count;

            public void AddVertex(Vertex vertex)
            {
                if (count == vertices.Length) Array.Resize(ref vertices, count * 2);
                vertices[count++] = vertex;
            }

            public void Dispose()
            {
                const int limit = 65536;
                if (vertices.Length > limit || links.Capacity > limit) return;
                count = 0;
                links.Clear();
                System.Threading.Interlocked.CompareExchange(ref spareTrace, this, null);
            }
        }

        static TraceBuffer spareTrace;

        static void ReadRows(NativeArray<Color32> input, int width, int height, byte threshold, int channel,
            TraceBuffer trace, ContourCache history, int start, int end, int[] offsets, int reusedLinks)
        {
            var links = trace.links;
            using var extraction = DistanceFieldTiming.Measure("contour.extract");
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
                int id = trace.count;
                // Horizontal and vertical crossings can coincide exactly at a
                // threshold pixel. All incident edges must share that vertex.
                if (point.x == math.floor(point.x) && point.y == math.floor(point.y))
                {
                    centers ??= new Dictionary<int, int>();
                    int key = (int)point.y * width + (int)point.x;
                    if (centers.TryGetValue(key, out int existing)) id = existing;
                    else centers.Add(key, id);
                }
                if (id == trace.count) trace.AddVertex(new Vertex { point = point, first = -1, second = -1 });
                edge = (row + 1, id);
                return id;
            }
            void AddLink(int a, int b)
            {
                var vertices = trace.vertices;
                if (a == b || math.lengthsq(vertices[a].point - vertices[b].point) < 1e-12f) return;
                int id = links.Count;
                links.Add(new Link { a = a, b = b });
                vertices[a].Add(id); vertices[b].Add(id);
            }
            int rowsPerBatch = math.max(1, DistanceContourCells.CellsPerBatch / math.max(1, width - 1));
            for (int firstRow = start; firstRow < end; firstRow += rowsPerBatch)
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
                    if (offsets != null) offsets[firstRow + row + 1] = links.Count;
                    reader.EndForEachIndex();
                }
            }
        }

        static List<List<float2>> TraceContours(NativeArray<Color32> input, int width, int height, byte threshold,
            int channel, DistanceMetric metric, ContourCache history, List<Feature> features,
            List<(List<float2> points, bool closed)> paths, out bool useAdaptiveSharp)
        {
            useAdaptiveSharp = paths != null;
            var contours = new List<List<float2>>();
            int reusedLinks = history?.Prefix(contours) ?? 0;
            using var trace = System.Threading.Interlocked.Exchange(ref spareTrace, null) ?? new TraceBuffer();
            var links = trace.links;
            // The ordinary prefix path already saved any unchanged whole rings.
            // Only switch to strips when all links are available in this walk.
            bool candidate = useAdaptiveSharp && height >= 256 && history?.active != null &&
                !history.stripsDisabled && reusedLinks == 0;
            var offsets = candidate ? new int[height] : null;
            ReadRows(input, width, height, threshold, channel, trace, history,
                history?.first ?? 0, history?.end ?? height - 1, offsets, reusedLinks);
            if (candidate && (history.strips != null || (links.Count >= 6000 && history.LongRun())))
            {
                bool stitched;
                using (DistanceFieldTiming.Measure("contour.traceFit"))
                    stitched = TryTraceStrips(history, trace, offsets, contours, input, width, height, channel);
                if (stitched)
                {
                    history.FinishTrace(contours, true);
                    return contours;
                }
                bool needsFullTrace = history.strips != null && (history.first != 0 || history.end != height - 1);
                history.DisableStrips();
                if (needsFullTrace)
                {
                    trace.count = 0;
                    links.Clear();
                    ReadRows(input, width, height, threshold, channel, trace, history, 0, height - 1, null, 0);
                }
            }

            using var timing = DistanceFieldTiming.Measure("contour.traceFit");
            // With degree two everywhere, each component is one cycle. Its
            // first visited link also marks the entire vertex as processed.
            bool cycles = true;
            for (int i = 0; i < trace.count; i++)
            {
                ref var vertex = ref trace.vertices[i];
                if (vertex.second >= 0 && vertex.branch == null) continue;
                cycles = false;
                break;
            }
            if (!cycles)
            {
                SplitTouchingBranches(trace, input, width, height, threshold, channel);
                foreach (var vertex in trace.vertices.AsSpan(0, trace.count))
                    if (vertex.first < 0)
                        features.Add(new Feature { a = vertex.point, b = vertex.point, vertex = 4, color = 7 });
            }
            var vertices = trace.vertices;
            var visited = new bool[links.Count];
            for (int pass = cycles ? 1 : 0; pass < 2; pass++)
            for (int v = 0; v < trace.count; v++)
            {
                ref var vertex = ref vertices[v];
                if (cycles ? visited[vertex.first] : pass == 0 && vertex.second >= 0) continue;
                for (int slot = 0; slot < 2; slot++)
                {
                    int firstLink = slot == 0 ? vertex.first : vertex.second;
                    if (firstLink < 0 || visited[firstLink]) continue;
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
                        // After splitting, the incoming link leaves at most one choice.
                        ref var next = ref vertices[current];
                        linkId = next.first == linkId ? next.second : next.first;
                        if (linkId < 0) break;
                    }
                    if (path.Count < 2) continue;
                    Orient(path, input, width, height, channel);
                    if (closed && path.Count >= 3 && math.abs(SignedArea(path)) > 1e-8f) contours.Add(path);
                    // Zero-area threshold contours are lines/point contacts, not filled
                    // polygons. A boolean region operation must not erase their boundary.
                    else
                    {
                        if (!closed) useAdaptiveSharp = false;
                        path = Simplify(path, closed, metric);
                        if (paths == null) AddSimpleFeatures(path, closed, metric, features);
                        else paths.Add((path, closed));
                    }
                }
            }
            // Closed-loop coverage alone cannot explain an open foreground that
            // crosses the canvas edge. Keep the raw geometry in that case.
            history?.FinishTrace(contours, cycles && paths?.Count == 0);
            if (useAdaptiveSharp) return contours;
            history?.ClearPrepared();
            return FitContours(contours, metric);
        }

        static void SplitTouchingBranches(TraceBuffer trace,
            NativeArray<Color32> input, int width, int height, byte threshold, int channel)
        {
            var links = trace.links;
            for (int v = 0; v < trace.count; v++)
            {
                var ordered = trace.vertices[v].branch;
                if (ordered == null) continue;
                Vertex vertex = trace.vertices[v];
                int Other(int link) => links[link].a == v ? links[link].b : links[link].a;
                float2 Direction(int link) => math.normalizesafe(trace.vertices[Other(link)].point - vertex.point);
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
                for (int k = 0; k < pairs.Count; k++)
                {
                    int id = k == 0 ? v : trace.count;
                    var split = new Vertex { point = vertex.point, first = pairs[k].x, second = pairs[k].y };
                    if (k == 0) trace.vertices[v] = split;
                    else trace.AddVertex(split);
                    for (int c = 0; c < 2; c++)
                    {
                        int linkId = pairs[k][c];
                        if (linkId < 0) continue;
                        Link link = links[linkId];
                        if (link.a == v) link.a = id; else link.b = id;
                        links[linkId] = link;
                    }
                }
            }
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
    }
}
