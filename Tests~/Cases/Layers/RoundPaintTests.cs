using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using DCFApixels.WhimTex;
using Unity.Collections;
using WhimTex.Tests;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class RoundPaintTests : IDisposable
{
    const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static Type Package(string name) => typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, F).Invoke(target, args);
    static IDisposable NewCache() => (IDisposable)Activator.CreateInstance(Package("EffectRenderCache"), true);
    readonly RenderTexture previous = RenderTexture.active;
    readonly bool srgb = GL.sRGBWrite;
    readonly WhimTexDocument doc = ScriptableObject.CreateInstance<WhimTexDocument>();
    readonly DrawingLayerBehaviour drawing = new DrawingLayerBehaviour();
    readonly SDFLayerBehaviour sdf = new SDFLayerBehaviour { encoding = SDFLayerBehaviour.OutputEncoding.LinearData };
    readonly object settings = Activator.CreateInstance(Package("PaintToolSettings"), true);
    readonly FieldInfo timing = Package("DistanceFieldTiming").GetField("receiver", F);
    readonly Action<string, double> saved;
    readonly Texture2D fence = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
    readonly IDisposable cache = NewCache();
    readonly int side;
    readonly object brush, region;
    int builds, patches, uploads, checks;
    double read, solve, upload;

    RoundPaintTests(int size, int diameter = 128)
    {
        side = size;
        saved = (Action<string, double>)timing.GetValue(null);
        try
        {
            doc.hideFlags = HideFlags.HideAndDontSave;
            doc.width = doc.height = side;
            doc.layers.Add(sdf.Owner);
            doc.layers.Add(drawing.Owner);
            Call(drawing, "InitializeCanvas", side, side);
            Call(doc, "NormalizeModel");
            Call(doc, "GetPaintTransform", drawing.Owner);
            settings.GetType().GetField("brushSize", F).SetValue(settings, (float)diameter);
            settings.GetType().GetField("brushColor", F).SetValue(settings, Color.white);
            brush = Call(settings, "GetStrokeParameters", false, (Color?)null);
            region = Activator.CreateInstance(Package("CanvasRenderRegion"), F, null,
                new object[] { new RectInt(0, 0, side, side), Math.Max(1, side / 1024) }, null);
            timing.SetValue(null, saved + (Action<string, double>)Observe);
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        timing.SetValue(null, saved);
        cache.Dispose();
        Call(settings, "ReleasePresetTip");
        Object.DestroyImmediate(doc);
        Object.DestroyImmediate(fence);
        GL.sRGBWrite = srgb;
        RenderTexture.active = previous;
    }

    void Observe(string stage, double ms)
    {
        if (stage == "field.total") { builds++; solve += ms; }
        if (stage == "field.patch") patches++;
        if (stage == "input.readback") read += ms;
        if (stage == "output.upload") { uploads++; upload += ms; }
    }

    void Stamp(float x, float y, object parameters = null) =>
        Call(drawing, "PaintPoint", new Vector2(x,y), side, side, parameters ?? brush);

    RenderTexture Canvas(IDisposable activeCache)
    {
        builds = patches = uploads = 0;
        read = solve = upload = 0;
        return (RenderTexture)Call(doc, "RenderCanvasViewport", region, activeCache, true, drawing);
    }

    void Wait(RenderTexture rt)
    {
        RenderTexture.active = rt;
        try { fence.ReadPixels(new Rect(0,0,1,1), 0, 0, false); }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); }
    }

    Texture2D Snapshot(RenderTexture rt, TextureFormat format)
    {
        var copy = new Texture2D(rt.width, rt.height, format, false, true);
        try
        {
            RenderTexture.active = rt;
            copy.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
            return copy;
        }
        catch { Object.DestroyImmediate(copy); throw; }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); }
    }

    Texture2D NativeField()
    {
        var src = (Texture2D)typeof(SDFLayerBehaviour).BaseType.GetField("field", F).GetValue(sdf);
        var rt = RenderTexture.GetTemporary(side, side, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
        try { Graphics.CopyTexture(src, rt); }
        catch { RenderTexture.ReleaseTemporary(rt); throw; }
        return Snapshot(rt, TextureFormat.RFloat);
    }

    static void Same(Texture2D a, Texture2D b, string label, float limit = float.PositiveInfinity)
    {
        var x = a.GetRawTextureData<float>().AsReadOnlySpan();
        var y = b.GetRawTextureData<float>().AsReadOnlySpan();
        if (x.Length != y.Length) throw new Exception(label + " dimensions changed");
        for (int i=0; i<x.Length; i++)
        {
            if (x[i] == y[i] || x[i] >= limit && y[i] >= limit || x[i] <= -limit && y[i] <= -limit) continue;
            throw new Exception($"{label} component {i} differs: {x[i]:R} vs {y[i]:R}");
        }
    }

    void Compare(string label, bool unchanged = true)
    {
        Texture2D actual = null, expected = null, field = null, reference = null;
        try
        {
            actual = Snapshot(Canvas(cache), TextureFormat.RGBAFloat);
            if (unchanged && (builds != 0 || uploads != 0)) throw new Exception("Unchanged input rebuilt " + label);
            field = NativeField();
            Call(sdf,"ForgetField");
            using var fresh = NewCache();
            expected = Snapshot(Canvas(fresh), TextureFormat.RGBAFloat);
            if (builds != 1 || patches != 0) throw new Exception("Missing full reference " + label);
            reference = NativeField();
            Same(field, reference, side + " " + label + " native", sdf.maxDistanceNormalization > 0 ?
                sdf.maxDistanceNormalization : float.PositiveInfinity);
            Same(actual, expected, side + " " + label + " canvas");
            checks += 2;
        }
        finally
        {
            Object.DestroyImmediate(actual); Object.DestroyImmediate(expected);
            Object.DestroyImmediate(field); Object.DestroyImmediate(reference);
        }
    }

    string Measure(float distance, int count)
    {
        sdf.maxDistanceNormalization = distance;
        Call(drawing, "BeginStroke", new Vector2(.1f, .1f));
        var times = new List<string>();
        int incremental = 0;
        try
        {
            for (int i=0; i<36; i++) Stamp((i+.5f)/36, ((i*17)%36+.5f)/36);
            for (int i=-2; i<count; i++)
            {
                var clock = Stopwatch.StartNew();
                Stamp(.23f + (i+2)*.039f, .5f + .06f*Mathf.Sin(i));
                Wait(Canvas(cache));
                clock.Stop();
                if (builds != 1 || uploads != 1)
                    throw new Exception($"Unexpected field builds={builds} uploads={uploads}");
                checks++;
                if (i < 0) continue;
                incremental += patches;
                times.Add(string.Format(CultureInfo.InvariantCulture, "{0:F3}/{1:F3}/{2:F3}/{3:F3}",
                    clock.Elapsed.TotalMilliseconds, read, solve, upload));
            }
            if (incremental != count) throw new Exception($"Only {incremental}/{count} local updates");
            Compare($"side={side} range={distance}");
        }
        finally { Call(drawing, "CancelStroke"); }
        return $"size={side} range={distance} patches={incremental} total/read/solve/upload(ms) " + string.Join(" ",times);
    }

    void Expect(string label, bool local)
    {
        Wait(Canvas(cache));
        if (builds != 1 || uploads != 1 || patches != (local ? 1 : 0))
            throw new Exception($"{label}: {builds} solves, {uploads} uploads, {patches} patches");
        Compare(label);
    }

    void Scenarios()
    {
        sdf.maxDistanceNormalization = 24;
        Call(drawing, "BeginStroke", new Vector2(.1f, .1f));
        try
        {
            Stamp(.1f,.1f);
            Expect("initial", false);
            for (int i=0; i<12; i++) Stamp(.2f + i * .013f, .35f);
            Wait(Canvas(cache));
            if (builds != 1 || uploads != 1 || patches != 1) throw new Exception("Multiple dabs must coalesce");
            sdf.maxDistanceNormalization = 256;
            Expect("widen range after local solve", false);
            sdf.maxDistanceNormalization = 24;
            sdf.encoding = SDFLayerBehaviour.OutputEncoding.Gradient;
            Stamp(.35f,.35f); Stamp(.43f,.37f); Stamp(.4f,.35f);
            Expect("three dabs and gradient", true);
            Stamp(.998f,.008f);
            Expect("edge", true);
            sdf.threshold = 70;
            Stamp(.39f,.38f);
            Expect("new threshold", false);
            sdf.sourceEdges = SDFLayerBehaviour.SourceEdges.Repeat;
            Stamp(.007f,.17f);
            Expect("periodic seam", false);
            sdf.sourceEdges = SDFLayerBehaviour.SourceEdges.Mirror;
            sdf.maxDistanceNormalization = 0;
            Stamp(.8f,.65f);
            Expect("global mirror", false);
            Stamp(.87f,.98f); Stamp(.91f,.99f);
            Expect("unbounded near edge", true);
            foreach (var channel in new[] { SDFLayerBehaviour.SourceChannel.Red, SDFLayerBehaviour.SourceChannel.Green,
                SDFLayerBehaviour.SourceChannel.Blue, SDFLayerBehaviour.SourceChannel.Luminance })
            {
                sdf.sourceChannel = channel;
                sdf.maxDistanceNormalization = channel == SDFLayerBehaviour.SourceChannel.Luminance ? 32 : 0;
                Wait(Canvas(cache));
                Stamp(.15f * (int)channel, .82f);
                Expect(channel.ToString(), true);
            }
            sdf.sourceChannel = SDFLayerBehaviour.SourceChannel.Alpha;
            sdf.maxDistanceNormalization = 0;
            Wait(Canvas(cache));
            Stamp(.5f,.5f);
            Expect("cross native readback bands", true);
            for (int i=0; i<70; ++i) Stamp(.5f,.6f + i * .001f);
            Expect("missing change history", false);
            // Commit the private GPU surface directly. Do not register editor Undo
            // or modify the user's global redo history to seed the erase test.
            var surface = drawing.GetType().GetField("tiledSurface",F).GetValue(drawing);
            ((IDisposable)Call(surface,"Commit")).Dispose();
            Call(drawing, "CancelStroke");
            Expect("published surface", false);
            settings.GetType().GetField("brushSize",F).SetValue(settings, 90f);
            var eraser = Call(settings, "GetStrokeParameters", true, (Color?)null);
            Call(drawing,"BeginStroke",new Vector2(.8f,.65f));
            Stamp(.8f,.65f, eraser);
            Expect("remove closest contour", true);
            var native = NativeField();
            try
            {
                if (!(native.GetPixel((int)(.8f * side), (int)(.65f * side)).r > 0))
                    throw new Exception("Erase did not remove the painted center");
            }
            finally { Object.DestroyImmediate(native); }
        }
        finally { Call(drawing,"CancelStroke"); }
        Expect("cancel erase", false);
    }

    public static string Verify()
    {
        int total = 0;
        foreach (int side in new[] { 1024, 1021, 2053 })
        {
            using var f = new RoundPaintTests(side, 35);
            f.Scenarios();
            total += f.checks;
        }
        return TestContext.Result("passed", total,
            "Fresh full native fields and RGBA canvases matched on 1024, 1021 and 2053, including erasure and cancellation.").ToJson();
    }

    public static string Benchmark(int size)
    {
        if (size != 2048 && size != 4096 && size != 8192) throw new ArgumentOutOfRangeException();
        using var fixture = new RoundPaintTests(size);
        string timings = fixture.Measure(32, 7) + "\n" + fixture.Measure(0, 7);
        return TestContext.Result("passed", fixture.checks, SystemInfo.graphicsDeviceName + " " +
            SystemInfo.graphicsDeviceType + "\n" + timings).ToJson();
    }
}
