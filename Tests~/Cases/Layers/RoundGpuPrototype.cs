using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;
using WhimTex.Tests;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using Object = UnityEngine.Object;

// Opt-in Unity Pipeline experiment. No imported assets or changes to the document renderer.
public sealed class RoundGpuPrototype : IDisposable
{
    const string Source = "Packages/com.dcfapixels.whimtex/Tests~/Cases/Layers/RoundGpuPrototype.compute";
    const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Type TypeOf(string name) => typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, F).Invoke(target, args);

    readonly ComputeShader shader;
    readonly RenderTexture previous = RenderTexture.active;
    readonly bool srgb = GL.sRGBWrite;
    readonly int cross, general, cached, compare;

    RoundGpuPrototype()
    {
        shader = (ComputeShader)typeof(ShaderUtil).GetMethod("CreateComputeShaderAsset", F, null,
            new[] { typeof(string) }, null).Invoke(null, new object[] { File.ReadAllText(Source) });
        try
        {
            cross = shader.FindKernel("Crossings");
            general = shader.FindKernel("Transform");
            cached = shader.FindKernel("CachedTransform");
            compare = shader.FindKernel("Compare");
            if (!shader.IsSupported(cross) || !shader.IsSupported(general) || !shader.IsSupported(cached) || !shader.IsSupported(compare))
                throw new InvalidOperationException("Unsupported kernel");
        }
        catch
        {
            var errors = string.Join("\n", Array.ConvertAll(ShaderUtil.GetComputeShaderMessages(shader), m => m.message + " L" + m.line));
            Object.DestroyImmediate(shader);
            throw new InvalidOperationException("Compute shader failed: " + errors);
        }
    }

    public void Dispose()
    {
        RenderTexture.active = previous;
        GL.sRGBWrite = srgb;
        Object.DestroyImmediate(shader);
    }

    static RenderTexture Scratch(int width, int height)
    {
        var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.RFloat, 0)
            { enableRandomWrite = true, sRGB = false, msaaSamples = 1 };
        var t = RenderTexture.GetTemporary(desc);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    void Compute(Texture src, RenderTexture field, int edge, int channel, int threshold)
    {
        int w = src.width, h = src.height;
        if (w > 8192 || h > 8192) throw new ArgumentOutOfRangeException();
        int transform = Math.Max(w,h) <= 4096 ? cached : general;
        var tmp = Scratch(w, h);
        try
        {
            shader.SetInt("_Width", w);
            shader.SetInt("_Height", h);
            shader.SetInt("_Threshold", threshold);
            shader.SetInt("_Edges", edge);
            shader.SetInt("_Channel", channel);
            shader.SetTexture(cross, "_Source", src);
            shader.SetTexture(cross, "_Output", tmp);
            shader.SetTexture(transform, "_Source", src);
            for (int axis = 0; axis < 2; ++axis)
            {
                shader.SetInt("_Axis", axis);
                shader.Dispatch(cross, axis == 0 ? h : w, 1, 1);

                int total = axis == 0 ? w : h;
                int span = Mathf.Min(total,512);
                // Bands span the whole search dimension. No truncation of far contours.
                var a = Scratch(axis==0 ? span : w, axis==0 ? h : span);
                RenderTexture b = null;
                try
                {
                    b = Scratch(a.width,a.height);
                    shader.SetTexture(transform, "_Seeds", a);
                    shader.SetTexture(transform, "_Output", b);
                    for (int start=0;start<total;start+=span)
                    {
                        int len = Mathf.Min(span,total-start);
                        int x = axis==0 ? start : 0, y = axis==1 ? start : 0;
                        int sw = axis==0 ? len : w, sh = axis==1 ? len : h;
                        shader.SetInt("_Start",start);
                        Graphics.CopyTexture(tmp,0,0,x,y,sw,sh,a,0,0,0,0);
                        if (axis==1) Graphics.CopyTexture(field,0,0,x,y,sw,sh,b,0,0,0,0);
                        shader.Dispatch(transform,len,1,1);
                        Graphics.CopyTexture(b,0,0,0,0,sw,sh,field,0,0,x,y);
                    }
                }
                finally { RenderTexture.ReleaseTemporary(a); if (b != null) RenderTexture.ReleaseTemporary(b); }

            }
        }
        finally { RenderTexture.ReleaseTemporary(tmp); }
    }

    string Diff(Texture expected, Texture actual)
    {
        int w = expected.width, h = expected.height;
        if (w != actual.width || h != actual.height) throw new Exception("Mismatched sizes");
        using var delta = new ComputeBuffer(4, 4);
        var data = new uint[] { 0, 0, uint.MaxValue, 0 };
        delta.SetData(data);
        shader.SetInt("_Width", w);
        shader.SetInt("_Height", h);
        shader.SetTexture(compare, "_Reference", expected);
        shader.SetTexture(compare, "_Candidate", actual);
        shader.SetBuffer(compare, "_Diff", delta);
        shader.Dispatch(compare, (w + 7) / 8, (h + 7) / 8, 1);
        delta.GetData(data);
        if (data[3] != 0) throw new Exception("Non-finite pixels " + data[3]);
        return data[0] == 0 ? "exact" : $"{data[0]}/{w*h} max={BitConverter.Int32BitsToSingle((int)data[1]):G8} first={data[2]%w},{data[2]/w}";
    }

    string Check(int w, int h, int edge, int channel, byte threshold, int pattern)
    {
        var src = new Texture2D(w,h, TextureFormat.RGBA32, false, true);
        var cpu = new Texture2D(w,h, TextureFormat.RFloat, false, true);
        var gpu = Scratch(w,h);
        try
        {
            var pixels = src.GetRawTextureData<Color32>();
            var rng = new System.Random(193);
            for (int y=0;y<h;++y)
            for (int x=0;x<w;++x)
            {
                byte a = pattern == 0 ? (byte)rng.Next(256) :
                    pattern == 1 ? (byte)(x == 0 || x == w/2 || (x > w/4 && y == h/2) ? 255 : 0) :
                    (byte)(pattern == 2 ? 0 : 255);
                pixels[y*w+x] = new Color32(a,(byte)(255-a),(byte)(a/3),a);
            }
            src.Apply(false);
            TypeOf("SdfRoundField").GetMethod("Compute",F).Invoke(null,new object[] {pixels, cpu.GetRawTextureData<float>(),
                w,h,threshold,channel,Vector2.zero,(SDFLayerBehaviour.SourceEdges)edge});
            cpu.Apply(false,true);
            Compute(src,gpu,edge,channel,threshold);
            return $"{w}x{h} edge={edge} ch={channel} t={threshold} p={pattern} " + Diff(cpu,gpu);
        }
        finally
        {
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(cpu);
            RenderTexture.ReleaseTemporary(gpu);
        }
    }

    public static string Verify()
    {
        using var p = new RoundGpuPrototype();
        if (p.Diff(Texture2D.blackTexture, Texture2D.whiteTexture) == "exact")
            throw new Exception("Comparison negative control failed");
        var lines = new List<string>();
        for (int i=0;i<4;++i)
        {
            lines.Add(p.Check(517,389,i,0,128,0));
            lines.Add(p.Check(1024,512,i,0,128,1));
            lines.Add(p.Check(7,1,i,0,128,2));
            lines.Add(p.Check(1,13,i,0,128,3));
        }
        for (int c=0;c<=4;++c) lines.Add(p.Check(213,127,0,c,(byte)(c*60),0));
        lines.Add(p.Check(1021,909,0,4,127,0));
        lines.Add(p.Check(8192,33,0,0,128,0));
        lines.Add(p.Check(133,4567,2,0,128,0));
        lines.Add(p.Check(195,321,3,0,255,0));
        lines.Add(p.Check(4096,127,1,0,128,1));
        foreach (string line in lines)
            if (!line.EndsWith(" exact",StringComparison.Ordinal)) throw new Exception(line);
        return TestContext.Result("passed",lines.Count+1,string.Join("\n",lines)).ToJson();
    }

    sealed class Paint : IDisposable
    {
        readonly WhimTexDocument doc = ScriptableObject.CreateInstance<WhimTexDocument>();
        readonly DrawingLayerBehaviour drawing = new DrawingLayerBehaviour();
        readonly SDFLayerBehaviour sdf = new SDFLayerBehaviour { maxDistanceNormalization = 32,
            encoding = SDFLayerBehaviour.OutputEncoding.LinearData };
        readonly object settings = Activator.CreateInstance(TypeOf("PaintToolSettings"), true);
        readonly object parameters, region;
        readonly int side;
        readonly Texture2D fence = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
        readonly FieldInfo field = typeof(DistanceFieldLayerBehaviour).GetField("field",F);
        readonly FieldInfo receiver = TypeOf("DistanceFieldTiming").GetField("receiver",F);
        readonly Action<string,double> saved;
        readonly RoundGpuPrototype owner;
        readonly IDisposable cache = NewCache();
        int solves, presents;
        static IDisposable NewCache() => (IDisposable)Activator.CreateInstance(TypeOf("EffectRenderCache"),true);

        public Paint(RoundGpuPrototype prototype, int size)
        {
            owner = prototype;
            side = size;
            saved = (Action<string,double>)receiver.GetValue(null);
            try
            {
                doc.hideFlags = HideFlags.HideAndDontSave;
                doc.width = doc.height = size;
                doc.layers.Add(sdf.Owner);
                doc.layers.Add(drawing.Owner);
                Call(drawing,"InitializeCanvas",size,size);
                Call(doc,"NormalizeModel");
                Call(doc,"GetPaintTransform",drawing.Owner);
                settings.GetType().GetField("brushSize",F).SetValue(settings,128f);
                settings.GetType().GetField("brushColor",F).SetValue(settings,Color.white);
                parameters = Call(settings,"GetStrokeParameters",false,(Color?)null);
                region = Activator.CreateInstance(TypeOf("CanvasRenderRegion"),F,null,
                    new object[] { new RectInt(0,0,size,size),size/1024 },null);
                receiver.SetValue(null,saved + (Action<string,double>)Observe);
            }
            catch { Dispose(); throw; }
        }

        void Observe(string phase, double ms)
        {
            if (phase == "field.total") solves++;
            if (phase == "output.submit") presents++;
        }

        void Stamp(float x, float y) => Call(drawing,"PaintPoint",new Vector2(x,y),side,side,parameters);

        void Begin()
        {
            Call(drawing,"BeginStroke",new Vector2(.1f,.1f));
            for (int i=0;i<36;++i) Stamp((i+.5f)/36, ((i*17)%36+.5f)/36);
        }

        // Generate the same native input strips as BuildDocumentDistance, keeping
        // the RGBA8 conversion on the GPU even when the document exceeds 2K.
        void Encode(RenderTexture encoded)
        {
            var hdr = (Material)TypeOf("WhimTexMaterials").GetProperty("Hdr",F).GetValue(null);
            int rows = side == 2048 ? side : 2048 * 1024 / side;
            var view = typeof(WhimTexDocument).GetField("renderingViewport",F);
            var to = typeof(WhimTexDocument).GetField("viewportToCanvas",F);
            var from = typeof(WhimTexDocument).GetField("canvasToViewport",F);
            object oldTo = to.GetValue(doc), oldFrom = from.GetValue(doc), oldView = view.GetValue(doc);
            var old = RenderTexture.active;
            var stripe = RenderTexture.GetTemporary(side,rows,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            try
            {
                view.SetValue(doc, rows != side);
                for (int y=0; y<side; y+=rows)
                {
                    var m = ProjectiveMatrix.Translate(0,(double)y/side) * ProjectiveMatrix.Scale(1,(double)rows/side);
                    m.TryInverse(out var inverse);
                    to.SetValue(doc,m);
                    from.SetValue(doc,inverse);
                    var input = (RenderTexture)Call(doc,"RenderEffectInput",sdf,doc.layers,0,side,rows,1f,new HashSet<Layer>());
                    try
                    {
                        hdr.SetFloat("_Saturate",1f);
                        hdr.SetFloat("_Encode",1f);
                        hdr.SetFloat("_UseChannelMapping",0f);
                        Graphics.Blit(input,stripe,hdr,0);
                        Graphics.CopyTexture(stripe,0,0,0,0,side,rows,encoded,0,0,0,y);
                    }
                    finally { RenderTexture.ReleaseTemporary(input); }
                }
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(stripe);
                view.SetValue(doc,oldView); to.SetValue(doc,oldTo); from.SetValue(doc,oldFrom);
            }
        }

        // Reuse the resident texture of this isolated layer. Check that the
        // standard Canvas path accepts the new key without running the CPU solver.
        void PrepareGpu()
        {
            var output = Scratch(side,side);
            try
            {
                var encoded = RenderTexture.GetTemporary(side,side,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                try
                {
                    Encode(encoded);

                    owner.Compute(encoded,output,0,0,128);
                }
                finally { RenderTexture.ReleaseTemporary(encoded); }
                object spec = Call(sdf,"Describe",1f);
                ulong key = (ulong)Call(spec,"Stamp",Call(doc,"DistanceInputStamp",sdf),side,side);
                var result = (Texture2D)field.GetValue(sdf);
                if (result == null)
                {
                    result = new Texture2D(side,side,TextureFormat.RFloat,false,true)
                        { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    result.Apply(false,true);
                    if (!(bool)Call(sdf,"RetainField",doc,result,key,false))
                    {
                        Object.DestroyImmediate(result);
                        throw new Exception("No resident field");
                    }
                }
                Graphics.CopyTexture(output,result);
                typeof(DistanceFieldLayerBehaviour).GetField("version",F).SetValue(sdf,key);

            }
            finally { RenderTexture.ReleaseTemporary(output); }
        }

        RenderTexture Canvas(bool gpu, IDisposable activeCache)
        {
            solves = presents = 0;
            if (gpu) PrepareGpu();
            var rt = (RenderTexture)Call(doc,"RenderCanvasViewport",region,activeCache,true,drawing);
            if (solves == (gpu ? 0 : 1) && presents == 1) return rt;
            RenderTexture.ReleaseTemporary(rt);
            throw new Exception($"gpu={gpu} unexpected CPU solves={solves} presents={presents}");
        }

        void Wait(RenderTexture rt)
        {
            var old = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                fence.ReadPixels(new Rect(0,0,1,1),0,0,false);
            }
            finally { RenderTexture.active = old; }
        }

        string Match(RenderTexture gpu, Vector2 latest)
        {
            using var fresh = NewCache();
            var savedField = Scratch(side,side);
            RenderTexture cpu = null;
            try
            {
                Graphics.CopyTexture((Texture)field.GetValue(sdf),savedField);
                // Check for actual painted and empty pixels as well as agreement.
                var old = RenderTexture.active;
                try
                {
                    RenderTexture.active = savedField;
                    fence.ReadPixels(new Rect((int)(latest.x*side),(int)(latest.y*side),1,1),0,0,false);
                    if (!(fence.GetPixel(0,0).r < 0)) throw new Exception("Missing painted center");
                    fence.ReadPixels(new Rect(side-1,0,1,1),0,0,false);
                    if (!(fence.GetPixel(0,0).r > 0)) throw new Exception("Missing background");
                }
                finally { RenderTexture.active = old; }
                Call(sdf,"ForgetField");
                cpu = Canvas(false,fresh);
                return "field " + owner.Diff((Texture)field.GetValue(sdf),savedField)
                    + " canvas " + owner.Diff(cpu,gpu);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(savedField);
                if (cpu != null) RenderTexture.ReleaseTemporary(cpu);
            }
        }

        public string Series(bool gpu, int samples, bool mirror)
        {
            var rows = new List<string>();
            try
            {
                Begin();
                for (int i=-2; i<samples; i++)
                {
                    var point = new Vector2(.23f + (i+2)*.039f, .5f + (mirror ? -.06f : .06f)*Mathf.Sin(i));
                    var clock = Stopwatch.StartNew();
                    Stamp(point.x,point.y);
                    var image = Canvas(gpu,cache);
                    try
                    {
                        Wait(image);
                        clock.Stop();

                        if (i>=0) rows.Add(clock.Elapsed.TotalMilliseconds.ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
                        if (gpu && i == samples-1)
                        {
                            string result = Match(image,point);
                            if (result != "field exact canvas exact") throw new Exception(result);
                            rows.Add(result);
                        }
                    }
                    finally { RenderTexture.ReleaseTemporary(image); }
                }
            }
            finally { Call(drawing,"CancelStroke"); }
            return (gpu ? "GPU " : "CPU ") + string.Join(", ",rows);
        }

        public void Dispose()
        {
            receiver.SetValue(null,saved);
            cache.Dispose();
            Call(settings,"ReleasePresetTip");
            Object.DestroyImmediate(doc);
            Object.DestroyImmediate(fence);
        }
    }

    // Two warm-up stamps per series. Alternate order to expose residency effects.
    public static string Benchmark(int side)
    {
        if (side != 2048 && side != 4096 && side != 8192) throw new ArgumentOutOfRangeException();
        const int samples = 7;
        using var p = new RoundGpuPrototype();
        using var f = new Paint(p,side);
        string[] rows = { f.Series(false,samples,false), f.Series(true,samples,false),
            f.Series(true,samples,true), f.Series(false,samples,true) };
        return TestContext.Result("passed",4*(samples+2)+8,
            $"{side}x{side} on {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType}, completed frames in ms\n"
            + string.Join("\n",rows)).ToJson();
    }
}
