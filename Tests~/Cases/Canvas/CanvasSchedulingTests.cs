using System;
using System.Linq;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class CanvasSchedulingTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, F).Invoke(o, args);
    static object Get(object o, string name) => o.GetType().GetField(name, F).GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, F).SetValue(o, value);

    public static string Run() => TestContext.Run("Canvas deadlines, Live Update isolation and interactive FX", t =>
    {
        var previous = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        WhimTexWindow window = null;
        WhimTexDocument doc = null;
        Texture2D source = null;
        var prefs = new[] { "CommentAuthor", "Canvas.ToolSettings", "Canvas.PaintToolSettings", "Canvas.Tool", "Canvas.TransformReturnTool" }
            .Select(n => "DCFApixels.WhimTex." + n).ToDictionary(k => k, k => EditorPrefs.HasKey(k) ? EditorPrefs.GetString(k) : null);
        try
        {
            // Use the window's own untitled document. No Show, focus, input or publication to an asset.
            window = ScriptableObject.CreateInstance<WhimTexWindow>();
            doc = (WhimTexDocument)Get(window, "activeDocument");
            const int side = 256;
            doc.width = doc.height = side;
            var drawing = new DrawingLayerBehaviour();
            doc.layers.Add(new Layer(drawing) { colorRange = LayerColorRange.HDR, blendRange = LayerBlendRange.HDR });
            source = new Texture2D(side, side, TextureFormat.RGBAHalf, false, true) { hideFlags = HideFlags.HideAndDontSave };
            Set(drawing, "pixels", source);
            var pixels = new Color[side * side];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(i % 13 * .2f, -.2f, .3f, .9f);
            source.SetPixels(pixels); source.Apply(false, false);
            Call(doc, "NormalizeModel");
            var region = CheckRequests(t, window, side);

            void Settle(bool expected, string label)
            {
                Set(window, "canvasRequested", false);
                Set(window, "effectInteractiveUntil", double.PositiveInfinity);
                Call(window, "UpdateCanvasRender");
                t.True(Get(window, "canvasError") == null, label + " rendered");
                Call(window, "RequestEffectRefinement");
                t.True(!(bool)Get(window, "canvasRequested"), label + " waits for the gesture to end");
                Set(window, "effectInteractiveUntil", 0d);
                Call(window, "RequestEffectRefinement");
                t.Equal(expected, (bool)Get(window, "canvasRequested"), label + " schedules the required number of frames");
                t.True(!(bool)Get(window, "publishLiveOutputPending"), label + " never republishes during refinement");
                Set(window, "canvasRequested", false);
                Call(window, "RequestEffectRefinement");
                t.True(!(bool)Get(window, "canvasRequested"), label + " never queues the same refinement twice");
            }
            Settle(false, "Plain Drawing");
            var group = new Layer(new GroupLayerBehaviour()) { compositing = GroupCompositing.Isolated };
            var sharpen = new SharpenLayerBehaviour { strength = 0f };
            group.children.Add(new Layer(sharpen)); group.children.Add(doc.layers[0]); doc.layers[0] = group;
            Call(doc, "NormalizeModel");
            Settle(false, "Bypassed Sharpen");
            sharpen.strength = 1f;
            Settle(true, "Nested Sharpen");
            var cache = Get(window, "canvasEffectCache");
            int Hits() => (int)cache.GetType().GetProperty("Hits", F).GetValue(cache);
            byte[] View(bool expected, string label, bool interactive = true, object store = null)
            {
                store ??= cache;
                var frame = (RenderTexture)Call(doc, "RenderCanvasViewport", region, store, interactive, null);
                Texture2D read = null;
                try
                {
                    t.Equal(expected, (bool)store.GetType().GetProperty("NeedsRefinement", F).GetValue(store), label);
                    if (interactive) return null;
                    read = new Texture2D(frame.width, frame.height, TextureFormat.RGBAFloat, false, true);
                    RenderTexture.active = frame;
                    read.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                    return read.GetRawTextureData();
                }
                finally { RenderTexture.active = previous; if (read != null) Object.DestroyImmediate(read); RenderTexture.ReleaseTemporary(frame); }
            }
            View(true, "Nested interactive result");
            int hits = Hits();
            View(true, "Cached approximation still requires refinement");
            t.True(Hits() > hits, "Interactive result came from the cache");
            var settled = View(false, "Settled viewport clears refinement", false);
            using (var fresh = (IDisposable)Activator.CreateInstance(cache.GetType(), true))
                t.True(settled.SequenceEqual(View(false, "Independent exact render", false, fresh)), "Exact RGBA after refinement");
            View(false, "Reusing exact cache avoids refinement");
            var blur = new BlurLayerBehaviour { radius = 8, inputMode = EffectInputMode.Specific, TargetLayerId = drawing.Id };
            group.children.Insert(0, new Layer(blur));
            Call(doc, "NormalizeModel");
            sharpen.strength = 2;
            View(true, "Approximation followed by an independent small Gaussian");
            sharpen.enabled = false;
            hits = Hits();
            View(false, "Small Gaussian never inherits an unrelated approximation");
            t.True(Hits() > hits, "Independent Gaussian result was cached");
            blur.radius = 64;
            View(true, "Reduced Gaussian requires refinement");
            blur.mode = BlurType.Linear; blur.distance = 31;
            View(false, "Linear blur uses 32 samples at the exact limit");
            blur.distance = 31.5f;
            View(true, "Linear blur clips its sample count past the limit");
            blur.distance = 96;
            View(true, "Reduced motion blur requires refinement");
            blur.mode = BlurType.Circular; blur.arc = 1;
            View(false, "Short arc fits within the sample budget");
            blur.arc = 60;
            View(true, "Long arc requires refinement");
        }
        finally
        {
            try { if (window != null) Object.DestroyImmediate(window); } // OnDestroy releases the owned document and its pixels.
            finally
            {
                RenderTexture.active = previous; GL.sRGBWrite = srgb;
                if (doc != null) Object.DestroyImmediate(doc);
                if (source != null) Object.DestroyImmediate(source);
                foreach (var pair in prefs)
                    if (pair.Value == null) { if (EditorPrefs.HasKey(pair.Key)) EditorPrefs.DeleteKey(pair.Key); }
                    else if (!EditorPrefs.HasKey(pair.Key) || EditorPrefs.GetString(pair.Key) != pair.Value) EditorPrefs.SetString(pair.Key, pair.Value);
            }
        }
    });

    static object CheckRequests(TestContext t, WhimTexWindow window, int side)
    {
        bool Pending() => (bool)Get(window, "canvasRequested");
        bool Publish() => (bool)Get(window, "publishLiveOutputPending");
        double Due() => (double)Get(window, "canvasAt");
        void Reset() { Set(window, "canvasRequested", false); Set(window, "publishLiveOutputPending", false); }
        var type = typeof(WhimTexWindow).GetField("toolkitCanvas", F).FieldType;
        var canvas = (VisualElement)Activator.CreateInstance(type, Get(window, "canvasViewport"));
        typeof(VisualElement).GetProperty("layout", F).SetValue(canvas, new Rect(0, 0, 256, 192));
        Call(canvas, "SetDocument", side, side, null, null);
        Call(canvas, "ZoomAt", canvas.contentRect.center, 4f);
        Set(window, "toolkitCanvas", canvas);
        var rect = (Rect)type.GetProperty("ImageRect", F).GetValue(canvas);
        var image = (Image)Get(canvas, "image");
        Call(canvas, "SetTexture", null, new RectInt(64, 32, 128, 64));
        t.Near(rect.x + rect.width / 4, image.style.left.value.value, .001, "Region follows the view horizontally");
        t.Near(rect.yMax - rect.height * 3 / 8, image.style.top.value.value, .001, "Source Y is relative to the lower edge");
        t.Near(rect.width / 2, image.style.width.value.value, .001, "Region width follows zoom");
        Call(canvas, "SetTexture", null, null);
        t.Near(rect.width, image.style.width.value.value, .001, "Full frame restores image width");
        object region = Call(window, "PlanCanvasRegion");
        t.True(region != null, "Regional preview active");
        Set(window, "canvasRenderRegion", region);
        Reset();
        Call(window, "RequestCanvasViewRender");
        t.True(!Pending(), "Unchanged view skips composition");
        Call(canvas, "Pan", new Vector2(192, 0));
        Call(window, "RequestCanvasViewRender");
        t.True(Pending() && !Publish(), "Panning across a region boundary only updates the viewport");
        double viewAt = Due();
        Call(window, "RequestCanvasRender", false);
        t.True(Publish() && Due() == viewAt, "Document change adds publication without delaying the view");
        Reset();
        Call(window, "RequestCanvasRender", false);
        Call(window, "RequestCanvasViewRender");
        t.True(Pending() && Publish() && Due() <= EditorApplication.timeSinceStartup, "Pan preserves queued publication");
        Set(window, "toolkitCanvas", null);
        Set(window, "canvasTransformOverlay", new VisualElement());
        Reset();
        Call(window, "UpdatePlayback");
        t.True(Pending() && !Publish(), "Changing preview time never publishes the time-zero image");
        Reset();
        Call(window, "CommitModelChange");
        Set(window, "playbackRevision", ulong.MaxValue);
        Call(window, "UpdatePlayback");
        t.True(Pending() && Publish() && Due() <= EditorApplication.timeSinceStartup, "Playback preserves the committed change");
        Reset();
        double at = EditorApplication.timeSinceStartup + 10;
        Set(window, "nextTransformCanvasAt", at);
        Call(window, "RequestTransformCanvas");
        t.True(Pending() && !Publish() && Due() == at, "Transform observes its frame limit");
        Call(window, "RefreshCanvasDuringPainting");
        Call(window, "RequestTransformCanvas");
        t.True(Pending() && !Publish() && Due() == 0d, "Painting requests the next update even during a throttled transform");
        Reset();

        Set(window, "toolkitCanvas", canvas);
        int panelRefreshes = 0;
        Set(window, "refreshPostFxFields", (Action)(() => panelRefreshes++));
        Call(canvas, "SetCursor", true, Vector2.zero, false);
        Call(window, "UpdateCanvasRender");
        t.True(image.image != null && ReferenceEquals(image.image, Get(window, "channelCanvasTexture")), "Frame reaches the canvas");
        t.True((bool)Get(canvas, "cursorVisible"), "A frame keeps the active vector cursor");
        t.Equal(0, panelRefreshes, "A frame does not refresh the tool panels");
        Set(window, "refreshPostFxFields", null);

        double SettleAt() => (double)Get(window, "settleCanvasViewAt");
        void Pan(float x) { Call(canvas, "Pan", new Vector2(x, 0)); Call(window, "RequestCanvasViewRender"); }
        var shown = Get(window, "canvasRenderRegion");
        float left = image.style.left.value.value;
        Pan(-80); // At 4x this crosses a grid boundary but stays inside the rendered margin.
        var next = Call(window, "PlanCanvasRegion");
        t.True(!shown.Equals(next) && !Pending() && SettleAt() > 0, "Covered pan defers composition across a grid boundary");
        t.Near(left - 80, image.style.left.value.value, .001, "Retained frame follows the pan immediately");
        Pan(80);
        t.True(!Pending() && SettleAt() == 0d, "Returning to the displayed region cancels refinement");
        Pan(-80);
        Call(window, "RefreshCanvasDuringPainting");
        t.True(Pending() && Due() == 0d && !Publish(), "Deferred pan never delays a stroke");
        Call(window, "UpdateCanvasRender");
        t.True(next.Equals(Get(window, "canvasRenderRegion")) && SettleAt() == 0d, "Painting renders the exact new region once");

        Call(canvas, "Pan", new Vector2(-112, 0));
        Call(canvas, "ZoomAt", canvas.contentRect.center, 1.25f);
        Call(canvas, "Pan", new Vector2(0, -110));
        Call(window, "UpdateCanvasRender");
        Call(canvas, "Pan", new Vector2(0, 85));
        next = Call(window, "PlanCanvasRegion");
        Call(window, "RequestCanvasViewRender");
        t.True(Pending() && SettleAt() > 0, "Navigation outside the margin requests another frame");
        Call(window, "UpdateCanvasRender");
        var expanded = (RectInt)Get(Get(window, "canvasRenderRegion"), "pixels");
        t.True(expanded == new RectInt(0, 0, side, side) && SettleAt() > 0, "Near-fit navigation uses one full frame");
        Call(window, "RequestCanvasViewRender");
        t.True(!Pending() && SettleAt() > 0, "The expanded frame covers the view");
        Call(window, "RefreshCanvasDuringPainting");
        Call(window, "UpdateCanvasRender");
        t.True(next.Equals(Get(window, "canvasRenderRegion")) && SettleAt() == 0d, "A stroke restores the canonical crop immediately");
        Set(window, "toolkitCanvas", null);
        CheckCoverage(t, region.GetType());
        return region;
    }

    static void CheckCoverage(TestContext t, Type type)
    {
        object Region(int x, int width, int step = 2) => Activator.CreateInstance(type, F, null,
            new object[] { new RectInt(x, 64, width, 128), step }, null);
        bool Covers(object old, object next, float x) => (bool)Call(old, "Covers", next,
            new Rect(x, 96, 64, 64), new Rect(0, 0, 256, 256), 256, 256);
        var frame = Region(64, 128);
        var wider = Region(0, 192);
        t.True(Covers(frame, wider, 68) && !Covers(frame, wider, 67), "Retain two rendered texels of filtering margin");
        t.True(Covers(wider, Region(0, 128), 0), "Document edges need no filtering margin");
        t.True(!Covers(frame, Region(0, 192, 1), 68), "A sampling step change always refreshes the frame");
        t.True(!Covers(Region(64, 127), wider, 68), "Fractional last texels cannot be reused");

        void StaysCropped(int side, int span, int step, int limit, string reason)
        {
            var plan = Activator.CreateInstance(type, F, null, new object[] { new RectInt(0, 0, side, span), step }, null);
            t.True(plan.Equals(Call(plan, "DuringNavigation", side, side, limit)), reason);
        }
        StaysCropped(8192, 8000, 1, 16384, "Large documents never expand to full resolution");
        StaysCropped(2048, 1536, 1, 4096, "Expansion is limited to 25 percent");
        StaysCropped(2048, 1800, 2, 4096, "Reduced views keep their original plan");
        StaysCropped(2048, 1800, 1, 1800, "Expansion respects the hardware limit");
    }
}
