using System;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class SdfNativeViewportTests
{
    const BindingFlags F = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const int Side = 256;
    static Type PackageType(string name) => typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(object receiver, string name, params object[] args) =>
        receiver.GetType().GetMethod(name, F).Invoke(receiver, args);

    sealed class Fixture : IDisposable
    {
        public readonly WhimTexDocument doc = ScriptableObject.CreateInstance<WhimTexDocument>();
        public readonly DrawingLayerBehaviour drawing = new DrawingLayerBehaviour();
        public readonly SDFLayerBehaviour sdf = new SDFLayerBehaviour { maxDistanceNormalization = 16f,
            encoding = SDFLayerBehaviour.OutputEncoding.LinearData };
        public readonly Layer upper = new Layer(new ColorFillLayerBehaviour { color = Color.clear });
        readonly IDisposable cache = (IDisposable)Activator.CreateInstance(PackageType("EffectRenderCache"), true);
        readonly FieldInfo timing = PackageType("DistanceFieldTiming").GetField("receiver", F);
        readonly Action<string, double> savedTiming;
        readonly RenderTexture savedTarget = RenderTexture.active;
        readonly bool savedSrgb = GL.sRGBWrite;
        readonly Texture2D seed;
        readonly object brush = Activator.CreateInstance(PackageType("PaintToolSettings"), true);
        object parameters;
        public int reads, fields, uploads;

        public Fixture()
        {
            savedTiming = (Action<string, double>)timing.GetValue(null);
            doc.hideFlags = HideFlags.HideAndDontSave;
            doc.width = doc.height = Side;
            seed = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
            var pixels = new Color32[Side * Side];
            for (int y = 32; y < Side - 32; y++)
                for (int x = 0; x < Side; x++)
                    if (x == 65 || x >= 136 && x < 192) pixels[y * Side + x] = new Color32(255, 255, 255, 200);
            seed.SetPixels32(pixels);
            seed.Apply();
            Call(drawing, "AdoptStoredTexture", seed);
            drawing.Owner.filterMode = LayerFilterMode.Point;
            doc.layers.Add(upper);
            doc.layers.Add(sdf.Owner);
            doc.layers.Add(drawing.Owner);
            Call(doc, "NormalizeModel");
            Call(doc, "GetPaintTransform", drawing.Owner);
            brush.GetType().GetField("brushSize", F).SetValue(brush, 21f);
            brush.GetType().GetField("brushColor", F).SetValue(brush, Color.white);
            parameters = Call(brush, "GetStrokeParameters", false, (Color?)null);
            timing.SetValue(null, savedTiming + (Action<string, double>)Observe);
        }

        void Observe(string phase, double ms)
        {
            if (phase == "input.readback") reads++;
            if (phase == "field.total") fields++;
            if (phase == "output.upload") uploads++;
        }

        public void ExpectWork(TestContext t, int expected, string label)
        {
            t.Equal(expected, fields, label + " field builds");
            t.Equal(expected, reads, label + " input readbacks");
            t.Equal(expected, uploads, label + " field uploads");
        }

        public Color[] Capture(Func<RenderTexture> render)
        {
            reads = fields = uploads = 0;
            var rt = render();
            Texture2D read = null;
            try
            {
                read = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true);
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                return read.GetPixels();
            }
            finally
            {
                RenderTexture.active = savedTarget;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (read != null) Object.DestroyImmediate(read);
            }
        }

        public Color[] Canvas(int step = 1, bool painting = false, RectInt? rect = null)
        {
            object region = Activator.CreateInstance(PackageType("CanvasRenderRegion"), F, null,
                new object[] { rect ?? new RectInt(0, 0, Side, Side), step }, null);
            return Capture(() => (RenderTexture)Call(doc, "RenderCanvasViewport", region, cache, painting, painting ? drawing : null));
        }
        public Color[] Preview(string method, int size) => Capture(() => (RenderTexture)(method == "RenderLayerThumbnail"
            ? Call(doc, method, sdf.Owner, size, cache) : method == "RenderHeightPreviewInput"
            ? Call(doc, method, sdf.Owner, size, (float?)null) : Call(doc, method, sdf.Owner, size)));
        public void StartStroke() => Call(drawing, "BeginStroke", Position(35));
        static Vector2 Position(int x) => new Vector2((x + .5f) / Side, .5f);
        public void Stamp(int x) => Call(drawing, "PaintPoint", Position(x), Side, Side, parameters);
        public void Dispose()
        {
            timing.SetValue(null, savedTiming);
            cache.Dispose();
            Call(brush, "ReleasePresetTip");
            Object.DestroyImmediate(doc);
            if (seed != null) Object.DestroyImmediate(seed);
            RenderTexture.active = savedTarget; GL.sRGBWrite = savedSrgb;
        }
    }

    static void Same(TestContext t, Color[] expected, Color[] actual, string label)
    {
        t.Equal(expected.Length, actual.Length, label + " length");
        float worst = 0;
        for (int i = 0; i < expected.Length; i++)
            for (int c = 0; c < 4; c++) worst = Mathf.Max(worst, Mathf.Abs(expected[i][c] - actual[i][c]));
        t.Near(0, worst, .00001, label);
    }

    static void SharpPainting(TestContext t, DistanceMetric metric)
    {
        using var f = new Fixture();
        f.sdf.metric = metric;
        var original = f.Canvas();
        f.StartStroke();
        try
        {
            f.Stamp(35);
            var first = f.Canvas(painting: true);
            t.True(first[128 * Side + 35].r < .5f && original[128 * Side + 35].r > .99f, metric + " first active stamp");
            f.ExpectWork(t, 1, metric + " active stroke");
            f.Stamp(105);
            var second = f.Canvas(painting: true);
            t.True(second[128 * Side + 105].r < .5f && first[128 * Side + 105].r > .99f, metric + " next stamp is immediate");
            f.ExpectWork(t, 1, metric + " second stamp");
            var reduced = f.Canvas(4, true);
            t.True(reduced[32 * 64 + 26].r < .5f, metric + " pending stroke at reduced zoom");
            f.ExpectWork(t, 0, metric + " reuse pending field");
        }
        finally { Call(f.drawing, "CancelStroke"); }
        Same(t, original, f.Canvas(), metric + " cancelled stroke");

        var texture = new Texture2D(Side, Side, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
        try
        {
            var pixels = new Color32[Side * Side];
            for (int y = 70; y < 180; y++)
                for (int x = 70; x < 180; x++) pixels[y * Side + x] = new Color32(255,255,255,200);
            texture.SetPixels32(pixels);
            texture.Apply();
            var file = new FileLayerBehaviour { sourceTexture = texture };
            f.doc.layers.Insert(2, file.Owner);
            f.sdf.inputMode = EffectInputMode.Previous;
            Call(f.doc, "NormalizeModel");
            var before = f.Canvas();
            texture.SetPixel(70, 128, new Color32(255,0,0,200));
            texture.Apply();
            Same(t, before, f.Canvas(), metric + " RGB edit");
            t.Equal(1, f.reads, metric + " updated source inspected");
            t.Equal(0, f.fields + f.uploads, metric + " unchanged coverage skips solve and upload");
            f.Canvas();
            f.ExpectWork(t, 0, metric + " refreshed dependency key");
            texture.SetPixel(70, 128, new Color32(255,0,0,135));
            texture.Apply();
            var after = f.Canvas();
            f.ExpectWork(t, 1, metric + " subpixel edge edit with identical threshold sign");
            t.True(after[128 * Side + 70].r != before[128 * Side + 70].r, metric + " subpixel change visible");
            f.sdf.sourceChannel = SDFLayerBehaviour.SourceChannel.Luminance;
            f.Canvas();
            f.ExpectWork(t, 1, metric + " channel switch");
            texture.SetPixel(71, 128, new Color32(0,0,0,200));
            texture.Apply();
            f.Canvas();
            f.ExpectWork(t, 1, metric + " luminance changed");
        }
        finally { Object.DestroyImmediate(texture); }
    }

    static void IncrementalContours(TestContext t, DistanceMetric metric, bool longContour = false)
    {
        int size = longContour ? 256 : 96;
        using var f = new Fixture();
        f.sdf.metric = metric;
        var reference = new SDFLayerBehaviour { metric = metric };
        f.doc.layers.Add(reference.Owner);
        using var pixels = new Unity.Collections.NativeArray<Color32>(size * size, Unity.Collections.Allocator.TempJob);
        var mask = pixels;
        var layer = typeof(DistanceFieldLayerBehaviour);
        var atlas = layer.GetField("sharpAtlas", F);
        var cache = layer.GetField("contours", F);
        ulong revision = 0;
        void Box(int x, int y, int w, int h, byte alpha = 255)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++) mask[j * size + i] = new Color32(alpha, alpha, alpha, alpha);
        }
        static byte[] Bytes(Texture2D texture)
        {
            if (texture == null) return Array.Empty<byte>();
            var read = UnityEngine.Rendering.AsyncGPUReadback.Request(texture, 0);
            read.WaitForCompletion();
            if (read.hasError) throw new Exception("Contour field readback failed");
            return read.GetData<byte>().ToArray();
        }
        void Check(string edit, bool reuse = false)
        {
            string label = metric + " " + edit;
            var spec = Call(f.sdf, "Describe", 1f);
            t.True(Call(f.sdf, "PrepareSharpSource", pixels, size, size, spec) == null, label + " dirty");
            // The reference bypasses the history entirely, including its very first solve.
            Texture2D Solve(SDFLayerBehaviour target)
            {
                var field = (Texture2D)Call(target, "BuildField", pixels, size, size, spec, false);
                t.True((bool)Call(target, "RetainField", f.doc, field, ++revision, metric == DistanceMetric.MTSDF), label + " retained");
                return field;
            }
            var actual = Solve(f.sdf);
            var full = Solve(reference);
            t.True(Bytes(full).AsSpan().SequenceEqual(Bytes(actual)), label + " native field bits");
            t.True(Bytes((Texture2D)atlas.GetValue(reference)).AsSpan().SequenceEqual(Bytes((Texture2D)atlas.GetValue(f.sdf))), label + " join bits");
            Call(reference, "ForgetField");
            if (!reuse) return;
            var history = cache.GetValue(f.sdf);
            foreach (string name in new[] { "reusedPaths", "reusedFits", "reusedTrees", "reusedBands", "reusedRings" })
                t.True((int)history.GetType().GetField(name, F).GetValue(history) > 0, label + " " + name);
        }

        if (longContour)
        {
            object Cached(string name)
            {
                var history = cache.GetValue(f.sdf);
                return history.GetType().GetField(name, F).GetValue(history);
            }
            Box(20, 15, 200, 7);
            Check("short base");
            t.True(Cached("strips") == null, metric + " no strips for a short path");
            for (int x = 20; x < 219; x += 8) Box(x, 20, 3, 212);
            Check("long comb");
            t.True(Cached("strips") != null, metric + " growing contour becomes eligible");
            Box(60, 91, 10, 12);
            Check("bridge across cut");
            t.True((int)Cached("reusedLinks") > 0, metric + " kept unedited arcs");
            Box(63, 91, 5, 12, 0);
            Check("erase bridge");
            // With one transparent padding row, source row 95 maps to cut 96.
            Box(19, 95, 1, 1, 128);
            Check("threshold vertex on cut");
            t.True((bool)Cached("stripsDisabled") && Cached("strips") == null, metric + " rejected ambiguous cut");
            Box(19, 95, 1, 1, 0);
            Check("restore comb");
            Box(32, 140, 5, 3);
            Check("edit after rejection");
            t.True((bool)Cached("stripsDisabled") && Cached("strips") == null, metric + " no repeated cut attempts");
            Call(f.sdf, "ForgetField");
            Check("fresh history");
            t.True(Cached("strips") != null, metric + " reset rejection with field cache");
            return;
        }

        Box(4, 5, 20, 20); Box(5, 40, 16, 16); Box(42, 40, 16, 16); Box(10, 70, 55, 16);
        Check("small rectangles");
        var state = cache.GetValue(f.sdf);
        var trees = state.GetType().GetField("trees", F).GetValue(state) as System.Collections.IDictionary;
        t.Equal(metric == DistanceMetric.MTSDF ? 4 : 0, trees?.Count ?? 0, metric + " only colored small trees retained");

        // Keep the large fitted contour in a separate band from the edited island.
        Box(30, 5, 63, 5);
        for (int x = 30; x < 93; x += 3) Box(x, 10, 1, 15);
        Check("initial");
        // Cross the spatial tree threshold in both directions while retaining
        // the comb. Rebased tree indices must preserve the masks of its RGB branches.
        for (int x = 4; x < 92; x += 6) Box(x, 29, 3, 4);
        Check("insert detached islands", true);
        Box(0, 29, size, 4, 0);
        Check("remove detached islands", true);
        Box(21, 42, 3, 5, 176); Check("extend island", true);
        Box(18, 45, 27, 3); Check("join islands");
        Box(33, 40, 1, 16, 0); Check("cut bridge");
        Box(13, 73, 8, 8, 0); Check("hole");
        Box(16, 76, 2, 2); Check("nested island");
        Box(4, 5, 20, 20, 0); Check("remove first island");
        Box(12, 12, 1, 1, 128); Check("threshold contact");
        f.sdf.sharpMode = SharpDistanceMode.GuardedSharp;
        f.sdf.sourceChannel = SDFLayerBehaviour.SourceChannel.Luminance;
        f.sdf.sourceOffset = new Vector2(-2.25f, 1.5f);
        f.sdf.contourMergeDistance = .75f;
        foreach (SDFLayerBehaviour.SourceEdges edge in Enum.GetValues(typeof(SDFLayerBehaviour.SourceEdges)))
        {
            f.sdf.sourceEdges = edge;
            Check(edge + " invalidate");
            Box(0, 0, 12, 5, (byte)(255 - (int)edge * 23)); Check(edge + " border");
            Box(48, 47, 2, 2, (byte)(15 + (int)edge * 19)); Check(edge + " interior");
        }
        Box(0, 0, size, size, 0); Check("clear");
        Box(68, 48, 12, 16); Check("restart");
    }

    public static string Run() => TestContext.Run("Native SDF across canvas, previews and live stamps", t =>
    {
        IncrementalContours(t, DistanceMetric.Sharp);
        IncrementalContours(t, DistanceMetric.MTSDF);
        IncrementalContours(t, DistanceMetric.Sharp, true);
        IncrementalContours(t, DistanceMetric.MTSDF, true);
        SharpPainting(t, DistanceMetric.Sharp);
        SharpPainting(t, DistanceMetric.MTSDF);
        using var f = new Fixture();
        var baseline = f.Canvas();
        f.ExpectWork(t, 1, "Initial");
        Same(t, baseline, f.Canvas(), "Identical frame");
        f.ExpectWork(t, 0, "Second frame");
        var reduced = f.Canvas(8);
        f.ExpectWork(t, 0, "Change zoom");
        // The line is constant in Y over this footprint, so eight taps in one row equal the 8x8 average.
        float expected = 0;
        for (int x = 64; x < 72; x++) expected += baseline[128 * Side + x].r / 8;
        float coarse = reduced[16 * (Side / 8) + 8].r;
        t.True(expected < .7f, "Fixture contains an isolated thin contour");
        t.Near(expected, coarse, .04, "Minified output retains the native one-pixel contour");
        var view = f.Canvas(rect: new RectInt(68, 116, 48, 24));
        f.ExpectWork(t, 0, "Pan");
        t.Near(baseline[128 * Side + 68].r, view[12 * 48].r, .002, "Offscreen contour influences cropped pixels");
        f.sdf.inverted = true;
        var inverted = f.Canvas();
        t.Near(1 - baseline[128 * Side + 72].r, inverted[128 * Side + 72].r, .006, "Invert changes output");
        f.ExpectWork(t, 0, "Invert");
        f.sdf.encoding = SDFLayerBehaviour.OutputEncoding.Gradient;
        f.sdf.gradient.ColorMode = WhimTexGradientColorMode.Gamma;
        f.sdf.gradient.SetKeys(new[] { new GradientColorKey(Color.red, 0), new GradientColorKey(Color.blue, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
        var colored = f.Canvas();
        var tint = colored[128 * Side + 72];
        t.True(tint.g < .01f && Mathf.Max(tint.b,tint.r) > .05f, "Edited gradient produces red/blue output: " + tint.ToString("F4"));
        f.ExpectWork(t, 0, "Gradient");
        foreach (string method in new[] { "RenderLayerThumbnail", "RenderLayerPreviewFallback", "RenderHeightPreviewInput" })
        {
            var preview = f.Preview(method, 32);
            t.Equal(method == "RenderHeightPreviewInput" ? Side * 32 : 32 * 32, preview.Length, method + " size");
            f.ExpectWork(t, 0, method);
        }
        f.Capture(() => (RenderTexture)Call(f.doc, "RenderCanvas", Side));
        f.ExpectWork(t, 0, "Full-resolution composition without a window cache");
        f.upper.layerName = "Unrelated layer renamed";
        f.sdf.inverted = false;
        f.sdf.encoding = SDFLayerBehaviour.OutputEncoding.LinearData;
        Same(t, baseline, f.Canvas(), "Restore presentation after previews");
        f.ExpectWork(t, 0, "Reuse after secondary consumers");
        f.sdf.threshold = 220;
        t.True(f.Canvas()[128 * Side + 65].r > .99f, "Raised threshold removes the 200-alpha line");
        f.ExpectWork(t, 1, "Changed threshold");
        f.sdf.threshold = 128;
        Same(t, baseline, f.Canvas(), "Restore original threshold");
        f.StartStroke();
        try
        {
            f.Stamp(35);
            var pending = f.Canvas(painting: true);
            t.True(pending[128 * Side + 35].r < .5f, "New first stamp is inside the field");
            f.ExpectWork(t, 1, "New pending stamp");
            Same(t, pending, f.Canvas(painting: true), "Identical pending state");
            f.ExpectWork(t, 0, "No new pending stamps");
            f.Stamp(105);
            var changed = f.Canvas(painting: true);
            t.True(changed[128 * Side + 105].r < .5f && pending[128 * Side + 105].r > .99f, "Second stamp updates the same active source");
            f.ExpectWork(t, 1, "New pending pixels");
        }
        finally { Call(f.drawing, "CancelStroke"); }
        Same(t, baseline, f.Canvas(), "Cancelled stroke restores the full field");

        var backdrop = new ColorFillLayerBehaviour { color = Color.clear };
        f.doc.layers.Add(backdrop.Owner);
        f.sdf.inputMode = EffectInputMode.Specific;
        f.sdf.TargetLayerId = f.drawing.Id;
        Call(f.doc, "NormalizeModel");
        Same(t, baseline, f.Canvas(), "Explicit input selects the same Drawing");
        var specific = f.Preview("RenderLayerPreviewFallback", Side);
        backdrop.color = Color.white;
        Same(t, specific, f.Preview("RenderLayerPreviewFallback", Side), "Unrelated backdrop excluded from Specific input");
        f.ExpectWork(t, 0, "Unrelated backdrop edit");
        f.sdf.inputMode = EffectInputMode.AllBelow;
        var solid = f.Canvas();
        t.True(solid[128 * Side + 35].r < .05f, "All Below uses the opaque backdrop");
        f.ExpectWork(t, 1, "New composite input");
        backdrop.color = Color.clear;
        Same(t, baseline, f.Canvas(), "All Below follows changes to a contributing lower layer");
        f.ExpectWork(t, 1, "Backdrop alpha changed");

        f.sdf.inputMode = EffectInputMode.Specific;
        f.drawing.enabled = false;
        backdrop.color = Color.green;
        f.sdf.encoding = SDFLayerBehaviour.OutputEncoding.Gradient;
        f.sdf.gradient.SetKeys(new[] { new GradientColorKey(Color.red, 0), new GradientColorKey(Color.red, .5f),
            new GradientColorKey(Color.blue, .56f), new GradientColorKey(Color.blue, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .5f), new GradientAlphaKey(0, .56f), new GradientAlphaKey(0, 1) });
        var standalone = f.Preview("RenderLayerPreviewFallback", Side);
        var standaloneSmall = f.Preview("RenderLayerPreviewFallback", Side / 8);
        Color sum = Color.clear;
        float alpha = 0;
        for (int x = 64; x < 72; x++)
        {
            Color straight = standalone[128 * Side + x];
            sum += straight * straight.a;
            alpha += straight.a;
        }
        t.True(alpha > .5f && alpha < 7.5f, "Standalone footprint includes visible and transparent texels");
        var sample = standaloneSmall[16 * (Side / 8) + 8];
        t.Near(alpha / 8, sample.a, .003, "Downsampled alpha");
        for (int c = 0; c < 3; c++)
            t.Near(sum[c] / alpha, sample[c], .006, "Straight output after alpha-weighted RGB filtering, channel " + c);
        // Linear source-over against a constant backdrop commutes with alpha-weighted downsampling.
        // The default Standard layer blends in sRGB; it deliberately does not have that property.
        f.sdf.blendRange = LayerBlendRange.HDR;
        var fullTint = f.Canvas();
        var smallTint = f.Canvas(8);
        Color referenceTint = Color.clear;
        for (int x = 64; x < 72; x++) referenceTint += fullTint[128 * Side + x] / 8;
        t.True(referenceTint.r > .05f && referenceTint.g > .1f, "Reference footprint includes opaque colour and revealed backdrop");
        for (int c = 0; c < 4; c++)
            t.Near(referenceTint[c], smallTint[16 * (Side / 8) + 8][c], .012, "Minified gradient translucency over an opaque backdrop, channel " + c);
        backdrop.color = Color.clear;
        var outline = new OutlineLayerBehaviour { inputMode = EffectInputMode.Specific, TargetLayerId = f.drawing.Id,
            outlineWidth = 3, outlineColor = Color.green };
        f.sdf.enabled = false;
        f.drawing.enabled = false;
        f.doc.layers.Insert(0, outline.Owner);
        Call(f.doc, "NormalizeModel");
        var border = f.Canvas();
        f.ExpectWork(t, 1, "Initial Outline");
        var smallBorder = f.Canvas(8);
        f.ExpectWork(t, 0, "Outline at another zoom");
        float coverage = 0;
        for (int x = 64; x < 72; x++) coverage += border[128 * Side + x].a / 8;
        t.True(coverage > .15f && coverage < .9f, "Reference has a subpixel-width outline in the reduced view");
        t.Near(coverage, smallBorder[16 * (Side / 8) + 8].a, .04, "Minify after applying outline coverage");
        outline.outlineWidth = 7;
        var wider = f.Canvas();
        f.ExpectWork(t, 0, "Outline remap only");
        t.True(wider[128 * Side + 71].a > border[128 * Side + 71].a + .25f, "Wider outline changes coverage");

        // Native deserialization can replace a managed layer without dispatching its ordinary detach callback.
        using var neighbour = new Fixture();
        neighbour.Canvas();
        var resident = typeof(SDFLayerBehaviour).BaseType.GetField("field", F);
        var removedField = (Texture2D)resident.GetValue(outline);
        var otherField = (Texture2D)resident.GetValue(neighbour.sdf);
        t.True(removedField != null && otherField != null, "Both documents have resident fields");
        f.doc.layers[0] = new ColorFillLayerBehaviour().Owner;
        try
        {
            Call(f.doc, "NormalizeModel");
            t.True(removedField == null, "Replacing a layer releases its obsolete field");
            t.True(otherField != null, "A different document retains its own field");
        }
        finally { Call(outline, "ReleaseTransientResources"); }
    });

    // Separate opt-in case because committing a native Undo group requires an isolated Editor.
    public static string StrokeUndo() => TestContext.Run("Native SDF after Drawing Undo and Redo", t =>
    {
        using var f = new Fixture();
        Call(f.doc, "ResetUndoTrackingAfterLoad");
        var before = f.Canvas();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        f.StartStroke();
        f.Stamp(35);
        Call(f.drawing, "EndStroke");
        Call(f.drawing, "FinishStrokeStorage");
        Call(f.doc, "MarkChanged");
        Undo.FlushUndoRecordObjects();
        Undo.CollapseUndoOperations(group);
        var after = f.Canvas();
        t.True(after[128 * Side + 35].r < .5f && before[128 * Side + 35].r > .99f, "Committed stroke changes the SDF");
        Undo.PerformUndo();
        Call(f.drawing, "ReconcilePixelUndo");
        Same(t, before, f.Canvas(), "Undo restores the native field");
        Undo.PerformRedo();
        Call(f.drawing, "ReconcilePixelUndo");
        Same(t, after, f.Canvas(), "Redo restores the committed field");
    });
}
