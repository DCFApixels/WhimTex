using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class TypedVectorStorageTests
{
    const string Folder = "Temp/WhimTex/TypedVectorStorage";
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Type Model(string name) => typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(object target, string method, params object[] args)
    {
        var type = target as Type ?? target.GetType();
        try { return type.GetMethod(method, Flags).Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException error) when (error.InnerException != null)
        { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    static byte[] Write(WhimTexDocument document, WhimTexDocumentContainer container)
        => (byte[])Call(Model("WhimTexDocumentSerializer"), "Serialize", document, container);
    static WhimTexDocument Read(byte[] bytes, WhimTexDocumentContainer container)
    {
        object value = Call(Model("WhimTexDocumentSerializer"), "Deserialize", bytes, container, typeof(WhimTexDocument), null, false);
        return (WhimTexDocument)value.GetType().GetProperty("Model", Flags).GetValue(value);
    }
    public static WhimTexDocument Fixture(int copies = 4, int only = -1)
    {
        var doc=ScriptableObject.CreateInstance<WhimTexDocument>();
        doc.hideFlags=HideFlags.HideAndDontSave;doc.width=32;doc.height=24;doc.outputSrgb=false;
        for(int c=0;c<copies;c++)for(int i=0;i<4;i++)
        {
            if(only>=0 && i!=only)continue;
            LayerBehaviour value=i switch {
                0 => Vector(),
                1 => new SDFLayerBehaviour {threshold=173,miterLimit=5.5f,contourMergeDistance=.125f,
                    sourceOffset=new Vector2(.01f,-.02f),contourOffset=.15f,maxDistanceNormalization=8,
                    insideDistance=2.25f,outsideDistance=3.5f,profile=new AnimationCurve(new Keyframe(0,.1f,.25f,.25f),new Keyframe(.45f,.7f,1,1),new Keyframe(1,.95f,0,0)) {preWrapMode=WrapMode.ClampForever,postWrapMode=WrapMode.PingPong}},
                2 => new OutlineLayerBehaviour {miterLimit=7,outlineColor=new Color(.3f,.7f,1.2f,.8f),outlineWidth=2.75f,outlineSoftness=.6f,outlineOffset=.2f,fillCenter=true,fillColor=new Color(.6f,.3f,.1f,.4f)},
                _ => new PendingLayerBehaviour()
            };
            if(value is PendingLayerBehaviour) value.GetType().GetField("jobId",Flags).SetValue(value,"owned-job-"+c);
            var layer=new Layer(value) {layerName="Typed vector owner "+c+"/"+i};
            if(value is TargetedLayerBehaviour targeted) {
                var input=new Layer(new ShapeLayerBehaviour {kind=ShapeLayerBehaviour.ShapeKind.Polygon,sides=5}) {layerName="Source "+c+"/"+i};
                Call(input,"AssignNewId");input.transform.scale=new Double2(.7,.7);doc.layers.Add(input);
                targeted.inputMode=EffectInputMode.Specific;targeted.TargetLayerId=input.Id;
            }
            doc.layers.Add(layer);
        }
        Call(doc,"NormalizeModel");return doc;
    }
    static VectorLayerBehaviour Vector()
    {
        var shape=new VectorShape {name="Curved rings",fillMode=VectorFillMode.RadialGradient,fillColor=new Color(.4f,.3f,.7f,.8f),
            gradientStart=new Vector2(.2f,.3f),gradientEnd=new Vector2(.8f,.9f),gradientRepetitions=1.75f,
            stroke=true,strokeMode=VectorFillMode.Freeform,strokeWidth=.7f,join=VectorStrokeJoin.Round,
            strokeGradientStart=new Vector2(.1f,.2f),strokeGradientEnd=new Vector2(.9f,.6f),strokeGradientRepetitions=2.25f,
            dashPattern=new List<float>{3,1.5f},dashOffset=.3f,dashPatternRelative=true};
        for(int c=0;c<4;c++) {
            var contour=new VectorContour {closed=c!=3};
            float r=.42f-.07f*c;
            for(int n=0;n<64;n++) {
                float angle=2*Mathf.PI*n/64;var radial=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var tangent=new Vector2(-radial.y,radial.x)*(.012f-.001f*c);
                contour.points.Add(new VectorPoint(new Vector2(.5f,.5f)+radial*r) {inTangent=-tangent,outTangent=tangent,tangentMode=VectorTangentMode.Mirrored});
            }
            shape.contours.Add(contour);
        }
        var mask=new byte[32*24];for(int i=0;i<mask.Length;i++)mask[i]=(byte)(i*17);
        return new VectorLayerBehaviour {referenceSize=new Vector2(64,48),feather=.35f,featherPosition=VectorFeatherPosition.Centered,
            shapes=new List<VectorShape>{shape},brushDraft=new VectorBrushDraft {width=32,height=24,coverage=mask,
                tolerance=1.25f,expansion=.5f,frame=new Rect(.1f,.2f,.8f,.7f),shapeId=shape.id}};
    }
    public static string RenderBefore() => TestContext.Run("Frozen vector/SDF/Outline/Pending rendering before typed transfer",t=> {
        Directory.CreateDirectory(Folder);
        for(int i=0;i<4;i++) {
            string path=Folder+"/render-"+i;
            if(File.Exists(path+".rgba"))throw new IOException("Refusing to replace render evidence.");
            var doc=Fixture(1,i);Texture2D image=null;
            try {
                image=doc.ComposeCanvas();var pixels=image.GetPixels();
                using(var stream=File.Create(path+".rgba"))using(var writer=new BinaryWriter(stream))
                    foreach(var p in pixels) {writer.Write(p.r);writer.Write(p.g);writer.Write(p.b);writer.Write(p.a);}
                using var container=new WhimTexDocumentContainer();
                File.WriteAllBytes(path+".bin",Write(doc,container));File.WriteAllText(path+"-model.json",Full(doc));
                t.Equal(0,container.Names.Count,"Fixture has no external blocks");
            } finally { if(image!=null)Object.DestroyImmediate(image);Object.DestroyImmediate(doc); }
        }
    });
    static string Full(WhimTexDocument document) => WhimTexDocumentJson.Write(document,
        new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full }).Json;
    [Serializable] public struct Sample { public double ms; public long allocationBytes; public int allocationEvents; }
    [Serializable] public sealed class Measurements
    {
        public string label; public int bytes; public Sample firstWrite, firstReadAfterWrite, coldRead;
        public double warmWriteMs, warmReadMs; public Sample warmWriteAllocation, warmReadAllocation;
    }
    sealed class Meter : IDisposable
    {
        ProfilerRecorder events = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 2097152, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        ProfilerRecorder bytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        readonly Stopwatch watch = new Stopwatch(); long initial;
        internal void Start() { if (!events.Valid || !bytes.Valid) throw new IOException("Allocation recorders unavailable."); events.Reset(); events.Start(); initial = bytes.CurrentValue; watch.Restart(); }
        internal Sample Stop()
        {
            watch.Stop(); long allocated = bytes.CurrentValue-initial; events.Stop();
            if (allocated < 0 || events.Count >= events.Capacity) throw new IOException("Allocation interval overflowed.");
            return new Sample { ms=watch.Elapsed.TotalMilliseconds, allocationBytes=allocated, allocationEvents=events.Count };
        }
        public void Dispose() { events.Dispose(); bytes.Dispose(); }
    }
    public static string Before() => Benchmark("before-vectorowners");
    public static string After() => Benchmark("after-vectorowners");
    public static string ColdBefore() => ColdRead("before-vectorowners");
    public static string ColdAfter() => ColdRead("after-vectorowners", "");
    static string Benchmark(string label) => TestContext.Run("Typed owner storage measurements: " + label, t =>
    {
        Directory.CreateDirectory(Folder);
        string path = Folder + "/" + label;
        if (File.Exists(path+".json")) throw new IOException("Refusing to replace measurement evidence.");
        var document = Fixture(); WhimTexDocument loaded = null;
        using var container = new WhimTexDocumentContainer(); using var meter = new Meter();
        var result = new Measurements { label = label };
        try
        {
            meter.Start(); var bytes = Write(document, container); result.firstWrite = meter.Stop();
            meter.Start(); loaded = Read(bytes, container); result.firstReadAfterWrite = meter.Stop();
            result.bytes = bytes.Length;
            string expected = Full(document);
            t.Equal(expected, Full(loaded), "All owner values survive the production codec");
            Object.DestroyImmediate(loaded); loaded = null;
            var writes = new double[5]; var reads = new double[5]; var watch = new Stopwatch();
            for (int batch=0;batch<5;batch++)
            {
                watch.Restart(); for (int i=0;i<8;i++) Write(document,container); watch.Stop(); writes[batch]=watch.Elapsed.TotalMilliseconds/8;
                double time=0; for (int i=0;i<8;i++) { watch.Restart(); loaded=Read(bytes,container); watch.Stop(); time+=watch.Elapsed.TotalMilliseconds; Object.DestroyImmediate(loaded); loaded=null; }
                reads[batch]=time/8;
            }
            Array.Sort(writes); Array.Sort(reads); result.warmWriteMs=writes[2]; result.warmReadMs=reads[2];
            meter.Start(); Write(document,container); result.warmWriteAllocation=meter.Stop();
            meter.Start(); loaded=Read(bytes,container); result.warmReadAllocation=meter.Stop();
            t.Equal(expected,Full(loaded),"Warm values remain unchanged");
            File.WriteAllBytes(path+".bin",bytes); File.WriteAllText(path+"-model.json",expected);
            File.WriteAllText(path+".json", "{\"label\":\""+label+"\",\"bytes\":"+result.bytes+
                ",\"firstWrite\":"+SampleJson(result.firstWrite)+",\"firstReadAfterWrite\":"+SampleJson(result.firstReadAfterWrite)+
                ",\"warmWriteMs\":"+Number(result.warmWriteMs)+",\"warmReadMs\":"+Number(result.warmReadMs)+
                ",\"warmWriteAllocation\":"+SampleJson(result.warmWriteAllocation)+",\"warmReadAllocation\":"+SampleJson(result.warmReadAllocation)+"}");
        }
        finally { if(loaded!=null) Object.DestroyImmediate(loaded); Object.DestroyImmediate(document); }
    });
    static string Number(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    static string SampleJson(Sample value) => "{\"ms\":"+Number(value.ms)+",\"allocationBytes\":"+value.allocationBytes+",\"allocationEvents\":"+value.allocationEvents+"}";
    static string ColdRead(string label, string suffix = "") => TestContext.Run("First storage read after domain reload: " + label, t =>
    {
        var bytes=File.ReadAllBytes(Folder+"/"+label+".bin");
        using var container=new WhimTexDocumentContainer(); using var meter=new Meter();
        WhimTexDocument document=null;
        try
        {
            meter.Start(); document=Read(bytes,container); var sample=meter.Stop();
            t.Equal(File.ReadAllText(Folder+"/"+label+"-model.json"),Full(document),"Independent saved bytes restore all values");
            string path=Folder+"/"+label+"-cold-read"+suffix+".json";
            if(File.Exists(path))throw new IOException("Refusing to replace cold evidence.");
            File.WriteAllText(path,SampleJson(sample));
        }
        finally { if(document!=null) Object.DestroyImmediate(document); }
    });
}
