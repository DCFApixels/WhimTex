using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UIElements;
using DCFApixels.WhimTex;
using WhimTex.Tests.UnityC;

// Only package-owned members are reflected; all inputs and windows are transient.
public static class SmudgeBrushTests
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static float scenarioMixing = 1;
    static FixtureScope S => FixtureContext.Scope;
    static WhimTex.Tests.TestContext T => FixtureContext.Context;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FixtureScope, OwnedJournal> journals = new();
    static OwnedJournal Journal => journals.GetValue(S, scope => scope.OwnDisposable(new OwnedJournal(scope)));
    sealed class OwnedJournal : IDisposable
    {
        readonly FixtureScope scope;
        readonly PaintTileHistoryTests.DiskScope disk = new();
        internal readonly System.Collections.Generic.List<WhimTexDocument> documents = new();
        internal readonly System.Collections.Generic.List<DrawingLayerBehaviour> drawings = new();
        internal readonly System.Collections.Generic.List<WhimTexWindow> windows = new();
        internal OwnedJournal(FixtureScope scope) { this.scope = scope; }
        public void Dispose()
        {
            var errors = new System.Collections.Generic.List<Exception>();
            void Clean(Action action) { try { action(); } catch (Exception error) { errors.Add(error); } }
            // OnDisable may finish an owned stroke: keep the private journal attached
            // until every owned window and pixel-history cursor has been released.
            foreach (var window in windows) Clean(() => scope.CloseWindow(window));
            foreach (var drawing in drawings)
            {
                Clean(() => Call(drawing, "ReleasePaintSurface"));
                Clean(() => PaintTileHistoryTests.ReleaseOwnedHistory(drawing));
            }
            foreach (var document in documents) if (document != null)
            {
                Clean(() => PaintTileHistoryTests.ReleaseOwnedHistory(document));
                Clean(() => Undo.ClearUndo(document));
            }
            Clean(disk.Dispose);
            journals.Remove(scope);
            if (errors.Count != 0) throw new AggregateException("Owned Smudge journal cleanup failed; stop subsequent batches.", errors);
        }
    }
    static object Call(object owner, string name, params object[] args) =>
        (owner as Type ?? owner.GetType()).GetMethod(name, Flags).Invoke(owner is Type ? null : owner, args);
    static object Get(object owner, string name) => owner.GetType().GetField(name, Flags).GetValue(owner);
    static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);
    static Texture2D Pixels(DrawingLayerBehaviour layer) => (Texture2D)typeof(DrawingLayerBehaviour).GetProperty("StoredTexture", Flags).GetValue(layer);
    static WhimTexDocument Document(int width = 128, int height = 64)
    {
        var journal = Journal;
        var doc = S.Own(ScriptableObject.CreateInstance<WhimTexDocument>());
        journal.documents.Add(doc);
        doc.width = width; doc.height = height;
        return doc;
    }
    static DrawingLayerBehaviour Drawing(WhimTexDocument doc, Func<int, int, Color> color, int width = 128, int height = 64)
    {
        var texture = S.Own(new Texture2D(width, height, TextureFormat.RGBAHalf, false, true));
        var values = new Color[width * height];
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) values[y * width + x] = color(x, y);
        texture.SetPixels(values); texture.Apply();
        var drawing = (DrawingLayerBehaviour)Call(typeof(DrawingLayerBehaviour), "FromMergedTexture", texture);
        Journal.drawings.Add(drawing);
        doc.layers.Add(drawing);
        Call(doc, "NormalizeModel");
        return drawing;
    }
    static void Begin(WhimTexDocument doc, DrawingLayerBehaviour layer, Vector2 uv, float size = 20, RenderTexture sample = null, bool tiled = false, float mixing = -1)
    {
        Call(doc, "GetPaintTransform", layer.Owner);
        Call(layer, "PrepareStroke", doc.width, doc.height, "Smudge test");
        Call(layer, "BeginStroke", uv);
        Call(layer, "BeginSmudgeStroke", uv, doc.width, doc.height, size, sample, tiled, mixing < 0 ? scenarioMixing : mixing);
    }
    static void Segment(WhimTexDocument doc, DrawingLayerBehaviour layer, Vector2 from, Vector2 to,
        float strength = .95f, float flow = 1, float hardness = .8f, Texture selection = null) =>
        Call(layer, "SmudgeSegment", from, to, doc.width, doc.height, hardness, strength, flow, selection);
    static void End(DrawingLayerBehaviour layer)
    {
        Call(layer, "EndStroke"); Call(layer, "SyncSurfaceToTexture");
        foreach (string field in new[] { "smudgeCarry", "smudgeNext", "smudgeBackdrop", "smudgeSample", "smudgeSampleBackdrop", "smudgeTransport" })
            T.True(Get(layer, field) == null, "Owned Smudge buffer released: " + field);
    }
    static double Difference(Color[] a, Color[] b)
    {
        double sum = 0;
        for (int i = 0; i < a.Length; i++) sum += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b) + Math.Abs(a[i].a - b[i].a);
        return sum;
    }
    static Color Split(int x, int y) => x < 48 ? new Color(3, .1f, -.2f, 1) : new Color(.1f, .2f, 2, 1);
    static Vector2 Start => new Vector2(40f / 128, .5f);
    static Vector2 Finish => new Vector2(84f / 128, .5f);

    public static string Hybrid() => FixtureContext.Run("Smudge coupled deformation and positive color history", () =>
    {
        foreach (float mixing in new[] { 0f, .25f, .5f, .75f, 1f })
        foreach (float strength in new[] { .8f, 1f })
        {
            var doc = Document(256, 128);
            var layer = Drawing(doc, (x, y) => Mathf.Sin(x * .19f) * Mathf.Sin(y * .16f) > 0
                ? new Color(.12f, .7f, .82f, 1) : new Color(.7f, .82f, .12f, 1), 256, 128);
            var last = new Vector2(80.25f / 256, 64.25f / 128);
            Begin(doc, layer, last, 40, mixing: mixing);
            for (int i = 1; i <= 16 * 84; i++)
            {
                float a = i / 84f * Mathf.PI * 2;
                var next = new Vector2((66.25f + 14 * Mathf.Cos(a)) / 256, (64.25f + 14 * Mathf.Sin(a)) / 128);
                Segment(doc, layer, last, next, strength, 1, 1); last = next;
            }
            var actual = ReadSurface((RenderTexture)Get(layer, "paintSurface")).GetPixels();
            bool finite = true, bounded = true, opaque = true;
            foreach (var c in actual)
            {
                finite &= float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b) && float.IsFinite(c.a);
                opaque &= c.a >= .998f && c.a <= 1.002f;
                bounded &= c.r / c.a >= .117f && c.r / c.a <= .703f && c.g / c.a >= .697f && c.g / c.a <= .823f && c.b / c.a >= .117f && c.b / c.a <= .823f;
            }
            string label = mixing + "/" + strength;
            T.True(finite && opaque, "16 repeated circles remain finite and opaque: " + label);
            T.True(bounded, "Positive contributions do not invent dark/bright colors on overlaps: " + label);
            var transport = Get(layer, "smudgeTransport");
            if (mixing == 0)
            {
                T.True(Get(transport, "paint") == null && Get(layer, "smudgeCarry") == null, "Pure deformation has no cumulative RGB history or carry");
                var coordinates = (RenderTexture)Get(transport, "coordinates");
                T.True(coordinates.width < 256, "Stroke history is cropped, not full-canvas");
            }
            T.True(mixing != 1 || transport == null, "Mixing 100 uses the original endpoint without deformation buffers");
            End(layer); ReleaseDocument(doc, layer);
        }
        Color[][] outputs = new Color[3][];
        for (int variant = 0; variant < 3; variant++)
        {
            var doc = Document(256, 128);
            var layer = Drawing(doc, (x, y) => y % 4 < 2 ? (x < 90 ? Color.white : Color.blue) : Color.black, 256, 128);
            var from = new Vector2(64.25f / 256, 64.25f / 128); var to = new Vector2(175.25f / 256, 64.25f / 128);
            Begin(doc, layer, from, 32, mixing: variant * .5f); Segment(doc, layer, from, to, .8f, 1, 1); End(layer);
            outputs[variant] = Pixels(layer).GetPixels();
            if (variant == 0)
            {
                double contrast = 0;
                for (int y = 56; y < 72; y++) for (int x = 130; x < 138; x++) contrast += outputs[0][y * 256 + x].r * (y % 4 < 2 ? 1 : -1);
                T.True(contrast / 64 > .6, "Pure deformation retains transverse high-frequency detail without compensation");
            }
        }
        var lerp = new Color[outputs[0].Length];
        for (int i = 0; i < lerp.Length; i++) lerp[i] = Color.LerpUnclamped(outputs[0][i], outputs[2][i], .5f);
        T.True(Difference(lerp, outputs[1]) / lerp.Length > .001, "Hybrid couples each dab rather than interpolating finished images");

        foreach (float mixing in new[] { 0f, .25f, .75f })
        {
            var doc = Document(); var layer = Drawing(doc, Split); var original = Pixels(layer).GetPixels();
            Begin(doc, layer, Start, mixing: mixing); End(layer);
            T.Near(0, Difference(original, Pixels(layer).GetPixels()), .001, "Hybrid click is a no-op");
            foreach (var settings in new[] { new Vector2(0, 1), new Vector2(1, 0) })
            {
                Begin(doc, layer, Start, mixing: mixing); Segment(doc, layer, Start, Finish, settings.x, settings.y); End(layer);
                T.Near(0, Difference(original, Pixels(layer).GetPixels()), .001, "Hybrid zero Strength/Flow is a no-op");
            }
            Color[][] results = new Color[2][];
            for (int variant = 0; variant < 2; variant++)
            {
                var target = Drawing(doc, Split); Begin(doc, target, Start, mixing: mixing);
                Vector2 last = Start;
                int pieces = variant == 0 ? 1 : 44;
                for (int i = 1; i <= pieces; i++) { var next = Vector2.Lerp(Start, Finish, i / (float)pieces); Segment(doc, target, last, next, .8f, .7f, .6f); last = next; }
                End(target); results[variant] = Pixels(target).GetPixels();
            }
            T.Near(0, Difference(results[0], results[1]) / original.Length, .001, "Hybrid sampling is independent of raw pointer-event density");
        }
    });

    public static string HybridIntegration()
    {
        scenarioMixing = .25f;
        try { return Run(); }
        finally { scenarioMixing = 1; }
    }

    // Translating along stripes must not erase detail across the stroke. Compare
    // actual stored pixels, not a replacement CPU model of the transport shader.
    public static string Quality() => FixtureContext.RunReport("Smudge feedback and transverse pixel detail", () =>
    {
        var reports = new System.Collections.Generic.List<string>();
        VerifyPaintedPatchFeedback(reports);
        VerifyPickupMixture(reports);
        foreach (bool sampled in new[] { false, true })
        foreach (int nativeScale in new[] { 1, 2 })
        foreach (float phase in new[] { 0f, .35f })
        foreach (bool soft in new[] { false, true })
        {
            const int width = 256, height = 128;
            var doc = Document(width, height);
            Color Stripe(int x, int y) => y % 4 < 2 ? Color.white : Color.black;
            var layer = Drawing(doc, sampled ? (Func<int, int, Color>)((x, y) => Color.clear) : Stripe,
                width * nativeScale, height * nativeScale);
            var donor = sampled ? Drawing(doc, Stripe, width, height) : null;
            RenderTexture sample = null;
            if (sampled)
            {
                sample = S.Temporary(RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
                Graphics.Blit(Pixels(donor), sample);
            }
            var start = new Vector2(64f / width, (64 + phase) / height);
            var finish = start + new Vector2(82f / width, 0);
            Begin(doc, layer, start, 32, sample);
            Segment(doc, layer, start, finish, .8f, soft ? .3f : 1, soft ? .55f : 1);
            var source = sampled ? (RenderTexture)Get(layer, "smudgeSample") : (RenderTexture)Get(layer, "paintSurface");
            var read = S.Own(new Texture2D(source.width, source.height, TextureFormat.RGBAFloat, false, true));
            var active = RenderTexture.active;
            try { RenderTexture.active = source; read.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0); }
            finally { RenderTexture.active = active; }
            double contrast = 0;
            int scale = sampled ? 1 : nativeScale;
            for (int y = 56 * scale; y < 72 * scale; y++)
            for (int x = 136 * scale; x < 144 * scale; x++)
                contrast += read.GetPixel(x, y).r * (y % 4 < 2 ? 1 : -1);
            contrast /= 64 * scale * scale;
            string label = "sample=" + sampled + " native=" + nativeScale + " phase=" + phase + " soft=" + soft;
            T.Near(1, contrast, .01, "No cumulative transverse blur: " + label);
            reports.Add(label + " contrast=" + contrast.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
            End(layer);
            if (sample != null) S.Release(sample);
        }
        foreach (bool perspective in new[] { false, true })
        {
            var doc = Document(256, 128);
            var layer = Drawing(doc, (x, y) => y % 4 < 2 ? new Color(3, -.25f, .2f, .5f) : new Color(0, -.25f, .2f, .5f), 1024, 512);
            var transform = layer.Owner.transform;
            if (perspective)
                T.True(transform.TrySetMatrix(new ProjectiveMatrix { m00 = 1.2, m11 = 1, m20 = 1, m22 = 1 }), "Set owned projective transform");
            else { transform.rotation = 27; transform.scale = new Double2(.8, 1.1); }
            layer.Owner.transform = transform;
            var from = new Vector2(.25f, .503f); var to = new Vector2(.65f, .503f);
            var original = Pixels(layer).GetPixels();
            Begin(doc, layer, from, 20);
            int beforeWidth = ((RenderTexture)Get(layer, "smudgeCarry")).width;
            Segment(doc, layer, from, to, .8f, .65f, .6f);
            int afterWidth = ((RenderTexture)Get(layer, "smudgeCarry")).width;
            T.True(!perspective || afterWidth > beforeWidth, "Projective carry grows along the path");
            End(layer);
            double error = 0;
            var actual = Pixels(layer).GetPixels();
            for (int y = 240; y < 272; y++) for (int x = 512; x < 640; x++)
                error += Difference(new[] { original[y * 1024 + x] }, new[] { actual[y * 1024 + x] });
            error /= 32 * 128;
            T.Near(0, error, .01, "Native transverse HDR/alpha detail survives " + (perspective ? "perspective growth" : "rotation"));
            reports.Add("perspective=" + perspective + " error=" + error.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
        }
        var wideDoc = Document(2048, 128);
        var wide = Drawing(wideDoc, (x, y) => y % 4 < 2 ? Color.white : Color.black, 2048, 128);
        var wideStart = new Vector2(.35f, .503f);
        Begin(wideDoc, wide, wideStart, 1120);
        T.True(((RenderTexture)Get(wide, "smudgeCarry")).width > 1024, "Large tips are not downsampled to the old 1024 limit");
        Segment(wideDoc, wide, wideStart, new Vector2(.65f, .503f), .8f, 1, 1); End(wide);
        T.Near(1, Pixels(wide).GetPixel(1250, 64).r - Pixels(wide).GetPixel(1250, 66).r, .01, "Large tip preserves transverse stripes");

        Color[][] masks = new Color[2][];
        for (int variant = 0; variant < 2; variant++)
        {
            var doc = Document(); var layer = Drawing(doc, (x, y) => Color.clear);
            var donor = Drawing(doc, (x, y) => Color.red);
            var sample = S.Temporary(RenderTexture.GetTemporary(128, 64, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
            Graphics.Blit(Pixels(donor), sample);
            var start = new Vector2(.5f, (32.2f + variant * .6f) / 64);
            Begin(doc, layer, start, 10, sample);
            Segment(doc, layer, start, start + new Vector2(1.01f / 128, 0), 1, 1, .5f); End(layer);
            masks[variant] = Pixels(layer).GetPixels(); S.Release(sample);
        }
        T.True(Difference(masks[0], masks[1]) > .1, "Fractional positions change the soft mask even within one color-grid pixel");
        return string.Join("; ", reports);
    });

    // Independent pixel-space reference: refresh carried pixels from the painted
    // result, with explicit retention. No production shader or spacing helper is reused.
    static void VerifyPaintedPatchFeedback(System.Collections.Generic.List<string> reports)
    {
        const int width = 128, height = 64, size = 20;
        foreach (bool sampled in new[] { false, true })
        foreach (bool curved in new[] { false, true })
        foreach (float strength in new[] { 1f, .65f })
        foreach (float flow in new[] { 1f, .45f })
        {
            Color Input(int x, int y) => x < 46
                ? new Color(3, -.25f, .2f + .1f * Mathf.Sin(y * .8f), .65f)
                : new Color(.1f, .4f, 2, .3f);
            var doc = Document(width, height);
            var layer = Drawing(doc, sampled ? (Func<int, int, Color>)((x, y) => Color.clear) : Input);
            var donor = sampled ? Drawing(doc, Input) : layer;
            RenderTexture sample = null;
            if (sampled)
            {
                sample = S.Temporary(RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
                Graphics.Blit(Pixels(donor), sample);
            }
            var from = new Vector2(40.25f / width, 32.25f / height);
            var path = curved ? new[] { new Vector2(40.25f, 32.25f), new Vector2(64.25f, 42.25f),
                new Vector2(44.25f, 24.25f), new Vector2(65.25f, 32.25f) } :
                new[] { new Vector2(40.25f, 32.25f), new Vector2(64.25f, 32.25f) };
            Begin(doc, layer, from, size, sample);
            var initialPixels = ReadSurface((RenderTexture)Get(layer, sampled ? "smudgeSample" : "paintSurface")).GetPixels();
            var initialCarry = ReadSurface((RenderTexture)Get(layer, "smudgeCarry")).GetPixels();
            Vector2 firstPoint = Vector2.LerpUnclamped(path[0], path[1], 1.01f / Vector2.Distance(path[0], path[1]));
            Segment(doc, layer, from, new Vector2(firstPoint.x / width, firstPoint.y / height), strength, flow, .4f);
            T.True((bool)typeof(DrawingLayerBehaviour).GetProperty("SmudgeStrokeChanged", Flags).GetValue(layer), "One reference dab was deposited");
            var firstSurface = (RenderTexture)Get(layer, sampled ? "smudgeSample" : "paintSurface");
            var firstPainted = ReadSurface(firstSurface).GetPixels();
            var firstCarry = (RenderTexture)Get(layer, "smudgeCarry");
            var firstCarried = ReadSurface(firstCarry).GetPixels();
            Vector2 actualCenter = (Vector2)Get(layer, "smudgeLastCenter");
            int firstLeft = Mathf.FloorToInt(actualCenter.x * width) - firstCarry.width / 2;
            int firstBottom = Mathf.FloorToInt(actualCenter.y * height) - firstCarry.height / 2;
            double firstError = 0;
            for (int y = 0; y < firstCarry.height; y++) for (int x = 0; x < firstCarry.width; x++)
            {
                int i = y * firstCarry.width + x;
                Color predicted = Color.LerpUnclamped(firstPainted[(firstBottom + y) * width + firstLeft + x], initialCarry[i], strength);
                firstError += Difference(new[] { predicted }, new[] { firstCarried[i] });
            }
            T.Near(0, firstError / firstCarried.Length, .002, "Pickup uses actual post-deposit pixels and the requested retention (one half-float write)");
            var centers = new System.Collections.Generic.List<Vector2>();
            double nextDistance = 1;
            for (int segment = 1; segment < path.Length; segment++)
            {
                Vector2 runtimeFrom = segment == 1 ? firstPoint : path[segment - 1];
                Segment(doc, layer, new Vector2(runtimeFrom.x / width, runtimeFrom.y / height),
                    new Vector2(path[segment].x / width, path[segment].y / height), strength, flow, .4f);
                double distance = Vector2.Distance(path[segment - 1], path[segment]);
                while (nextDistance <= distance + 1e-7)
                {
                    centers.Add(Vector2.LerpUnclamped(path[segment - 1], path[segment], (float)(nextDistance / distance)));
                    nextDistance += 1;
                }
                nextDistance -= distance;
            }
            // Model both legal half-float write roundings without choosing an OS/GPU.
            // This isolates transport correctness from accumulated format quantization.
            var surface = (RenderTexture)Get(layer, sampled ? "smudgeSample" : "paintSurface");
            var actual = ReadSurface(surface).GetPixels();
            double error = double.PositiveInfinity;
            foreach (bool truncate in new[] { false, true })
            {
            var expected = (Color[])initialPixels.Clone();
            var expectedCarry = (Color[])initialPixels.Clone();
            Vector2 previousCenter = path[0];
            foreach (Vector2 center in centers)
            {
                var before = (Color[])expected.Clone();
                var beforeCarry = (Color[])expectedCarry.Clone();
                int dx = Mathf.FloorToInt(center.x) - Mathf.FloorToInt(previousCenter.x);
                int dy = Mathf.FloorToInt(center.y) - Mathf.FloorToInt(previousCenter.y);
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
                {
                    float radius = Vector2.Distance(new Vector2(x + .5f, y + .5f), center) / (size * .5f);
                    float t = Mathf.Clamp01((radius - .4f) / .6f);
                    float coverage = (1 - t * t * (3 - 2 * t)) * strength * flow;
                    int sx = x - dx, sy = y - dy;
                    Color source;
                    if (strength == 1)
                    {
                        float px = x - (center.x - path[0].x), py = y - (center.y - path[0].y);
                        int ix = Mathf.FloorToInt(px), iy = Mathf.FloorToInt(py);
                        Color Read(int xx, int yy) => xx < 0 || xx >= width || yy < 0 || yy >= height ? Color.clear : initialPixels[yy * width + xx];
                        source = Color.LerpUnclamped(Color.LerpUnclamped(Read(ix, iy), Read(ix + 1, iy), px - ix),
                            Color.LerpUnclamped(Read(ix, iy + 1), Read(ix + 1, iy + 1), px - ix), py - iy);
                    }
                    else source = sx < 0 || sx >= width || sy < 0 || sy >= height ? Color.clear : beforeCarry[sy * width + sx];
                    expected[y * width + x] = ReferenceHalf(Color.LerpUnclamped(before[y * width + x], source, coverage), truncate);
                    expectedCarry[y * width + x] = ReferenceHalf(Color.LerpUnclamped(expected[y * width + x], source, strength), truncate);
                }
                previousCenter = center;
            }
            error = Math.Min(error, Difference(expected, actual) / expected.Length);
            }
            T.Near(0, error, .002, "Post-deposit feedback matches independent RGBA transport: sample=" + sampled + " curved=" + curved + " strength=" + strength + " flow=" + flow);
            reports.Add("feedback=" + sampled + "/" + curved + "/" + strength + "/" + flow + " error=" + error.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
            var carry = (RenderTexture)Get(layer, "smudgeCarry");
            var carried = ReadSurface(carry).GetPixels();
            if (strength == 1)
                T.Near(0, Difference(initialCarry, carried), 0, "Strength 100 keeps initial HDR/RGBA patch exact on soft/low-Flow strokes and turns");
            End(layer);
            if (sample != null) S.Release(sample);
        }

        var hardDoc = Document(); var hard = Drawing(hardDoc, (x, y) => Color.clear);
        var opaque = Drawing(hardDoc, (x, y) => Color.red);
        var hardSample = S.Temporary(RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
        Graphics.Blit(Pixels(opaque), hardSample);
        var hardStart = new Vector2(40.25f / width, 32.25f / height);
        Begin(hardDoc, hard, hardStart, 20, hardSample);
        Segment(hardDoc, hard, hardStart, hardStart + new Vector2(1f / width, 0), 1, 1, 1);
        var hardPixels = ReadSurface((RenderTexture)Get(hard, "paintSurface")).GetPixels();
        int partial = 0;
        foreach (Color pixel in hardPixels) if (pixel.a > .01f && pixel.a < .99f) partial++;
        T.True(partial > 8, "Fully hard round tip has antialiased boundary pixels");
        End(hard); S.Release(hardSample);
    }

    static Color ReferenceHalf(Color value, bool truncate)
    {
        float Round(float component)
        {
            ushort bits = Mathf.FloatToHalf(component);
            if (truncate && Mathf.Abs(Mathf.HalfToFloat(bits)) > Mathf.Abs(component)) bits--;
            return Mathf.HalfToFloat(bits);
        }
        return new Color(Round(value.r), Round(value.g), Round(value.b), Round(value.a));
    }

    static void VerifyPickupMixture(System.Collections.Generic.List<string> reports)
    {
        const int width = 24, height = 24;
        var material = S.Own(new Material(Shader.Find("Hidden/WhimTex/SmudgeBrush")));
        var source = S.Own(new Texture2D(width, height, TextureFormat.RGBAFloat, false, true));
        var carry = S.Own(new Texture2D(width, height, TextureFormat.RGBAFloat, false, true));
        var target = S.Temporary(RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
        var samples = new Color[width * height]; var retained = new Color[samples.Length];
        material.SetVector("_ColorDimensions", new Vector4(width, height, 0, 0));
        material.SetVector("_ColorSize", new Vector4(width, height, 0, 0));
        material.SetVector("_ColorOrigin", Vector4.zero); material.SetFloat("_Wrap", 0);
        foreach (int pattern in new[] { 0, 1, 2, 3 })
        foreach (float strength in new[] { 0f, .2f, .8f, .95f, 1f })
        {
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                float stripe = (x / 3 + y / 3) % 2 == 0 ? 1 : 0;
                samples[i] = new Color(.2f, -.3f, 1.2f, .7f);
                retained[i] = pattern == 0 ? new Color(3, -.25f, .8f, .7f) : new Color(1 + 2 * stripe, -.25f + .5f * stripe, .8f, .7f);
                if (pattern == 2) samples[i] = retained[i];
                if (pattern == 3) samples[i].a = x % 2 == 0 ? 0 : 1;
            }
            source.SetPixels(samples); source.Apply(); carry.SetPixels(retained); carry.Apply();
            material.SetTexture("_Carry", carry); material.SetFloat("_PickupRetention", strength);
            RenderTexture active = RenderTexture.active; bool srgb = GL.sRGBWrite;
            try { GL.sRGBWrite = false; Graphics.Blit(source, target, material, 0); }
            finally { RenderTexture.active = active; GL.sRGBWrite = srgb; }
            var actual = ReadSurface(target).GetPixels(); double error = 0, alphaError = 0;
            bool bounded = true;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                var predicted = Color.LerpUnclamped(samples[i], retained[i], strength);
                error += Difference(new[] { predicted }, new[] { actual[i] });
                alphaError = Math.Max(alphaError, Math.Abs(predicted.a - actual[i].a));
                bounded &= actual[i].r >= .1999f && actual[i].r <= 3.0001f && actual[i].g >= -.3001f && actual[i].g <= .2501f;
            }
            T.Near(0, alphaError, 1e-6, "Pickup alpha is the requested linear mixture");
            T.True(bounded, "HDR/negative colors remain inside input ranges, without overshoot");
            T.Near(0, error / actual.Length, 2e-6, "Pickup is a pointwise RGBA mixture, with no sharpening or neighbor-dependent contours: " + pattern + "/" + strength);
        }
        S.Release(target);

        reports.Add("pointwise pickup: 20 HDR/RGBA pattern and retention combinations, no detail compensation");
    }

    static Texture2D ReadSurface(RenderTexture surface)
    {
        var image = S.Own(new Texture2D(surface.width, surface.height, TextureFormat.RGBAFloat, false, true));
        var active = RenderTexture.active;
        try { RenderTexture.active = surface; image.ReadPixels(new Rect(0, 0, surface.width, surface.height), 0, 0); image.Apply(); }
        finally { RenderTexture.active = active; }
        return image;
    }

    public static string Run() => FixtureContext.Run("Smudge pixels, spacing, masks, HDR, transforms and sampling", () =>
    {
        var doc = Document(); var layer = Drawing(doc, Split);
        var original = Pixels(layer).GetPixels();
        var previous = RenderTexture.active;
        Begin(doc, layer, Start); End(layer);
        T.Near(0, Difference(original, Pixels(layer).GetPixels()), .001, "A click without movement leaves pixels unchanged");
        foreach (var settings in new[] { new Vector2(0, 1), new Vector2(1, 0) })
        {
            Begin(doc, layer, Start); Segment(doc, layer, Start, Finish, settings.x, settings.y); End(layer);
            T.Near(0, Difference(original, Pixels(layer).GetPixels()), .001, "Zero Strength/Flow does not paint");
        }
        Begin(doc, layer, Start); Segment(doc, layer, Start, Finish); End(layer);
        var single = Pixels(layer).GetPixels();
        T.True(Difference(original, single) > 10, "Dragging changes actual Drawing pixels");
        T.True(Pixels(layer).GetPixel(62, 32).r > .4f, "Color is carried in the direction of movement");
        T.True(Pixels(layer).GetPixel(56, 32).r > 1 && Pixels(layer).GetPixel(42, 32).b < 0, "HDR and negative RGB survive");
        T.Near(0, Difference(new[] { original[0], original[32 * 128 + 110] }, new[] { single[0], single[32 * 128 + 110] }), .001, "Pixels outside the brush remain exact");
        T.True(RenderTexture.active == previous, "Smudge restores caller render target");

        var segmented = Drawing(doc, Split);
        Begin(doc, segmented, Start);
        Vector2 last = Start;
        for (int i = 1; i <= 44; i++) { Vector2 next = Vector2.Lerp(Start, Finish, i / 44f); Segment(doc, segmented, last, next); last = next; }
        End(segmented);
        T.True(Difference(single, Pixels(segmented).GetPixels()) / single.Length < .0003, "The same path is independent of pointer-event segmentation");

        var turns = new[] { Start, new Vector2(84f / 128, 24f / 64), new Vector2(60f / 128, 42f / 64) };
        Color[][] turnResults = new Color[2][];
        for (int density = 0; density < 2; density++)
        {
            var turning = Drawing(doc, Split); Begin(doc, turning, turns[0]);
            for (int segment = 1; segment < turns.Length; segment++)
            {
                int pieces = density == 0 ? 1 : 40;
                Vector2 previousPoint = turns[segment - 1];
                for (int piece = 1; piece <= pieces; piece++)
                {
                    Vector2 next = Vector2.Lerp(turns[segment - 1], turns[segment], piece / (float)pieces);
                    Segment(doc, turning, previousPoint, next, 1, .65f, .4f); previousPoint = next;
                }
            }
            End(turning); turnResults[density] = Pixels(turning).GetPixels();
        }
        T.Near(0, Difference(turnResults[0], turnResults[1]) / single.Length, .0003,
            "Soft diagonal stroke and direction reversal do not depend on pointer-event density");

        var gentle = Drawing(doc, Split);
        Begin(doc, gentle, Start); Segment(doc, gentle, Start, Finish, .95f, .1f); End(gentle);
        T.True(Difference(original, Pixels(gentle).GetPixels()) < Difference(original, single), "Lower Flow deposits less color");
        var shortCarry = Drawing(doc, Split);
        Begin(doc, shortCarry, Start); Segment(doc, shortCarry, Start, Finish, .2f); End(shortCarry);
        T.True(Pixels(shortCarry).GetPixel(70, 32).r < Pixels(layer).GetPixel(70, 32).r, "Lower Strength picks up the destination sooner");

        var selection = S.Own(new Texture2D(128, 64, TextureFormat.RGBA32, false, true));
        var mask = new Color[128 * 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 128; x++) mask[y * 128 + x] = x < 60 ? Color.white : Color.black;
        selection.SetPixels(mask); selection.Apply(); selection.filterMode = FilterMode.Point;
        var masked = Drawing(doc, Split);
        Begin(doc, masked, Start); Segment(doc, masked, Start, Finish, .95f, 1, .8f, selection); End(masked);
        T.True(Pixels(masked).GetPixel(54, 32).r > .2f, "Selection permits a deposit inside");
        T.Near(original[32 * 128 + 72].r, Pixels(masked).GetPixel(72, 32).r, .001, "Selection blocks deposits outside");

        var alphaDoc = Document();
        var alpha = Drawing(alphaDoc, (x, y) => x < 48 ? new Color(4, 0, 0, .5f) : new Color(0, 9, 0, 0));
        Begin(alphaDoc, alpha, Start); Segment(alphaDoc, alpha, Start, Finish, 1); End(alpha);
        var carried = Pixels(alpha).GetPixel(72, 32);
        T.True(carried.a > .1f && carried.a <= .501f && carried.r > 3.9f && Math.Abs(carried.g) < .01,
            "Transparent RGB does not produce colored fringes; carried alpha and HDR stay intact");

        var nativeDoc = Document(128, 64);
        var native = Drawing(nativeDoc, (x, y) => Split(x / 2, y / 2), 256, 128);
        var transform = native.Owner.transform; transform.position = new Vector2(8, 0); native.Owner.transform = transform;
        Begin(nativeDoc, native, Start); Segment(nativeDoc, native, Start, Finish); End(native);
        T.True(Pixels(native).width == 256 && Pixels(native).height == 128, "Native Drawing resolution is preserved");
        T.True(Pixels(native).GetPixel(120, 64).r > .2f, "Translated native-resolution Drawing can be smudged");

        var tiledDoc = Document(); var tiled = Drawing(tiledDoc, (x, y) => x > 112 ? Color.red : Color.blue);
        var edge = new Vector2(.96f, .5f); Begin(tiledDoc, tiled, edge, 16, tiled: true);
        Segment(tiledDoc, tiled, edge, new Vector2(1.12f, .5f), 1); End(tiled);
        T.True(Pixels(tiled).GetPixel(7, 32).r > .2f, "Tiled stroke carries color across the canvas edge");
        var wideDoc = Document(128, 32); var wide = Drawing(wideDoc, (x, y) => x < 48 ? Color.red : Color.blue, 128, 32);
        Begin(wideDoc, wide, Start, 96, tiled: true); Segment(wideDoc, wide, Start, Finish, 1, .3f); End(wide);
        T.True(Pixels(wide).GetPixel(60, 0).r > .01f && Pixels(wide).GetPixel(60, 31).r > .01f,
            "A large Tiled tip covers the short canvas axis without missing its seam");
        var smallDoc = Document(32, 32); var largeTip = Drawing(smallDoc, (x, y) => Color.red, 32, 32);
        Begin(smallDoc, largeTip, new Vector2(.25f, .5f), 64);
        T.Near(64, (float)Get(largeTip, "smudgeDiameter"), 0, "Tip diameter matches the control even when larger than the canvas");
        Segment(smallDoc, largeTip, new Vector2(.25f, .5f), new Vector2(.9f, .5f), 1, 1, 1); End(largeTip);
        T.True(Pixels(largeTip).GetPixel(1, 31).a < .1f, "Large round tip includes pixels beyond the small-canvas-sized circle");

        foreach (string mode in new[] { "RenderLayerAndBelow", "RenderCanvasAtSize" })
        {
            var sampleDoc = Document(); var donor = Drawing(sampleDoc, Split); var empty = Drawing(sampleDoc, (x, y) => Color.clear);
            sampleDoc.layers.Remove(empty.Owner); sampleDoc.layers.Insert(0, empty.Owner);
            sampleDoc.layers.Insert(0, new ColorFillLayerBehaviour { color = Color.green });
            var donorBefore = Pixels(donor).GetPixels();
            var sample = S.Temporary((RenderTexture)(mode == "RenderLayerAndBelow"
                ? Call(sampleDoc, mode, empty.Owner, 128, 64) : Call(sampleDoc, mode, 128, 64)));
            Begin(sampleDoc, empty, Start, 20, sample); Segment(sampleDoc, empty, Start, Finish, 1); End(empty);
            var output = Pixels(empty).GetPixel(68, 32);
            T.True(mode == "RenderLayerAndBelow" ? output.r > 1 : output.g > .9f && output.r < .01f,
                "Below ignores upper layers; All includes them, writing only the empty Drawing: " + mode);
            T.Near(0, Difference(donorBefore, Pixels(donor).GetPixels()), 0, "Sampling never edits donor layers");
            S.Release(sample);
        }
        var composite = S.Own(doc.ComposeCanvas());
        T.True(composite != null && composite.width == 128, "Smudged layers compose normally");
        var thumbnail = layer.GetPreviewTexture(32);
        T.True(thumbnail == Pixels(layer), "Drawing thumbnail sees the edited pixels");
        var groupDoc = Document(); var grouped = Drawing(groupDoc, Split);
        Layer group = new GroupLayerBehaviour(); group.children.Add(grouped);
        groupDoc.layers.Clear(); groupDoc.layers.Add(group);
        var groupTransform = group.transform; groupTransform.rotation = 12; groupTransform.scale = new Vector2(.85f, .85f); group.transform = groupTransform;
        Call(groupDoc, "NormalizeModel");
        Color[] Compose(WhimTexDocument model) { var image = S.Own(model.ComposeCanvas()); try { return image.GetPixels(); } finally { S.Destroy(image); } }
        var groupBefore = Compose(groupDoc);
        Begin(groupDoc, grouped, Start); Segment(groupDoc, grouped, Start, Finish); End(grouped);
        var groupAfter = Compose(groupDoc);
        T.True(Difference(groupBefore, groupAfter) > 1, "Smudge follows rotated/scaled parent transforms and group composition");
        var target = new BlurLayerBehaviour { radius = 0, colorRange = LayerColorRange.HDR, inputMode = EffectInputMode.Specific, TargetLayerId = grouped.Id };
        group.children.Insert(0, target); Call(groupDoc, "NormalizeModel");
        var targetResult = S.Temporary((RenderTexture)Call(groupDoc, "RenderLayerPreview", target.Owner, 128));
        var targetPixels = S.Own(new Texture2D(targetResult.width, targetResult.height, TextureFormat.RGBAFloat, false, true));
        RenderTexture active = RenderTexture.active;
        try { RenderTexture.active = targetResult; targetPixels.ReadPixels(new Rect(0, 0, targetResult.width, targetResult.height), 0, 0); }
        finally { RenderTexture.active = active; }
        T.True(Difference(groupBefore, targetPixels.GetPixels()) > 1, "Target input sees the smudged Drawing");
        T.True(Difference(groupAfter, targetPixels.GetPixels()) / groupAfter.Length < .001, "Target input matches the smudged group render");
        S.Release(targetResult); group.children.Remove(target.Owner);
        grouped.clippingMask = true;
        Layer clipBase = new ShapeLayerBehaviour { kind = ShapeLayerBehaviour.ShapeKind.Ellipse };
        group.children.Add(clipBase); Call(groupDoc, "NormalizeModel");
        var clipped = Compose(groupDoc);
        T.True(clipped[0].a < .01f && clipped[32 * 128 + 64].a > .9f, "Clipping still masks the smudged Drawing");
        var copy = S.Own((WhimTexDocument)Call(typeof(WhimTexDocumentFile), "CreateEditableCopy", alphaDoc, true));
        var restored = (DrawingLayerBehaviour)copy.layers[0].Behaviour;
        T.Near(carried.r, Pixels(restored).GetPixel(72, 32).r, .005, "Smudged HDR pixels survive document roundtrip");
        var exportImage = S.Own(alphaDoc.ComposeCanvas());
        var encode = typeof(WhimTexWindow).GetMethod("EncodeExportTexture", Flags);
        object Format(string name) => Enum.Parse(encode.GetParameters()[1].ParameterType, name);
        var png = (byte[])encode.Invoke(null, new[] { (object)exportImage, Format("Png") });
        var decoded = S.Own(new Texture2D(1, 1, TextureFormat.RGBA32, false));
        T.True(decoded.LoadImage(png), "Actual smudged composition exports as readable PNG");
        T.Near(carried.a, decoded.GetPixel(72, 32).a, .01, "PNG export preserves carried alpha");
        var exr = (byte[])encode.Invoke(null, new[] { (object)exportImage, Format("Exr") });
        T.True(exr.Length > 100 && BitConverter.ToUInt32(exr, 0) == 20000630, "Actual smudged HDR composition exports as EXR");
    });

    static WhimTexWindow Window(out WhimTexDocument doc)
    {
        var journal = Journal;
        var window = S.Own(ScriptableObject.CreateInstance<WhimTexWindow>());
        journal.windows.Add(window);
        doc = S.Own((WhimTexDocument)Get(window, "activeDocument")); doc.width = 128; doc.height = 64;
        journal.documents.Add(doc);
        return window;
    }

    public static string TransformedSelection() => FixtureContext.Run("Translated Smudge respects document selection at every Mixing path", () =>
    {
        const int width = 128, height = 64, left = 64, middle = 71, right = 78;
        var start = new Vector2(22.5f / width, .5f);
        var finish = new Vector2(82.5f / width, .5f);
        Texture2D Mask(byte feather)
        {
            var texture = S.Own(new Texture2D(width, height, TextureFormat.R8, false, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            var values = new byte[width * height];
            for (int i = 0; i < values.Length; i++)
            {
                int x = i % width;
                if (x >= left && x < right) values[i] = x < middle ? feather : byte.MaxValue;
            }
            texture.LoadRawTextureData(values);
            texture.Apply();
            return texture;
        }
        ushort[] Canvas(WhimTexDocument doc)
        {
            var texture = S.Own(doc.ComposeCanvas());
            try { return texture.GetRawTextureData<ushort>().ToArray(); }
            finally { S.Destroy(texture); }
        }
        var soft = Mask(80);
        var hard = Mask(255);
        foreach (bool sampled in new[] { false, true })
        foreach (float mixing in new[] { 0f, .25f, .5f, .75f, 1f })
        {
            var doc = Document(width, height);
            var layer = Drawing(doc, (x, y) => (x / 3 & 1) == 0
                ? new Color(2, -.5f, .25f, .5f) : new Color(4, -.25f, 1, .5f));
            layer.blendRange = LayerBlendRange.HDR;
            layer.filterMode = LayerFilterMode.Point;
            var transform = layer.Owner.transform;
            transform.position = new Vector2(24, 0);
            layer.Owner.transform = transform;
            Call(doc, "NormalizeModel");
            Call(doc, "ResetUndoTrackingAfterLoad");
            var before = Canvas(doc);
            var storedBefore = Pixels(layer).GetRawTextureData();
            RenderTexture sample = null;
            if (sampled)
            {
                sample = S.Temporary(RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
                var source = S.Own(doc.ComposeCanvas());
                Graphics.Blit(source, sample);
                S.Destroy(source);
            }
            void Stroke(Texture mask)
            {
                Begin(doc, layer, start, 16f, sample, mixing: mixing);
                Segment(doc, layer, start, finish, 1f, 1f, 1f, mask);
            }
            string label = "Mixing " + mixing + (sampled ? " sampled" : " current");
            Stroke(hard);
            var hardResult = Canvas(doc);
            Call(layer, "CancelStroke");
            T.True(before.AsSpan().SequenceEqual(Canvas(doc)), label + " control stroke cancels exactly");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Stroke(soft);
            var live = Canvas(doc);
            int feathered = 0, opaque = 0, outside = 0, differsFromHard = 0;
            bool signedHdr = false;
            for (int i = 0; i < width * height; i++)
            {
                var value = live.AsSpan(4 * i, 4);
                int x = i % width;
                if (x >= left && x < middle && !value.SequenceEqual(hardResult.AsSpan(4 * i, 4))) differsFromHard++;
                if (value.SequenceEqual(before.AsSpan(4 * i, 4))) continue;
                if (x < left || x >= right) outside++;
                else if (x < middle) feathered++;
                else opaque++;
                signedHdr |= Mathf.HalfToFloat(value[0]) > 1f && Mathf.HalfToFloat(value[1]) < 0f;
            }
            T.Equal(0, outside, label + " every unselected canvas pixel stays bit-exact");
            T.True(feathered > 0 && opaque > 0 && differsFromHard > 0, label + " uses soft and full coverage in the selected strip");
            T.True(signedHdr, label + " changed pixels retain signed HDR");
            End(layer);
            Call(doc, "MarkChanged");
            Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(group); Undo.IncrementCurrentGroup();
            var storedAfter = Pixels(layer).GetRawTextureData();
            T.True(live.AsSpan().SequenceEqual(Canvas(doc)), label + " commit keeps live Half pixels");
            Undo.PerformUndo();
            T.True(before.AsSpan().SequenceEqual(Canvas(doc)) && storedBefore.AsSpan().SequenceEqual(Pixels(layer).GetRawTextureData()), label + " Undo restores canvas and stored Half bytes");
            Undo.PerformRedo();
            T.True(live.AsSpan().SequenceEqual(Canvas(doc)) && storedAfter.AsSpan().SequenceEqual(Pixels(layer).GetRawTextureData()), label + " Redo restores canvas and stored Half bytes");
            if (sample != null) S.Release(sample);
        }
    });

    public static string TiledRetouch() => FixtureContext.Run("Sparse Smudge preview, reentry, and persistence", () =>
    {
        foreach (var mode in new[] { TransformTilingMode.Unbounded, TransformTilingMode.Repeat,
            TransformTilingMode.Mirror, TransformTilingMode.Clamp })
        {
            var window = Window(out var doc);
            var layer = Drawing(doc, Split);
            layer.blendRange = LayerBlendRange.HDR;
            layer.filterMode = LayerFilterMode.Point;
            var transform = layer.Owner.transform;
            transform.tiling = mode;
            layer.Owner.transform = transform;
            Call(doc, "NormalizeModel");
            Call(layer, "EnsureTiledSource", doc.width, doc.height);
            Call(window, "SelectOnlyLayer", layer.Id);
            var tool = typeof(WhimTexWindow).GetField("canvasTool", Flags);
            tool.SetValue(window, Enum.Parse(tool.FieldType, "Brush"));
            Set(window, "tiledCanvas", false);
            var settings = Get(window, "paintSettings");
            var mix = Get(settings, "mix");
            Set(settings, "brushSize", 24f);
            Set(settings, "brushHardness", .8f);
            Set(mix, "paint", 0f); Set(mix, "erase", 0f); Set(mix, "blur", 0f); Set(mix, "smudge", 1f);
            Set(Get(settings, "dynamics"), "flow", 1f);
            Set(Get(settings, "dynamics"), "pressure", false);
            Set(mix, "mixing", mode == TransformTilingMode.Mirror ? .5f : 1f);
            Set(mix, "sample", BlurBrushSampleMode.CurrentLayer);
            Set(window, "paintingRecipe", Enum.Parse(Get(window, "paintingRecipe").GetType(), "Smudge"));

            var selection = Call(window, "GetAreaSelection");
            var coverage = new byte[doc.width * doc.height];
            for (int i = 0; i < coverage.Length; i++)
                coverage[i] = i % doc.width < 64 ? byte.MaxValue : (byte)0;
            var combine = selection.GetType().GetMethod("Set", Flags).GetParameters()[1].ParameterType;
            Call(selection, "Set", coverage, Enum.Parse(combine, "Replace"));

            var before = Composite(doc);
            Call(doc, "MarkChanged");
            Set(window, "temporaryDocumentDirty", false);
            T.True(!(bool)Call(window, "HasDocumentChanges"), mode + ": document starts clean");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.RecordObject(doc, "Smudge sparse test");
            Call(layer, "PrepareStroke", doc.width, doc.height, "Smudge sparse test");
            Call(layer, "BeginStroke", Start);
            Call(layer, "ConfigureStrokeWriteProtection", 15);
            Set(window, "paintingLayer", layer);
            Set(window, "hasLastPaintingUv", false);
            Call(window, "PaintTowardsLayerPoint", Start);
            Call(window, "PaintTowardsLayerPoint", Finish);
            var live = Composite(doc);
            T.True(Difference(before, live) > 1, mode + ": Smudge changes the live canvas before release");
            bool carriedHdr = false;
            for (int i = 0; i < live.Length; i++)
            {
                if (before[i].Equals(live[i])) continue;
                int x = i % doc.width;
                if (x >= 64) throw new InvalidOperationException(mode + ": Smudge changed an unselected pixel at " + x + ", " + i / doc.width);
                carriedHdr |= x >= 48 && live[i].r > 1 && live[i].b < 0;
            }
            T.True(carriedHdr, mode + ": carried HDR and signed color survive inside selection");

            // The pointer-move handler clears this state on leaving the canvas. Reentry
            // picks up color again without depositing a dab before the pointer is released.
            Set(window, "hasLastPaintingUv", false);
            Call(window, "PaintTowardsLayerPoint", Finish);
            T.Near(0, Difference(live, Composite(doc)), 0, mode + ": reentry preserves the already deposited pixels");
            Call(window, "FinishPaintingStroke");
            Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(group); Undo.IncrementCurrentGroup();
            T.True((bool)Call(window, "HasDocumentChanges"), mode + ": finish after reentry marks the document dirty");
            var committed = Composite(doc);
            T.Near(0, Difference(live, committed), 0, mode + ": settled render is exactly the live image");

            Undo.PerformUndo();
            T.Near(0, Difference(before, Composite(doc)), 0, mode + ": native Undo restores exact pixels");
            Undo.PerformRedo();
            T.Near(0, Difference(committed, Composite(doc)), 0, mode + ": native Redo restores exact pixels");

            // Write the production TIFF payload in our Temp scope, without an AssetDatabase import.
            Call(doc, "SyncDrawingLayerTextures");
            var assembly = typeof(WhimTexDocument).Assembly;
            using var container = new WhimTexDocumentContainer();
            var serializer = assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer", true);
            var carrier = assembly.GetType("DCFApixels.WhimTex.WhimTexTiffCarrier", true);
            container.Set(WhimTexDocumentContainer.DocumentBlock, (byte[])Call(serializer, "Serialize", doc, container));
            var image = S.Own(doc.ComposeCanvas());
            string path = Path.Combine(S.Temp, "smudge-" + mode + ".tiff");
            File.WriteAllBytes(path, (byte[])Call(carrier, "Write", container, image, (bool?)false));
            S.Destroy(image);
            var reopened = S.Own(WhimTexDocumentFile.Load(path));
            T.Near(0, Difference(committed, Composite(reopened)), 0, mode + ": TIFF reopen preserves exact signed HDR and selection result");
            S.Destroy(reopened);
            S.CloseWindow(window);
        }

        // Route a four-way RMB stroke while the LMB controls are still selected.
        {
            var window = Window(out var doc);
            var layer = Drawing(doc, Split);
            Call(window, "SelectOnlyLayer", layer.Id);
            Set(window, "canvasTool", Enum.Parse(Get(window, "canvasTool").GetType(), "Brush"));
            var right = Call(window, "BrushForButton", 1);
            var mix = Get(right, "mix");
            Set(right, "brushSize", 24f); Set(right, "brushColor", Color.green);
            Set(mix, "paint", .35f); Set(mix, "erase", .2f); Set(mix, "blur", .35f); Set(mix, "smudge", .75f);
            Set(mix, "sample", BlurBrushSampleMode.CurrentLayer);
            var dynamics = Get(right, "dynamics");
            Set(dynamics, "pressure", false); Set(dynamics, "writeChannels", 15);
            var before = Composite(doc);
            var selection = Call(window, "GetAreaSelection");
            var coverage = new byte[doc.width * doc.height];
            for (int i = 0; i < coverage.Length; i++) if (i % doc.width < 64) coverage[i] = 255;
            Call(selection, "Set", coverage, Enum.Parse(selection.GetType().GetMethod("Set", Flags).GetParameters()[1].ParameterType, "Replace"));
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
            Undo.RecordObject(doc, "Mixed brush");
            Call(layer, "PrepareBufferedStroke", doc.width, doc.height, "Mixed brush");
            Call(layer, "BeginStroke", Start);
            Call(layer, "BeginBrushSample", null, true, false);
            Set(window, "paintingMouseButton", 1);
            Set(window, "paintingRecipe", Enum.Parse(Get(window, "paintingRecipe").GetType(), "Mix"));
            Set(window, "paintingLayer", layer);
            Set(window, "hasLastPaintingUv", false);
            Call(window, "PaintTowardsLayerPoint", Start);
            Call(window, "PaintTowardsLayerPoint", Finish);
            var live = Composite(doc);
            Call(window, "FinishPaintingStroke");
            Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(group); Undo.IncrementCurrentGroup();
            var after = Composite(doc);
            var center = after[32 * doc.width + 54];
            T.True(center.g > .25 && center.a > 0 && center.a < .99 && center.r > .1, "RMB deposits green, carries red and partially erases");
            T.True(Get(layer, "brushSample") == null, "Mixed stroke releases the source");
            for (int i = 0; i < live.Length; i++)
                if (i % doc.width >= 64 && !after[i].Equals(before[i])) throw new Exception("Mixed stroke escaped the selection");
            T.Near(0, Difference(live, after), 0, "Mixed live and committed pixels agree");
            Undo.PerformUndo();
            T.Near(0, Difference(before, Composite(doc)), 0, "Mixed stroke has one Undo");
            Undo.PerformRedo();
            T.Near(0, Difference(after, Composite(doc)), 0, "Mixed stroke has exact Redo");
            S.CloseWindow(window);
        }

        Color[] Composite(WhimTexDocument model)
        {
            var image = S.Own(model.ComposeCanvas());
            try { return image.GetPixels(); }
            finally { S.Destroy(image); }
        }
    });

    static void ReleaseDocument(WhimTexDocument doc, DrawingLayerBehaviour layer)
    {
        var pixels = Pixels(layer);
        try { PaintTileHistoryTests.ReleaseOwnedHistory(layer); }
        finally
        {
            try { S.Destroy(doc); }
            finally { S.Destroy(pixels); }
        }
    }

    [Serializable] public class Reply { public bool success; public string error; }
    static string Q(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    public static string Api() => FixtureContext.Run("Smudge API validation and Undo/Redo", () =>
    {
        var window = Window(out var doc); var layer = Drawing(doc, Split);
        string session = (string)typeof(WhimTexWindow).GetProperty("AgentSessionId", Flags).GetValue(window);
        string Operation(string extra = "") => "{\"op\":\"smudgeStroke\",\"layer\":" + Q(layer.Id) + ",\"points\":[[40,32],[84,32]],\"size\":20,\"strength\":0.95" + extra + "}";
        Reply Batch(string op, bool dry = false)
        {
            string inspection = WhimTexApi.LiveJson("{\"apiVersion\":1,\"op\":\"inspect\",\"sessionId\":" + Q(session) + "}");
            var inspected = JsonUtility.FromJson<Reply>(inspection);
            T.True(inspected.success, "Inspect owned session");
            var jsonType = typeof(WhimTexApi).GetMethod("PaintRepair", Flags).GetParameters()[2].ParameterType;
            object token = jsonType.GetMethod("Parse", new[] { typeof(string) }).Invoke(null, new object[] { inspection });
            foreach (string key in new[] { "document", "revision" })
                token = token.GetType().GetProperty("Item", new[] { typeof(string) }).GetValue(token, new object[] { key });
            return JsonUtility.FromJson<Reply>(WhimTexApi.AssistantExecuteJson("{\"apiVersion\":1,\"sessionId\":" + Q(session) +
                ",\"expectedRevision\":" + Q(token.ToString()) + ",\"dryRun\":" + (dry ? "true" : "false") + ",\"operations\":[" + op + "]}"));
        }
        var before = Pixels(layer).GetPixels();
        T.True(Batch(Operation(), true).success, "Smudge dry run is accepted");
        T.Near(0, Difference(before, Pixels(layer).GetPixels()), 0, "Dry run does not paint");
        T.True(!Batch(Operation(",\"flow\":2")).success, "Invalid Flow is rejected");
        T.True(!Batch(Operation(",\"mixing\":2")).success, "Invalid Mixing is rejected");
        foreach (float mix in new[] { 0f, .25f, 1f })
            T.True(Batch(Operation(",\"mixing\":" + mix.ToString(System.Globalization.CultureInfo.InvariantCulture)), true).success, "Mixing endpoints and partial value validate");
        var longPath = new string[500];
        for (int i = 0; i < longPath.Length; i++) longPath[i] = i % 2 == 0 ? "[-128,0]" : "[256,128]";
        var oversized = Batch("{\"op\":\"smudgeStroke\",\"layer\":" + Q(layer.Id) + ",\"points\":[" + string.Join(",", longPath) + "],\"size\":512}", true);
        T.True(!oversized.success && oversized.error.Contains("budget"), "Oversized tip work is rejected during dry run");
        var originalTransform = layer.Owner.transform;
        try
        {
            var tiny = originalTransform; tiny.scale = new Double2(.001, .001); layer.Owner.transform = tiny;
            var nativeBudget = Batch(Operation(), true);
            T.True(!nativeBudget.success && nativeBudget.error.Contains("budget"), "Dry run rejects excessive native footprint before allocation");
        }
        finally { layer.Owner.transform = originalTransform; }
        T.Near(0, Difference(before, Pixels(layer).GetPixels()), 0, "Invalid operation preserves pixels");
        var result = Batch(Operation()); T.True(result.success, "Smudge API succeeds: " + result.error);
        DrawingLayerBehaviour Current() => (DrawingLayerBehaviour)((Layer)Call(doc, "FindLayer", layer.Id)).Behaviour;
        var after = Pixels(Current()).GetPixels();
        T.True(Difference(before, after) > 10, "Smudge API actually moves pixels");
        Undo.PerformUndo();
        T.True(Difference(before, Pixels(Current()).GetPixels()) < .01, "One Undo restores the stroke");
        Undo.PerformRedo();
        T.True(Difference(after, Pixels(Current()).GetPixels()) < .01, "Redo restores the stroke");
    });

    public static string StartUi(string id)
    {
        var job = AsyncFixture.Create(id);
        job.Worker = ExecuteUi(job, id);
        return job.Read();
    }

    public static string StartPreview(string id)
    {
        var job = AsyncFixture.Create(id);
        job.Worker = MeasurePreview(job, id);
        return job.Read();
    }

    // Replay identical inputs through the window's actual canvas path, including
    // native tile imports and dense Smudge history. Compare the displayed RGBA.
    static Color[] CanvasStroke(Texture2D source, object settings, string action, bool pressure,
        RenderTexture target, Material display, bool standardRamp = false)
    {
        var canvas = Window(out var doc);
        int w = doc.width = source.width, h = doc.height = source.height;
        var copy = S.Own(UnityEngine.Object.Instantiate(source));
        var layer = new DrawingLayerBehaviour();
        Set(layer, "pixels", copy);
        Journal.drawings.Add(layer);
        doc.layers.Add(layer);
        Call(doc, "NormalizeModel");
        Call(doc, "GetPaintTransform", layer.Owner);
        Set(canvas, "canvasTool", Enum.Parse(Get(canvas, "canvasTool").GetType(), "Brush"));
        Set(canvas, "paintSettings", JsonUtility.FromJson(JsonUtility.ToJson(settings), settings.GetType()));
        Set(canvas, "editingRightBrush", false);
        Set(canvas, "paintingMouseButton", 0);
        Set(canvas, "paintingErase", action == "Erase");
        Set(canvas, "paintingRecipe", Enum.Parse(Get(canvas, "paintingRecipe").GetType(), action));
        Set(canvas, "paintingLayer", layer);
        Set(canvas, "hasLastPaintingUv", false);
        var active = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        try
        {
            GL.sRGBWrite = false;
            Vector2 Point(float t) => (Vector2)Call(typeof(DrawingLayerBehaviour), "BrushPreviewPoint", t, w, h, 1f);
            Call(layer, action == "Smudge" ? "PrepareStroke" : "PrepareBufferedStroke", w, h, "Preview reference");
            Call(layer, "BeginStroke", Point(0));
            const int segments = 16;
            Call(layer, "SetKnownBrushDirection", Vector2.Scale(Point(1f / segments) - Point(0), new Vector2(w, h)));
            if (action == "Mix")
            {
                Call(layer, "BeginBrushSample", null, (float)Get(Get(settings, "mix"), "blur") > 0, false);
                Call(layer, "BeginMixedRetouch", Call(canvas, "GetPaintingParameters"));
            }
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float input = pressure ? (float)Call(typeof(DrawingLayerBehaviour), "BrushPreviewPressure", t) : 1f;
                Set(canvas, "paintingPressure", standardRamp ? input : Call(typeof(WhimTexWindow), "GetPointerPressure", "pen", input));
                Call(canvas, "PaintTowardsLayerPoint", Point(t));
            }
            var straight = S.Temporary(RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
            var expected = S.Temporary(RenderTexture.GetTemporary(target.descriptor));
            Call(layer, "BlitStraightSurface", straight, 1f);
            GL.sRGBWrite = expected.sRGB;
            Graphics.Blit(straight, expected, display);
            return ReadSurface(expected).GetPixels();
        }
        finally
        {
            Call(canvas, "CancelPaintingStroke");
            S.CloseWindow(canvas);
            RenderTexture.active = active;
            GL.sRGBWrite = srgb;
        }
    }

    static async Task MeasurePreview(AsyncFixture job, string id)
    {
        string stats = "";
        await FixtureContext.RunAsync(job, async cancellation =>
        {
            var window = Window(out var doc);
            var layer = Drawing(doc, Split);
            Call(Get(window, "toolPreferences"), "Reset");
            window.ShowUtility();
            window.position = new Rect(100, 100, 1100, 700);
            await Task.Delay(250, cancellation);
            Call(window, "SelectOnlyLayer", layer.Id);
            PublicInput.Click(window.rootVisualElement.Q<Button>("brushTool"));
            Call(window, "UpdateToolkitCanvasPresentation");
            await Task.Delay(100, cancellation);
            var settings = Get(window, "paintSettings");
            var mode = Get(settings, "mix").GetType().GetMethod("Create", Flags);
            var recipe = mode.GetParameters()[0].ParameterType;
            Call(window, "SetBrushRecipe", Enum.Parse(recipe, "Mix"));
            await Task.Delay(200, cancellation);
            var view = (Image)Get(window, "brushStrokePreview");
            T.True(view.panel != null && view.contentRect.width > 0 && (bool)Get(window, "brushStrokePreviewActive"), "Attached panel preview");
            var dirty = window.GetType().GetField("brushStrokePreviewDirty", Flags);
            var draw = (Action)window.GetType().GetMethod("UpdateBrushStrokePreview", Flags).CreateDelegate(typeof(Action), window);
            var pixel = S.Own(new Texture2D(1, 1, TextureFormat.RGBA32, false, true));
            var clock = new System.Diagnostics.Stopwatch();
            void Fence()
            {
                var active = RenderTexture.active;
                try
                {
                    RenderTexture.active = (RenderTexture)view.image;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                }
                finally { RenderTexture.active = active; }
            }
            const int n = 9;
            var cpu = new double[n]; var total = new double[n];
            using var events = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 65536,
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            using var bytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            T.True(events.Valid && bytes.Valid, "Editor allocation counters");
            string Allocations(int count)
            {
                events.Reset(); events.Start();
                long start = bytes.CurrentValue;
                for (int i = 0; i < count; i++) draw();
                long delta = bytes.CurrentValue - start;
                events.Stop();
                T.True(events.Count < events.Capacity && delta >= 0, "Complete allocation sample");
                return $"{events.Count} alloc, ~{delta}B";
            }
            var before = Pixels(layer).GetPixels();
            foreach (int size in new[] { 24, 96 })
            foreach (string action in new[] { "Paint", "Blur", "Smudge", "Mix" })
            {
                Set(settings, "brushSize", (float)size);
                Set(settings, "mix", mode.Invoke(null, new[] { Enum.Parse(recipe, action) }));
                var state = JsonUtility.ToJson(settings);
                for (int i = -2; i < n; ++i)
                {
                    cancellation.ThrowIfCancellationRequested();
                    dirty.SetValue(window, true);
                    var active = RenderTexture.active;
                    bool srgb = GL.sRGBWrite;
                    clock.Restart();
                    draw();
                    long issued = clock.ElapsedTicks;
                    Fence();
                    clock.Stop();
                    T.True(active == RenderTexture.active && GL.sRGBWrite == srgb, "Restores render state");
                    T.True(view.image is RenderTexture texture && texture.IsCreated() && !(bool)dirty.GetValue(window), "Rendered " + action);
                    if (i < 0) continue;
                    cpu[i] = issued * 1000d / System.Diagnostics.Stopwatch.Frequency;
                    total[i] = clock.Elapsed.TotalMilliseconds;
                }
                Array.Sort(cpu); Array.Sort(total);
                dirty.SetValue(window, true);
                stats += $" | {action}{size} {view.image.width}x{view.image.height} {cpu[n/2]:F3}/{total[n/2]:F3}ms {Allocations(1)}";
                Fence();
                T.Equal(state, JsonUtility.ToJson(settings), "Render leaves brush unchanged");
                await Task.Delay(15, cancellation);
            }
            draw();
            clock.Restart();
            for (int i = 0; i < 1000; i++) draw();
            clock.Stop();
            stats += $" | 1000 clean {clock.Elapsed.TotalMilliseconds:F3}ms {Allocations(1000)}";
            var simulate = view.parent.Q<Toggle>("brushPreviewPressure");
            T.True(simulate != null && simulate.value && simulate.enabledInHierarchy, "Pressure preview defaults on");
            Set(settings, "brushSize", 24f);
            Set(window, "brushStrokePreviewScale", 1f);
            foreach (string scenario in new[] { "Paint", "Erase", "Blur", "Smudge", "Mix", "MostlyBlur", "MostlySmudge", "Reservoir" })
            {
                var action = scenario switch { "MostlyBlur" or "MostlySmudge" => "Mix", "Reservoir" => "Paint", _ => scenario };
                var mix = mode.Invoke(null, new[] { Enum.Parse(recipe, action) });
                if (scenario == "MostlyBlur" || scenario == "MostlySmudge")
                {
                    Set(mix, "paint", .04f);
                    Set(mix, "smudge", scenario == "MostlySmudge" ? .9f : 0f);
                    Set(mix, "blur", scenario == "MostlyBlur" ? .9f : 0f);
                }
                if (scenario == "Reservoir") { Set(mix, "reservoir", true); Set(mix, "depletion", .5f); }
                Set(mix, "sample", BlurBrushSampleMode.CurrentLayer);
                Set(settings, "mix", mix);
                Color[] mouse = null;
                foreach (bool pressure in new[] { false, true })
                {
                    simulate.value = pressure;
                    T.True((bool)dirty.GetValue(window), "Pressure toggle invalidates the cached stroke");
                    draw();
                    var preview = (DrawingLayerBehaviour)Get(window, "brushStrokePreviewLayer");
                    var target = (RenderTexture)view.image;
                    var actual = ReadSurface(target).GetPixels();
                    if (mouse == null) mouse = actual;
                    else T.True(Difference(mouse, actual) > 0, scenario + " pressure changes preview");
                    if (action == "Blur" && !pressure)
                    {
                        var source = Pixels(preview);
                        var pixels = source.GetPixels32();
                        int middle = source.height / 2 * source.width;
                        var line = new Color32(208, 218, 226, 255);
                        T.True(pixels[middle + 4].Equals(line) && pixels[middle + 4 * source.width].Equals(line) &&
                            !pixels[middle + 4 * source.width + 4].Equals(line), "Settings retain the full horizontal and vertical grid");
                    }
                    var expected = CanvasStroke(Pixels(preview), settings, action, pressure, target,
                        (Material)Get(window, "brushStrokePreviewMaterial"));
                    T.Near(0, Difference(expected, actual), 0, scenario + " canvas vs preview, pressure " + pressure);
                    T.True(Get(preview, "brushSample") == null && Get(preview, "retouchReference") == null &&
                        Get(preview, "smudgeTransport") == null, "Releases scratch buffers");
                }
            }
            Set(Get(settings, "dynamics"), "pressure", false);
            Set(settings, "brushSize", 4096f);
            dirty.SetValue(window, true);
            draw();
            T.True(!simulate.enabledInHierarchy && view.image.width <= 768 && view.image.height <= 256,
                "Disabled pressure and bounded large tip");
            Call(window, "SetBrushStrokePreviewActive", false);
            T.True(Get(window, "brushStrokePreviewLayer") == null, "Hidden panel frees its Drawing layer");
            T.Near(0, Difference(before, Pixels(layer).GetPixels()), 0, "Preview does not paint into the selected layer");
            S.CloseWindow(window);
        });
        var report = JsonUtility.FromJson<WhimTex.Tests.TestResult>(job.Read());
        report.message += " | median CPU/fenced, main-thread allocations and approximate frame bytes" + stats;
        SessionState.SetString("WhimTex.Tests.UnityC." + id, report.ToJson());
    }

    public static string StartLibraryPreview(string id)
    {
        var job = AsyncFixture.Create(id);
        job.Worker = MeasureLibraryPreview(job, id);
        return job.Read();
    }

    static async Task MeasureLibraryPreview(AsyncFixture job, string id)
    {
        string stats = "";
        await FixtureContext.RunAsync(job, async cancellation =>
        {
            var window = Window(out var doc);
            var drawing = Drawing(doc, Split);
            Call(Get(window, "toolPreferences"), "Reset");
            window.ShowUtility();
            window.position = new Rect(100, 100, 1100, 700);
            await Task.Delay(250, cancellation);
            Call(window, "SelectOnlyLayer", drawing.Id);
            var root = window.rootVisualElement;
            PublicInput.Click(root.Q<Button>("brushTool"));
            Call(window, "UpdateToolkitCanvasPresentation");
            var library = root.Q("brushLibrary");
            var list = library.Q<ListView>("brushLibraryList");
            var filter = library.Q<DropdownField>("brushLibraryFilter");
            var scroll = list.Q<ScrollView>();
            var schedule = (IVisualElementScheduledItem)Get(library, "previews");
            var tick = (Action)library.GetType().GetMethod("RenderNext", Flags).CreateDelegate(typeof(Action), library);
            var clock = new System.Diagnostics.Stopwatch();
            // Row binding and viewport layout both resume this item. Keep it beyond
            // the fixture lifetime so only the measured Tick drives rendering.
            schedule.Pause();
            schedule.StartingIn(60000);
            filter.SetValueWithoutNotify("Favorites");
            list.style.flexGrow = 0;
            list.style.height = 144;
            var tab = root.Q<Button>("brushLibraryTab");
            PublicInput.Click(tab);
            await WaitForLibrary(library, cancellation);
            filter.value = "Built-in";
            schedule.Pause();
            await Task.Delay(100, cancellation);
            T.Equal(11, list.itemsSource.Count, "Fixed catalogue for cold and warm passes");
            T.True(scroll.verticalScroller.highValue > 300, "Virtualized brush viewport");
            var images = new RenderTexture[list.itemsSource.Count];
            int calls = 0, reused = 0;
            double maximum = 0, sum = 0;
            void Tick()
            {
                // Drive the same scheduled callback at a controlled cadence, without GPU readback.
                schedule.Pause();
                var active = RenderTexture.active;
                bool srgb = GL.sRGBWrite;
                clock.Restart();
                tick();
                clock.Stop();
                T.True(active == RenderTexture.active && srgb == GL.sRGBWrite, "Tick restores graphics state");
                double ms = clock.Elapsed.TotalMilliseconds;
                maximum = Math.Max(maximum, ms);
                sum += ms;
                calls++;
            }
            RenderTexture ImageAt(int i) => list.GetRootElementForIndex(i)?.Q<Button>("chooseBrush")?.Q<Image>()?.image as RenderTexture;
            void Report(string phase)
            {
                stats += $" | {phase} {calls} ticks, {sum:F2}ms total, {maximum:F2}ms peak, {reused} hits";
                calls = reused = 0;
                maximum = sum = 0;
            }
            async Task Visit(int start)
            {
                scroll.scrollOffset = new Vector2(0, Mathf.Min(start * 48, scroll.verticalScroller.highValue));
                schedule.Pause();
                await Task.Delay(140, cancellation);
                for (int t = 0; t < 40; t++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    Tick();
                    bool done = true;
                    for (int i = start; i < Math.Min(start + 3, images.Length); i++)
                        done &= ImageAt(i) != null;
                    if (done) break;
                }
                for (int i = start; i < Math.Min(start + 3, images.Length); i++)
                {
                    var tex = ImageAt(i);
                    T.True(tex != null && tex.IsCreated() && tex.width == 192 && tex.height == 64, $"Visible thumbnail {i}, scroll {scroll.scrollOffset.y} / {scroll.verticalScroller.highValue}");
                    if (ReferenceEquals(images[i], tex)) reused++;
                    images[i] = tex;
                }
            }
            var cache = (System.Collections.ICollection)Get(library, "thumbnails");
            T.True(cache.Count == 0 && Get(library, "stroke") == null, "Cold list has no automatic render before the first timed tick");
            scroll.scrollOffset = new Vector2(0, scroll.verticalScroller.highValue);
            Tick();
            T.True(cache.Count == 0 && Get(library, "stroke") == null, "Fast scroll defers uncached strokes");
            calls = 0; maximum = sum = 0;
            for (int i = 0; i < images.Length; i += 3) await Visit(i);
            Report("cold");
            T.Equal(images.Length, cache.Count, "Cache holds one completed image per preset");
            // Compare real catalog images to independent canvas strokes, including retouch feedback.
            foreach (int i in new[] { 0, 6, 7, 8, 9 })
            {
                var preset = ((Delegate)Get(list.itemsSource[i], "create")).DynamicInvoke();
                var settings = Activator.CreateInstance(Get(window, "paintSettings").GetType(), true);
                Set(settings, "brushSize", Mathf.Min(32f, (float)Get(preset, "size")));
                Set(settings, "brushHardness", Get(preset, "hardness"));
                Set(settings, "brushSpacing", Get(preset, "spacing"));
                Set(settings, "brushColor", Color.white);
                Set(settings, "dynamics", Get(preset, "dynamics"));
                Set(settings, "mix", Get(preset, "mix"));
                string action = (string)Get(list.itemsSource[i], "recipeName");
                var backdrop = Call(typeof(DrawingLayerBehaviour), "PreviewBackground", Get(preset, "mix"));
                var background = ((DrawingLayerBehaviour[])Get(library, "previewLayers"))[Convert.ToInt32(backdrop)];
                if (action == "Blur")
                {
                    var pixels = Pixels(background).GetPixels32();
                    var bands = new[] { new Color32(39, 125, 157, 255), new Color32(48, 57, 76, 255), new Color32(227, 143, 64, 255) };
                    int mismatches = 0;
                    for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 192; x++)
                    {
                        var color = bands[x / 32 % 3];
                        if (y == 24 || y == 39) color = Color32.Lerp(color, new Color32(208, 218, 226, 255), .22f);
                        if (!pixels[y * 192 + x].Equals(color)) mismatches++;
                    }
                    T.Equal(0, mismatches, "Thumbnail has six bands, two subdued horizontal guides and no vertical lines");
                }
                var expected = CanvasStroke(Pixels(background), settings, action, true, images[i],
                    (Material)Get(library, "previewDisplay"), true);
                T.Near(0, Difference(expected, ReadSurface(images[i]).GetPixels()), 0, "Library matches canvas " + action);
            }
            for (int i = 0; i < 12; ++i)
            {
                scroll.scrollOffset = new Vector2(0, i % 2 == 0 ? 0 : scroll.verticalScroller.highValue);
                Tick();
                await Task.Delay(17, cancellation);
            }
            Report("fast scroll");
            for (int i = 0; i < images.Length; i += 3) await Visit(i);
            T.Equal(11, reused, "Second pass reuses every thumbnail");
            Report("second pass");
            PublicInput.Click(tab);
            T.Equal(11, cache.Count, "Closing keeps the completed images");
            T.True(Get(library, "previewDisplay") == null && Get(library, "stroke") == null, "Closing frees render workspace");
            T.Equal(0, list.itemsSource.Count, "Unbind closed rows");
            PublicInput.Click(tab);
            schedule.Pause();
            await WaitForLibrary(library, cancellation);
            Tick(); // Restore the saved scroll position before starting the next pass.
            for (int i = 0; i < images.Length; i += 3) await Visit(i);
            T.Equal(11, reused, "Reopening reuses every thumbnail");
            Report("reopened");
            PublicInput.Click(tab);
            // Fill the remaining slots with tiny stand-ins and refresh the oldest entry.
            var items = (Array)library.GetType().GetField("BuiltIn", Flags).GetValue(null);
            int capacity = (int)library.GetType().GetField("PreviewCapacity", Flags).GetRawConstantValue();
            T.Equal(128, capacity, "LRU budget");
            for (int i = images.Length; i <= capacity; i++)
            {
                if (i == capacity)
                    T.True(ReferenceEquals(Call(library, "FindPreview", items.GetValue(0), null), images[0]), "Touch oldest");
                var entry = Activator.CreateInstance(items.GetType().GetElementType(), Flags, null,
                    new object[] { Path.Combine(S.Temp, i + ".sebrush"), "User/" + i, false, 0L, 0L, 0L }, null);
                var tex = S.Own(new RenderTexture(4, 4, 0));
                tex.Create();
                Call(library, "CachePreview", entry, tex, null);
            }
            T.True(cache.Count == capacity && images[0] != null && images[1] == null, "Only least recently used image evicted");
            Call(library, "ShutdownLibrary");
            T.True(cache.Count == 0 && images[0] == null, "Shutdown releases cached textures");

            // Stop midway through a real Smudge, independent of machine speed.
            var search = library.Q<UnityEditor.UIElements.ToolbarSearchField>("brushLibrarySearch");
            search.SetValueWithoutNotify("Smudge");
            PublicInput.Click(tab);
            schedule.Pause();
            await WaitForLibrary(library, cancellation);
            var row = ((System.Collections.IList)Get(library, "bound"))[0];
            var work = (System.Collections.Generic.IEnumerator<object>)Call(row, "Render", (object)null);
            Set(library, "renderingRow", row);
            Set(library, "stroke", work);
            var previous = RenderTexture.active;
            bool previousWrite = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                for (int i = 0; i < 6; i++) T.True(work.MoveNext(), "Partial Smudge");
            }
            finally { RenderTexture.active = previous; GL.sRGBWrite = previousWrite; }
            var grid = ((DrawingLayerBehaviour[])Get(library, "previewLayers"))[2];
            T.True(grid != null && Get(grid, "smudgeCarry") != null && ImageAt(0) == null, "No partial image published");
            search.value = "Hard Round";
            T.True(Get(library, "stroke") == null && Get(grid, "smudgeCarry") == null && cache.Count == 0,
                "Recycling cancels the partial stroke and releases transport");
            S.CloseWindow(window);
        });
        var report = JsonUtility.FromJson<WhimTex.Tests.TestResult>(job.Read());
        report.message += stats;
        SessionState.SetString("WhimTex.Tests.UnityC." + id, report.ToJson());
    }

    static void WithBrushLibrary(string temp, Action work)
    {
        string root = Path.Combine(temp, "Brushes");
        // Never yield with the test folder installed. Restore the preference even if a check fails.
        const string key = "DCFApixels.WhimTex.PresetsFolder";
        bool hadKey = EditorPrefs.HasKey(key);
        string previous = EditorPrefs.GetString(key);
        try
        {
            EditorPrefs.SetString(key, temp);
            var type = typeof(WhimTexWindow).Assembly.GetType("DCFApixels.WhimTex.BrushPresetLibrary", true);
            T.Equal(root, (string)type.GetProperty("Folder", Flags).GetValue(null), "Fixture owns the active brush library");
            work();
        }
        finally
        {
            if (hadKey) EditorPrefs.SetString(key, previous);
            else EditorPrefs.DeleteKey(key);
        }
    }

    public static string StartLargeTips(string id)
    {
        var job = AsyncFixture.Create(id);
        job.Worker = MeasureLargeTips(job, id);
        return job.Read();
    }

    static async Task MeasureLargeTips(AsyncFixture job, string id)
    {
        string stats = "";
        await FixtureContext.RunAsync(job, async cancellation =>
        {
            var window = Window(out var doc);
            var drawing = Drawing(doc, Split);
            Call(Get(window, "toolPreferences"), "Reset");
            window.ShowUtility();
            window.position = new Rect(100, 100, 1100, 700);
            await Task.Delay(250, cancellation);
            Call(window, "SelectOnlyLayer", drawing.Id);
            var root = window.rootVisualElement;
            PublicInput.Click(root.Q<Button>("brushTool"));
            Call(window, "UpdateToolkitCanvasPresentation");
            var library = root.Q("brushLibrary");
            var schedule = (IVisualElementScheduledItem)Get(library, "previews");
            schedule.Pause();
            schedule.StartingIn(60000);
            var tab = root.Q<Button>("brushLibraryTab");
            PublicInput.Click(tab);
            await WaitForLibrary(library, cancellation);
            schedule.Pause();
            var cache = (System.Collections.ICollection)Get(library, "thumbnails");
            var entryType = library.GetType().GetField("BuiltIn", Flags).FieldType.GetElementType();
            var row = Activator.CreateInstance(library.GetType().GetNestedType("Row", Flags), Flags, null, new object[] { library }, null);
            var storage = typeof(WhimTexWindow).Assembly.GetType("DCFApixels.WhimTex.BrushPresetLibrary", true);
            var preset = Call(storage, "Capture", Call(window, "BrushForButton", 0));
            Set(preset, "size", 48f);
            Set(preset, "filter", FilterMode.Bilinear);
            var fence = S.Own(new Texture2D(1, 1, TextureFormat.RGBA32, false));
            string Make(int size, bool half, int height = 0, int extra = 0)
            {
                bool pattern = height != 0;
                if (!pattern) height = size;
                Set(preset, "width", size);
                Set(preset, "height", height);
                Set(preset, "srgb", !half);
                var json = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(preset));
                string path = Path.Combine(S.Temp, $"tip-{size}-{half}.sebrush");
                using var file = File.Create(path);
                using var zip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionLevel.Fastest);
                using var writer = new BinaryWriter(zip);
                writer.Write(0x42525348); writer.Write(2); writer.Write(json.Length); writer.Write(json);
                int bpp = half ? 8 : 4;
                writer.Write(size * height * bpp);
                var stripe = new byte[size * bpp * 32];
                for (int i = 0; i < size * 32; i++)
                    for (int c = 0; c < 4; c++)
                        if (pattern ? (i % size % 2 == 0) : (c < 3 || i % size >= size / 4 && i % size < size * 3 / 4))
                            stripe[i * bpp + (half ? 2*c+1 : c)] = half ? (byte)0x3c : (byte)255;
                for (int i = 0; i < height; i += 32)
                    writer.Write(stripe, 0, Math.Min(32, height - i) * size * bpp + (i + 32 >= height ? extra : 0));
                return path;
            }
            var clock = new System.Diagnostics.Stopwatch();
            (double decode, double upload, double total, int bytes) Run(string path)
            {
                cancellation.ThrowIfCancellationRequested();
                var entry = Activator.CreateInstance(entryType, Flags, null,
                    new object[] { path, "User/Test", false, 0L, 0L, 0L }, null);
                Call(row, "Bind", 0, entry);
                schedule.Pause();
                var previous = RenderTexture.active;
                bool srgb = GL.sRGBWrite;
                try
                {
                    // Only this benchmark joins the actual library worker and fences the GPU.
                    clock.Restart();
                    Call(library, "StartPreview", row, path);
                    var task = (Task)Get(library, "decoding");
                    task.GetAwaiter().GetResult();
                    double decode = clock.Elapsed.TotalMilliseconds;
                    var pair = task.GetType().GetProperty("Result").GetValue(task);
                    if (Get(pair, "Item2") is Exception error) throw error;
                    var data = Get(pair, "Item1");
                    Call(library, "CancelPreview", row);
                    GL.sRGBWrite = false;
                    using var work = (System.Collections.Generic.IEnumerator<object>)Call(row, "Render", data);
                    double start = clock.Elapsed.TotalMilliseconds;
                    bool first = work.MoveNext();
                    double upload = clock.Elapsed.TotalMilliseconds - start;
                    T.True(first, "Large preset materializes");
                    while (work.MoveNext()) cancellation.ThrowIfCancellationRequested();
                    var image = (RenderTexture)((Image)Get(row, "sample")).image;
                    RenderTexture.active = image;
                    fence.ReadPixels(new Rect(96, 32, 1, 1), 0, 0);
                    double total = clock.Elapsed.TotalMilliseconds;
                    T.True(image != null && image.width == 192 && image.height == 64, "Rendered real thumbnail");
                    return (decode, upload, total, ((byte[])Get(data, "pixels")).Length);
                }
                finally
                {
                    RenderTexture.active = previous;
                    GL.sRGBWrite = srgb;
                    Call(row, "Unbind");
                }
            }
            static double Median(double[] times) { Array.Sort(times); return times[times.Length / 2]; }
            Run(Make(128, false));
            foreach (int size in new[] { 1024, 2048, 4096 })
            foreach (bool half in new[] { false, true })
            {
                string path = Make(size, half);
                var decode = new double[5]; var upload = new double[5]; var total = new double[5];
                int bytes = 0;
                for (int i = 0; i < total.Length; i++)
                {
                    (decode[i], upload[i], total[i], bytes) = Run(path);
                    Call(library, "DropPreview", cache.GetType().GetProperty("First").GetValue(cache));
                }
                T.Equal(128 * 128 * (half ? 8 : 4), bytes, "Bounded thumbnail payload");
                stats += $" | {size}x{(half ? 64 : 32)} {bytes} B, worker {Median(decode):F2}, upload {Median(upload):F3}, total {Median(total):F2} ms";
                await Task.Yield();
            }
            // Every 2x2 source pattern contains both parities. The fractional last
            // scanline block and the one-pixel axis must survive streaming.
            foreach (bool half in new[] { false, true })
            {
                var tip = Call(storage, "ReadPreviewPayload", Make(512, half, 73), cancellation);
                T.True((int)Get(tip, "previewWidth") == 128 && (int)Get(tip, "previewHeight") == 18, "Non-square tip aspect");
                var values = (byte[])Get(tip, "pixels");
                T.True(values[0] == (half ? 0 : 128) && values[values.Length - 1] == (half ? 0x38 : 128),
                    "Average fine lines including the final row");
            }
            var narrow = Call(storage, "ReadPreviewPayload", Make(1, false, 8192), cancellation);
            T.Equal(128 * 4, ((byte[])Get(narrow, "pixels")).Length, "One-pixel-wide tip");
            foreach (int extra in new[] { -1, 1 })
            {
                bool rejected = false;
                try { Call(storage, "ReadPreviewPayload", Make(513, false, 71, extra), cancellation); }
                catch (TargetInvocationException e) when (e.InnerException is IOException) { rejected = true; }
                T.True(rejected, "Reject short or trailing thumbnail data");
            }
            // The preview reader is deliberately separate from loading the brush for painting.
            string source = Make(1024, true);
            object[] args = { source, null };
            Call(storage, "Load", args);
            var original = S.Own((Texture2D)args[1]);
            T.True(original.width == 1024 && original.height == 1024 && original.format == TextureFormat.RGBAHalf,
                "Applying the brush keeps the full original");
            string temp = Path.Combine(S.Temp, "large-catalog");
            string folder = Path.Combine(temp, "Brushes");
            Directory.CreateDirectory(folder);
            const int count = 224;
            string PathAt(int i) => Path.Combine(folder, $"Tip{i:D3}.sebrush");
            for (int i = 0; i < count; i++) File.Copy(source, PathAt(i));
            WithBrushLibrary(temp, () => Call(library, "Reload"));
            var files = (System.Collections.IDictionary)Get(Get(library, "index"), "files");
            await WaitForLibrary(library, cancellation, () =>
                (files = (System.Collections.IDictionary)Get(Get(library, "index"), "files")).Contains(PathAt(count - 1)));
            var retained = new System.Collections.Generic.List<RenderTexture>();
            int Live() => retained.FindAll(tex => tex != null).Count;
            for (int i = 0; i < count; i++)
            {
                string path = PathAt(i);
                Run(path);
                var image = (RenderTexture)Call(library, "FindPreview", files[path], null);
                T.True(image != null, "Rendered indexed preset " + i);
                retained.Add(image);
                if (i % 32 == 31) await Task.Yield();
            }
            T.True(Live() == 128 && cache.Count == 128, "224 separate tips retain only the LRU budget");
            for (int i = 0; i < 12; i++)
            {
                Call(library, "SetOpen", false);
                T.True(Get(library, "decoding") == null && Get(library, "stroke") == null && Get(library, "previewDisplay") == null,
                    "No work or material while closed");
                foreach (var layer in (Array)Get(library, "previewLayers")) T.True(layer == null, "Private layer released");
                Call(library, "SetOpen", true);
                schedule.Pause();
                Call(row, "Bind", 0, files[PathAt(count - 1)]);
                T.True(((Image)Get(row, "sample")).image == retained[count - 1] && cache.Count == 128, "Warm reopen " + i);
                Call(row, "Unbind");
                Call(row, "Bind", 0, files[PathAt(0)]);
                Call(library, "StartPreview", row, PathAt(0));
                var task = (Task)Get(library, "decoding");
                Call(row, "Unbind");
                await task;
                T.True(Get(library, "decoding") == null && Live() == 128, "Recycled row discards its cancelled result");
            }
            Call(library, "ShutdownLibrary");
            T.True(cache.Count == 0 && Live() == 0, "Disposing the window releases every measured thumbnail");
            stats += " | 224 x 1024 HDR; 12 reopen/cancel; 128 cached, 0 surviving shutdown";
            S.CloseWindow(window);
        });
        var report = JsonUtility.FromJson<WhimTex.Tests.TestResult>(job.Read());
        report.message += stats;
        SessionState.SetString("WhimTex.Tests.UnityC." + id, report.ToJson());
    }

    public static string StartPickup(string id)
    {
        var job = AsyncFixture.Create(id);
        job.Worker = MeasurePickup(job, id);
        return job.Read();
    }

    static async Task MeasurePickup(AsyncFixture job, string id)
    {
        string stats = "";
        await FixtureContext.RunAsync(job, async cancellation =>
        {
            const int width = 512, height = 256;
            var window = Window(out var doc);
            doc.width = width; doc.height = height;
            var layer = Drawing(doc, (x,y) => y < 128 ? Color.blue : Color.green, width, height);
            Call(Get(window, "toolPreferences"), "Reset");
            window.ShowUtility();
            window.position = new Rect(100, 100, 1100, 700);
            await Task.Delay(250, cancellation);
            Call(window, "SelectOnlyLayer", layer.Id);
            var root = window.rootVisualElement;
            PublicInput.Click(root.Q<Button>("brushTool"));
            Call(window, "UpdateToolkitCanvasPresentation");
            var settings = Get(window, "paintSettings");
            var mixType = Get(settings, "mix").GetType();
            var mode = mixType.GetMethod("Create", Flags);
            var recipe = mode.GetParameters()[0].ParameterType;
            Call(window, "SetBrushRecipe", Enum.Parse(recipe, "Mix"));
            Set(settings, "brushSize", 32f);
            Set(settings, "brushColor", Color.red);
            Set(settings, "brushSpacing", .16f);
            Set(Get(settings, "dynamics"), "pressure", true);
            Set(Get(Get(settings, "dynamics"), "pressureFlow"), "enabled", false);
            Set(window, "brushStrokePreviewScale", 1f);
            await Task.Delay(250, cancellation);
            var panel = (Image)Get(window, "brushStrokePreview");
            var draw = (Action)window.GetType().GetMethod("UpdateBrushStrokePreview", Flags).CreateDelegate(typeof(Action), window);
            var library = root.Q("brushLibrary");
            var schedule = (IVisualElementScheduledItem)Get(library, "previews");
            var row = Activator.CreateInstance(library.GetType().GetNestedType("Row", Flags), Flags, null, new object[] { library }, null);
            var entryType = library.GetType().GetField("BuiltIn", Flags).FieldType.GetElementType();
            var entry = Activator.CreateInstance(entryType, Flags, null,
                new object[] { Path.Combine(S.Temp, "pickup.sebrush"), "User/Test", false, 0L, 0L, 0L }, null);
            var cache = Get(library, "thumbnails");
            var storage = typeof(WhimTexWindow).Assembly.GetType("DCFApixels.WhimTex.BrushPresetLibrary", true);
            object payload = Activator.CreateInstance(storage.GetNestedType("Payload", Flags), true);
            Set(payload, "pixels", Array.Empty<byte>());
            var canvas = (VisualElement)Get(window, "toolkitCanvas");
            var rect = (Rect)canvas.GetType().GetProperty("ImageRect").GetValue(canvas);
            Vector2 start = (Vector2)Call(canvas, "ToView", new Vector2(rect.x + rect.width * .125f, rect.center.y));
            var step = (Action<Vector2>)window.GetType().GetMethod("PaintTowardsLayerPoint", Flags).CreateDelegate(typeof(Action<Vector2>), window);
            var output = S.Temporary(RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
            var pixel = S.Own(new Texture2D(1, 1, TextureFormat.RGBA32, false, true));
            var clock = new System.Diagnostics.Stopwatch();
            void Begin(float y = .5f, int button = 0, float pressure = 1f)
            {
                Set(window, "paintingMouseButton", button);
                Set(window, "paintingPressure", pressure);
                var pos = y == .5f ? start : (Vector2)Call(canvas, "ToView",
                    new Vector2(rect.x + rect.width * .125f, rect.yMax - rect.height * y));
                if (!(bool)Call(window, "TryBeginCanvasStroke", pos, false)) throw new Exception("Pickup stroke did not start");
            }
            RenderTexture Stroke()
            {
                Begin();
                for (int j = 1; j <= 32; j++) step(new Vector2(.125f + .75f * j / 32, .5f));
                Call(layer, "BlitStraightSurface", output, 1f);
                return output;
            }
            RenderTexture Panel()
            {
                Set(window, "brushStrokePreviewDirty", true);
                draw();
                return (RenderTexture)panel.image;
            }
            RenderTexture Catalog()
            {
                Call(row, "Bind", 0, entry);
                schedule.Pause();
                using var render = (System.Collections.Generic.IEnumerator<object>)Call(row, "Render", payload);
                while (render.MoveNext()) { }
                return (RenderTexture)((Image)Get(row, "sample")).image;
            }
            void ReleaseThumbnail()
            {
                Call(row, "Unbind");
                Call(library, "DropPreview", cache.GetType().GetProperty("First").GetValue(cache));
            }
            Texture2D ThumbnailFrame()
            {
                Set(payload, "settings", JsonUtility.ToJson(Call(storage, "Capture", settings)));
                try { return ReadSurface(Catalog()); }
                finally { ReleaseThumbnail(); }
            }
            void Measure(string label, Func<RenderTexture> paint, Action release = null)
            {
                var cpu = new double[11]; var total = new double[11];
                var previous = RenderTexture.active;
                bool srgb = GL.sRGBWrite;
                for (int i = -3; i < cpu.Length; ++i)
                {
                    cancellation.ThrowIfCancellationRequested();
                    try
                    {
                        GL.sRGBWrite = false;
                        clock.Restart();
                        var result = paint();
                        double issued = clock.Elapsed.TotalMilliseconds;
                        RenderTexture.active = result;
                        pixel.ReadPixels(new Rect(0,0,1,1), 0,0,false);
                        clock.Stop();
                        if (i >= 0) { cpu[i] = issued; total[i] = clock.Elapsed.TotalMilliseconds; }
                        T.True(result != null && result.IsCreated(), "Complete " + label);
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        GL.sRGBWrite = srgb;
                        release?.Invoke();
                    }
                }
                Array.Sort(cpu); Array.Sort(total);
                stats += $" {label} {cpu[5]:F3}/{total[5]:F3}";
            }
            foreach (bool pickup in new[] { false, true })
            foreach (string action in new[] { "Paint", "Mix" })
            {
                var mix = mode.Invoke(null, new[] { Enum.Parse(recipe, action) });
                if (pickup) Set(mix, "pickup", true);
                Set(settings, "mix", mix);
                Set(payload, "settings", JsonUtility.ToJson(Call(storage, "Capture", settings)));
                stats += $" | {action} {pickup}";
                Measure("canvas", Stroke, () => Call(window, "CancelPaintingStroke"));
                Measure("settings", Panel);
                Measure("catalog", Catalog, ReleaseThumbnail);
            }
            stats += $" | settings {panel.image.width}x{panel.image.height}";

            var controls = mode.Invoke(null, new[] { Enum.Parse(recipe, "Paint") });
            Set(settings, "mix", controls);
            Set(controls, "pickup", true);
            Set(controls, "pickupAutoClean", false);
            Set(controls, "pickupAmount", 1f);
            Set(controls, "pickupDetail", 1f);
            Set(controls, "pickupRetention", 1f);
            Set(controls, "pickupRadius", 1f);
            var right = Call(window, "BrushForButton", 1);
            Set(right, "mix", Call(controls, "Copy"));
            Set(right, "brushSize", 32f);
            RenderTexture Loaded(object slot) => (RenderTexture)Get(slot, "loadedColor");
            Begin();
            step(new Vector2(.5f,.5f));
            Call(window, "FinishPaintingStroke");
            var ink = Loaded(settings);
            T.True(ink != null && ink.width == 16 && ink.height == 16 && Loaded(right) == null, "LMB loads a private 16x16 image");
            var loaded = ReadSurface(ink);
            T.True(loaded.GetPixel(8,3).b > .95f && loaded.GetPixel(8,12).g > .95f,
                $"Tip retains both colors {loaded.GetPixel(8,3)} {loaded.GetPixel(8,12)}");
            T.True(root.Q<Image>("brushLoadedColor").image == ink, "Swatch shows committed ink");
            var preview = ReadSurface(Panel()).GetPixels();
            var thumbnail = ThumbnailFrame().GetPixels();
            Set(controls, "pickupAmount", .1f);
            T.True(Difference(thumbnail, ThumbnailFrame().GetPixels()) > 1, "Catalog uses pickup amount on the same background");
            T.True(Difference(preview, ReadSurface(Panel()).GetPixels()) > .001, "Settings preview shows pickup amount");
            Set(controls, "pickupAmount", 1f);
            T.Near(0, Difference(loaded.GetPixels(), ReadSurface(ink).GetPixels()), 0, "Preview leaves live ink alone");
            Texture2D Probe(float pressure = 1f)
            {
                Begin(.25f, 0, pressure);
                step(new Vector2(.75f,.25f));
                Call(layer, "BlitStraightSurface", output, 1f);
                var result = ReadSurface(output);
                Call(window, "CancelPaintingStroke");
                return result;
            }
            var carried = Probe();
            T.True(carried.GetPixel(256,58).b > .9f && carried.GetPixel(256,70).g > .9f,
                $"Transfer both bands to blue canvas {carried.GetPixel(256,58)} {carried.GetPixel(256,70)}");
            Set(controls, "reservoir", true);
            Set(controls, "refill", 1f);
            Set(controls, "depletion", 0f);
            T.True(Probe().GetPixel(256,70).r > .95f, "Refill gradually replaces captured color with fresh paint");
            Set(controls, "reservoir", false);
            Set(controls, "pickupDetail", 0f);
            var uniform = Probe();
            foreach (int y in new[] { 58,70 })
            {
                var c = uniform.GetPixel(256,y);
                T.True(Mathf.Abs(c.g - .5f) < .06f && Mathf.Abs(c.b - .5f) < .06f, "Detail zero averages both bands " + c);
            }
            Set(controls, "pickupDetail", 1f);
            Set(controls, "pickupAmount", 0f);
            var clean = Probe().GetPixels();
            T.True(clean[256+70*width].r > .95f, "Zero pickup uses palette color");
            Set(controls, "pickup", false);
            T.Near(0, Difference(clean, Probe().GetPixels()), 0, "Zero amount matches disabled exactly");
            Set(controls, "pickup", true);
            Set(controls, "pickupAmount", 1f);
            var amount = Get(controls, "pressurePickup");
            var retention = Get(controls, "pressureRetention");
            Set(amount, "enabled", true);
            Set(amount, "curve", AnimationCurve.Linear(0,1,1,0));
            T.Near(0, Difference(clean, Probe().GetPixels()), .0001, "Amount curve can fully suppress pickup");
            var half = Probe(.5f).GetPixel(256,70);
            T.True(Mathf.Abs(half.r-.5f) < .05f && Mathf.Abs(half.g-.5f) < .05f, "Pressure mixes carried green with red " + half);
            Set(amount, "enabled", false);
            Set(retention, "enabled", true);
            Set(retention, "curve", AnimationCurve.Linear(0,1,1,0));
            T.True(Probe().GetPixel(256,70).b > .95f, "Zero retention immediately switches to blue");
            T.Near(0, Difference(loaded.GetPixels(), ReadSurface(ink).GetPixels()), 0, "Cancelled stroke preserves ink");
            Set(amount, "enabled", true);
            var preset = Call(storage, "Capture", settings);
            var restored = Get(JsonUtility.FromJson(JsonUtility.ToJson(preset), preset.GetType()), "mix");
            T.True((bool)Get(restored,"pickup") && !(bool)Get(restored,"pickupAutoClean") &&
                ((AnimationCurve)Get(Get(restored,"pressurePickup"),"curve")).Evaluate(0)==1 &&
                (bool)Get(Get(restored,"pressureRetention"),"enabled"), "Preset stores curves and pickup settings");
            var preferences = Call(settings.GetType(), "DecodePreferences", Call(settings, "EncodePreferences"));
            T.True((bool)Get(Get(preferences,"mix"),"pickup") && Loaded(preferences) == null, "Preferences carry settings only");
            Begin(.75f, 1);
            Call(window, "FinishPaintingStroke");
            var inkRight = Loaded(right);
            T.True(inkRight != null && inkRight != ink && ReadSurface(inkRight).GetPixel(8,2).g > .95f, "RMB loads green independently");
            T.Near(0, Difference(loaded.GetPixels(), ReadSurface(ink).GetPixels()), 0, "RMB leaves LMB intact");
            T.True(root.Q<Toggle>("brushPressurePickup") != null && root.Q<Toggle>("brushPressureRetention") != null,
                "Mix pressure controls are available");
            PublicInput.Click(root.Q<Button>("brushClean"));
            T.True(Loaded(settings) == null && Loaded(right) == inkRight, "Clean only affects the edited button");
            Set(controls, "pickupAutoClean", true);
            Set(amount, "enabled", false);
            Begin();
            Call(window, "FinishPaintingStroke");
            T.True(Loaded(settings) == null, "Auto Clean discards stroke-local color");
            Set(retention, "enabled", false);
            // Sample at the very center of the blue/green seam, then retain it on the tip.
            Set(controls, "pickupRadius", 0f);
            Begin();
            step(new Vector2(.75f, .25f));
            Call(layer, "BlitStraightSurface", output, 1f);
            var center = ReadSurface(output);
            Call(window, "CancelPaintingStroke");
            int mid = Mathf.RoundToInt(height * .35f);
            var a = center.GetPixel(256,mid - 4);
            var b = center.GetPixel(256,mid + 4);
            T.True(a.g > .35f && a.b > .35f && Mathf.Abs(a.g - b.g) < .06f,
                $"Zero radius carries one center sample {a} {b}");
            Set(controls, "pickupRadius", 1f);
            var empty = Drawing(doc, (x,y) => Color.clear, width, height);
            doc.layers.Remove(empty.Owner);
            doc.layers.Insert(0, empty.Owner);
            doc.layers.Insert(0, new ColorFillLayerBehaviour { color = Color.green });
            Call(doc, "NormalizeModel");
            Call(window, "SelectOnlyLayer", empty.Id);
            foreach (var source in new[] { BlurBrushSampleMode.CurrentLayer, BlurBrushSampleMode.BelowLayers, BlurBrushSampleMode.AllLayers })
            {
                Set(controls, "sample", source);
                Begin(.25f);
                step(new Vector2(.75f,.25f));
                Call(empty, "BlitStraightSurface", output, 1f);
                var c = ReadSurface(output).GetPixel(256,64);
                Call(window, "CancelPaintingStroke");
                T.True(c.a > .95f && (source == BlurBrushSampleMode.CurrentLayer ? c.r :
                    source == BlurBrushSampleMode.BelowLayers ? c.b : c.g) > .95f, $"Pickup from {source} on empty layer {c}");
            }

            var drawer = root.Q("brushDrawerContent");
            drawer.parent.style.width = 272;
            Call(Get(window, "brushSettingsBindings"), "Refresh", true);
            drawer.Q<Toggle>("brushPickupAutoClean").value = false;
            drawer.Q<Foldout>("brushMixPressure").value = true;
            drawer.Q<Toggle>("brushPressurePickup").value = true;
            var strength = drawer.Q<Slider>("brushPickupAmount");
            strength.value = 42;
            await Task.Delay(130, cancellation);
            T.Near(.42f, (float)Get(controls, "pickupAmount"), .0001, "Amount writes back to this slot");
            T.True(!(bool)Get(controls,"pickupAutoClean") && (bool)Get(amount,"enabled"), "Pickup toggles update the edited brush");
            var swatch = drawer.Q<Image>("brushLoadedColor").worldBound;
            var buttonRect = drawer.Q<Button>("brushClean").worldBound;
            T.True(swatch.width > 0 && swatch.xMax <= buttonRect.xMin + 1 && buttonRect.xMax <= drawer.worldBound.xMax + 1 &&
                buttonRect.width > 0, $"Swatch and Clean fit the narrow drawer {swatch} {buttonRect}");
            foreach (string control in new[] { "brushPickupAmount", "brushPickupRadius", "brushPickupDetail", "brushPickupRetention",
                "brushPickupAutoClean", "brushPressurePickup", "brushPressureRetention" })
            {
                var field = drawer.Q(control);
                var label = field.Q<Label>(className: BaseField<string>.labelUssClassName);
                var input = field.Q(className: BaseField<string>.inputUssClassName);
                T.True(label.worldBound.width + 1 >= label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined,
                    0, VisualElement.MeasureMode.Undefined).x && input.worldBound.width > 0 &&
                    input.worldBound.xMax <= drawer.worldBound.xMax + 1, "Pickup control fits narrow drawer " + control);
            }
            // Use the serial GPU fallback as a pixel oracle on the same device and the same source.
            if (SystemInfo.supportsComputeShaders && SystemInfo.supports2DArrayTextures && SystemInfo.maxTextureArraySlices >= 32 &&
                SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf))
            {
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>("Packages/com.dcfapixels.whimtex/src/Shaders/BrushCommit.compute");
                foreach (var diagnostic in ShaderUtil.GetComputeShaderMessages(compute))
                    T.True(diagnostic.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error, diagnostic.message);
                var brushLayer = Drawing(doc, (x, y) => new Color((x % 43) / 20f, (y % 31) / 34f, ((x + y) % 67) / 59f,
                    (x * 7 + y * 13) % 19 / 18f), width, height);
                doc.layers.Remove(brushLayer.Owner);
                doc.layers.Insert(0, brushLayer.Owner);
                Call(doc, "NormalizeModel");
                Call(window, "SelectOnlyLayer", brushLayer.Id);
                var dynamics = Get(settings, "dynamics");
                var bufferType = typeof(DrawingLayerBehaviour).GetNestedType("PickupBuffer", Flags);
                object SerialBuffer() => Activator.CreateInstance(bufferType, Flags, null, new object[] { null }, null);
                void Identical(Texture2D oldFrame, Texture2D newFrame, string label)
                {
                    var x = oldFrame.GetRawTextureData();
                    var y = newFrame.GetRawTextureData();
                    T.True(oldFrame.width == newFrame.width && oldFrame.height == newFrame.height &&
                        x.Length == y.Length, "Same frame dimensions " + label);
                    for (int i = 0; i < x.Length; i++)
                    {
                        if (x[i] == y[i]) continue;
                        int pixelIndex = i / 16, offset = i / 4 * 4;
                        throw new Exception($"Changed {label} pixel {pixelIndex % oldFrame.width}, {pixelIndex / oldFrame.width} " +
                            $"channel {i % 16 / 4} from {BitConverter.ToSingle(x, offset)} to {BitConverter.ToSingle(y, offset)}");
                    }
                }
                Set(settings, "brushSize", 23f);
                Set(settings, "brushSpacing", .103f);
                foreach (string kind in new[] { "Paint", "Mix", "Mirror", "Wrap", "Pressure", "Stamp" })
                {
                    var active = mode.Invoke(null, new[] { Enum.Parse(recipe, kind == "Mix" ? "Mix" : "Paint") });
                    Set(settings, "mix", active);
                    Set(active, "pickup", true);
                    Set(active, "pickupDetail", kind == "Wrap" ? 1f : kind == "Mirror" ? 0f : .375f);
                    Set(active, "pickupRadius", .84f);
                    Set(active, "pickupRetention", .91f);
                    Set(active, "reservoir", true);
                    Set(active, "refill", .21f);
                    Set(Get(active, "pressurePickup"), "enabled", true);
                    Set(Get(active, "pressureRetention"), "enabled", true);
                    Set(Get(dynamics, "pressureOpacity"), "enabled", kind == "Pressure");
                    Set(dynamics, "blendApplication", Enum.Parse(Get(dynamics, "blendApplication").GetType(), kind == "Stamp" ? "Stamp" : "Stroke"));
                    brushLayer.repeatMode = kind == "Mirror" ? PaintRepeatMode.Mirror : PaintRepeatMode.None;
                    brushLayer.mirrorAcrossVerticalAxis = kind == "Mirror";
                    Set(window, "tiledCanvas", kind == "Wrap");
                    var transform = brushLayer.Owner.transform;
                    transform.rotation = kind == "Paint" ? 11 : 0;
                    brushLayer.Owner.transform = transform;
                    (Texture2D pixels, Texture2D pigment) Render(bool serial)
                    {
                        Set(brushLayer, "pickupBuffer", serial ? SerialBuffer() : null);
                        Begin(.35f, 0, .72f);
                        Set(window, "paintingPressure", 1f);
                        step(new Vector2(.14f, .39f));
                        Set(window, "paintingPressure", .26f);
                        step(new Vector2(kind == "Wrap" ? 1.04f : .87f, .85f));
                        Set(window, "paintingPressure", .9f);
                        step(new Vector2(.76f, .47f));
                        var buffer = Get(brushLayer, "pickupBuffer");
                        T.True((Get(buffer, "slices") != null) == !serial, "Selected pickup backend " + kind);
                        if (!serial) T.True(((RenderTexture)Get(buffer, "slices")).volumeDepth == 32, "Multiple pickup batches " + kind);
                        var pigment = ReadSurface((RenderTexture)Get(buffer, "ink"));
                        Call(brushLayer, "BlitStraightSurface", output, 1f);
                        var pixels = ReadSurface(output);
                        Call(window, "CancelPaintingStroke");
                        T.True(Get(buffer, "ink") == null && Get(buffer, "next") == null && Get(buffer, "slices") == null, "Release pickup images " + kind);
                        return (pixels, pigment);
                    }
                    if (kind == "Paint" || kind == "Mix")
                    {
                        // Both hosts cache a private layer. Compare a fresh render in each mode.
                        var rendered = ReadSurface(Panel());
                        var previewLayer = Get(window, "brushStrokePreviewLayer");
                        Set(previewLayer, "pickupBuffer", SerialBuffer());
                        Identical(ReadSurface(Panel()), rendered, kind + " settings");
                        Set(previewLayer, "pickupBuffer", null);
                        var icon = ThumbnailFrame();
                        var grid = ((DrawingLayerBehaviour[])Get(library, "previewLayers"))[2];
                        Set(grid, "pickupBuffer", SerialBuffer());
                        Identical(ThumbnailFrame(), icon, kind + " catalog");
                        Set(grid, "pickupBuffer", null);
                    }
                    var serial = Render(true);
                    var batch = Render(false);
                    Identical(serial.pigment, batch.pigment, kind + " ink");
                    Identical(serial.pixels, batch.pixels, kind + " canvas");
                }
            }
            S.CloseWindow(window);
        });
        var report = JsonUtility.FromJson<WhimTex.Tests.TestResult>(job.Read());
        report.message += stats;
        SessionState.SetString("WhimTex.Tests.UnityC." + id, report.ToJson());
    }

    public static string StartMixedStress(string id)
    {
        var job = AsyncFixture.Create(id);
        job.Worker = ExerciseMixedStrokes(job);
        return job.Read();
    }

    static Task ExerciseMixedStrokes(AsyncFixture job) => FixtureContext.RunAsync(job, async cancellation =>
    {
        var window = Window(out var doc);
        var drawing = Drawing(doc, Split);
        Call(Get(window, "toolPreferences"), "Reset");
        window.ShowUtility();
        window.position = new Rect(100, 100, 1100, 700);
        await Task.Delay(250, cancellation);
        Call(window, "SelectOnlyLayer", drawing.Id);
        PublicInput.Click(window.rootVisualElement.Q<Button>("brushTool"));
        Call(window, "UpdateToolkitCanvasPresentation");
        await Task.Delay(100, cancellation);
        var canvas = (VisualElement)Get(window, "toolkitCanvas");
        var rect = (Rect)canvas.GetType().GetProperty("ImageRect").GetValue(canvas);
        Vector2 View(Vector2 uv) => (Vector2)Call(canvas, "ToView", new Vector2(rect.x + uv.x * rect.width, rect.y + (1 - uv.y) * rect.height));
        Color[] Snapshot()
        {
            var image = S.Own(doc.ComposeCanvas());
            try { return image.GetPixels(); }
            finally { S.Destroy(image); }
        }
        for (int i = 0; i < 2; i++)
        {
            var slot = Call(window, "BrushForButton", i);
            Set(slot, "brushColor", i == 0 ? Color.green : Color.magenta);
            Set(slot, "brushSize", 12f);
            Set(slot, "brushSpacing", .16f);
            var mix = Get(slot, "mix");
            Set(mix, "smudge", i == 0 ? .9f : .08f); Set(mix, "blur", i == 0 ? .08f : .9f);
            Set(mix, "paint", .6f); Set(mix, "erase", .08f);
            Set(mix, "reservoir", true); Set(mix, "load", i == 0 ? 1f : .05f);
            Set(mix, "depletion", .95f); Set(mix, "refill", i == 0 ? .01f : .65f);
            Set(Get(slot, "dynamics"), "pressure", true);
            Set(Get(Get(slot, "dynamics"), "pressureFlow"), "enabled", false);
            foreach (string name in new[] { "Paint", "Erase", "Blur", "Smudge" })
            {
                var binding = Get(mix, "pressure" + name);
                Set(binding, "enabled", true);
                Set(binding, "curve", name == "Paint" ? AnimationCurve.Linear(0, 0, 1, 1) :
                    name == "Erase" ? AnimationCurve.Linear(0, .7f, 1, .1f) :
                    name == "Blur" ? AnimationCurve.Linear(0, 1, 1, .1f) : AnimationCurve.EaseInOut(0, 1, 1, 0));
            }
        }
        Color[] lastBefore = null, lastAfter = null;
        for (int stroke = 0; stroke < 14; stroke++)
        {
            cancellation.ThrowIfCancellationRequested();
            int button = stroke % 2;
            bool longStroke = stroke < 2 || stroke >= 12;
            int steps = longStroke ? 320 : 6;
            lastBefore = Snapshot();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Set(window, "paintingMouseButton", button);
            Set(window, "paintingPressure", .1f);
            Vector2 Point(int step) => new Vector2(.1f + .8f * Mathf.PingPong(step / (longStroke ? 40f : steps), 1f),
                .5f + .25f * Mathf.Sin(.07f * step + stroke));
            T.True((bool)Call(window, "TryBeginCanvasStroke", View(Point(0)), false), "Alternating brush " + stroke);
            T.True(Get(drawing, "retouchMask") != null && (bool)Get(drawing, "referenceSmudge") == (button == 0), "Independent retouch paths");
            Color[] prefix = null;
            for (int j = 1; j <= steps; j++)
            {
                Set(window, "paintingPressure", Mathf.PingPong(j / 27f, 1f));
                Call(window, "PaintTowardsLayerPoint", Point(j));
                if (stroke < 2 && j == 10) prefix = Snapshot();
                if (stroke < 2 && j == 30)
                {
                    var current = Snapshot();
                    for (int y = 0; y < doc.height; y++)
                    for (int x = 0; x < 22; x++)
                        if (!current[y * doc.width + x].Equals(prefix[y * doc.width + x]))
                            throw new Exception("Pressure modified the start of an existing stroke");
                    var mask = ReadSurface((RenderTexture)Get(drawing, "retouchMask"));
                    var start = Point(0);
                    var end = Point(26);
                    T.True(mask.GetPixelBilinear(start.x, start.y).r > .3f &&
                        mask.GetPixelBilinear(end.x, end.y).r < .1f, "Pressure changes the actual local fade " + stroke);
                }
            }
            var live = Snapshot();
            Call(window, "FinishPaintingStroke");
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(group);
            Undo.IncrementCurrentGroup();
            lastAfter = Snapshot();
            T.True(Difference(lastBefore, lastAfter) > .01, "Four components change pixels with finite results");
            T.Near(0, Difference(live, lastAfter), 0, "Live matches committed " + stroke);
            T.True(Get(drawing, "retouchMask") == null && Get(drawing, "retouchReference") == null &&
                Get(drawing, "brushSample") == null && Get(drawing, "smudgeCarry") == null, "No buffers retained by stroke " + stroke);
        }
        Undo.PerformUndo();
        T.Near(0, Difference(lastBefore, Snapshot()), 0, "Complex stroke undo");
        Undo.PerformRedo();
        T.Near(0, Difference(lastAfter, Snapshot()), 0, "Complex stroke redo");
        S.CloseWindow(window);
    });

    public static string StartLibrary(string id)
    {
        var job = AsyncFixture.Create(id);
        job.Worker = ExecuteUi(job, id, true);
        return job.Read();
    }

    static async Task ExecuteUi(AsyncFixture job, string id, bool libraryOnly = false)
    {
        string comparison = null, deltas = "";
        await FixtureContext.RunAsync(job, async cancellation =>
        {
            var window = Window(out var doc); var layer = Drawing(doc, Split);
            // The isolated session may have inherited an already active Mix preset from the editor.
            Call(Get(window, "toolPreferences"), "Reset");
            window.ShowUtility(); window.position = new Rect(100, 100, 1100, 700);
            await Task.Delay(250, cancellation);
            Call(window, "SelectOnlyLayer", layer.Id);
            var root = window.rootVisualElement;
            T.True(root.Q("smudgeBrushTool") == null && root.Q("blurBrushTool") == null, "Only one brush tool");
            PublicInput.Click(root.Q<Button>("brushTool"));
            Call(window, "UpdateToolkitCanvasPresentation");
            await Task.Delay(100, cancellation);
            if (libraryOnly)
            {
                PublicInput.Click(root.Q<Button>("brushLibraryTab"));
                await Task.Delay(250, cancellation);
                await CheckFolderEditing(window, root.Q("brushLibrary"), cancellation);
                S.CloseWindow(window);
                return;
            }
            var row = root.Q(className: "whimtex-brush-header");
            T.True(!row.ClassListContains("whimtex-tool-options--hidden"), "Brush header is active");
            var left = Get(window, "paintSettings");
            var right = Get(window, "alternateBrush");
            var size = row.Q<FloatField>(className: "whimtex-brush-size");
            float leftSize = (float)Get(left, "brushSize");
            PublicInput.Click(row.Q<Button>("brushRMB"));
            T.True(Get(window, "paintSettings") == right, "RMB edits the second brush");
            var recipe = row.Q<EnumField>("brushRecipe");
            recipe.value = (Enum)Enum.Parse(recipe.value.GetType(), "Mix");
            await Task.Delay(100, cancellation);
            T.True((bool)Get(window, "brushesExpanded"), "Mix opens Brushes");
            var drawer = root.Q("brushDrawerContent");
            size.value = 24;
            T.Near(24, (float)Get(right, "brushSize"), 0, "Size edits RMB");
            T.Near(leftSize, (float)Get(left, "brushSize"), 0, "Editing RMB preserves LMB");
            T.True(size.Q(className: "unity-base-field__input").worldBound.width > 30, "Usable size input");
            T.True(drawer.Q<EnumField>("brushSample") != null && row.Q<Toggle>(className: "whimtex-brush-pressure") != null, "Source and pressure controls");
            var mixing = drawer.Q<Slider>("brushMixing");
            T.True(mixing != null && mixing.showInputField, "Mixing slider has editable percentage");
            mixing.value = 25;
            T.Near(.25, (float)Get(Get(right, "mix"), "mixing"), 1e-6, "Mixing updates the edited brush");
            PublicInput.Click(drawer.Q<Button>("brushSmudge"));
            T.True(recipe.value.ToString() == "Smudge", "Quick choice updates header");
            foreach (string option in new[] { "Paint", "Erase", "Blur", "Smudge" })
            {
                var action = drawer.Q<Button>("brush" + option);
                T.True(action.worldBound.width >= action.MeasureTextSize(option, 0, VisualElement.MeasureMode.Undefined,
                    0, VisualElement.MeasureMode.Undefined).x, option + " fits the drawer");
            }
            PublicInput.Click(drawer.Q<Button>("brushLMB"));
            T.True(Get(window, "paintSettings") == left, "Drawer and header edit the same slots");
            T.Near(leftSize, size.value, .001, "Restored primary size");
            Set(window, "paintingMouseButton", 1);
            var canvas = (VisualElement)Get(window, "toolkitCanvas");
            var imageRect = (Rect)canvas.GetType().GetProperty("ImageRect").GetValue(canvas);
            Vector2 View(Vector2 uv) => (Vector2)Call(canvas, "ToView", new Vector2(imageRect.x + uv.x * imageRect.width, imageRect.y + (1 - uv.y) * imageRect.height));
            var original = Pixels(layer).GetPixels();
            Set(window, "temporaryDocumentDirty", false);
            T.True((bool)Call(window, "TryBeginCanvasStroke", View(Start), false), "Canvas begins a Smudge stroke");
            Call(window, "FinishPaintingStroke");
            Call(layer, "SyncPendingSurfaceToTexture");
            T.True(Difference(original, Pixels(layer).GetPixels()) < .001, "Canvas click without dragging does not paint");
            T.True(!(bool)Get(window, "temporaryDocumentDirty"), "A click does not mark the document dirty");
            Set(window, "paintingMouseButton", 1);
            T.True((bool)Call(window, "TryBeginCanvasStroke", View(Start), false), "Canvas starts another Smudge stroke");
            T.True(Get(layer, "smudgeTransport") != null, "Canvas routes to coupled Smudge, not only the old endpoint");
            Call(window, "PaintTowardsLayerPoint", Finish); Call(window, "FinishPaintingStroke");
            // Interactive completion queues tile readback; CPU assertions must drain it.
            Call(layer, "SyncPendingSurfaceToTexture");
            T.True(Difference(original, Pixels(layer).GetPixels()) > 10, "Canvas movement uses Smudge, not the ordinary Brush");
            double pressureDifference = Difference(original, Pixels(layer).GetPixels());
            var light = Drawing(doc, Split); Call(window, "SelectOnlyLayer", light.Id);
            Set(window, "paintingMouseButton", 1); Set(Get(right, "dynamics"), "pressure", true); Set(window, "paintingPressure", .2f);
            T.True((bool)Call(window, "TryBeginCanvasStroke", View(Start), false), "Begin low-pressure stroke");
            Call(window, "PaintTowardsLayerPoint", Finish); Call(window, "FinishPaintingStroke");
            Call(light, "SyncPendingSurfaceToTexture");
            T.True(Difference(original, Pixels(light).GetPixels()) < pressureDifference, "Pressure reduces Flow, not color retention");

            // Compare all four actions and a custom mix on the same opaque edge pattern.
            light.enabled = layer.enabled = false;
            Color Bands(int x, int y) => (x + y / 3) % 36 < 16 ? new Color(.95f,.31f,.08f) : new Color(.04f,.22f,.45f);
            var strip = S.Own(new Texture2D(128 * 6, 64, TextureFormat.RGBA32, false, true));
            Color[] initial = null, painted = null;
            string beforeStroke = null;
            Set(left, "brushSize", 23f); Set(left, "brushColor", new Color(.35f, 1f, .47f));
            Set(Get(left, "dynamics"), "pressure", false);
            for (int i = 0; i < 6; i++)
            {
                var demo = Drawing(doc, Bands);
                Call(window, "SelectOnlyLayer", demo.Id);
                if (i > 0)
                {
                    var mode = new[] { "", "Paint", "Erase", "Blur", "Smudge", "Mix" }[i];
                    Call(window, "SetBrushRecipe", Enum.Parse(recipe.value.GetType(), mode));
                    if (i == 2) Set(left, "brushColor", Color.clear);
                    if (i == 3) Set(left, "brushColor", new Color(.35f, 1f, .47f));
                    if (i == 5) Set(Get(left, "mix"), "erase", .12f);
                    beforeStroke = (string)Call(window, "BrushPresetSnapshot");
                    Set(window, "paintingMouseButton", 0);
                    T.True((bool)Call(window, "TryBeginCanvasStroke", View(new Vector2(.14f,.5f)), false), "Start " + mode);
                    for (int k = 1; k <= 24; k++)
                        Call(window, "PaintTowardsLayerPoint", new Vector2(.14f + .72f * k / 24, .5f + .17f * Mathf.Sin(k * Mathf.PI / 12)));
                    Call(window, "FinishPaintingStroke");
                }
                var rendered = S.Own(doc.ComposeCanvas());
                var pixels = rendered.GetPixels();
                if (i > 0) T.Equal(beforeStroke, (string)Call(window, "BrushPresetSnapshot"), "Stroke preserves preset " + i);
                if (i == 2) T.True(Difference(initial, pixels) > 1, "Eraser works with a transparent palette color");
                if (i == 0) initial = pixels;
                else T.True(Difference(initial, pixels) > 1, "Visible brush effect " + i);
                if (i == 1) painted = pixels;
                if (i > 1) T.True(Difference(painted, pixels) > 1, "Distinct from painting " + i);
                strip.SetPixels(i * 128, 0, 128, 64, pixels);
                S.Destroy(rendered);
                demo.enabled = false;
            }
            strip.Apply();
            comparison = Convert.ToBase64String(strip.EncodeToPNG());
            Color[] Probe(string mode, float addition, int steps = 12, float input = 1f, float strength = 1f)
            {
                var demo = Drawing(doc, Bands);
                Call(window, "SelectOnlyLayer", demo.Id);
                Call(window, "SetBrushRecipe", Enum.Parse(recipe.value.GetType(), mode));
                Set(Get(left, "mix"), mode == "Paint" ? "smudge" : "paint", addition);
                if (strength != 1f) Set(Get(left, "mix"), mode.ToLowerInvariant(), strength);
                Set(window, "paintingMouseButton", 0);
                Set(window, "paintingPressure", input);
                T.True((bool)Call(window, "TryBeginCanvasStroke", View(new Vector2(.14f,.5f)), false), "Probe " + mode);
                for (int k = 1; k <= steps; k++)
                    Call(window, "PaintTowardsLayerPoint", new Vector2(.14f + .72f * k / steps, .5f));
                Texture2D pending = null;
                if (addition == .01f && (mode == "Smudge" || mode == "Blur"))
                    pending = S.Own(doc.ComposeCanvas());
                Call(window, "FinishPaintingStroke");
                var image = S.Own(doc.ComposeCanvas());
                var result = image.GetPixels();
                if (pending != null)
                {
                    T.Near(0, Difference(pending.GetPixels(), result), 0, mode + " mixed feedback matches committed pixels");
                    T.True(Get(demo, "retouchReference") == null, "Release mixed reference after " + mode);
                    S.Destroy(pending);
                }
                S.Destroy(image);
                demo.enabled = false;
                return result;
            }
            static double VisibleDifference(Color[] a, Color[] b)
            {
                double sum = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    Color x = a[i], y = b[i];
                    sum += Math.Abs(x.a-y.a) + Math.Abs(x.r*x.a-y.r*y.a) +
                        Math.Abs(x.g*x.a-y.g*y.a) + Math.Abs(x.b*x.a-y.b*y.a);
                }
                return sum;
            }
            double worst = 0;
            foreach (string mode in new[] { "Smudge", "Blur", "Paint", "Erase" })
            {
                var endpoint = Probe(mode, 0);
                double scale = VisibleDifference(initial, endpoint);
                double small = VisibleDifference(endpoint, Probe(mode, .0001f)) / scale;
                double percent = VisibleDifference(endpoint, Probe(mode, .01f)) / scale;
                deltas += $" {mode} {small:P3} / {percent:P3}";
                worst = Math.Max(worst, small);
                T.True(percent < .06 && percent >= small, "Gradual change as the amount increases" + deltas);
            }
            T.True(worst < .01, "Change relative to effect at 0.01% / 1% admixture." + deltas);
            var controls = Get(left, "mix");
            foreach (float endpoint in new[] { 0f, 1f })
            {
                Set(controls, "mixing", endpoint);
                var pure = Probe("Smudge", 0);
                Set(controls, "mixing", endpoint == 0 ? .0001f : .9999f);
                double drift = VisibleDifference(pure, Probe("Smudge", 0)) / VisibleDifference(pure, initial);
                Set(controls, "mixing", endpoint == 0 ? .000001f : .999999f);
                double limit = VisibleDifference(pure, Probe("Smudge", 0)) / VisibleDifference(pure, initial);
                deltas += $" Mixing{endpoint} {drift:P3} limit {limit:P3}";
                T.True(drift < .01 && limit < .01, "Smudge transport endpoint" + deltas);
            }
            Set(controls, "sample", BlurBrushSampleMode.AllLayers);
            Set(controls, "mixing", 1f);
            var sampled = Probe("Smudge", 0);
            Set(controls, "mixing", .9999f);
            double sampledDrift = VisibleDifference(sampled, Probe("Smudge", 0)) / VisibleDifference(sampled, initial);
            deltas += $" AllLayers {sampledDrift:P3}";
            T.True(sampledDrift < .01, "Smudge sampling endpoint" + deltas);
            Set(controls, "sample", BlurBrushSampleMode.CurrentLayer);
            Set(controls, "mixing", .25f);
            foreach (string mode in new[] { "Smudge", "Blur" })
            {
                float boundary = mode == "Smudge" ? .4f : .5f;
                var middle = Probe(mode, boundary);
                T.True(VisibleDifference(middle, Probe(mode, boundary - .0001f)) < .01 * VisibleDifference(middle, initial),
                    mode + " continuous at end of reference range");
            }
            var dynamics = Get(left, "dynamics");
            Set(dynamics, "pressure", true);
            Set(Get(dynamics, "pressureFlow"), "enabled", false);
            foreach (string mode in new[] { "Paint", "Erase", "Smudge", "Blur" })
            {
                var toggle = drawer.Q<Toggle>("brushPressure" + mode);
                toggle.value = true;
                var binding = Get(controls, "pressure" + mode);
                T.True((bool)Get(binding, "enabled") && !(bool)Get(Get(Get(right, "mix"), "pressure" + mode), "enabled"),
                    "Per-button " + mode + " pressure response");
                Set(binding, "curve", AnimationCurve.Linear(0, 1, 1, 0));
                var off = Probe(mode, 0, input: 1);
                var on = Probe(mode, 0, input: 0);
                T.True(VisibleDifference(initial, off) < .01 * VisibleDifference(initial, on), mode + " inverted pressure");
                var mixedOff = Probe(mode, .6f, input: 1);
                var mixedOn = Probe(mode, .6f, input: 0);
                T.True(VisibleDifference(initial, mixedOff) > 1 && VisibleDifference(mixedOff, mixedOn) > 1,
                    "Curve controls only its own component in a mix " + mode);
                if (mode == "Smudge" || mode == "Blur")
                {
                    var weak = Probe(mode, .1f, input: 1);
                    double lost = VisibleDifference(weak, Probe(mode, .1f, input: 1, strength: .1f)) / VisibleDifference(initial, weak);
                    deltas += $" {mode} pressure {lost:P2}";
                    T.True(lost < .005, "Pressure-disabled retouch cannot attenuate ink" + deltas);
                }
                toggle.value = false;
            }
            Set(dynamics, "pressure", false);
            drawer.Q<Toggle>("brushReservoir").value = true;
            T.True((bool)Get(controls, "reservoir") && !(bool)Get(Get(right, "mix"), "reservoir"), "Independent reservoir");
            Set(controls, "load", 1f); Set(controls, "depletion", 1f); Set(controls, "refill", 0f);
            var dry = Probe("Paint", 0);
            var longSegment = Probe("Paint", 0, 1);
            T.True(VisibleDifference(dry, longSegment) < .01 * VisibleDifference(initial, dry), "Load resets and follows path length");
            Set(controls, "load", 0f);
            var empty = Probe("Paint", 0);
            T.True(VisibleDifference(initial, empty) < 1 && VisibleDifference(initial, Probe("Paint", .6f)) > 1,
                "Empty reservoir suppresses paint only");
            foreach (string mode in new[] { "Smudge", "Blur" })
            {
                Set(controls, "refill", 0f);
                var zero = Probe(mode, .8f);
                Set(controls, "refill", .01f);
                double jump = VisibleDifference(zero, Probe(mode, .8f)) / VisibleDifference(initial, zero);
                deltas += $" {mode} refill {jump:P2}";
                T.True(jump < .05, "Empty brush refills continuously" + deltas);
            }
            Set(controls, "refill", 1f); Set(controls, "depletion", 0f);
            var build = Probe("Paint", 0);
            double Section(Color[] pixels, int start)
            {
                double delta = 0;
                for (int y = 26; y < 38; y++)
                for (int x = start; x < start + 12; x++)
                    delta += Math.Abs(pixels[x + y*128].g - initial[x + y*128].g);
                return delta;
            }
            T.True(Section(dry, 16) > 2 * Section(dry, 99) && Section(build, 99) > Section(build, 16),
                "Paint can run out or build up along a stroke");
            Set(Get(controls, "pressurePaint"), "enabled", true);
            var storage = typeof(WhimTexWindow).Assembly.GetType("DCFApixels.WhimTex.BrushPresetLibrary", true);
            var preset = Call(storage, "Capture", left);
            var saved = Get(JsonUtility.FromJson(JsonUtility.ToJson(preset), preset.GetType()), "mix");
            T.True((bool)Get(saved, "reservoir") && (float)Get(saved, "refill") == 1 &&
                (bool)Get(Get(saved, "pressurePaint"), "enabled") &&
                ((AnimationCurve)Get(Get(saved, "pressurePaint"), "curve")).Evaluate(0) == 1, "Preset stores ink and curves");
            var restored = Call(left.GetType(), "DecodePreferences", Call(left, "EncodePreferences"));
            var restoredMix = Get(restored, "mix");
            T.True((bool)Get(restoredMix, "reservoir") && (float)Get(restoredMix, "refill") == 1 &&
                (bool)Get(Get(restoredMix, "pressurePaint"), "enabled"), "Brush preferences preserve ink and pressure settings");
            Set(left, "mix", Activator.CreateInstance(controls.GetType(), true));
            Call(window, "SetBrushRecipe", Enum.Parse(recipe.value.GetType(), "Mix"));
            await CheckLibrary(window, cancellation);
            S.CloseWindow(window);
        });
        string reply = job.Read();
        var report = JsonUtility.FromJson<WhimTex.Tests.TestResult>(reply);
        if (comparison != null && report.status == "passed")
        {
            report.message += " | Relative difference at 0.01% / 1%:" + deltas;
            reply = report.ToJson();
            SessionState.SetString("WhimTex.Tests.UnityC." + id, reply.Substring(0, reply.Length - 1) +
                ",\"artifacts\":[{\"name\":\"brush-mix.png\",\"encoding\":\"base64\",\"content\":\"" + comparison + "\"}]}" );
        }
    }
    static async Task CheckLibrary(WhimTexWindow window, System.Threading.CancellationToken cancellation)
    {
        var root = window.rootVisualElement;
        var library = root.Q("brushLibrary");
        var drawer = root.Q("brushDrawerContent");
        var tab = root.Q<Button>("brushLibraryTab");
        var left = Get(window, "paintSettings");
        var right = Get(window, "alternateBrush");
        var before = JsonUtility.ToJson(left);
        T.True(library.resolvedStyle.display == DisplayStyle.None, "Library starts closed");
        PublicInput.Click(drawer.Q<Button>("openBrushLibrary"));
        library.style.width = 240;
        var category = library.Q<DropdownField>("brushLibraryFilter");
        var recipeFilter = library.Q<DropdownField>("brushLibraryType");
        var search = library.Q<UnityEditor.UIElements.ToolbarSearchField>("brushLibrarySearch");
        var list = library.Q<ListView>("brushLibraryList");
        category.value = "Built-in";
        await Task.Delay(150, cancellation);
        T.True(library.resolvedStyle.display != DisplayStyle.None && !((bool)Get(window, "brushesExpanded")), "Preset picker opens a separate drawer");
        T.True(list.itemsSource.Count >= 11 && list.worldBound.height > 48, "Built-in strokes fill the list");
        T.True(category.worldBound.xMax <= recipeFilter.worldBound.xMin + 1 && recipeFilter.worldBound.xMax <= library.worldBound.xMax &&
            recipeFilter.worldBound.yMax <= search.worldBound.yMin + 1 && search.worldBound.width > 150 &&
            search.worldBound.xMax <= library.worldBound.xMax, "Search wraps under both filters on narrow panels");
        foreach (var item in new[] { ("Paint", 6), ("Erase", 2), ("Blur", 1), ("Smudge", 1), ("Mix", 1), ("All Types", 11) })
        {
            recipeFilter.value = item.Item1;
            T.Equal(item.Item2, list.itemsSource.Count, "Exact built-in brush filter " + item.Item1);
        }

        var previewSurface = S.Temporary(RenderTexture.GetTemporary(192, 64, 0, RenderTextureFormat.ARGB32));
        var sampledPreview = S.Temporary(RenderTexture.GetTemporary(192, 64, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
        Color[] PreviewPixels(object preset, float flow, bool? initialWrite = null)
        {
            Set(Get(preset, "dynamics"), "flow", flow);
            var active = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = initialWrite ?? previewSurface.sRGB;
                bool before = GL.sRGBWrite;
                T.True((bool)Call(typeof(BrushPresetAssetEditor), "RenderStroke", preset, previewSurface, false), "GPU preview rendered");
                T.True(RenderTexture.active == active && GL.sRGBWrite == before, "Thumbnail restores caller render state");
                // Sample the thumbnail like the UI. Reading its raw sRGB bytes hides conversion errors.
                GL.sRGBWrite = false;
                Graphics.Blit(previewSurface, sampledPreview);
                return ReadSurface(sampledPreview).GetPixels();
            }
            finally { RenderTexture.active = active; GL.sRGBWrite = srgb; }
        }
        var samples = new System.Collections.Generic.List<string>();
        float maxError = 0;
        foreach (var entry in list.itemsSource)
        {
            string title = (string)Get(entry, "title");
            if (title != "Blur" && title != "Smudge" && title != "Wet Paint") continue;
            var preset = ((Delegate)Get(entry, "create")).DynamicInvoke();
            var background = PreviewPixels(preset, 0);
            var painted = PreviewPixels(preset, 1);
            T.True(Difference(background, painted) > 1, title + " makes a visible mark");
            var otherState = PreviewPixels(preset, 1, false);
            // The first row is outside every dab. Check the centers of all three bands.
            samples.Add($"{title} {painted[8]} / {otherState[8]}");
            var bands = new[] { new Color(.05f, .26f, .39f), new Color(.035f, .043f, .06f), new Color(.85f, .36f, .09f) };
            for (int j = 0; j < bands.Length; j++)
            {
                Color expected = QualitySettings.activeColorSpace == ColorSpace.Linear ? bands[j] : bands[j].gamma;
                int x = 8 + 16 * j;
                for (int c = 0; c < 4; c++)
                {
                    maxError = Mathf.Max(maxError, Mathf.Abs(painted[x][c] - expected[c]));
                    maxError = Mathf.Max(maxError, Mathf.Abs(otherState[x][c] - expected[c]));
                }
            }
            if (title == "Smudge" || title == "Blur")
            {
                Set(Get(preset, "mix"), "paint", .0001f);
                var nearby = PreviewPixels(preset, 1);
                T.True(Difference(painted, nearby) < .02 * Difference(background, painted), title + " preview transition");
                Set(Get(preset, "mix"), "paint", 0f);
            }
            if (title == "Smudge")
            {
                Set(Get(preset, "mix"), "mixing", 1f);
                T.True(Difference(painted, PreviewPixels(preset, 1)) > 1, "Transport changes with mixing");
            }
            T.True(Difference(background, PreviewPixels(preset, 0)) < .01, "No carry leaked between thumbnails");
        }

        T.True(samples.Count == 3 && maxError < .01f, "Unpainted preview bands must retain color regardless of GL.sRGBWrite. " +
            string.Join(", ", samples) + " max error " + maxError);

        // Wait for the first real snapshot before injecting in-memory fixtures.
        await WaitForLibrary(library, cancellation);
        // Exercise the same on-disk header lookup without creating project assets or changing the user's library.
        string prefix = "whimtex-filter-" + Guid.NewGuid().ToString("N");
        var entries = (System.Collections.IList)Get(library, "entries");
        var entryType = entries.GetType().GetGenericArguments()[0];
        void AddPreset(string name, string mix)
        {
            string path = Path.Combine(S.Temp, prefix + name + ".sebrush");
            using (var file = File.Create(path))
            using (var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Compress))
            using (var writer = new BinaryWriter(gzip))
            {
                byte[] json = System.Text.Encoding.UTF8.GetBytes("{\"mix\":" + mix + ",\"dynamics\":{}}");
                writer.Write(0x42525348); writer.Write(2); writer.Write(json.Length); writer.Write(json); writer.Write(0);
            }
            entries.Add(Activator.CreateInstance(entryType, Flags, null, new object[] { path }, null));
        }
        AddPreset("-soft", "{\"paint\":0,\"blur\":0.45}");
        AddPreset("-blend", "{\"paint\":0.3,\"blur\":0.4}");
        AddPreset("-bad", "{");
        search.value = prefix;
        recipeFilter.value = "Blur";
        category.value = "Project";
        for (int i = 0; i < 40 && list.itemsSource.Count == 0; i++) await Task.Delay(50, cancellation);
        T.Equal(1, list.itemsSource.Count, "On-disk presets filtered by saved recipe");
        T.Equal(prefix + "-soft", (string)Get(list.itemsSource[0], "title"), "Mixed brush excluded from pure Blur");
        recipeFilter.value = "Mix";
        T.Equal(1, list.itemsSource.Count, "Saved mixed brush found");
        T.Equal(prefix + "-blend", (string)Get(list.itemsSource[0], "title"), "Mixed brush identified by its settings");
        recipeFilter.value = "All Types";
        T.Equal(3, list.itemsSource.Count, "Unreadable files remain visible with no type filter");

        // Model project and user paths on the temporary presets, without creating or importing Unity assets.
        var originals = new object[entries.Count];
        entries.CopyTo(originals, 0);
        var softFile = originals[originals.Length - 3];
        var blendFile = originals[originals.Length - 2];
        entries.Clear();
        entries.Add(softFile);
        entries.Add(blendFile);
        var art = "Project/Assets/" + prefix;
        Set(softFile, "folder", art + "/Ink/Fine");
        Set(blendFile, "folder", art + "/Ink wash");
        search.value = "";
        var up = library.Q<Button>("brushFolderUp");
        async Task Enter(string folder, int count)
        {
            await Task.Delay(100, cancellation);
            var first = list.GetRootElementForIndex(0).Q<Button>("openBrushFolder");
            T.True(first != null && first.Q<Label>().text == folder && (int)Get(list.itemsSource[0], "count") == count,
                "Folder with filtered descendant count: " + folder);
            T.True(first.Q<Image>().resolvedStyle.display == DisplayStyle.None &&
                first.parent.Q("favoriteBrush").resolvedStyle.display == DisplayStyle.None &&
                first.parent.Q("brushRowMenu").resolvedStyle.display == DisplayStyle.Flex, "Folder has a menu without stroke or favorite controls");
            PublicInput.Click(first);
        }
        await Enter(prefix, 2);
        T.Equal(2, list.itemsSource.Count, "Sibling folders with a common name prefix stay separate");
        recipeFilter.value = "Blur";
        T.Equal(1, list.itemsSource.Count, "Type filter hides folders with no matches");
        await Enter("Ink", 1);
        await Enter("Fine", 1);
        await Task.Delay(100, cancellation);
        var trail = library.Q("brushFolderPath");
        var current = trail.Q<Label>("brushCurrentFolder");
        T.True(list.itemsSource.Count == 1 && list.itemsSource[0] == softFile && current.text == "Fine" &&
            (string)current.userData == art + "/Ink/Fine" && current.worldBound.xMax <= library.worldBound.xMax &&
            current.worldBound.width > 0, "Three levels open to the file with a narrow path bar");
        T.Equal(Path.GetFullPath(Path.Combine(Application.dataPath, prefix, "Ink", "Fine")),
            Path.GetFullPath((string)Call(library, "SaveDirectory", false)), "Save As starts in the current project folder");
        recipeFilter.value = "All Types";
        search.value = "Ink wash";
        T.True(list.itemsSource.Count == 1 && list.itemsSource[0] == blendFile, "Search can reach a sibling folder");
        search.value = "";
        T.True(list.itemsSource.Count == 1 && list.itemsSource[0] == softFile, "Clearing search returns to the open folder");
        PublicInput.Click(up);
        T.Equal(art + "/Ink", (string)Get(library, "currentFolder"), "Back moves up one level");
        var oldPreset = Get(right, "Preset");
        Set(right, "Preset", Get(blendFile, "id"));
        PublicInput.Click(library.Q<Button>("brushRMB"));
        T.True(list.itemsSource.Count == 1 && list.itemsSource[0] == blendFile &&
            (string)Get(library, "currentFolder") == art + "/Ink wash", "Slot link enters the assigned folder");
        Set(right, "Preset", oldPreset);
        Set(softFile, "folder", "User/" + prefix + "/Ink");
        category.value = "User";
        await Enter(prefix, 1);
        T.True(Call(library, "SaveDirectory", false) != null && Call(library, "SaveDirectory", true) == null,
            "User subfolder is used only for user saves");
        // Scroll two separate levels of a virtualized list with the same filter.
        string path = "User/" + prefix;
        string inner = path + "/Set05";
        void AddFolder(string parent, string name)
        {
            entries.Add(Activator.CreateInstance(entryType, Flags, null, new object[] { parent + "/" + name, name }, null));
        }
        for (int i = 0; i < 12; ++i)
        {
            AddFolder(path, "Set" + i.ToString("00"));
            AddFolder(inner, "Inside" + i.ToString("00"));
        }
        AddFolder(inner + "/Inside04/First/Second/Third", "Leaf");
        var foldersView = list.Q<ScrollView>();
        list.style.height = 150;
        list.style.flexGrow = 0;
        Call(library, "Filter");
        await Task.Delay(150, cancellation);
        foldersView.scrollOffset = new Vector2(0, 250);
        await Task.Delay(150, cancellation);
        Button FolderAt(int index) => list.GetRootElementForIndex(index).Q<Button>("openBrushFolder");
        T.Equal("Set05", FolderAt(6).Q<Label>().text, "Virtualized destination is visible");
        PublicInput.Click(FolderAt(6));
        await Task.Delay(150, cancellation);
        foldersView.scrollOffset = new Vector2(0, 116);
        await Task.Delay(120, cancellation);
        var back = new PublicInput.Pointer { button = 3, pressedButtons = 8, position = foldersView.worldBound.center };
        using (var evt = PointerDownEvent.GetPooled(back)) { evt.target = list; list.SendEvent(evt); }
        back.pressedButtons = 0;
        using (var evt = PointerUpEvent.GetPooled(back)) { evt.target = list; list.SendEvent(evt); }
        T.Equal(path, (string)Get(library, "currentFolder"), "Side button goes up one level");
        async Task CheckReturn(string folder, float offset)
        {
            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(20, cancellation);
                var frame = list.Q("brushLocator");
                if (frame == null || !(frame.resolvedStyle.opacity > 0 && frame.resolvedStyle.borderTopWidth > 0)) continue;
                var button = frame.parent.Q<Button>("openBrushFolder");
                if (button == null || button.Q<Label>().text != folder) continue;
                T.True(Mathf.Abs(foldersView.scrollOffset.y - offset) < 1.5f,
                    $"Folder {folder} restored scroll {offset}, actual {foldersView.scrollOffset.y}");
                return;
            }
            throw new Exception("Missing return highlight on " + folder);
        }
        await CheckReturn("Set05", 250);
        PublicInput.Click(FolderAt(6));
        await Task.Delay(160, cancellation);
        T.True(Mathf.Abs(foldersView.scrollOffset.y - 116) < 1.5f, $"Child keeps independent scroll {foldersView.scrollOffset.y}");
        search.value = "unmatched-folder-query";
        search.value = "";
        await Task.Delay(150, cancellation);
        T.True(Mathf.Abs(foldersView.scrollOffset.y - 116) < 1.5f, "Search leaves the folder position intact");
        PublicInput.Click(FolderAt(4));
        await Task.Delay(120, cancellation);
        var ancestor = trail.Query<Button>("brushFolderLink").ToList().Find(b => (string)b.userData == path);
        T.True(ancestor != null && ancestor.worldBound.width > 0, "Intermediate ancestor is clickable");
        PublicInput.Click(ancestor);
        await CheckReturn("Set05", 250);
        Call(library, "OpenFolder", inner + "/Inside04/First/Second/Third", false);
        await Task.Delay(150, cancellation);
        T.True(trail.Q<Button>("brushFolderMore") != null && trail.Q<Label>("brushCurrentFolder").worldBound.xMax <=
            library.worldBound.xMax, "Long narrow paths have an overflow menu and visible leaf");
        PublicInput.Click(trail.Q<Button>("brushFolderLink"));
        T.True(Get(library, "currentFolder") == null, "Root crumb jumps directly to source root");
        await CheckReturn(prefix, 0);
        list.style.height = StyleKeyword.Null;
        list.style.flexGrow = StyleKeyword.Null;
        T.Equal(before, JsonUtility.ToJson(left), "Folder navigation never loads a brush");
        entries.Clear();
        foreach (var original in originals) entries.Add(original);
        category.value = "Built-in";
        search.value = "  wEt paInt  ";
        await Task.Delay(100, cancellation);
        T.Equal(1, list.itemsSource.Count, "Search trims text and ignores case");
        Button Pick() => list.Q<Button>("chooseBrush");
        var pick = Pick();
        var star = list.Q<Button>("favoriteBrush");
        void CheckStarCenter(Button favorite)
        {
            var icon = favorite.Q(className: "whimtex-tool-icon").worldBound;
            var target = favorite.worldBound;
            var row = favorite.parent.worldBound;
            T.True(icon.width > 0 && icon.height > 0 && target.Contains(icon.center), "Star is inside the click target");
            T.True(Mathf.Abs(icon.center.x - target.center.x) <= 1 && Mathf.Abs(icon.center.y - row.center.y) <= 1,
                $"Star centered horizontally in button and vertically in row. Icon {icon}, button {target}, row {row}");
        }
        CheckStarCenter(star);
        var label = pick.Q<Label>();
        T.True(label.text == "Wet Paint" && label.worldBound.width >= label.MeasureTextSize(label.text, 0,
            VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, "Narrow preset name is readable");
        T.True(star.worldBound.xMax <= library.worldBound.xMax && pick.worldBound.xMax <= star.worldBound.xMin + 1, "Favorite target stays in row");
        var image = pick.Q<Image>();
        for (int i = 0; i < 30 && image.image == null; i++) await Task.Delay(50, cancellation);
        T.True(image.image is RenderTexture rt && rt.IsCreated(), "Stroke preview rendered on GPU");
        if (!star.ClassListContains("whimtex-brush-library-star--on")) PublicInput.Click(star);
        category.value = "Favorites";
        T.Equal(1, list.itemsSource.Count, "Favorite filter combines with search");
        recipeFilter.value = "Paint";
        T.Equal(0, list.itemsSource.Count, "Favorite also respects action filter");
        recipeFilter.value = "Mix";
        T.Equal(1, list.itemsSource.Count, "Favorites, action and search combine");
        T.Equal(before, JsonUtility.ToJson(left), "Browsing and starring preserve brush state");
        void Assign(Button target, int button)
        {
            var input = new Event { button = button, mousePosition = target.worldBound.center, clickCount = 1, type = EventType.MouseDown };
            using (var down = PointerDownEvent.GetPooled(input)) { down.target = target; target.SendEvent(down); }
            input.type = EventType.MouseUp;
            using (var up = PointerUpEvent.GetPooled(input)) { up.target = target; target.SendEvent(up); }
        }
        await Task.Delay(100, cancellation);
        pick = Pick();
        Assign(pick, 1);
        T.Equal("Built-in/Wet Paint", (string)Get(right, "Preset"), "Preset assigned to right slot");
        T.Equal(before, JsonUtility.ToJson(left), "RMB choice leaves LMB untouched");
        var goLeft = library.Q<Button>("brushLMB");
        var goRight = library.Q<Button>("brushRMB");
        T.Equal("Wet Paint", goRight.Q<Label>().text, "Library shows the assigned preset on the correct slot");
        T.True(library.Q("editBrush") == null && pick.parent.Q<Button>("brushRowMenu") != null, "Edit belongs to the preset row");
        T.True(pick.parent.ClassListContains("whimtex-brush-library-row--selected"), "Selected brush highlighted");
        var rightMix = Get(right, "mix");
        Assign(pick, 0);
        T.Equal("Built-in/Wet Paint", (string)Get(left, "Preset"), "Left click assigns LMB even while editing RMB");
        T.True(Get(right, "mix") == rightMix, "Left click preserves the right brush instance");
        await Task.Delay(100, cancellation);
        CheckStarCenter(list.Q<Button>("favoriteBrush"));
        bool ShowsButtons(Button choice, bool leftOn, bool rightOn)
        {
            var icon = choice.Q("brushAssignment");
            return (bool)Get(icon, "left") == leftOn && (bool)Get(icon, "right") == rightOn &&
                icon.resolvedStyle.display == (leftOn || rightOn ? DisplayStyle.Flex : DisplayStyle.None);
        }
        var mouse = pick.Q("brushAssignment").worldBound;
        star = pick.parent.Q<Button>("favoriteBrush");
        T.True(ShowsButtons(pick, true, true) && mouse.width > 0 && mouse.xMin >= pick.Q<Label>().worldBound.xMax - 1 &&
            mouse.xMax <= star.worldBound.xMin && Mathf.Abs(mouse.center.y - star.worldBound.center.y) <= 1,
            "Both assignments share one mouse to the right of the name before the centered star");
        T.True(goLeft.resolvedStyle.backgroundColor != goRight.resolvedStyle.backgroundColor &&
            goLeft.ClassListContains("whimtex-channel-button--enabled") && goRight.ClassListContains("whimtex-channel-button--enabled") &&
            goRight.Q<Label>().worldBound.xMax <= goRight.worldBound.xMax, "Narrow library keeps both links lit with distinct colors");
        T.True(Get(left, "dynamics") != Get(right, "dynamics") && Get(left, "mix") != Get(right, "mix"), "Two slots have independent preset instances");
        PublicInput.Click(list.Q<Button>("favoriteBrush"));
        T.Equal(0, list.itemsSource.Count, "Removing a favorite updates the list");
        PublicInput.Click(goRight);
        T.True(category.value == "All" && recipeFilter.value == "Mix" && search.value.Trim() == "wEt paInt",
            "Only the incompatible favorite filter is removed");
        category.value = "Recent";
        T.Equal(1, list.itemsSource.Count, "Recent brushes are unique and respect type");
        recipeFilter.value = "All Types";
        search.value = "unknown-no-brush-170923";
        T.Equal(0, list.itemsSource.Count, "Search can have no results");
        category.value = "Built-in";
        library.style.width = StyleKeyword.Null;
        search.value = "Round";
        await Task.Delay(100, cancellation);
        T.True(recipeFilter.worldBound.xMax <= search.worldBound.xMin + 1 && search.worldBound.width > 60 &&
            search.worldBound.xMax <= library.worldBound.xMax, "Standard panel keeps filters and search on one row");
        list.style.flexGrow = 0;
        list.style.height = 150;
        await Task.Delay(100, cancellation);
        var scroll = list.Q<ScrollView>();
        async Task<VisualElement> FindFrame(Button button, string name, bool orange)
        {
            PublicInput.Click(button);
            // Wait for layout and the new USS color. A reused frame may still report its previous style.
            var color = Color.clear;
            for (int i = 0; i < 30; i++)
            {
                await Task.Delay(1, cancellation);
                var frame = list.Q("brushLocator");
                if (frame == null || !(frame.worldBound.width > 0 && frame.resolvedStyle.borderTopWidth > 0 &&
                    frame.resolvedStyle.opacity > 0)) continue;
                color = frame.resolvedStyle.borderTopColor;
                if (orange ? color.r <= color.b : color.b <= color.r) continue;
                T.Equal(name, frame.parent.Q<Button>("chooseBrush").Q<Label>().text, "Frame follows the located preset");
                return frame;
            }
            throw new Exception($"Missing {(orange ? "orange" : "blue")} frame on {name}. Color {color}, scroll {scroll.scrollOffset}");
        }
        var flash = await FindFrame(goRight, "Wet Paint", true);
        T.True(category.value == "Built-in" && string.IsNullOrEmpty(search.value) && scroll.scrollOffset.y > 0 &&
            Mathf.Abs(flash.worldBound.center.y - scroll.contentViewport.worldBound.center.y) <= 2,
            $"Offscreen shared preset centered after search clears. Frame {flash.worldBound}, viewport {scroll.contentViewport.worldBound}");
        await FindFrame(goLeft, "Wet Paint", false);
        await Task.Delay(1050, cancellation);
        for (int i = 0; i < 15 && list.Q("brushLocator") != null; i++) await Task.Delay(50, cancellation);
        T.True(list.Q("brushLocator") == null && scroll.scrollOffset.y > 0, "Temporary frame clears without moving the list");
        search.value = "Round";
        await Task.Delay(100, cancellation);
        var hard = list.GetRootElementForIndex(0).Q<Button>("chooseBrush");
        var soft = list.GetRootElementForIndex(1).Q<Button>("chooseBrush");
        Assign(soft, 1);
        Assign(hard, 0);
        for (int i = 0; i < 30; ++i)
        {
            await Task.Delay(50, cancellation);
            if (ShowsButtons(hard, true, false) && ShowsButtons(soft, false, true) &&
                hard.parent.resolvedStyle.backgroundColor != soft.parent.resolvedStyle.backgroundColor) break;
        }
        CheckStarCenter(hard.parent.Q<Button>("favoriteBrush"));
        CheckStarCenter(soft.parent.Q<Button>("favoriteBrush"));
        T.Equal("Built-in/Hard Round", (string)Get(left, "Preset"), "Left click loads hard round");
        T.Equal("Built-in/Soft Round", (string)Get(right, "Preset"), "Right click loads soft round");
        T.True(hard.parent.ClassListContains("whimtex-brush-library-row--selected") &&
            soft.parent.ClassListContains("whimtex-brush-library-row--selected") &&
            hard.parent.resolvedStyle.backgroundColor != soft.parent.resolvedStyle.backgroundColor, "Both assigned strokes highlighted independently");
        T.True(ShowsButtons(hard, true, false) && ShowsButtons(soft, false, true),
            "Recycled rows show only their assigned slot");
        Set(right, "brushSize", 17f);
        recipeFilter.value = "Erase";
        await FindFrame(goRight, "Soft Round", true);
        T.True(recipeFilter.value == "All Types" && category.value == "Built-in" && search.value == "Round",
            "Only the incompatible type filter is removed");
        T.True(Get(window, "paintSettings") == left && (float)Get(right, "brushSize") == 17f,
            "Finding a preset preserves the editing slot and its unsaved adjustments");
        soft = list.GetRootElementForIndex(1).Q<Button>("chooseBrush");
        PublicInput.Click(soft);
        T.Equal("Built-in/Soft Round", (string)Get(left, "Preset"), "Keyboard activation uses the editing slot");
        var sample = soft.Q<Image>().image;
        Call(library, "EditBrush", list.itemsSource[1], true);
        T.True(Get(window, "paintSettings") == right && (float)Get(right, "brushSize") == 17f,
            "Row edit opens the requested slot without reloading the preset");
        T.True((bool)Get(window, "brushesExpanded") && !(bool)Get(window, "brushLibraryExpanded"), "Edit opens settings");
        T.True(soft.Q<Image>().image == null && list.itemsSource.Count == 0, "Closed rows no longer hold images");
        if (!ReferenceEquals(sample, null)) T.True(sample != null, "Drawer keeps the cached texture alive");
        PublicInput.Click(tab);
        T.True((bool)Get(window, "brushLibraryExpanded"), "Right rail reopens the library");
        category.value = "Recent";
        T.True(list.itemsSource.Count == 2 && (string)Get(list.itemsSource[1], "title") == "Hard Round", "Recent starts in selection order");
        Call(library, "Activate", list.itemsSource[1], false);
        T.Equal("Hard Round", (string)Get(list.itemsSource[0], "title"), "Recent updates immediately without changing filters");
        PublicInput.Click(tab);
        T.True(!(bool)Get(window, "brushLibraryExpanded"), "Right rail closes the library");
    }

    static async Task WaitForLibrary(VisualElement library, System.Threading.CancellationToken cancellation,
        Func<bool> ready = null, string message = "Catalog settled")
    {
        for (int i = 0; i < 100; ++i)
        {
            await Task.Delay(50, cancellation);
            if (Get(library, "scanning") == null && Get(Get(library, "watch"), "pending") == null &&
                (ready == null || ready())) return;
        }
        throw new Exception(message);
    }

    static async Task CheckFolderEditing(WhimTexWindow window, VisualElement library, System.Threading.CancellationToken cancellation)
    {
        var list = library.Q<ListView>("brushLibraryList");
        var category = library.Q<DropdownField>("brushLibraryFilter");
        var up = library.Q<Button>("brushFolderUp");
        library.Q<UnityEditor.UIElements.ToolbarSearchField>("brushLibrarySearch").value = "";
        category.value = "Built-in";
        var hard = list.itemsSource[0];
        string temp = Path.GetFullPath(Path.Combine(S.Temp, "library-" + Guid.NewGuid().ToString("N")));
        string root = Path.Combine(temp, "Brushes");
        void InLibrary(Action work) => WithBrushLibrary(temp, work);
        var addFolder = library.Q<Button>("newBrushFolder");
        DropdownMenuAction RightClick(Vector2 point)
        {
            var target = library.panel.Pick(point);
            DropdownMenuAction action = null;
            void Capture(ContextualMenuPopulateEvent evt)
            {
                action = evt.menu.MenuItems().Find(item => item is DropdownMenuAction a && a.name == "New Folder") as DropdownMenuAction;
                evt.menu.MenuItems().Clear();
                evt.StopImmediatePropagation();
            }
            library.RegisterCallback<ContextualMenuPopulateEvent>(Capture);
            try
            {
                var data = new PublicInput.Pointer { button = 1, pressedButtons = 2, position = point };
                using (var evt = PointerDownEvent.GetPooled(data)) { evt.target = target; target.SendEvent(evt); }
                data.pressedButtons = 0;
                using (var evt = PointerUpEvent.GetPooled(data)) { evt.target = target; target.SendEvent(evt); }
            }
            finally { library.UnregisterCallback<ContextualMenuPopulateEvent>(Capture); }
            return action;
        }
        async Task<TextField> BeginFolder(string expected, bool viaMenu = false)
        {
            if (viaMenu)
            {
                await Task.Delay(120, cancellation);
                var action = RightClick(library.Q(className: "whimtex-brush-library-empty").worldBound.center);
                T.True(action != null, "Empty folder message offers New Folder");
                InLibrary(() => action.Execute());
            }
            else InLibrary(() => PublicInput.Click(addFolder));
            string current = (string)Get(library, "currentFolder") ?? "User";
            string path = Path.Combine(root, current.Substring(4).TrimStart('/'), expected);
            T.True(Directory.Exists(path), "Folder already exists before editing: " + path);
            return await WaitForName(expected, true);
        }
        async Task<TextField> WaitForName(string expected, bool folder)
        {
            for (int i = 0; i < 45; ++i)
            {
                await Task.Delay(25, cancellation);
                var field = list.Q<TextField>("brushItemName");
                if (field == null || !(field.worldBound.width > 0) ||
                    Mathf.Abs(field.cursorIndex - field.selectIndex) != expected.Length) continue;
                T.Equal(expected, field.value, "Available name selected for editing");
                var button = field.GetFirstAncestorOfType<Button>();
                T.True(button?.name == (folder ? "openBrushFolder" : "chooseBrush") && field.worldBound.width > 30 &&
                    field.worldBound.xMax <= button.worldBound.xMax + 1 && field.worldBound.xMin >= button.worldBound.xMin - 1 &&
                    field.parent.Q<Label>().resolvedStyle.display == DisplayStyle.None,
                    "Inline editor replaces just the title and fits the narrow row");
                return field;
            }
            var input = (TextField)Get(library, "itemName");
            throw new Exception($"Inline name not selected for {expected}: '{input.value}' attached={input.panel != null}, " +
                $"selection={input.cursorIndex}/{input.selectIndex}, focus={input.focusController?.focusedElement}, " +
                $"pending={Get(library, "renameOnReveal")}, scroll={list.Q<ScrollView>().scrollOffset.y}, bounds={input.worldBound}");
        }
        void Finish(TextField field, string name, KeyCode key = KeyCode.Return)
        {
            InLibrary(() =>
            {
                field.value = name;
                using var evt = KeyDownEvent.GetPooled('\0', key, EventModifiers.None);
                evt.target = field;
                field.SendEvent(evt);
            });
        }
        async Task Create(string name, bool viaMenu = false)
        {
            var field = await BeginFolder("New Folder", viaMenu);
            Finish(field, name);
            T.True(field.parent == null, "Enter closes the inline editor");
            await Task.Delay(120, cancellation);
        }
        Event BeginDrag(Button from, Button to)
        {
            var input = new Event { button = 0, mousePosition = from.worldBound.center, clickCount = 1, type = EventType.MouseDown };
            using (var down = PointerDownEvent.GetPooled(input)) { down.target = from; from.SendEvent(down); }
            input.mousePosition = to.worldBound.center;
            input.type = EventType.MouseDrag;
            using (var move = PointerMoveEvent.GetPooled(input)) { move.target = library; library.SendEvent(move); }
            return input;
        }
        void ReleaseDrag(Event input)
        {
            input.type = EventType.MouseUp;
            using var release = PointerUpEvent.GetPooled(input);
            release.target = library;
            library.SendEvent(release);
        }
        void Drag(Button from, Button to, bool cancel = false)
        {
            var input = BeginDrag(from, to);
            bool lit = to.ClassListContains("whimtex-brush-drop") || to.parent.ClassListContains("whimtex-brush-drop");
            if (cancel)
            {
                using var key = KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None);
                key.target = from;
                from.SendEvent(key);
            }
            ReleaseDrag(input);
            T.True(lit && library.Q(className: "whimtex-brush-drop") == null, "Destination lit only during drag");
        }
        Button Folder(int index) => list.GetRootElementForIndex(index).Q<Button>("openBrushFolder");
        library.style.width = 240;
        // Leave empty space below the single row for the context menu test.
        list.style.flexGrow = 0;
        list.style.height = 150;
        category.value = "User";
        InLibrary(() => Call(library, "Reload"));
        await Create("Pens");
        var save = library.Q<Button>("saveBrushPreset");
        var icon = addFolder.Q(className: "whimtex-layer-action-icon");
        T.True(addFolder.parent == save.parent && string.IsNullOrEmpty(addFolder.text) && icon.worldBound.width > 0 &&
            addFolder.worldBound.Contains(icon.worldBound.center) && addFolder.worldBound.xMax <= save.worldBound.xMin &&
            Mathf.Abs(addFolder.worldBound.center.y - save.worldBound.center.y) <= 1, "Folder icon precedes Save As in the narrow footer");
        var viewport = list.Q<ScrollView>().contentViewport;
        await WaitForLibrary(library, cancellation);
        T.True(RightClick(viewport.worldBound.center) != null,
            $"Space below the first row offers New Folder: {viewport.worldBound}, {library.panel.Pick(viewport.worldBound.center)}, items: {list.itemsSource.Count}");
        string pens = Path.Combine(root, "Pens");
        T.True(Directory.Exists(pens) && list.itemsSource.Count == 1 && Folder(0) != null, "Empty new folder is immediately available");
        InLibrary(() => Call(library, "Reload"));
        await Task.Delay(120, cancellation);
        PublicInput.Click(Folder(0));
        await Create("Ink", viaMenu: true);
        InLibrary(() => Call(library, "Drop", hard, "User/Pens"));
        string source = Path.Combine(pens, "Hard Round.sebrush");
        string moved = Path.Combine(pens, "Ink", "Hard Round.sebrush");
        T.True(File.Exists(source), "A built-in can be copied into the library");
        byte[] data = File.ReadAllBytes(source);
        var storage = typeof(WhimTexWindow).Assembly.GetType("DCFApixels.WhimTex.BrushPresetLibrary", true);
        var detached = Activator.CreateInstance(Get(window, "paintSettings").GetType(), true);
        var snapshot = Call(storage, "Capture", detached);
        Set(Get(detached, "mix"), "paint", .32f);
        T.Near(1, (float)Get(Get(snapshot, "mix"), "paint"), 0, "Captured mix is independent of later edits");
        Set(detached, "clipboardTipId", "unavailable");
        InLibrary(() =>
        {
            bool blocked = false;
            try { Call(storage, "Save", source, detached, true); }
            catch (TargetInvocationException ex) when (ex.InnerException is IOException) { blocked = true; }
            T.True(blocked && !File.Exists(source + ".bak") && Convert.ToBase64String(data) == Convert.ToBase64String(File.ReadAllBytes(source)),
                "Missing clipboard tip cannot overwrite a preset");
        });
        var history = Get(window, "brushHistory");
        var favorites = (System.Collections.IList)Get(history, "favorites");
        var recent = (System.Collections.IList)Get(history, "recent");
        favorites.Add(source);
        recent.Add(source);
        var brush = Call(window, "BrushForButton", 0);
        Set(brush, "Preset", source);
        Set(brush, "brushTipPresetPath", source);
        Set(brush, "PresetSnapshot", "saved-data\n" + source);
        float size = (float)Get(brush, "brushSize");
        Texture UserThumbnail(int i) => list.GetRootElementForIndex(i)?.Q<Button>("chooseBrush")?.Q<Image>()?.image;
        await WaitForLibrary(library, cancellation, () => UserThumbnail(1) != null, "User thumbnail before drag");
        var userImage = UserThumbnail(1);
        InLibrary(() => Drag(list.GetRootElementForIndex(1).Q<Button>("chooseBrush"), Folder(0), true));
        T.True(File.Exists(source) && !File.Exists(moved) && (float)Get(brush, "brushSize") == size, "Escape cancels the drag without loading or moving anything");
        InLibrary(() => Drag(list.GetRootElementForIndex(1).Q<Button>("chooseBrush"), Folder(0)));
        T.True(!File.Exists(source) && File.Exists(moved) && Convert.ToBase64String(data) == Convert.ToBase64String(File.ReadAllBytes(moved)),
            "Moving a preset preserves its exact bytes");
        T.True((string)Get(brush, "Preset") == moved && (string)Get(brush, "brushTipPresetPath") == moved &&
            (string)Get(brush, "PresetSnapshot") == "saved-data\n" + moved && favorites.Contains(moved) && recent.Contains(moved) &&
            (float)Get(brush, "brushSize") == size, "Move preserves slot, history, saved state and unsaved adjustments");
        await Task.Delay(120, cancellation);
        PublicInput.Click(Folder(0));
        await Task.Delay(120, cancellation);
        T.True(userImage != null && userImage == UserThumbnail(0), "Dragging to another folder retains the texture");
        InLibrary(() => Drag(list.GetRootElementForIndex(0).Q<Button>("chooseBrush"), up));
        T.True(File.Exists(source) && !File.Exists(moved) && favorites.Contains(source), "Parent bar accepts a drop");
        T.Equal("User/Pens/Ink", (string)Get(library, "currentFolder"), "Dropping onto the parent keeps the empty folder open");
        PublicInput.Click(up);
        PublicInput.Click(up);
        await Create("Other");
        T.True((string)Get(list.itemsSource[0], "title") == "Other" && (string)Get(list.itemsSource[1], "title") == "Pens",
            "Folders ready to move");
        InLibrary(() => Drag(Folder(1), Folder(0)));
        string nested = Path.Combine(root, "Other", "Pens", "Hard Round.sebrush");
        T.True(!Directory.Exists(pens) && File.Exists(nested) && recent.Contains(nested) && favorites.Contains(nested),
            "Moving a brush folder remaps every descendant");
        InLibrary(() =>
        {
            bool rejected = false;
            try { Call(library, "Drop", hard, "User/Other/Pens"); }
            catch (TargetInvocationException e) when (e.InnerException is IOException) { rejected = true; }
            T.True(rejected && Convert.ToBase64String(data) == Convert.ToBase64String(File.ReadAllBytes(nested)), "No overwrite on collision");
            var other = list.itemsSource[0];
            Call(library, "Drop", other, "User/Other/Pens");
            T.True(File.Exists(nested), "A folder cannot move inside itself");
            string extra = Path.Combine(root, "Other", "notes.txt");
            File.WriteAllText(extra, "preserve");
            Directory.CreateDirectory(Path.Combine(root, "Third"));
            rejected = false;
            try { Call(library, "Drop", other, "User/Third"); }
            catch (TargetInvocationException e) when (e.InnerException is IOException) { rejected = true; }
            T.True(rejected && File.Exists(nested) && File.ReadAllText(extra) == "preserve", "A folder containing other files cannot be moved");
            Call(library, "Drop", hard, "User");
        });
        await Task.Delay(170, cancellation);
        var fromRoot = list.GetRootElementForIndex(list.itemsSource.Count - 1).Q<Button>("chooseBrush");
        double began = EditorApplication.timeSinceStartup;
        var hold = BeginDrag(fromRoot, Folder(0));
        async Task WaitForFolder(string expected)
        {
            for (int i = 0; i < 45 && (string)Get(library, "currentFolder") != expected; ++i) await Task.Delay(60, cancellation);
            T.Equal(expected, (string)Get(library, "currentFolder"), "Drag opens the hovered folder");
            T.True(EditorApplication.timeSinceStartup - began >= .59, "Drag waits for deliberate hover");
        }
        try
        {
            await WaitForFolder("User/Other");
            await Task.Delay(720, cancellation);
            T.Equal("User/Other", (string)Get(library, "currentFolder"), "A stationary pointer cannot descend another level");
            for (int i = 0; i < 2; i++)
            {
                var next = Folder(0);
                hold.mousePosition = next.worldBound.center + new Vector2(i == 0 ? 30 : -30, 0);
                began = EditorApplication.timeSinceStartup;
                using (var move = PointerMoveEvent.GetPooled(hold)) { move.target = library; library.SendEvent(move); }
                await WaitForFolder(i == 0 ? "User/Other/Pens" : "User/Other/Pens/Ink");
                await Task.Delay(130, cancellation);
            }
            T.True(File.Exists(Path.Combine(root, "Hard Round.sebrush")), "Hover only navigates, without moving files");
            InLibrary(() => ReleaseDrag(hold));
            T.True(!File.Exists(Path.Combine(root, "Hard Round.sebrush")) &&
                File.Exists(Path.Combine(root, "Other", "Pens", "Ink", "Hard Round.sebrush")),
                "Releasing in the opened folder completes the drop");
        }
        finally { Call(library, "CancelDrag"); }
        string ink = Path.Combine(root, "Other", "Pens", "Ink");
        var first = await BeginFolder("New Folder");
        InLibrary(() => addFolder.Focus());
        T.True(first.parent == null && Directory.Exists(Path.Combine(ink, "New Folder")), "Blur keeps the suggested name");
        var second = await BeginFolder("New Folder (2)");
        Finish(second, "Abandoned", KeyCode.Escape);
        T.True(second.parent == null && Directory.Exists(Path.Combine(ink, "New Folder (2)")) &&
            !Directory.Exists(Path.Combine(ink, "Abandoned")), "Escape discards only the draft name");
        var third = await BeginFolder("New Folder (3)");
        Finish(third, "New Folder");
        T.True(third.parent != null && Directory.Exists(Path.Combine(ink, "New Folder (3)")),
            "Duplicate name keeps the new folder editable");
        Finish(third, "../Invalid");
        T.True(third.parent != null && !Directory.Exists(Path.Combine(root, "Other", "Pens", "Invalid")),
            "A name cannot escape the current folder");
        InLibrary(() => { third.value = "Markers"; addFolder.Focus(); });
        T.True(third.parent == null && Directory.Exists(Path.Combine(ink, "Markers")) &&
            !Directory.Exists(Path.Combine(ink, "New Folder (3)")), "Blur applies the edited name");
        var reused = await BeginFolder("New Folder (3)");
        Finish(reused, "   ");
        InLibrary(() => Call(library, "Reload"));
        T.True(Directory.Exists(Path.Combine(ink, "New Folder (3)")) && list.itemsSource.Count == 5,
            "A blank name keeps the default and all new folders survive a refresh");
        string occupied = Path.Combine(ink, "New Folder (4)");
        File.WriteAllText(occupied, "keep");
        var nextFree = await BeginFolder("New Folder (5)");
        T.True(viewport.worldBound.Contains(nextFree.worldBound.center) && File.ReadAllText(occupied) == "keep",
            "Scroll to the new row and skip file collisions");
        Finish(nextFree, nextFree.value);
        T.True(nextFree.parent == null && Directory.Exists(Path.Combine(ink, "New Folder (5)")),
            "Enter accepts the suggested name unchanged");

        object Find(string name)
        {
            foreach (var e in list.itemsSource) if ((string)Get(e, "title") == name) return e;
            throw new Exception("Missing library item " + name);
        }
        async Task Rename(string before, string after)
        {
            var entry = Find(before);
            Call(library, "BeginRename", entry);
            Finish(await WaitForName(before, Get(entry, "id") == null), after);
            await Task.Delay(100, cancellation);
        }
        await Rename("Markers", "Samples");
        string samples = Path.Combine(ink, "Samples");
        T.True(Directory.Exists(samples) && !Directory.Exists(Path.Combine(ink, "Markers")), "Existing folder renamed");
        InLibrary(() =>
        {
            var folder = Find("Samples");
            T.Equal(4, ((GenericMenu)Call(library, "ItemMenu", folder)).GetItemCount(), "Folder has rename, explorer and delete actions");
            T.Equal(samples, (string)Call(library, "ItemPath", folder), "Explorer targets the folder itself");
            Call(library, "Drop", hard, "User/Other/Pens/Ink/Samples");
        });
        Call(library, "OpenFolder", "User/Other/Pens/Ink/Samples", false);
        await Task.Delay(120, cancellation);
        string original = Path.Combine(samples, "Hard Round.sebrush");
        string renamed = Path.Combine(samples, "Ink Line.sebrush");
        byte[] saved = File.ReadAllBytes(original);
        var otherSlot = Call(window, "BrushForButton", 1);
        Set(brush, "Preset", original);
        Set(otherSlot, "Preset", original);
        Set(brush, "brushTipPresetPath", original);
        Set(brush, "PresetSnapshot", "saved\n" + original);
        favorites.Add(original);
        recent.Add(original);
        await Rename("Hard Round", "Ink Line");
        T.True(!File.Exists(original) && File.Exists(renamed) &&
            Convert.ToBase64String(saved) == Convert.ToBase64String(File.ReadAllBytes(renamed)), "Rename preserves preset bytes and extension");
        T.True((string)Get(brush, "Preset") == renamed && (string)Get(otherSlot, "Preset") == renamed &&
            (string)Get(brush, "PresetSnapshot") == "saved\n" + renamed && favorites.Contains(renamed) && recent.Contains(renamed),
            "Renaming a preset preserves both assignments, saved state and history");
        T.Equal(renamed, (string)Call(library, "ItemPath", Find("Ink Line")), "Explorer targets the renamed preset");
        PublicInput.Click(up);
        await Rename("Samples", "Library");
        string dir = Path.Combine(ink, "Library");
        string finalPath = Path.Combine(dir, "Ink Line.sebrush");
        T.True(File.Exists(finalPath) && (string)Get(brush, "Preset") == finalPath && favorites.Contains(finalPath),
            "Folder rename remaps nested brush paths");
        InLibrary(() =>
        {
            var target = Find("Library");
            string prompt = null;
            Call(library, "DeleteFolder", target, (Func<string, bool>)(text => { prompt = text; return false; }));
            T.True(File.Exists(finalPath) && prompt.Contains(dir) && prompt.Contains("Brushes: 1"), "Cancel keeps all files");
            string replacement = Path.Combine(dir, "Different.sebrush");
            bool blocked = false;
            try
            {
                Call(library, "DeleteFolder", target, (Func<string, bool>)(_ =>
                {
                    File.Move(finalPath, replacement);
                    return true;
                }));
            }
            catch (TargetInvocationException ex) when (ex.InnerException is IOException) { blocked = true; }
            T.True(blocked && File.Exists(replacement) && (string)Get(brush, "Preset") == finalPath,
                "Changing one filename without changing the count cancels deletion and preserves assignments");
            File.Move(replacement, finalPath);
            Call(library, "DeleteFolder", target, (Func<string, bool>)(_ => true));
            T.True(!Directory.Exists(dir) && !favorites.Contains(finalPath) && !recent.Contains(finalPath) &&
                Get(brush, "Preset") == null && Get(otherSlot, "Preset") == null && File.Exists((string)Get(brush, "brushTipPresetPath")) &&
                (float)Get(brush, "brushSize") == size, "Recoverable deletion detaches presets and keeps active settings and tips");
        });
        PublicInput.Click(up);
        InLibrary(() =>
        {
            bool blocked = false;
            try { Call(library, "DeleteFolder", Find("Ink"), (Func<string, bool>)(_ => true)); }
            catch (TargetInvocationException ex) when (ex.InnerException is IOException) { blocked = true; }
            T.True(blocked && File.ReadAllText(occupied) == "keep", "Folders with unrelated files are protected");
        });
        category.value = "Built-in";
        await Rename("Hard Round", "Round Alias");
        var alias = Find("Round Alias");
        T.True((string)Get(alias, "id") == "Built-in/Hard Round" && Call(library, "ItemPath", alias) == null,
            "Built-in rename leaves its identity intact and has no explorer path");
        InLibrary(() => Call(library, "SetAlias", alias, null));
        T.True(Find("Hard Round") != null, "Reset name restores the original built-in label");

        category.value = "User";
        var refresh = library.Q<Button>("refreshBrushLibrary");
        T.True(refresh.worldBound.width > 0 && refresh.worldBound.xMax <= addFolder.worldBound.xMin + 1 &&
            save.worldBound.xMax <= library.worldBound.xMax, "Refresh fits the narrow footer next to New Folder");
        InLibrary(() => PublicInput.Click(refresh));
        await WaitForLibrary(library, cancellation);
        bool Has(string name)
        {
            foreach (var e in list.itemsSource) if ((string)Get(e, "title") == name) return true;
            return false;
        }
        T.True(Has("Third"), "Manual rescan includes empty external folders");
        string external = Path.Combine(root, "External");
        Directory.CreateDirectory(external);
        await WaitForLibrary(library, cancellation, () => Has("External"), "External empty folder was not discovered");
        Call(library, "OpenFolder", "User/External", false);
        string a = Path.Combine(external, "A.sebrush");
        File.WriteAllBytes(a, data);
        Texture Preview(int i) => list.GetRootElementForIndex(i)?.Q<Button>("chooseBrush")?.Q<Image>()?.image;
        await WaitForLibrary(library, cancellation, () => Has("A") && Preview(0) != null, "New preset did not render");
        var originalPreview = Preview(0);
        var unchanged = Find("A");
        Call(library, "BeginRename", unchanged);
        var edit = await WaitForName("A", false);
        string bulk = Path.Combine(external, "Bulk");
        await Task.Run(() =>
        {
            Directory.CreateDirectory(bulk);
            for (int i = 0; i < 300; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                File.WriteAllBytes(Path.Combine(bulk, i + ".sebrush"), data);
            }
        }, cancellation);
        await Task.Delay(520, cancellation);
        T.True(edit.parent != null && !Has("Bulk"), "A burst of notifications leaves inline editing alone");
        Finish(edit, "A", KeyCode.Escape);
        await WaitForLibrary(library, cancellation, () => Has("Bulk") && (int)Get(Find("Bulk"), "count") == 300,
            "Bulk copy did not settle at 300 presets");
        T.True(Find("A") == unchanged && originalPreview != null && Preview(1) == originalPreview,
            "Folder insertion keeps the unchanged preview, even when the row shifts");
        File.SetLastWriteTimeUtc(a, File.GetLastWriteTimeUtc(a).AddSeconds(5));
        await WaitForLibrary(library, cancellation, () => Has("A") && Find("A") != unchanged && Preview(1) != null,
            "A modified brush needs a fresh entry and preview");
        T.True(originalPreview == null, "Stale preview released");
        var latestPreview = Preview(1);
        favorites.Add(a);
        recent.Add(a);
        Set(brush, "Preset", a);
        Set(otherSlot, "Preset", a);
        string b = Path.Combine(external, "B.sebrush");
        favorites.Add(b);
        File.Move(a, b);
        await WaitForLibrary(library, cancellation, () => Has("B") && !Has("A"), "External file rename");
        T.True(favorites.Contains(b) && favorites.IndexOf(b) == favorites.Count - 1 && recent.Contains(b) && (string)Get(brush, "Preset") == b &&
            (string)Get(otherSlot, "Preset") == b, $"External rename follows favorites, recent and both slots. Favorite {favorites.IndexOf(b)}/{favorites.Count}, recent {recent.Contains(b)}, left {Get(brush, "Preset")}, right {Get(otherSlot, "Preset")}, live history {history == Get(window, "brushHistory")}");
        T.True(latestPreview != null && latestPreview == Preview(1), "Renaming a file keeps its thumbnail");
        string renamedDir = Path.Combine(root, "Renamed");
        Directory.Move(external, renamedDir);
        string renamedBrush = Path.Combine(renamedDir, "B.sebrush");
        await WaitForLibrary(library, cancellation, () => (string)Get(library, "currentFolder") == "User/Renamed" &&
            Has("B") && favorites.Contains(renamedBrush), "External folder rename follows an open folder");
        T.True(latestPreview != null && latestPreview == Preview(1), "Folder moves preserve child thumbnails");
        var tab = window.rootVisualElement.Q<Button>("brushLibraryTab");
        PublicInput.Click(tab);
        File.Delete(renamedBrush);
        await Task.Delay(410, cancellation);
        T.True(list.itemsSource.Count == 0, "Notifications do not populate a closed drawer");
        var watcher = Get(library, "watch");
        Call(watcher, "Take"); // Simulate a dropped notification after the directory rename.
        PublicInput.Click(tab);
        await WaitForLibrary(library, cancellation, () => !Has("B") && Has("Bulk"), "Reopen recovers a missed deletion");
        T.True(latestPreview == null, "Deletion invalidates a cached thumbnail on reopen");
        string[] none = Array.Empty<string>();
        Call(library, "ProjectChanged", new[] { "Assets/Unrelated.txt" }, none, none, none);
        T.True(Get(watcher, "pending") == null, "Unrelated project imports do not rescan brushes");
        Call(library, "ProjectChanged", none, new[] { "Assets/Removed.sebrush" }, none, none);
        T.True(Get(watcher, "pending") != null, "Project preset deletion reaches the catalog");
        await WaitForLibrary(library, cancellation);

        // Save, overwrite, stale writer, and a closed-editor move with no watcher.
        string identityPath = Path.Combine(root, "Identity.sebrush");
        string elsewhere = Path.Combine(root, "Other.sebrush");
        string separatePath = Path.Combine(root, "Copy.sebrush");
        string stableId = null;
        var identitySettings = Activator.CreateInstance(brush.GetType(), true);
        var testTip = S.Own(new Texture2D(256, 256, TextureFormat.RGBA32, false, true));
        var dots = new Color32[256 * 256];
        for (int i = 0; i < dots.Length; i++) dots[i] = new Color32((byte)i, (byte)(i / 256), 128, 255);
        testTip.SetPixels32(dots);
        testTip.Apply();
        Set(Get(identitySettings, "dynamics"), "tip", testTip);
        InLibrary(() =>
        {
            Call(storage, "Save", identityPath, identitySettings, false);
            stableId = (string)Call(storage, "Identity", identityPath);
            T.True(Guid.TryParseExact(stableId, "N", out _), "A new brush gets an embedded ID");
            string rev = (string)Call(storage, "Revision", identityPath);
            Set(identitySettings, "Preset", identityPath);
            Set(identitySettings, "PresetRevision", rev);
            T.True(!(bool)Call(identitySettings, "HasPresetConflict", identityPath, rev), "Unchanged file has no conflict");
            Call(storage, "Save", separatePath, identitySettings, false);
            T.True((string)Call(storage, "Identity", separatePath) != stableId, "Save As gets an independent ID");
            Set(identitySettings, "brushSize", 79f);
            Call(storage, "SaveChecked", identityPath, identitySettings, rev);
            T.Equal(stableId, (string)Call(storage, "Identity", identityPath), "Overwrite preserves ID");
            string diskRevision = (string)Call(storage, "Revision", identityPath);
            T.True((bool)Call(identitySettings, "HasPresetConflict", identityPath, diskRevision), "External edit conflicts with the original slot");
            bool refused = false;
            try { Call(storage, "SaveChecked", identityPath, identitySettings, rev); }
            catch (TargetInvocationException ex) when (ex.InnerException is IOException) { refused = true; }
            T.True(refused && (string)Call(storage, "Revision", identityPath) == diskRevision &&
                (string)Call(storage, "Revision", identityPath + ".bak") == rev, "Stale write preserves file and backup");
        });
        var payload = await Task.Run(() => Call(storage, "ReadPayload", identityPath, cancellation, false), cancellation);
        T.True((string)Get(payload, "settings") != null && ((byte[])Get(payload, "pixels")).Length == 256 * 256 * 8, "Worker decoded a managed half-float tip");
        var materialize = new object[] { identityPath, payload, null };
        Call(storage, "Materialize", materialize);
        var tipResult = S.Own((Texture2D)materialize[2]);
        T.True(tipResult.width == 256 && tipResult.height == 256, "Editor thread created the decoded texture");
        bool cancelled = false;
        try { Call(storage, "ReadPayload", identityPath, new System.Threading.CancellationToken(true), false); }
        catch (TargetInvocationException ex) when (ex.InnerException is OperationCanceledException) { cancelled = true; }
        T.True(cancelled, "An unbound row cancels decoding");
        Call(library, "ShutdownLibrary");
        Set(brush, "Preset", identityPath);
        Set(otherSlot, "Preset", identityPath);
        favorites.Add(identityPath);
        recent.Add(identityPath);
        Call(history, "Track", identityPath, stableId);
        var restoredHistory = JsonUtility.FromJson(JsonUtility.ToJson(history), history.GetType());
        Set(window, "brushHistory", restoredHistory);
        File.Move(identityPath, elsewhere);
        File.Copy(elsewhere, Path.Combine(root, "Duplicate.sebrush"));
        InLibrary(() => Call(library, "RestoreLinks"));
        await WaitForLibrary(library, cancellation);
        T.Equal(identityPath, (string)Get(brush, "Preset"), "Ambiguous offline copies are never chosen arbitrarily");
        File.Delete(Path.Combine(root, "Duplicate.sebrush"));
        Call(library, "ShutdownLibrary");
        InLibrary(() => Call(library, "RestoreLinks"));
        await WaitForLibrary(library, cancellation, () => (string)Get(brush, "Preset") == elsewhere, "Restore offline move");
        T.True((string)Get(otherSlot, "Preset") == elsewhere &&
            ((System.Collections.IList)Get(restoredHistory, "favorites")).Contains(elsewhere) &&
            ((System.Collections.IList)Get(restoredHistory, "recent")).Contains(elsewhere), "Offline move follows both slots and history");
        InLibrary(() => Call(library, "SetOpen", true));
        await WaitForLibrary(library, cancellation);

        string transit = Path.Combine(temp, "Transit.sebrush");
        string finalBrush = Path.Combine(root, "Final.sebrush");
        File.Move(elsewhere, transit);
        await WaitForLibrary(library, cancellation, () => !((System.Collections.IDictionary)Get(Get(library, "index"), "files")).Contains(elsewhere),
            "First half of split move");
        File.Move(transit, finalBrush);
        await WaitForLibrary(library, cancellation, () => (string)Get(brush, "Preset") == finalBrush, "Stable ID across two batches");
        T.True((string)Get(otherSlot, "Preset") == finalBrush && ((System.Collections.IList)Get(restoredHistory, "favorites")).Contains(finalBrush),
            "Delayed creation restores matching assignments");

        // Replay import notifications on this owned catalog only. Use an existing
        // asset without touching the project, triggering reimport or changing its GUID.
        string asset = Array.Find(AssetDatabase.GetAllAssetPaths(), candidate =>
            candidate.StartsWith("Assets/", StringComparison.Ordinal) &&
            candidate.EndsWith(".sebrush", StringComparison.OrdinalIgnoreCase) && File.Exists(candidate));
        if (asset == null) return;
        string projectFile = Path.GetFullPath(asset);
        System.Collections.IDictionary Files() => (System.Collections.IDictionary)Get(Get(library, "index"), "files");
        T.True(Files().Contains(projectFile), "Initial project snapshot contains the preset");
        category.value = "Project";
        object initialIndex = Get(library, "index");
        Set(library, "index", Activator.CreateInstance(initialIndex.GetType(), Flags, null, new object[] { null }, null));
        Call(library, "ProjectChanged", new[] { asset }, none, none, none);
        await WaitForLibrary(library, cancellation, () => Files().Contains(projectFile), "Import adds a project preset");
        var imported = Files()[projectFile];
        Set(imported, "readFailed", true);
        T.True(Files().Count == 1, "Only the imported path is indexed on an incremental notification");
        Call(library, "ProjectChanged", new[] { asset }, none, none, none);
        await WaitForLibrary(library, cancellation);
        T.True(Files()[projectFile] == imported, "An unchanged reimport reuses the cached entry even after a failed read");
        InLibrary(() => PublicInput.Click(refresh));
        await WaitForLibrary(library, cancellation, () => Files().Contains(projectFile) && Files()[projectFile] != imported,
            "An explicit refresh retries failed reads");
    }

    public static string Poll(string id) => AsyncFixture.Poll(id);
    public static Task<string> Cancel(string id) => AsyncFixture.Cancel(id);
    public static Task<string> Cleanup(string id) => AsyncFixture.Cleanup(id);

    public static string Capture()
    {
        string before = null, after = null;
        string detailBefore = null, detailAfter = null;
        string reply = FixtureContext.Diagnostic("Smudge visual sample", () =>
        {
            var doc = Document(256, 128);
            var layer = Drawing(doc, (x, y) => x < 96 ? new Color(.8f, .15f, .05f, 1) : new Color(.03f, .15f, .7f, 1), 256, 128);
            before = Convert.ToBase64String(Pixels(layer).EncodeToPNG());
            var start = new Vector2(84f / 256, .5f); Begin(doc, layer, start, 40);
            Segment(doc, layer, start, new Vector2(185f / 256, .63f), .97f, .65f); End(layer);
            var image = S.Own(doc.ComposeCanvas());
            after = Convert.ToBase64String(image.EncodeToPNG());
            var detailDoc = Document(256, 128);
            var detail = Drawing(detailDoc, (x, y) => y % 4 < 2 ? (x < 96 ? Color.red : Color.blue) : Color.black, 256, 128);
            detailBefore = Convert.ToBase64String(Pixels(detail).EncodeToPNG());
            var detailStart = new Vector2(64f / 256, 64.35f / 128);
            Begin(detailDoc, detail, detailStart, 32);
            Segment(detailDoc, detail, detailStart, detailStart + new Vector2(82f / 256, 0), .8f, 1, 1); End(detail);
            detailAfter = Convert.ToBase64String(Pixels(detail).EncodeToPNG());
            return "Actual curved color-boundary and fractional striped strokes; visual inspection is separate from regression verdicts.";
        });
        // Ephemeral Unity serialization can omit nested artifact types. Preserve
        // the actual images explicitly, after all fixture cleanup has completed.
        var result = JsonUtility.FromJson<WhimTex.Tests.TestResult>(reply);
        string json = result.ToJson();
        return before == null || after == null ? json : json.Substring(0, json.Length - 1) +
            ",\"artifacts\":[{\"name\":\"before.png\",\"encoding\":\"base64\",\"content\":\"" + before +
            "\"},{\"name\":\"after.png\",\"encoding\":\"base64\",\"content\":\"" + after +
            "\"},{\"name\":\"detail-before.png\",\"encoding\":\"base64\",\"content\":\"" + detailBefore +
            "\"},{\"name\":\"detail-after.png\",\"encoding\":\"base64\",\"content\":\"" + detailAfter + "\"}]}";
    }

    // Opt-in timing, not a regression threshold. One-pixel readback drains queued GPU
    // work; setup and final storage synchronization are outside the stroke measurement.
    public static string Benchmark() => BenchmarkCore(1, new[] { 2048, 4096 });
    public static string HybridBenchmark(int resolution) => BenchmarkCore(.25f, new[] { resolution });

    static string BenchmarkCore(float mixing, int[] resolutions)
    {
        var measurements = new System.Collections.Generic.List<string>();
        return FixtureContext.Diagnostic("Smudge interactive timing", () =>
        {
            var drain = S.Own(new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true));
            void Flush(RenderTexture surface)
            {
                var active = RenderTexture.active;
                try { RenderTexture.active = surface; drain.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false); }
                finally { RenderTexture.active = active; }
            }
            foreach (int resolution in resolutions)
            foreach (int size in new[] { 32, 128, 512 })
            foreach (bool sampled in new[] { false, true })
            {
                var doc = Document(resolution, resolution);
                var layer = Drawing(doc, (x, y) => x < resolution * .375f
                    ? new Color(3, .1f + y / (float)resolution, -.2f, .7f)
                    : new Color(.1f, .2f, 2, .3f), resolution, resolution);
                RenderTexture sample = null;
                if (sampled)
                {
                    sample = S.Temporary(RenderTexture.GetTemporary(resolution, resolution, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
                    Graphics.Blit(Pixels(layer), sample);
                }
                var start = new Vector2(.35f, .5f);
                Begin(doc, layer, start, size, sample, mixing: mixing);
                var surface = (RenderTexture)Get(layer, "paintSurface");
                Flush(surface);
                var clock = new System.Diagnostics.Stopwatch();
                const int events = 100;
                double queued = 0, completed = 0, canvas = 0;
                for (int trial = 0; trial < 4; trial++)
                {
                    Vector2 last = start;
                    clock.Restart();
                    for (int i = 1; i <= events; i++)
                    {
                        Vector2 next = start + new Vector2(i * 10f / resolution, .025f * Mathf.Sin(i * .08f));
                        Segment(doc, layer, last, next, .95f, .65f); last = next;
                    }
                    double submitted = clock.Elapsed.TotalMilliseconds;
                    Flush(surface);
                    double drained = clock.Elapsed.TotalMilliseconds;
                    clock.Restart();
                    var preview = S.Temporary((RenderTexture)Call(doc, "RenderCanvas", 512));
                    Flush(preview);
                    double rendered = clock.Elapsed.TotalMilliseconds;
                    S.Release(preview);
                    if (trial > 0) { queued += submitted / 3; completed += drained / 3; canvas += rendered / 3; }
                }
                measurements.Add(resolution + "px mixing=" + mixing + " tip=" + size + " sample=" + sampled +
                    " events=" + events + " enqueueMs=" + queued.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                    " completedMs=" + completed.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                    " canvasMs=" + canvas.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                Call(layer, "EndStroke");
                if (sample != null) S.Release(sample);
                ReleaseDocument(doc, layer);
            }
            return string.Join("; ", measurements);
        });
    }

    public static string Precision()
    {
        var artifacts = new System.Collections.Generic.List<string>();
        string result = FixtureContext.Diagnostic("Smudge precision snapshot", () =>
        {
            foreach (bool sampled in new[] { false, true })
            foreach (bool tiled in new[] { false, true })
            {
                var doc = Document();
                var layer = Drawing(doc, (x, y) => new Color(x / 31f - .7f, Mathf.Sin(y * .25f) * 2,
                    x < 48 ? 3 : .1f, (x + y) % 17 / 16f));
                RenderTexture sample = null;
                if (sampled)
                {
                    sample = S.Temporary(RenderTexture.GetTemporary(128, 64, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear));
                    Graphics.Blit(Pixels(layer), sample);
                }
                Begin(doc, layer, Start, 24, sample, tiled);
                Vector2 last = Start;
                for (int i = 1; i <= 20; i++)
                {
                    Vector2 next = Start + new Vector2(i * .042f, Mathf.Sin(i * .3f) * .22f);
                    Segment(doc, layer, last, next, .83f, .62f, .55f); last = next;
                }
                End(layer);
                artifacts.Add("{\"name\":\"pixels-" + sampled + "-" + tiled + ".rgba16f\",\"encoding\":\"base64\",\"content\":\"" +
                    Convert.ToBase64String(Pixels(layer).GetRawTextureData()) + "\"}");
                if (sample != null) S.Release(sample);
            }
            return "Actual native HDR output for a before/after comparison; not an automatically regenerated golden.";
        });
        var json = JsonUtility.FromJson<WhimTex.Tests.TestResult>(result).ToJson();
        return json.Substring(0, json.Length - 1) + ",\"artifacts\":[" + string.Join(",", artifacts) + "]}";
    }
}
