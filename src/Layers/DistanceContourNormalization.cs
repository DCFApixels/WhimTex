using System;
using System.Collections.Generic;
using Unity.Mathematics;
using DCFApixels.WhimTex.ThirdParty.Clipper2Lib;

namespace DCFApixels.WhimTex
{
    internal static partial class ArtisticDistanceField
    {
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
    }
}
