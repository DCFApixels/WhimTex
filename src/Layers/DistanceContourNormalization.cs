using System;
using System.Collections.Generic;
using Unity.Mathematics;
using DCFApixels.WhimTex.ThirdParty.Clipper2Lib;

namespace DCFApixels.WhimTex
{
    internal static partial class ArtisticDistanceField
    {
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

        // Record the original float bounds before micropixel rounding. Even
        // vertices that quantize to the same point matter for band matching.
        struct ContourCodec : IPathCodec<float2, List<float2>>
        {
            readonly Normalization plan;
            float2 min, max;
            int index;

            public ContourCodec(Normalization plan)
            {
                this.plan = plan;
                index = 0;
                min = float.PositiveInfinity;
                max = float.NegativeInfinity;
            }

            public Point64 Read(float2 p)
            {
                if (p.x < min.x) min.x = p.x;
                if (p.y < min.y) min.y = p.y;
                if (p.x > max.x) max.x = p.x;
                if (p.y > max.y) max.y = p.y;
                return QuantizePoint(p);
            }

            public void EndPath(List<float2> path)
            {
                plan?.SetRing(index++, path, min, max);
                min = float.PositiveInfinity;
                max = float.NegativeInfinity;
            }

            public List<float2> Create(int capacity) => new List<float2>(capacity);
            public float2 Write(Point64 point) => new float2((float)(point.X * 1e-6), (float)(point.Y * 1e-6));
        }

        static List<List<float2>> UnionContours(List<List<float2>> contours, Normalization plan)
        {
            var codec = new ContourCodec(plan);
            var clipper = System.Threading.Interlocked.Exchange(ref spareClipper, null) ?? new ClipperD(6);
            clipper.AddSubjects(contours, codec);
            plan?.SelectDirty(clipper.SortedMinima());
            clipper.ClosedPathMinima = plan?.origins;
            var normalized = new List<List<float2>>();
            bool succeeded;
            using (DistanceFieldTiming.Measure("contour.union"))
                succeeded = clipper.Execute<float2, List<float2>, ContourCodec>(ClipType.Union, FillRule.NonZero, normalized, null, codec);
            if (!succeeded)
                throw new InvalidOperationException("Distance contour normalization failed.");
            if (plan != null) plan.deferred = clipper.HasDeferredOutput;
            clipper.ClosedPathMinima = null;
            if (clipper.RetainedCapacity <= MaxClipperCapacity)
            {
                clipper.Clear();
                System.Threading.Interlocked.CompareExchange(ref spareClipper, clipper, null);
            }
            int count = 0;
            foreach (var contour in normalized)
            {
                // Clipper reserves space before removing duplicate points. Keep
                // the original cache budget even when the output shrinks.
                if (contour.Capacity != contour.Count) contour.Capacity = contour.Count;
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

        // A sweep can restart where no edge is active. Partition each union
        // separately: fitting, welding and holes can join previously separate bands.
        internal sealed class Normalization
        {
            const float Gap = .01f; // wider than the micropixel rounding of both boundaries

            readonly struct Ring
            {
                public readonly List<float2> points;
                public readonly float2 min, max;

                public Ring(List<float2> points, float2 min, float2 max)
                {
                    this.points = points;
                    this.min = min;
                    this.max = max;
                }
            }

            sealed class Band
            {
                internal float top, bottom;
                internal int start, count;
                internal Point64[] minima;
                internal List<float2>[] raw, clean;
                internal bool reused;

                internal int firstDirty;
                internal int[] source;
                internal bool independent;

                // Independent X ranges cannot exchange edges. The order of minima
                // within any one ring must stay fixed, even after the global sort.
                internal bool Independent(Ring[] rings)
                {
                    for (int i = 1; i < count; i++)
                        if (rings[start + i - 1].max.x + Gap >= rings[start + i].min.x) return false;
                    var last = new int[count];
                    for (int i = 0; i < minima.Length; i++)
                    {
                        double x = minima[i].X * 1e-6;
                        int lo = 0, hi = count;
                        while (lo + 1 < hi)
                        {
                            int mid = (lo + hi) / 2;
                            if (x < rings[start + mid].min.x - Gap * .5) hi = mid;
                            else lo = mid;
                        }
                        if (last[lo] != 0 && minima[last[lo] - 1].Y == minima[i].Y) return false;
                        last[lo] = i + 1;
                    }
                    return true;
                }

                internal bool Replay(Band old)
                {
                    if (minima.Length != old.minima.Length) return false;
                    bool ordered = true;
                    for (int i = 0; i < minima.Length; i++)
                    {
                        if (minima[i] != old.minima[i]) ordered = false;
                        if (!old.independent && i > 0 && minima[i].Y == minima[i - 1].Y) return false;
                    }
                    independent = old.independent;
                    if (ordered)
                    {
                        raw = old.raw; clean = old.clean; source = old.source;
                        return true;
                    }
                    if (!independent) return false;

                    // A single ring can have several minima. Use the actual
                    // surviving output record, not its first or highest vertex.
                    var slots = new Dictionary<(long, long), int>(old.raw.Length);
                    for (int i = 0; i < old.raw.Length; i++)
                    {
                        var p = old.minima[old.source[i]];
                        if (!slots.TryAdd((p.X, p.Y), i)) return false;
                    }
                    raw = new List<float2>[old.raw.Length];
                    clean = new List<float2>[raw.Length];
                    source = new int[raw.Length];
                    int cursor = 0;
                    for (int i = 0; i < minima.Length; i++)
                    {
                        var p = minima[i];
                        if (!slots.TryGetValue((p.X, p.Y), out int slot)) continue;
                        raw[cursor] = old.raw[slot];
                        clean[cursor] = old.clean[slot];
                        source[cursor++] = i;
                    }
                    return cursor == raw.Length;
                }
            }

            readonly Ring[] rings;
            readonly List<Band> bands = new List<Band>();
            Normalization previous;
            internal List<int> origins = new List<int>();
            internal bool deferred;
            readonly bool previousJob;
            internal int skipped;

            internal Normalization(int count, Normalization previous)
            {
                this.previous = previous;
                previousJob = previous != null && previous.job;
                rings = new Ring[count];
            }

            internal void SetRing(int index, List<float2> points, float2 min, float2 max)
                => rings[index] = new Ring(points, min, max);

            void BuildBands()
            {
                Array.Sort(rings, (a, b) => b.max.y.CompareTo(a.max.y));
                for (int i = 0; i < rings.Length;)
                {
                    int start = i;
                    float top = rings[i].max.y, bottom = rings[i++].min.y;
                    while (i < rings.Length && rings[i].max.y + Gap >= bottom)
                        bottom = math.min(bottom, rings[i++].min.y);
                    Array.Sort(rings, start, i - start, ByX);
                    bands.Add(new Band { top = top, bottom = bottom, start = start, count = i - start });
                }
            }

            static readonly IComparer<Ring> ByX = Comparer<Ring>.Create((a, b) => a.min.x.CompareTo(b.min.x));

            bool Matches(Band current, Band old)
            {
                if (current.bottom != old.bottom || current.count != old.count) return false;
                for (int i = 0; i < current.count; i++)
                    if (!ContourCache.Equal(rings[current.start + i].points, previous.rings[old.start + i].points))
                        return false;
                return current.Replay(old);
            }

            // Filter the already sorted minima, not the input paths. Changing
            // the sort length would permute untouched contours with the same Y.
            internal void SelectDirty(List<LocalMinima> minima)
            {
                int read = 0, write = 0, old = 0;
                BuildBands();
                foreach (var band in bands)
                {
                    int first = read;
                    while (read < minima.Count && minima[read].vertex.pt.Y * 1e-6 >= band.bottom - Gap * .5) read++;
                    band.minima = new Point64[read - first];
                    for (int i = first; i < read; i++) band.minima[i - first] = minima[i].vertex.pt;
                    if (previous != null)
                    {
                        var prior = previous.bands;
                        while (old < prior.Count && prior[old].top > band.top) old++;
                        if (old < prior.Count && prior[old].top == band.top && Matches(band, prior[old]))
                        {
                            band.reused = true;
                            skipped += band.count;
                            continue;
                        }
                    }
                    band.firstDirty = write;
                    for (int i = first; i < read; i++) minima[write++] = minima[i];
                }
                previous = null;
                minima.RemoveRange(write, minima.Count - write);
            }

            internal List<List<float2>> Combine(List<List<float2>> dirty)
            {
                var result = new List<List<float2>>(dirty.Count + skipped);
                int cursor = 0, vertices = 0;
                foreach (var band in bands)
                {
                    if (!band.reused)
                    {
                        int first = cursor;
                        while (cursor < dirty.Count && dirty[cursor][0].y >= band.bottom - Gap * .5f)
                        {
                            foreach (var p in dirty[cursor])
                                if (p.y < band.bottom - Gap * .5f || p.y > band.top + Gap * .5f) return null;
                            cursor++;
                        }
                        band.raw = new List<float2>[cursor - first];
                        dirty.CopyTo(first, band.raw, 0, band.raw.Length);
                        band.independent = band.Independent(rings);
                        band.source = new int[band.raw.Length];
                        for (int i = first; i < cursor; i++)
                        {
                            int origin = origins[i] - band.firstDirty;
                            if ((uint)origin >= band.minima.Length) band.independent = false;
                            band.source[i - first] = origin;
                        }
                    }
                    foreach (var path in band.raw) vertices += path.Count;
                    if (vertices > 2000000) throw new InvalidOperationException("Normalized distance contour exceeds two million segments.");
                    result.AddRange(band.raw);
                }
                origins = null;
                return cursor == dirty.Count ? result : null;
            }

            bool job;

            // Retain the same arithmetic as SimplifyBatch, including the
            // managed fallback for a short last batch. If a batch crosses that
            // threshold, recheck all rings instead of mixing rounding modes.
            internal List<List<float2>> Clean(List<List<float2>> raw, ContourCache cache, out bool valid)
            {
                int length = 0, total = 0;
                foreach (var ring in raw)
                {
                    if (length + ring.Count + 1 > CleanupBatchVertices) length = 0;
                    length += ring.Count + 1;
                    total += ring.Count + 1;
                }
                job = length >= 128;
                if (!job && total > length)
                {
                    valid = false;
                    return Cleanup(raw);
                }

                var check = new List<List<float2>>();
                foreach (var band in bands)
                {
                    if (band.reused) { cache.reusedBands++; cache.reusedRings += band.count; }
                    if (!band.reused || job != previousJob) check.AddRange(band.raw);
                }
                var reduced = new List<List<float2>>(check.Count);
                SimplifyBatch(check, reduced, job);
                // A chord and its swept area lie inside their band's bounds.
                // Rejection still rolls back the simplification of *all* rings.
                valid = check.Count == 0 || CleanupPreservesTopology(check, reduced);
                if (!valid) return raw;
                int start = 0;
                var result = new List<List<float2>>(raw.Count);
                foreach (var band in bands)
                {
                    if (!band.reused || job != previousJob)
                    {
                        band.clean = new List<float2>[band.raw.Length];
                        reduced.CopyTo(start, band.clean, 0, band.raw.Length);
                        start += band.raw.Length;
                    }
                    result.AddRange(band.clean);
                }
                return result;
            }

            internal bool Retain(ContourCache cache)
            {
                long bytes = 256 + rings.Length * 32L;
                foreach (var ring in rings) bytes += 96 + 8L * ring.points.Capacity;
                foreach (var band in bands)
                {
                    bytes += 256 + 16L * band.minima.Length + 20L * band.raw.Length;
                    for (int i = 0; i < band.raw.Length; i++)
                    {
                        bytes += 96 + 8L * band.raw[i].Capacity;
                        if (band.raw[i] != band.clean[i]) bytes += 96 + 8L * band.clean[i].Capacity;
                    }
                }
                return bytes < int.MaxValue && cache.Reserve((int)bytes);
            }
        }

        static List<List<float2>> NormalizeIncremental(List<List<float2>> input, ContourCache cache, ref Normalization saved)
        {
            var previous = saved;
            saved = null;
            if (input.Count < 2 || input.Count > 32768) return NormalizeContours(input);
            using var timing = DistanceFieldTiming.Measure("contour.normalize");
            var plan = new Normalization(input.Count, previous);
            var dirty = UnionContours(input, plan);
            // A late split can place a path after the last band. Restore the
            // complete sweep instead of guessing where to splice those paths.
            var raw = plan.deferred ? null : plan.Combine(dirty);
            if (raw == null) return Cleanup(plan.skipped == 0 ? dirty : UnionContours(input, null));
            var result = plan.Clean(raw, cache, out bool valid);
            if (valid && plan.Retain(cache)) saved = plan;
            return result;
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
                                if (InternalClipper.CrossProductSign(QuantizePoint(common), QuantizePoint(own), QuantizePoint(other))==0 && math.dot(own-common,other-common)>0) return false;
                            }
                            else if (Meets(QuantizePoint(a), QuantizePoint(b), QuantizePoint(edge.a), QuantizePoint(edge.b), includeEndpoints: true)) return false;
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
                        Point64 p=QuantizePoint(point);
                        if (p.X<Math.Min(ob.left,nb.left) || p.X>Math.Max(ob.right,nb.right) ||
                            p.Y<Math.Min(ob.top,nb.top) || p.Y>Math.Max(ob.bottom,nb.bottom)) continue;
                        if (InternalClipper.PointInPolygon(p,before)!=InternalClipper.PointInPolygon(p,after)) return false;
                    }
                }
            }
            return true;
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

    }
}
