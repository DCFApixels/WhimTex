// Independent migrated assertions; compiled and executed only by the parent runner.
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using WhimTex.Tests;
using WhimTex.Tests.UnityD;
public static class TiledCanvasTests
{
public static string Run() => TestContext.Run("TiledCanvasTests", context => { using (var fixture = new MigrationD()) Execute(context, fixture); });
private static void Execute(TestContext context, MigrationD fixture)
{
// Opt-in eval body after manual Unity compilation and shader import.
// Temporary objects only; no saved assets, visible windows, preferences, or Undo changes.
const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
const System.Reflection.BindingFlags StaticHidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
var layerType = typeof(DCFApixels.WhimTex.DrawingLayerBehaviour);
var utility = layerType.Assembly.GetType("DCFApixels.WhimTex.TiledCanvasUtility", true);
object MathCall(string name, params object[] args) => utility.GetMethod(name, StaticHidden).Invoke(null, args);
object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);
// Read the committed Half tiles without rounding faint coverage to an 8-bit alpha.
NativeArray<Color> Source(DCFApixels.WhimTex.DrawingLayerBehaviour drawing) =>
    (NativeArray<Color>)Call(drawing, "ReadSourcePixels", Allocator.Temp);
void Check(bool condition, string message) { context.True(condition, message); }
Vector2 ToSource(Vector2 uv, DCFApixels.WhimTex.TextureTransform transform, int width, int height) =>
    (Vector2)MathCall("ToSource", uv, transform, width, height);
Vector2 ToDocument(Vector2 uv, DCFApixels.WhimTex.TextureTransform transform, int width, int height) =>
    (Vector2)MathCall("ToDocument", uv, transform, width, height);
var transforms = new List<DCFApixels.WhimTex.TextureTransform>();
foreach (float angle in new[] { 0f, 37f, 90f, 173f })
foreach (var scale in new[] { Vector2.one, new Vector2(2f,0.6f), new Vector2(-1.5f,2f), new Vector2(0.1f,8f) })
{
    var transform = DCFApixels.WhimTex.TextureTransform.Default;
    transform.rotation = angle;
    transform.scale = scale;
    transform.position = new Vector2(11f,-7f);
    transform.pivot = new Vector2(0.3f,0.6f);
    transforms.Add(transform);
    foreach (var uv in new[] { new Vector2(-2.7f,4.3f), Vector2.zero, new Vector2(0.2f,0.8f), Vector2.one })
        Check((ToDocument(ToSource(uv, transform, 128,64), transform, 128,64) - uv).sqrMagnitude < 0.0000001f,
            "Transformed tiled coordinates round-trip outside the primary canvas");
    object[] basis = { transform, 128, 64, Vector2.zero, Vector2.zero };
    MathCall("GetPeriodBasis", basis);
    Vector2 u = (Vector2)basis[3], v = (Vector2)basis[4];
    Check(u.sqrMagnitude <= v.sqrMagnitude * 1.00001f && Mathf.Abs(Vector2.Dot(u,v)) <= u.sqrMagnitude * 0.50001f,
        "Period basis is reduced for reliable nearest-copy selection");
    foreach (var delta in new[] { new Vector2(5,7), new Vector2(-61,73), new Vector2(131,-27) })
    {
        Vector2 nearest = (Vector2)MathCall("NearestPeriodicDelta", delta, u, v);
        for (int a = -3; a <= 3; a++)
        for (int b = -3; b <= 3; b++)
            Check(nearest.sqrMagnitude <= (nearest + a*u + b*v).sqrMagnitude + 0.01f,
                "Nearest periodic point minimizes source-space brush distance");
    }
}

var previousActive = RenderTexture.active;
try
{
    foreach (bool erase in new[] { false, true })
    foreach (float hardness in new[] { 0f, 1f })
    foreach (float size in new[] { 18f, 300f })
    {
        var layer = new DCFApixels.WhimTex.DrawingLayerBehaviour
        {
            brushColor = new Color(1f,0.25f,0.1f,0.5f), brushSize = size, brushHardness = hardness
        };
        try
        {
            if (erase)
            {
                var pixels = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                Call(layer, "AdoptStoredTexture", pixels);
                var data = pixels.GetRawTextureData<Color32>();
                for (int i = 0; i < data.Length; i++) data[i] = new Color32(255,255,255,255);
                pixels.Apply(false, false);
            }
            else Call(layer, "InitializeCanvas", 64, 64);
            var parameters = Call(layer, "GetStrokeParameters", erase);
            parameters = Call(parameters, "WithCanvasWrap");
            Call(layer, "PaintPoint", new Vector2(3f,-2f), 64, 64, parameters);
            Call(layer, "SyncSurfaceToTexture");
            using var actual = Source(layer);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float dx = Mathf.Min(x+0.5f,64-x-0.5f), dy = Mathf.Min(y+0.5f,64-y-0.5f);
                float radius = new Vector2(dx,dy).magnitude * 2f / size;
                // PaintBrush.shader uses a one-pixel AA edge (DECISIONS: round brush AA).
                // This untransformed unit-pixel grid has normalized tip derivatives 2 / size.
                float pixelWidth = 2f / size;
                float halfPixel = Mathf.Max(pixelWidth * 0.5f, 0.00001f);
                float inner = Mathf.Min(hardness, 1f - halfPixel);
                float outer = Mathf.Max(1f, hardness + halfPixel);
                float t = Mathf.Clamp01((radius - inner) / (outer - inner));
                float alpha = 0.5f * (1f - t*t*(3f-2f*t)) *
                    Mathf.Clamp01(4f / Mathf.Max(pixelWidth * pixelWidth, 0.00001f));
                if (erase) alpha = 1f-alpha;
                context.Near(alpha, actual[y*64+x].a, 0.012f, $"Wrapped corner coverage differs at {x},{y}, size={size}, hardness={hardness}, erase={erase}.");
            }
            Check(actual[0].a == actual[63].a && actual[0].a == actual[63*64].a && actual[0].a == actual[4095].a,
                "Corner footprint reaches all four corners with equal coverage");
            Check(RenderTexture.active == previousActive, "Wrapped brush restores the active render target");
        }
        finally { Call(layer, "ReleaseTransientResources"); }
    }

    foreach (var transform in transforms)
    {
        var layer = new DCFApixels.WhimTex.DrawingLayerBehaviour
        { transform = transform, brushColor = Color.white, brushSize = 12f, brushHardness = 0f };
        try
        {
            var parameters = Call(Call(layer, "GetStrokeParameters", false), "WithCanvasWrap");
            Vector2 source = ToSource(new Vector2(2.98f,-1.98f), transform, 128,64);
            Call(layer, "PaintPoint", source, 128,64,parameters);
            Call(layer, "SyncSurfaceToTexture");
            using var actual = Source(layer);
            for (int y=0; y<64; y++)
            for (int x=0; x<128; x++)
            {
                Vector2 uv = new Vector2((x+0.5f)/128f,(y+0.5f)/64f);
                Vector2 doc = ToDocument(uv,transform,128,64);
                float expected = 0;
                if (doc.x>=0 && doc.x<1 && doc.y>=0 && doc.y<1)
                {
                    Vector2 delta=doc-new Vector2(.98f,.02f);
                    delta-=new Vector2(Mathf.Floor(delta.x+.5f),Mathf.Floor(delta.y+.5f));
                    Vector2 nearest=Vector2.Scale(delta,new Vector2(128,64));
                    float t = Mathf.Clamp01(nearest.magnitude/6f);
                    expected = 1f-t*t*(3f-2f*t);
                }
                context.Near(expected, actual[y*128+x].a, 0.025f, $"Transformed seam coverage differs at {x},{y}; scale={transform.scale}, rotation={transform.rotation}.");
            }
            Check(layer.transform.scale == transform.scale && layer.transform.position == transform.position && layer.transform.rotation == transform.rotation,
                "Wrapped painting preserves editable transforms");
        }
        finally { Call(layer,"ReleaseTransientResources"); }
    }

    foreach (var axis in new[] { Vector2.right, Vector2.up, Vector2.one })
    foreach (int size in new[] { 3, 96 })
    {
        var line = new DCFApixels.WhimTex.DrawingLayerBehaviour { brushSize=size, brushHardness=1, brushColor=Color.white };
        try
        {
            var parameters = Call(Call(line,"GetStrokeParameters",false),"WithCanvasWrap");
            var start = Vector2.one * .5f + axis * .45f;
            Call(line,"PaintSegment",start,start + axis * .1f,64,64,true,parameters);
            Call(line,"SyncSurfaceToTexture");
            using var pixels = Source(line);
            int Pixel(int i) => (axis.y == 0 ? 32 : i) * 64 + (axis.x == 0 ? 32 : i);
            Check(pixels[Pixel(0)].a > .9f && pixels[Pixel(63)].a > .9f, "Continuous strokes cross the seam");
            // A 96 px hard dab covers even the farthest corner of a repeating 64 px square.
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                if (size == 96)
                    context.Equal(1f, pixels[y*64+x].a, $"Unexpected gap in wide brush at {x},{y}, axis={axis}");
                else if ((axis.x != 0 && x >= 8 && x < 56) || (axis.y != 0 && y >= 8 && y < 56))
                    context.Equal(0f, pixels[y*64+x].a, $"Unexpected coverage away from the seam at {x},{y}, axis={axis}");
        }
        finally { Call(line,"ReleaseTransientResources"); }
    }
}
finally { RenderTexture.active = previousActive; }
return;

}
}

