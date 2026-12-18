using System;
using System.Collections.Generic;
using Unity.Mathematics;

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
            internal int first, end;
            List<List<float2>> traced;
            int suffix;

            internal void Begin(int2 rows)
            {
                dirty = rows;
                Bytes = reusedPaths = reusedFits = reusedTrees = reusedBands = reusedRings = 0;
            }

            // Include the bilinear orientation probes. Stop only on rows that
            // contained no crossing cells and cannot have changed this frame.
            internal void MapRows(int bottom, int height, int expanded, bool repeat)
            {
                first = 0; end = expanded - 1;
                if (repeat || end > 131072) { active = null; traced = null; return; }
                active ??= new bool[end];
                Bytes += active.Length + 64;
                if (traced == null) return;
                if (dirty.x > 0) first = math.max(0, dirty.x - bottom - 2);
                if (dirty.y < height - 1) end = math.min(end, dirty.y - bottom + 2);
                while (first > 0 && active[first - 1]) first--;
                while (end < active.Length && active[end]) end++;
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

            internal Dictionary<int2, Fit> fits;
            internal List<List<float2>> solids, holes;
            internal Dictionary<int2, Tree> trees;

            // The fit checks against the complete set of opposite-winding
            // obstacles, including a comparison budget in traversal order.
            internal static bool SameObstacles(List<List<float2>> a, List<List<float2>> b)
            {
                if (a == null || a.Count != b.Count) return false;
                for (int i = 0; i < a.Count; i++)
                    if (!Equal(a[i], b[i])) return false;
                return true;
            }

            internal Fit[] MatchFits(List<List<float2>> paths, bool[] isHole)
            {
                var previous = fits;
                fits = null;
                var oldSolids = solids; var oldHoles = holes;
                solids = holes = null;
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
                    fits = null; solids = holes = null;
                    break;
                }
            }

            internal void ClearPrepared()
            {
                fits = null; solids = holes = null;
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

            internal Dictionary<int2, Cap> caps;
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
        }

        static void SaveTrees(ContourCache cache, List<(List<float2> points, bool closed)> contours, int offset,
            ReadOnlySpan<EdgeRange> paths, ReadOnlySpan<EdgePoint> points, ReadOnlySpan<Feature> features, ReadOnlySpan<Node> nodes)
        {
            var previous = cache.trees;
            cache.trees = new Dictionary<int2, ContourCache.Tree>();
            for (int i = offset; i < paths.Length; i++)
            {
                var path = paths[i];
                if (!path.fitted || !path.closed || path.featureCount == 0) continue;
                var ring = contours[i - offset].points;
                int count = LocalNodeCount(path.featureCount);
                if (!cache.Reserve(384 + ring.Capacity * 8 + path.count + path.featureCount * 40 + count * 32)) break;
                var key = ContourCache.Key(ring);
                if (path.reused)
                {
                    var retained = previous[key];
                    retained.path = ring;
                    cache.trees[key] = retained;
                    continue;
                }
                var flags = new bool[path.count];
                for (int j = 0; j < path.count; j++) flags[j] = points[path.start + j].supported;
                cache.trees[key] = new ContourCache.Tree
                {
                    path = ring, supported = flags, cosine = path.cosine, firstFeature = path.firstFeature, root = path.root,
                    edges = features.Slice(path.firstFeature, path.featureCount).ToArray(),
                    nodes = nodes.Slice(path.root, count).ToArray()
                };
            }
        }
    }
}
