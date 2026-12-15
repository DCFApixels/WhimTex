using System;
using System.Reflection;
using UnityEngine;
using DCFApixels.WhimTex;
using DCFApixels.WhimTex.TiledPaint;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class BrushPreviewCacheTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const int W = 1031, H = 773;
    static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, F).Invoke(o, args);
    static object Get(object o, string name) => o.GetType().GetField(name, F)?.GetValue(o) ?? o.GetType().GetProperty(name, F)?.GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, F).SetValue(o, value);
    static object New(string type) => Activator.CreateInstance(typeof(DrawingLayerBehaviour).Assembly.GetType("DCFApixels.WhimTex." + type), true);
    static Color[] Read(RenderTexture rt)
    {
        var old = RenderTexture.active;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true);
        try { RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false); return image.GetPixels(); }
        finally { RenderTexture.active = old; Object.DestroyImmediate(image); }
    }
    static Color[] Compare(TestContext t, DrawingLayerBehaviour layer, RenderTexture reference, string label)
    {
        var surface = (TiledPaintSurface)Get(layer, "tiledSurface");
        var before = RenderTexture.active; bool srgb = GL.sRGBWrite;
        int committed = surface.TileCount;
        surface.CopyRegion(new RectInt(0, 0, W, H), reference, includePending: true);
        var a = Read(reference);
        Call(layer, "BlitStraightSurface", reference, 1f);
        var b = Read(reference);
        t.True(RenderTexture.active == before && GL.sRGBWrite == srgb, label + " restores GPU state");
        t.True(surface.Pending && surface.TileCount == committed, label + " renders without a commit");
        float error = 0;
        for (int i = 0; i < a.Length; i++)
        {
            Color result = new Color(b[i].r * b[i].a, b[i].g * b[i].a, b[i].b * b[i].a, b[i].a);
            for (int c = 0; c < 4; c++) error = Mathf.Max(error, Mathf.Abs(a[i][c] - result[c]) / Mathf.Max(1, Mathf.Abs(a[i][c])));
        }
        t.Near(0, error, .0011, label + " pending region matches full preview");
        return a;
    }
    public static string Run() => TestContext.Run("Incremental live brush preview", t =>
    {
        var previous = RenderTexture.active; bool srgb = GL.sRGBWrite;
        var reference = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        try
        {
            foreach (string mode in new[] { "normal", "hdr", "erase", "stamp", "wrap", "locked" })
            {
                bool hdr = mode == "hdr";
                var layer = new DrawingLayerBehaviour { colorRange = hdr ? LayerColorRange.HDR : LayerColorRange.Standard,
                    blendRange = hdr ? LayerBlendRange.HDR : LayerBlendRange.Standard };
                Texture2D original = null, mask = null;
                try
                {
                    original = new Texture2D(W, H, hdr ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, false, hdr);
                    mask = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
                    var colors = new Color[W * H]; var masks = new Color32[colors.Length];
                    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                    {
                        colors[y * W + x] = new Color(hdr ? -1.25f : .12f, hdr ? 3.5f : .7f, x / (float)W, (x % 7) * .12f);
                        masks[y * W + x] = new Color32((byte)(x * 255 / W), 0, 0, 255);
                    }
                    original.SetPixels(colors); original.Apply(); mask.SetPixels32(masks); mask.Apply();
                    Call(layer, "AdoptStoredTexture", original); Call(layer, "EnsureTiledSource", W, H);
                    var settings = New("PaintToolSettings"); var dynamics = Get(settings, "dynamics");
                    Set(settings, "brushSize", 81f); Set(settings, "brushHardness", .1f); Set(settings, "brushSpacing", .18f);
                    Set(settings, "brushColor", hdr ? new Color(4, -.3f, 1.5f, .013f) : new Color(.8f, .4f, .2f, .013f));
                    Set(dynamics, "opacity", .47f); Set(dynamics, "flow", .35f);
                    if (mode == "stamp")
                    {
                        Set(dynamics, "blend", BlendMode.Multiply);
                        Set(dynamics, "blendApplication", Enum.Parse(Get(dynamics, "blendApplication").GetType(), "Stamp"));
                    }
                    var p = Call(settings, "GetStrokeParameters", mode == "erase", (Color?)null);
                    p = Call(p, "WithSelectionMask", mask);
                    if (mode == "wrap") p = Call(p, "WithCanvasWrap");
                    if (mode == "locked") p = Call(p, "WithWriteProtection", 5);
                    var points = new[] { new Vector2(.1f,.1f), new Vector2(.501f,.333f), new Vector2(.9f,.8f), new Vector2(.99f,.99f) };
                    var surface = (TiledPaintSurface)Get(layer, "tiledSurface");
                    var rect = new RectInt(0, 0, W, H);
                    surface.CopyRegion(rect, reference);
                    var initial = Read(reference);
                    Color[] final = null;
                    Call(layer, "BeginStroke", points[0]);
                    for (int j = 0; j < points.Length; j++)
                    {
                        // Disjoint new dabs exercise retained pixels, tile edges and wrapping.
                        for (int k = 0; k < 4; k++) Call(layer, "PaintPoint", points[j], W, H, p);
                        final = Compare(t, layer, reference, mode + " step " + j);
                    }
                    Set(dynamics, "opacity", .83f);
                    Array.Fill(masks, new Color32(80, 0, 0, 255)); mask.SetPixels32(masks); mask.Apply();
                    var frozen = Compare(t, layer, reference, mode + " frozen inputs");
                    t.True(System.Linq.Enumerable.SequenceEqual(final, frozen), mode + " retains stroke inputs");
                    bool commit = mode == "erase" || mode == "hdr" || mode == "stamp";
                    Call(layer, commit ? "EndStroke" : "CancelStroke");
                    t.True(!surface.Pending, mode + " releases pending tiles");
                    surface.CopyRegion(rect, reference);
                    t.True(System.Linq.Enumerable.SequenceEqual(commit ? final : initial, Read(reference)), mode + " exact commit or cancellation");
                }
                finally
                {
                    Call(layer, "ReleaseTransientResources");
                    if (original != null) Object.DestroyImmediate(original);
                    if (mask != null) Object.DestroyImmediate(mask);
                }
            }
        }
        finally { RenderTexture.active = previous; GL.sRGBWrite = srgb; RenderTexture.ReleaseTemporary(reference); }
    });
}
