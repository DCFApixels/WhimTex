// Package-owned reflection, bounded CPU-only geometry tests. Support: TestApi.
using System;
using System.Collections.Generic;
using System.Reflection;
using DCFApixels.WhimTex;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using WhimTex.Tests;

public static class ReconstructionSafetyTests
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    static Assembly Assembly => typeof(SDFLayerBehaviour).Assembly;

    public static string Run() => TestContext.Run("Reconstruction: geometric signs and continuous local endpoint influence", t =>
    {
        Signs(t);
        Continuity(t);
        SpatialSelection(t);
        CleanupTopology(t);
        MtsdfTips(t);
    });

    static void CleanupTopology(TestContext t)
    {
        var check = Assembly.GetType("DCFApixels.WhimTex.ArtisticDistanceField", true)
            .GetMethod("CleanupPreservesTopology", Static);
        // Exercise the same closing chord in the small and batched paths. Split
        // a distant straight side into pairs without changing its geometry.
        foreach (int pairs in new[] { 0, 128 })
        {
            var source = new List<float2> { new float2(0, 0), new float2(0, 4) };
            var target = new List<float2>(source);
            for (int i = 1; i <= pairs * 2; i++)
            {
                var p = new float2(i / 256f, 4);
                source.Add(p);
                if ((i & 1) == 0) target.Add(p);
            }
            int tip = source.Count, kept = target.Count;
            var tail = new[] { new float2(2, 1), new float2(4, 4), new float2(4, 0) };
            source.AddRange(tail);
            target.AddRange(tail);
            source.Add(new float2(2, -2));
            var before = new List<List<float2>> { source };
            var after = new List<List<float2>> { target };
            bool Accept() => (bool)check.Invoke(null, new object[] { before, after });
            string label = "Cleanup with " + pairs + " extra chords: ";
            source[tip] = target[kept] = new float2(2, .000001f);
            t.True(Accept(), label + "one quantization unit of clearance");
            source[tip] = target[kept] = new float2(2, 0);
            t.True(!Accept(), label + "new point contact");
            source[tip] = target[kept] = new float2(2, -.1f);
            t.True(!Accept(), label + "closing chord crosses an original edge");
            source[tip] = target[kept] = new float2(2, 1);
            var hole = new List<float2> { new float2(2, -1), new float2(1.9f, -.8f), new float2(2.1f, -.8f) };
            before.Add(hole);
            after.Add(hole);
            t.True(!Accept(), label + "a swept hole rejects the entire cleanup");

            // Both new segments miss all original edges but cross one another.
            before[1] = new List<float2> { new float2(9, 0), new float2(8, 2), new float2(12, 2),
                new float2(11, 0), new float2(10, 1), new float2(8, 3), new float2(8, -2), new float2(10, -1) };
            after[1] = new List<float2> { before[1][0], before[1][3], before[1][4], before[1][7] };
            t.True(!Accept(), label + "chord against another chord in a later ring");
        }
    }

    // Coverage can stay below threshold along both sides of a subpixel tip.
    // Integer signs alone cannot detect a detached RGB fragment between texels.
    static void MtsdfTips(TestContext t)
    {
        const int size = 104, samples = 16;
        var compute = Assembly.GetType("DCFApixels.WhimTex.DistanceFieldUtility", true)
            .GetMethod("ComputeMtsdfDistance", BindingFlags.Public | BindingFlags.Static);
        using var input = new NativeArray<Color32>(size * size, Allocator.TempJob);
        using var field = new NativeArray<float4>(size * size, Allocator.TempJob);
        var pixels = input;
        foreach (int angle in new[] { 10, 20 })
        for (int k = 0; k < 24; k++)
        {
            double rotation = k % 8 * Math.PI / 16, c = Math.Cos(rotation), s = Math.Sin(rotation);
            double x0 = 52 + (k * 7 % 23 - 11) / 23.0 - 16 * c, y0 = 52 + (k * 11 % 17 - 8) / 17.0 - 16 * s;
            double slope = Math.Tan(angle * Math.PI / 360);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double u = (x - x0) * c + (y - y0) * s, v = (y - y0) * c - (x - x0) * s;
                int covered = 0;
                if (u >= -1 && u <= 33 && Math.Abs(v) <= u * slope + 1)
                    for (int j = 0; j < samples; j++)
                    for (int i = 0; i < samples; i++)
                    {
                        double dx = (i + .5) / samples - .5, dy = (j + .5) / samples - .5;
                        double along = u + dx * c + dy * s;
                        if (along >= 0 && along <= 32 && Math.Abs(v - dx * s + dy * c) <= along * slope) covered++;
                    }
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Math.Round(255.0 * covered / (samples * samples)));
            }

            foreach (var mode in new[] { SharpDistanceMode.Unrestricted, SharpDistanceMode.GuardedSharp })
            {
                compute.Invoke(null, new object[] { input, field, size, size, (byte)128, 0, 0f, mode });
                string label = $"MTSDF {mode}, {angle} degrees, phase {k}";
                double first = double.PositiveInfinity;
                for (int step = -512; step <= 2560; step++)
                {
                    double along = step / 256.0, x = x0 + along * c, y = y0 + along * s;
                    int index = (int)y * size + (int)x;
                    float tx = (float)(x - (int)x), ty = (float)(y - (int)y);
                    float3 rgb = math.lerp(math.lerp(field[index], field[index + 1], tx),
                        math.lerp(field[index + size], field[index + size + 1], tx), ty).xyz;
                    float d = math.max(math.min(rgb.x, rgb.y), math.min(math.max(rgb.x, rgb.y), rgb.z));
                    if (d < -1e-5f) first = Math.Min(first, along);
                    if (!float.IsFinite(d) || d > 1e-5f && along > first)
                    {
                        t.True(false, label + " disconnected or invalid at " + along);
                        break;
                    }
                }
                // Discarding the isolated tip or replacing RGB with alpha also
                // removes extra crossings, but loses the reconstructed corner.
                t.True(Math.Abs(first) < (angle == 10 ? 2 : 1.1), label + " tip displacement " + first);
            }
        }
    }

    static void SpatialSelection(TestContext t)
    {
        // Non-multiple dimensions exercise the last row/column. Repeated shapes
        // give exact distance ties, while alternating shapes change RGB ownership.
        const int width = 101, height = 77;
        using var input = new NativeArray<Color32>(width * height, Allocator.TempJob);
        var pixels = input;
        for (int y = 0; y < 72; y++)
        for (int x = 0; x < 96; x++)
        {
            int u = Math.Abs(x % 12 - 6), v = Math.Abs(y % 12 - 6);
            bool square = ((x / 12 + y / 12) & 1) == 0;
            if (square ? Math.Max(u, v) <= 3 : u * u + v * v <= 12)
                pixels[y * width + x] = new Color32(255, 255, 255, 255);
        }

        var type = Assembly.GetType("DCFApixels.WhimTex.ArtisticDistanceField", true);
        var build = type.GetMethod("BuildGeometry", Static);
        int tiles = (int)type.GetMethod("TileCount", Static).Invoke(null, new object[] { width, height });
        foreach (bool multi in new[] { false, true })
        {
            var metric = multi ? DistanceMetric.MTSDF : DistanceMetric.Sharp;
            using var geometry = (IDisposable)build.Invoke(null, new object[] {
                input, width, height, (byte)128, 0, metric, 0f, SharpDistanceMode.Unrestricted, null, null });
            object Field(string key) => geometry.GetType().GetField(key).GetValue(geometry);
            int tree = (int)Field("spatialTree");
            t.True(tree >= 0, metric + " spatial index built");
            var jobType = type.GetNestedType(multi ? "MultiJob" : "SharpJob", BindingFlags.NonPublic);
            var job = Activator.CreateInstance(jobType);
            void Set(string key, object value) => jobType.GetField(key).SetValue(job, value);
            foreach (var field in jobType.GetFields())
                if (geometry.GetType().GetField(field.Name) != null) Set(field.Name, Field(field.Name));
            Set("input", input); Set("threshold", (byte)128); Set("width", width); Set("height", height);
            Set("unrestricted", true);
            var execute = jobType.GetMethod("Execute");
            void Run<T>(NativeArray<T> output, int root) where T : struct
            {
                Set("output", output); Set("spatialTree", root);
                for (int i = 0; i < tiles; i++) execute.Invoke(job, new object[] { i });
            }
            void Check<T>() where T : struct
            {
                using var expected = new NativeArray<T>(input.Length, Allocator.TempJob);
                using var actual = new NativeArray<T>(input.Length, Allocator.TempJob);
                Run(expected, -1);
                Run(actual, tree);
                var a = expected.Reinterpret<int>(multi ? 16 : 4);
                var b = actual.Reinterpret<int>(multi ? 16 : 4);
                int first = 0;
                while (first < a.Length && a[first] == b[first]) first++;
                t.Equal(a.Length, first, metric + " spatial and ordered traversal agree bit for bit");
                t.True(a[a.Length - 1] != 0, metric + " clipped final tile evaluated");
            }
            if (multi) Check<float4>(); else Check<float>();
        }
    }

    static void Signs(TestContext t)
    {
        var original = new List<float2> { new float2(4, 5), new float2(28, 5), new float2(16.6f, 24.3f), new float2(15.4f, 24.3f) };
        var fitted = new List<float2> { new float2(4, 5), new float2(28, 5), new float2(16, 25.25f) };
        var type = Assembly.GetType("DCFApixels.WhimTex.ArtisticDistanceField", true);
        var method = type.GetMethod("ReconstructedSignChanges", Static);
        t.True(method != null, "Geometric membership update exists");
        var mask = (byte[])method.Invoke(null, new object[] { new List<List<float2>> { original }, new List<List<float2>> { fitted }, 32, 32 });
        t.Equal((byte)1, mask[25 * 32 + 16], "Recovered low-coverage tip changes pixel-centre membership");
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            t.Equal(Contains(original, x, y) != Contains(fitted, x, y), mask[y * 32 + x] != 0, "Independent crossing membership " + x + "/" + y);
    }

    static bool Contains(List<float2> path, double x, double y)
    {
        bool inside = false;
        for (int i = 0; i < path.Count; i++)
        {
            float2 a = path[i], b = path[(i + 1) % path.Count];
            if ((a.y > y) != (b.y > y) && x < a.x + (y - a.y) * (b.x - a.x) / (b.y - a.y)) inside = !inside;
        }
        return inside;
    }

    static void Continuity(TestContext t)
    {
        var type = Assembly.GetType("DCFApixels.WhimTex.ArtisticDistanceField", true);
        var featureType = type.GetNestedType("Feature", BindingFlags.NonPublic);
        var nodeType = type.GetNestedType("Node", BindingFlags.NonPublic);
        var evaluate = type.GetMethod("EvaluateSharp", Static);
        t.True(featureType != null && nodeType != null && evaluate != null, "Exact package kernel types");
        var features = Array.CreateInstance(featureType, 3);
        float2 incoming = math.normalize(new float2(10, 5)), outgoing = math.normalize(new float2(-10, 5));
        void Feature(int index, float2 a, float2 b, float2 previous, float2 next, int flags)
        {
            object f = Activator.CreateInstance(featureType);
            featureType.GetField("a").SetValue(f, a); featureType.GetField("b").SetValue(f, b);
            featureType.GetField("previousDirection").SetValue(f, previous); featureType.GetField("nextDirection").SetValue(f, next);
            featureType.GetField("color").SetValue(f, flags); features.SetValue(f, index);
        }
        // Two incident edges with a verified convex tip; an unverified competing
        // wall in the same BVH exercises the former nearest-owner switch.
        Feature(0, new float2(-10, -5), new float2(0, 0), incoming, outgoing, 16);
        Feature(1, new float2(0, 0), new float2(-10, 5), incoming, outgoing, 32);
        Feature(2, new float2(10, -10), new float2(10, 10), new float2(0, 1), new float2(0, 1), 48);
        object node = Activator.CreateInstance(nodeType);
        nodeType.GetField("minimum").SetValue(node, new float2(-10, -10));
        nodeType.GetField("maximum").SetValue(node, new float2(10, 10));
        nodeType.GetField("count").SetValue(node, 3);
        var nodes = Array.CreateInstance(nodeType, 1); nodes.SetValue(node, 0);
        object nativeFeatures = null, nativeNodes = null, indices = null, corners = null;
        using var roots = new NativeArray<int>(new[] { 0 }, Allocator.TempJob);
        try
        {
            nativeFeatures = Activator.CreateInstance(typeof(NativeArray<>).MakeGenericType(featureType), new object[] { features, Allocator.TempJob });
            nativeNodes = Activator.CreateInstance(typeof(NativeArray<>).MakeGenericType(nodeType), new object[] { nodes, Allocator.TempJob });
            object[] args = { nativeFeatures, true, Allocator.TempJob, null, null };
            type.GetMethod("PrepareCornerParameters", Static).Invoke(null, args);
            indices = args[3]; corners = args[4];
            float Sample(float x, float y, bool unrestricted = true) => (float)evaluate.Invoke(null, new object[] {
                new float2(x, y), nativeFeatures, nativeNodes, roots, indices, corners, false, 1f / MathF.Sqrt(5), 4f, unrestricted, default(FixedList512Bytes<int>) });
            t.Near(5, Sample(5, 0, false), .00002, "Guarded tie keeps the larger projection");
            t.Near(4, Sample(6, 0, false), .00002, "Guarded mode keeps the nearer finite wall");
            t.Near(5 / Math.Sqrt(5), Sample(5, 0), .00002, "Verified corner contributes true sharp character at finite-owner tie");
            foreach (float x in new[] { 4.5f, 5f, 5.25f, 5.75f, 6f })
                t.Near(Sample(x - .00001f, 0), Sample(x + .00001f, 0), .001,
                    "No value jump at ownership transitions; x=" + x);
            // The verified tip has miter ratio sqrt(5) < 4. Its two supporting
            // planes give 6/sqrt(5), below the wall's finite distance 4; the
            // current reconstruction contract keeps this candidate without fade.
            t.Near(6 / Math.Sqrt(5), Sample(6, 0), .00001, "Verified corner competes with a nearer finite boundary without radial fade");
            for (int i = 0; i < 64; i++)
            {
                float x = 4 + i * .05f, value = Sample(x, 0);
                t.True(float.IsFinite(value) && value > 0, "No extra zero-distance ray in gap");
            }
        }
        finally
        {
            if (corners is IDisposable c) c.Dispose();
            if (indices is IDisposable d) d.Dispose();
            if (nativeNodes is IDisposable a) a.Dispose();
            if (nativeFeatures is IDisposable b) b.Dispose();
        }
    }
}
