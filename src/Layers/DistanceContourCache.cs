using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal static partial class ArtisticDistanceField
    {
        // One previous revision per retained field. The owner checks all geometry
        // settings and compares the actual post-FX channel before calling Begin.
        internal sealed class ContourCache
        {
            const int Limit = 32 * 1024 * 1024;
            internal int Bytes { get; private set; }
            internal int reusedPaths, reusedFits, reusedTrees, reusedBands, reusedRings;
            internal Normalization beforeFit, afterFit;
            int2 dirty;
            internal bool[] active;
            internal int first, end, reusedLinks;
            internal List<ContourStrip> strips;
            internal bool stripsDisabled;
            List<List<float2>> traced;
            int suffix;

            internal void Begin(int2 rows)
            {
                dirty = rows;
                Bytes = reusedLinks = reusedPaths = reusedFits = reusedTrees = reusedBands = reusedRings = 0;
            }

            // Include the bilinear orientation probes. Expand to a cached cut,
            // or to empty rows when reusing only whole rings.
            internal void MapRows(int bottom, int height, int expanded, bool repeat)
            {
                first = 0; end = expanded - 1;
                if (repeat || end > 131072) { active = null; traced = null; strips = null; return; }
                active ??= new bool[end];
                Bytes += active.Length + 64;
                if (traced == null && strips == null) return;
                if (dirty.x > 0) first = math.max(0, dirty.x - bottom - 2);
                if (dirty.y < height - 1) end = math.min(end, dirty.y - bottom + 2);
                if (strips != null)
                {
                    foreach (var strip in strips)
                    {
                        if (strip.first <= first && first < strip.end) first = strip.first;
                        if (strip.end >= end) { end = strip.end; break; }
                    }
                    return;
                }
                while (first > 0 && active[first - 1]) first--;
                while (end < active.Length && active[end]) end++;
            }

            // A failed cut costs a second extraction. Remember the rejection for
            // this source cache. ForgetField resets it along with the geometry.
            internal void DisableStrips()
            {
                strips = null;
                stripsDisabled = true;
            }

            internal bool LongRun()
            {
                int run = 0;
                foreach (bool occupied in active)
                {
                    run = occupied ? run + 1 : 0;
                    if (run >= 128) return true;
                }
                return false;
            }

            internal int Prefix(List<List<float2>> paths)
            {
                int links = 0;
                suffix = 0;
                if (traced == null) return 0;
                suffix = traced.Count;
                for (int i = 0; i < traced.Count; i++)
                {
                    var ring = traced[i];
                    if (ring[0].y < first) paths.Add(ring);
                    else if (ring[0].y > end) suffix = math.min(suffix, i);
                    else continue;
                    links += ring.Count;
                    reusedPaths++;
                }
                return links;
            }

            internal void FinishTrace(List<List<float2>> paths, bool simple)
            {
                if (strips != null) { traced = null; return; }
                if (traced != null)
                    for (int i = suffix; i < traced.Count; i++) paths.Add(traced[i]);
                traced = null;
                if (!simple || active == null) return;
                int size = 64;
                foreach (var path in paths) size += 96 + path.Capacity * 8;
                if (Reserve(size)) traced = paths;
            }

            internal bool Reserve(int size)
            {
                if (size > Limit - Bytes) return false;
                Bytes += size;
                return true;
            }

            // Lookup only narrows the candidates. The traversal origin, winding
            // and every coordinate bit must match, even at threshold contacts.
            internal static int2 Key(List<float2> path) => math.asint(path[0]);
            internal static bool Equal(List<float2> a, List<float2> b)
            {
                if (ReferenceEquals(a, b)) return true;
                if (a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++)
                    if (math.any(math.asint(a[i]) != math.asint(b[i]))) return false;
                return true;
            }

            internal sealed class Fit
            {
                internal List<float2> source, result;
                internal int2[] corners;
            }

            Dictionary<int2, Fit> fits;
            List<List<float2>> solids, holes;
            internal Dictionary<int2, Tree> trees;

            // The fit checks against the complete set of opposite-winding
            // obstacles, including a comparison budget in traversal order.
            static bool SameObstacles(List<List<float2>> a, List<List<float2>> b)
            {
                if (a == null || a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++)
                    if (!Equal(a[i], b[i])) return false;
                return true;
            }

            void ClearFits() { fits = null; solids = holes = null; }

            internal Fit[] MatchFits(List<List<float2>> paths, bool[] isHole)
            {
                var previous = fits;
                var oldSolids = solids; var oldHoles = holes;
                ClearFits();
                long size = 256;
                foreach (var path in paths) size += 256 + 8L * path.Capacity;
                if (size > Limit || !Reserve((int)size)) return null;
                solids = new List<List<float2>>();
                holes = new List<List<float2>>();
                for (int i = 0; i < paths.Count; i++) (isHole[i] ? holes : solids).Add(paths[i]);
                bool reuseSolids = SameObstacles(oldHoles, holes);
                bool reuseHoles = holes.Count != 0 && SameObstacles(oldSolids, solids);
                var entries = new Fit[paths.Count];
                fits = new Dictionary<int2, Fit>(paths.Count);
                for (int i = 0; i < paths.Count; i++)
                {
                    var path = paths[i];
                    var key = Key(path);
                    if ((isHole[i] ? reuseHoles : reuseSolids) && previous.TryGetValue(key, out var fit) &&
                        Equal(path, fit.source))
                    {
                        if (fit.source == fit.result) fit.result = path;
                        fit.source = path;
                        entries[i] = fit;
                        reusedFits++;
                    }
                    else entries[i] = new Fit { source = path };
                    fits[key] = entries[i];
                }
                return entries;
            }

            internal void SaveFits(Fit[] entries, List<List<float2>> result)
            {
                if (entries == null) return;
                for (int i = 0; i < entries.Length; i++)
                {
                    var fit = entries[i];
                    if (fit.result == null) fit.result = result[i];
                    int size = fit.result == fit.source ? 0 : 96 + 8 * fit.result.Capacity;
                    if (fit.corners != null) size += 32 + 8 * fit.corners.Length;
                    if (Reserve(size)) continue;
                    ClearFits();
                    break;
                }
            }

            internal void ClearPrepared()
            {
                ClearFits();
                caps = null; trees = null;
                beforeFit = afterFit = null;
            }

            // Rounding depends only on this ring and its reliable corner flags.
            // Acceptance still depends on the current neighbours, checked by the caller.
            internal sealed class Cap
            {
                internal List<float2> source, proposal;
                internal bool[] flags;

                internal bool Matches(List<float2> ring, HashSet<int2> reliable)
                {
                    if (!Equal(source, ring)) return false;
                    if (flags == null && reliable.Count == 0) return true;
                    for (int i = 0; i < ring.Count; i++)
                        if ((flags != null && flags[i]) != reliable.Contains(CornerKey(ring[i]))) return false;
                    return true;
                }
            }

            Dictionary<int2, Cap> caps;

            internal Dictionary<int2, Cap> BeginRounding()
            {
                var previous = caps;
                caps = new Dictionary<int2, Cap>();
                return previous;
            }

            internal List<float2> Round(List<float2> ring, HashSet<int2> reliable, Dictionary<int2, Cap> previous)
            {
                var key = Key(ring);
                if (previous == null || !previous.TryGetValue(key, out var cap) || !cap.Matches(ring, reliable))
                {
                    cap = new Cap { source = ring, proposal = RoundUncertainCorners(ring, reliable) };
                    if (reliable.Count != 0)
                    {
                        cap.flags = new bool[ring.Count];
                        for (int i = 0; i < ring.Count; i++) cap.flags[i] = reliable.Contains(CornerKey(ring[i]));
                    }
                }
                int size = 256 + 8 * cap.source.Capacity + ring.Count;
                if (cap.source != cap.proposal) size += 96 + 8 * cap.proposal.Capacity;
                if (Reserve(size)) caps[key] = cap;
                return cap.source == cap.proposal ? ring : cap.proposal;
            }

            internal sealed class Tree
            {
                internal List<float2> path;
                internal bool[] supported;
                internal Feature[] edges;
                internal Node[] nodes;
                internal int firstFeature, root;
                internal float cosine;
                internal bool Matches(List<float2> ring, ReadOnlySpan<EdgePoint> points)
                {
                    if (!Equal(path, ring)) return false;
                    for (int i = 0; i < points.Length; i++)
                        if (supported[i] != points[i].supported) return false;
                    return true;
                }

                // Global indices can shift after another island is added or erased.
                internal void CopyTo(int edge, int node, Span<Feature> target, Span<Node> local)
                {
                    edges.AsSpan().CopyTo(target.Slice(edge));
                    var slice = local.Slice(node, nodes.Length);
                    nodes.AsSpan().CopyTo(slice);
                    if (node == root && edge == firstFeature) return;
                    for (int i = 0; i < slice.Length; i++)
                    {
                        if (slice[i].count == 0) slice[i].right += node - root;
                        else slice[i].start += edge - firstFeature;
                    }
                }
            }

            internal void RestoreTrees(List<(List<float2> points, bool closed)> contours, int offset,
                Span<EdgeRange> paths, ReadOnlySpan<EdgePoint> points, Span<Feature> features, Span<Node> nodes)
            {
                if (trees == null) return;
                for (int i = offset; i < paths.Length; i++)
                {
                    ref EdgeRange path = ref paths[i];
                    if (!path.CacheTree) continue;
                    var ring = contours[i - offset].points;
                    if (!trees.TryGetValue(Key(ring), out var tree) ||
                        !tree.Matches(ring, points.Slice(path.start, path.count))) continue;
                    tree.CopyTo(path.firstFeature, path.root, features, nodes);
                    path.cosine = tree.cosine;
                    path.reused = true;
                    reusedTrees++;
                }
            }

            internal void SaveTrees(List<(List<float2> points, bool closed)> contours, int offset,
                ReadOnlySpan<EdgeRange> paths, ReadOnlySpan<EdgePoint> points, ReadOnlySpan<Feature> features, ReadOnlySpan<Node> nodes)
            {
                var previous = trees;
                trees = null;
                for (int i = offset; i < paths.Length; i++)
                {
                    var path = paths[i];
                    if (!path.CacheTree) continue;
                    var ring = contours[i - offset].points;
                    int count = LocalNodeCount(path.featureCount);
                    if (!Reserve(384 + ring.Capacity * 8 + path.count + path.featureCount * 40 + count * 32)) break;
                    trees ??= new Dictionary<int2, Tree>();
                    var key = Key(ring);
                    if (path.reused)
                    {
                        var retained = previous[key];
                        retained.path = ring;
                        trees[key] = retained;
                        continue;
                    }
                    var flags = new bool[path.count];
                    for (int j = 0; j < path.count; j++) flags[j] = points[path.start + j].supported;
                    trees[key] = new Tree
                    {
                        path = ring, supported = flags, cosine = path.cosine, firstFeature = path.firstFeature, root = path.root,
                        edges = features.Slice(path.firstFeature, path.featureCount).ToArray(),
                        nodes = nodes.Slice(path.root, count).ToArray()
                    };
                }
            }
        }

        // Each strip owns the links emitted by [first, end) cell rows. A crossing on
        // the common boundary occurs in both neighbours, but belongs to the lower
        // row index for traversal order. No references to the trace buffer survive.
        internal sealed class ContourStrip
        {
            internal sealed class Arc
            {
                internal List<float2> points;
                internal long rank;
                internal int pivot;
                internal bool reverse;
            }

            internal readonly List<Arc> arcs = new List<Arc>();
            internal readonly List<(long rank, List<float2> points)> rings = new List<(long, List<float2>)>();
            internal int first, end, links, bytes = 256;
        }

        static bool TryTraceStrips(ContourCache cache, TraceBuffer trace, int[] offsets, List<List<float2>> output,
            NativeArray<Color32> input, int width, int height, int channel)
        {
            const int maxLinks = 160000;
            var strips = cache.strips;
            if (trace.count > maxLinks || trace.links.Count > maxLinks) return false;
            if (strips == null)
            {
                // Do not cut through a pixel exactly on the threshold. A contact
                // there can join several links, including links from the next row.
                var blocked = new bool[height];
                for (int i = 0; i < trace.count; i++)
                {
                    ref var v = ref trace.vertices[i];
                    if (v.second < 0 || v.branch != null) return false;
                    if (math.all(v.point == math.floor(v.point))) blocked[(int)v.point.y] = true;
                }
                strips = new List<ContourStrip>();
                for (int first = 0; first < height - 1;)
                {
                    int end = math.min(first + 48, height - 1);
                    while (end < height - 1 && blocked[end]) end++;
                    strips.Add(new ContourStrip { first = first, end = end });
                    first = end;
                }
            }

            else
            {
                // An isolated threshold sample has no link and would be invisible
                // to the arc walk. Preserve it via the ordinary point-feature path.
                for (int i = 0; i < trace.count; i++)
                    if (trace.vertices[i].first < 0) return false;
            }

            int kept = 0, bytes = 128 + strips.Capacity * 8;
            var seen = new bool[trace.links.Count];
            for (int i = 0; i < strips.Count; i++)
            {
                var strip = strips[i];
                if (cache.strips != null && (strip.end <= cache.first || strip.first >= cache.end))
                    kept += strip.links;
                else
                {
                    if (cache.strips != null)
                        strip = strips[i] = new ContourStrip { first = strip.first, end = strip.end };
                    int begin = offsets[math.clamp(strip.first, cache.first, cache.end)];
                    int end = offsets[math.clamp(strip.end, cache.first, cache.end)];
                    if (!CutStrip(strip, trace, seen, begin, end, input, width, height, channel)) return false;
                }
                bytes += strip.bytes;
                if (bytes > 8 * 1024 * 1024 || kept + trace.links.Count > maxLinks) return false;
            }
            if (!StitchStrips(strips, output, input, width, height, channel)) return false;
            cache.reusedLinks = kept;
            if (cache.Reserve(bytes)) cache.strips = strips;
            else cache.DisableStrips();
            return true;
        }

        static bool CutStrip(ContourStrip strip, TraceBuffer trace, bool[] seen, int begin, int end,
            NativeArray<Color32> input, int width, int height, int channel)
        {
            strip.links = end - begin;
            var vertices = trace.vertices;
            bool Outside(int link) => link < begin || link >= end;
            bool Terminal(int v) => Outside(vertices[v].first) || Outside(vertices[v].second);

            // Start at an endpoint for open arcs, then collect the closed rings.
            for (int pass = 0; pass < 2; pass++)
            for (int start = begin; start < end; start++)
            {
                if (seen[start]) continue;
                var edge = trace.links[start];
                int origin = edge.a;
                if (pass == 0 && !Terminal(origin))
                {
                    origin = edge.b;
                    if (!Terminal(origin)) continue;
                }
                int pivot = -1, best = int.MaxValue, at = origin, link = start;
                bool reverse = false;
                var points = new List<float2>();
                while (true)
                {
                    ref var v = ref vertices[at];
                    bool seam = v.point.y == strip.first || v.point.y == strip.end;
                    if (v.branch != null || seam != Terminal(at)) return false;
                    if (seam && (v.point.x == math.floor(v.point.x) || v.point.y == 0 || v.point.y == height - 1)) return false;
                    if (at < best && v.point.y != strip.first)
                    {
                        best = at;
                        pivot = points.Count;
                        reverse = link != v.first;
                    }
                    points.Add(v.point);
                    if (Outside(link)) break;
                    if (seen[link]) return false;
                    seen[link] = true;
                    var step = trace.links[link];
                    at = step.a == at ? step.b : step.a;
                    if (at == origin) break;
                    ref var next = ref vertices[at];
                    link = next.first == link ? next.second : next.first;
                }
                if ((at == origin) != (pass == 1)) return false;
                long rank = pivot < 0 ? long.MaxValue : ((long)strip.first << 32) + best;
                if (pass == 0)
                    strip.arcs.Add(new ContourStrip.Arc { points = points, rank = rank, pivot = pivot, reverse = reverse });
                else
                {
                    if (!OrderRing(points, pivot, reverse, input, width, height, channel)) return false;
                    strip.rings.Add((rank, points));
                }
                strip.bytes += 192 + points.Capacity * 8;
            }
            return true;
        }

        static bool StitchStrips(List<ContourStrip> strips, List<List<float2>> output,
            NativeArray<Color32> input, int width, int height, int channel)
        {
            var rings = new List<(long rank, List<float2> points)>();
            var arcs = new List<ContourStrip.Arc>();
            foreach (var strip in strips) { rings.AddRange(strip.rings); arcs.AddRange(strip.arcs); }

            // Two endpoints per arc, even for its first point and odd for its last.
            // Each exact crossing must have one partner and no other incident arc.
            var next = new int[arcs.Count * 2];
            var ends = new Dictionary<int2, int>(arcs.Count);
            for (int side = 0; side < next.Length; side++)
            {
                var points = arcs[side / 2].points;
                int2 key = math.asint(points[(side & 1) == 0 ? 0 : points.Count - 1]);
                if (!ends.TryGetValue(key, out int mate)) { ends.Add(key, side); continue; }
                if (mate < 0) return false;
                next[side] = mate;
                next[mate] = side;
                ends[key] = -1;
            }
            if (ends.Count != arcs.Count) return false;
            var used = new bool[arcs.Count];
            for (int i = 0; i < arcs.Count; i++)
            {
                if (used[i]) continue;
                int side = i * 2, pivot = -1;
                bool reverse = false;
                long rank = long.MaxValue;
                var points = new List<float2>();
                do
                {
                    int index = side / 2;
                    if (used[index]) return false;
                    used[index] = true;
                    var arc = arcs[index];
                    bool back = (side & 1) != 0;
                    int last = arc.points.Count - 1;
                    if (arc.rank < rank)
                    {
                        rank = arc.rank;
                        pivot = points.Count + (back ? last - arc.pivot : arc.pivot);
                        reverse = arc.reverse ^ back;
                    }
                    // The next arc contributes the shared endpoint.
                    if (back)
                        for (int k = last; k > 0; k--) points.Add(arc.points[k]);
                    else { points.AddRange(arc.points); points.RemoveAt(points.Count - 1); }
                    side = next[side ^ 1];
                } while (side != 2 * i);
                if (!OrderRing(points, pivot, reverse, input, width, height, channel)) return false;
                rings.Add((rank, points));
            }
            rings.Sort((a, b) => a.rank.CompareTo(b.rank));
            foreach (var ring in rings) output.Add(ring.points);
            return true;
        }

        // Recover the full walk's starting vertex and outgoing link before the
        // orientation probe. Even a cyclic shift can change fitting and coloring.
        static bool OrderRing(List<float2> points, int pivot, bool reverse,
            NativeArray<Color32> input, int width, int height, int channel)
        {
            if (points.Count < 3 || pivot < 0) return false;
            if (pivot > 0 && pivot < points.Count)
            {
                points.Reverse(0, pivot);
                points.Reverse(pivot, points.Count - pivot);
                points.Reverse();
            }
            if (reverse) points.Reverse(1, points.Count - 1);
            Orient(points, input, width, height, channel);
            return math.abs(SignedArea(points)) > 1e-8f;
        }

    }
}
